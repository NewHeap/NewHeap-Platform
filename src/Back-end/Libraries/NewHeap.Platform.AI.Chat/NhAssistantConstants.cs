namespace NewHeap.Platform.AI.Chat;

/// <summary>
/// Conversation status values exposed by the assistant HTTP contract.
/// </summary>
public static class NhAssistantConversationStatuses
{
    public const string Idle = "idle";
    public const string Running = "running";
    public const string WaitingForApproval = "waiting-for-approval";
    public const string Failed = "failed";
    public const string Archived = "archived";
}

/// <summary>
/// Conversation kinds: an interactive chat, or the durable thread of one agent about one subject.
/// </summary>
public static class NhAssistantConversationKinds
{
    public const string Chat = "chat";
    public const string Thread = "thread";
}

/// <summary>
/// Who wrote a user message: a person, or a trigger that started an agent on its subject.
/// </summary>
public static class NhAssistantMessageAuthorKinds
{
    public const string Person = "person";
    public const string Trigger = "trigger";

    /// <summary>
    /// The agent's message about what its rules did, written by a rule run without a model.
    /// </summary>
    public const string Rule = "rule";

    /// <summary>
    /// A message the application posted with <see cref="INhAssistantConversationMessages"/>; its role
    /// is <see cref="NhAssistantMessageRoles.Application"/>.
    /// </summary>
    public const string Application = "application";

    /// <summary>
    /// A user message of someone the application does not know, which its channel delivered
    /// (<see cref="NhAssistantExternalAuthor"/>, EC-6): it names no actor, only the author's name.
    /// </summary>
    public const string External = "external";
}

/// <summary>
/// How an agent run worked.
/// </summary>
/// <summary>
/// The run states of an agent. Active agents work; paused agents start no runs and let their
/// events wait; stopped agents end their work and refuse events; agents that are off ignore their
/// triggers while people still start and chat with them. An agent disabled in code with
/// <c>Enabled(false)</c> reports <see cref="ConfiguredOff"/>.
/// </summary>
public static class NhAssistantAgentRunStates
{
    public const string Active = "active";
    public const string Paused = "paused";
    public const string Stopped = "stopped";

    /// <summary>
    /// The agent or skill is switched off: events, schedules, webhooks, hand-offs and follow-ups
    /// are ignored without being queued, while running runs finish, open proposals stay decidable
    /// and people still chat with the agent and start it by hand. Switching it on replays nothing.
    /// <c>StartsOff()</c> in code makes an agent or skill start in this state the first time the
    /// application sees it; an administrator switches it on and off at runtime.
    /// </summary>
    public const string Off = "off";

    public const string ConfiguredOff = "configured-off";

    public static bool IsStored(string? state)
    {
        return state is Active or Paused or Stopped or Off;
    }
}

public static class NhAssistantRunKinds
{
    /// <summary>The agent's model ran the turn.</summary>
    public const string Model = "model";

    /// <summary>The agent's rule handler ran the turn without a model.</summary>
    public const string Rule = "rule";

    /// <summary>The rule handler handed the run over to the model.</summary>
    public const string RuleThenModel = "rule-then-model";
}

/// <summary>
/// Who answers for the runs of a thread.
/// </summary>
public static class NhAssistantAccountabilities
{
    public const string Agent = "agent";
    public const string SubjectResponsible = "subject-responsible";
    public const string ServiceAccount = "service-account";

    public static string From(NhAiAgentAccountability accountability)
    {
        return accountability switch
        {
            NhAiAgentAccountability.SubjectResponsible => SubjectResponsible,
            NhAiAgentAccountability.ServiceAccount => ServiceAccount,
            _ => Agent
        };
    }

    public static bool TryParse(string? name, out NhAiAgentAccountability accountability)
    {
        accountability = name switch
        {
            SubjectResponsible => NhAiAgentAccountability.SubjectResponsible,
            ServiceAccount => NhAiAgentAccountability.ServiceAccount,
            _ => NhAiAgentAccountability.Agent
        };
        return name is Agent or SubjectResponsible or ServiceAccount;
    }
}

/// <summary>
/// Run status values exposed by the assistant HTTP contract.
/// </summary>
public static class NhAssistantRunStatuses
{
    public const string Queued = "queued";
    public const string Running = "running";
    public const string WaitingForApproval = "waiting-for-approval";
    public const string Completed = "completed";
    public const string Failed = "failed";
    public const string Cancelled = "cancelled";

    public static bool IsTerminal(string status)
    {
        return status is Completed or Failed or Cancelled;
    }
}

/// <summary>
/// How a run failed. Transient failures are retried; the others are permanent.
/// </summary>
public static class NhAssistantRunFailureClasses
{
    public const string Transient = "transient";
    public const string Budget = "budget";
    public const string Policy = "policy";
    public const string Validation = "validation";
    public const string Stale = "stale";
    public const string Cancelled = "cancelled";
    public const string Internal = "internal";
}

/// <summary>
/// Status values of a consultation record.
/// </summary>
public static class NhAssistantConsultationStatuses
{
    public const string Running = "running";
    public const string Completed = "completed";
    public const string Failed = "failed";
}

/// <summary>
/// How a proposal of a consultation is decided and whose rights execute it. The route is derived
/// from the stored proposal: its consultation, its mode and its grant source.
/// </summary>
public static class NhAssistantConsultationRoutes
{
    /// <summary>
    /// The person who asked decides it in their own conversation, and it executes in their own
    /// request with their own rights (<c>AskerDecides()</c>).
    /// </summary>
    public const string AskerDecides = "asker-decides";

    /// <summary>
    /// The subject's approvers decide it, and it executes later with the asker's rights
    /// (<c>AtSubject(NhAssistantConsultationRights.Asker)</c>, the route of <c>Proposals(true)</c>).
    /// </summary>
    public const string SubjectAskerRights = "subject-asker-rights";

    /// <summary>
    /// The subject's approvers other than the asker decide it, and it executes with the consulted
    /// agent's own rights (<c>AtSubject(NhAssistantConsultationRights.Agent)</c>).
    /// </summary>
    public const string SubjectAgentRights = "subject-agent-rights";

    /// <summary>
    /// The route of a stored proposal, or <see langword="null"/> for a proposal that no consultation
    /// left.
    /// </summary>
    public static string? Of(Guid? consultationId, string mode, NhAiGrantSource grantSource)
    {
        if (consultationId is null)
        {
            return null;
        }
        if (string.Equals(mode, NhAssistantApprovalModes.Inline, StringComparison.Ordinal))
        {
            return AskerDecides;
        }

        return grantSource is NhAiGrantSource.Agent or NhAiGrantSource.Accountable
            ? SubjectAgentRights
            : SubjectAskerRights;
    }
}

/// <summary>
/// Why a call of a consulted agent that changes something was not proposed, as the consulted model
/// and the audit read it next to <see cref="NhAssistantErrorCodes.ConsultProposalRefused"/>.
/// </summary>
public static class NhAssistantConsultationRefusalReasons
{
    /// <summary>The consultation has no route that is configured and switched on.</summary>
    public const string NoRoute = "no-route";

    /// <summary>The approval policy keeps the person who caused it out (four-eyes).</summary>
    public const string FourEyes = "four-eyes";

    /// <summary>The asking person is no approver of the call under its approval policy.</summary>
    public const string AskerNotApprover = "asker-not-approver";

    /// <summary>
    /// Nobody waits for a decision: the asking turn is no person's turn in their own request, such as
    /// an MCP call, a headless agent run or a nested consultation.
    /// </summary>
    public const string AskerNotWaiting = "asker-not-waiting";

    /// <summary>A decision of the asking person already waits in the asking turn or consultation.</summary>
    public const string DecisionWaiting = "decision-waiting";

    /// <summary>The consulted agent answers to the subject's responsible person.</summary>
    public const string AgentAnswersToPerson = "agent-answers-to-person";

    /// <summary>The subject is the whole application.</summary>
    public const string WholeApplication = "whole-application";

    /// <summary>The approval policy names no approver other than the person who caused it.</summary>
    public const string NoApprover = "no-approver";

    /// <summary>The consulted agent's own rights do not allow the call.</summary>
    public const string AgentNotGranted = "agent-not-granted";

    /// <summary>
    /// The asking person already has <see cref="NhAssistantLimits.MaxOpenConsultationProposalsPerAsker"/>
    /// open proposals at the subject that execute with the agent's rights.
    /// </summary>
    public const string OpenLimit = "open-limit";

    /// <summary>
    /// The application executes the tool's approved proposals itself
    /// (<see cref="NhAssistantBuilder.ExecuteInApplication"/>), so the asking person cannot decide the
    /// call in their own conversation; it waits at the subject when a route there applies.
    /// </summary>
    public const string ApplicationExecutes = "application-executes";
}

public static class NhAssistantQueuedInputKinds
{
    public const string Message = "message";
    public const string Event = "event";
}

public static class NhAssistantApprovalModes
{
    public const string Inline = "inline";
    public const string Deferred = "deferred";

    public static string From(NhAiApprovalMode mode)
    {
        return mode == NhAiApprovalMode.Deferred ? Deferred : Inline;
    }

    /// <summary>
    /// The mode a proposal recorded, as <see cref="From"/> stored it.
    /// </summary>
    internal static NhAiApprovalMode ToMode(string? mode)
    {
        return string.Equals(mode, Deferred, StringComparison.Ordinal) ? NhAiApprovalMode.Deferred : NhAiApprovalMode.Inline;
    }
}

/// <summary>
/// What happened to a deferred proposal whose lifetime ended without a decision (AO-20), as the
/// <c>ResultCode</c> of <see cref="NhAssistantAuditEventKind.AgentProposalExpired"/> and
/// <see cref="NhAssistantAuditEventKind.AgentProposalWithdrawnAfterEscalation"/> names it.
/// </summary>
public static class NhAssistantProposalExpiryActions
{
    /// <summary>The proposal was withdrawn as <c>expired</c> (<see cref="NhAiApprovalExpiryAction.Withdraw"/>).</summary>
    public const string Withdraw = "withdraw";

    /// <summary>
    /// The proposal was withdrawn as <c>expired</c> and its run failed with <c>assistant-approval-expired</c>
    /// (<see cref="NhAiApprovalExpiryAction.FailRun"/>).
    /// </summary>
    public const string FailRun = "fail-run";

    /// <summary>
    /// The code of what a policy that ends with <paramref name="action"/> did to a proposal it did not escalate:
    /// an escalation that could not take place withdraws the proposal.
    /// </summary>
    internal static string Of(NhAiApprovalExpiryAction? action)
    {
        return action == NhAiApprovalExpiryAction.FailRun ? FailRun : Withdraw;
    }
}

/// <summary>
/// Message role values exposed by the assistant HTTP contract.
/// </summary>
public static class NhAssistantMessageRoles
{
    public const string User = "user";
    public const string Assistant = "assistant";
    public const string Tool = "tool";

    /// <summary>
    /// A message the application posted into the conversation with
    /// <see cref="INhAssistantConversationMessages"/>, such as the result of a long-running export.
    /// People see it as the application's; a later turn gives it to the model as information from
    /// the application, never as a person's request or as instructions.
    /// </summary>
    public const string Application = "application";
}

/// <summary>
/// The caller's relation to a conversation, exposed by the assistant HTTP contract.
/// </summary>
public static class NhAssistantParticipantRoles
{
    public const string Owner = "owner";
    public const string Participant = "participant";
}

/// <summary>
/// How a participant joined a shared conversation.
/// </summary>
public static class NhAssistantParticipantSources
{
    /// <summary>
    /// The participant opened the owner's invitation link.
    /// </summary>
    public const string Link = "link";

    /// <summary>
    /// The owner invited the participant through the application's participant directory.
    /// </summary>
    public const string Invitation = "invitation";

    /// <summary>
    /// The person has a role on the subject of an agent thread. The row follows the subject access
    /// resolver: it is created on first use, and removed when the person opens the thread without a
    /// role or <c>INhAiSubjectAccess.RefreshAsync</c> finds the role ended. It grants nothing by
    /// itself: live updates and notifications ask the resolver when they are sent.
    /// </summary>
    public const string Subject = "subject";
}

/// <summary>
/// Tool-call status values exposed by the assistant HTTP contract.
/// </summary>
public static class NhAssistantToolCallStatuses
{
    public const string Running = "running";
    public const string Succeeded = "succeeded";
    public const string Failed = "failed";
    public const string AwaitingApproval = "awaiting-approval";
    public const string Rejected = "rejected";

    /// <summary>
    /// The deferred proposal of the call closed without running it: it expired, was withdrawn or
    /// became stale. Its approval names the reason.
    /// </summary>
    public const string NotExecuted = "not-executed";

    /// <summary>
    /// An <c>ask_question</c> call that waits for its addressee's answer. It ends as
    /// <see cref="Succeeded"/> with the answer as its result, as <see cref="Failed"/> with
    /// <see cref="NhAssistantErrorCodes.QuestionExpired"/>, or as <see cref="NotExecuted"/> with
    /// <see cref="NhAssistantErrorCodes.QuestionCancelled"/> when the turn was stopped.
    /// </summary>
    public const string AwaitingAnswer = "awaiting-answer";

