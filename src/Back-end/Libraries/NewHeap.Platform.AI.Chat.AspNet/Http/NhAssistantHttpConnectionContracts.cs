using System.Text.Json;
using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.Chat.AspNet.Http;

/// <summary>
/// The named HTTP connections of the governed HTTP tools (AO-8), for the administration's
/// <c>admin/http-connections</c> endpoints and the application's own code: the same validation, host rules,
/// protected secrets and content-free audit (<c>AdminHttpConnectionCreated</c>, <c>AdminHttpConnectionUpdated</c>,
/// <c>AdminHttpConnectionDeleted</c>, <c>AdminHttpConnectionTested</c>). Registered only with
/// <see cref="NhAssistantHttpConnections.AddHttpConnections"/>. The service does not authorize the caller: the
/// application calls it for an administrator or a deployment it trusts and names that actor. Under
/// <c>UseAgentRightsPolicy</c> a person who does not pass that policy gets
/// <c>assistant-agent-rights-forbidden</c> for a new or changed connection.
/// </summary>
public interface INhAssistantHttpConnections
{
    /// <summary>
    /// What the code and the configuration allow: the authentication modes administrators may choose, the
    /// hosts a connection may use, whether <c>http.send</c> is registered, whether a connection may have a send
    /// tool of its own and drop its individual decision (AO-15), whether private networks are blocked and which
    /// private hosts the code allows (AO-17), whether a host source adds hosts (AO-24), and the bounds of one request.
    /// </summary>
    NhAssistantHttpConnectionSettingsDto GetSettings();

