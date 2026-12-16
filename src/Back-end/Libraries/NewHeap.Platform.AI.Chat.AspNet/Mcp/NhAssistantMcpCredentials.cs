using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NewHeap.Platform.AI.AspNet;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Runtime;
using NewHeap.Platform.AI.Mcp;
using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.Chat.AspNet.Mcp;

/// <summary>
/// The headers that authenticate requests to an MCP server, and when they expire. It is held only
/// while requests are built and is never stored, logged or audited; <see cref="ToString"/> shows no
/// header value.
/// </summary>
public sealed class NhAssistantMcpCredential(IReadOnlyDictionary<string, string> headers, DateTimeOffset? expiresAt = null)
{
    /// <summary>No credential: the request is sent without authentication headers.</summary>
    public static NhAssistantMcpCredential None { get; } = new(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));

    /// <summary>The headers set on every request, replacing headers of the same name.</summary>
    public IReadOnlyDictionary<string, string> Headers { get; } = headers ?? throw new ArgumentNullException(nameof(headers));

    /// <summary>When a short-lived credential expires; <see langword="null"/> for one without expiry.</summary>
    public DateTimeOffset? ExpiresAt { get; } = expiresAt;

    /// <summary>An <c>Authorization: Bearer</c> credential.</summary>
    public static NhAssistantMcpCredential Bearer(string token, DateTimeOffset? expiresAt = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        return new NhAssistantMcpCredential(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["Authorization"] = "Bearer " + token },
            expiresAt);
    }

    public override string ToString()
    {
        return "NhAssistantMcpCredential { Headers = [redacted] }";
    }
}

/// <summary>
/// Whose credential a connection carries. In a person's request (<see cref="IsHeadless"/> false) it
/// is that person's own (<see cref="PersonActorId"/>, or <see langword="null"/> for an administrator's
/// test or sync); in a headless turn it is the person whose rights the run uses with
/// <see cref="PersonGrantSource"/> (<c>Delegated</c> for the initiator, <c>Accountable</c> for the account
/// the agent answers to), or nobody when the agent acts for itself.
/// </summary>
/// <param name="TenantId">The run's tenant, for providers that bind credentials to a tenant.</param>
public sealed record NhAssistantMcpCredentialSubject(
    bool IsHeadless,
    string? PersonActorId,
    NhAiGrantSource PersonGrantSource,
    string? TenantId)
{
    /// <summary>A person's request without a known person, such as an administrator's test.</summary>
    public static NhAssistantMcpCredentialSubject Request { get; } = new(false, null, NhAiGrantSource.None, null);
}

/// <summary>
/// Supplies the credential of one or more authentication modes of MCP servers (D1). The built-in modes
/// (<see cref="NhAssistantMcpAuthModes"/>) are providers of their own; an application adds a mode with
/// <see cref="NhAssistantMcpCredentialProviders.AddMcpCredentialProvider{TProvider}"/>, for example a
/// token exchange with its identity provider. The client asks for a credential before every HTTP
/// request, so a credential can change while a connection is cached. Expected refusals are failed
/// results with a stable code (<see cref="NhAssistantMcpCredentialProviders.Failed"/>); the request is
/// then not sent. Credentials never reach a log, an audit event or a response.
/// </summary>
public interface INhAssistantMcpCredentialProvider
{
    /// <summary>Whether the provider supplies the credential of servers with <paramref name="authMode"/>.</summary>
    bool Supports(string authMode);

    /// <summary>
    /// Whether <see cref="RenewAsync"/> can produce a new credential after the server answered
    /// <c>401</c>, or <c>403</c> with <c>insufficient_scope</c>. The request is then repeated once.
    /// </summary>
    bool CanRenew { get; }

    /// <summary>
    /// The credential of the next request to <paramref name="server"/> for <paramref name="subject"/>.
    /// Inside a governed tool call <see cref="NhAiMcpCallContext.Current"/> names the call.
    /// </summary>
    ValueTask<TaskResult<NhAssistantMcpCredential>> GetAsync(
        AssistantMcpServer server,
        NhAssistantMcpCredentialSubject subject,
        CancellationToken cancellationToken);

    /// <summary>
    /// A new credential after the server refused the last one with <paramref name="challenge"/>; only
    /// called when <see cref="CanRenew"/> is <see langword="true"/>.
    /// </summary>
    ValueTask<TaskResult<NhAssistantMcpCredential>> RenewAsync(
        AssistantMcpServer server,
        NhAssistantMcpCredentialSubject subject,
        NhAssistantMcpChallenge challenge,
        CancellationToken cancellationToken);

