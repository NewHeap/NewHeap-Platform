using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.AspNet.Mcp;
using NewHeap.Platform.AI.Chat.Entities;

namespace NewHeap.Platform.AI.Chat.AspNet.Http;

/// <summary>
/// The governed HTTP tool on named connections (AO-8): an opt-in of the assistant that gives agents
/// <c>http.get</c> and <c>http.send</c> over connections administrators set up, without the MCP protocol. Without
/// <see cref="AddHttpConnections"/> nothing changes: no tool, no endpoint and no use of the connections' rows.
/// </summary>
public static class NhAssistantHttpConnections
{
    /// <summary>The id of the read tool.</summary>
    public const string GetToolId = "http.get";

    /// <summary>The id of the tool that sends a change, an external side effect with approval.</summary>
    public const string SendToolId = "http.send";

    /// <summary>The function name of <see cref="GetToolId"/> for a model and in a rule script (<c>tools.http_get_v1</c>).</summary>
    public const string GetExportName = "http_get_v1";

    /// <summary>The function name of <see cref="SendToolId"/> for a model and in a rule script (<c>tools.http_send_v1</c>).</summary>
    public const string SendExportName = "http_send_v1";

    /// <summary>The version of both tools' contract.</summary>
    public const int ContractVersion = 1;

    /// <summary>The id of the tools' catalog.</summary>
    public const string CatalogId = "assistant-http-connections";

    /// <summary>
    /// The prefix of the send tools of single connections (AO-15): <c>http.send.{connectionId}</c>. As a tool
    /// selector, a grant or a write of a rule script's ceiling, <c>http.send.*</c> names all of them and never the
    /// generic <see cref="SendToolId"/>.
    /// </summary>
    public const string SendToolPrefix = "http.send.";

    /// <summary>The id of the catalog of the send tools of single connections.</summary>
    public const string SendToolCatalogId = "assistant-http-connection-send-tools";

    /// <summary>The longest relative path a tool takes.</summary>
    public const int MaxPathLength = 2_048;

    /// <summary>The most query parameters one request has.</summary>
    public const int MaxQueryParameters = 32;

    /// <summary>The longest name of a query parameter.</summary>
    public const int MaxQueryNameLength = 128;

    /// <summary>The longest value of a query parameter.</summary>
    public const int MaxQueryValueLength = 1_024;

    /// <summary>
    /// The authentication modes administrators may choose by default: the credentials of the organization that
    /// MCP servers use too, <c>none</c>, <c>bearer</c>, <c>api-key</c> and <c>basic</c>.
    /// </summary>
    public static IReadOnlyList<string> DefaultAuthModes { get; } =
    [
        NhAssistantMcpAuthModes.None,
        NhAssistantMcpAuthModes.Bearer,
        NhAssistantMcpAuthModes.ApiKeyHeader,
        NhAssistantMcpAuthModes.Basic
    ];

    /// <summary>
    /// The id of the send tool of the connection <paramref name="connectionId"/> (AO-15),
    /// <c>http.send.{connectionId}</c>, which exists while an administrator gave the connection a send tool of its
    /// own and the code allows it (<see cref="NhAssistantHttpConnectionsBuilder.AllowSendToolPerConnection"/>).
    /// </summary>
    /// <exception cref="ArgumentException">The id is no lowercase dash-case name of at most 40 characters.</exception>
    public static string SendToolIdOf(string connectionId)
    {
        ValidateConnectionId(connectionId);
        return SendToolPrefix + connectionId;
    }

