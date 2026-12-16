using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Runtime;
using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.Chat.AspNet.Mcp;

/// <summary>
/// Administrator input for an MCP server. <see cref="Secret"/>, <see cref="SecretReference"/> and
/// <see cref="ClientCertificateReference"/>: null keeps the stored value, an empty string clears it,
/// any other value replaces it; a stored secret and a reference exclude each other. Both are kept only
/// while the URL's origin, the authentication mode and the <c>api-key</c> header stay the same.
/// <see cref="HeadlessUse"/>, <see cref="Transport"/>, <see cref="UserName"/> and
/// <see cref="ElicitationWaitMinutes"/>: null keeps the stored value; a new server starts at
/// <see cref="NhAssistantMcpHeadlessUses.Never"/>, <see cref="NhAssistantMcpTransports.StreamableHttp"/>
/// and a wait of five minutes.
/// </summary>
internal sealed record NhAssistantMcpServerInput(
    string Id,
    string DisplayName,
    string Url,
    string AuthMode,
    string? HeaderName,
    string? Secret,
    string? RequiredPolicy,
    bool IsEnabled,
    string? HeadlessUse = null)
{
    public string? UserName { get; init; }

    public string? SecretReference { get; init; }

    public string? ClientCertificateReference { get; init; }

    public string? Transport { get; init; }

    /// <summary>For <c>oauth</c>: one of <see cref="NhAssistantMcpConnectionScopes"/>; null keeps the stored value.</summary>
    public string? ConnectionScope { get; init; }

    /// <summary>The OAuth settings of <c>oauth</c> and <c>oauth-client-credentials</c>; null keeps them.</summary>
    public NhAssistantMcpOAuthInput? OAuth { get; init; }

    /// <summary>The readers of the server; null keeps them, an empty list removes them all.</summary>
    public IReadOnlyList<NhAssistantMcpReaderInput>? Readers { get; init; }

    /// <summary>
    /// How long the server's request for input waits for the person, in whole minutes from 1 to 10;
    /// null keeps the stored value.
    /// </summary>
    public int? ElicitationWaitMinutes { get; init; }
}

/// <summary>
/// One reader of a server (<see cref="NhAssistantMcpReaders"/>): the media types it reads, the remote
/// name of a synced tool that turns a file into text, the highest classification, one of
/// <see cref="NhAssistantDataClassificationNames"/>, that may be sent to it, and its priority among the
/// MCP readers, higher first.
/// </summary>
internal sealed record NhAssistantMcpReaderInput(
    IReadOnlyList<string> MediaTypes,
    string? ToolName,
    string? MaxClassification,
    int Priority = 0);

/// <summary>
/// OAuth settings of a server. <see cref="ClientId"/>, <see cref="ClientSecret"/>,
/// <see cref="ClientSecretReference"/>, <see cref="Scopes"/> and <see cref="OrganizationAccountLabel"/>:
/// null keeps the stored value, an empty string clears it. <see cref="ConfirmAuthorization"/> runs
/// discovery again and pins the authorization server and resource it finds.
/// </summary>
internal sealed record NhAssistantMcpOAuthInput(
    string? ClientId,
    string? ClientSecret,
    string? ClientSecretReference,
    string? Scopes,
    string? OrganizationAccountLabel,
    bool ConfirmAuthorization);

internal sealed record NhAssistantMcpTestResult(bool Ok, string? Code, int? ToolCount);

