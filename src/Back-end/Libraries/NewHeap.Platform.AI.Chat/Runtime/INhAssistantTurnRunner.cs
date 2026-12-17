using System.Collections.Concurrent;
using System.Threading.Channels;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.Chat.Runtime;

/// <summary>
/// Runs assistant turns inside the HTTP request that started them, so the request-bound
/// invocation context and caller credentials stay available to tool execution. A person's turn that
/// does not depend on its request (one kept after a disconnect, or one the application starts for a
/// person through <c>INhAssistantConversationTurns</c>) carries the person captured when it started,
/// which its tools authorize instead.
/// </summary>
internal interface INhAssistantTurnRunner
{
    /// <summary>
    /// Validates and claims the conversation, then starts a turn for a new user message.
    /// Expected failures (unknown conversation, busy conversation, invalid message) are returned
    /// before any event is produced.
    /// </summary>
    Task<TaskResult<NhAssistantTurnHandle>> StartMessageTurnAsync(
        NhAssistantMessageTurnRequest request,
        CancellationToken cancellationToken);

    /// <summary>
    /// Validates and claims a conversation that waits for approval, then resumes its turn with the
    /// human decision.
    /// </summary>
    Task<TaskResult<NhAssistantTurnHandle>> StartDecisionTurnAsync(
        NhAssistantDecisionTurnRequest request,
        CancellationToken cancellationToken);

    /// <summary>
    /// Validates the answer to the question a person's chat turn waits for, claims the conversation
    /// and resumes the turn with the answer as the result of its <c>ask_question</c> call (LS21).
    /// Only the question's addressee answers; an expired question is refused and releases the
    /// conversation. Expected failures are returned before any event is produced.
    /// </summary>
    Task<TaskResult<NhAssistantTurnHandle>> StartAnswerTurnAsync(
        NhAssistantAnswerTurnRequest request,
        CancellationToken cancellationToken);

    /// <summary>
    /// Checks what the browser of the person whose turn called a client tool reported, claims the
    /// conversation and resumes the turn with that report as the result of the call. Only that person
    /// reports; a call that no longer waits, or whose wait passed <see cref="NhAssistantLimits.ClientToolLifetime"/>,
    /// is refused, the latter releasing the conversation. Expected failures are returned before any event
    /// is produced.
    /// </summary>
    Task<TaskResult<NhAssistantTurnHandle>> StartClientToolResultTurnAsync(
        NhAssistantClientToolResultTurnRequest request,
        CancellationToken cancellationToken);

    /// <summary>
    /// Claims a person's idle or failed chat and starts the turn that continues it after the application
    /// reported the execution of a proposal approved there (FB61): a turn nobody typed, which stores no
    /// message of the person, reads the chat's history with the report as the application's information
    /// and works with <see cref="NhAssistantFollowUpTurnRequest.Person"/> ambient, whose every effect needs
    /// an approval. Expected failures (unknown chat, agent, subject access, busy chat) are returned before
    /// any event is produced.
    /// </summary>
    Task<TaskResult<NhAssistantTurnHandle>> StartFollowUpTurnAsync(
        NhAssistantFollowUpTurnRequest request,
        CancellationToken cancellationToken);

    /// <summary>
    /// Cancels the running turn of a conversation in this process, or dismisses a pending approval.
    /// Only the owner or the participant who started the turn may do so.
    /// </summary>
    Task<TaskResult> CancelAsync(
        NhAssistantConversationAccess access,
        CancellationToken cancellationToken);

    /// <summary>
    /// Runs one headless turn of an agent in its thread, for a background run. The queued inputs
    /// become the turn's messages. Returns <see cref="NhAssistantAgentTurnResult.Busy"/> when another
    /// turn owns the thread.
    /// </summary>
    Task<NhAssistantAgentTurnResult> RunAgentTurnAsync(
        NhAssistantAgentTurnRequest request,
        CancellationToken cancellationToken);

    /// <summary>
    /// Continues a headless turn that waited for an inline approval, after the decision was stored.
    /// </summary>
    Task<NhAssistantAgentTurnResult> ResumeAgentTurnAsync(
        NhAssistantAgentResumeRequest request,
        CancellationToken cancellationToken);

    /// <summary>
    /// Executes the exact stored invocation of an approved deferred proposal as the agent.
    /// </summary>
    Task<NhAssistantProposalExecutionResult> ExecuteProposalAsync(
        NhAssistantProposalExecutionRequest request,
        CancellationToken cancellationToken);