    /// <summary>
    /// The function name of the send tool of the connection <paramref name="connectionId"/> for a model and in a rule
    /// script, <c>http_send_{connectionId}_v1</c>, such as <c>tools.http_send_supplier_v1</c>.
    /// </summary>
    /// <exception cref="ArgumentException">The id is no lowercase dash-case name of at most 40 characters.</exception>
    public static string SendExportNameOf(string connectionId)
    {
        ValidateConnectionId(connectionId);
        return "http_send_" + connectionId + "_v" + ContractVersion.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// The connection whose own send tool <paramref name="toolId"/> is, or <see langword="null"/> for the generic
    /// <see cref="SendToolId"/> and every other tool.
    /// </summary>
    public static string? ConnectionOfSendTool(string toolId)
    {
        ArgumentNullException.ThrowIfNull(toolId);
        if (!toolId.StartsWith(SendToolPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var connectionId = toolId[SendToolPrefix.Length..];
        return IsConnectionId(connectionId) ? connectionId : null;
    }

    /// <summary>Whether a text is a connection's id: lowercase dash-case, at most 40 characters.</summary>
    internal static bool IsConnectionId(string? connectionId)
    {
        return !string.IsNullOrEmpty(connectionId)
               && connectionId.Length <= MaxConnectionIdLength
               && connectionId.Split('-').All(part => part.Length > 0 && part.All(character => character is (>= 'a' and <= 'z') or (>= '0' and <= '9')));
    }

    /// <summary>The longest id of a connection, shared with the MCP servers.</summary>
    internal const int MaxConnectionIdLength = 40;

    private static void ValidateConnectionId(string connectionId)
    {
        ArgumentNullException.ThrowIfNull(connectionId);
        if (!IsConnectionId(connectionId))
        {
            throw new ArgumentException("A connection's id is a lowercase dash-case name of at most 40 characters.", nameof(connectionId));
        }
    }

    /// <summary>
    /// Registers the HTTP connections: the tools <c>http.get</c> (a read) and, unless
    /// <see cref="NhAssistantHttpConnectionsBuilder.ReadOnly"/>, <c>http.send</c> (an external side effect that a
    /// person approves and decides on its own), the administration's <c>admin/http-connections</c> endpoints behind
    /// the admin policy and <see cref="INhAssistantHttpConnections"/>. Agents use the tools only through their tool
    /// selectors (<c>http.*</c>) and, for work on their own, a grant (<c>Grant("http.get")</c>); a rule script needs
    /// <c>http.send</c> in <c>AllowWrites</c>, and its write becomes a proposal. The hosts come from
    /// <c>NewHeap:AI:Assistant:HttpConnections:AllowedHosts</c>, which allows none until it names them, and from the
    /// application's own data through <see cref="NhAssistantHttpConnectionsBuilder.UseHostSource{THostSource}"/> (AO-24),
    /// read per call. A host that
    /// resolves into a private network is refused when the connection is made unless the code names it with
    /// <see cref="NhAssistantHttpConnectionsBuilder.AllowPrivateHosts"/> or the configuration turns
    /// <c>NewHeap:AI:Assistant:HttpConnections:BlockPrivateNetworks</c> off (AO-17). With
    /// <see cref="NhAssistantHttpConnectionsBuilder.AllowSendToolPerConnection"/> an administrator may also give a
    /// connection a send tool of its own, <c>http.send.{id}</c> (AO-15). Call it once.
    /// </summary>
    /// <exception cref="InvalidOperationException">The HTTP connections are already registered, or the setup is
    /// read only and allows send tools per connection.</exception>
    public static NhAssistantBuilder AddHttpConnections(
        this NhAssistantBuilder builder,
        Action<NhAssistantHttpConnectionsBuilder>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        if (builder.Services.Any(descriptor => descriptor.ServiceType == typeof(NhAssistantHttpConnectionRegistration)))
        {
            throw new InvalidOperationException("The HTTP connections are already registered; call AddHttpConnections once.");
        }

        var setup = new NhAssistantHttpConnectionsBuilder();
        configure?.Invoke(setup);
        var registration = setup.Build();
        builder.Services.AddSingleton(registration);
        foreach (var hostSource in registration.HostSources)
        {
            builder.Services.TryAddEnumerable(ServiceDescriptor.Scoped(typeof(INhAssistantHttpConnectionHostSource), hostSource));
        }
        builder.Services.TryAddScoped<NhAssistantHttpConnectionHosts>();
        builder.Services.TryAddScoped<NhAssistantHttpConnectionClient>();
        builder.Services.TryAddScoped<NhAssistantHttpToolHandler>();
        builder.Services.TryAddScoped<NhAssistantHttpConnectionService>();
        builder.Services.TryAddScoped<INhAssistantHttpConnections>(provider => provider.GetRequiredService<NhAssistantHttpConnectionService>());
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<INhAiToolCatalog, NhAssistantHttpToolCatalog>());
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, NhAssistantHttpConnectionStartupCheck>());
        if (registration.SendToolPerConnection)
        {
            // The send tools of single connections follow the connections administrators store (AO-15).
            builder.Services.TryAddSingleton<NhAssistantHttpSendToolCatalog>();
            builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<INhAiToolCatalog, NhAssistantHttpSendToolCatalog>(
                provider => provider.GetRequiredService<NhAssistantHttpSendToolCatalog>()));
            builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<INhAiChangingToolCatalog, NhAssistantHttpSendToolCatalog>(
                provider => provider.GetRequiredService<NhAssistantHttpSendToolCatalog>()));
            builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<INhAssistantDecisionToolSource, NhAssistantHttpSendToolCatalog>(
                provider => provider.GetRequiredService<NhAssistantHttpSendToolCatalog>()));
        }
        return builder;
    }
}