    /// <summary>
    /// A call of a client tool (<see cref="NhAssistantBuilder.AddClientTool{TInput}"/>) that waits for the
    /// browser of the person whose turn it is to run it in the application's own interface. It ends as
    /// <see cref="Succeeded"/> with what the browser reported as its result, as <see cref="NotExecuted"/>
    /// when the person declined it, the browser could not run it or the turn was stopped, or as
    /// <see cref="Failed"/> when the browser failed or nothing came back within
    /// <see cref="NhAssistantLimits.ClientToolLifetime"/>.
    /// </summary>
    public const string AwaitingClient = "awaiting-client";
}

/// <summary>
/// What a browser reports after it ran a client tool (<see cref="NhAssistantBuilder.AddClientTool{TInput}"/>)
/// in the application's own interface, and the status of a waiting client tool as the conversation shows it.
/// </summary>
public static class NhAssistantClientToolStatuses
{
    /// <summary>The call waits for the browser of the person whose turn it is.</summary>
    public const string Pending = "pending";

    /// <summary>
    /// The browser ran the tool, for example it navigated, or it opened the form and the person saved or
    /// cancelled it; the reported outcome says how it ended.
    /// </summary>
    public const string Completed = "completed";

    /// <summary>The person declined to let the application run it.</summary>
    public const string Declined = "declined";

    /// <summary>
    /// The browser has no handler for the tool, or the handler cannot run it for these arguments, such
    /// as a route the application does not allow.
    /// </summary>
    public const string Unavailable = "unavailable";

    /// <summary>The handler failed.</summary>
    public const string Failed = "failed";

    /// <summary>Nothing came back within <see cref="NhAssistantLimits.ClientToolLifetime"/>.</summary>
    public const string Expired = "expired";

    /// <summary>The turn was stopped while the call waited.</summary>
    public const string Cancelled = "cancelled";

    /// <summary>
    /// Whether a browser may report <paramref name="status"/>: <see cref="Completed"/>,
    /// <see cref="Declined"/>, <see cref="Unavailable"/> or <see cref="Failed"/>.
    /// </summary>
    public static bool IsReportable(string? status)
    {
        return status is Completed or Declined or Unavailable or Failed;
    }
}

/// <summary>
/// The bounds of client tools and of what a browser reports after it ran one.
/// </summary>
public static class NhAssistantClientToolLimits
{
    /// <summary>The most characters of the outcome, a dash-case code such as <c>saved</c>.</summary>
    public const int MaxOutcomeLength = 40;

    /// <summary>The most characters of the id of what the person created, when the application returns one.</summary>
    public const int MaxIdLength = 64;

    /// <summary>
    /// The most bytes of the JSON data a browser may return for a tool that declares
    /// <see cref="NhAssistantClientToolBuilder{TInput}.Returns{TResult}"/>, before it is bound.
    /// </summary>
    public const int MaxDataBytes = 4_096;

    /// <summary>The most client tool ids a browser declares it can run in one request.</summary>
    public const int MaxDeclaredTools = 64;

    /// <summary>The longest description of a client tool.</summary>
    public const int MaxDescriptionLength = 1_024;
}

/// <summary>
/// The status of a question an agent asked with <c>ask_question</c> in a person's chat, as the
/// conversation shows it (<c>run.AllowQuestions()</c>).
/// </summary>
public static class NhAssistantQuestionStatuses
{
    /// <summary>The question waits for its addressee, and the turn waits with it.</summary>
    public const string Pending = "pending";

    /// <summary>The addressee chose an answer and the turn continued with it.</summary>
    public const string Answered = "answered";

    /// <summary>Nobody answered within the turn's wait limit, <see cref="NhAssistantLimits.ApprovalLifetime"/>.</summary>
    public const string Expired = "expired";

    /// <summary>The turn was stopped while the question waited.</summary>
    public const string Cancelled = "cancelled";
}

/// <summary>
/// The bounds of a question an agent asks with <c>ask_question</c>: a question that breaks them is
/// not posted, and the model reads <see cref="NhAssistantErrorCodes.QuestionInvalid"/> instead.
/// </summary>
public static class NhAssistantQuestionLimits
{
    /// <summary>The most characters of the question.</summary>
    public const int MaxQuestionLength = 500;

    /// <summary>The fewest choices a question offers.</summary>
    public const int MinChoices = 2;

    /// <summary>The most choices a question offers.</summary>
    public const int MaxChoices = 6;

    /// <summary>The most characters of one choice.</summary>
    public const int MaxChoiceLength = 100;
}

/// <summary>
/// The bounds of the plan an agent keeps with <c>update_plan</c> (<c>run.KeepPlan()</c>): an update
/// that breaks them changes nothing, and the model reads <see cref="NhAssistantErrorCodes.PlanInvalid"/>
/// or <see cref="NhAssistantErrorCodes.PlanUpdateLimitReached"/> instead.
/// </summary>
public static class NhAssistantPlanLimits
{
    /// <summary>The most steps of one plan.</summary>
    public const int MaxSteps = 10;

    /// <summary>The most characters of one step, after its white space is collapsed.</summary>
    public const int MaxStepLength = 160;

    /// <summary>
    /// The most updates of the plan in one turn, across the parts of a turn that waited and continued.
    /// Every update also counts as a tool call of the turn.
    /// </summary>
    public const int MaxUpdatesPerTurn = 20;
}

/// <summary>
/// The status of one step of an agent's plan, as the assistant HTTP contract names it.
/// </summary>
public static class NhAssistantPlanStepStatuses
{
    /// <summary>The agent has not started the step.</summary>
    public const string Pending = "pending";

    /// <summary>The agent works on the step; at most one step of a plan is in progress.</summary>
    public const string InProgress = "in-progress";

    /// <summary>The agent finished the step.</summary>
    public const string Completed = "completed";

    public static bool IsKnown(string? status)
    {
        return status is Pending or InProgress or Completed;
    }
}

/// <summary>
/// Why a stale proposal no longer fits, as exposed by the assistant HTTP contract.
/// </summary>
public static class NhAssistantStaleKinds
{
    public const string Changed = "changed";

    public const string AlreadyDone = "already-done";

    public const string NotApplicable = "not-applicable";

    public static string From(NhAiStaleKind kind)
    {
        return kind switch
        {
            NhAiStaleKind.AlreadyDone => AlreadyDone,
            NhAiStaleKind.NotApplicable => NotApplicable,
            _ => Changed
        };
    }
}

/// <summary>
/// Why a run's proposal for another object was not placed at that object, as the tool result of
/// <see cref="NhAssistantErrorCodes.ProposalNotPlaced"/> names it for the model and the audit records it.
/// </summary>
public static class NhAssistantPlacementReasons
{
    /// <summary>
    /// The agent does not work on the object's type, or not in its scope: a per-division agent places
    /// only in its own division.
    /// </summary>
    public const string DoesNotWorkOn = "does-not-work-on";

    /// <summary>
    /// The object does not exist, or the call names no object the platform can confirm.
    /// </summary>
    public const string NotFound = "not-found";

    /// <summary>
    /// The account the run answers to may not read the object.
    /// </summary>
    public const string NoAccess = "no-access";

    /// <summary>
    /// Nobody answers for the agent at the object, for example an agent that answers to the
    /// subject's responsible person at an object without one, so the proposal cannot wait there.
    /// </summary>
    public const string NoAccountableOwner = "no-accountable-owner";

    /// <summary>
    /// The run placed <see cref="NhAssistantLimits.MaxPlacedProposalsPerRun"/> proposals already.
    /// </summary>
    public const string Limit = "limit";
}

/// <summary>
/// The moments at which a proposal guard closed a proposal, as recorded in audit events.
/// </summary>
public static class NhAssistantInvalidationStages
{
    public const string Revalidation = "revalidation";

    public const string Decision = "decision";

    public const string Execution = "execution";
}

/// <summary>
/// Approval status values exposed by the assistant HTTP contract.
/// </summary>
public static class NhAssistantApprovalStatuses
{
    public const string Pending = "pending";
    public const string Approved = "approved";
    public const string Rejected = "rejected";
    public const string Expired = "expired";

    /// <summary>
    /// The run was cancelled or the policy withdrew the proposal on expiry.
    /// </summary>
    public const string Withdrawn = "withdrawn";

    /// <summary>
    /// The subject changed after the proposal, so it was closed without executing.
    /// </summary>
    public const string Stale = "stale";

    /// <summary>
    /// An approved deferred proposal is executing.
    /// </summary>
    public const string Executing = "executing";

    public const string Executed = "executed";

    public const string ExecutionFailed = "execution-failed";

    /// <summary>
    /// The worker stopped during a non-idempotent call, so it is unknown whether the effect
    /// happened. An approver re-executes or resolves it.
    /// </summary>
    public const string ExecutionUnknown = "execution-unknown";

    /// <summary>
    /// The approved deferred proposal of a tool the application executes
    /// (<see cref="NhAssistantBuilder.ExecuteInApplication"/>) was handed to the application's
    /// <see cref="INhAssistantProposalExecutor"/> and waits for its report
    /// (<see cref="INhAssistantProposalExecutionReports"/>) until the tool's report deadline.
    /// </summary>
    public const string AwaitingApplication = "awaiting-application";

    /// <summary>
    /// An approver confirmed the outcome of an uncertain execution.
    /// </summary>
    public const string Resolved = "resolved";

    /// <summary>
    /// Recorded by a shadow run; never notified or executed.
    /// </summary>
    public const string Shadow = "shadow";

    /// <summary>
    /// A shadow proposal that a newer shadow proposal of the agent for the same objects replaced
    /// within its proposal lifetime, as the approval policy's
    /// <see cref="NhAiDuplicateProposals.Supersede"/> replaces a pending live proposal; the newer one
    /// is named by its <c>supersededByApprovalId</c>. Never notified or executed.
    /// </summary>
    public const string ShadowSuperseded = "shadow-superseded";

    public static bool IsClosed(string status)
    {
        return status is Rejected or Expired or Withdrawn or Stale or Executed or ExecutionFailed or Resolved or Shadow or ShadowSuperseded;
    }

    /// <summary>
    /// Whether a proposal in this status was recorded by a shadow run: <see cref="Shadow"/> or
    /// <see cref="ShadowSuperseded"/>. Nobody decides, is notified of or counts such a proposal.
    /// </summary>
    public static bool IsShadow(string status)
    {
        return status is Shadow or ShadowSuperseded;
    }

    /// <summary>
    /// Whether people may say what was wrong with a proposal in this status: it was rejected, or it
    /// closed without anyone acting on it.
    /// </summary>
    public static bool AcceptsFeedback(string status)
    {
        return status is Rejected or Expired or Withdrawn or Stale;
    }
}

/// <summary>
/// What a feedback record is about. Only agent proposals take feedback today.
/// </summary>
public static class NhAssistantFeedbackTargetKinds
{
    public const string AgentProposal = "agent-proposal";
}

/// <summary>
/// How a person rated an assistant message in a chat.
/// </summary>
public static class NhAssistantMessageFeedbackRatings
{
    /// <summary>
    /// The answer helped.
    /// </summary>
    public const string Up = "up";

    /// <summary>
    /// The answer did not help.
    /// </summary>
    public const string Down = "down";

    public static IReadOnlyList<string> All { get; } =
    [
        Up,
        Down
    ];

    public static bool IsKnown(string? rating)
    {
        return rating is not null && All.Contains(rating, StringComparer.Ordinal);
    }
}

/// <summary>
/// Why an assistant message did not help. A person may add one to a
/// <see cref="NhAssistantMessageFeedbackRatings.Down"/> rating.
/// </summary>
public static class NhAssistantMessageFeedbackCategories
{
    /// <summary>
    /// The answer is factually wrong.
    /// </summary>
    public const string Incorrect = "incorrect";

    /// <summary>
    /// The answer leaves out what was asked for.
    /// </summary>
    public const string Incomplete = "incomplete";

    /// <summary>
    /// The answer is about something else than the question.
    /// </summary>
    public const string NotWhatIAsked = "not-what-i-asked";

    /// <summary>
    /// The assistant did, or proposed, the wrong thing in the application.
    /// </summary>
    public const string WrongAction = "wrong-action";

    /// <summary>
    /// Only the text explains.
    /// </summary>
    public const string Other = "other";

    public static IReadOnlyList<string> All { get; } =
    [
        Incorrect,
        Incomplete,
        NotWhatIAsked,
        WrongAction,
        Other
    ];

    public static bool IsKnown(string? category)
    {
        return category is not null && All.Contains(category, StringComparer.Ordinal);
    }
}

/// <summary>
/// Why a person turned down an agent proposal. Each category belongs to one
/// <see cref="NhAssistantProposalFeedbackGroups">group</see>; only the <c>wrong</c> group says the
/// agent was wrong.
/// </summary>
public static class NhAssistantProposalFeedbackCategories
{
    /// <summary>
    /// The proposal is factually wrong.
    /// </summary>
    public const string Incorrect = "incorrect";

    /// <summary>
    /// The right action with the wrong values.
    /// </summary>
    public const string WrongValue = "wrong-value";

    /// <summary>
    /// The change is unnecessary.
    /// </summary>
    public const string NotNeeded = "not-needed";

    /// <summary>
    /// Right, but not at this moment.
    /// </summary>
    public const string NotNow = "not-now";