    /// <summary>
    /// Runs one bounded turn of a consulted agent beside its thread: it reads the thread's working
    /// memory, run summaries and recent history, uses the asker's rights only, records changes as
    /// deferred proposals and writes no messages. It never claims the thread.
    /// </summary>
    Task<Runs.NhAssistantConsultationTurnResult> RunConsultationTurnAsync(
        Runs.NhAssistantConsultationTurnRequest request,
        CancellationToken cancellationToken);
}

/// <param name="ConversationId">Conversation that receives the message.</param>
/// <param name="CallerContext">Authenticated invocation context of the human caller.</param>
/// <param name="Text">User message text.</param>
/// <param name="ClientMessageId">Client-generated id that makes a retried POST detectable.</param>
/// <param name="RequestAborted">Token that cancels the turn when the client disconnects or the caller
/// cancels; <see cref="CancellationToken.None"/> for a turn that outlives its caller
/// (<see cref="NhAssistantOptions.KeepTurnsAfterDisconnect"/>).</param>
/// <param name="ClientContext">Validated page context of the client, or <see langword="null"/>.</param>
internal sealed record NhAssistantMessageTurnRequest(
    Guid ConversationId,
    NhAiInvocationContext CallerContext,
    string Text,
    string? ClientMessageId,
    CancellationToken RequestAborted,
    string Language = "en",
    NhAssistantClientContext? ClientContext = null)
{
    public bool PageScreenshotAvailable { get; init; }

    /// <summary>
    /// The agent side of a turn in an agent thread; <see langword="null"/> in a chat.
    /// </summary>
    public NhAssistantAgentTurnContext? AgentTurn { get; init; }

    /// <summary>
    /// The person captured when the turn started, for a turn that does not depend on the person's
    /// request: the turn makes it ambient, so tools authorize it instead of the request. <see langword="null"/>
    /// for a turn that lives within its request, whose tools authorize the request.
    /// </summary>
    public NhAiPersonInvocation? Person { get; init; }

    /// <summary>
    /// The application's channel that started the turn (<c>INhAssistantConversationTurns</c>), recorded on
    /// the turn's audit events and on its message (EC-3); <see langword="null"/> for the endpoints.
    /// </summary>
    public string? Channel { get; init; }

    /// <summary>
    /// The author the application does not know who wrote the message in its channel (EC-6); the turn then
    /// has no person: <see cref="CallerContext"/> is the agent's, the message names no actor and no turn
    /// person is ambient. <see langword="null"/> for a person's message.
    /// </summary>
    public NhAssistantExternalAuthor? ExternalAuthor { get; init; }

    /// <summary>
    /// The files the person attached to the message, as the application's file source stored them.
    /// The turn opens them with the person's rights and fails with the code of the first refusal.
    /// </summary>
    public IReadOnlyList<NhAiFileReference> Files { get; init; } = [];

    /// <summary>
    /// The client tools the person's browser can run, among those the application declared
    /// (<see cref="NhAssistantRegistrationState.KnownClientTools"/>); empty for a request without a browser.
    /// </summary>
    public IReadOnlySet<string> ClientTools { get; init; } = new HashSet<string>(StringComparer.Ordinal);
}

internal sealed record NhAssistantDecisionTurnRequest(
    Guid ConversationId,
    NhAiInvocationContext CallerContext,
    Guid ApprovalId,
    bool Approve,
    string ExpectedProposalHash,
    string? Reason,
    CancellationToken RequestAborted,
    string Language = "en")
{
    public NhAssistantAgentTurnContext? AgentTurn { get; init; }

    /// <summary>
    /// The caller already satisfied the proposal's approval policy, so the decision is not limited
    /// to the person who started the turn. When the caller is not the agent turn's initiator, the
    /// continuation works for the initiator (<see cref="NhAssistantAgentTurnContext.ContinuedByAnotherPerson"/>).
    /// </summary>
    public bool PolicyAuthorized { get; init; }

    /// <summary>
    /// The person who asked leaves the proposal of a consultation for the subject's approvers instead
    /// of deciding it (CP20); <see cref="Approve"/> is ignored then.
    /// </summary>
    public bool LeaveForApprovers { get; init; }

    /// <inheritdoc cref="NhAssistantMessageTurnRequest.Person"/>
    public NhAiPersonInvocation? Person { get; init; }

    /// <inheritdoc cref="NhAssistantMessageTurnRequest.Channel"/>
    public string? Channel { get; init; }

    /// <inheritdoc cref="NhAssistantMessageTurnRequest.ClientTools"/>
    public IReadOnlySet<string> ClientTools { get; init; } = new HashSet<string>(StringComparer.Ordinal);
}

