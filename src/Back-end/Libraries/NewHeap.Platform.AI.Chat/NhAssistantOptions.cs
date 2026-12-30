namespace NewHeap.Platform.AI.Chat;

/// <summary>
/// Configuration bound from <c>NewHeap:AI:Assistant</c>.
/// </summary>
public sealed class NhAssistantOptions
{
    public const string SectionName = "NewHeap:AI:Assistant";
    public const string DefaultAccessPolicy = "app.assistant.access";

    /// <summary>
    /// Kill switch. When false, <c>GET status</c> reports <c>enabled: false</c> without agents and
    /// every other assistant endpoint returns <c>404</c>. Defaults to false.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Allows people to share chats. When false, invitation endpoints are unavailable and existing
    /// participants cannot read personal chats or receive their updates. Owners retain their history.
    /// Agent thread permissions are unchanged. Defaults to true for existing hosts.
    /// </summary>
    public bool SharingEnabled { get; set; } = true;

    /// <summary>
    /// Whether people rate the assistant's messages in their chats
    /// (<c>NewHeap:AI:Assistant:MessageFeedback</c>), false by default so that existing hosts do not
    /// change when they upgrade. When true, the owner and the participants of a chat say whether an
    /// answer helped, with an optional reason and text, change that rating or take it back;
    /// <c>INhAssistantMessageFeedbackSink</c> receives each one. When false, the rating endpoint is
    /// refused with <c>assistant-message-feedback-not-accepted</c> and conversations report no
    /// ratings; stored ratings stay. <c>GET status</c> reports it as <c>messageFeedback</c>.
    /// </summary>
    public bool MessageFeedback { get; set; }

    /// <summary>
    /// Whether agents work on this host (<c>NewHeap:AI:Assistant:AgentWork</c>), true by default; it
    /// counts only while <see cref="Enabled"/> is on. Read for every piece of work, so a reloaded
    /// configuration applies from the next one. When false, the endpoints and the administration keep
    /// serving and people keep chatting, while no agent works: events, schedules, webhooks, starts by
    /// hand, replays, follow-ups and hand-offs start no run and are refused with
    /// <c>assistant-agent-work-off</c>, a queued run ends with that code without claiming its inputs,
    /// consultations and the application's messages through <c>INhAssistantConversationMessages</c>
    /// are refused with it, and approved proposals of agent threads are held as for a stopped agent
    /// until agent work is on again, when the maintenance job queues their execution. Resuming a paused
    /// agent or skill, which starts the work that waited, is refused with it as well. A person's turn
    /// in a chat or in an agent's thread, the decisions about proposals, the revalidation of open
    /// proposals and the reminders keep working. <c>GET status</c> and the administration report it
    /// as <c>agentWork</c>.
    /// </summary>
    public bool AgentWork { get; set; } = true;

    /// <summary>
    /// Whether this host runs the scheduled triggers (<c>NewHeap:AI:Assistant:RunSchedules</c>), true by
    /// default; read when the host starts. A host that runs them registers a Hangfire recurring job for
    /// every schedule in code when it starts, and keeps the recurring jobs of schedules defined as data in
    /// line with its snapshot: it adds and changes them, and removes those of schedules that were removed
    /// or are out of effect. Set it to false on a host that shares the database, and perhaps the Hangfire
    /// storage, of the scheduling host but does not run the schedules, such as a host without a Hangfire
    /// server: it adds and removes no recurring job and needs no <c>IRecurringJobManager</c>, while
    /// triggers, runs, the administration and the following of data changes work as usual. Keep it true
    /// on the hosts whose Hangfire servers run the schedules, with the same agents and schedules.
    /// </summary>
    public bool RunSchedules { get; set; } = true;

    /// <summary>
    /// Whether a person's turn keeps running after the client that started it disconnected
    /// (<c>NewHeap:AI:Assistant:KeepTurnsAfterDisconnect</c>), false by default; read for every
    /// <c>POST conversations/{id}/messages</c> and <c>POST conversations/{id}/approvals/{approvalId}/decide</c>.
    /// When false, closing the browser cancels the turn, as before. When true, the turn continues until
    /// it ends or reaches <see cref="NhAssistantLimits.TurnTimeout"/>: its tools authorize the principal
    /// and the invocation context captured when it started, never the request again; what it would still
    /// write to the closed stream is dropped; the conversation's snapshot and its live updates carry its
    /// result, so a client that comes back reloads the conversation, as there is no stream to resume.
    /// <c>POST conversations/{id}/cancel</c> still stops it. A turn that
    /// <c>INhAssistantConversationTurns</c> starts follows this setting unless its options say otherwise.
    /// </summary>
    public bool KeepTurnsAfterDisconnect { get; set; }

    /// <summary>
    /// Authorization policy every assistant endpoint requires unless
    /// <c>NhAssistantBuilder.UseAccessPolicy</c> sets one explicitly.
    /// </summary>
    public string AccessPolicy { get; set; } = DefaultAccessPolicy;

    public const string DefaultAdminPolicy = "app.assistant.admin";

    /// <summary>
    /// Authorization policy the administration endpoints require in addition to the access policy,
    /// unless <c>NhAssistantBuilder.UseAdminPolicy</c> sets one explicitly.
    /// </summary>
    public string AdminPolicy { get; set; } = DefaultAdminPolicy;

