using System.Globalization;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Persistence;

namespace NewHeap.Platform.AI.Chat.AspNet.Http;

/// <summary>
/// The send tools of single connections (AO-15): <c>http.send.{connectionId}</c> for every HTTP connection an
/// administrator gave a send tool of its own, registered only with
/// <see cref="NhAssistantHttpConnectionsBuilder.AllowSendToolPerConnection"/>. The catalog follows the stored
/// connections: it reads them at most once per check interval before a listing or a decision, and at once after a
/// change on this host, builds an immutable view per change, attested on its own, and announces a change of its
/// tool list. Its functions bind to the connection, base address and mode they were built with, so a call after the
/// connection lost its send tool or changed its address fails closed with
/// <see cref="NhAssistantHttpCodes.SendToolUnavailable"/>. The tools' bounds follow the options in effect: a reloaded
/// configuration that changed them replaces the view at the next listing (AO-26). MCP clients never see these tools.
/// </summary>
internal sealed class NhAssistantHttpSendToolCatalog : INhAiChangingToolCatalog, INhAssistantDecisionToolSource
{
    private readonly NhAssistantHttpConnectionRegistration _registration;
    private readonly IOptionsMonitor<NhAssistantOptions> _options;
    private readonly Lazy<string> _policy;
    private readonly IServiceScopeFactory _scopes;
    private readonly IServiceProvider _services;
    private readonly ILogger<NhAssistantHttpSendToolCatalog> _logger;
    private readonly NhAssistantReservedToolNames _reserved;
    private readonly Lazy<NhAiToolDescriptor?> _genericSend;
    private readonly TimeSpan _checkInterval;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private NhAssistantHttpSendToolView _view = NhAssistantHttpSendToolView.Empty;
    private long _checkedAt = long.MinValue;

    public NhAssistantHttpSendToolCatalog(
        NhAssistantHttpConnectionRegistration registration,
        NhAssistantRegistrationState state,
        IOptionsMonitor<NhAssistantOptions> options,
        IServiceScopeFactory scopes,
        IServiceProvider services,
        ILogger<NhAssistantHttpSendToolCatalog> logger)
    {
        _registration = registration;
        _options = options;
        // The policy is part of every tool's contract, so it stays as it was first read.
        _policy = new Lazy<string>(
            () => NhAssistantHttpToolCatalog.PolicyOf(registration, state, options.CurrentValue),
            LazyThreadSafetyMode.ExecutionAndPublication);
        _scopes = scopes;
        _services = services;
        _logger = logger;
        _reserved = new NhAssistantReservedToolNames(scopes);
        _genericSend = new Lazy<NhAiToolDescriptor?>(GenericSendDescriptor, LazyThreadSafetyMode.ExecutionAndPublication);
        _checkInterval = (services.GetService<NhAssistantTiming>() ?? NhAssistantTiming.Default).RunConfigurationCheckInterval;
    }

    public event EventHandler? Changed;

    public INhAiAttestedToolCatalog Current => Volatile.Read(ref _view);

    /// <summary>A connection's send tool is for agents only, never for MCP clients.</summary>
    public bool MayExportToMcp => false;

    public NhAiToolCatalogGovernance Governance => NhAiToolCatalogGovernance.SharedInvoker;

    public IReadOnlyList<NhAiToolDescriptor> Descriptors => Volatile.Read(ref _view).Descriptors;

    public NhAiToolCatalogManifest Manifest => Volatile.Read(ref _view).Manifest;

    public string AttestationHash => Volatile.Read(ref _view).AttestationHash;

    public IReadOnlyList<AIFunction> CreateFunctions(IServiceProvider services)
    {
        return Volatile.Read(ref _view).CreateFunctions(services);
    }