/// <summary>
/// What the code allows for HTTP connections, the ceiling that configuration and administrators choose within.
/// </summary>
public sealed class NhAssistantHttpConnectionsBuilder
{
    private readonly List<string> _authModes = [.. NhAssistantHttpConnections.DefaultAuthModes];
    private readonly List<string> _privateHosts = [];
    private readonly List<Type> _hostSources = [];
    private string? _policy;
    private string? _approvalPolicy;
    private bool _readOnly;
    private bool _sendToolPerConnection;
    private bool _sendToolWithoutIndividualDecision;
    private NhAiDataClassification _classification = NhAiDataClassification.Internal;

    internal NhAssistantHttpConnectionsBuilder()
    {
    }

    /// <summary>
    /// The authentication modes administrators may choose, instead of <see cref="NhAssistantHttpConnections.DefaultAuthModes"/>:
    /// <c>none</c>, <c>bearer</c>, <c>api-key</c>, <c>basic</c> and modes the application registered with
    /// <c>AddMcpCredentialProvider</c> for the organization's credential. A person's credential
    /// (<c>forward-user-token</c>) and OAuth are not offered for HTTP connections.
    /// </summary>
    /// <exception cref="ArgumentException">No mode, a blank mode or a mode that HTTP connections do not offer.</exception>
    public NhAssistantHttpConnectionsBuilder AllowAuthModes(params string[] modes)
    {
        ArgumentNullException.ThrowIfNull(modes);
        if (modes.Length == 0 || modes.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("Name at least one authentication mode, none of them blank.", nameof(modes));
        }
        var refused = modes.FirstOrDefault(mode => mode is NhAssistantMcpAuthModes.ForwardUserToken or NhAssistantMcpAuthModes.OAuth or NhAssistantMcpAuthModes.OAuthClientCredentials);
        if (refused is not null)
        {
            throw new ArgumentException(
                $"HTTP connections carry the organization's credential; '{refused}' is not offered for them. Register a credential provider with AddMcpCredentialProvider for another kind of credential.",
                nameof(modes));
        }

        _authModes.Clear();
        _authModes.AddRange(modes.Distinct(StringComparer.Ordinal));
        return this;
    }

    /// <summary>
    /// The authorization policy a person must pass to use the tools, and that an agent's grant stands in for;
    /// the assistant's access policy by default. The application registers it.
    /// </summary>
    public NhAssistantHttpConnectionsBuilder RequirePolicy(string policy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(policy);
        _policy = policy;
        return this;
    }

    /// <summary>
    /// The policy a person must pass to approve a request of <c>http.send</c>, instead of the tools' policy.
    /// </summary>
    public NhAssistantHttpConnectionsBuilder UseApprovalPolicy(string policy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(policy);
        _approvalPolicy = policy;
        return this;
    }

    /// <summary>Registers <c>http.get</c> only: no agent can send anything through a connection.</summary>
    public NhAssistantHttpConnectionsBuilder ReadOnly()
    {
        _readOnly = true;
        return this;
    }