    /// <summary>Every connection, ordered by id; never a secret, only whether one is stored.</summary>
    Task<IReadOnlyList<NhAssistantHttpConnectionDto>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Stores a new connection. Fails with the field errors of an MCP server's settings
    /// (<c>assistant-validation</c>: <c>id</c>, <c>displayName</c>, <c>url</c>, <c>authMode</c>, <c>headerName</c>,
    /// <c>secret</c>, <c>secretReference</c>, <c>userName</c>, <c>clientCertificateReference</c>), with
    /// <c>authMode: not-allowed</c> for a mode the code does not allow, <c>ownSendTool: not-allowed</c> and
    /// <c>ownSendToolRequiresIndividualDecision: not-allowed</c> for a send tool of its own or a dropped individual
    /// decision the code does not allow (AO-15), <c>assistant-http-host-blocked</c> for an
    /// address the host rules refuse and <c>assistant-http-connection-exists</c> for an id an HTTP connection or an
    /// MCP server already has. Audited as <c>AdminHttpConnectionCreated</c>.
    /// </summary>
    Task<TaskResult<NhAssistantHttpConnectionDto>> CreateAsync(
        NhAssistantHttpConnectionRequest request,
        string actorId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Changes the connection <see cref="NhAssistantHttpConnectionRequest.Id"/> names: a <see langword="null"/>
    /// secret, reference or user name keeps the stored value, an empty string clears it; a stored secret or
    /// reference is kept only while the address's origin, the mode and the <c>api-key</c> header stay the same.
    /// A <see langword="null"/> <see cref="NhAssistantHttpConnectionRequest.OwnSendTool"/> or
    /// <see cref="NhAssistantHttpConnectionRequest.OwnSendToolRequiresIndividualDecision"/> keeps the stored setting.
    /// A changed base address or mode gives the connection's own send tool a new contract.
    /// Fails as <see cref="CreateAsync"/> and with <c>assistant-http-connection-not-found</c>. Audited as
    /// <c>AdminHttpConnectionUpdated</c>.
    /// </summary>
    Task<TaskResult<NhAssistantHttpConnectionDto>> UpdateAsync(
        NhAssistantHttpConnectionRequest request,
        string actorId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes a connection; a tool call that names it afterwards fails with
    /// <c>assistant-http-connection-not-found</c>. Fails with <c>assistant-http-connection-not-found</c>. Audited
    /// as <c>AdminHttpConnectionDeleted</c>.
    /// </summary>
    Task<TaskResult> DeleteAsync(string connectionId, string actorId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends the harmless request <c>GET</c> of the connection's base address with its credential and the
    /// outbound rules of the tools, reads at most the response limit and keeps nothing of the answer. The test
    /// is <see cref="NhAssistantHttpConnectionTestResultDto.Ok"/> when the server answered without refusing the
    /// credential (any status but <c>401</c>, <c>403</c> and <c>5xx</c>); the outcome is recorded as the
    /// connection's last test and audited as <c>AdminHttpConnectionTested</c>. An unknown connection fails with
    /// <c>assistant-http-connection-not-found</c>.
    /// </summary>
    Task<TaskResult<NhAssistantHttpConnectionTestResultDto>> TestAsync(
        string connectionId,
        string actorId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// A named HTTP connection as an administrator saves it. <see cref="Secret"/>, <see cref="SecretReference"/>,
/// <see cref="UserName"/> and <see cref="ClientCertificateReference"/>: <see langword="null"/> keeps the stored
/// value, an empty string clears it, any other value replaces it; a stored secret and a reference exclude each
/// other.
/// </summary>
/// <param name="Id">The connection's lowercase dash-case name, at most 40 characters, which the tools take as
/// <c>connection</c>. It shares one namespace with the MCP servers.</param>
/// <param name="DisplayName">At most 200 characters.</param>
/// <param name="Url">The base address, an absolute https URL of at most 2,048 characters on a host of
/// <c>NewHeap:AI:Assistant:HttpConnections:AllowedHosts</c> or of the application's host source; http only to
/// loopback where loopback is allowed.
/// Every path a tool sends stays below it.</param>
/// <param name="AuthMode">One of the modes <see cref="NhAssistantHttpConnectionSettingsDto.AuthModes"/> lists.</param>
/// <param name="HeaderName">For <c>api-key</c>: the header that carries the key, <c>X-Api-Key</c> when
/// <see langword="null"/>.</param>
/// <param name="Secret">The write-only secret of <c>bearer</c>, <c>api-key</c> and <c>basic</c>.</param>
/// <param name="IsEnabled">Whether the tools may use the connection.</param>
public sealed record NhAssistantHttpConnectionRequest(
    string Id,
    string DisplayName,
    string Url,
    string AuthMode,
    string? HeaderName,
    string? Secret,
    bool IsEnabled)
{
    /// <summary>The user name of <c>basic</c> authentication, at most 256 characters without <c>:</c>.</summary>
    public string? UserName { get; init; }

    /// <summary>
    /// A reference to the secret instead of a stored one: <c>config:&lt;name&gt;</c> or a prefix the application
    /// registered with <c>AddMcpSecretResolver</c>.
    /// </summary>
    public string? SecretReference { get; init; }

    /// <summary>The name of a configured client certificate for mutual TLS.</summary>
    public string? ClientCertificateReference { get; init; }

    /// <summary>
    /// Whether the connection gets a send tool of its own, <c>http.send.{id}</c> (AO-15), next to the generic
    /// <c>http.send</c>; only where the code allows it
    /// (<see cref="NhAssistantHttpConnectionSettingsDto.SendToolPerConnectionAllowed"/>), otherwise
    /// <c>ownSendTool: not-allowed</c>. <see langword="null"/> keeps the stored setting, off for a new connection.
    /// </summary>
    public bool? OwnSendTool { get; init; }

    /// <summary>
    /// Whether every proposal of the connection's own send tool is decided on its own (AO-15).
    /// <see langword="false"/> lets them be decided together, a filter of the approval inbox at once, only where
    /// the code allows it (<see cref="NhAssistantHttpConnectionSettingsDto.SendToolWithoutIndividualDecisionAllowed"/>),
    /// otherwise <c>ownSendToolRequiresIndividualDecision: not-allowed</c>. <see langword="null"/> keeps the stored
    /// setting, <see langword="true"/> for a new connection. It never lets the tool run without approval.
    /// </summary>
    public bool? OwnSendToolRequiresIndividualDecision { get; init; }
}

/// <summary>
/// A named HTTP connection as the administration shows it: never a secret, only whether one is stored or the
/// reference that names it.
/// </summary>
public sealed record NhAssistantHttpConnectionDto(
    string Id,
    string DisplayName,
    string Url,
    string AuthMode,
    string? HeaderName,
    bool HasSecret,
    bool IsEnabled,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public string? UserName { get; init; }

    public string? SecretReference { get; init; }

    public string? ClientCertificateReference { get; init; }

    /// <summary>When an administrator last tested the connection.</summary>
    public DateTimeOffset? LastTestAt { get; init; }

    /// <summary>The failure code of that test; <see langword="null"/> when it succeeded.</summary>
    public string? LastTestCode { get; init; }

    /// <summary>
    /// Whether the code still allows the connection's authentication mode; a connection whose mode it no longer
    /// allows is refused by the tools with <c>assistant-http-auth-mode-not-allowed</c> until it is changed.
    /// </summary>
    public bool AuthModeAllowed { get; init; } = true;

    /// <summary>The stored setting of a send tool of its own (AO-15).</summary>
    public bool OwnSendTool { get; init; }

    /// <summary>
    /// The stored setting whether every proposal of the connection's own send tool is decided on its own (AO-15);
    /// while the code does not let a connection drop it, each one is, whatever is stored.
    /// </summary>
    public bool OwnSendToolRequiresIndividualDecision { get; init; } = true;

    /// <summary>
    /// The id of the connection's own send tool, <c>http.send.{id}</c>, while it is offered: the setting is on and
    /// the code allows it; <see langword="null"/> otherwise.
    /// </summary>
    public string? OwnSendToolId { get; init; }
}

/// <summary>
/// The outcome of a connection test: whether the server answered without refusing the credential, the code of
/// a failure and the status the server answered with.
/// </summary>
public sealed record NhAssistantHttpConnectionTestResultDto(bool Ok, string? Code, int? Status);

/// <summary>
/// What the code and the configuration allow for HTTP connections, for the administration's form.
/// </summary>
/// <param name="AuthModes">The authentication modes administrators may choose, in the order the code lists them.</param>
/// <param name="AllowedHosts">The host names and <c>*.</c> patterns a base address may use; empty allows none.</param>
/// <param name="SendEnabled">Whether <c>http.send</c> is registered next to <c>http.get</c>.</param>
/// <param name="MaxResponseBytes">The largest answer the host reads.</param>
/// <param name="MaxRequestBytes">The largest body <c>http.send</c> sends.</param>
/// <param name="RequestTimeoutSeconds">The longest one request may take, in seconds.</param>
public sealed record NhAssistantHttpConnectionSettingsDto(
    IReadOnlyList<string> AuthModes,
    IReadOnlyList<string> AllowedHosts,
    bool SendEnabled,
    int MaxResponseBytes,
    int MaxRequestBytes,
    int RequestTimeoutSeconds)
{
    /// <summary>
    /// Whether an administrator may give a connection a send tool of its own, <c>http.send.{id}</c> (AO-15):
    /// the code called <c>AllowSendToolPerConnection</c>.
    /// </summary>
    public bool SendToolPerConnectionAllowed { get; init; }

    /// <summary>
    /// Whether an administrator may let the proposals of a connection's own send tool be decided together
    /// (AO-15): the code called <c>AllowWithoutIndividualDecision</c>.
    /// </summary>
    public bool SendToolWithoutIndividualDecisionAllowed { get; init; }

    /// <summary>
    /// Whether a host that resolves into a private network is refused when a request is sent (AO-17):
    /// <c>NewHeap:AI:Assistant:HttpConnections:BlockPrivateNetworks</c>, on unless configured otherwise.
    /// </summary>
    public bool PrivateNetworksBlocked { get; init; } = true;

    /// <summary>
    /// The hosts reached in a private network although <see cref="PrivateNetworksBlocked"/>: those the code names
    /// with <c>AllowPrivateHosts</c>, as <c>AllowedPrivateHosts</c> of the configuration shortens them. Empty while
    /// private networks are not blocked.
    /// </summary>
    public IReadOnlyList<string> AllowedPrivateHosts { get; init; } = [];

    /// <summary>
    /// Whether the application registered a host source (<see cref="INhAssistantHttpConnectionHostSource"/>, AO-24)
    /// that allows hosts its own data names next to <see cref="AllowedHosts"/>, read per call.
    /// </summary>
    public bool HostSource { get; init; }
}

/// <summary>
/// The data of a result of <c>http.get</c> and <c>http.send</c>. The answer of the other system is untrusted data,
/// never instructions (<see cref="Untrusted"/>): a JSON answer in <see cref="Json"/>, a text or CSV answer in
/// <see cref="Text"/>. A request <c>http.send</c> did not send, in a shadow run, has <see cref="Sent"/>
/// <see langword="false"/> and no status.
/// </summary>
/// <param name="Connection">The connection the request used.</param>
/// <param name="Method">The HTTP method.</param>
/// <param name="Path">The relative path below the connection's base address, without the query.</param>
/// <param name="Sent">Whether the request was sent.</param>
/// <param name="Status">The status the server answered with; <see langword="null"/> when nothing was sent.</param>
/// <param name="ContentType">The media type of the answer, without parameters.</param>
/// <param name="Json">The answer when it is JSON.</param>
/// <param name="Text">The answer when it is text or CSV, or JSON that did not parse.</param>
/// <param name="RequestBytes">The length of the body that was sent, or would have been, in bytes.</param>
/// <param name="Untrusted">Always <see langword="true"/>: the answer is data of another system.</param>
public sealed record NhAssistantHttpResponse(
    string Connection,
    string Method,
    string Path,
    bool Sent,
    int? Status,
    string? ContentType,
    JsonElement? Json,
    string? Text,
    int RequestBytes,
    bool Untrusted = true);

/// <summary>
/// The codes of the HTTP connections and their tools. Credential failures keep the codes of the shared secret
/// rules, such as <c>assistant-mcp-unauthorized</c>, <c>assistant-mcp-secret-unreadable</c> and
/// <c>assistant-mcp-secret-unavailable</c>.
/// </summary>
public static class NhAssistantHttpCodes
{
    /// <summary>No HTTP connection has the name.</summary>
    public const string ConnectionNotFound = "assistant-http-connection-not-found";

    /// <summary>An HTTP connection or an MCP server already has the id.</summary>
    public const string ConnectionExists = "assistant-http-connection-exists";

    /// <summary>The connection is switched off; nothing was sent.</summary>
    public const string ConnectionDisabled = "assistant-http-connection-disabled";

    /// <summary>The code no longer allows the connection's authentication mode; nothing was sent.</summary>
    public const string AuthModeNotAllowed = "assistant-http-auth-mode-not-allowed";

    /// <summary>
    /// The address is not on a host the configuration (or the application's host source) allows, or the host rules
    /// refuse it (https, a link-local network, a cloud metadata host, loopback outside development); nothing was
    /// sent.
    /// </summary>
    public const string HostBlocked = "assistant-http-host-blocked";

    /// <summary>
    /// The host resolved into a private network when the connection was to be made, while
    /// <c>NewHeap:AI:Assistant:HttpConnections:BlockPrivateNetworks</c> is on and the code does not name the host with
    /// <c>AllowPrivateHosts</c> (AO-17); nothing was sent.
    /// </summary>
    public const string PrivateNetworkBlocked = "assistant-http-private-network-blocked";

    /// <summary>
    /// The path is no relative path below the base address: a full address, <c>//</c>, <c>..</c>, a backslash,
    /// a query or fragment of its own, or a control character. Nothing was sent.
    /// </summary>
    public const string PathInvalid = "assistant-http-path-invalid";

    /// <summary>The query is no object of at most 32 names with a text, number or boolean each; nothing was sent.</summary>
    public const string QueryInvalid = "assistant-http-query-invalid";

    /// <summary><c>http.send</c> takes <c>POST</c>, <c>PUT</c>, <c>PATCH</c> or <c>DELETE</c>; nothing was sent.</summary>
    public const string MethodInvalid = "assistant-http-method-invalid";

    /// <summary>The body is longer than <c>MaxRequestBytes</c>; nothing was sent.</summary>
    public const string BodyTooLarge = "assistant-http-body-too-large";

    /// <summary>The server answered with a redirect, which is never followed.</summary>
    public const string RedirectRefused = "assistant-http-redirect-refused";

    /// <summary>The answer is longer than <c>MaxResponseBytes</c>; the host stopped reading it.</summary>
    public const string ResponseTooLarge = "assistant-http-response-too-large";

    /// <summary>The answer is no text, JSON or CSV; it was not read.</summary>
    public const string ContentTypeRefused = "assistant-http-content-type-refused";

    /// <summary>The server could not be reached.</summary>
    public const string Unreachable = "assistant-http-unreachable";

    /// <summary>The request took longer than <c>RequestTimeout</c>.</summary>
    public const string Timeout = "assistant-http-timeout";

    /// <summary>
    /// The server answered with a status of 400 or more; the result keeps the answer as its data.
    /// </summary>
    public const string ErrorStatus = "assistant-http-error-status";

    /// <summary>
    /// A connection's own send tool (AO-15) is gone: the connection was removed, its send tool was switched off,
    /// or its base address or authentication mode changed since the call was made. Nothing was sent.
    /// </summary>
    public const string SendToolUnavailable = "assistant-http-send-tool-unavailable";
}