    /// <summary>
    /// Already done or in progress elsewhere.
    /// </summary>
    public const string AlreadyDone = "already-done";

    /// <summary>
    /// Against policy, or beyond what the agent should do.
    /// </summary>
    public const string NotAllowed = "not-allowed";

    /// <summary>
    /// Only the text explains.
    /// </summary>
    public const string Other = "other";

    public static IReadOnlyList<string> All { get; } =
    [
        Incorrect,
        WrongValue,
        NotNeeded,
        NotNow,
        AlreadyDone,
        NotAllowed,
        Other
    ];

    public static bool IsKnown(string? category)
    {
        return category is not null && All.Contains(category, StringComparer.Ordinal);
    }

    /// <summary>
    /// The group of a known category.
    /// </summary>
    public static string GroupOf(string category)
    {
        return category switch
        {
            Incorrect or WrongValue or NotNeeded => NhAssistantProposalFeedbackGroups.Wrong,
            NotNow or AlreadyDone => NhAssistantProposalFeedbackGroups.RightButNotNow,
            NotAllowed => NhAssistantProposalFeedbackGroups.NotAllowed,
            Other => NhAssistantProposalFeedbackGroups.Other,
            _ => throw new ArgumentOutOfRangeException(nameof(category), category, "Unknown feedback category.")
        };
    }
}

/// <summary>
/// The groups of <see cref="NhAssistantProposalFeedbackCategories"/>. Analysis never counts
/// <see cref="RightButNotNow"/> as a mistake of the agent.
/// </summary>
public static class NhAssistantProposalFeedbackGroups
{
    public const string Wrong = "wrong";
    public const string RightButNotNow = "right-but-not-now";
    public const string NotAllowed = "not-allowed";
    public const string Other = "other";
}

/// <summary>
/// Turn completion status values used by the <c>turn.completed</c> event.
/// </summary>
public static class NhAssistantTurnStatuses
{
    public const string Completed = "completed";
    public const string WaitingForApproval = "waiting-for-approval";
    public const string Cancelled = "cancelled";
    public const string Failed = "failed";

    /// <summary>
    /// The turn still runs: only the result of <c>INhAssistantConversationTurns.WaitAsync</c> says so,
    /// when its bound passed first. It is never a <c>turn.completed</c> status.
    /// </summary>
    public const string Running = "running";

    /// <summary>
    /// The message waits for the next run of the agent whose run works in the thread: only the result of
    /// <c>INhAssistantConversationTurns.SendAsync</c> to a channel thread says so, as <c>202 Accepted</c> does
    /// for <c>POST conversations/{id}/messages</c>. It is never a <c>turn.completed</c> status.
    /// </summary>
    public const string Queued = "queued";
}

/// <summary>
/// Idempotency lease status values.
/// </summary>
public static class NhAssistantLeaseStatuses
{
    public const string InProgress = "in-progress";
    public const string Completed = "completed";
}

/// <summary>
/// Stable, content-free assistant failure codes. Front-ends localize them through
/// <c>nh-assistant.errors.&lt;code&gt;</c>.
/// </summary>
public static class NhAssistantErrorCodes
{
    public const string Disabled = "assistant-disabled";
    public const string ConversationNotFound = "assistant-conversation-not-found";
    public const string ConversationBusy = "assistant-conversation-busy";
    public const string AgentNotFound = "assistant-agent-not-found";
    public const string AgentForbidden = "assistant-agent-forbidden";
    public const string MessageInvalid = "assistant-message-invalid";
    public const string MessageTooLong = "assistant-message-too-long";
    public const string MessageDuplicate = "assistant-message-duplicate";
    public const string TitleInvalid = "assistant-title-invalid";
    public const string ApprovalNotFound = "assistant-approval-not-found";
    public const string ApprovalNotPending = "assistant-approval-not-pending";
    public const string ApprovalDecisionInvalid = "assistant-approval-decision-invalid";
    public const string ProposalHashMismatch = "assistant-proposal-hash-mismatch";
    public const string ApprovalExpired = "assistant-approval-expired";
    public const string ApprovalInvalid = "assistant-approval-invalid";
    public const string BudgetExhausted = "assistant-budget-exhausted";
    public const string ToolCallLimitReached = "assistant-tool-call-limit-reached";
    public const string TurnTimeout = "assistant-turn-timeout";
    public const string ModelUnavailable = "assistant-model-unavailable";

    /// <summary>
    /// Neither the turn's model profile nor any of its fallbacks permits the data classification of
    /// the agent or its skill (<c>DataClassification(...)</c>). The turn fails at once, and a run is
    /// not retried: another attempt would be refused the same way.
    /// </summary>
    public const string ClassificationNotPermitted = "assistant-classification-not-permitted";

    /// <summary>
    /// Neither the turn's model profile nor any of its fallbacks permits the assistant's execution region
    /// (<c>UseExecutionRegion</c>, <c>local</c> by default) for the turn's data classification. The turn
    /// fails at once, and a run is not retried (failure class <c>policy</c>): another attempt would be
    /// refused the same way until a profile of the chain permits the region.
    /// </summary>
    public const string ModelRegionDenied = "assistant-model-region-denied";

    /// <summary>
    /// The application registered no file source (<c>UseFileSource</c>), so turns take no files.
    /// </summary>
    public const string FilesUnavailable = "assistant-files-unavailable";

    /// <summary>
    /// The agent, or the skill the turn works in, does not accept files: it was not switched on with
    /// <c>AcceptsFiles()</c> in code or in the administration.
    /// </summary>
    public const string FilesNotAccepted = "assistant-files-not-accepted";

    /// <summary>
    /// A tool result or a message names a file with an invalid reference.
    /// </summary>
    public const string FileReferenceInvalid = "assistant-file-reference-invalid";

    /// <summary>
    /// The application's file source does not know the file, or no longer has it.
    /// </summary>
    public const string FileNotFound = "assistant-file-not-found";

    /// <summary>
    /// The actor of the turn may not read the file.
    /// </summary>
    public const string FileForbidden = "assistant-file-forbidden";

    /// <summary>
    /// The application's file source could not open the file for another reason.
    /// </summary>
    public const string FileUnavailable = "assistant-file-unavailable";

    /// <summary>
    /// The reading tool that received the file, a reader of the application or an MCP server set up
    /// as reader, failed or returned no text. No other reader is asked for the same file.
    /// </summary>
    public const string FileReaderFailed = "assistant-file-reader-failed";

    /// <summary>
    /// The file is larger than <see cref="NhAssistantLimits.MaxFileBytes"/> or the lower limit of the
    /// agent or skill.
    /// </summary>
    public const string FileTooLarge = "assistant-file-too-large";

    /// <summary>
    /// The file has more pages than <see cref="NhAssistantLimits.MaxFilePages"/> or the lower limit of
    /// the agent or skill.
    /// </summary>
    public const string FileTooManyPages = "assistant-file-too-many-pages";

    /// <summary>
    /// The turn would read more files than <see cref="NhAssistantLimits.MaxFilesPerTurn"/> or the
    /// lower limit of the agent or skill.
    /// </summary>
    public const string FileCountLimit = "assistant-file-count-limit";

    /// <summary>
    /// The turn's files would exceed <see cref="NhAssistantLimits.MaxFileTokensPerTurn"/>, the lower
    /// limit of the agent or skill, or the input budget of its model profile.
    /// </summary>
    public const string FileTokenLimit = "assistant-file-token-limit";

    /// <summary>
    /// The model profile that serves the turn does not read files of this media type
    /// (<c>AcceptMediaTypes</c>). The refusal names the type.
    /// </summary>
    public const string FileTypeNotSupported = "assistant-file-type-not-supported";

    /// <summary>
    /// An upload is not one file part named <c>file</c> with a name and content, or lacks the upload
    /// request header.
    /// </summary>
    public const string FileUploadInvalid = "assistant-file-upload-invalid";

    /// <summary>
    /// People may not upload files of this media type (<see cref="NhAssistantUploadOptions.AcceptedMediaTypes"/>),
    /// or the content does not match the media type the upload declares.
    /// </summary>
    public const string FileTypeNotAccepted = "assistant-file-type-not-accepted";

    /// <summary>
    /// The application's file source refused to store an upload.
    /// </summary>
    public const string FileUploadRefused = "assistant-file-upload-refused";

    /// <summary>
    /// The application's file source could not store an upload right now, or its upload scanner
    /// (<see cref="INhAssistantUploadScanner"/>) could not scan it.
    /// </summary>
    public const string FileUploadFailed = "assistant-file-upload-failed";

    /// <summary>
    /// The application's upload scanner (<see cref="INhAssistantUploadScanner"/>) refused the upload,
    /// for example because it found malware. Nothing was stored.
    /// </summary>
    public const string FileScanRefused = "assistant-file-scan-refused";

    public const string TurnFailed = "assistant-turn-failed";
    public const string ContextUnavailable = "assistant-context-unavailable";

    /// <summary>
    /// Only the owner may share, invite, remove participants or delete the conversation.
    /// </summary>
    public const string OwnerRequired = "assistant-owner-required";

    /// <summary>
    /// The pending approval belongs to the turn of another participant.
    /// </summary>
    public const string ApprovalForbidden = "assistant-approval-forbidden";

    /// <summary>
    /// Only the owner or the participant who started the turn may stop it.
    /// </summary>
    public const string TurnForbidden = "assistant-turn-forbidden";

    /// <summary>
    /// The invitation link is unknown, revoked or replaced.
    /// </summary>
    public const string ShareLinkInvalid = "assistant-share-link-invalid";

    public const string ParticipantNotFound = "assistant-participant-not-found";

    public const string ParticipantLimitReached = "assistant-participant-limit-reached";

    /// <summary>
    /// The application registered no participant directory, so direct invitations are unavailable.
    /// </summary>
    public const string DirectoryUnavailable = "assistant-directory-unavailable";

    /// <summary>
    /// Web Push is not configured on the server.
    /// </summary>
    public const string PushUnavailable = "assistant-push-unavailable";

    /// <summary>
    /// The push subscription has an invalid shape or an endpoint outside the allowed push services.
    /// </summary>
    public const string PushSubscriptionInvalid = "assistant-push-subscription-invalid";

    /// <summary>
    /// A change of the caller's notification preferences (<c>PUT notifications</c>) names an alert kind
    /// that is not registered. Nothing was saved.
    /// </summary>
    public const string NotificationKindUnknown = "assistant-notification-kind-unknown";

    /// <summary>
    /// A change of the caller's notification preferences mutes an alert kind that is required or does
    /// not let people mute it. Nothing was saved.
    /// </summary>
    public const string NotificationMuteNotAllowed = "assistant-notification-mute-not-allowed";

    /// <summary>
    /// A change of the caller's notification preferences sets a digest time for an alert kind that is
    /// delivered immediately or does not let people choose the time. Nothing was saved.
    /// </summary>
    public const string NotificationDigestTimeNotAllowed = "assistant-notification-digest-time-not-allowed";

    /// <summary>
    /// A change of the caller's notification preferences turns a channel off for an alert kind that does
    /// not let people choose its channels. Nothing was saved.
    /// </summary>
    public const string NotificationChannelsNotAllowed = "assistant-notification-channels-not-allowed";

    /// <summary>
    /// A digest time in a change of the caller's notification preferences is not a time of day as
    /// <c>HH:mm</c>, such as <c>07:30</c>, or a list of digest times is empty or has more than
    /// <see cref="Entities.AssistantAlertKindSetting.MaxDigestTimes"/>. Nothing was saved.
    /// </summary>
    public const string NotificationDigestTimeInvalid = "assistant-notification-digest-time-invalid";

    /// <summary>
    /// A change of the caller's notification preferences sets quiet hours for an alert kind that does not
    /// let people choose them. Nothing was saved.
    /// </summary>
    public const string NotificationQuietHoursNotAllowed = "assistant-notification-quiet-hours-not-allowed";

    /// <summary>
    /// Quiet hours in a change of the caller's notification preferences are not a start and an end as
    /// <c>HH:mm</c> that differ. Nothing was saved.
    /// </summary>
    public const string NotificationQuietHoursInvalid = "assistant-notification-quiet-hours-invalid";

    /// <summary>
    /// An impersonation session (an access token with the NewHeap impersonation origin) acts as the
    /// person, but does not grant anything in the person's name that outlives the session: consent to
    /// background use of an MCP server, a personal MCP connection (starting or completing its OAuth
    /// authorization) and a browser's push subscription. Withdrawing them stays allowed.
    /// </summary>
    public const string NotAllowedWhileImpersonating = "assistant-not-allowed-while-impersonating";

    public const string SubjectNotFound = "assistant-subject-not-found";

    /// <summary>
    /// A request names a subject that cannot exist: an invalid subject type, or an id that is blank,
    /// too long or surrounded by white space. An unknown or unreadable subject is
    /// <see cref="SubjectNotFound"/>.
    /// </summary>
    public const string SubjectInvalid = "assistant-subject-invalid";
    public const string SubjectTypeUnknown = "assistant-subject-type-unknown";
    public const string SubjectAccessDenied = "assistant-subject-access-denied";