    /// <summary>
    /// Connection rules for administrator-connected MCP servers (<c>NewHeap:AI:Assistant:Mcp</c>).
    /// </summary>
    public NhAssistantMcpOptions Mcp { get; set; } = new();

    /// <summary>
    /// The hosts, network rules and bounds of the named HTTP connections of the governed HTTP tools
    /// (<c>NewHeap:AI:Assistant:HttpConnections</c>), read only when the application registered them with
    /// <c>AddHttpConnections</c>. Private networks are blocked by their own switch,
    /// <see cref="NhAssistantHttpConnectionOptions.BlockPrivateNetworks"/>; the network rules of <see cref="Mcp"/>
    /// other than its allowed hosts and its <see cref="NhAssistantMcpOptions.BlockPrivateNetworks"/> apply to them
    /// as well.
    /// </summary>
    public NhAssistantHttpConnectionOptions HttpConnections { get; set; } = new();

    /// <summary>
    /// Web Push notifications for people who are away (<c>NewHeap:AI:Assistant:Push</c>).
    /// </summary>
    public NhAssistantPushOptions Push { get; set; } = new();

    /// <summary>
    /// The delivery of alerts (<c>NewHeap:AI:Assistant:Alerts</c>): the application's time zone for the
    /// daily digest and the host's alert list.
    /// </summary>
    public NhAssistantAlertOptions Alerts { get; set; } = new();

    /// <summary>
    /// The thresholds by which the view per kind of action marks candidates for running without
    /// approval (<c>NewHeap:AI:Assistant:RoutineCandidates</c>); read for every request of the view.
    /// </summary>
    public NhAssistantRoutineCandidateOptions RoutineCandidates { get; set; } = new();

    /// <summary>
    /// The installation's setting of running without approval (<c>NewHeap:AI:Assistant:WithoutApproval</c>,
    /// AO-1 and AO-5): <c>Mode</c> (<c>Off</c>, <c>ShadowOnly</c> or <c>Allowed</c>), <c>MaxRunsPerDay</c>,
    /// <c>FallbackAfterFailures</c> and <c>FallbackPeriod</c>. It can only make what code allows
    /// (<see cref="NhAssistantBuilder.ConfigureWithoutApproval"/>) stricter, value by value, and is read for
    /// every call, so a reloaded configuration applies from the next one.
    /// </summary>
    public NhAssistantWithoutApprovalOptions WithoutApproval { get; set; } = new();

    /// <summary>
    /// The limits of agent work (<c>NewHeap:AI:Assistant:Limits</c>, AO-6): steps of one composition or
    /// script call, the length of a script, writes of one rule script run, subjects of a dry run, shadow
    /// runs kept, the payload of a trigger for rules, the stored arguments and results of a tool call and
    /// the result of a run. It starts as the ceiling <c>NhAssistantBuilder.ConfigureLimits</c> set, today's
    /// values without it; a configured value counts from today's value up to that ceiling, and a value
    /// outside that range as its nearest bound, which the host logs once as a warning when it starts
    /// (AO-14). Read for every piece of work these limits bound.
    /// </summary>
    public NhAssistantLimitOptions Limits { get; set; } = new();

    /// <summary>
    /// The public address of the assistant's endpoints (<c>NewHeap:AI:Assistant:PublicBaseUrl</c>, AO-25): the absolute URL
    /// at which systems outside the application reach what <c>MapNewHeapAssistant</c> maps, route prefix included, such
    /// as <c>https://api.example.com/api/assistant</c>. Set it when the API lives at another address than the
    /// administration, or behind a proxy that rewrites the path. The platform then reports the full address of every
    /// webhook trigger, <c>{PublicBaseUrl}/triggers/{triggerId}</c>, next to the path relative to its endpoints:
    /// in the run configuration and the secret of a webhook trigger defined as data, the view "Schedule" and an agent
    /// package's preview and import. An absolute https URL without a query, a fragment or user information; http only
    /// on a loopback host outside Production. Checked when the host starts. Without it nothing changes: the platform
    /// reports the path, and the administration builds the address from its own API base.
    /// </summary>
    public string? PublicBaseUrl { get; set; }

    public const string DefaultHubPath = "/hub/assistant";

    /// <summary>
    /// Path of the SignalR hub that sends live updates of conversations, mapped by
    /// <c>MapNewHeapAssistant</c> on the host's root, outside the route prefix it is given:
    /// <c>/hub/assistant</c> by default (<c>NewHeap:AI:Assistant:HubPath</c>). NewHeap hosts read the
    /// bearer token and active division from the query string, which SignalR needs for WebSockets, for
    /// paths below <c>/hub</c> and for this path wherever it is, such as <c>/hubs/assistant</c> or
    /// <c>/api/assistant/hub</c>. Set it empty to turn live updates off; clients then reload snapshots
    /// instead.
    /// </summary>
    public string? HubPath { get; set; } = DefaultHubPath;