/// <param name="ConversationId">The person's chat.</param>
/// <param name="TurnId">The turn to start, which the caller audits.</param>
/// <param name="CallerContext">The authorized invocation context of the person the turn runs as: the one
/// whose turn made the reported proposal.</param>
/// <param name="Person">That person, captured as their own request would carry them; the runner makes
/// every tool effect of the turn need an approval.</param>
/// <param name="Language">The language of the turn that approved the proposal.</param>
internal sealed record NhAssistantFollowUpTurnRequest(
    Guid ConversationId,
    Guid TurnId,
    NhAiInvocationContext CallerContext,
    NhAiPersonInvocation Person,
    string Language = "en")
{
    /// <summary>
    /// The channel the turn's audit events record, which tells that nobody typed it.
    /// </summary>
    public string? Channel { get; init; }
}

/// <param name="ConversationId">The chat whose turn waits for the question.</param>
/// <param name="CallerContext">Authenticated invocation context of the person who answers.</param>
/// <param name="QuestionId">The question, the id of its <c>ask_question</c> call.</param>
/// <param name="ChoiceIndex">The zero-based index of the chosen answer.</param>
/// <param name="RequestAborted">Token that fires when the client disconnects.</param>
internal sealed record NhAssistantAnswerTurnRequest(
    Guid ConversationId,
    NhAiInvocationContext CallerContext,
    Guid QuestionId,
    int ChoiceIndex,
    CancellationToken RequestAborted,
    string Language = "en")
{
    /// <inheritdoc cref="NhAssistantMessageTurnRequest.Person"/>
    public NhAiPersonInvocation? Person { get; init; }

    /// <inheritdoc cref="NhAssistantMessageTurnRequest.Channel"/>
    public string? Channel { get; init; }

    /// <inheritdoc cref="NhAssistantMessageTurnRequest.ClientTools"/>
    public IReadOnlySet<string> ClientTools { get; init; } = new HashSet<string>(StringComparer.Ordinal);
}

/// <param name="ConversationId">The chat whose turn waits for the client tool.</param>
/// <param name="CallerContext">Authenticated invocation context of the person who reports.</param>
/// <param name="InvocationId">The client tool call, as the <c>client-tool.requested</c> event named it.</param>
/// <param name="Status">What happened, one of the reportable <see cref="NhAssistantClientToolStatuses"/>.</param>
/// <param name="Outcome">How it ended in the interface, a dash-case code such as <c>saved</c>, or <see langword="null"/>.</param>
/// <param name="Id">The id of what the person created, when the application returns one.</param>
/// <param name="Data">The data the tool declares (<see cref="NhAssistantClientToolBuilder{TInput}.Returns{TResult}"/>), or <see langword="null"/>.</param>
/// <param name="RequestAborted">Token that fires when the client disconnects.</param>
internal sealed record NhAssistantClientToolResultTurnRequest(
    Guid ConversationId,
    NhAiInvocationContext CallerContext,
    Guid InvocationId,
    string? Status,
    string? Outcome,
    string? Id,
    System.Text.Json.JsonElement? Data,
    CancellationToken RequestAborted,
    string Language = "en")
{
    /// <inheritdoc cref="NhAssistantMessageTurnRequest.Person"/>
    public NhAiPersonInvocation? Person { get; init; }

    /// <inheritdoc cref="NhAssistantMessageTurnRequest.ClientTools"/>
    public IReadOnlySet<string> ClientTools { get; init; } = new HashSet<string>(StringComparer.Ordinal);
}