    /// <summary>
    /// Lets an administrator give a connection a send tool of its own (AO-15): <c>http.send.{connectionId}</c>, with
    /// the input of <c>http.send</c> without <c>connection</c> and the function name
    /// <c>http_send_{connectionId}_v1</c>. It is the same external side effect that a person approves first and that
    /// never runs without approval, but it is a tool of its own: its proposals are a kind of action of their own,
    /// and its contract names the connection's base address and authentication mode, so a changed address is a new
    /// contract. Every proposal of it is decided on its own unless <paramref name="configure"/> lets administrators
    /// drop that per connection (<see cref="NhAssistantHttpSendToolCeilingBuilder.AllowWithoutIndividualDecision"/>).
    /// An agent gets these tools through its tool selectors and grants, <c>http.send.{connectionId}</c> or
    /// <c>http.send.*</c> for all of them; a rule script's ceiling names them in <c>AllowWrites</c> the same way.
    /// The generic <c>http.send</c> stays as it is. Without this call no connection has a send tool of its own and
    /// nothing changes.
    /// </summary>
    public NhAssistantHttpConnectionsBuilder AllowSendToolPerConnection(Action<NhAssistantHttpSendToolCeilingBuilder>? configure = null)
    {
        var ceiling = new NhAssistantHttpSendToolCeilingBuilder();
        configure?.Invoke(ceiling);
        _sendToolPerConnection = true;
        _sendToolWithoutIndividualDecision = ceiling.WithoutIndividualDecision;
        return this;
    }

    /// <summary>
    /// Names the hosts in a private network that HTTP connections may reach although private networks are blocked
    /// (AO-17, <c>NewHeap:AI:Assistant:HttpConnections:BlockPrivateNetworks</c>, on by default): exact host names or
    /// IP addresses, such as <c>billing.internal</c>, never a pattern. A request to any other host that resolves into
    /// a private network is refused with <c>assistant-http-private-network-blocked</c> when the connection is made.
    /// This list is the ceiling: configuration can only shorten it
    /// (<c>NewHeap:AI:Assistant:HttpConnections:AllowedPrivateHosts</c>), a host still needs to be an allowed host to
    /// be used at all, and neither the allowed hosts nor a host source lift the block. Name only the few internal
    /// systems the application really needs; a second call adds hosts. Loopback, link-local addresses and cloud
    /// metadata hosts keep their own rules.
    /// </summary>
    /// <exception cref="ArgumentException">No host, or a host that is no exact host name or IP address, such as a
    /// pattern, an address with a scheme, a port or a path.</exception>
    public NhAssistantHttpConnectionsBuilder AllowPrivateHosts(params string[] hosts)
    {
        ArgumentNullException.ThrowIfNull(hosts);
        if (hosts.Length == 0)
        {
            throw new ArgumentException("Name at least one private host.", nameof(hosts));
        }

        var normalized = new List<string>(hosts.Length);
        foreach (var host in hosts)
        {
            var name = NhAssistantHttpHostNames.Normalize(host);
            if (name is null)
            {
                throw new ArgumentException(
                    $"'{host}' is no exact host name or IP address; a private host is named exactly, never by a pattern, scheme, port or path.",
                    nameof(hosts));
            }
            normalized.Add(name);
        }

        foreach (var name in normalized.Where(name => !_privateHosts.Contains(name, StringComparer.Ordinal)))
        {
            _privateHosts.Add(name);
        }
        return this;
    }

    /// <summary>
    /// Lets the hosts of HTTP connections also come from the application's own data (AO-24):
    /// <typeparamref name="THostSource"/>, registered scoped, names hosts next to
    /// <c>NewHeap:AI:Assistant:HttpConnections:AllowedHosts</c> and is asked on every call that checks a host, when a
    /// connection is saved, when it is tested and for every request of the tools. Its hosts are added to the configured
    /// list; they never lift the block of private networks, which only <see cref="AllowPrivateHosts"/> names
    /// exceptions to. Several sources add up; a source registered as <see cref="INhAssistantHttpConnectionHostSource"/>
    /// in the service collection counts as well.
    /// </summary>
    public NhAssistantHttpConnectionsBuilder UseHostSource<THostSource>()
        where THostSource : class, INhAssistantHttpConnectionHostSource
    {
        if (!_hostSources.Contains(typeof(THostSource)))
        {
            _hostSources.Add(typeof(THostSource));
        }
        return this;
    }