    /// <summary>
    /// Whether a connection to the hub at <see cref="HubPath"/> may refresh its authentication without
    /// reconnecting (<c>NewHeap:AI:Assistant:HubAuthenticationRefresh</c>), false by default; read when
    /// <c>MapNewHeapAssistant</c> maps the hub. It takes effect on ASP.NET Core 11, where the hub then
    /// maps SignalR's <c>/refresh</c> endpoint below its path; on ASP.NET Core 10 it changes nothing. A
    /// client that presents its renewed token there keeps its connection, its groups and its watch past
    /// the expiry of the token it connected with. The endpoint requires the assistant's access policy: an
    /// expired token or a removed user is refused with 401, a token of another person or another
    /// impersonation with 403, and the connection then still closes when its own authentication expires.
    /// After every accepted refresh the hub resolves the caller again, as when the connection opened, and
    /// closes the connection when the actor or the tenant changed or the caller no longer resolves; the
    /// session check that closes a connection whose session ended follows the refreshed principal.
    /// </summary>
    public bool HubAuthenticationRefresh { get; set; }

    /// <summary>
    /// Whether compositions are on (<c>NewHeap:AI:Assistant:Compositions</c>), false by default. The
    /// default <see cref="INhAssistantCompositionSwitch"/> reads it once per turn, run step and MCP
    /// request, so a reloaded configuration applies from the next one; an application that registers its
    /// own switch with <c>UseCompositionSwitch</c> decides from its own data instead. Code still has to
    /// allow compositions for an agent (<c>ConfigureAgentContext(...).AllowCompositions()</c>) or an MCP
    /// exposure (<c>AllowCompositions()</c>).
    /// </summary>
    public bool Compositions { get; set; }

    /// <summary>
    /// Whether the script tool is on (<c>NewHeap:AI:Assistant:Scripts</c>), false by default; read as
    /// <see cref="Compositions"/> is. Code still has to allow scripts for an agent or an MCP exposure, and
    /// the scripting package has to be installed.
    /// </summary>
    public bool Scripts { get; set; }
}

/// <summary>
/// Connection rules for remote MCP servers. Link-local addresses and cloud metadata hosts are always
/// blocked, also when they match <see cref="AllowedHosts"/>; loopback is blocked outside Development
/// unless <see cref="AllowLoopback"/> is on.
/// </summary>
public sealed class NhAssistantMcpOptions
{
    /// <summary>
    /// Host names or <c>*.</c> suffix patterns a server URL may use. Empty allows every host that is
    /// not blocked.
    /// </summary>
    public IList<string> AllowedHosts { get; set; } = [];

    /// <summary>
    /// Exact host names that may receive the caller's bearer token (<c>forward-user-token</c>).
    /// </summary>
    public IList<string> ForwardUserTokenHosts { get; set; } = [];

    /// <summary>
    /// Requires https. Plain http is then only allowed to loopback, in Development or with
    /// <see cref="AllowLoopback"/>.
    /// </summary>
    public bool RequireHttps { get; set; } = true;