    /// <summary>
    /// Whether a governed call that the invocation gate authorized may carry this credential. A
    /// credential of the organization may usually serve every call; a person's credential only calls
    /// with that person's rights (<see cref="NhAssistantMcpCredentialProviders.AuthorizePersonalCall"/>).
    /// </summary>
    TaskResult AuthorizeCall(AssistantMcpServer server, NhAssistantMcpCredentialSubject subject, NhAiMcpCallContext call);
}

/// <summary>
/// The credential source of one connection: the provider of the server's mode, the server as it was
/// planned and the subject of the connection. The credential that planning obtained serves the
/// connection's first request that belongs to no tool call, so planning mints no credential that is
/// never sent.
/// </summary>
/// <param name="providerGate">
/// Serializes the calls to the providers of one scope: a turn connects to its servers at the same time,
/// and an application's provider may use a scoped <c>DbContext</c>.
/// </param>
internal sealed class NhAssistantMcpCredentialSource(
    INhAssistantMcpCredentialProvider provider,
    AssistantMcpServer server,
    NhAssistantMcpCredentialSubject subject,
    SemaphoreSlim? providerGate = null)
{
    /// <summary>A primed credential is not used when it expires sooner than this.</summary>
    internal static readonly TimeSpan PrimedValidity = TimeSpan.FromSeconds(30);

    private readonly SemaphoreSlim _providerGate = providerGate ?? new SemaphoreSlim(1, 1);
    private NhAssistantMcpCredential? _primed;

    public string ServerId => server.Id;

    public bool CanRenew => provider.CanRenew;

    /// <summary>
    /// Keeps the credential that planning obtained for the connection's first request outside a call.
    /// </summary>
    public void Prime(NhAssistantMcpCredential credential)
    {
        Volatile.Write(ref _primed, credential);
    }

    public async ValueTask<TaskResult<NhAssistantMcpCredential>> GetAsync(CancellationToken cancellationToken)
    {
        // A tool call always gets its own credential, which a delegated token binds to the invocation.
        if (NhAiMcpCallContext.Current is not { } call || !string.Equals(call.ServerId, server.Id, StringComparison.Ordinal))
        {
            var primed = Interlocked.Exchange(ref _primed, null);
            if (primed is not null && (primed.ExpiresAt is null || primed.ExpiresAt > DateTimeOffset.UtcNow + PrimedValidity))
            {
                return TaskResult<NhAssistantMcpCredential>.Succeeded(primed);
            }
        }

        await _providerGate.WaitAsync(cancellationToken);
        try
        {
            return await provider.GetAsync(server, subject, cancellationToken);
        }
        finally
        {
            _providerGate.Release();
        }
    }

    public async ValueTask<TaskResult<NhAssistantMcpCredential>> RenewAsync(NhAssistantMcpChallenge challenge, CancellationToken cancellationToken)
    {
        await _providerGate.WaitAsync(cancellationToken);
        try
        {
            return await provider.RenewAsync(server, subject, challenge, cancellationToken);
        }
        finally
        {
            _providerGate.Release();
        }
    }

    public TaskResult AuthorizeCall(NhAiMcpCallContext call)
    {
        return provider.AuthorizeCall(server, subject, call);
    }
}