    /// <summary>
    /// The classification of what the tools return, which the model profiles of the agents that use them must
    /// permit; <see cref="NhAiDataClassification.Internal"/> by default.
    /// </summary>
    public NhAssistantHttpConnectionsBuilder WithDataClassification(NhAiDataClassification classification)
    {
        if (!Enum.IsDefined(classification))
        {
            throw new ArgumentOutOfRangeException(nameof(classification), classification, "Unknown data classification.");
        }
        _classification = classification;
        return this;
    }

    internal NhAssistantHttpConnectionRegistration Build()
    {
        if (_readOnly && _sendToolPerConnection)
        {
            throw new InvalidOperationException(
                "HTTP connections registered read only send nothing; leave out AllowSendToolPerConnection or ReadOnly.");
        }

        return new NhAssistantHttpConnectionRegistration(_authModes.ToArray(), _policy, _approvalPolicy, !_readOnly, _classification)
        {
            SendToolPerConnection = _sendToolPerConnection,
            SendToolWithoutIndividualDecision = _sendToolWithoutIndividualDecision,
            PrivateHosts = _privateHosts.ToArray(),
            HostSources = _hostSources.ToArray()
        };
    }
}

/// <summary>
/// What the code allows for the send tools of single connections (AO-15); see
/// <see cref="NhAssistantHttpConnectionsBuilder.AllowSendToolPerConnection"/>.
/// </summary>
public sealed class NhAssistantHttpSendToolCeilingBuilder
{
    internal NhAssistantHttpSendToolCeilingBuilder()
    {
    }

    internal bool WithoutIndividualDecision { get; private set; }

    /// <summary>
    /// Lets an administrator drop the individual decision of a connection's own send tool, so its proposals can be
    /// decided together, a filter of the approval inbox at once. Each connection still requires it until an
    /// administrator switches it off. It never lets the tool run without approval.
    /// </summary>
    public NhAssistantHttpSendToolCeilingBuilder AllowWithoutIndividualDecision()
    {
        WithoutIndividualDecision = true;
        return this;
    }
}

/// <summary>
/// The code's ceiling of the HTTP connections, registered once by <see cref="NhAssistantHttpConnections.AddHttpConnections"/>.
/// </summary>
internal sealed record NhAssistantHttpConnectionRegistration(
    IReadOnlyList<string> AuthModes,
    string? Policy,
    string? ApprovalPolicy,
    bool SendEnabled,
    NhAiDataClassification DataClassification)
{
    /// <summary>Whether a connection may have a send tool of its own (AO-15).</summary>
    public bool SendToolPerConnection { get; init; }

    /// <summary>Whether a connection's own send tool may drop the individual decision (AO-15).</summary>
    public bool SendToolWithoutIndividualDecision { get; init; }

    /// <summary>
    /// The hosts the code lets connections reach in a private network (AO-17, <c>AllowPrivateHosts</c>), in the form
    /// <see cref="NhAssistantHttpHostNames.Normalize"/> gives.
    /// </summary>
    public IReadOnlyList<string> PrivateHosts { get; init; } = [];

    /// <summary>The host sources the code registered with <c>UseHostSource</c> (AO-24).</summary>
    public IReadOnlyList<Type> HostSources { get; init; } = [];

    public bool AllowsAuthMode(string? mode)
    {
        return mode is not null && AuthModes.Contains(mode, StringComparer.Ordinal);
    }

    /// <summary>
    /// The private hosts in effect while private networks are blocked: the code's list, as the configuration's
    /// <see cref="NhAssistantHttpConnectionOptions.AllowedPrivateHosts"/> shortens it; the configuration never adds a
    /// host.
    /// </summary>
    public IReadOnlyList<string> PrivateHostsInEffect(NhAssistantHttpConnectionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (PrivateHosts.Count == 0 || options.AllowedPrivateHosts.Count == 0)
        {
            return PrivateHosts;
        }

        var configured = options.AllowedPrivateHosts
            .Select(NhAssistantHttpHostNames.Normalize)
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);
        return PrivateHosts.Where(configured.Contains).ToArray();
    }

    /// <summary>
    /// Whether a request to <paramref name="host"/> is refused when the host resolves into a private network: while
    /// <see cref="NhAssistantHttpConnectionOptions.BlockPrivateNetworks"/> is on, for every host but the private hosts
    /// in effect. The allowed hosts and a host source never lift it.
    /// </summary>
    public bool BlocksPrivateNetworkOf(string host, NhAssistantHttpConnectionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!options.BlockPrivateNetworks)
        {
            return false;
        }

        var normalized = NhAssistantHttpHostNames.Normalize(host);
        return normalized is null || !PrivateHostsInEffect(options).Contains(normalized, StringComparer.Ordinal);
    }

    /// <summary>
    /// Whether the connection's own send tool is offered: the administrator gave it one and the code allows it.
    /// </summary>
    public bool OffersOwnSendTool(AssistantMcpServer connection)
    {
        return SendToolPerConnection && connection.Kind == NhAssistantMcpServerKinds.Http && connection.OwnSendTool;
    }

    /// <summary>
    /// Whether every proposal of the connection's own send tool is decided on its own: unless the administrator
    /// dropped it and the code allows that.
    /// </summary>
    public bool RequiresIndividualDecision(AssistantMcpServer connection)
    {
        return !(SendToolWithoutIndividualDecision && connection.OwnSendToolWithoutIndividualDecision);
    }
}