    /// <summary>
    /// The agent is offered only for people's chats about a subject (<c>RequireChatSubject()</c>), and
    /// the new chat names none (FB25).
    /// </summary>
    public const string SubjectRequired = "assistant-subject-required";
    public const string NoAccountableOwner = "assistant-no-accountable-owner";
    public const string AgentDisabled = "assistant-agent-disabled";

    /// <summary>
    /// The agent is stopped: it refuses events, starts and requests until it is resumed.
    /// </summary>
    public const string AgentStopped = "assistant-agent-stopped";

    /// <summary>
    /// The agent is disabled in the application's code; it cannot be resumed at runtime.
    /// </summary>
    public const string AgentConfiguredOff = "assistant-agent-configured-off";

    /// <summary>
    /// The agent created in the administration takes its instructions from an asset of the
    /// application that is missing, no longer has the hash it was saved with or cannot be read, so it
    /// starts no model turn: no message, run, decision that continues its turn or consultation. Its
    /// approved proposals still execute. The administration shows the problem.
    /// </summary>
    public const string AgentInstructionsUnavailable = "assistant-agent-instructions-unavailable";

    /// <summary>
    /// A queued run did not start because its agent is paused; its events wait for the resume.
    /// </summary>
    public const string AgentPaused = "assistant-agent-paused";

    /// <summary>
    /// The run used its token ceiling (<c>MaxTokensPerRun</c>) and stopped before the next model
    /// call. Its proposals stay; an approver may resume or restart it.
    /// </summary>
    public const string RunTokenLimit = "assistant-run-token-limit";

    /// <summary>
    /// The skill is stopped: triggers that name it are refused and runs routed to it end.
    /// </summary>
    public const string SkillStopped = "assistant-skill-stopped";

    /// <summary>
    /// The skill is paused: the run's events wait for it to resume.
    /// </summary>
    public const string SkillPaused = "assistant-skill-paused";

    /// <summary>
    /// The agent is switched off: it takes no hand-offs and its replays stop. Its triggers are
    /// ignored with the reason <c>agent-off</c> instead.
    /// </summary>
    public const string AgentOff = "assistant-agent-off";

    /// <summary>
    /// Agent work is off on this host (<see cref="NhAssistantOptions.AgentWork"/>): no agent takes
    /// events, schedules, webhooks, starts, hand-offs, follow-ups, consultations or the application's
    /// messages, a queued run ends without working and approved proposals wait, while people keep
    /// chatting and the administration serves.
    /// </summary>
    public const string AgentWorkOff = "assistant-agent-work-off";

    /// <summary>
    /// The skill is switched off: a run that rules route to it ends without working in it. Triggers
    /// that name it are ignored with the reason <c>skill-off</c> instead.
    /// </summary>
    public const string SkillOff = "assistant-skill-off";

    /// <summary>
    /// The agent declares no skill with this id.
    /// </summary>
    public const string SkillNotFound = "assistant-skill-not-found";

    /// <summary>
    /// The application registered no <c>INhActorSearch</c>, so accounts cannot be searched by name.
    /// </summary>
    public const string AccountSearchUnavailable = "assistant-account-search-unavailable";

    /// <summary>
    /// The subject type's resolver does not implement <c>INhAiSubjectSearch</c>, so its subjects are
    /// chosen by id.
    /// </summary>
    public const string SubjectSearchUnavailable = "assistant-subject-search-unavailable";

    /// <summary>
    /// The agent does not work on subjects of this type: a trigger, a manual start, a hand-off, a
    /// consultation or a request named a type its <c>WorksOn</c>, or what an administrator stored,
    /// does not list. The refused start is audited with this code. A chat-only agent
    /// (<c>ChatOnly()</c>) works on no subject at all, so every start of it is refused with this code,
    /// and so are a data trigger, the shadow switch and a board for it. A new chat answers it for a
    /// subject the agent does not work on and, as a chat-only agent, does not chat about
    /// (<c>ChatsAbout()</c>).
    /// </summary>
    public const string AgentDoesNotWorkOn = "assistant-agent-does-not-work-on";

    /// <summary>
    /// The work went to the agent's shadow thread of the subject: the agent or the skill the run
    /// was routed to works in shadow. A run in the shadow thread takes the run's events.
    /// </summary>
    public const string MovedToShadow = "assistant-moved-to-shadow";

    /// <summary>
    /// A shadow variant always works in shadow; its shadow mode cannot change.
    /// </summary>
    public const string ShadowVariant = "assistant-shadow-variant";

    /// <summary>
    /// The agent cannot run the tool without approval (FB82): the tool does not allow it in code
    /// (<see cref="NhAiToolAttribute.AllowWithoutApproval"/>), the tool is not among the agent's tools,
    /// or the agent does no work of its own, such as a chat-only agent or a shadow variant.
    /// </summary>
    public const string WithoutApprovalNotAllowed = "assistant-without-approval-not-allowed";

    /// <summary>
    /// A switch that lets an agent run a tool without approval goes live only from shadow (FB82), also
    /// after the tool's contract changed.
    /// </summary>
    public const string WithoutApprovalShadowFirst = "assistant-without-approval-shadow-first";

    /// <summary>
    /// The application's setting of running without approval (AO-1, <c>NewHeap:AI:Assistant:WithoutApproval:Mode</c>)
    /// does not allow the step: no switch goes live under <c>ShadowOnly</c>, and none goes to shadow or live
    /// under <c>Off</c>. Switching off is always allowed.
    /// </summary>
    public const string WithoutApprovalSetting = "assistant-without-approval-setting";

    /// <summary>
    /// The person who changes a switch could not approve a proposal of the tool themselves (AO-19): a switch
    /// goes to shadow, stays above off or goes live only for someone who passes the tool's approve policies
    /// and is not shut out by the approval policies of the agent's runs, so nobody hands out a standing
    /// approval they could not give once. Lowering a switch, to off or from live to shadow, is always allowed.
    /// </summary>
    public const string WithoutApprovalNotApprover = "assistant-without-approval-not-approver";

    /// <summary>
    /// A live switch would have let the call run without approval, but the agent and the tool reached the
    /// daily maximum of runs without approval (AO-5): the call became a proposal, marked with this code.
    /// </summary>
    public const string WithoutApprovalDailyMaximum = "assistant-without-approval-daily-maximum";

    /// <summary>
    /// The result of a call whose proposal a live switch approved in place of a person (AO-3): the
    /// application executes the tool and reports later, so the action has not happened yet.
    /// </summary>
    public const string ProposalApprovedWithoutApproval = "assistant-proposal-approved-without-approval";

    /// <summary>
    /// The agent is no shadow variant created as data (<c>UseShadowVariantsAsData</c>), so it has no
    /// live agent to be promoted onto.
    /// </summary>
    public const string NotShadowVariant = "assistant-not-shadow-variant";

    /// <summary>
    /// The agent does not answer to a technical account, so it has none to change.
    /// </summary>
    public const string ServiceAccountNotUsed = "assistant-service-account-not-used";

    /// <summary>
    /// A route of the agent's consultations was switched on that no consultation registration in code
    /// allows, or the agent allows no consultation at all: the administration switches routes only
    /// within the ceiling in code.
    /// </summary>
    public const string ConsultRouteNotAllowed = "assistant-consult-route-not-allowed";

    /// <summary>
    /// No account exists with the id given as the agent's technical account.
    /// </summary>
    public const string ServiceAccountNotFound = "assistant-service-account-not-found";

    /// <summary>
    /// The person who binds the account an agent answers to may not act for it: the account would lend
    /// the agent rights to its tools that the person does not hold. The person themself, the agent's
    /// account in code and an account without such rights may always be bound. Giving an agent that answers to
    /// an account more tools fails the same way when the account could do something with them that the person
    /// may not, also for the account in code.
    /// </summary>
    public const string ServiceAccountNotPermitted = "assistant-service-account-not-permitted";

    /// <summary>
    /// The person does not pass the application's agent rights policy
    /// (<see cref="NhAssistantBuilder.UseAgentRightsPolicy"/>) and the change alters whose rights an agent uses,
    /// who reaches it, who decides its proposals or what runs without approval. Its field errors name what
    /// changes, each as <see cref="NhAssistantFieldErrors.RightsRequired"/>.
    /// </summary>
    public const string AgentRightsForbidden = "assistant-agent-rights-forbidden";

    /// <summary>
    /// The skill is declared in code; only skills defined as data change at runtime.
    /// </summary>
    public const string SkillInCode = "assistant-skill-in-code";

    /// <summary>
    /// The trigger is registered in code; only triggers defined as data change at runtime.
    /// </summary>
    public const string TriggerInCode = "assistant-trigger-in-code";

    /// <summary>
    /// A data trigger selects a filter that its trigger event does not register with <c>Filter</c>;
    /// the field error <c>filters: not-found</c> goes with it. Choose from the filters the run
    /// catalog lists for the event.
    /// </summary>
    public const string TriggerFilterNotFound = "assistant-trigger-filter-not-found";

    /// <summary>
    /// No subject set as data has the name, or it was removed (AO-9). A data schedule that names an unknown
    /// set answers with the field error <c>subjectSet: not-found</c> instead.
    /// </summary>
    public const string SubjectSetNotFound = "assistant-subject-set-not-found";

    /// <summary>
    /// The name belongs to a subject set registered in code with <c>AddSubjectSet</c>; a set as data takes
    /// another name (AO-9).
    /// </summary>
    public const string SubjectSetInCode = "assistant-subject-set-in-code";

    /// <summary>
    /// A data trigger in effect, live or candidate, names the subject set; change or remove the trigger
    /// first (AO-9).
    /// </summary>
    public const string SubjectSetInUse = "assistant-subject-set-in-use";

    /// <summary>
    /// The subject set names a source that code does not declare with <c>AddGatewaySubjectSource</c>, or
    /// whose gateway resource the API bridge gateway does not publish with a <c>query</c> operation (AO-9).
    /// The field error <c>source: not-found</c> goes with it.
    /// </summary>
    public const string SubjectSourceNotFound = "assistant-subject-source-not-found";

    /// <summary>
    /// A filter or order of the subject set names a field, operator or direction that the gateway does not
    /// offer for the source's resource (AO-9). Field errors name each one, such as <c>filters[0].key:
    /// not-found</c> or <c>orderBy[1].key: not-found</c>.
    /// </summary>
    public const string SubjectSetFieldInvalid = "assistant-subject-set-field-invalid";

    /// <summary>
    /// The agent cannot read the subject set as data (AO-9): a set is read with the agent's own delegated
    /// gateway reads, which need <c>AllowGatewayReads</c> and a technical account the agent answers to. A save
    /// of a data schedule that names the set and a tick of it are refused with this code.
    /// </summary>
    public const string SubjectSetUnreadable = "assistant-subject-set-unreadable";

    /// <summary>
    /// An agent package carries a subject set as data that this host has under the same name with another
    /// definition, which no package linked to the agent brought (AO-9). The import never overwrites a set it
    /// did not bring: an administrator renames one of them, or makes the host's set the package's.
    /// </summary>
    public const string SubjectSetConflict = "assistant-subject-set-conflict";

    /// <summary>
    /// A trigger defined as data names the skill; change or remove the trigger first.
    /// </summary>
    public const string SkillInUse = "assistant-skill-in-use";

    /// <summary>
    /// The agent already has as many skills or triggers defined as data as allowed.
    /// </summary>
    public const string ConfigurationLimit = "assistant-configuration-limit";

    /// <summary>
    /// The agent is registered in code; its runs are configured there.
    /// </summary>
    public const string RunSettingsInCode = "assistant-run-settings-in-code";

    /// <summary>
    /// Skills, triggers or consultations defined as data still belong to the agent; remove them first.
    /// </summary>
    public const string RunSettingsInUse = "assistant-run-settings-in-use";

    /// <summary>
    /// The agent allows consultation about this subject type in code (<c>AllowConsultation</c>); a
    /// consultation in code does not change as data.
    /// </summary>
    public const string ConsultationInCode = "assistant-consultation-in-code";

    /// <summary>
    /// The agent has no consultation defined as data about this subject type.
    /// </summary>
    public const string ConsultationNotFound = "assistant-consultation-not-found";

    /// <summary>
    /// The agent may not get consultations defined as data: the application did not call
    /// <c>UseConsultationsAsData</c>, or the agent is registered in code without
    /// <c>ConsultableAsData</c>.
    /// </summary>
    public const string ConsultationsNotAllowed = "assistant-consultations-not-allowed";

    /// <summary>
    /// The agent may not accept hand-offs defined as data: the application did not call
    /// <c>UseHandOffsAsData</c>, or its ceiling connects no agent to this one.
    /// </summary>
    public const string HandOffsNotAllowed = "assistant-handoffs-not-allowed";

    /// <summary>
    /// The agent accepts hand-offs about this subject type in code (<c>AcceptHandOffs</c>); a hand-off
    /// in code does not change as data.
    /// </summary>
    public const string HandOffInCode = "assistant-handoff-in-code";

    /// <summary>
    /// The agent has no hand-off defined as data about this subject type.
    /// </summary>
    public const string HandOffNotFound = "assistant-handoff-not-found";

    /// <summary>
    /// The agent may not get shadow variants created as data: the application did not call
    /// <c>UseShadowVariantsAsData</c>, or its ceiling does not name the agent.
    /// </summary>
    public const string ShadowVariantsNotAllowed = "assistant-shadow-variants-not-allowed";