    /// <summary>
    /// Reads the connections when the last read is older than the check interval, or at once when the bounds of the
    /// options in effect are no longer those of the view's tools. When they cannot be read, the view in effect stays;
    /// before the first read that is no tool at all.
    /// </summary>
    public async ValueTask RefreshAsync(CancellationToken cancellationToken)
    {
        if (!IsDue() && !BoundsChanged())
        {
            return;
        }

        try
        {
            await LoadAsync(force: false, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException and not OutOfMemoryException)
        {
            Volatile.Write(ref _checkedAt, Environment.TickCount64);
            _logger.LogWarning(
                "The send tools of HTTP connections were not reloaded ({ExceptionType}); the tools in effect stay.",
                exception.GetType().Name);
        }
    }

    /// <summary>
    /// Reads the connections now, after a change of a connection on this host.
    /// </summary>
    public async Task ReloadAsync(CancellationToken cancellationToken)
    {
        try
        {
            await LoadAsync(force: true, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException and not OutOfMemoryException)
        {
            Volatile.Write(ref _checkedAt, long.MinValue);
            _logger.LogWarning(
                "The send tools of HTTP connections were not reloaded after a change ({ExceptionType}); the next listing reads them.",
                exception.GetType().Name);
        }
    }

    /// <summary>
    /// Brings the tools up to date before a decision of several proposals reads which of them are decided on their
    /// own. A tool not read yet is read as <see cref="DecisionDescriptorOf"/> says, decided on its own.
    /// </summary>
    public ValueTask PrepareDecisionAsync(CancellationToken cancellationToken)
    {
        return RefreshAsync(cancellationToken);
    }

    /// <summary>
    /// What a decision reads for the send tool of a connection that is not offered now (the connection was removed or
    /// its send tool switched off, or this host has not read the connections yet): the generic <c>http.send</c>,
    /// whose approvers are those of every connection's send tool, decided on its own. A proposal of a tool that is
    /// gone never runs, because no function has its contract any more. <see langword="null"/> for a tool that is no
    /// connection's send tool.
    /// </summary>
    public NhAiToolDescriptor? DecisionDescriptorOf(string toolId)
    {
        if (NhAssistantHttpConnections.ConnectionOfSendTool(toolId) is null)
        {
            return null;
        }

        return _genericSend.Value;
    }

    private NhAiToolDescriptor? GenericSendDescriptor()
    {
        using var scope = _scopes.CreateScope();
        return scope.ServiceProvider.GetServices<INhAiToolCatalog>()
            .OfType<NhAssistantHttpToolCatalog>()
            .SelectMany(catalog => catalog.Descriptors)
            .FirstOrDefault(descriptor => descriptor.Id == NhAssistantHttpConnections.SendToolId);
    }

    /// <summary>The binding of the send tool <paramref name="toolId"/> in the view in effect.</summary>
    internal NhAssistantHttpSendToolBinding? BindingOf(string toolId)
    {
        return Volatile.Read(ref _view).BindingOf(toolId);
    }

    private bool IsDue()
    {
        var checkedAt = Volatile.Read(ref _checkedAt);
        return checkedAt == long.MinValue || Environment.TickCount64 - checkedAt >= _checkInterval.TotalMilliseconds;
    }

    /// <summary>
    /// Whether the view has tools built with other bounds than the options in effect give, after a reloaded
    /// configuration changed the request timeout or a byte limit (AO-26).
    /// </summary>
    private bool BoundsChanged()
    {
        var view = Volatile.Read(ref _view);
        return view.Descriptors.Count > 0 && view.Bounds != NhAssistantHttpToolBounds.Of(_options.CurrentValue.HttpConnections);
    }

    private async Task LoadAsync(bool force, CancellationToken cancellationToken)
    {
        var changed = false;
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!force && !IsDue() && !BoundsChanged())
            {
                return;
            }

            IReadOnlyList<AssistantMcpServer> connections;
            await using (var scope = _scopes.CreateAsyncScope())
            {
                connections = await scope.ServiceProvider.GetRequiredService<NhAssistantAdminStore>().ListHttpSendToolConnectionsAsync(cancellationToken);
            }

            Volatile.Write(ref _checkedAt, Environment.TickCount64);
            var built = Build(connections);
            if (!string.Equals(Volatile.Read(ref _view).ListingHash, built.ListingHash, StringComparison.Ordinal))
            {
                Volatile.Write(ref _view, built);
                changed = true;
            }
        }
        finally
        {
            _gate.Release();
        }

        // Announced outside the gate, so a listener that reads the catalog again does not wait for it.
        if (changed)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private NhAssistantHttpSendToolView Build(IReadOnlyList<AssistantMcpServer> connections)
    {
        var policy = _policy.Value;
        var bounds = NhAssistantHttpToolBounds.Of(_options.CurrentValue.HttpConnections);
        var tools = new List<(NhAiToolDescriptor Descriptor, NhAssistantHttpSendToolBinding Binding)>();
        foreach (var connection in connections.Where(_registration.OffersOwnSendTool))
        {
            if (!NhAssistantHttpConnections.IsConnectionId(connection.Id))
            {
                continue;
            }

            var descriptor = NhAssistantHttpToolCatalog.SendToDescriptor(
                _registration,
                policy,
                bounds,
                connection,
                _registration.RequiresIndividualDecision(connection));
            if (_reserved.IsReserved(descriptor.Id, descriptor.ExportName))
            {
                // A tool in code already has the name: the connection's own send tool is not offered.
                _logger.LogWarning(
                    "The HTTP connection {ConnectionId} has no send tool of its own: a tool in code is named {ToolId}.",
                    connection.Id,
                    descriptor.Id);
                continue;
            }

            tools.Add((descriptor, new NhAssistantHttpSendToolBinding(connection.Id, connection.Url, connection.AuthMode)));
        }

        var view = NhAssistantHttpSendToolView.Create(tools, bounds);
        try
        {
            // A view enters turns and decisions only once its own attestation holds.
            NhAiToolCatalogAttestation.Validate(view, _services);
            return view;
        }
        catch (InvalidOperationException exception)
        {
            _logger.LogError(
                "The send tools of HTTP connections did not pass their attestation ({Message}); none are offered until the next change.",
                exception.Message);
            return NhAssistantHttpSendToolView.Empty;
        }
    }
}

/// <summary>
/// One immutable view of the send tools of single connections: their descriptors, manifest and attestation hash,
/// and the governed functions, each bound to its connection.
/// </summary>
internal sealed class NhAssistantHttpSendToolView : INhAiAttestedToolCatalog
{
    private readonly IReadOnlyDictionary<string, NhAssistantHttpSendToolBinding> _bindings;