/// <summary>
/// The agent side of a turn in an agent thread: the subject, the run configuration and who the
/// turn acts for.
/// </summary>
internal sealed record NhAssistantAgentTurnContext(
    AssistantThread Thread,
    NhAiSubjectInfo Subject,
    NhAssistantAgentRunOptions Options,
    Guid? RunId,
    string TriggerId,
    string? InitiatorActorId,
    string AccountableOwnerId,
    bool IsRequestTurn)
{
    public int? Attempt { get; init; }

    public string? FencingToken { get; init; }

    /// <summary>
    /// The turn uses its initiator's rights only, never the agent's grants. Set when an approved
    /// proposal of a consultation executes.
    /// </summary>
    public bool DelegatedOnly { get; init; }

    /// <summary>
    /// The turn uses the agent's own rights only: its grants and, where it acts with them, the rights
    /// of the account it answers to, never its initiator's rights, also for an agent whose runs
    /// delegate. Set when an approved proposal of a consultation that executes with the agent's
    /// rights executes.
    /// </summary>
    public bool AgentRightsOnly { get; init; }

    /// <summary>
    /// The turn belongs to a consultation: the consulted agent's own turn, or the execution of a proposal
    /// a consultation left. Such a turn has no <see cref="RunId"/>.
    /// </summary>
    public bool FromConsultation { get; init; }

    /// <summary>
    /// Whether the turn is the agent's own work, as tools read it in
    /// <see cref="NhAiInvocationContext.IsAgentWork"/>: a turn of a run, whatever started it, and of a
    /// consultation. A person's own turn in the thread is not, also when an approver's decision continues
    /// it, and neither is a proposal the application recorded for a person. Those stay a person's work.
    /// </summary>
    public bool IsAgentWork => RunId is not null || FromConsultation;

    /// <summary>
    /// The tokens earlier turns of the same execution of the run used; <see langword="null"/> for a
    /// turn outside a run, which has no token ceiling.
    /// </summary>
    public long? RunTokensUsed { get; init; }

    /// <summary>
    /// The skill the run works in at the start of the turn, and who chose it.
    /// </summary>
    public string? SkillId { get; init; }

    public string? SkillChosenBy { get; init; }

    /// <summary>
    /// The people whose messages the run answers: the authors of the messages among the inputs the
    /// run claimed, such as a message typed while the run worked. A turn of the run reads its own
    /// inputs as well; a turn that continues after a wait has only these. A turn that answers someone
    /// other than its initiator delegates no rights, one that answers someone other than the person its
    /// gateway reads are for makes none, and no personal MCP connection of someone else serves it.
    /// </summary>
    public IReadOnlyList<string> RequestedBy { get; init; } = [];

    /// <summary>
    /// The request turn answers an author the application does not know (EC-6): it has no person, so its
    /// MCP servers serve it as they serve a headless turn, with no person's own connection.
    /// </summary>
    public bool FromExternalAuthor { get; init; }

    /// <summary>
    /// The request turn continues inside the request of another person than its initiator: an approver
    /// decided one of its proposals under the approval policy. That person lends the turn neither
    /// rights nor credentials. The turn works for its initiator as a headless turn does: its MCP
    /// servers use only the initiator's consented credentials, no person's ambient token serves it and
    /// the request's person is not its turn person.
    /// </summary>
    public bool ContinuedByAnotherPerson { get; init; }
}

/// <summary>
/// A message or event the turn receives.
/// </summary>
internal sealed record NhAssistantAgentTurnInput(
    Guid Id,
    string? AuthorActorId,
    string? TriggerId,
    string Text)
{
    public string? PayloadJson { get; init; }

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// The files a person's message carried when it waited for the run (A13). The turn opens them as
    /// attachments, with <see cref="AuthorActorId"/> as actor.
    /// </summary>
    public IReadOnlyList<NhAiFileReference> Files { get; init; } = [];

    /// <summary>
    /// The application's channel a waiting message came through (EC-3), which its message keeps.
    /// </summary>
    public string? Channel { get; init; }

    /// <summary>
    /// The channel's id of the author the application does not know who wrote a waiting message (EC-6);
    /// <see cref="AuthorActorId"/> is then <see langword="null"/>.
    /// </summary>
    public string? ExternalAuthorId { get; init; }

    /// <summary>
    /// The normalized name of that author.
    /// </summary>
    public string? ExternalAuthorName { get; init; }
}

internal sealed record NhAssistantAgentTurnRequest(
    NhAssistantAgentTurnContext AgentTurn,
    IReadOnlyList<NhAssistantAgentTurnInput> Inputs,
    string Language = "en");

internal sealed record NhAssistantAgentResumeRequest(
    NhAssistantAgentTurnContext AgentTurn,
    Guid ApprovalId,
    string Language = "en");