/// <summary>
/// The exact host names of the private hosts of HTTP connections (AO-17), compared in the form a connection reaches
/// them: an IP address in its canonical text, a DNS name in its ASCII form, both in lowercase and without a trailing
/// dot. A pattern, a scheme, a port or a path is no host name.
/// </summary>
internal static class NhAssistantHttpHostNames
{
    private static readonly System.Globalization.IdnMapping Idn = new();

    /// <summary>The normalized name of <paramref name="host"/>, or <see langword="null"/> when it is no host name.</summary>
    public static string? Normalize(string? host)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            return null;
        }

        var trimmed = host.Trim().TrimEnd('.');
        if (trimmed.Length > 2 && trimmed[0] == '[' && trimmed[^1] == ']')
        {
            trimmed = trimmed[1..^1];
        }
        if (trimmed.Length == 0)
        {
            return null;
        }

        var hostType = Uri.CheckHostName(trimmed);
        if (hostType is UriHostNameType.IPv4 or UriHostNameType.IPv6 && System.Net.IPAddress.TryParse(trimmed, out var address))
        {
            return address.ToString().ToLowerInvariant();
        }
        if (hostType != UriHostNameType.Dns)
        {
            return null;
        }

        try
        {
            return Idn.GetAscii(trimmed).ToLowerInvariant();
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}

/// <summary>
/// Fails host start when the HTTP connections are set up wrongly: bounds out of range, a policy that is not
/// registered, an allowed mode that is neither built in nor an application's credential of the organization, or
/// a tool catalog that does not run every call through the shared invoker.
/// </summary>
internal sealed class NhAssistantHttpConnectionStartupCheck(
    IServiceScopeFactory scopes,
    NhAssistantHttpConnectionRegistration registration,
    NhAssistantMcpAuthModeCatalog modes,
    IAuthorizationPolicyProvider policies,
    IOptions<NhAssistantOptions> options) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        options.Value.HttpConnections.Validate();
        foreach (var mode in registration.AuthModes)
        {
            var builtIn = NhAssistantHttpConnections.DefaultAuthModes.Contains(mode, StringComparer.Ordinal);
            var organization = modes.Find(mode) is { Ownership: NhAssistantMcpCredentialOwnership.Organization };
            if (!builtIn && !organization)
            {
                throw new InvalidOperationException(
                    $"HTTP connections allow the authentication mode '{mode}', which is neither none, bearer, api-key or basic nor a mode registered with AddMcpCredentialProvider for the organization's credential.");
            }
        }

        foreach (var policy in new[] { registration.Policy, registration.ApprovalPolicy }.OfType<string>())
        {
            if (await policies.GetPolicyAsync(policy) is null)
            {
                throw new InvalidOperationException($"The HTTP connections' policy '{policy}' is not registered.");
            }
        }

        await using var scope = scopes.CreateAsyncScope();
        var catalog = scope.ServiceProvider.GetServices<INhAiToolCatalog>().OfType<NhAssistantHttpToolCatalog>().Single();
        NhAiToolCatalogAttestation.Validate(catalog, scope.ServiceProvider);
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}