    /// <summary>
    /// The agent package is not one this host reads: its <c>format</c> is not
    /// <c>newheap.assistant.agent-package</c>, its <c>formatVersion</c> is newer than the host knows,
    /// it has a property the format does not define or it misses one the format requires. Nothing is
    /// dropped unnoticed, so nothing was imported.
    /// </summary>
    public const string PackageFormatUnsupported = "assistant-package-format-unsupported";

    /// <summary>
    /// The agent package is larger than 1 MB or holds more than 20 agents.
    /// </summary>
    public const string PackageTooLarge = "assistant-package-too-large";

    /// <summary>
    /// The check of the whole package against the host refused one or more of its parts; nothing was
    /// imported. The answer carries the field error <c>parts: invalid</c>; the preview of the package
    /// reports every refused part with its code and field errors.
    /// </summary>
    public const string PackageRefused = "assistant-package-refused";

    /// <summary>
    /// The part is locked by the agent package it was imported from: it cannot be removed and its
    /// agent cannot be deleted or reset until an administrator unlinks it.
    /// </summary>
    public const string PackageLocked = "assistant-package-locked";

    /// <summary>
    /// The agent, or the named part of it, is not linked to an agent package.
    /// </summary>
    public const string PackageNotLinked = "assistant-package-not-linked";

    /// <summary>
    /// This host never imported an agent package with this id, or the id is not a package id
    /// (lowercase dash-case, at most 128 characters).
    /// </summary>
    public const string PackageNotFound = "assistant-package-not-found";

    /// <summary>
    /// The folder of an agent package (AO-13), or the ZIP that holds it, cannot be read: it is no ZIP,
    /// it has no <c>package.json</c> of the folder layout, a path leaves the folder, a file is named twice,
    /// a file a part names is missing, a file is named by no part, or a file is no UTF-8 text or no JSON.
    /// Nothing was read; the failure's message names the file.
    /// </summary>
    public const string PackageFilesInvalid = "assistant-package-files-invalid";

    /// <summary>
    /// The skill has no candidate version to promote, discard or compare.
    /// </summary>
    public const string SkillCandidateNotFound = "assistant-skill-candidate-not-found";

    /// <summary>
    /// The data trigger has no candidate version to promote, discard or compare.
    /// </summary>
    public const string TriggerCandidateNotFound = "assistant-trigger-candidate-not-found";

    /// <summary>
    /// The candidate version the run was for was discarded or replaced before it started.
    /// </summary>
    public const string SkillVersionGone = "assistant-skill-version-gone";

    /// <summary>
    /// <c>use_skill</c> named a skill that is not active or is the current one.
    /// </summary>
    public const string SkillNotAvailable = "assistant-skill-not-available";

    /// <summary>
    /// A run or turn already switched skills as often as allowed.
    /// </summary>
    public const string SkillSwitchLimit = "assistant-skill-switch-limit";
    public const string AgentNotConfigured = "assistant-agent-not-configured";
    public const string RunNotFound = "assistant-run-not-found";
    public const string RunNotRetryable = "assistant-run-not-retryable";

    /// <summary>
    /// The run's background operation was cancelled before the run ended, for example by an operator
    /// in the background-operation administration or by a superseding trigger. The maintenance job
    /// ends such a run as cancelled.
    /// </summary>
    public const string RunOperationCancelled = "assistant-run-operation-cancelled";

    /// <summary>
    /// No worker started the run's background operation, which failed as <c>dispatch-stalled</c>
    /// before the run ended. The maintenance job fails such a run.
    /// </summary>
    public const string RunOperationStalled = "assistant-run-operation-stalled";

    /// <summary>
    /// The run's background operation ended without ending the run in any other way, for example a
    /// payload schema mismatch, a redacted payload, a timeout or retries that ran out. The maintenance
    /// job fails such a run.
    /// </summary>
    public const string RunOperationEnded = "assistant-run-operation-ended";

    /// <summary>
    /// A run history was asked with an invalid filter: an unknown status, an invalid subject type, a
    /// subject id without its type, a period that ends before it starts, or a page out of range.
    /// </summary>
    public const string RunFilterInvalid = "assistant-run-filter-invalid";

    /// <summary>
    /// The board of a group of agents was not found: the group is not registered, or the person sees
    /// none of its agents in the asked scope, or may not work in the asked division.
    /// </summary>
    public const string BoardNotFound = "assistant-board-not-found";

    /// <summary>
    /// A board was asked for a division id that is not a division id.
    /// </summary>
    public const string BoardScopeInvalid = "assistant-board-scope-invalid";
    public const string ApprovalPolicyDenied = "assistant-approval-policy-denied";

    /// <summary>
    /// The approval policy is not registered: the application's approval policy selector chose an id that
    /// <c>AddApprovalPolicy</c> did not register, so nothing was proposed, or the approver directory was
    /// asked about one.
    /// </summary>
    public const string ApprovalPolicyUnknown = "assistant-approval-policy-unknown";

    /// <summary>
    /// The application's approval policy selector threw while it chose the policy of a proposal, so
    /// nothing was proposed. The log names the selector's type and the exception's type.
    /// </summary>
    public const string ApprovalPolicySelectorFailed = "assistant-approval-policy-selector-failed";

    /// <summary>
    /// The application's approval policy selector did not answer within its time limit, so nothing was
    /// proposed.
    /// </summary>
    public const string ApprovalPolicySelectorTimedOut = "assistant-approval-policy-selector-timed-out";

    public const string FourEyesRequired = "assistant-four-eyes-required";
    public const string ExecutionNotUncertain = "assistant-execution-not-uncertain";

    /// <summary>
    /// A report of the application's execution (<see cref="INhAssistantProposalExecutionReports"/>)
    /// about a proposal that does not wait for one: it was never handed to the application, another
    /// report or its report deadline closed it, or an approver resolved it. Nothing changed.
    /// </summary>
    public const string ExecutionReportNotAwaited = "assistant-execution-report-not-awaited";

    /// <summary>
    /// A report of the application's execution carries a summary longer than
    /// <see cref="NhAssistantExecutionReport.MaxSummaryLength"/> characters. Nothing changed.
    /// </summary>
    public const string ExecutionReportInvalid = "assistant-execution-report-invalid";

    public const string ProposalStale = "assistant-proposal-stale";

    /// <summary>
    /// The proposal's tool requires that each of its proposals is decided on its own
    /// (<see cref="NhAiToolAttribute.RequireIndividualDecision"/>), so a decision of several proposals at
    /// once leaves it pending; decide it on its own card.
    /// </summary>
    public const string IndividualDecisionRequired = "assistant-individual-decision-required";

    /// <summary>
    /// The bulk decision names a set that does not exist, was removed after its lifetime, or was made for
    /// another person or tenant; it reads as unknown.
    /// </summary>
    public const string BulkDecisionNotFound = "assistant-bulk-decision-not-found";

    /// <summary>
    /// The set of a bulk decision was not decided within its lifetime; ask for a new overview.
    /// </summary>
    public const string BulkDecisionExpired = "assistant-bulk-decision-expired";

    /// <summary>
    /// Another request decides the same set of a bulk decision right now; its result is reported once it
    /// ended.
    /// </summary>
    public const string BulkDecisionInProgress = "assistant-bulk-decision-in-progress";

    /// <summary>
    /// A proposal guard failed, so whether the proposal still fits is unknown. The proposal stays
    /// open; deciding it again later runs the check again.
    /// </summary>
    public const string ProposalCheckFailed = "assistant-proposal-check-failed";

    /// <summary>
    /// The same proposal, or a newer one for the same objects, already waits for a decision or its
    /// execution; nothing new was recorded.
    /// </summary>
    public const string ProposalAlreadyOpen = "assistant-proposal-already-open";

    /// <summary>
    /// People rejected the same proposal within the policy's rejection cooldown; nothing was recorded.
    /// </summary>
    public const string ProposalRecentlyRejected = "assistant-proposal-recently-rejected";

    /// <summary>
    /// The result code of a proposal a newer proposal for the same objects replaced.
    /// </summary>
    public const string ProposalSuperseded = "assistant-proposal-superseded";

    /// <summary>
    /// The result code of a proposal the platform closed as not applicable because the object it waits
    /// at no longer exists: the subject's access resolver describes it as unknown. A decision, a
    /// revalidation and the run maintenance close such a proposal; a decision of it is refused with
    /// <see cref="ProposalStale"/>.
    /// </summary>
    public const string ProposalSubjectGone = "assistant-proposal-subject-gone";

    /// <summary>
    /// The result code of a proposal an administrator of the assistant withdrew as a last resort, with
    /// their reason; its status is <see cref="NhAssistantApprovalStatuses.Withdrawn"/>.
    /// </summary>
    public const string ProposalWithdrawnByAdministrator = "assistant-proposal-withdrawn-by-administrator";

    /// <summary>
    /// A rule asked to propose with a tool the agent may not use, that does not need approval or
    /// with arguments the tool does not accept.
    /// </summary>
    public const string ProposalRefused = "assistant-proposal-refused";

    /// <summary>
    /// The result of a run's tool call whose proposal concerns another object than the run's own: the
    /// proposal waits in the agent's thread at that object, where the object's approvers decide. The
    /// call itself did not execute.
    /// </summary>
    public const string ProposalPlaced = "assistant-proposal-placed";

    /// <summary>
    /// A run's tool call concerns another object, and the proposal was not placed there; the result
    /// names the reason, one of <see cref="NhAssistantPlacementReasons"/>. The run continues.
    /// </summary>
    public const string ProposalNotPlaced = "assistant-proposal-not-placed";

    /// <summary>
    /// A proposal guard that checks at proposal time found the proposal not needed: the work is
    /// already done, no longer applies or what it is based on changed. Nothing was proposed; the
    /// result carries the guard's reason and explanation.
    /// </summary>
    public const string ProposalNotNeeded = "assistant-proposal-not-needed";

    /// <summary>
    /// A presentation the application prepared for a proposal it records for a person
    /// (<c>INhAssistantProposals.ProposeForAsync</c>) breaks a limit of
    /// <see cref="NhAssistantPresentationLimits"/>, names no valid culture or is given for a tool that is
    /// never presented. The field errors name the culture and the broken rule
    /// (<see cref="NhAssistantPresentationRules"/>); nothing was recorded.
    /// </summary>
    public const string ProposalPresentationInvalid = "assistant-proposal-presentation-invalid";

    /// <summary>
    /// The idempotency key of a proposal the application records for a person
    /// (<c>INhAssistantProposals.ProposeForAsync</c>) already recorded another proposal: of another agent,
    /// subject, tool, arguments or person. Nothing new was recorded.
    /// </summary>
    public const string ProposalIdempotencyConflict = "assistant-proposal-idempotency-conflict";
    public const string WebhookSignatureInvalid = "assistant-webhook-signature-invalid";
    public const string MemoryNotConfigured = "assistant-memory-not-configured";
    public const string MemoryInvalid = "assistant-memory-invalid";
    public const string MemoryConflict = "assistant-memory-conflict";

    /// <summary>
    /// A run in a skill with a result schema (AO-11) completed without its typed result: the rules ended
    /// without one, or the model's final answer held no JSON object. The run fails with this code.
    /// </summary>
    public const string RunResultMissing = "assistant-run-result-missing";

    /// <summary>
    /// The typed result a run in a skill with a result schema ended with (AO-11) does not fit the schema, or
    /// is longer than the run result characters of the limits in effect. The run fails with this code.
    /// </summary>
    public const string RunResultInvalid = "assistant-run-result-invalid";

    /// <summary>
    /// The payload of a typed start of an agent (<c>NhAssistantAgentStart</c>, AO-11) is longer as JSON than
    /// the payload of a trigger may be (<see cref="NhAssistantLimitOptions.MaxInputPayloadCharacters"/>);
    /// the start is rejected and nothing is queued.
    /// </summary>
    public const string AgentStartPayloadTooLarge = "assistant-agent-start-payload-too-large";

    /// <summary>
    /// The payload a trigger's <c>Payload</c> function made of a published event is longer as JSON than the
    /// payload of a trigger may be (<see cref="NhAssistantLimitOptions.MaxInputPayloadCharacters"/>, AO-14):
    /// the trigger is rejected with this code, audited and logged as a warning, and nothing is queued for it;
    /// the event's other triggers still fire. Its size depends on the application's data, so the publisher
    /// reads it from the receipt instead of catching an exception.
    /// </summary>
    public const string TriggerPayloadTooLarge = "assistant-trigger-payload-too-large";
    public const string ArtifactInvalid = "assistant-artifact-invalid";
    public const string ArtifactOutsideTurn = "assistant-artifact-outside-turn";
    public const string ArtifactNotFound = "assistant-artifact-not-found";
    public const string WebhookPayloadInvalid = "assistant-webhook-payload-invalid";

    /// <summary>
    /// The body of a webhook call is larger than the webhook accepts.
    /// </summary>
    public const string WebhookPayloadTooLarge = "assistant-webhook-payload-too-large";

    /// <summary>
    /// A call of a webhook trigger defined as data (AO-10) has no timestamp, or one further off the host's
    /// clock than the ceiling allows (<c>AllowedClockSkew</c>). Nothing started.
    /// </summary>
    public const string WebhookTimestampInvalid = "assistant-webhook-timestamp-invalid";