    private NhAssistantHttpSendToolView(
        IReadOnlyList<NhAiToolDescriptor> descriptors,
        IReadOnlyDictionary<string, NhAssistantHttpSendToolBinding> bindings,
        NhAiToolCatalogManifest manifest,
        NhAssistantHttpToolBounds? bounds)
    {
        Descriptors = descriptors;
        _bindings = bindings;
        Manifest = manifest;
        Bounds = bounds;
    }

    public static NhAssistantHttpSendToolView Empty { get; } = Create([], null);

    /// <summary>The bounds the view's tools were built with; <see langword="null"/> for <see cref="Empty"/>.</summary>
    public NhAssistantHttpToolBounds? Bounds { get; }

    public NhAiToolCatalogGovernance Governance => NhAiToolCatalogGovernance.SharedInvoker;

    public IReadOnlyList<NhAiToolDescriptor> Descriptors { get; }

    public NhAiToolCatalogManifest Manifest { get; }

    public string AttestationHash => Manifest.SchemaHash;

    /// <summary>
    /// What a listing and a decision read of every tool: its id, contract, description, whether it is decided on its
    /// own and its bounds (AO-26). A change of it is a change of the tool list.
    /// </summary>
    public string ListingHash => NhAssistantHttpToolCatalog.Hash(string.Join(
        "\n",
        Descriptors.Select(descriptor => string.Join(
            "|",
            descriptor.Id,
            descriptor.ContractHash,
            descriptor.RequireIndividualDecision ? "individual" : "together",
            descriptor.Description,
            descriptor.Timeout.Ticks.ToString(CultureInfo.InvariantCulture),
            descriptor.MaxResultBytes.ToString(CultureInfo.InvariantCulture),
            descriptor.MaxInputBytes.ToString(CultureInfo.InvariantCulture)))));

    public static NhAssistantHttpSendToolView Create(
        IReadOnlyList<(NhAiToolDescriptor Descriptor, NhAssistantHttpSendToolBinding Binding)> tools,
        NhAssistantHttpToolBounds? bounds)
    {
        var ordered = tools
            .OrderBy(tool => tool.Descriptor.Id, StringComparer.Ordinal)
            .ToArray();
        var descriptors = ordered.Select(tool => tool.Descriptor).ToArray();
        var attestation = NhAssistantHttpToolCatalog.Hash(string.Join(
            "\n",
            descriptors.Select(descriptor => descriptor.Id + "@" + descriptor.Version.ToString(CultureInfo.InvariantCulture) + ":" + descriptor.ContractHash)));
        var manifest = new NhAiToolCatalogManifest(
            NhAssistantHttpConnections.SendToolCatalogId,
            NhAssistantHttpConnections.ContractVersion,
            attestation,
            descriptors
                .Select(descriptor => new NhAiToolManifestEntry(descriptor.Id, descriptor.Version, descriptor.SchemaHash, descriptor.ContractHash)
                {
                    ExportName = descriptor.ExportName
                })
                .ToArray());
        return new NhAssistantHttpSendToolView(
            descriptors,
            ordered.ToDictionary(tool => tool.Descriptor.Id, tool => tool.Binding, StringComparer.Ordinal),
            manifest,
            bounds);
    }

    public NhAssistantHttpSendToolBinding? BindingOf(string toolId)
    {
        return _bindings.GetValueOrDefault(toolId);
    }

    public IReadOnlyList<AIFunction> CreateFunctions(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return Descriptors
            .Select(descriptor =>
            {
                var binding = _bindings[descriptor.Id];
                return NhAssistantHttpToolCatalog.CreateFunction(
                    descriptor,
                    services,
                    (handler, input, context, token) => handler.SendToAsync(binding, input, context, token));
            })
            .ToArray();
    }
}