/// <summary>
/// Manages MCP servers and their tools. Secrets are protected at rest and never returned, logged
/// or audited; every change is reported as a content-free audit event.
/// </summary>
internal sealed partial class NhAssistantMcpAdministration(
    NhAssistantAdminStore store,
    NhAssistantMcpSecretProtector secrets,
    NhAssistantMcpConnectionPlanner planner,
    NhAssistantMcpConnectionCache cache,
    NhAssistantMcpHostGuard guard,
    NhAssistantMcpSecretSource secretSource,
    NhAssistantMcpClientCertificates certificates,
    IAuthorizationPolicyProvider policies,
    IEnumerable<INhAssistantBusinessAuditSink> auditSinks,
    NhAssistantMcpDiscovery discovery,
    NhAssistantMcpOAuthStore oauthStore,
    NhAssistantMcpOAuthConnections oauthConnections,
    NhAssistantMcpAuthorizationFlows flows,
    NhAssistantMcpAuthModeCatalog modes,
    IOptionsMonitor<NhAssistantOptions> options,
    INhAssistantAgentRightsGate? rightsGate = null)
{
    public const string AdministratorReason = "administrator";
    public const string ServerChangedReason = "server-changed";

    /// <summary>The longest remote tool name a sync stores, as the tool table holds it.</summary>
    public const int MaxRemoteNameLength = 128;

    private readonly IReadOnlyList<INhAssistantBusinessAuditSink> _auditSinks = auditSinks.ToArray();

    public Task<IReadOnlyList<(AssistantMcpServer Server, IReadOnlyList<string> AgentIds)>> ListAsync(
        CancellationToken cancellationToken)
    {
        return store.ListMcpServersAsync(cancellationToken);
    }

    /// <summary>
    /// The refusal of <paramref name="change"/> by a person who may not change an agent's rights: a server's
    /// settings, connection and tools decide what the agents that have it can reach, and with whose credentials.
    /// </summary>
    private ValueTask<TaskResult?> CheckRightsAsync(string serverId, string change, string actorId, CancellationToken cancellationToken)
    {
        return rightsGate is null
            ? ValueTask.FromResult<TaskResult?>(null)
            : rightsGate.CheckAsync(serverId, [change], actorId, cancellationToken);
    }

    public async Task<TaskResult<AssistantMcpServer>> CreateAsync(
        NhAssistantMcpServerInput input,
        string actorId,
        CancellationToken cancellationToken)
    {
        var validation = await ValidateAsync(input, existing: null, cancellationToken);
        if (!validation.Success)
        {
            return TaskResult<AssistantMcpServer>.Failed(validation);
        }
        if (await CheckRightsAsync(input.Id, NhAssistantAgentRights.McpServer, actorId, cancellationToken) is { } rightsRefused)
        {
            return TaskResult<AssistantMcpServer>.Failed(rightsRefused);
        }
        var confirmation = await ConfirmAsync(input, existing: null, cancellationToken);
        if (!confirmation.Success)
        {
            return TaskResult<AssistantMcpServer>.Failed(confirmation);
        }
        var now = DateTimeOffset.UtcNow;
        var server = new AssistantMcpServer
        {
            Id = input.Id,
            CreatedAt = now,
            UpdatedAt = now
        };
        Apply(server, input);
        ApplyOAuth(server, input, confirmation.Data, actorId, now);
        if (!await store.AddMcpServerAsync(server, cancellationToken))
        {
            return TaskResult<AssistantMcpServer>.Failed(
                NhAssistantAdminErrorCodes.McpServerExists,
                "An MCP server with this id already exists.");
        }
        await AuditAsync(NhAssistantAuditEventKind.AdminMcpServerCreated, server.Id, actorId, cancellationToken);
        if (confirmation.Data is not null)
        {
            await AuditAsync(NhAssistantAuditEventKind.AdminMcpServerAuthorizationConfirmed, server.Id, actorId, cancellationToken);
        }
        return TaskResult<AssistantMcpServer>.Succeeded(server);
    }

    public async Task<TaskResult<AssistantMcpServer>> UpdateAsync(
        NhAssistantMcpServerInput input,
        string actorId,
        CancellationToken cancellationToken)
    {
        var existing = await store.FindMcpServerAsync(input.Id, NhAssistantMcpServerKinds.Mcp, cancellationToken);
        if (existing is null)
        {
            return NotFound<AssistantMcpServer>();
        }
        var validation = await ValidateAsync(input, existing, cancellationToken);
        if (!validation.Success)
        {
            return TaskResult<AssistantMcpServer>.Failed(validation);
        }
        if (await CheckRightsAsync(input.Id, NhAssistantAgentRights.McpServer, actorId, cancellationToken) is { } rightsRefused)
        {
            return TaskResult<AssistantMcpServer>.Failed(rightsRefused);
        }
        var confirmation = await ConfirmAsync(input, existing, cancellationToken);
        if (!confirmation.Success)
        {
            return TaskResult<AssistantMcpServer>.Failed(confirmation);
        }
        var now = DateTimeOffset.UtcNow;
        var updated = await store.UpdateMcpServerAsync(input.Id, server =>
        {
            Apply(server, input);
            ApplyOAuth(server, input, confirmation.Data, actorId, now);
        }, cancellationToken);
        if (updated is null)
        {
            // Another administrator deleted the server meanwhile.
            return NotFound<AssistantMcpServer>();
        }
        await cache.InvalidateAsync(input.Id);
        await AuditAsync(NhAssistantAuditEventKind.AdminMcpServerUpdated, input.Id, actorId, cancellationToken);
        if (confirmation.Data is not null)
        {
            await AuditAsync(NhAssistantAuditEventKind.AdminMcpServerAuthorizationConfirmed, input.Id, actorId, cancellationToken);
        }
        if (NhAssistantMcpAuthModes.IsOAuth(existing.AuthMode) && OAuthChanged(existing, updated))
        {
            // D18: tokens of another address, issuer, scope set or client are not used again.
            await oauthConnections
                .DisconnectAsync(existing, null, null, ServerChangedReason, actorId, cancellationToken);
        }
        else if (confirmation.Data is not null)
        {
            // Confirming the same authorization server again lifts a suspension after a challenge.
            await oauthStore
                .SetServerConnectionStatusAsync(input.Id, NhAssistantMcpConnectionStatuses.Active, NhAssistantMcpConnectionStatuses.IssuerChanged, now, cancellationToken);
        }
        return TaskResult<AssistantMcpServer>.Succeeded(updated);
    }

    /// <summary>
    /// Changes only whether the server's tools serve runs without a person (<c>headlessUse</c>), checked as
    /// the server editor's save checks that field: a valid value that fits the server's authentication mode
    /// and connection scope. Every other setting, the connection and the secret stay as they are, also when
    /// another administrator changed them meanwhile, because only this one column is written, and only while
    /// the authentication mode and connection scope it was checked against are still stored: after a change
    /// of them meanwhile it is checked once more against the new ones. Audited as
    /// <see cref="NhAssistantAuditEventKind.AdminMcpServerUpdated"/>.
    /// </summary>
    public async Task<TaskResult<AssistantMcpServer>> SetHeadlessUseAsync(
        string id,
        string headlessUse,
        string actorId,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(headlessUse);
        // Never using a server without a person only takes something away.
        if (headlessUse != NhAssistantMcpHeadlessUses.Never
            && await CheckRightsAsync(id, NhAssistantAgentRights.HeadlessUse, actorId, cancellationToken) is { } rightsRefused)
        {
            return TaskResult<AssistantMcpServer>.Failed(rightsRefused);
        }

        AssistantMcpServer? updated = null;
        for (var attempt = 0; attempt < 2 && updated is null; attempt++)
        {
            var existing = await store.FindMcpServerAsync(id, NhAssistantMcpServerKinds.Mcp, cancellationToken);
            if (existing is null)
            {
                return NotFound<AssistantMcpServer>();
            }
            if (!NhAssistantMcpHeadlessUses.IsValid(headlessUse)
                || !modes.FitsHeadlessUse(headlessUse, existing.AuthMode, existing.ConnectionScope))
            {
                return TaskResult<AssistantMcpServer>.Failed(NhAssistantValidationErrors.Failed("headlessUse", NhAssistantFieldErrors.Invalid));
            }
            if (await store.SetMcpHeadlessUseAsync(id, headlessUse, existing.AuthMode, existing.ConnectionScope, cancellationToken))
            {
                updated = await store.FindMcpServerAsync(id, NhAssistantMcpServerKinds.Mcp, cancellationToken);
            }
        }
        if (updated is null)
        {
            // Deleted meanwhile, or its authentication changed twice while this was checked.
            return await store.FindMcpServerAsync(id, NhAssistantMcpServerKinds.Mcp, cancellationToken) is null
                ? NotFound<AssistantMcpServer>()
                : TaskResult<AssistantMcpServer>.Failed(NhAssistantAdminErrorCodes.VersionConflict, "The server was changed by someone else.");
        }
        await cache.InvalidateAsync(id);
        await AuditAsync(NhAssistantAuditEventKind.AdminMcpServerUpdated, id, actorId, cancellationToken);
        return TaskResult<AssistantMcpServer>.Succeeded(updated);
    }

    public async Task<TaskResult> DeleteAsync(string id, string actorId, CancellationToken cancellationToken)
    {
        // An HTTP connection shares the table but is no MCP server: this route never removes one.
        var existing = await store.FindMcpServerAsync(id, NhAssistantMcpServerKinds.Mcp, cancellationToken);
        if (existing is null)
        {
            return TaskResult.Failed(NhAssistantAdminErrorCodes.McpServerNotFound, "The MCP server was not found.");
        }
        if (NhAssistantMcpAuthModes.IsOAuth(existing.AuthMode))
        {
            // Revoke at the authorization server before the rows go with the server.
            await oauthConnections
                .DisconnectAsync(existing, null, null, AdministratorReason, actorId, cancellationToken);
        }
        if (!await store.DeleteMcpServerAsync(id, cancellationToken))
        {
            return TaskResult.Failed(NhAssistantAdminErrorCodes.McpServerNotFound, "The MCP server was not found.");
        }
        await cache.InvalidateAsync(id);
        await AuditAsync(NhAssistantAuditEventKind.AdminMcpServerDeleted, id, actorId, cancellationToken);
        return TaskResult.Succeeded();
    }

    public Task<TaskResult<NhAssistantMcpTestResult>> TestAsync(string id, CancellationToken cancellationToken)
    {
        return TestAsync(id, null, cancellationToken);
    }

    /// <summary>
    /// Connects to a server and lists its tools. A server each person connects to is tested with the
    /// administrator's own connection, <paramref name="actorId"/>. Only a server with an organization
    /// credential records the outcome as its connection health; with a person's credential the
    /// outcome says nothing about the server for everyone else, as for the turns (D12).
    /// </summary>
    public async Task<TaskResult<NhAssistantMcpTestResult>> TestAsync(string id, string? actorId, CancellationToken cancellationToken)
    {
        var server = await store.FindMcpServerAsync(id, NhAssistantMcpServerKinds.Mcp, cancellationToken);
        if (server is null)
        {
            return NotFound<NhAssistantMcpTestResult>();
        }
        var lease = await ConnectAsync(server, actorId, cancellationToken);
        if (!lease.Success)
        {
            var code = NhAssistantResults.CodeOf(lease, NhAssistantAdminErrorCodes.McpUnreachable);
            await RecordConnectAsync(server, code);
            return TaskResult<NhAssistantMcpTestResult>.Succeeded(new NhAssistantMcpTestResult(false, code, null));
        }
        await using (lease.Data)
        {
            await RecordConnectAsync(server, null);
            return TaskResult<NhAssistantMcpTestResult>.Succeeded(new NhAssistantMcpTestResult(true, null, lease.Data.Tools.Count));
        }
    }

    /// <summary>
    /// Lists the remote tools and records them. New tools start disabled as mutations; a changed input
    /// schema disables a tool until an administrator activates it again. A tool whose settings were
    /// reviewed before any sync saw it becomes available with them, audited as
    /// <see cref="NhAssistantAuditEventKind.AdminMcpToolSeenAfterReview"/>.
    /// </summary>
    public async Task<TaskResult<IReadOnlyList<AssistantMcpTool>>> SyncAsync(
        string id,
        string actorId,
        CancellationToken cancellationToken)
    {
        var server = await store.FindMcpServerAsync(id, NhAssistantMcpServerKinds.Mcp, cancellationToken);
        if (server is null)
        {
            return NotFound<IReadOnlyList<AssistantMcpTool>>();
        }
        var lease = await ConnectAsync(server, actorId, cancellationToken);
        var sharedCredential = modes.IsOrganizationCredential(server.AuthMode, server.ConnectionScope);
        if (!lease.Success)
        {
            await store.UpdateMcpServerAsync(id, item =>
            {
                item.LastSyncAt = DateTimeOffset.UtcNow;
                item.LastSyncStatus = "failed";
                // A person's credential that failed says nothing about the server's health.
                if (sharedCredential)
                {
                    item.LastConnectAt = item.LastSyncAt;
                    item.LastConnectCode = NhAssistantResults.CodeOf(lease, NhAssistantAdminErrorCodes.McpUnreachable);
                }
            }, cancellationToken);
            return TaskResult<IReadOnlyList<AssistantMcpTool>>.Failed(lease);
        }

        NhAssistantMcpSyncResult synced;
        await using (lease.Data)
        {
            var discovered = lease.Data.Tools
                .GroupBy(tool => tool.Name, StringComparer.Ordinal)
                .Select(group => group.First())
                .Where(tool => tool.Name.Length <= MaxRemoteNameLength)
                .Select(tool => new AssistantMcpTool
                {
                    RemoteName = tool.Name,
                    LocalId = NhAssistantMcpToolSource.LocalId(id, tool.Name),
                    Description = Bound(tool.Description ?? string.Empty, 1_000),
                    InputSchemaHash = NhAssistantMcpToolSource.SchemaHash(tool),
                    ReadOnlyHint = tool.ProtocolTool.Annotations?.ReadOnlyHint
                })
                .ToArray();
            synced = await store.ApplySyncAsync(id, discovered, cancellationToken);
        }
        await store.UpdateMcpServerAsync(id, item =>
        {
            item.LastSyncAt = DateTimeOffset.UtcNow;
            item.LastSyncStatus = "ok";
            if (sharedCredential)
            {
                item.LastConnectAt = item.LastSyncAt;
                item.LastConnectCode = null;
            }
        }, cancellationToken);
        await cache.InvalidateAsync(id);
        await AuditAsync(NhAssistantAuditEventKind.AdminMcpServerSynced, id, actorId, cancellationToken);
        foreach (var tool in synced.FirstSeen.OrderBy(item => item.RemoteName, StringComparer.Ordinal))
        {
            // An enabled tool is offered from now on, with the schema this sync saw.
            await AuditToolAsync(NhAssistantAuditEventKind.AdminMcpToolSeenAfterReview, id, tool, actorId, cancellationToken);
        }

        return TaskResult<IReadOnlyList<AssistantMcpTool>>.Succeeded(synced.Tools);
    }

    public async Task<TaskResult<IReadOnlyList<AssistantMcpTool>>> ListToolsAsync(string id, CancellationToken cancellationToken)
    {
        if (await store.FindMcpServerAsync(id, NhAssistantMcpServerKinds.Mcp, cancellationToken) is null)
        {
            return NotFound<IReadOnlyList<AssistantMcpTool>>();
        }
        return TaskResult<IReadOnlyList<AssistantMcpTool>>.Succeeded(await store.ListMcpToolsAsync(id, cancellationToken));
    }

    /// <summary>
    /// Enables or disables a tool, sets its effect and its description override. A tool that no sync
    /// has seen yet, such as one of a server the host cannot reach yet, gets a row of its own with these
    /// settings, the status <c>missing</c> and no schema hash: no turn offers it until the first sync that
    /// sees it makes it <c>available</c> with them. Its remote name is checked as a sync takes one, and a
    /// name that differs only in case from a stored tool of the server is refused, because SQL Server
    /// compares the key without case.
    /// </summary>
    public async Task<TaskResult<AssistantMcpTool>> UpdateToolAsync(
        string serverId,
        string remoteName,
        bool isEnabled,
        string? effect,
        string? descriptionOverride,
        string actorId,
        CancellationToken cancellationToken)
    {
        var errors = new NhAssistantValidationErrors()
            .Require(effect is NhAssistantMcpToolEffects.ReadOnly or NhAssistantMcpToolEffects.Mutation, "effect", NhAssistantFieldErrors.Invalid)
            .Require(descriptionOverride is not { Length: > 1_000 }, "descriptionOverride", NhAssistantFieldErrors.TooLong);
        if (!errors.IsEmpty)
        {
            return TaskResult<AssistantMcpTool>.Failed(errors.ToResult());
        }

        // A disabled tool is offered to nobody, so disabling one stays open; enabling it needs the rights, with
        // whatever effect it was given meanwhile.
        if (isEnabled && await CheckRightsAsync(serverId, NhAssistantAgentRights.McpTool, actorId, cancellationToken) is { } rightsRefused)
        {
            return TaskResult<AssistantMcpTool>.Failed(rightsRefused);
        }

        var settings = new ToolSettings(isEnabled, effect!, string.IsNullOrWhiteSpace(descriptionOverride) ? null : descriptionOverride.Trim());
        for (var attempt = 0; ; attempt++)
        {
            if (await store.FindMcpServerAsync(serverId, NhAssistantMcpServerKinds.Mcp, cancellationToken) is null)
            {
                return NotFound<AssistantMcpTool>();
            }

            var tools = await store.ListMcpToolsAsync(serverId, cancellationToken);
            var current = tools.FirstOrDefault(tool => tool.RemoteName == remoteName);
            if (current is not null)
            {
                return await ChangeToolAsync(serverId, current, settings, actorId, cancellationToken);
            }

            var nameErrors = RemoteNameErrors(remoteName, tools);
            if (!nameErrors.IsEmpty)
            {
                return TaskResult<AssistantMcpTool>.Failed(nameErrors.ToResult());
            }

            var added = await store.AddMcpToolAwaitingSyncAsync(
                ToolAwaitingSync(serverId, remoteName, settings),
                NhAssistantMcpServerLimits.MaxToolsAwaitingSync,
                cancellationToken);
            switch (added.Outcome)
            {
                case NhAssistantStoreOutcome.Succeeded:
                    await AuditToolAsync(NhAssistantAuditEventKind.AdminMcpToolReviewedBeforeSync, serverId, added.Value!, actorId, cancellationToken);
                    return TaskResult<AssistantMcpTool>.Succeeded(added.Value!);
                case NhAssistantStoreOutcome.Rejected:
                    return TaskResult<AssistantMcpTool>.Failed(
                        NhAssistantErrorCodes.ConfigurationLimit,
                        $"A server has at most {NhAssistantMcpServerLimits.MaxToolsAwaitingSync} tools that no sync has seen.");
                case NhAssistantStoreOutcome.Conflict when attempt == 0:
                    // Another save stored the tool or removed the server first: read again.
                    continue;
                case NhAssistantStoreOutcome.Conflict:
                    return TaskResult<AssistantMcpTool>.Failed(NhAssistantValidationErrors.Failed("remoteName", NhAssistantFieldErrors.Invalid));
                default:
                    return NotFound<AssistantMcpTool>();
            }
        }
    }

    /// <summary>
    /// Changes the settings of a stored tool. A tool the server no longer lists cannot be enabled; one
    /// that no sync has seen yet can, and stays <c>missing</c> until a sync sees it.
    /// </summary>
    private async Task<TaskResult<AssistantMcpTool>> ChangeToolAsync(
        string serverId,
        AssistantMcpTool current,
        ToolSettings settings,
        string actorId,
        CancellationToken cancellationToken)
    {
        if (settings.IsEnabled && current.Status == NhAssistantMcpToolStatuses.Missing && !NhAssistantAdminStore.AwaitsSync(current))
        {
            return TaskResult<AssistantMcpTool>.Failed(
                NhAssistantAdminErrorCodes.McpToolDisabled,
                "A tool that the server no longer offers cannot be enabled.");
        }

        var updated = await store.UpdateMcpToolAsync(serverId, current.RemoteName, tool =>
        {
            tool.IsEnabled = settings.IsEnabled;
            tool.Effect = settings.Effect;
            tool.DescriptionOverride = settings.DescriptionOverride;
            if (settings.IsEnabled && !NhAssistantAdminStore.AwaitsSync(tool))
            {
                // Explicit re-activation accepts the current remote schema.
                tool.Status = NhAssistantMcpToolStatuses.Available;
            }
        }, cancellationToken);
        if (updated is null)
        {
            // The server and its tools were deleted meanwhile.
            return TaskResult<AssistantMcpTool>.Failed(NhAssistantAdminErrorCodes.McpToolNotFound, "The MCP tool was not found.");
        }

        await AuditAsync(NhAssistantAuditEventKind.AdminMcpToolUpdated, serverId + "/" + current.RemoteName, actorId, cancellationToken);
        return TaskResult<AssistantMcpTool>.Succeeded(updated);
    }

    /// <summary>
    /// The field errors of the remote name of a tool that no sync has seen yet, checked as a sync takes
    /// one: one to <see cref="MaxRemoteNameLength"/> characters (<c>remoteName: too-long</c>) without
    /// control characters (<c>remoteName: invalid</c>), and no other spelling of the name of a stored
    /// tool of the server (<c>remoteName: invalid</c>).
    /// </summary>
    private static NhAssistantValidationErrors RemoteNameErrors(string remoteName, IReadOnlyList<AssistantMcpTool> tools)
    {
        var blank = string.IsNullOrWhiteSpace(remoteName);
        return new NhAssistantValidationErrors()
            .Require(!blank, "remoteName", NhAssistantFieldErrors.Required)
            .Require(remoteName.Length <= MaxRemoteNameLength, "remoteName", NhAssistantFieldErrors.TooLong)
            .Require(blank || !remoteName.Any(char.IsControl), "remoteName", NhAssistantFieldErrors.Invalid)
            .Require(
                !tools.Any(tool => string.Equals(tool.RemoteName, remoteName, StringComparison.OrdinalIgnoreCase)),
                "remoteName",
                NhAssistantFieldErrors.Invalid);
    }

    /// <summary>
    /// The row of a tool that no sync has seen yet: its local id as a sync would name it, no server
    /// description or hint, and the reviewed settings.
    /// </summary>
    private static AssistantMcpTool ToolAwaitingSync(string serverId, string remoteName, ToolSettings settings)
    {
        return new AssistantMcpTool
        {
            ServerId = serverId,
            RemoteName = remoteName,
            LocalId = NhAssistantMcpToolSource.LocalId(serverId, remoteName),
            Description = string.Empty,
            IsEnabled = settings.IsEnabled,
            Effect = settings.Effect,
            DescriptionOverride = settings.DescriptionOverride,
            ReadOnlyHint = null
        };
    }

    /// <summary>
    /// A tool's content-free audit: the server and tool as <c>&lt;server&gt;/&lt;remote name&gt;</c>, and
    /// whether the tool is enabled (<c>enabled</c> or <c>disabled</c>).
    /// </summary>
    private async Task AuditToolAsync(
        NhAssistantAuditEventKind kind,
        string serverId,
        AssistantMcpTool tool,
        string actorId,
        CancellationToken cancellationToken)
    {
        var evt = new NhAssistantAuditEvent(kind, Guid.Empty, Guid.Empty, actorId, string.Empty, 0, DateTimeOffset.UtcNow)
        {
            ObjectId = serverId + "/" + tool.RemoteName,
            ResultCode = tool.IsEnabled ? NhAssistantMcpToolAudit.Enabled : NhAssistantMcpToolAudit.Disabled
        };
        foreach (var sink in _auditSinks)
        {
            await sink.RecordAsync(evt, cancellationToken);
        }
    }

    /// <summary>The reviewed settings of one tool.</summary>
    private sealed record ToolSettings(bool IsEnabled, string Effect, string? DescriptionOverride);

    private async Task<TaskResult<NhAssistantMcpLease>> ConnectAsync(AssistantMcpServer server, string? actorId, CancellationToken cancellationToken)
    {
        // A server each person connects to lists its tools with the administrator's own connection.
        var subject = NhAssistantMcpToolSource.IsPersonalOAuth(server) && actorId is not null
            ? new NhAssistantMcpCredentialSubject(false, actorId, NewHeap.Platform.AI.NhAiGrantSource.None, null)
            : NhAssistantMcpCredentialSubject.Request;
        var plan = await planner.PlanAsync(server, subject, cancellationToken);
        if (!plan.Success)
        {
            return TaskResult<NhAssistantMcpLease>.Failed(plan);
        }
        var perCall = plan.Data with { IsPerCaller = true, PersonalCacheKey = null };
        return await cache.ConnectAsync(server, perCall, bypassCache: true, cancellationToken);
    }

    /// <summary>
    /// Records the outcome of a connection as the server's health, only for a server whose
    /// connections share the organization's credential, the rule the turns follow as well.
    /// </summary>
    private async Task RecordConnectAsync(AssistantMcpServer server, string? code)
    {
        if (!modes.IsOrganizationCredential(server.AuthMode, server.ConnectionScope))
        {
            return;
        }
        await store.RecordMcpConnectAsync(server.Id, DateTimeOffset.UtcNow, code, CancellationToken.None);
    }

    /// <summary>
    /// Checks an HTTP connection (AO-8) with the field rules of an MCP server's settings: the id, the
    /// display name, the address, the authentication mode with its header, user name, secret or reference
    /// and client certificate, the stored secret kept only for the destination it was entered for. The
    /// address must use a host of <paramref name="allowedHosts"/>, which replaces the allowed hosts of MCP
    /// servers; a refused host fails with <see cref="NhAssistantAdminErrorCodes.McpHostBlocked"/>. The
    /// fields of an MCP server alone (readers, transport, headless use, the wait of requests for input and
    /// OAuth) are the caller's to leave out.
    /// </summary>
    internal Task<TaskResult> ValidateConnectionAsync(
        NhAssistantMcpServerInput input,
        AssistantMcpServer? existing,
        IList<string> allowedHosts,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(allowedHosts);
        return ValidateAsync(input, existing, cancellationToken, allowedHosts);
    }

    /// <summary>
    /// Writes a checked HTTP connection's settings onto its row as an MCP server's are written: the
    /// secret protected, a stored secret or reference cleared when its destination changed, and no OAuth
    /// settings.
    /// </summary>
    internal void ApplyConnection(AssistantMcpServer server, NhAssistantMcpServerInput input, string actorId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(server);
        ArgumentNullException.ThrowIfNull(input);
        Apply(server, input);
        ApplyOAuth(server, input, null, actorId, now);
    }

    /// <summary>
    /// The refusal of a change of an HTTP connection by a person who may not change an agent's rights
    /// (<c>UseAgentRightsPolicy</c>): a connection decides what agents with the HTTP tools can reach, as an
    /// MCP server's settings do. <see langword="null"/> when the change is allowed.
    /// </summary>
    internal ValueTask<TaskResult?> CheckConnectionRightsAsync(string connectionId, string actorId, CancellationToken cancellationToken)
    {
        return CheckRightsAsync(connectionId, NhAssistantAgentRights.McpServer, actorId, cancellationToken);
    }

    private async Task<TaskResult> ValidateAsync(
        NhAssistantMcpServerInput input,
        AssistantMcpServer? existing,
        CancellationToken cancellationToken,
        IList<string>? allowedHosts = null)
    {
        var headlessUse = input.HeadlessUse ?? existing?.HeadlessUse ?? NhAssistantMcpHeadlessUses.Never;
        var transport = input.Transport ?? existing?.Transport ?? NhAssistantMcpTransports.StreamableHttp;
        var userName = input.UserName ?? existing?.UserName;
        // A stored secret or reference serves only the destination it was entered for.
        var keepsSecret = existing is not null && !SecretDestinationChanged(existing, input);
        var reference = Effective(input.SecretReference, keepsSecret ? existing!.SecretReference : null);
        var certificate = Effective(input.ClientCertificateReference, existing?.ClientCertificateReference);
        var connectionScope = input.ConnectionScope ?? existing?.ConnectionScope ?? NhAssistantMcpConnectionScopes.Organization;
        var oauth = input.OAuth;
        var oauthScopes = Effective(oauth?.Scopes, existing?.OAuthScopes);
        var oauthClientId = Effective(oauth?.ClientId, existing?.OAuthClientId);
        var oauthLabel = Effective(oauth?.OrganizationAccountLabel, existing?.OrganizationAccountLabel);
        var oauthReference = Effective(oauth?.ClientSecretReference, existing?.OAuthClientSecretReference);
        var urlValid = !string.IsNullOrWhiteSpace(input.Url)
            && Uri.TryCreate(input.Url, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);
        var errors = new NhAssistantValidationErrors()
            .Require(ServerIdPattern().IsMatch(input.Id ?? string.Empty), "id", NhAssistantFieldErrors.Invalid)
            .Require(input.Id is not { Length: > 40 }, "id", NhAssistantFieldErrors.TooLong)
            .Require(!string.IsNullOrWhiteSpace(input.DisplayName), "displayName", NhAssistantFieldErrors.Required)
            .Require(input.DisplayName is not { Length: > 200 }, "displayName", NhAssistantFieldErrors.TooLong)
            .Require(!string.IsNullOrWhiteSpace(input.Url), "url", NhAssistantFieldErrors.Required)
            .Require(input.Url is not { Length: > 2_048 }, "url", NhAssistantFieldErrors.TooLong)
            .Require(string.IsNullOrWhiteSpace(input.Url) || urlValid, "url", NhAssistantFieldErrors.Invalid)
            .Require(modes.IsValid(input.AuthMode), "authMode", NhAssistantFieldErrors.Invalid)
            .Require(
                input.AuthMode == NhAssistantMcpAuthModes.ApiKeyHeader
                    ? input.HeaderName is null || HeaderPattern().IsMatch(input.HeaderName)
                    : input.HeaderName is null,
                "headerName",
                NhAssistantFieldErrors.Invalid)
            .Require(input.Secret is not { Length: > 2_000 }, "secret", NhAssistantFieldErrors.TooLong)
            .Require(input.Secret is not { Length: > 0 } || input.SecretReference is not { Length: > 0 }, "secretReference", NhAssistantFieldErrors.Invalid)
            .Require(reference is null || NhAssistantMcpSecretReferences.TryParse(reference, out _, out _), "secretReference", NhAssistantFieldErrors.Invalid)
            .Require(
                input.AuthMode != NhAssistantMcpAuthModes.Basic || !string.IsNullOrWhiteSpace(userName),
                "userName",
                NhAssistantFieldErrors.Required)
            .Require(userName is not { Length: > 256 } && userName?.Contains(':', StringComparison.Ordinal) != true, "userName", NhAssistantFieldErrors.Invalid)
            .Require(certificate is null || NhAssistantMcpClientCertificates.IsValidName(certificate), "clientCertificateReference", NhAssistantFieldErrors.Invalid)
            .Require(NhAssistantMcpTransports.IsValid(transport), "transport", NhAssistantFieldErrors.Invalid)
            .Require(NhAssistantMcpConnectionScopes.IsValid(connectionScope), "connectionScope", NhAssistantFieldErrors.Invalid)
            .Require(input.AuthMode == NhAssistantMcpAuthModes.OAuth || connectionScope == NhAssistantMcpConnectionScopes.Organization, "connectionScope", NhAssistantFieldErrors.Invalid)
            .Require(NhAssistantMcpScopes.IsValid(oauthScopes), "oauth.scopes", NhAssistantFieldErrors.Invalid)
            .Require(oauthClientId is not { Length: > 512 }, "oauth.clientId", NhAssistantFieldErrors.TooLong)
            .Require(oauth?.ClientSecret is not { Length: > 2_000 }, "oauth.clientSecret", NhAssistantFieldErrors.TooLong)
            .Require(oauth?.ClientSecret is not { Length: > 0 } || oauth.ClientSecretReference is not { Length: > 0 }, "oauth.clientSecretReference", NhAssistantFieldErrors.Invalid)
            .Require(oauthReference is null || NhAssistantMcpSecretReferences.TryParse(oauthReference, out _, out _), "oauth.clientSecretReference", NhAssistantFieldErrors.Invalid)
            .Require(oauthLabel is not { Length: > 200 }, "oauth.organizationAccountLabel", NhAssistantFieldErrors.TooLong)
            .Require(
                input.AuthMode != NhAssistantMcpAuthModes.OAuth || connectionScope != NhAssistantMcpConnectionScopes.Organization || !string.IsNullOrWhiteSpace(oauthLabel),
                "oauth.organizationAccountLabel",
                NhAssistantFieldErrors.Required)
            .Require(input.AuthMode != NhAssistantMcpAuthModes.OAuthClientCredentials || !string.IsNullOrWhiteSpace(oauthClientId), "oauth.clientId", NhAssistantFieldErrors.Required)
            .Require(input.RequiredPolicy is not { Length: 0 or > 256 }, "requiredPolicy", NhAssistantFieldErrors.Invalid)
            .Require(
                input.ElicitationWaitMinutes is not { } wait || NhAssistantElicitationLimits.IsValidWait(wait),
                "elicitationWaitMinutes",
                NhAssistantFieldErrors.Invalid)
            .Require(NhAssistantMcpHeadlessUses.IsValid(headlessUse), "headlessUse", NhAssistantFieldErrors.Invalid)
            .Require(
                !NhAssistantMcpHeadlessUses.IsValid(headlessUse)
                    || !modes.IsValid(input.AuthMode)
                    || modes.FitsHeadlessUse(headlessUse, input.AuthMode, connectionScope),
                "headlessUse",
                NhAssistantFieldErrors.Invalid);
        await ValidateReadersAsync(input.Readers, existing, errors, cancellationToken);
        if (!errors.IsEmpty)
        {
            return errors.ToResult();
        }
        var blocked = allowedHosts is null
            ? guard.CheckUri(new Uri(input.Url))
            : guard.CheckUri(new Uri(input.Url), allowedHosts, requireListed: true);
        if (blocked is not null)
        {
            return TaskResult.Failed(blocked, "The MCP server address is not allowed.");
        }
        if (NhAssistantMcpAuthModes.UsesSecret(input.AuthMode))
        {
            // A new stored secret replaces a reference, a new reference replaces a stored secret, and
            // another destination needs either again.
            var willHaveStoredSecret = input.Secret is null
                ? keepsSecret && existing!.ProtectedSecret is not null && input.SecretReference is not { Length: > 0 }
                : input.Secret.Length > 0;
            var willHaveReference = reference is not null && input.Secret is not { Length: > 0 };
            if (!willHaveStoredSecret && !willHaveReference)
            {
                return NhAssistantValidationErrors.Failed("secret", NhAssistantFieldErrors.Required);
            }
            if (willHaveReference)
            {
                var resolved = await secretSource.ResolveReferenceAsync(reference!, cancellationToken);
                if (!resolved.Success)
                {
                    return ReferenceFailure(resolved, "secretReference");
                }
            }
        }
        if (certificate is not null && !certificates.Load(certificate).Success)
        {
            // No configured certificate with a private key has that name.
            return NhAssistantValidationErrors.Failed("clientCertificateReference", NhAssistantFieldErrors.NotFound);
        }
        if (input.AuthMode == NhAssistantMcpAuthModes.OAuth && string.IsNullOrWhiteSpace(options.CurrentValue.Mcp.OAuth.RedirectUri))
        {
            return TaskResult.Failed(
                NhAssistantAdminErrorCodes.McpOAuthNotConfigured,
                "The host has no OAuth redirect URI.");
        }
        if (input.AuthMode == NhAssistantMcpAuthModes.OAuthClientCredentials)
        {
            // A confidential client: a stored secret, a reference or the client certificate.
            var willHaveSecret = oauth?.ClientSecret is null
                ? existing?.ProtectedOAuthClientSecret is not null && oauth?.ClientSecretReference is not { Length: > 0 }
                : oauth.ClientSecret.Length > 0;
            if (!willHaveSecret && oauthReference is null && certificate is null)
            {
                return NhAssistantValidationErrors.Failed("oauth.clientSecret", NhAssistantFieldErrors.Required);
            }
        }
        if (NhAssistantMcpAuthModes.IsOAuth(input.AuthMode)
            && oauthReference is not null
            && oauth?.ClientSecret is not { Length: > 0 })
        {
            var resolved = await secretSource.ResolveReferenceAsync(oauthReference, cancellationToken);
            if (!resolved.Success)
            {
                return ReferenceFailure(resolved, "oauth.clientSecretReference");
            }
        }
        if (input.RequiredPolicy is { } policy && await policies.GetPolicyAsync(policy) is null)
        {
            return NhAssistantValidationErrors.Failed("requiredPolicy", NhAssistantFieldErrors.NotFound);
        }
        return TaskResult.Succeeded();
    }

    /// <summary>
    /// The readers: at most <see cref="NhAssistantMcpReaders.MaxReaders"/> (<c>readers</c>,
    /// <c>too-long</c>), and per reader, named with its index such as <c>readers[0].toolName</c>: one
    /// to <see cref="NhAssistantMcpReaders.MaxMediaTypes"/> valid media types; a tool the
    /// administrator synced from the server, so a new server, which has no tools yet, gets its readers
    /// after a sync, and one reader per tool; a known classification; and a priority from
    /// <see cref="NhAssistantMcpReaders.MinPriority"/> to <see cref="NhAssistantMcpReaders.MaxPriority"/>.
    /// </summary>
    private async Task ValidateReadersAsync(
        IReadOnlyList<NhAssistantMcpReaderInput>? readers,
        AssistantMcpServer? existing,
        NhAssistantValidationErrors errors,
        CancellationToken cancellationToken)
    {
        if (readers is null || readers.Count == 0)
        {
            return;
        }
        if (readers.Count > NhAssistantMcpReaders.MaxReaders)
        {
            errors.Add("readers", NhAssistantFieldErrors.TooLong);
            return;
        }

        // A tool that no sync has seen yet has no schema a reader could be checked against.
        IReadOnlySet<string> synced = existing is null
            ? new HashSet<string>(StringComparer.Ordinal)
            : (await store.ListMcpToolsAsync(existing.Id, cancellationToken))
                .Where(tool => !NhAssistantAdminStore.AwaitsSync(tool))
                .Select(tool => tool.RemoteName)
                .ToHashSet(StringComparer.Ordinal);
        var readTools = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < readers.Count; index++)
        {
            ValidateReader(readers[index], $"readers[{index}].", synced, readTools, errors);
        }
    }

    private static void ValidateReader(
        NhAssistantMcpReaderInput reader,
        string prefix,
        IReadOnlySet<string> synced,
        HashSet<string> readTools,
        NhAssistantValidationErrors errors)
    {
        var mediaTypes = reader.MediaTypes.Select(NhAiMediaTypes.Normalize).ToArray();
        var toolName = reader.ToolName;
        var toolNameValid = !string.IsNullOrWhiteSpace(toolName)
            && toolName.Length <= NhAssistantMcpReaders.MaxToolNameLength
            && !toolName.Any(char.IsControl);
        errors
            .Require(mediaTypes.Length > 0, prefix + "mediaTypes", NhAssistantFieldErrors.Required)
            .Require(mediaTypes.All(mediaType => mediaType is not null), prefix + "mediaTypes", NhAssistantFieldErrors.Invalid)
            .Require(mediaTypes.Distinct(StringComparer.Ordinal).Count() <= NhAssistantMcpReaders.MaxMediaTypes, prefix + "mediaTypes", NhAssistantFieldErrors.TooLong)
            .Require(!string.IsNullOrWhiteSpace(toolName), prefix + "toolName", NhAssistantFieldErrors.Required)
            .Require(string.IsNullOrWhiteSpace(toolName) || toolNameValid, prefix + "toolName", NhAssistantFieldErrors.Invalid)
            .Require(reader.MaxClassification is not null, prefix + "maxClassification", NhAssistantFieldErrors.Required)
            .Require(
                reader.MaxClassification is null || NhAssistantDataClassificationNames.TryParse(reader.MaxClassification, out _),
                prefix + "maxClassification",
                NhAssistantFieldErrors.Invalid)
            .Require(
                reader.Priority is >= NhAssistantMcpReaders.MinPriority and <= NhAssistantMcpReaders.MaxPriority,
                prefix + "priority",
                NhAssistantFieldErrors.Invalid);
        if (!toolNameValid)
        {
            return;
        }

        if (!readTools.Add(toolName!))
        {
            // A second reader of the same tool.
            errors.Add(prefix + "toolName", NhAssistantFieldErrors.Invalid);
        }
        else if (!synced.Contains(toolName!))
        {
            errors.Add(prefix + "toolName", NhAssistantFieldErrors.NotFound);
        }
    }

    private void Apply(AssistantMcpServer server, NhAssistantMcpServerInput input)
    {
        if (SecretDestinationChanged(server, input))
        {
            // The stored secret and reference never follow the server to another origin, mode or
            // header; the input names them again, or the server has none.
            server.ProtectedSecret = null;
            server.SecretReference = null;
        }
        if (input.Readers is { } readers)
        {
            ApplyReaders(server, readers);
        }
        server.DisplayName = input.DisplayName.Trim();
        server.Url = input.Url.Trim();
        server.AuthMode = input.AuthMode;
        server.HeaderName = input.AuthMode == NhAssistantMcpAuthModes.ApiKeyHeader
            ? input.HeaderName ?? NhAssistantMcpConnectionPlanner.DefaultApiKeyHeader
            : null;
        server.RequiredPolicy = string.IsNullOrWhiteSpace(input.RequiredPolicy) ? null : input.RequiredPolicy;
        server.IsEnabled = input.IsEnabled;
        if (input.HeadlessUse is not null)
        {
            server.HeadlessUse = input.HeadlessUse;
        }
        if (input.Transport is not null)
        {
            server.Transport = input.Transport;
        }
        if (input.ElicitationWaitMinutes is { } wait)
        {
            server.ElicitationWaitMinutes = wait;
        }
        server.UserName = input.AuthMode == NhAssistantMcpAuthModes.Basic
            ? (input.UserName ?? server.UserName)?.Trim()
            : null;
        server.ClientCertificateReference = Effective(input.ClientCertificateReference, server.ClientCertificateReference);
        if (!NhAssistantMcpAuthModes.UsesSecret(input.AuthMode))
        {
            server.ProtectedSecret = null;
            server.SecretReference = null;
            return;
        }
        if (input.Secret is { Length: > 0 })
        {
            server.ProtectedSecret = secrets.Protect(input.Secret);
            server.SecretReference = null;
        }
        else if (input.Secret is not null)
        {
            server.ProtectedSecret = null;
        }
        if (input.SecretReference is { Length: > 0 })
        {
            server.SecretReference = input.SecretReference;
            server.ProtectedSecret = null;
        }
        else if (input.SecretReference is not null)
        {
            server.SecretReference = null;
        }
    }

    /// <summary>
    /// Whether the stored secret of <paramref name="server"/> would go somewhere else with
    /// <paramref name="input"/>: to another origin (scheme, host and port) of the URL, in another
    /// authentication mode or, for <c>api-key</c>, in another header. The stored secret and reference
    /// are then cleared, and the input has to give them again.
    /// </summary>
    private static bool SecretDestinationChanged(AssistantMcpServer server, NhAssistantMcpServerInput input)
    {
        if (!string.Equals(server.AuthMode, input.AuthMode, StringComparison.Ordinal))
        {
            return true;
        }
        if (!Uri.TryCreate(server.Url, UriKind.Absolute, out var before)
            || !Uri.TryCreate(input.Url?.Trim(), UriKind.Absolute, out var after)
            || !string.Equals(before.GetLeftPart(UriPartial.Authority), after.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return input.AuthMode == NhAssistantMcpAuthModes.ApiKeyHeader
            && !string.Equals(
                server.HeaderName ?? NhAssistantMcpConnectionPlanner.DefaultApiKeyHeader,
                input.HeaderName ?? NhAssistantMcpConnectionPlanner.DefaultApiKeyHeader,
                StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Replaces the server's readers with the validated input, their media types normalized and each
    /// once. The reader of a tool that stays is changed in place; an empty input removes every reader.
    /// </summary>
    private static void ApplyReaders(AssistantMcpServer server, IReadOnlyList<NhAssistantMcpReaderInput> readers)
    {
        var tools = readers.Select(reader => reader.ToolName!).ToHashSet(StringComparer.Ordinal);
        server.Readers.RemoveAll(reader => !tools.Contains(reader.ToolName));
        foreach (var input in readers)
        {
            var reader = server.Readers.FirstOrDefault(item => string.Equals(item.ToolName, input.ToolName, StringComparison.Ordinal));
            if (reader is null)
            {
                reader = new AssistantMcpReader { ServerId = server.Id, ToolName = input.ToolName! };
                server.Readers.Add(reader);
            }

            reader.MediaTypes = string.Join(' ', input.MediaTypes
                .Select(NhAiMediaTypes.Normalize)
                .OfType<string>()
                .Distinct(StringComparer.Ordinal));
            reader.MaxClassification = input.MaxClassification!;
            reader.Priority = input.Priority;
        }
    }

    /// <summary>
    /// Discovery for an OAuth server when the administrator confirms it, or when its address changed:
    /// the protected resource and authorization server are found again and pinned (D8). A server whose
    /// confirmed authorization server stays valid needs no discovery.
    /// </summary>
    private async Task<TaskResult<NhAssistantMcpDiscoveryResult?>> ConfirmAsync(
        NhAssistantMcpServerInput input,
        AssistantMcpServer? existing,
        CancellationToken cancellationToken)
    {
        if (!NhAssistantMcpAuthModes.IsOAuth(input.AuthMode))
        {
            return TaskResult<NhAssistantMcpDiscoveryResult?>.Succeeded(null);
        }
        var urlChanged = existing is null || !string.Equals(existing.Url, input.Url.Trim(), StringComparison.Ordinal);
        var pinned = existing is not null
            && NhAssistantMcpAuthModes.IsOAuth(existing.AuthMode)
            && existing.AuthorizationServerIssuer is not null
            && existing.ResourceUri is not null
            && existing.AuthorizationConfirmedAt is not null;
        if (input.OAuth?.ConfirmAuthorization != true)
        {
            return pinned && !urlChanged
                ? TaskResult<NhAssistantMcpDiscoveryResult?>.Succeeded(null)
                : TaskResult<NhAssistantMcpDiscoveryResult?>.Failed(NhAssistantValidationErrors.Failed("oauth.confirmAuthorization", NhAssistantFieldErrors.Required));
        }
        var discovered = await discovery.DiscoverAsync(input.Url.Trim(), urlChanged ? null : existing?.AuthorizationServerIssuer, cancellationToken);
        if (!discovered.Success)
        {
            return TaskResult<NhAssistantMcpDiscoveryResult?>.Failed((TaskResult)discovered);
        }
        var metadata = discovered.Data!.AuthorizationServer;
        if (input.AuthMode == NhAssistantMcpAuthModes.OAuth)
        {
            if (metadata.AuthorizationEndpoint is null)
            {
                return TaskResult<NhAssistantMcpDiscoveryResult?>.Failed(NhAssistantAdminErrorCodes.McpDiscoveryFailed, "The authorization server has no authorization endpoint.");
            }
            if (!metadata.SupportsS256)
            {
                return TaskResult<NhAssistantMcpDiscoveryResult?>.Failed(NhAssistantAdminErrorCodes.McpPkceUnsupported, "The authorization server does not support PKCE with S256.");
            }
        }
        else if (metadata.GrantTypes.Count > 0 && !metadata.GrantTypes.Contains("client_credentials", StringComparer.Ordinal))
        {
            return TaskResult<NhAssistantMcpDiscoveryResult?>.Failed(NhAssistantAdminErrorCodes.McpDiscoveryFailed, "The authorization server does not offer client credentials.");
        }
        return TaskResult<NhAssistantMcpDiscoveryResult?>.Succeeded(discovered.Data);
    }

    private void ApplyOAuth(
        AssistantMcpServer server,
        NhAssistantMcpServerInput input,
        NhAssistantMcpDiscoveryResult? confirmation,
        string actorId,
        DateTimeOffset now)
    {
        if (!NhAssistantMcpAuthModes.IsOAuth(input.AuthMode))
        {
            server.ConnectionScope = NhAssistantMcpConnectionScopes.Organization;
            server.ResourceUri = null;
            server.AuthorizationServerIssuer = null;
            server.OAuthScopes = null;
            server.OAuthClientId = null;
            server.ProtectedOAuthClientSecret = null;
            server.OAuthClientSecretReference = null;
            server.OrganizationAccountLabel = null;
            server.AuthorizationConfirmedAt = null;
            server.AuthorizationConfirmedBy = null;
            return;
        }
        server.ConnectionScope = input.AuthMode == NhAssistantMcpAuthModes.OAuthClientCredentials
            ? NhAssistantMcpConnectionScopes.Organization
            : input.ConnectionScope ?? server.ConnectionScope;
        var oauth = input.OAuth;
        server.OAuthScopes = NhAssistantMcpScopes.Join(NhAssistantMcpScopes.Split(Effective(oauth?.Scopes, server.OAuthScopes)));
        server.OAuthClientId = Effective(oauth?.ClientId, server.OAuthClientId)?.Trim();
        server.OrganizationAccountLabel = input.AuthMode == NhAssistantMcpAuthModes.OAuth && server.ConnectionScope == NhAssistantMcpConnectionScopes.Organization
            ? Effective(oauth?.OrganizationAccountLabel, server.OrganizationAccountLabel)?.Trim()
            : null;
        if (oauth?.ClientSecret is { Length: > 0 })
        {
            server.ProtectedOAuthClientSecret = secrets.Protect(oauth.ClientSecret);
            server.OAuthClientSecretReference = null;
        }
        else if (oauth?.ClientSecret is not null)
        {
            server.ProtectedOAuthClientSecret = null;
        }
        if (oauth?.ClientSecretReference is { Length: > 0 })
        {
            server.OAuthClientSecretReference = oauth.ClientSecretReference;
            server.ProtectedOAuthClientSecret = null;
        }
        else if (oauth?.ClientSecretReference is not null)
        {
            server.OAuthClientSecretReference = null;
        }
        if (server.OAuthClientId is null)
        {
            // A secret without a pre-registered client means nothing.
            server.ProtectedOAuthClientSecret = null;
            server.OAuthClientSecretReference = null;
        }
        if (confirmation is not null)
        {
            server.ResourceUri = confirmation.Resource;
            server.AuthorizationServerIssuer = confirmation.AuthorizationServer.Issuer;
            server.AuthorizationConfirmedAt = now;
            server.AuthorizationConfirmedBy = actorId;
        }
    }

    /// <summary>Whether a change makes the server's stored OAuth tokens unusable (D18).</summary>
    private static bool OAuthChanged(AssistantMcpServer before, AssistantMcpServer after)
    {
        return !string.Equals(before.Url, after.Url, StringComparison.Ordinal)
            || before.AuthMode != after.AuthMode
            || before.ConnectionScope != after.ConnectionScope
            || !string.Equals(before.AuthorizationServerIssuer, after.AuthorizationServerIssuer, StringComparison.Ordinal)
            || !string.Equals(before.OAuthScopes, after.OAuthScopes, StringComparison.Ordinal)
            || !string.Equals(before.OAuthClientId, after.OAuthClientId, StringComparison.Ordinal);
    }

    /// <summary>
    /// Discovery for a URL the administrator typed, without storing anything.
    /// </summary>
    public async Task<TaskResult<NhAssistantMcpDiscoveryResult>> DiscoverAsync(string url, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(url)
            || url.Length > 2_048
            || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return TaskResult<NhAssistantMcpDiscoveryResult>.Failed(NhAssistantValidationErrors.Failed("url", NhAssistantFieldErrors.Invalid));
        }
        if (guard.CheckUri(uri) is { } blocked)
        {
            return TaskResult<NhAssistantMcpDiscoveryResult>.Failed(blocked, "The MCP server address is not allowed.");
        }
        return await discovery.DiscoverAsync(url.Trim(), null, cancellationToken);
    }

    /// <summary>
    /// The organization's OAuth connection of a server as the server list shows it, or
    /// <see langword="null"/> when it has none.
    /// </summary>
    public Task<AssistantMcpConnection?> FindOrganizationConnectionAsync(string id, CancellationToken cancellationToken)
    {
        return FindConnectionAsync(id, NhAssistantMcpConnectionOwner.Organization, cancellationToken);
    }

    /// <summary>
    /// The owner's connection of a server when it holds tokens; a row that only keeps a person's
    /// consent to background use is no connection.
    /// </summary>
    private async Task<AssistantMcpConnection?> FindConnectionAsync(
        string id,
        NhAssistantMcpConnectionOwner owner,
        CancellationToken cancellationToken)
    {
        var connection = await oauthStore.FindConnectionAsync(id, owner.Kind, owner.ActorId, owner.TenantKey, cancellationToken);
        return connection?.Status is null ? null : connection;
    }

    /// <summary>
    /// The connection the administrator's connection endpoints act on, with the server: the
    /// organization's connection of an <c>oauth</c> or <c>oauth-client-credentials</c> server, and the
    /// administrator's own connection of a server each person connects to, as
    /// <see cref="AuthorizeOrganizationAsync"/> starts it. The connection is <see langword="null"/>
    /// when there is none yet; a server without OAuth fails with
    /// <see cref="NhAssistantAdminErrorCodes.McpConnectionNotSupported"/>.
    /// </summary>
    public async Task<TaskResult<(AssistantMcpServer Server, AssistantMcpConnection? Connection)>> GetConnectionAsync(
        string id,
        string actorId,
        CancellationToken cancellationToken)
    {
        var server = await store.FindMcpServerAsync(id, NhAssistantMcpServerKinds.Mcp, cancellationToken);
        if (server is null)
        {
            return NotFound<(AssistantMcpServer, AssistantMcpConnection?)>();
        }
        var owner = NhAssistantMcpConnectionRules.AdministeredConnection(server, actorId);
        if (!owner.Success)
        {
            return TaskResult<(AssistantMcpServer, AssistantMcpConnection?)>.Failed(owner);
        }
        var connection = await FindConnectionAsync(id, owner.Data!, cancellationToken);
        return TaskResult<(AssistantMcpServer, AssistantMcpConnection?)>.Succeeded((server, connection));
    }

    /// <summary>
    /// Starts the administrator's authorization of the organization connection, or of the
    /// administrator's own connection to a server each person connects to. A server without the
    /// OAuth authorization code flow fails with <see cref="NhAssistantAdminErrorCodes.McpConnectionNotSupported"/>.
    /// </summary>
    public async Task<TaskResult<NhAssistantMcpAuthorizationStart>> AuthorizeOrganizationAsync(
        string id,
        string actorId,
        string? returnUrl,
        CancellationToken cancellationToken)
    {
        var server = await store.FindMcpServerAsync(id, NhAssistantMcpServerKinds.Mcp, cancellationToken);
        if (server is null)
        {
            return NotFound<NhAssistantMcpAuthorizationStart>();
        }
        // The organization's account decides with whose credentials agents work; a person's own connection to a
        // server each person connects to lends nobody's rights.
        if (server.ConnectionScope == NhAssistantMcpConnectionScopes.Organization
            && await CheckRightsAsync(id, NhAssistantAgentRights.McpServer, actorId, cancellationToken) is { } rightsRefused)
        {
            return TaskResult<NhAssistantMcpAuthorizationStart>.Failed(rightsRefused);
        }
        var owner = NhAssistantMcpConnectionRules.AuthorizedConnection(server, actorId);
        if (!owner.Success)
        {
            return TaskResult<NhAssistantMcpAuthorizationStart>.Failed(owner);
        }
        // A server each person connects to: the administrator connects their own account, to test and
        // sync it before any agent offers it.
        return await flows.StartAsync(
            server,
            owner.Data!,
            actorId,
            allowBackgroundUse: false,
            returnUrl,
            cancellationToken);
    }

    /// <summary>
    /// Removes the connection <see cref="GetConnectionAsync"/> reads and revokes its tokens: the
    /// organization's, or the administrator's own of a server each person connects to.
    /// </summary>
    public async Task<TaskResult> DisconnectOrganizationAsync(string id, string actorId, CancellationToken cancellationToken)
    {
        var server = await store.FindMcpServerAsync(id, NhAssistantMcpServerKinds.Mcp, cancellationToken);
        if (server is null)
        {
            return TaskResult.Failed(NhAssistantAdminErrorCodes.McpServerNotFound, "The MCP server was not found.");
        }
        var owner = NhAssistantMcpConnectionRules.AdministeredConnection(server, actorId);
        if (!owner.Success)
        {
            return owner;
        }
        await oauthConnections.DisconnectAsync(
            server,
            owner.Data!.Kind,
            owner.Data.ActorId,
            AdministratorReason,
            actorId,
            cancellationToken);
        await cache.InvalidateAsync(id);
        return TaskResult.Succeeded();
    }

    /// <summary>
    /// The personal connections of a server per status. Only a server each person connects to has
    /// them; another fails with <see cref="NhAssistantAdminErrorCodes.McpConnectionNotSupported"/>.
    /// </summary>
    public async Task<TaskResult<IReadOnlyDictionary<string, int>>> SummarizePersonalConnectionsAsync(string id, CancellationToken cancellationToken)
    {
        var server = await store.FindMcpServerAsync(id, NhAssistantMcpServerKinds.Mcp, cancellationToken);
        if (server is null)
        {
            return NotFound<IReadOnlyDictionary<string, int>>();
        }
        var personal = NhAssistantMcpConnectionRules.PersonalConnections(server);
        if (!personal.Success)
        {
            return TaskResult<IReadOnlyDictionary<string, int>>.Failed(personal);
        }
        return TaskResult<IReadOnlyDictionary<string, int>>.Succeeded(
            await oauthStore
                .CountTokenConnectionsAsync(id, NhAssistantMcpConnectionOwners.User, cancellationToken));
    }

    /// <summary>
    /// Revokes every personal connection of a server each person connects to; each person connects
    /// again. Another server fails with <see cref="NhAssistantAdminErrorCodes.McpConnectionNotSupported"/>
    /// and nothing is audited.
    /// </summary>
    public async Task<TaskResult<int>> RevokePersonalConnectionsAsync(string id, string actorId, CancellationToken cancellationToken)
    {
        var server = await store.FindMcpServerAsync(id, NhAssistantMcpServerKinds.Mcp, cancellationToken);
        if (server is null)
        {
            return NotFound<int>();
        }
        var personal = NhAssistantMcpConnectionRules.PersonalConnections(server);
        if (!personal.Success)
        {
            return TaskResult<int>.Failed(personal);
        }
        var revoked = await oauthConnections.DisconnectAsync(
            server,
            NhAssistantMcpConnectionOwners.User,
            null,
            AdministratorReason,
            actorId,
            cancellationToken);
        await AuditAsync(NhAssistantAuditEventKind.AdminMcpConnectionsRevoked, id, actorId, cancellationToken);
        return TaskResult<int>.Succeeded(revoked);
    }

    /// <summary>
    /// Why a secret reference cannot be saved: a reference that names no available secret is the field
    /// error <c>not-found</c> at <paramref name="field"/>; a secret resolver that failed keeps its code
    /// (<see cref="NhAssistantAdminErrorCodes.McpSecretUnavailable"/>), because the reference may be right.
    /// </summary>
    private static TaskResult ReferenceFailure(TaskResult resolved, string field)
    {
        return NhAssistantResults.CodeOf(resolved) == NhAssistantAdminErrorCodes.McpSecretUnavailable
            ? resolved
            : NhAssistantValidationErrors.Failed(field, NhAssistantFieldErrors.NotFound);
    }

    /// <summary>
    /// The value after the input: null keeps the stored value and an empty string clears it.
    /// </summary>
    private static string? Effective(string? input, string? stored)
    {
        if (input is null)
        {
            return stored;
        }
        return input.Length == 0 ? null : input;
    }

    private async Task AuditAsync(NhAssistantAuditEventKind kind, string objectId, string actorId, CancellationToken cancellationToken)
    {
        await NhAssistantAdminAudit.RecordAsync(_auditSinks, kind, objectId, actorId, cancellationToken);
    }

    private static TaskResult<T> NotFound<T>()
    {
        return TaskResult<T>.Failed(NhAssistantAdminErrorCodes.McpServerNotFound, "The MCP server was not found.");
    }

    private static string Bound(string value, int maximum)
    {
        return value.Length <= maximum ? value : value[..maximum];
    }

    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex ServerIdPattern();

    [GeneratedRegex("^[A-Za-z0-9-]{1,128}$", RegexOptions.CultureInvariant)]
    private static partial Regex HeaderPattern();
}