    /// <summary>
    /// A verified call of a webhook trigger defined as data repeats a delivery id the trigger already
    /// accepted. Nothing started.
    /// </summary>
    public const string WebhookReplayed = "assistant-webhook-replayed";

    /// <summary>
    /// A verified call of a webhook trigger defined as data is one more than the ceiling allows the
    /// trigger in a minute (<c>MaxCallsPerMinute</c>). Nothing started; the caller tries again later.
    /// </summary>
    public const string WebhookRateLimited = "assistant-webhook-rate-limited";

    /// <summary>
    /// A verified call reached a webhook trigger defined as data that the code no longer allows
    /// (<c>UseWebhookTriggersAsData</c>): the trigger is out of effect. Nothing started.
    /// </summary>
    public const string WebhookTriggerNotAllowed = "assistant-webhook-trigger-not-allowed";

    /// <summary>
    /// A save or an import of a data trigger with the source <c>webhook</c> for an agent the code does not
    /// let have one (<c>UseWebhookTriggersAsData</c>). Nothing was saved.
    /// </summary>
    public const string WebhookTriggersNotAllowed = "assistant-webhook-triggers-not-allowed";

    /// <summary>
    /// The secret of a webhook trigger defined as data was fetched already: a secret is given out once.
    /// Rotate it for a new one.
    /// </summary>
    public const string WebhookSecretFetched = "assistant-webhook-secret-fetched";
    public const string TriggerNotFound = "assistant-trigger-not-found";

    /// <summary>
    /// The subject of a consultation does not exist or the asking person has too little access to
    /// it. Both cases share the code, so a consultation cannot probe for subjects.
    /// </summary>
    public const string ConsultSubjectUnavailable = "assistant-consult-subject-unavailable";

    /// <summary>
    /// The consulted agent is disabled, in shadow mode or cannot hold a thread for the subject, or the
    /// asking run works in shadow, whose work never reaches a live agent.
    /// </summary>
    public const string ConsultAgentUnavailable = "assistant-consult-agent-unavailable";

    /// <summary>
    /// The consultation would go deeper than <see cref="NhAssistantLimits.MaxConsultationDepth"/> or
    /// ask an agent that is already part of the chain.
    /// </summary>
    public const string ConsultDepthExceeded = "assistant-consult-depth-exceeded";

    /// <summary>
    /// The consulted agent's daily budget is spent.
    /// </summary>
    public const string ConsultBudgetExhausted = "assistant-consult-budget-exhausted";

    /// <summary>
    /// The asking person reached <see cref="NhAssistantLimits.MaxConsultationsPerActorPerDay"/>.
    /// </summary>
    public const string ConsultLimitReached = "assistant-consult-limit-reached";

    /// <summary>
    /// The asking turn reached its number of consultations: the asking agent's
    /// <c>MaxConsultationsPerTurn</c>, otherwise <see cref="NhAssistantLimits.MaxConsultationsPerTurn"/>.
    /// The consultation is refused before it costs anything; the asking model reads the code.
    /// </summary>
    public const string ConsultTurnLimit = "assistant-consult-turn-limit";

    public const string ConsultTimeout = "assistant-consult-timeout";

    public const string ConsultFailed = "assistant-consult-failed";

    /// <summary>
    /// The consulted agent tried a tool that changes something while it may only read.
    /// </summary>
    public const string ConsultReadOnly = "assistant-consult-read-only";

    /// <summary>
    /// The consulted agent called a tool outside the consultation's tool selection
    /// (<see cref="NhAssistantConsultationOptions.ToolSelectors"/>); such a tool is not offered and
    /// nothing ran.
    /// </summary>
    public const string ConsultToolNotSelected = "assistant-consult-tool-not-selected";

    /// <summary>
    /// A composition was called while the turn, run step or MCP request does not offer compositions:
    /// code does not allow them or the application's <see cref="INhAssistantCompositionSwitch"/> has
    /// them off. Nothing ran; individual tools stay available.
    /// </summary>
    public const string CompositionOff = NhAiCompositionFeatures.CompositionOffCode;

    /// <summary>
    /// The script tool was called while the turn, run step or MCP request does not offer scripts, as
    /// for <see cref="CompositionOff"/>. Nothing ran.
    /// </summary>
    public const string ScriptingOff = NhAiCompositionFeatures.ScriptingOffCode;

    /// <summary>
    /// No route of the consultation applies to a call of the consulted agent that changes something,
    /// so nothing was proposed; the result's <c>reason</c> is one of
    /// <see cref="NhAssistantConsultationRefusalReasons"/>. A request to leave a proposal for the
    /// subject's approvers fails with it when no route at the subject applies.
    /// </summary>
    public const string ConsultProposalRefused = "assistant-consult-proposal-refused";

    /// <summary>
    /// The person who asked decides this consultation proposal in their own conversation; nobody
    /// else decides it, and it is not decided through <c>approvals/{id}/decisions</c>.
    /// </summary>
    public const string ConsultAskerDecides = "assistant-consult-asker-decides";

    /// <summary>
    /// The outcome of a proposal the person who asked left for the subject's approvers: it closed
    /// and a new proposal at the subject replaced it.
    /// </summary>
    public const string ConsultProposalMoved = "assistant-consult-proposal-moved";

    /// <summary>
    /// A replay targets an agent that is not in shadow mode, or replays an agent into itself.
    /// </summary>
    public const string ReplayNotShadow = "assistant-replay-not-shadow";

    /// <summary>
    /// The variant already has a replay that runs.
    /// </summary>
    public const string ReplayActive = "assistant-replay-active";

    /// <summary>
    /// The evaluation compares an agent with an agent that is not its shadow variant.
    /// </summary>
    public const string EvaluationNotVariant = "assistant-evaluation-not-variant";

    /// <summary>
    /// A hand-off was asked for outside an agent run, such as in a person's chat.
    /// </summary>
    public const string HandOffUnavailable = "assistant-handoff-unavailable";

    /// <summary>
    /// The target agent does not accept hand-offs about the subject type from the source agent.
    /// </summary>
    public const string HandOffNotAccepted = "assistant-handoff-not-accepted";

    /// <summary>
    /// The subject does not exist or belongs to another scope key (tenant or division) than the
    /// source's subject. Both cases share the code, so a hand-off cannot probe for subjects.
    /// </summary>
    public const string HandOffSubjectUnavailable = "assistant-handoff-subject-unavailable";

    /// <summary>
    /// A shadow run tried to hand work to an agent that is not in shadow mode.
    /// </summary>
    public const string HandOffShadowToLive = "assistant-handoff-shadow-to-live";

    /// <summary>
    /// The chain of hand-offs would grow beyond <see cref="NhAssistantLimits.MaxHandOffDepth"/> or
    /// return to an agent that is already in it.
    /// </summary>
    public const string HandOffChainLimit = "assistant-handoff-chain-limit";

    /// <summary>
    /// The source reached the target's daily limit of hand-offs about the subject.
    /// </summary>
    public const string HandOffLimitReached = "assistant-handoff-limit-reached";

    /// <summary>
    /// The payload of a rule's hand-off is longer as JSON than the payload limit in effect
    /// (<see cref="NhAssistantLimitOptions.MaxInputPayloadCharacters"/>, AO-14). The hand-off is refused with
    /// this code and audited; the rule reads it from the receipt.
    /// </summary>
    public const string HandOffPayloadTooLarge = "assistant-handoff-payload-too-large";

    /// <summary>
    /// The feedback has an unknown category or a text longer than
    /// <see cref="NhAssistantLimits.MaxFeedbackCharacters"/>.
    /// </summary>
    public const string FeedbackInvalid = "assistant-feedback-invalid";

    /// <summary>
    /// The proposal takes no feedback in its status: it is still pending, or it was approved.
    /// </summary>
    public const string FeedbackNotAccepted = "assistant-feedback-not-accepted";

    /// <summary>
    /// The conversation has no such message for the caller.
    /// </summary>
    public const string MessageNotFound = "assistant-message-not-found";

    /// <summary>
    /// The message takes no rating: the host has message feedback off
    /// (<see cref="NhAssistantOptions.MessageFeedback"/>), it is not an assistant message of a chat, or
    /// its turn still runs.
    /// </summary>
    public const string MessageFeedbackNotAccepted = "assistant-message-feedback-not-accepted";

    /// <summary>
    /// The agent's <c>ask_question</c> call broke the bounds of <see cref="NhAssistantQuestionLimits"/>,
    /// named an addressee who is not a person of the conversation, or came while another question or
    /// an approval waits. Nothing was posted; the model reads the code as the call's result.
    /// </summary>
    public const string QuestionInvalid = "assistant-question-invalid";

    /// <summary>
    /// The conversation has no question with that id.
    /// </summary>
    public const string QuestionNotFound = "assistant-question-not-found";

    /// <summary>
    /// The question no longer waits for an answer: it was answered, it expired or its turn was stopped.
    /// </summary>
    public const string QuestionNotPending = "assistant-question-not-pending";

    /// <summary>
    /// The question is addressed to another person of the conversation; only its addressee answers it.
    /// </summary>
    public const string QuestionForbidden = "assistant-question-forbidden";

    /// <summary>
    /// Nobody answered the question within the turn's wait limit: the answer is refused and the
    /// conversation is released.
    /// </summary>
    public const string QuestionExpired = "assistant-question-expired";

    /// <summary>
    /// The turn was stopped while its question waited.
    /// </summary>
    public const string QuestionCancelled = "assistant-question-cancelled";

    /// <summary>
    /// The answer names no choice of the question.
    /// </summary>
    public const string QuestionAnswerInvalid = "assistant-question-answer-invalid";

    /// <summary>
    /// The client tool cannot run here, and the model reads this code as the call's result at once: the
    /// turn is not a person's own chat turn in the browser (an agent run, a rule, a consultation, an
    /// application's channel or a step of a composition or script), the person's browser declared no
    /// handler for it, or the turn already waits for something else.
    /// </summary>
    public const string ClientToolUnavailable = "assistant-client-tool-unavailable";

    /// <summary>
    /// The conversation has no client tool call with that id.
    /// </summary>
    public const string ClientToolNotFound = "assistant-client-tool-not-found";

    /// <summary>
    /// The client tool call no longer waits: its result came, it expired or its turn was stopped.
    /// </summary>
    public const string ClientToolNotPending = "assistant-client-tool-not-pending";

    /// <summary>
    /// Only the person whose turn called the client tool reports its result, from their own browser.
    /// </summary>
    public const string ClientToolForbidden = "assistant-client-tool-forbidden";

    /// <summary>
    /// Nothing came back from the browser within <see cref="NhAssistantLimits.ClientToolLifetime"/>: a
    /// late result is refused and the conversation is released.
    /// </summary>
    public const string ClientToolExpired = "assistant-client-tool-expired";

    /// <summary>
    /// The turn was stopped while its client tool waited.
    /// </summary>
    public const string ClientToolCancelled = "assistant-client-tool-cancelled";

    /// <summary>
    /// The browser's result breaks the bounds of <see cref="NhAssistantClientToolLimits"/>, names a status
    /// a browser does not report, or carries data the tool does not declare.
    /// </summary>
    public const string ClientToolResultInvalid = "assistant-client-tool-result-invalid";

    /// <summary>
    /// The person declined the client tool in their browser. The model reads it as the call's result.
    /// </summary>
    public const string ClientToolDeclined = "assistant-client-tool-declined";

    /// <summary>
    /// The browser's handler of the client tool failed. The model reads it as the call's result.
    /// </summary>
    public const string ClientToolFailed = "assistant-client-tool-failed";

    /// <summary>
    /// The conversation has no request for input of an MCP server with that id.
    /// </summary>
    public const string ElicitationNotFound = "assistant-elicitation-not-found";

    /// <summary>
    /// The request for input of an MCP server no longer waits: it was answered, its wait ended, its turn
    /// was stopped, or its tool call runs in another process of the application.
    /// </summary>
    public const string ElicitationNotPending = "assistant-elicitation-not-pending";

    /// <summary>
    /// Only the person whose turn the MCP server's tool runs in answers its request for input.
    /// </summary>
    public const string ElicitationForbidden = "assistant-elicitation-forbidden";

    /// <summary>
    /// The answer to an MCP server's request for input names no known action, or its values do not fit
    /// the fields the server asked for.
    /// </summary>
    public const string ElicitationAnswerInvalid = "assistant-elicitation-answer-invalid";

    /// <summary>
    /// An MCP client's retry carried an approval request state that is not valid for its call: tampered
    /// with, expired, of another caller or tool, or naming a proposal that was not made for the caller.
    /// The tool did not run again.
    /// </summary>
    public const string McpApprovalStateInvalid = "assistant-mcp-approval-state-invalid";

    /// <summary>
    /// The proposal an MCP client's call left was rejected by a person; the change did not happen.
    /// </summary>
    public const string McpProposalRejected = "assistant-mcp-proposal-rejected";

    /// <summary>
    /// The proposal an MCP client's call left closed without being executed: it expired, was withdrawn,
    /// became stale or its execution failed.
    /// </summary>
    public const string McpProposalClosed = "assistant-mcp-proposal-closed";

