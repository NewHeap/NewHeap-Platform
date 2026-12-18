using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NewHeap.Platform.AI.Chat.AspNet.Mcp;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Runtime;
using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.Chat.AspNet.Http;

/// <inheritdoc cref="INhAssistantHttpConnections"/>
internal sealed class NhAssistantHttpConnectionService(
    NhAssistantMcpAdministration administration,
    NhAssistantAdminStore store,
    NhAssistantHttpConnectionClient client,
    NhAssistantHttpConnectionHosts hosts,
    NhAssistantHttpConnectionRegistration registration,
    NhAssistantMcpAuthModeCatalog modes,
    IOptionsMonitor<NhAssistantOptions> options,
    IEnumerable<INhAssistantBusinessAuditSink> auditSinks,
    IServiceProvider services) : INhAssistantHttpConnections
{
    /// <summary>The result code of a test the server answered.</summary>
    public const string TestOk = "ok";

    private const int MaxActorIdLength = 256;

    private readonly INhAssistantBusinessAuditSink[] _auditSinks = auditSinks.ToArray();

    public NhAssistantHttpConnectionSettingsDto GetSettings()
    {
        var limits = options.CurrentValue.HttpConnections;
        return new NhAssistantHttpConnectionSettingsDto(
            registration.AuthModes,
            limits.AllowedHosts.ToArray(),
            registration.SendEnabled,
            limits.BoundedMaxResponseBytes(),
            limits.BoundedMaxRequestBytes(),
            (int)limits.BoundedRequestTimeout().TotalSeconds)
        {
            SendToolPerConnectionAllowed = registration.SendToolPerConnection,
            SendToolWithoutIndividualDecisionAllowed = registration.SendToolWithoutIndividualDecision,
            PrivateNetworksBlocked = limits.BlockPrivateNetworks,
            AllowedPrivateHosts = limits.BlockPrivateNetworks ? registration.PrivateHostsInEffect(limits).ToArray() : [],
            HostSource = hosts.HasSource
        };
    }

    public async Task<IReadOnlyList<NhAssistantHttpConnectionDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        return (await store.ListHttpConnectionsAsync(cancellationToken)).Select(ToDto).ToArray();
    }

    public async Task<TaskResult<NhAssistantHttpConnectionDto>> CreateAsync(
        NhAssistantHttpConnectionRequest request,
        string actorId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateActor(actorId);
        var input = InputOf(request);
        var validation = await ValidateAsync(input, request, existing: null, cancellationToken);
        if (!validation.Success)
        {
            return TaskResult<NhAssistantHttpConnectionDto>.Failed(validation);
        }
        if (await administration.CheckConnectionRightsAsync(request.Id, actorId, cancellationToken) is { } rightsRefused)
        {
            return TaskResult<NhAssistantHttpConnectionDto>.Failed(rightsRefused);
        }

        var now = DateTimeOffset.UtcNow;
        var connection = new AssistantMcpServer
        {
            Id = request.Id,
            Kind = NhAssistantMcpServerKinds.Http,
            CreatedAt = now,
            UpdatedAt = now
        };
        administration.ApplyConnection(connection, input, actorId, now);
        ApplySendTool(connection, request);
        if (!await store.AddMcpServerAsync(connection, cancellationToken))
        {
            // The id is taken by an HTTP connection or an MCP server: they share one namespace.
            return TaskResult<NhAssistantHttpConnectionDto>.Failed(NhAssistantHttpCodes.ConnectionExists, "An HTTP connection or MCP server with this id already exists.");
        }

        await AuditAsync(NhAssistantAuditEventKind.AdminHttpConnectionCreated, connection.Id, actorId, connection.AuthMode, cancellationToken);
        await ReloadSendToolsAsync();
        return TaskResult<NhAssistantHttpConnectionDto>.Succeeded(ToDto(connection));
    }

    public async Task<TaskResult<NhAssistantHttpConnectionDto>> UpdateAsync(
        NhAssistantHttpConnectionRequest request,
        string actorId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateActor(actorId);
        var existing = await store.FindMcpServerAsync(request.Id ?? string.Empty, NhAssistantMcpServerKinds.Http, cancellationToken);
        if (existing is null)
        {
            return NotFound<NhAssistantHttpConnectionDto>();
        }

        var input = InputOf(request);
        var validation = await ValidateAsync(input, request, existing, cancellationToken);
        if (!validation.Success)
        {
            return TaskResult<NhAssistantHttpConnectionDto>.Failed(validation);
        }
        if (await administration.CheckConnectionRightsAsync(request.Id!, actorId, cancellationToken) is { } rightsRefused)
        {
            return TaskResult<NhAssistantHttpConnectionDto>.Failed(rightsRefused);
        }

        var now = DateTimeOffset.UtcNow;
        var updated = await store.UpdateMcpServerAsync(
            existing.Id,
            connection =>
            {
                administration.ApplyConnection(connection, input, actorId, now);
                ApplySendTool(connection, request);
            },
            cancellationToken);
        if (updated is null)
        {
            // Another administrator removed the connection meanwhile.
            return NotFound<NhAssistantHttpConnectionDto>();
        }

        await AuditAsync(NhAssistantAuditEventKind.AdminHttpConnectionUpdated, updated.Id, actorId, updated.AuthMode, cancellationToken);
        await ReloadSendToolsAsync();
        return TaskResult<NhAssistantHttpConnectionDto>.Succeeded(ToDto(updated));
    }

    public async Task<TaskResult> DeleteAsync(string connectionId, string actorId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionId);
        ValidateActor(actorId);
        // Only a row of the HTTP kind: an MCP server is removed through its own administration.
        if (await store.FindMcpServerAsync(connectionId, NhAssistantMcpServerKinds.Http, cancellationToken) is null
            || !await store.DeleteMcpServerAsync(connectionId, cancellationToken))
        {
            return TaskResult.Failed(NhAssistantHttpCodes.ConnectionNotFound, "The HTTP connection was not found.");
        }

        await AuditAsync(NhAssistantAuditEventKind.AdminHttpConnectionDeleted, connectionId, actorId, null, cancellationToken);
        await ReloadSendToolsAsync();
        return TaskResult.Succeeded();
    }

    public async Task<TaskResult<NhAssistantHttpConnectionTestResultDto>> TestAsync(
        string connectionId,
        string actorId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionId);
        ValidateActor(actorId);
        var connection = await store.FindMcpServerAsync(connectionId, NhAssistantMcpServerKinds.Http, cancellationToken);
        if (connection is null)
        {
            return NotFound<NhAssistantHttpConnectionTestResultDto>();
        }

        var result = await TestCoreAsync(connection, cancellationToken);
        await store.RecordMcpConnectAsync(connection.Id, DateTimeOffset.UtcNow, result.Code, CancellationToken.None);
        await AuditAsync(NhAssistantAuditEventKind.AdminHttpConnectionTested, connection.Id, actorId, result.Code ?? TestOk, cancellationToken);
        return TaskResult<NhAssistantHttpConnectionTestResultDto>.Succeeded(result);
    }

    /// <summary>
    /// The harmless request of a test: <c>GET</c> of the base address with the connection's credential, its body
    /// left unread. A connection whose mode the code no longer allows is not contacted.
    /// </summary>
    private async Task<NhAssistantHttpConnectionTestResultDto> TestCoreAsync(AssistantMcpServer connection, CancellationToken cancellationToken)
    {
        if (!registration.AllowsAuthMode(connection.AuthMode))
        {
            return new NhAssistantHttpConnectionTestResultDto(false, NhAssistantHttpCodes.AuthModeNotAllowed, null);
        }

        var answered = await client.SendAsync(
            connection,
            new NhAssistantHttpRequest(HttpMethod.Get, string.Empty, [], null),
            NhAssistantMcpCredentialSubject.Request,
            cancellationToken,
            readBody: false);
        if (!answered.Success)
        {
            return new NhAssistantHttpConnectionTestResultDto(false, NhAssistantResults.CodeOf(answered, NhAssistantHttpCodes.Unreachable), null);
        }

        var status = answered.Data!.Status;
        // Any answer but a refused credential or a failing server shows that the connection works; a base address
        // without a page of its own may well answer 404.
        var ok = status is not (401 or 403) && status < 500;
        return new NhAssistantHttpConnectionTestResultDto(ok, ok ? null : NhAssistantHttpCodes.ErrorStatus, status);
    }

    /// <summary>
    /// The checks of a connection: a mode the code allows, a send tool of its own and a dropped individual decision
    /// only where the code allows them (AO-15), a base address without a query, fragment or user information, and
    /// the field rules of an MCP server's settings under the connections' own allowed hosts: the configured ones and
    /// those the application's host sources name now (AO-24).
    /// </summary>
    private async Task<TaskResult> ValidateAsync(
        NhAssistantMcpServerInput input,
        NhAssistantHttpConnectionRequest request,
        AssistantMcpServer? existing,
        CancellationToken cancellationToken)
    {
        var errors = new NhAssistantValidationErrors()
            .Require(
                // An unknown mode is the administration's authMode: invalid; a known one the code leaves out is not allowed.
                registration.AllowsAuthMode(input.AuthMode) || !modes.IsValid(input.AuthMode),
                "authMode",
                NhAssistantFieldErrors.NotAllowed)
            .Require(
                request.OwnSendTool != true || registration.SendToolPerConnection,
                "ownSendTool",
                NhAssistantFieldErrors.NotAllowed)
            .Require(
                request.OwnSendToolRequiresIndividualDecision != false || registration.SendToolWithoutIndividualDecision,
                "ownSendToolRequiresIndividualDecision",
                NhAssistantFieldErrors.NotAllowed)
            .Require(
                !Uri.TryCreate(input.Url?.Trim(), UriKind.Absolute, out var address)
                    || (address.Query.Length == 0 && address.Fragment.Length == 0 && address.UserInfo.Length == 0),
                "url",
                NhAssistantFieldErrors.Invalid);
        if (!errors.IsEmpty)
        {
            return errors.ToResult();
        }

        var validated = await administration.ValidateConnectionAsync(
            input,
            existing,
            (await hosts.AllowedHostsAsync(cancellationToken)).ToArray(),
            cancellationToken);
        if (NhAssistantResults.CodeOf(validated) == NhAssistantAdminErrorCodes.McpHostBlocked)
        {
            return TaskResult.Failed(NhAssistantHttpCodes.HostBlocked, "The connection's address is not allowed.");
        }
        return validated;
    }

    /// <summary>
    /// The administration's input of a request: the settings of an MCP server that a connection has, and none of
    /// those it has not, so the stored defaults of those stay.
    /// </summary>
    private static NhAssistantMcpServerInput InputOf(NhAssistantHttpConnectionRequest request)
    {
        return new NhAssistantMcpServerInput(
            request.Id ?? string.Empty,
            request.DisplayName ?? string.Empty,
            request.Url ?? string.Empty,
            request.AuthMode ?? string.Empty,
            string.IsNullOrWhiteSpace(request.HeaderName) ? null : request.HeaderName,
            request.Secret,
            null,
            request.IsEnabled)
        {
            UserName = request.UserName,
            SecretReference = request.SecretReference,
            ClientCertificateReference = request.ClientCertificateReference
        };
    }

    /// <summary>
    /// The settings of a send tool of its own (AO-15): a value the request leaves out keeps the stored one, which is
    /// off with each proposal decided on its own for a new connection.
    /// </summary>
    private static void ApplySendTool(AssistantMcpServer connection, NhAssistantHttpConnectionRequest request)
    {
        if (request.OwnSendTool is { } ownSendTool)
        {
            connection.OwnSendTool = ownSendTool;
        }
        if (request.OwnSendToolRequiresIndividualDecision is { } requiresIndividualDecision)
        {
            connection.OwnSendToolWithoutIndividualDecision = !requiresIndividualDecision;
        }
    }

    /// <summary>
    /// Lets this host's catalog of send tools read the connections at once after a change, so the next turn and
    /// decision here see it; other hosts read it within their check interval.
    /// </summary>
    private async Task ReloadSendToolsAsync()
    {
        if (services.GetService<NhAssistantHttpSendToolCatalog>() is { } catalog)
        {
            // The change is stored: a request that ends now does not stop this host from seeing it.
            await catalog.ReloadAsync(CancellationToken.None);
        }
    }

    private NhAssistantHttpConnectionDto ToDto(AssistantMcpServer connection)
    {
        return new NhAssistantHttpConnectionDto(
            connection.Id,
            connection.DisplayName,
            connection.Url,
            connection.AuthMode,
            connection.HeaderName,
            connection.ProtectedSecret is not null,
            connection.IsEnabled,
            connection.CreatedAt,
            connection.UpdatedAt)
        {
            UserName = connection.UserName,
            SecretReference = connection.SecretReference,
            ClientCertificateReference = connection.ClientCertificateReference,
            LastTestAt = connection.LastConnectAt,
            LastTestCode = connection.LastConnectCode,
            AuthModeAllowed = registration.AllowsAuthMode(connection.AuthMode),
            OwnSendTool = connection.OwnSendTool,
            OwnSendToolRequiresIndividualDecision = !connection.OwnSendToolWithoutIndividualDecision,
            OwnSendToolId = registration.OffersOwnSendTool(connection) ? NhAssistantHttpConnections.SendToolPrefix + connection.Id : null
        };
    }

    private async Task AuditAsync(NhAssistantAuditEventKind kind, string connectionId, string actorId, string? resultCode, CancellationToken cancellationToken)
    {
        var evt = new NhAssistantAuditEvent(kind, Guid.Empty, Guid.Empty, actorId, string.Empty, 0, DateTimeOffset.UtcNow)
        {
            ObjectId = connectionId,
            ResultCode = resultCode
        };
        foreach (var sink in _auditSinks)
        {
            await sink.RecordAsync(evt, cancellationToken);
        }
    }

    private static TaskResult<T> NotFound<T>()
    {
        return TaskResult<T>.Failed(NhAssistantHttpCodes.ConnectionNotFound, "The HTTP connection was not found.");
    }

    private static void ValidateActor(string actorId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actorId);
        if (actorId.Length > MaxActorIdLength)
        {
            throw new ArgumentOutOfRangeException(nameof(actorId), $"An actor id has at most {MaxActorIdLength} characters.");
        }
    }
}