/// <summary>
/// The secret of a server: the stored one, protected with Data Protection, or the value of its
/// reference (<see cref="NhAssistantMcpSecretReferences"/>), resolved for every request so that a
/// rotation applies at once. A stored secret that no longer decrypts fails with
/// <see cref="NhAssistantAdminErrorCodes.McpSecretUnreadable"/>, a reference that names nothing with
/// <see cref="NhAssistantAdminErrorCodes.McpSecretReferenceInvalid"/>, and a resolver that throws with
/// <see cref="NhAssistantAdminErrorCodes.McpSecretUnavailable"/>. Values never reach a log.
/// </summary>
internal sealed partial class NhAssistantMcpSecretSource(
    NhAssistantMcpSecretProtector protector,
    IEnumerable<NhAssistantMcpSecretResolverRegistration> registrations,
    IServiceProvider services,
    ILogger<NhAssistantMcpSecretSource> logger)
{
    private readonly NhAssistantMcpSecretResolverRegistration[] _registrations = registrations.ToArray();

    public async ValueTask<TaskResult<string>> ResolveAsync(AssistantMcpServer server, CancellationToken cancellationToken)
    {
        if (server.SecretReference is { } reference)
        {
            return await ResolveReferenceAsync(reference, cancellationToken);
        }
        return UnprotectStored(server.Id, server.ProtectedSecret);
    }

    /// <summary>
    /// A secret the server stores protected: its secret, or the client secret of its pre-registered
    /// OAuth client. A value the key ring no longer decrypts is logged as a warning and fails with
    /// <see cref="NhAssistantAdminErrorCodes.McpSecretUnreadable"/>: an administrator enters it again;
    /// the remote server is not to blame. A server without a stored value fails with
    /// <see cref="NhAssistantAdminErrorCodes.McpUnauthorized"/>.
    /// </summary>
    public TaskResult<string> UnprotectStored(string serverId, string? protectedSecret)
    {
        if (string.IsNullOrEmpty(protectedSecret))
        {
            return Failed(NhAssistantAdminErrorCodes.McpUnauthorized);
        }
        var secret = protector.Unprotect(protectedSecret);
        if (secret is null)
        {
            LogSecretUnreadable(logger, serverId);
            return Failed(NhAssistantAdminErrorCodes.McpSecretUnreadable);
        }
        return TaskResult<string>.Succeeded(secret);
    }

    public async ValueTask<TaskResult<string>> ResolveReferenceAsync(string reference, CancellationToken cancellationToken)
    {
        if (!NhAssistantMcpSecretReferences.TryParse(reference, out var prefix, out var name))
        {
            return Failed(NhAssistantAdminErrorCodes.McpSecretReferenceInvalid);
        }
        if (prefix == NhAssistantMcpSecretReferences.ConfigurationPrefix)
        {
            // A blank value or an unresolved ${...} reference counts as missing (fail closed).
            var configuration = services.GetService<Microsoft.Extensions.Configuration.IConfiguration>();
            var value = configuration is null
                ? null
                : NewHeap.Platform.Common.NhConfigurationSecrets.Read(configuration, NhAssistantMcpSecretReferences.ConfigurationSection + ":" + name);
            return value is null
                ? Failed(NhAssistantAdminErrorCodes.McpSecretReferenceInvalid)
                : TaskResult<string>.Succeeded(value);
        }

        var registration = _registrations.FirstOrDefault(item => item.Prefix == prefix);
        if (registration is null)
        {
            return Failed(NhAssistantAdminErrorCodes.McpSecretReferenceInvalid);
        }
        var resolver = (INhAssistantMcpSecretResolver)services.GetRequiredService(registration.ResolverType);
        TaskResult<string> resolved;
        try
        {
            resolved = await resolver.ResolveAsync(name, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException and not OutOfMemoryException)
        {
            // The secret store failed, not the reference: the next request may succeed.
            LogResolverFailed(logger, prefix, exception);
            return Failed(NhAssistantAdminErrorCodes.McpSecretUnavailable);
        }
        if (!resolved.Success || string.IsNullOrEmpty(resolved.Data))
        {
            LogReferenceNotResolved(logger, prefix, NhAssistantResults.CodeOf(resolved) ?? "empty");
            return Failed(NhAssistantAdminErrorCodes.McpSecretReferenceInvalid);
        }
        return TaskResult<string>.Succeeded(resolved.Data);
    }

    private static TaskResult<string> Failed(string code)
    {
        return TaskResult<string>.Failed(code, "The MCP secret is not available.");
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The MCP secret resolver for prefix {Prefix} failed.")]
    private static partial void LogResolverFailed(ILogger logger, string prefix, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "The MCP secret resolver for prefix {Prefix} has no value for a reference ({Code}).")]
    private static partial void LogReferenceNotResolved(ILogger logger, string prefix, string code);

    [LoggerMessage(Level = LogLevel.Warning, Message = "A stored secret of MCP server {ServerId} can no longer be decrypted, for example after the data protection keys changed; an administrator enters it again.")]
    private static partial void LogSecretUnreadable(ILogger logger, string serverId);
}

/// <summary>
/// The credential every caller shares: none, a bearer token, an API key header or basic
/// authentication, from the stored secret or its reference for each request.
/// </summary>
internal sealed class NhAssistantMcpStaticCredentialProvider(NhAssistantMcpSecretSource secrets) : INhAssistantMcpCredentialProvider
{
    public const string DefaultApiKeyHeader = "X-Api-Key";

    public bool CanRenew => false;

    public bool Supports(string authMode)
    {
        return authMode is NhAssistantMcpAuthModes.None or NhAssistantMcpAuthModes.Bearer or NhAssistantMcpAuthModes.ApiKeyHeader or NhAssistantMcpAuthModes.Basic;
    }

    public async ValueTask<TaskResult<NhAssistantMcpCredential>> GetAsync(
        AssistantMcpServer server,
        NhAssistantMcpCredentialSubject subject,
        CancellationToken cancellationToken)
    {
        if (server.AuthMode == NhAssistantMcpAuthModes.None)
        {
            return TaskResult<NhAssistantMcpCredential>.Succeeded(NhAssistantMcpCredential.None);
        }

        var secret = await secrets.ResolveAsync(server, cancellationToken);
        if (!secret.Success)
        {
            return NhAssistantMcpCredentialResults.Failed(NhAssistantResults.CodeOf(secret, NhAssistantAdminErrorCodes.McpUnauthorized));
        }

        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        switch (server.AuthMode)
        {
            case NhAssistantMcpAuthModes.Bearer:
                headers["Authorization"] = "Bearer " + secret.Data;
                break;
            case NhAssistantMcpAuthModes.Basic:
                // RFC 7617: user-id ":" password, UTF-8 and base64.
                headers["Authorization"] = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes((server.UserName ?? string.Empty) + ":" + secret.Data));
                break;
            default:
                headers[string.IsNullOrWhiteSpace(server.HeaderName) ? DefaultApiKeyHeader : server.HeaderName] = secret.Data!;
                break;
        }
        return TaskResult<NhAssistantMcpCredential>.Succeeded(new NhAssistantMcpCredential(headers));
    }

    public ValueTask<TaskResult<NhAssistantMcpCredential>> RenewAsync(
        AssistantMcpServer server,
        NhAssistantMcpCredentialSubject subject,
        NhAssistantMcpChallenge challenge,
        CancellationToken cancellationToken)
    {
        return ValueTask.FromResult(NhAssistantMcpCredentialResults.Failed(NhAssistantAdminErrorCodes.McpUnauthorized));
    }

    public TaskResult AuthorizeCall(AssistantMcpServer server, NhAssistantMcpCredentialSubject subject, NhAiMcpCallContext call)
    {
        return TaskResult.Succeeded();
    }
}