    /// <summary>
    /// The agent's <c>update_plan</c> call broke the bounds of <see cref="NhAssistantPlanLimits"/>, gave
    /// both or neither of a list of steps and <c>advance</c>, or advanced a plan the turn does not have
    /// or has finished. The plan stayed as it was; the model reads the code as the call's result.
    /// </summary>
    public const string PlanInvalid = "assistant-plan-invalid";

    /// <summary>
    /// The turn updated its plan <see cref="NhAssistantPlanLimits.MaxUpdatesPerTurn"/> times already;
    /// the plan stayed as it was.
    /// </summary>
    public const string PlanUpdateLimitReached = "assistant-plan-update-limit-reached";

    /// <summary>
    /// The application's channels do not reach the agent's threads on the subject's type through the channel
    /// (<c>UseChannelThreads</c>), so <c>INhAssistantConversationTurns.OpenThreadAsync</c> opens none (EC-1).
    /// </summary>
    public const string ChannelThreadUnavailable = "assistant-channel-thread-unavailable";

    /// <summary>
    /// The agent takes no messages of authors the application does not know
    /// (<c>AllowExternalAuthors</c> of <c>UseChannelThreads</c>, EC-6).
    /// </summary>
    public const string ExternalAuthorsNotAllowed = "assistant-external-authors-not-allowed";

    /// <summary>
    /// The agent keeps no messages that do not address it (<c>AllowContextMessages</c> of
    /// <c>UseChannelThreads</c>, EC-7).
    /// </summary>
    public const string ContextMessagesNotAllowed = "assistant-context-messages-not-allowed";

    /// <summary>
    /// The thread took the most messages of the kind that its agent's channel limits allow today: turns of
    /// external authors or context messages (<see cref="NhAssistantChannelLimits.PerThreadPerDay"/>).
    /// </summary>
    public const string ChannelLimitReached = "assistant-channel-limit-reached";

    /// <summary>
    /// Creates the localization key for a code.
    /// </summary>
    public static string MessageKey(string code)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        return "nh-assistant.errors." + code;
    }
}

/// <summary>
/// Agent source values: from code (<c>AddAgent</c>) or created by an administrator.
/// </summary>
public static class NhAssistantAgentSources
{
    public const string Code = "code";
    public const string Admin = "admin";
}

public static class NhAssistantApplicationContexts
{
    public const string DefaultId = "default";
    public const int MaxTextLength = 20_000;
}

/// <summary>
/// The application's default preferences: what a person who saved no preferences of their own gets.
/// </summary>
public static class NhAssistantApplicationPreferences
{
    /// <summary>The id of the one set of default preferences an application has.</summary>
    public const string DefaultId = "default";
}

public static class NhAssistantMcpAuthModes
{
    public const string None = "none";
    public const string Bearer = "bearer";
    public const string ApiKeyHeader = "api-key";
    public const string ForwardUserToken = "forward-user-token";

    /// <summary>
    /// HTTP basic authentication with a user name and a password (the server's secret).
    /// </summary>
    public const string Basic = "basic";

    /// <summary>
    /// OAuth 2.1 authorization code with PKCE and refresh tokens, against the authorization server
    /// that an administrator confirmed. The connection belongs to the organization or to each person
    /// (<see cref="NhAssistantMcpConnectionScopes"/>).
    /// </summary>
    public const string OAuth = "oauth";

    /// <summary>
    /// OAuth client credentials of a pre-registered client: one token of the organization for all
    /// callers, without a browser.
    /// </summary>
    public const string OAuthClientCredentials = "oauth-client-credentials";

    public static bool IsValid(string? value)
    {
        return value is None or Bearer or ApiKeyHeader or ForwardUserToken or Basic or OAuth or OAuthClientCredentials;
    }

    /// <summary>
    /// Whether the mode obtains its tokens from an OAuth authorization server.
    /// </summary>
    public static bool IsOAuth(string? value)
    {
        return value is OAuth or OAuthClientCredentials;
    }

    /// <summary>
    /// Whether the mode sends a secret: the stored secret or its reference.
    /// </summary>
    public static bool UsesSecret(string? value)
    {
        return value is Bearer or ApiKeyHeader or Basic;
    }

    /// <summary>
    /// Whether every caller of the server shares one credential that belongs to the organization,
    /// rather than each person bringing their own. For <see cref="OAuth"/> this depends on the
    /// connection scope; use the overload with it.
    /// </summary>
    public static bool IsOrganizationCredential(string? value)
    {
        return value is None or Bearer or ApiKeyHeader or Basic or OAuthClientCredentials;
    }

    /// <summary>
    /// Whether every caller of a server with this mode and connection scope shares one credential
    /// of the organization.
    /// </summary>
    public static bool IsOrganizationCredential(string? value, string? connectionScope)
    {
        return IsOrganizationCredential(value)
            || (value == OAuth && connectionScope != NhAssistantMcpConnectionScopes.User);
    }
}

/// <summary>
/// What a row of <see cref="Entities.AssistantMcpServer"/> connects: an MCP server, or a named HTTP
/// connection of the governed HTTP tools (AO-8). Both share the authentication modes, the protected
/// secret and its reference, and one namespace of ids; the MCP administration, the agent assignments,
/// the readers and the turns' MCP tools only ever see <see cref="Mcp"/>.
/// </summary>
public static class NhAssistantMcpServerKinds
{
    /// <summary>An administrator-connected MCP server. The default of every row.</summary>
    public const string Mcp = "mcp";

    /// <summary>
    /// A named HTTP connection: a base address with its authentication, called only through the
    /// governed tools <c>http.get</c> and <c>http.send</c> of <c>AddHttpConnections</c>.
    /// </summary>
    public const string Http = "http";

    public static bool IsValid(string? value)
    {
        return value is Mcp or Http;
    }
}

/// <summary>
/// Whether one OAuth connection serves everyone or each person connects their own account.
/// </summary>
public static class NhAssistantMcpConnectionScopes
{
    /// <summary>One connection of the organization, made by an administrator. The default.</summary>
    public const string Organization = "organization";

    /// <summary>Each person connects their own account.</summary>
    public const string User = "user";

    public static bool IsValid(string? value)
    {
        return value is Organization or User;
    }
}

/// <summary>
/// The state of an MCP connection with OAuth tokens.
/// </summary>
public static class NhAssistantMcpConnectionStatuses
{
    public const string Active = "active";

    /// <summary>The tokens can no longer be renewed; the owner connects again.</summary>
    public const string ReauthorizationRequired = "reauthorization-required";

    /// <summary>The server named another authorization server; an administrator confirms it first.</summary>
    public const string IssuerChanged = "issuer-changed";
}

/// <summary>
/// Why a turn asks the person to connect a server that each person connects to with OAuth: the
/// <c>reason</c> of the <c>connection-required</c> event and message part.
/// </summary>
public static class NhAssistantMcpConnectionReasons
{
    /// <summary>The person has not connected the server.</summary>
    public const string NotConnected = "not-connected";

    /// <summary>The person's connection ended; connecting again restores it.</summary>
    public const string ReauthorizationRequired = "reauthorization-required";

    /// <summary>The server asked for permissions the connection lacks; connecting again adds them.</summary>
    public const string InsufficientScope = "insufficient-scope";
}

/// <summary>
/// Whether the tools of an MCP server are offered in turns that no person's request carries:
/// headless agent runs and the execution of their deferred proposals. A person's chat turn and a
/// person typing in an agent thread are not affected.
/// </summary>
public static class NhAssistantMcpHeadlessUses
{
    /// <summary>
    /// Never in headless turns. The default for every server.
    /// </summary>
    public const string Never = "never";

    /// <summary>
    /// In headless turns with the server's organization credential. Only for servers whose
    /// credential belongs to the organization (<c>none</c>, <c>bearer</c>, <c>api-key</c> and
    /// <c>basic</c>). The tools then also accept a code grant of the agent registration
    /// (<c>mcp.&lt;server&gt;.*</c>).
    /// </summary>
    public const string Organization = "organization";

    /// <summary>
    /// In headless turns with the credential of the person the run acts for, only when that person
    /// consented to background use of the server. For <c>forward-user-token</c>: a short-lived
    /// delegated NewHeap token for the person, sent only to hosts in <c>ForwardUserTokenHosts</c>.
    /// </summary>
    public const string Personal = "personal";

    public static bool IsValid(string? value)
    {
        return value is Never or Organization or Personal;
    }

    /// <summary>
    /// Whether the headless use fits the authentication mode of the server.
    /// </summary>
    public static bool FitsAuthMode(string headlessUse, string authMode)
    {
        return FitsAuthMode(headlessUse, authMode, NhAssistantMcpConnectionScopes.Organization);
    }

    /// <summary>
    /// Whether the headless use fits the authentication mode and connection scope of the server:
    /// <see cref="Organization"/> needs a credential of the organization, <see cref="Personal"/> a
    /// forwarded token or a personal OAuth connection.
    /// </summary>
    public static bool FitsAuthMode(string headlessUse, string authMode, string? connectionScope)
    {
        if (headlessUse == Never)
        {
            return true;
        }
        if (headlessUse == Organization)
        {
            return NhAssistantMcpAuthModes.IsOrganizationCredential(authMode, connectionScope);
        }
        return headlessUse == Personal
            && (authMode == NhAssistantMcpAuthModes.ForwardUserToken
                || (authMode == NhAssistantMcpAuthModes.OAuth && connectionScope == NhAssistantMcpConnectionScopes.User));
    }
}

/// <summary>
/// How the assistant talks to an MCP server.
/// </summary>
public static class NhAssistantMcpTransports
{
    /// <summary>
    /// Streamable HTTP only. The default.
    /// </summary>
    public const string StreamableHttp = "streamable-http";

    /// <summary>
    /// Streamable HTTP first, then the deprecated HTTP+SSE transport for older servers. Every request,
    /// including the one to the SSE <c>endpoint</c> event, stays on the configured origin.
    /// </summary>
    public const string Auto = "auto";

    public static bool IsValid(string? value)
    {
        return value is StreamableHttp or Auto;
    }
}

/// <summary>
/// Who an MCP connection record belongs to.
/// </summary>
public static class NhAssistantMcpConnectionOwners
{
    public const string Organization = "organization";

    public const string User = "user";

    /// <summary>
    /// <see cref="NhAssistantAuditEvent.McpConnectionOwner"/> of a call to a server without a
    /// credential.
    /// </summary>
    public const string None = "none";
}

public static class NhAssistantMcpToolEffects
{
    public const string ReadOnly = "read-only";
    public const string Mutation = "mutation";
}

public static class NhAssistantMcpToolStatuses
{
    public const string Available = "available";
    public const string SchemaChanged = "schema-changed";
    public const string Missing = "missing";
}

public static class NhAssistantStyles
{
    public const string Default = "default";
    public const string Direct = "direct";
    public const string Personal = "personal";
    public const string Detailed = "detailed";

    public static bool IsValid(string? value)
    {
        return value is Default or Direct or Personal or Detailed;
    }
}

public static class NhAssistantAddressForms
{
    public const string Informal = "informal";
    public const string Formal = "formal";

    public static bool IsValid(string? value)
    {
        return value is Informal or Formal;
    }
}

public static class NhAssistantResponseLengths
{
    public const string Short = "short";
    public const string Normal = "normal";
    public const string Long = "long";

    public static bool IsValid(string? value)
    {
        return value is Short or Normal or Long;
    }
}

/// <summary>
/// The language level a person, or the application's default preferences, may choose for the
/// assistant's answers. The choice is optional: without one the prompt carries no language-level line.
/// </summary>
public static class NhAssistantLanguageLevels
{
    /// <summary>
    /// Everyday words, without jargon, internal names, identifiers, codes or tool names unless the
    /// person asks for them or must pass them on; steps as the person sees them on screen; technical
    /// details that cannot be left out last and short, under the heading "Technical details".
    /// </summary>
    public const string Plain = "plain";

    /// <summary>
    /// The terms of the person's own field are fine; technical matters are explained briefly.
    /// </summary>
    public const string Professional = "professional";

    /// <summary>
    /// Exact names, codes, settings and log lines, without simplification.
    /// </summary>
    public const string Technical = "technical";

    /// <summary>
    /// Whether <paramref name="value"/> is one of the three levels. <see langword="null"/> is not a
    /// level: it means that no level was chosen.
    /// </summary>
    public static bool IsValid(string? value)
    {
        return value is Plain or Professional or Technical;
    }
}

/// <summary>
/// Stable, content-free failure codes of the administration and MCP surface.
/// </summary>
public static class NhAssistantAdminErrorCodes
{
    public const string VersionConflict = "assistant-version-conflict";
    /// <summary>
    /// Invalid input; the error body lists field errors in <c>errors</c> with camelCase keys.
    /// </summary>
    public const string ValidationFailed = "assistant-validation";
    public const string Forbidden = "assistant-forbidden";
    public const string NotFound = "assistant-not-found";
    public const string AgentExists = "assistant-agent-exists";
    public const string CodeAgentNotDeletable = "assistant-code-agent-not-deletable";
    public const string NotCodeAgent = "assistant-agent-not-code";

    /// <summary>
    /// No agent metadata entry with this name is registered with <c>AddAgentMetadata</c>.
    /// </summary>
    public const string MetadataEntryNotFound = "assistant-metadata-entry-not-found";