/// <param name="Outcome">One of <see cref="NhAssistantTurnStatuses"/>, or <see cref="Busy"/>.</param>
internal sealed record NhAssistantAgentTurnResult(
    string Outcome,
    string? ErrorCode,
    Guid? TurnId,
    Guid? PendingApprovalId,
    int ToolCalls,
    int InputTokens,
    int OutputTokens,
    int ProposalCount)
{
    /// <summary>
    /// How the turn worked: one of the values in <see cref="NhAssistantRunKinds"/>.
    /// </summary>
    public string Kind { get; init; } = NhAssistantRunKinds.Model;

    /// <summary>
    /// The skill the turn ended in; <see langword="null"/> for the agent's own tools.
    /// </summary>
    public string? SkillId { get; init; }

    /// <summary>
    /// The turn read results with the agent's own grant that some readers of the thread may not see.
    /// </summary>
    public bool UsedRestrictedResults { get; init; }

    /// <summary>
    /// The answer of a rule turn in each supported UI culture, by culture name, for the run's result
    /// per culture; <see langword="null"/> for a model's answer.
    /// </summary>
    public IReadOnlyDictionary<string, string>? LocalizedAnswer { get; init; }

    /// <summary>
    /// The typed result the rules ended the turn with (AO-11), as JSON; <see langword="null"/> for a model's
    /// turn, whose result is the JSON object its answer ends with (<see cref="Answer"/>).
    /// </summary>
    public string? RuleResultJson { get; init; }

    /// <summary>
    /// The typed result the model gave with <c>submit_result</c> that fit the schema of the skill the turn ended
    /// in (AO-16); <see langword="null"/> when none fit.
    /// </summary>
    public string? SubmittedResultJson { get; init; }

    /// <summary>
    /// How often the model called <c>submit_result</c> in the skill the turn ended in (AO-16): a run whose
    /// model called it reads no result from the answer's fenced block.
    /// </summary>
    public int ResultSubmissions { get; init; }

    /// <summary>
    /// Why the last result the model gave with <c>submit_result</c> did not fit, when none fit after it (AO-16).
    /// </summary>
    public Runs.NhAssistantTypedResultCheck? ResultMisfit { get; init; }

    /// <summary>
    /// The text of the turn's answer as the run kept it, for the typed result of a model's turn (AO-11);
    /// set by the run, <see langword="null"/> for a turn that kept none.
    /// </summary>
    public string? Answer { get; init; }

    /// <summary>
    /// The personal MCP servers the turn left out for want of a person's consent to background use or
    /// connection, or because it acted for someone other than the person who asked; the run records
    /// them and tells the person.
    /// </summary>
    public IReadOnlyList<NhAssistantMcpMissingConnection> MissingMcpConnections { get; init; } = [];

    public const string Busy = "busy";

    public static NhAssistantAgentTurnResult BusyResult { get; } = new(Busy, NhAssistantErrorCodes.ConversationBusy, null, null, 0, 0, 0, 0);

    public static NhAssistantAgentTurnResult Failed(string code)
    {
        return new NhAssistantAgentTurnResult(NhAssistantTurnStatuses.Failed, code, null, null, 0, 0, 0, 0);
    }
}

internal sealed record NhAssistantProposalExecutionRequest(
    NhAssistantAgentTurnContext AgentTurn,
    Guid ApprovalId);

/// <param name="Threw">The tool threw, so the outcome of a side effect is unknown.</param>
internal sealed record NhAssistantProposalExecutionResult(bool Succeeded, string? ResultCode, bool Threw = false);

/// <summary>
/// A started turn: its event stream and its completion.
/// </summary>
internal sealed class NhAssistantTurnHandle(
    ChannelReader<NhAssistantTurnEvent> events,
    Task completion)
{
    public ChannelReader<NhAssistantTurnEvent> Events { get; } = events;

    public Task Completion { get; } = completion;
}

/// <summary>
/// In-process registry of running turns for <c>POST cancel</c>. Cancellation reaches only turns
/// that run in the same process; multi-node cancellation is outside the library scope, and an
/// abandoned running turn is recovered after its deadline.
/// </summary>
internal sealed class NhAssistantTurnCancellationRegistry
{
    private readonly ConcurrentDictionary<Guid, Registration> _running = new();

    public CancellationTokenSource Register(
        Guid conversationId,
        Guid turnId,
        CancellationToken requestAborted)
    {
        var source = CancellationTokenSource.CreateLinkedTokenSource(requestAborted);
        _running[conversationId] = new Registration(turnId, source);
        return source;
    }

    public bool Cancel(Guid conversationId)
    {
        if (!_running.TryGetValue(conversationId, out var registration))
        {
            return false;
        }
        registration.Cancelled = true;
        try
        {
            registration.Source.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // The turn finished while it was being cancelled.
        }
        return true;
    }

    public bool WasCancelled(Guid conversationId, Guid turnId)
    {
        return _running.TryGetValue(conversationId, out var registration)
            && registration.TurnId == turnId
            && registration.Cancelled;
    }

    public void Unregister(Guid conversationId, Guid turnId)
    {
        if (_running.TryGetValue(conversationId, out var registration) && registration.TurnId == turnId)
        {
            _running.TryRemove(new KeyValuePair<Guid, Registration>(conversationId, registration));
        }
    }

    private sealed class Registration(Guid turnId, CancellationTokenSource source)
    {
        public Guid TurnId { get; } = turnId;

        public CancellationTokenSource Source { get; } = source;

        public volatile bool Cancelled;
    }
}