/// <summary>
/// A person's NewHeap token, sent only to hosts in <see cref="NhAssistantMcpOptions.ForwardUserTokenHosts"/>.
/// In a person's request it is the caller's own bearer. In a headless turn it is a delegated token
/// minted for each request for the person the run acts for, after that person's consent (checked
/// before the connection is planned): short-lived, marked with the invocation, bound to the server's
/// origin and refused when the host could accept it itself. Issuing is counted in
/// <see cref="NhAssistantMcpDelegatedTokenLedger"/>, which audits it once per turn. A call that the gate
/// authorized for anyone but that person is refused.
/// </summary>
internal sealed partial class NhAssistantMcpForwardedTokenCredentialProvider(
    IOptionsMonitor<NhAssistantOptions> options,
    IServiceProvider services,
    ILogger<NhAssistantMcpForwardedTokenCredentialProvider> logger) : INhAssistantMcpCredentialProvider
{
    public const string IssuedResult = "issued";

    private static readonly TimeSpan ExpiryTolerance = TimeSpan.FromSeconds(30);

    public bool CanRenew => false;

    public bool Supports(string authMode)
    {
        return authMode == NhAssistantMcpAuthModes.ForwardUserToken;
    }

    public async ValueTask<TaskResult<NhAssistantMcpCredential>> GetAsync(
        AssistantMcpServer server,
        NhAssistantMcpCredentialSubject subject,
        CancellationToken cancellationToken)
    {
        if (!IsAllowedHost(server))
        {
            return NhAssistantMcpCredentialResults.Failed(NhAssistantAdminErrorCodes.McpHostBlocked);
        }
        if (subject.IsHeadless)
        {
            return await IssueDelegatedTokenAsync(server, subject, cancellationToken);
        }

        var accessor = services.GetService<INhAiCallerCredentialAccessor>();
        var token = accessor is null ? null : await accessor.GetBearerTokenAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(token))
        {
            return NhAssistantMcpCredentialResults.Failed(NhAssistantAdminErrorCodes.McpUnauthorized);
        }
        return Bearer(token);
    }

    public ValueTask<TaskResult<NhAssistantMcpCredential>> RenewAsync(
        AssistantMcpServer server,
        NhAssistantMcpCredentialSubject subject,
        NhAssistantMcpChallenge challenge,
        CancellationToken cancellationToken)
    {
        return ValueTask.FromResult(NhAssistantMcpCredentialResults.Failed(NhAssistantAdminErrorCodes.McpUnauthorized));
    }

    public TaskResult AuthorizeCall(AssistantMcpServer server, NhAssistantMcpCredentialSubject subject, NhAiMcpCallContext call)
    {
        // A person's request: a chat call or a call with that person's delegated rights. A headless
        // turn: exactly the rights the token's person lends, never an agent grant or another person.
        var allowed = subject.IsHeadless
            ? call.Invocation.GrantSource == subject.PersonGrantSource
            : call.Invocation.GrantSource is NhAiGrantSource.None or NhAiGrantSource.Delegated;
        return allowed
            ? TaskResult.Succeeded()
            : TaskResult.Failed(
                NhAssistantAdminErrorCodes.McpCredentialMismatch,
                "The call was not authorized for the person whose token the connection carries.");
    }

    private async ValueTask<TaskResult<NhAssistantMcpCredential>> IssueDelegatedTokenAsync(
        AssistantMcpServer server,
        NhAssistantMcpCredentialSubject subject,
        CancellationToken cancellationToken)
    {
        var call = NhAiMcpCallContext.Current is { } current && current.ServerId == server.Id ? current : null;
        // Startup validates the lifetime; a value changed at runtime is refused, never stretched.
        var lifetime = options.CurrentValue.Mcp.ForwardedTokenLifetime;
        if (lifetime <= TimeSpan.Zero || lifetime > NhAiMcpDelegatedTokenDefaults.MaxLifetime)
        {
            LogLifetimeInvalid(logger, server.Id);
            return await RefuseAsync(server, subject, call, cancellationToken);
        }
        if (subject.PersonActorId is not { } person)
        {
            LogNoPerson(logger, server.Id);
            return await RefuseAsync(server, subject, call, cancellationToken);
        }
        if (!await services.IsDelegatedTokenRestrictionEnforcedAsync())
        {
            LogRestrictionMissing(logger, server.Id);
            return await RefuseAsync(server, subject, call, cancellationToken);
        }
        var issuer = services.GetService<INhAiMcpDelegatedTokenIssuer>();
        if (issuer is null)
        {
            LogIssuerMissing(logger, server.Id);
            return await RefuseAsync(server, subject, call, cancellationToken);
        }

        var marker = call?.Invocation.InvocationId.ToString("D") ?? "connection-" + Guid.NewGuid().ToString("N");
        var audience = NhAiMcpDelegatedTokenDefaults.AudienceOf(new Uri(server.Url));
        TaskResult<NhAiMcpDelegatedToken> issued;
        try
        {
            issued = await issuer.IssueAsync(
                new NhAiMcpDelegatedTokenRequest(person, audience, marker, lifetime)
                {
                    TenantId = subject.TenantId
                },
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException and not OutOfMemoryException)
        {
            // A failing or misconfigured issuer leaves this server out; operators find why in the log.
            LogIssuerFailed(logger, server.Id, exception);
            return await RefuseAsync(server, subject, call, cancellationToken);
        }
        if (!issued.Success)
        {
            LogTokenRefused(logger, server.Id, string.Join(",", issued.GetResultItems().Select(item => item.Name).Where(name => name.Length > 0)));
            return await RefuseAsync(server, subject, call, cancellationToken);
        }
        if (issued.Data is null || !IsBound(issued.Data.BearerToken, audience, marker, lifetime))
        {
            LogTokenUnbound(logger, server.Id);
            return await RefuseAsync(server, subject, call, cancellationToken);
        }
        Ledger.Record(server, subject, IssuedResult);
        return Bearer(issued.Data.BearerToken, issued.Data.ExpiresAt);
    }

    private NhAssistantMcpDelegatedTokenLedger Ledger => services.GetRequiredService<NhAssistantMcpDelegatedTokenLedger>();

    /// <summary>
    /// Whether the token is a JWT that carries exactly the requested marker and audience and expires
    /// within the requested lifetime. A token without them is never sent.
    /// </summary>
    internal static bool IsBound(string bearerToken, string audience, string marker, TimeSpan lifetime)
    {
        var handler = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler();
        if (string.IsNullOrWhiteSpace(bearerToken) || !handler.CanReadToken(bearerToken))
        {
            return false;
        }
        System.IdentityModel.Tokens.Jwt.JwtSecurityToken token;
        try
        {
            token = handler.ReadJwtToken(bearerToken);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return false;
        }
        var markers = token.Claims.Where(claim => claim.Type == NhAiMcpDelegatedTokenDefaults.MarkerClaimType).Select(claim => claim.Value).ToArray();
        var audiences = token.Claims.Where(claim => claim.Type == NhAiMcpDelegatedTokenDefaults.AudienceClaimType).Select(claim => claim.Value).ToArray();
        return markers.Length == 1
            && string.Equals(markers[0], marker, StringComparison.Ordinal)
            && audiences.Length == 1
            && string.Equals(audiences[0], audience, StringComparison.Ordinal)
            && token.Payload.Expiration is not null
            && token.ValidTo <= DateTime.UtcNow + lifetime + ExpiryTolerance;
    }

    private ValueTask<TaskResult<NhAssistantMcpCredential>> RefuseAsync(
        AssistantMcpServer server,
        NhAssistantMcpCredentialSubject subject,
        NhAiMcpCallContext? call,
        CancellationToken cancellationToken)
    {
        Ledger.Record(server, subject, NhAssistantAdminErrorCodes.McpDelegatedTokenUnavailable);
        return ValueTask.FromResult(NhAssistantMcpCredentialResults.Failed(NhAssistantAdminErrorCodes.McpDelegatedTokenUnavailable));
    }

    private static TaskResult<NhAssistantMcpCredential> Bearer(string token, DateTimeOffset? expiresAt = null)
    {
        return TaskResult<NhAssistantMcpCredential>.Succeeded(new NhAssistantMcpCredential(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Authorization"] = "Bearer " + token
            },
            expiresAt));
    }

    private bool IsAllowedHost(AssistantMcpServer server)
    {
        if (!Uri.TryCreate(server.Url, UriKind.Absolute, out var endpoint))
        {
            return false;
        }
        var host = endpoint.IdnHost.TrimEnd('.').ToLowerInvariant();
        return options.CurrentValue.Mcp.ForwardUserTokenHosts.Any(allowed =>
            string.Equals(allowed.Trim().TrimEnd('.'), host, StringComparison.OrdinalIgnoreCase));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "No delegated token is minted for MCP server {ServerId}: a JWT bearer scheme of the host does not restrict delegated tokens.")]
    private static partial void LogRestrictionMissing(ILogger logger, string serverId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No delegated token is minted for MCP server {ServerId}: the forwarded token lifetime is not longer than zero and at most 5 minutes.")]
    private static partial void LogLifetimeInvalid(ILogger logger, string serverId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No delegated token is minted for MCP server {ServerId}: the issuer failed.")]
    private static partial void LogIssuerFailed(ILogger logger, string serverId, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No delegated token is minted for MCP server {ServerId}: no INhAiMcpDelegatedTokenIssuer is registered; call AddNewHeapPlatformAIMcpDelegatedTokens.")]
    private static partial void LogIssuerMissing(ILogger logger, string serverId);

    [LoggerMessage(Level = LogLevel.Information, Message = "No delegated token is minted for MCP server {ServerId}: the turn acts for no person.")]
    private static partial void LogNoPerson(ILogger logger, string serverId);

    [LoggerMessage(Level = LogLevel.Information, Message = "No delegated token is minted for MCP server {ServerId}: the issuer refused ({Codes}).")]
    private static partial void LogTokenRefused(ILogger logger, string serverId, string codes);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No delegated token is sent to MCP server {ServerId}: the issuer returned a token without exactly the requested marker, audience and lifetime.")]
    private static partial void LogTokenUnbound(ILogger logger, string serverId);
}

/// <summary>
/// Counts the delegated MCP tokens of one service scope, a turn of a run or the execution of a
/// proposal, per server, person and outcome, and audits each count once as
/// <see cref="NhAssistantAuditEventKind.McpDelegatedTokenIssued"/> with
/// <see cref="NhAssistantAuditEvent.TokenCount"/> when the turn releases its MCP tools. Tokens never
/// reach the ledger.
/// </summary>
internal sealed class NhAssistantMcpDelegatedTokenLedger(IEnumerable<INhAssistantBusinessAuditSink> sinks)
{
    private readonly INhAssistantBusinessAuditSink[] _sinks = sinks.ToArray();
    private readonly Dictionary<(string ServerId, string PersonActorId, string ResultCode), Entry> _entries = [];
    private readonly Lock _gate = new();

    public void Record(AssistantMcpServer server, NhAssistantMcpCredentialSubject subject, string resultCode)
    {
        var key = (server.Id, subject.PersonActorId ?? string.Empty, resultCode);
        var turn = NhAssistantExecutionScope.CurrentTurn;
        lock (_gate)
        {
            if (_entries.TryGetValue(key, out var entry))
            {
                entry.Count++;
                return;
            }
            _entries[key] = new Entry
            {
                ConversationId = turn?.ConversationId ?? Guid.Empty,
                TurnId = turn?.TurnId ?? Guid.Empty,
                AgentId = turn?.Agent.Id ?? string.Empty,
                AgentVersion = turn?.Agent.Version ?? 0,
                Count = 1
            };
        }
    }

    /// <summary>Audits and clears the counts so far.</summary>
    public async Task FlushAsync(CancellationToken cancellationToken)
    {
        KeyValuePair<(string ServerId, string PersonActorId, string ResultCode), Entry>[] entries;
        lock (_gate)
        {
            entries = [.. _entries];
            _entries.Clear();
        }
        foreach (var (key, entry) in entries)
        {
            var evt = new NhAssistantAuditEvent(
                NhAssistantAuditEventKind.McpDelegatedTokenIssued,
                entry.ConversationId,
                entry.TurnId,
                key.PersonActorId,
                entry.AgentId,
                entry.AgentVersion,
                DateTimeOffset.UtcNow)
            {
                ObjectId = key.ServerId,
                ResultCode = key.ResultCode,
                TokenCount = entry.Count
            };
            foreach (var sink in _sinks)
            {
                await sink.RecordAsync(evt, cancellationToken);
            }
        }
    }

    private sealed class Entry
    {
        public Guid ConversationId { get; init; }

        public Guid TurnId { get; init; }

        public required string AgentId { get; init; }

        public int AgentVersion { get; init; }

        public int Count { get; set; }
    }
}

internal static class NhAssistantMcpCredentialResults
{
    public static TaskResult<NhAssistantMcpCredential> Failed(string code)
    {
        return TaskResult<NhAssistantMcpCredential>.Failed(code, "The MCP server cannot be contacted with this configuration.");
    }

}

/// <summary>
/// Authenticates every request of an MCP client: it checks the request target, the person a
/// governed call was authorized for and the credential, renews a renewable credential once after
/// <c>401</c> or <c>403 insufficient_scope</c> (step-up) and repeats the request once, and otherwise
/// turns <c>403 insufficient_scope</c> into its own code. Credentials never reach a log; failures
/// carry stable codes only. An HTTP connection passes its own <paramref name="allowedHosts"/>, which then
/// replace <see cref="NhAssistantMcpOptions.AllowedHosts"/> and must name the host.
/// </summary>
internal sealed class NhAssistantMcpCredentialHandler(
    NhAssistantMcpCredentialSource credentials,
    Uri endpoint,
    NhAssistantMcpHostGuard guard,
    IList<string>? allowedHosts = null) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        try
        {
            var (response, renewed) = await SendCoreAsync(request, cancellationToken);
            NhAssistantMcpMetrics.Request(OutcomeOf(response, renewed));
            return response;
        }
        catch (NhAssistantMcpException exception)
        {
            NhAssistantMcpMetrics.Request(exception.Code);
            throw;
        }
    }

    /// <summary>The metric outcome of a response: ok, renewed, or http- and its status.</summary>
    private static string OutcomeOf(HttpResponseMessage response, bool renewed)
    {
        if (!response.IsSuccessStatusCode)
        {
            return "http-" + ((int)response.StatusCode).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        return renewed ? NhAssistantMcpMetrics.Renewed : NhAssistantMcpMetrics.Ok;
    }

    private async Task<(HttpResponseMessage Response, bool Renewed)> SendCoreAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        if (guard.CheckRequest(request.RequestUri, endpoint, allowedHosts) is { } blocked)
        {
            throw new NhAssistantMcpException(blocked, "The MCP request target is not allowed.") { ToolNotRun = true };
        }
        if (NhAiMcpCallContext.Current is { } call
            && string.Equals(call.ServerId, credentials.ServerId, StringComparison.Ordinal)
            && credentials.AuthorizeCall(call) is { Success: false } refused)
        {
            throw new NhAssistantMcpException(
                NhAssistantResults.CodeOf(refused, NhAssistantAdminErrorCodes.McpCredentialMismatch),
                "The MCP call may not carry this credential.")
            {
                ToolNotRun = true
            };
        }

        // A credential that cannot be obtained stops the request before it is sent.
        var credential = await credentials.GetAsync(cancellationToken);
        if (!credential.Success)
        {
            throw new NhAssistantMcpException(
                NhAssistantResults.CodeOf(credential, NhAssistantAdminErrorCodes.McpUnauthorized),
                "The MCP credential is not available.")
            {
                ToolNotRun = true
            };
        }
        Apply(request, credential.Data!);

        if (!credentials.CanRenew)
        {
            return (Inspect(await base.SendAsync(request, cancellationToken)), false);
        }

        // The body is read again for the one repeat after a renewal.
        if (request.Content is not null)
        {
            await request.Content.LoadIntoBufferAsync(cancellationToken);
        }
        var response = await base.SendAsync(request, cancellationToken);
        var challenge = response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => NhAssistantMcpChallenge.Parse(401, response.Headers.WwwAuthenticate),
            HttpStatusCode.Forbidden when IsInsufficientScope(response.Headers.WwwAuthenticate) => NhAssistantMcpChallenge.Parse(403, response.Headers.WwwAuthenticate),
            _ => null
        };
        if (challenge is null)
        {
            return (Inspect(response), false);
        }

        var renewed = await credentials.RenewAsync(challenge, cancellationToken);
        if (!renewed.Success)
        {
            // The server refused the request's credential, so the tool did not run; the renewal's code
            // says why no new credential could repeat it.
            response.Dispose();
            throw new NhAssistantMcpException(
                NhAssistantResults.CodeOf(
                    renewed,
                    challenge.Status == 403 ? NhAssistantAdminErrorCodes.McpInsufficientScope : NhAssistantAdminErrorCodes.McpUnauthorized),
                "The MCP credential could not be renewed.")
            {
                ToolNotRun = true
            };
        }
        response.Dispose();
        using var repeat = await CloneAsync(request, cancellationToken);
        Apply(repeat, renewed.Data!);
        return (Inspect(await base.SendAsync(repeat, cancellationToken)), true);
    }

    private static void Apply(HttpRequestMessage request, NhAssistantMcpCredential credential)
    {
        foreach (var (name, value) in credential.Headers)
        {
            request.Headers.Remove(name);
            request.Headers.TryAddWithoutValidation(name, value);
        }
    }

    private static HttpResponseMessage Inspect(HttpResponseMessage response)
    {
        if (response.StatusCode == HttpStatusCode.Forbidden && IsInsufficientScope(response.Headers.WwwAuthenticate))
        {
            response.Dispose();
            throw new NhAssistantMcpException(
                NhAssistantAdminErrorCodes.McpInsufficientScope,
                "The MCP credential lacks a permission the request needs.")
            {
                ToolNotRun = true
            };
        }
        return response;
    }

    /// <summary>
    /// Whether a <c>Bearer</c> challenge names <c>error="insufficient_scope"</c> (RFC 6750).
    /// </summary>
    internal static bool IsInsufficientScope(HttpHeaderValueCollection<AuthenticationHeaderValue> challenges)
    {
        foreach (var challenge in challenges)
        {
            if (!string.Equals(challenge.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase) || challenge.Parameter is null)
            {
                continue;
            }
            var parameters = challenge.Parameter.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            foreach (var parameter in parameters)
            {
                var separator = parameter.IndexOf('=');
                if (separator <= 0)
                {
                    continue;
                }
                var name = parameter[..separator].Trim();
                var value = parameter[(separator + 1)..].Trim().Trim('"');
                if (string.Equals(name, "error", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(value, "insufficient_scope", StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }
        return false;
    }

    private static async Task<HttpRequestMessage> CloneAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var clone = new HttpRequestMessage(request.Method, request.RequestUri)
        {
            Version = request.Version,
            VersionPolicy = request.VersionPolicy
        };
        foreach (var header in request.Headers)
        {
            clone.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }
        if (request.Content is not null)
        {
            var body = await request.Content.ReadAsByteArrayAsync(cancellationToken);
            clone.Content = new ByteArrayContent(body);
            foreach (var header in request.Content.Headers)
            {
                clone.Content.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }
        }
        return clone;
    }
}