    /// <summary>
    /// How long a server's tool list and connection are reused.
    /// </summary>
    public TimeSpan ToolListCacheDuration { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>The longest <see cref="LinkCacheDuration"/>.</summary>
    internal static readonly TimeSpan MaxLinkCacheDuration = TimeSpan.FromMinutes(5);

    /// <summary>
    /// How long the assistant reuses the chain callers and context bindings that the application stores
    /// (<c>INhAssistantMcpLinks</c> of <c>NewHeap.Platform.AI.Chat.AspNet</c>, registered with
    /// <c>UseMcpLinks</c>): 30 seconds by default, from zero to 5 minutes
    /// (<c>NewHeap:AI:Assistant:Mcp:LinkCacheDuration</c>). A link the application adds or revokes counts
    /// once this time has passed on the application's clock; zero asks the application on every use.
    /// Code registrations do not depend on it.
    /// </summary>
    public TimeSpan LinkCacheDuration { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Maximum time to connect to a server, and maximum time to list its tools once connected.
    /// </summary>
    public TimeSpan ConnectTimeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>The longest <see cref="UnreachableRetryDelay"/>.</summary>
    internal static readonly TimeSpan MaxUnreachableRetryDelay = TimeSpan.FromMinutes(5);

    /// <summary>
    /// How long a server that could not be reached is left out of turns before one tries it again: 30
    /// seconds by default, from zero to 5 minutes (<c>NewHeap:AI:Assistant:Mcp:UnreachableRetryDelay</c>).
    /// One turn then pays <see cref="ConnectTimeout"/> instead of every turn, and its agent answers without
    /// that server's tools in the meantime. A refused credential is never remembered, because it belongs
    /// to one person, and a change to the server or an administrator's test tries it at once. Zero tries
    /// the server on every turn.
    /// </summary>
    public TimeSpan UnreachableRetryDelay { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// The shortest <see cref="ReaderCallTimeout"/>.
    /// </summary>
    internal static readonly TimeSpan MinReaderCallTimeout = TimeSpan.FromSeconds(1);

    /// <summary>
    /// The longest <see cref="ReaderCallTimeout"/>.
    /// </summary>
    internal static readonly TimeSpan MaxReaderCallTimeout = TimeSpan.FromMinutes(15);

    /// <summary>
    /// The longest an MCP server set up as reader may take to turn one file into text: 60 seconds by
    /// default, from one second to 15 minutes (<c>NewHeap:AI:Assistant:Mcp:ReaderCallTimeout</c>). A
    /// reader that has not answered by then fails the file with <c>assistant-file-reader-failed</c>.
    /// The turn's own deadline and cancellation still apply.
    /// </summary>
    public TimeSpan ReaderCallTimeout { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>The smallest <see cref="MaxResponseBytes"/>.</summary>
    internal const int MinResponseBytes = 64 * 1024;

    /// <summary>The largest <see cref="MaxResponseBytes"/>.</summary>
    internal const int MaxResponseBytesLimit = 256 * 1024 * 1024;

    /// <summary>
    /// The largest response the host reads from an MCP server, in bytes: a JSON response, or one event
    /// of an event stream. 16 MiB by default, from 64 KiB to 256 MiB
    /// (<c>NewHeap:AI:Assistant:Mcp:MaxResponseBytes</c>). The host stops reading a longer response
    /// before it holds more, and its request fails with <c>assistant-mcp-response-too-large</c>; the
    /// result and text limits of tools and readers then apply to what is left. Raise it only with
    /// <see cref="NhAssistantLimits.MaxFileTokensPerTurn"/> for readers whose text is longer.
    /// </summary>
    public int MaxResponseBytes { get; set; } = 16 * 1024 * 1024;

    /// <summary>The largest <see cref="MaxToolListPages"/>.</summary>
    internal const int MaxToolListPagesLimit = 1_000;

    /// <summary>
    /// The most pages of <c>tools/list</c> the host reads from one server: 20 by default, from 1 to
    /// 1,000 (<c>NewHeap:AI:Assistant:Mcp:MaxToolListPages</c>). A server that announces more is not
    /// connected, for turns, readers, tests and syncs alike, with
    /// <c>assistant-mcp-tool-list-too-large</c>.
    /// </summary>
    public int MaxToolListPages { get; set; } = 20;

    /// <summary>The largest <see cref="MaxTools"/>.</summary>
    internal const int MaxToolsLimit = 10_000;

    /// <summary>
    /// The most tools the host takes from one server's <c>tools/list</c>: 500 by default, from 1 to
    /// 10,000 (<c>NewHeap:AI:Assistant:Mcp:MaxTools</c>). A server that lists more is not connected,
    /// and a sync stores none of them, with <c>assistant-mcp-tool-list-too-large</c>.
    /// </summary>
    public int MaxTools { get; set; } = 500;

    /// <summary>The smallest <see cref="MaxToolResultBytes"/>.</summary>
    internal const int MinToolResultBytes = 64 * 1024;

    /// <summary>The largest <see cref="MaxToolResultBytes"/>.</summary>
    internal const int MaxToolResultBytesLimit = 16 * 1024 * 1024;

    /// <summary>
    /// The largest result a read-only tool of a connected server may give, in bytes of the whole result
    /// as JSON, where a structured answer usually counts twice, as structure and as text: 64 KiB by
    /// default, from 64 KiB to 16 MiB (<c>NewHeap:AI:Assistant:Mcp:MaxToolResultBytes</c>). A larger
    /// result fails its call with <c>ai-tool-result-too-large</c>. Every call tells the server the limit
    /// in its <c>_meta</c> as <c>com.newheap/max-result-bytes</c>, so a server that knows the key answers
    /// with what fits. A tool that changes something keeps 64 KiB, because the limit is part of the
    /// contract its approvals are bound to. The model reads what a tool returns, so raise it no further
    /// than the context of the models in use holds.
    /// </summary>
    public int MaxToolResultBytes { get; set; } = 64 * 1024;

    /// <summary>
    /// The lifetime of a delegated NewHeap token that a headless run sends to a
    /// <c>forward-user-token</c> server for the person it acts for: 2 minutes by default, at most 5.
    /// </summary>
    public TimeSpan ForwardedTokenLifetime { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Whether MCP endpoints in private networks (10/8, 172.16/12, 192.168/16, 100.64/10 and IPv6
    /// unique local addresses) are blocked too. OAuth URLs, which come from remote documents, always
    /// block them. Hosts in <see cref="AllowedHosts"/> stay reachable. It governs MCP servers only: HTTP
    /// connections have a switch of their own, <see cref="NhAssistantHttpConnectionOptions.BlockPrivateNetworks"/>.
    /// </summary>
    public bool BlockPrivateNetworks { get; set; }

    /// <summary>
    /// Lets MCP servers and the OAuth URLs they name use loopback (<c>localhost</c>, <c>127.0.0.0/8</c>
    /// and <c>::1</c>), also over plain http, in an environment other than Development, such as a test
    /// host of the environment <c>Testing</c> with an MCP server on <c>127.0.0.1</c>; the OAuth redirect
    /// URI and return origins may then be http on loopback too. Off by default; the host does not start
    /// in Production when it is on. Link-local addresses and cloud metadata hosts stay blocked
    /// (<c>NewHeap:AI:Assistant:Mcp:AllowLoopback</c>).
    /// </summary>
    public bool AllowLoopback { get; set; }

    /// <summary>
    /// The host as OAuth client of MCP authorization servers.
    /// </summary>
    public NhAssistantMcpOAuthOptions OAuth { get; set; } = new();

    /// <summary>The placeholder of <see cref="ApprovalLinkTemplate"/> that the proposal's id replaces.</summary>
    public const string ApprovalLinkPlaceholder = "{approvalId}";

    /// <summary>
    /// The application's page where a person decides one proposal, as an absolute URL with
    /// <c>{approvalId}</c>, such as <c>https://app.example.com/approvals/{approvalId}</c>
    /// (<c>NewHeap:AI:Assistant:Mcp:ApprovalLinkTemplate</c>); https, or http on a loopback name. Off
    /// (<see langword="null"/>) by default. When it is set, a call of the application's MCP exposure
    /// (<c>WithNewHeapPlatformAITools</c>) that leaves proposals waiting for a person, through
    /// <c>INhAssistantProposals.ProposeForAsync</c> or a consultation whose proposals wait for the
    /// subject's approvers, asks an MCP client that supports multi round-trip requests and link requests
    /// to send its person to that page (<c>input_required</c> with a URL elicitation). The client's
    /// retry carries only the protected reference to the proposals, which is checked again for the
    /// caller, and returns their decision: approved and executed, rejected or closed, or still pending.
    /// The decision is made on that page only, with the proposal's hash: a client's accept never
    /// approves anything. Clients without that support receive the tool's result as before.
    /// </summary>
    public string? ApprovalLinkTemplate { get; set; }

    /// <summary>
    /// Throws when a bound of the MCP connections is out of its range, so the host fails at start
    /// instead of at the first request.
    /// </summary>
    internal void Validate()
    {
        if (ReaderCallTimeout < MinReaderCallTimeout || ReaderCallTimeout > MaxReaderCallTimeout)
        {
            throw new InvalidOperationException(
                "NewHeap:AI:Assistant:Mcp:ReaderCallTimeout must be from one second to 15 minutes.");
        }
        if (MaxResponseBytes is < MinResponseBytes or > MaxResponseBytesLimit)
        {
            throw new InvalidOperationException(
                "NewHeap:AI:Assistant:Mcp:MaxResponseBytes must be from 64 KiB to 256 MiB.");
        }
        if (MaxToolListPages is < 1 or > MaxToolListPagesLimit)
        {
            throw new InvalidOperationException(
                "NewHeap:AI:Assistant:Mcp:MaxToolListPages must be from 1 to 1,000.");
        }
        if (MaxTools is < 1 or > MaxToolsLimit)
        {
            throw new InvalidOperationException(
                "NewHeap:AI:Assistant:Mcp:MaxTools must be from 1 to 10,000.");
        }
        if (MaxToolResultBytes is < MinToolResultBytes or > MaxToolResultBytesLimit)
        {
            throw new InvalidOperationException(
                "NewHeap:AI:Assistant:Mcp:MaxToolResultBytes must be from 64 KiB to 16 MiB.");
        }
        if (UnreachableRetryDelay < TimeSpan.Zero || UnreachableRetryDelay > MaxUnreachableRetryDelay)
        {
            throw new InvalidOperationException(
                "NewHeap:AI:Assistant:Mcp:UnreachableRetryDelay must be from zero to 5 minutes.");
        }
        if (LinkCacheDuration < TimeSpan.Zero || LinkCacheDuration > MaxLinkCacheDuration)
        {
            throw new InvalidOperationException(
                "NewHeap:AI:Assistant:Mcp:LinkCacheDuration must be from zero to 5 minutes.");
        }
        if (ApprovalLinkTemplate is not null && !IsValidApprovalLinkTemplate(ApprovalLinkTemplate))
        {
            throw new InvalidOperationException(
                "NewHeap:AI:Assistant:Mcp:ApprovalLinkTemplate must be an absolute https URL (http only on a loopback name) without user information or a fragment, with one {approvalId} after the host.");
        }
    }

    /// <summary>
    /// Whether <paramref name="template"/> is an absolute https URL, or http on a loopback name, without
    /// user information or a fragment, whose single <see cref="ApprovalLinkPlaceholder"/> follows the host.
    /// </summary>
    internal static bool IsValidApprovalLinkTemplate(string template)
    {
        var placeholder = template.IndexOf(ApprovalLinkPlaceholder, StringComparison.Ordinal);
        if (string.IsNullOrWhiteSpace(template)
            || template.Length > 2_000
            || template.Any(character => char.IsWhiteSpace(character) || char.IsControl(character))
            || placeholder < 0
            || template.IndexOf(ApprovalLinkPlaceholder, placeholder + ApprovalLinkPlaceholder.Length, StringComparison.Ordinal) >= 0
            || !Uri.TryCreate(template.Replace(ApprovalLinkPlaceholder, "x", StringComparison.Ordinal), UriKind.Absolute, out var uri)
            || string.IsNullOrEmpty(uri.Host)
            || !string.IsNullOrEmpty(uri.UserInfo)
            || uri.Fragment.Length > 0
            || !(uri.Scheme == Uri.UriSchemeHttps
                || (uri.Scheme == Uri.UriSchemeHttp && NhAiLoopbackNames.IsLoopbackName(uri))))
        {
            return false;
        }

        var authorityEnd = template.IndexOf('/', uri.Scheme.Length + "://".Length);
        return authorityEnd > 0 && placeholder > authorityEnd;
    }

    /// <summary>
    /// The page of <paramref name="approvalId"/> from <see cref="ApprovalLinkTemplate"/>, or
    /// <see langword="null"/> when no valid template is set.
    /// </summary>
    internal string? ApprovalLinkOf(Guid approvalId)
    {
        return ApprovalLinkTemplate is { } template && IsValidApprovalLinkTemplate(template)
            ? template.Replace(ApprovalLinkPlaceholder, approvalId.ToString("D"), StringComparison.Ordinal)
            : null;
    }

    /// <summary>
    /// <see cref="LinkCacheDuration"/> within its range, also after a change at runtime.
    /// </summary>
    internal TimeSpan BoundedLinkCacheDuration()
    {
        return LinkCacheDuration < TimeSpan.Zero
            ? TimeSpan.Zero
            : LinkCacheDuration > MaxLinkCacheDuration
                ? MaxLinkCacheDuration
                : LinkCacheDuration;
    }

    /// <summary>
    /// <see cref="MaxResponseBytes"/> within its range, also after a change at runtime.
    /// </summary>
    internal int BoundedMaxResponseBytes()
    {
        return Math.Clamp(MaxResponseBytes, MinResponseBytes, MaxResponseBytesLimit);
    }

    /// <summary>
    /// <see cref="MaxToolListPages"/> within its range, also after a change at runtime.
    /// </summary>
    internal int BoundedMaxToolListPages()
    {
        return Math.Clamp(MaxToolListPages, 1, MaxToolListPagesLimit);
    }

    /// <summary>
    /// <see cref="MaxTools"/> within its range, also after a change at runtime.
    /// </summary>
    internal int BoundedMaxTools()
    {
        return Math.Clamp(MaxTools, 1, MaxToolsLimit);
    }

    /// <summary>
    /// <see cref="MaxToolResultBytes"/> within its range, also after a change at runtime.
    /// </summary>
    internal int BoundedMaxToolResultBytes()
    {
        return Math.Clamp(MaxToolResultBytes, MinToolResultBytes, MaxToolResultBytesLimit);
    }

    /// <summary>
    /// <see cref="ReaderCallTimeout"/> within its range: a value changed after start is never longer
    /// than the longest or shorter than the shortest.
    /// </summary>
    internal TimeSpan BoundedReaderCallTimeout()
    {
        return ReaderCallTimeout < MinReaderCallTimeout
            ? MinReaderCallTimeout
            : ReaderCallTimeout > MaxReaderCallTimeout
                ? MaxReaderCallTimeout
                : ReaderCallTimeout;
    }
}

/// <summary>
/// The hosts, network rules and bounds of the named HTTP connections of the governed HTTP tools
/// (<c>NewHeap:AI:Assistant:HttpConnections</c>, AO-8). A connection's address must use a host of
/// <see cref="AllowedHosts"/>, which replaces the allowed hosts of MCP servers for HTTP connections. Private
/// networks are refused by a switch of their own, <see cref="BlockPrivateNetworks"/>, on by default (AO-17), for
/// every host but those the code names with <c>AllowPrivateHosts</c>. The other network rules of
/// <see cref="NhAssistantMcpOptions"/> apply unchanged: https unless loopback where loopback is allowed,
/// link-local addresses and cloud metadata hosts never, and <see cref="NhAssistantMcpOptions.ConnectTimeout"/>.
/// A request never follows a redirect.
/// </summary>
public sealed class NhAssistantHttpConnectionOptions
{
    /// <summary>The shortest <see cref="RequestTimeout"/>.</summary>
    internal static readonly TimeSpan MinRequestTimeout = TimeSpan.FromSeconds(1);

    /// <summary>The longest <see cref="RequestTimeout"/>.</summary>
    internal static readonly TimeSpan MaxRequestTimeout = TimeSpan.FromMinutes(2);

    /// <summary>The smallest <see cref="MaxResponseBytes"/>.</summary>
    internal const int MinResponseBytes = 1_024;

    /// <summary>The largest <see cref="MaxResponseBytes"/>.</summary>
    internal const int MaxResponseBytesLimit = 4 * 1024 * 1024;

    /// <summary>The smallest <see cref="MaxRequestBytes"/>.</summary>
    internal const int MinRequestBytes = 1_024;

    /// <summary>The largest <see cref="MaxRequestBytes"/>.</summary>
    internal const int MaxRequestBytesLimit = 256 * 1024;

    /// <summary>
    /// Host names or <c>*.</c> suffix patterns the base address of an HTTP connection may use. Empty, the
    /// default, allows none: an installation names the hosts its agents may reach. Unlike the MCP list it lifts
    /// no block of private networks: while <see cref="BlockPrivateNetworks"/> is on, a host that resolves into one
    /// is refused unless the code names it with <c>AllowPrivateHosts</c>. An application's host source
    /// (<c>INhAssistantHttpConnectionHostSource</c>) may add hosts its own data names, read per call.
    /// </summary>
    public IList<string> AllowedHosts { get; set; } = [];

    /// <summary>
    /// Whether a request of an HTTP connection is refused when its host resolves into a private network (10/8,
    /// 172.16/12, 192.168/16, 100.64/10 and IPv6 unique local addresses), with
    /// <c>assistant-http-private-network-blocked</c>: on unless configured otherwise
    /// (<c>NewHeap:AI:Assistant:HttpConnections:BlockPrivateNetworks</c>, AO-17). It is checked when the connection is
    /// made, on every address the DNS lookup returned, so a public name that points inward later is refused too.
    /// Only the hosts the code names with <c>AllowPrivateHosts</c>, as <see cref="AllowedPrivateHosts"/> shortens
    /// that list, are reached in a private network; <see cref="AllowedHosts"/> and an application's host source
    /// never lift it. It is independent of <see cref="NhAssistantMcpOptions.BlockPrivateNetworks"/>, which governs
    /// MCP servers only. Loopback stays under the loopback rule of MCP servers (Development, or
    /// <see cref="NhAssistantMcpOptions.AllowLoopback"/> outside Production), and link-local addresses and cloud
    /// metadata hosts stay refused under every setting.
    /// </summary>
    public bool BlockPrivateNetworks { get; set; } = true;

    /// <summary>
    /// The hosts of the code's <c>AllowPrivateHosts</c> this installation lets HTTP connections reach in a private
    /// network while <see cref="BlockPrivateNetworks"/> is on: exact host names or IP addresses
    /// (<c>NewHeap:AI:Assistant:HttpConnections:AllowedPrivateHosts</c>). Empty, the default, takes the code's list as
    /// it is; a list keeps only those of the code's hosts it names too, so configuration can shorten the code's
    /// list but never add to it. A host must still be on <see cref="AllowedHosts"/> (or come from the
    /// application's host source) to be used at all.
    /// </summary>
    public IList<string> AllowedPrivateHosts { get; set; } = [];

    /// <summary>
    /// The longest one request may take, from sending it to the last byte of its answer: 30 seconds by
    /// default, from one second to two minutes (<c>NewHeap:AI:Assistant:HttpConnections:RequestTimeout</c>).
    /// A request that takes longer fails with <c>assistant-http-timeout</c>.
    /// </summary>
    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// The largest answer the host reads, in bytes: 256 KiB by default, from 1 KiB to 4 MiB
    /// (<c>NewHeap:AI:Assistant:HttpConnections:MaxResponseBytes</c>). The host stops reading a longer
    /// answer, which fails with <c>assistant-http-response-too-large</c>.
    /// </summary>
    public int MaxResponseBytes { get; set; } = 256 * 1024;

    /// <summary>
    /// The largest body <c>http.send</c> sends, in bytes of its JSON: 64 KiB by default, from 1 KiB to
    /// 256 KiB (<c>NewHeap:AI:Assistant:HttpConnections:MaxRequestBytes</c>). A longer body is refused with
    /// <c>assistant-http-body-too-large</c> before anything is sent.
    /// </summary>
    public int MaxRequestBytes { get; set; } = 64 * 1024;

    /// <summary>
    /// Throws when a bound is out of its range, so the host fails at start instead of at the first request.
    /// </summary>
    internal void Validate()
    {
        if (RequestTimeout < MinRequestTimeout || RequestTimeout > MaxRequestTimeout)
        {
            throw new InvalidOperationException(
                "NewHeap:AI:Assistant:HttpConnections:RequestTimeout must be from one second to two minutes.");
        }
        if (MaxResponseBytes is < MinResponseBytes or > MaxResponseBytesLimit)
        {
            throw new InvalidOperationException(
                "NewHeap:AI:Assistant:HttpConnections:MaxResponseBytes must be from 1 KiB to 4 MiB.");
        }
        if (MaxRequestBytes is < MinRequestBytes or > MaxRequestBytesLimit)
        {
            throw new InvalidOperationException(
                "NewHeap:AI:Assistant:HttpConnections:MaxRequestBytes must be from 1 KiB to 256 KiB.");
        }
        if (AllowedHosts.Any(string.IsNullOrWhiteSpace))
        {
            throw new InvalidOperationException(
                "NewHeap:AI:Assistant:HttpConnections:AllowedHosts may not contain an empty host.");
        }
        if (AllowedPrivateHosts.Any(string.IsNullOrWhiteSpace))
        {
            throw new InvalidOperationException(
                "NewHeap:AI:Assistant:HttpConnections:AllowedPrivateHosts may not contain an empty host.");
        }
    }

    /// <summary><see cref="RequestTimeout"/> within its range, also after a change at runtime.</summary>
    internal TimeSpan BoundedRequestTimeout()
    {
        return RequestTimeout < MinRequestTimeout
            ? MinRequestTimeout
            : RequestTimeout > MaxRequestTimeout
                ? MaxRequestTimeout
                : RequestTimeout;
    }

    /// <summary><see cref="MaxResponseBytes"/> within its range, also after a change at runtime.</summary>
    internal int BoundedMaxResponseBytes()
    {
        return Math.Clamp(MaxResponseBytes, MinResponseBytes, MaxResponseBytesLimit);
    }

    /// <summary><see cref="MaxRequestBytes"/> within its range, also after a change at runtime.</summary>
    internal int BoundedMaxRequestBytes()
    {
        return Math.Clamp(MaxRequestBytes, MinRequestBytes, MaxRequestBytesLimit);
    }
}

/// <summary>
/// The host as OAuth client of MCP authorization servers (<c>NewHeap:AI:Assistant:Mcp:OAuth</c>).
/// </summary>
public sealed class NhAssistantMcpOAuthOptions
{
    /// <summary>
    /// The public absolute URL of the assistant's OAuth callback, <c>&lt;prefix&gt;/mcp/oauth/callback</c>.
    /// Required for servers with <c>oauth</c>; https, or http on loopback in Development or with
    /// <see cref="NhAssistantMcpOptions.AllowLoopback"/>.
    /// </summary>
    public string? RedirectUri { get; set; }

    /// <summary>
    /// The public absolute URL of this host's Client ID Metadata Document,
    /// <c>&lt;prefix&gt;/mcp/oauth/client-metadata.json</c>. Optional; when set, an authorization server
    /// that supports such documents identifies the host by it instead of a registration.
    /// </summary>
    public string? ClientMetadataDocumentUri { get; set; }

    /// <summary>The name the host registers with and shows on consent screens.</summary>
    public string ClientName { get; set; } = "NewHeap assistant";

    /// <summary>The host's home page in its client metadata. Optional.</summary>
    public string? ClientUri { get; set; }

    /// <summary>
    /// Origins the callback page may post to or return to. Empty uses the redirect URI's origin.
    /// </summary>
    public IList<string> ReturnOrigins { get; set; } = [];

    /// <summary>How long an authorization may take, from start to completion. At most an hour.</summary>
    public TimeSpan FlowLifetime { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>A token this close to its expiry is renewed before use.</summary>
    public TimeSpan RefreshSkew { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>How long one instance holds the right to renew a connection's tokens.</summary>
    public TimeSpan RefreshLeaseDuration { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>A personal connection unused for this long is removed.</summary>
    public TimeSpan ConnectionRetention { get; set; } = TimeSpan.FromDays(90);

    /// <summary>The number of unfinished authorizations one person may have.</summary>
    public int MaxPendingFlowsPerActor { get; set; } = 5;

    /// <summary>
    /// Throws when configured values are invalid: the URLs must be absolute https (http on loopback
    /// only when <paramref name="allowLoopbackHttp"/>), the return origins bare origins and the
    /// durations bounded. Unconfigured OAuth stays off without an error.
    /// </summary>
    internal void Validate(bool allowLoopbackHttp)
    {
        if (FlowLifetime <= TimeSpan.Zero
            || FlowLifetime > TimeSpan.FromHours(1)
            || RefreshSkew < TimeSpan.Zero
            || RefreshSkew > TimeSpan.FromMinutes(10)
            || RefreshLeaseDuration < TimeSpan.FromSeconds(5)
            || RefreshLeaseDuration > TimeSpan.FromMinutes(5)
            || ConnectionRetention < TimeSpan.FromDays(1)
            || MaxPendingFlowsPerActor is < 1 or > 50)
        {
            throw new InvalidOperationException(
                "NewHeap:AI:Assistant:Mcp:OAuth limits must be bounded: FlowLifetime up to an hour, RefreshSkew up to 10 minutes, RefreshLeaseDuration 5 seconds to 5 minutes, ConnectionRetention at least a day and MaxPendingFlowsPerActor 1 to 50.");
        }
        if (string.IsNullOrWhiteSpace(ClientName) || ClientName.Length > 200)
        {
            throw new InvalidOperationException("NewHeap:AI:Assistant:Mcp:OAuth:ClientName must be set and at most 200 characters.");
        }
        CheckUrl(RedirectUri, nameof(RedirectUri), allowLoopbackHttp);
        CheckUrl(ClientMetadataDocumentUri, nameof(ClientMetadataDocumentUri), allowLoopbackHttp: false);
        CheckUrl(ClientUri, nameof(ClientUri), allowLoopbackHttp);
        if (ClientMetadataDocumentUri is not null && RedirectUri is null)
        {
            throw new InvalidOperationException("NewHeap:AI:Assistant:Mcp:OAuth:ClientMetadataDocumentUri needs RedirectUri.");
        }
        foreach (var origin in ReturnOrigins)
        {
            CheckUrl(origin, nameof(ReturnOrigins), allowLoopbackHttp);
            var uri = new Uri(origin);
            if (uri.AbsolutePath != "/" || uri.Query.Length > 0 || !string.IsNullOrEmpty(uri.UserInfo))
            {
                throw new InvalidOperationException("NewHeap:AI:Assistant:Mcp:OAuth:ReturnOrigins must be origins such as https://app.example.com, without a path.");
            }
        }
    }

    private static void CheckUrl(string? value, string name, bool allowLoopbackHttp)
    {
        if (value is null)
        {
            return;
        }
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || uri.Fragment.Length > 0
            || !string.IsNullOrEmpty(uri.UserInfo)
            || !(uri.Scheme == Uri.UriSchemeHttps
                || (uri.Scheme == Uri.UriSchemeHttp && allowLoopbackHttp && NhAiLoopbackNames.IsLoopbackName(uri))))
        {
            throw new InvalidOperationException(
                $"NewHeap:AI:Assistant:Mcp:OAuth:{name} must be an absolute https URL without a fragment (http only on loopback, in Development or with Mcp:AllowLoopback).");
        }
    }
}