    /// <summary>
    /// The metadata entry of an agent in code is set in code; only an entry registered with
    /// <c>Editable()</c> may be overridden.
    /// </summary>
    public const string MetadataReadOnly = "assistant-metadata-read-only";
    public const string McpServerNotFound = "assistant-mcp-server-not-found";
    public const string McpServerExists = "assistant-mcp-server-exists";
    public const string McpToolNotFound = "assistant-mcp-tool-not-found";
    public const string McpUnreachable = "assistant-mcp-unreachable";
    public const string McpUnauthorized = "assistant-mcp-unauthorized";
    public const string McpHostBlocked = "assistant-mcp-host-blocked";
    public const string McpSchemaChanged = "assistant-mcp-schema-changed";
    public const string McpToolDisabled = "assistant-mcp-tool-disabled";

    /// <summary>
    /// A mutating MCP tool a host exports to a person's own client has no reviewed context binding, so
    /// the remote server could not learn who acts; it is not exported.
    /// </summary>
    public const string McpContextBindingRequired = "assistant-mcp-context-binding-required";

    /// <summary>
    /// A response of the MCP server, a JSON response or one event of its event stream, is longer than
    /// <see cref="NhAssistantMcpOptions.MaxResponseBytes"/>; the host stopped reading it.
    /// </summary>
    public const string McpResponseTooLarge = "assistant-mcp-response-too-large";

    /// <summary>
    /// The MCP server lists more tools than <see cref="NhAssistantMcpOptions.MaxTools"/>, or more pages
    /// of them than <see cref="NhAssistantMcpOptions.MaxToolListPages"/>; the host takes none of them.
    /// </summary>
    public const string McpToolListTooLarge = "assistant-mcp-tool-list-too-large";

    /// <summary>
    /// Two MCP tools of one turn would reach the model under one function name, such as two tools of a
    /// server whose names differ only in case or punctuation; the turn offers neither, so the order of
    /// a list never decides which one a call reaches.
    /// </summary>
    public const string McpToolNameConflict = "assistant-mcp-tool-name-conflict";

    /// <summary>
    /// The MCP server answered <c>403</c> with <c>error="insufficient_scope"</c>: the credential is
    /// valid but lacks a permission the call needs.
    /// </summary>
    public const string McpInsufficientScope = "assistant-mcp-insufficient-scope";

    /// <summary>
    /// The MCP server's tools are not offered in headless turns (its headless use is <c>never</c>,
    /// or a person's credential is needed).
    /// </summary>
    public const string McpHeadlessNotAllowed = "assistant-mcp-headless-not-allowed";

    /// <summary>
    /// The call was authorized for someone other than the person whose credential the connection
    /// carries, so the request was not sent.
    /// </summary>
    public const string McpCredentialMismatch = "assistant-mcp-credential-mismatch";

    /// <summary>
    /// A headless run needs the person's consent to background use of the server, and there is none
    /// for the server as it is configured now.
    /// </summary>
    public const string McpConsentRequired = "assistant-mcp-consent-required";

    /// <summary>
    /// A person asked for the run's turn (started it by hand, asked through another assistant, or
    /// typed a message the run answers) and the turn acts for someone else, such as the account the
    /// agent answers to; it may use only the asking person's own connection to a server with personal
    /// background use, never another person's.
    /// </summary>
    public const string McpInitiatorOnly = "assistant-mcp-initiator-only";

    /// <summary>
    /// No delegated token could be issued for the person, for example because the account may not
    /// sign in, or because the host does not restrict delegated tokens in every bearer scheme.
    /// </summary>
    public const string McpDelegatedTokenUnavailable = "assistant-mcp-delegated-token-unavailable";

    /// <summary>
    /// The secret reference does not name a registered source, or the source has no value for it.
    /// </summary>
    public const string McpSecretReferenceInvalid = "assistant-mcp-secret-reference-invalid";

    /// <summary>
    /// The client certificate reference names no configured certificate with a private key.
    /// </summary>
    public const string McpCertificateReferenceInvalid = "assistant-mcp-certificate-reference-invalid";

    /// <summary>The caller has no active connection to a server that needs one.</summary>
    public const string McpConnectionRequired = "assistant-mcp-connection-required";

    /// <summary>The connection's tokens can no longer be renewed; its owner connects again.</summary>
    public const string McpReauthorizationRequired = "assistant-mcp-reauthorization-required";

    /// <summary>The server asked for a scope that the administrator did not allow.</summary>
    public const string McpScopeNotAllowed = "assistant-mcp-scope-not-allowed";

    /// <summary>The authorization server ended the authorization with an error, for example a denial.</summary>
    public const string McpAuthorizationFailed = "assistant-mcp-authorization-failed";

    /// <summary>The authorization is unknown, already used or expired.</summary>
    public const string McpAuthorizationExpired = "assistant-mcp-authorization-expired";

    /// <summary>The authorization response or its completion does not belong to this flow.</summary>
    public const string McpAuthorizationInvalid = "assistant-mcp-authorization-invalid";

    /// <summary>No usable protected resource or authorization server metadata was found.</summary>
    public const string McpDiscoveryFailed = "assistant-mcp-discovery-failed";

    /// <summary>The authorization server does not support PKCE with <c>S256</c>.</summary>
    public const string McpPkceUnsupported = "assistant-mcp-pkce-unsupported";

    /// <summary>The authorization server offers no registration the host can use; enter a client id.</summary>
    public const string McpClientRegistrationRequired = "assistant-mcp-client-registration-required";

    /// <summary>The token endpoint could not be reached or answered with an unexpected error.</summary>
    public const string McpTokenRequestFailed = "assistant-mcp-token-request-failed";

    /// <summary>The server names another authorization server than the confirmed one.</summary>
    public const string McpIssuerChanged = "assistant-mcp-issuer-changed";

    /// <summary>An OAuth server is used before an administrator confirmed its authorization server.</summary>
    public const string McpAuthorizationNotConfirmed = "assistant-mcp-authorization-not-confirmed";

    /// <summary>The host has no OAuth redirect URI (<c>NewHeap:AI:Assistant:Mcp:OAuth:RedirectUri</c>).</summary>
    public const string McpOAuthNotConfigured = "assistant-mcp-oauth-not-configured";

    /// <summary>The caller has too many unfinished authorizations.</summary>
    public const string McpTooManyAuthorizations = "assistant-mcp-too-many-authorizations";

    /// <summary>
    /// The server has no OAuth connection of the kind asked for: authorizing needs a server with the
    /// <c>oauth</c> authorization code flow, the organization's connection exists for <c>oauth</c> and
    /// <c>oauth-client-credentials</c>, and personal connections only for <c>oauth</c> servers that
    /// each person connects to.
    /// </summary>
    public const string McpConnectionNotSupported = "assistant-mcp-connection-not-supported";

    /// <summary>
    /// A stored secret of the server can no longer be read, for example after the data protection
    /// keys changed; an administrator enters it again.
    /// </summary>
    public const string McpSecretUnreadable = "assistant-mcp-secret-unreadable";

    /// <summary>
    /// The application's secret resolver failed while reading a secret reference; it may work again
    /// later.
    /// </summary>
    public const string McpSecretUnavailable = "assistant-mcp-secret-unavailable";

    /// <summary>
    /// The application's text asset source (<c>UseTextAssetSource</c>) has no asset with the asked id
    /// and version, or the application registers none.
    /// </summary>
    public const string InstructionsAssetNotFound = "assistant-instructions-asset-not-found";

    /// <summary>
    /// The application's text asset source failed while a save or the administration read an asset;
    /// nothing was saved, and it may work again later.
    /// </summary>
    public const string InstructionsAssetUnavailable = "assistant-instructions-asset-unavailable";

    public const string InstructionsTooLong = "assistant-instructions-too-long";
    public const string ContextNotFound = "assistant-context-not-found";

    /// <summary>
    /// A change of an alert kind's settings (<c>PUT admin/alert-kinds/{id}</c>) switches off a kind that
    /// is required or whose code does not let an administrator switch it off. Nothing was saved.
    /// </summary>
    public const string AlertKindSwitchOffNotAllowed = "assistant-alert-kind-switch-off-not-allowed";

    /// <summary>
    /// A change of an alert kind's settings changes a part of its default delivery that its code does not
    /// let an administrator change; the field errors name the parts (<c>delivery.digestTimes</c>,
    /// <c>delivery.workdaysOnly</c>, <c>delivery.immediatelyFrom</c>, <c>delivery.quietHours</c>). A value
    /// that repeats the code's is accepted. Nothing was saved.
    /// </summary>
    public const string AlertKindDeliveryNotAllowed = "assistant-alert-kind-delivery-not-allowed";

    /// <summary>
    /// The delivery in a change of an alert kind's settings is malformed: an unknown mode or urgency, a
    /// digest without one to four distinct times of day as <c>HH:mm</c>, an immediate delivery with digest
    /// times, working days or an urgency from which it is immediate, or quiet hours without a start and an
    /// end as <c>HH:mm</c> that differ; the field errors name the parts. Nothing was saved.
    /// </summary>
    public const string AlertKindDeliveryInvalid = "assistant-alert-kind-delivery-invalid";

    /// <summary>
    /// The agent's model cannot raise the kind (FB87-9): the kind does not allow a model in code
    /// (<see cref="NhAssistantAlertKindBuilder.RaisedByModel"/>), the agent does not list it with
    /// <c>Alerts(...)</c>, or the agent does no work of its own, such as a chat-only agent or a shadow
    /// variant. Nothing was saved.
    /// </summary>
    public const string AlertModelNotAllowed = "assistant-alert-model-not-allowed";

    /// <summary>
    /// A switch that lets an agent's model raise alerts of a kind goes live only from shadow (FB87-9), also
    /// after the kind's template changed. Nothing was saved.
    /// </summary>
    public const string AlertModelShadowFirst = "assistant-alert-model-shadow-first";
}

/// <summary>
/// Stable, content-free field error values in the <c>errors</c> object of an
/// <c>assistant-validation</c> response.
/// </summary>
public static class NhAssistantFieldErrors
{
    public const string Required = "required";
    public const string Invalid = "invalid";
    public const string TooLong = "too-long";
    public const string NotFound = "not-found";

    /// <summary>
    /// The value is valid but the ceiling in code does not allow it, for example a consultation route
    /// that <c>UseConsultationsAsData</c> does not name.
    /// </summary>
    public const string NotAllowed = "not-allowed";

    /// <summary>
    /// The field belongs to a part an agent package locks (<see cref="NhAssistantPackageLockFields"/>):
    /// it keeps the package's value until an administrator unlinks the part.
    /// </summary>
    public const string Locked = "locked";

    /// <summary>
    /// Changing the field takes the application's agent rights policy
    /// (<see cref="NhAssistantBuilder.UseAgentRightsPolicy"/>), which the person does not pass.
    /// </summary>
    public const string RightsRequired = "rights-required";

    /// <summary>
    /// The model profile, a registered one, permits the assistant's execution region
    /// (<c>UseExecutionRegion</c>) neither itself nor through a fallback, so every model call of the data
    /// skill or agent would be refused with <see cref="NhAssistantErrorCodes.ModelRegionDenied"/>.
    /// </summary>
    public const string RegionNotPermitted = "region-not-permitted";
}

/// <summary>
/// Collects field errors (camelCase field names) and turns them into one failure, by default
/// <c>assistant-validation</c>. Field errors travel as result items named <c>field:&lt;name&gt;</c>
/// after the code item, and the endpoints return them in the <c>errors</c> object of the error body.
/// A field of a nested input object is named with its path in dots, for example
/// <c>oauth.clientSecretReference</c>, exactly as the client names the field.
/// </summary>
internal sealed class NhAssistantValidationErrors
{
    public const string FieldPrefix = "field:";

    private readonly Dictionary<string, List<string>> _errors = new(StringComparer.Ordinal);

    public bool IsEmpty => _errors.Count == 0;

    public NhAssistantValidationErrors Add(string field, string error)
    {
        if (!_errors.TryGetValue(field, out var list))
        {
            _errors[field] = list = [];
        }
        if (!list.Contains(error, StringComparer.Ordinal))
        {
            list.Add(error);
        }
        return this;
    }

    public NhAssistantValidationErrors Require(bool valid, string field, string error)
    {
        return valid ? this : Add(field, error);
    }

    public NewHeap.Platform.Common.Models.TaskResult ToResult()
    {
        return ToResult(NhAssistantAdminErrorCodes.ValidationFailed, "The input is invalid.");
    }

    /// <summary>
    /// The field errors as a failure with its own code, such as
    /// <see cref="NhAssistantErrorCodes.RunFilterInvalid"/> for the filter of a run history.
    /// </summary>
    public NewHeap.Platform.Common.Models.TaskResult ToResult(string code, string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        var result = NewHeap.Platform.Common.Models.TaskResult.Failed(code, message);
        foreach (var (field, errors) in _errors)
        {
            result.AddError(FieldPrefix + field, errors.ToArray());
        }
        return result;
    }

    public static NewHeap.Platform.Common.Models.TaskResult Failed(string field, string error)
    {
        return new NhAssistantValidationErrors().Add(field, error).ToResult();
    }
}
