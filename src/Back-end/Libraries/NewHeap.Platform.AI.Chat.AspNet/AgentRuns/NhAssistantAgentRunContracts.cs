using System.Text.Json;
using System.Text.Json.Serialization;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Runs;
using NewHeap.Platform.AI.Chat.Runtime;

namespace NewHeap.Platform.AI.Chat.AspNet.AgentRuns;

/// <param name="ConversationId">The thread conversation; read it with <c>GET conversations/{id}</c>.</param>
/// <param name="Role">The caller's role on the subject: reader, participant or approver.</param>
public sealed record NhAssistantThreadDto(
    Guid ConversationId,
    string AgentId,
    string SubjectType,
    string SubjectId,
    string? SubjectDisplayName,
    string Accountability,
    string AccountableOwnerId,
    string Role,
    NhAssistantRunDto? ActiveRun,
    int WaitingInputs)
{
    /// <summary>
    /// The thread holds the agent's shadow work about the subject: only administrators see it,
    /// nobody is notified and nothing proposed in it executes.
    /// </summary>
    public bool Shadow { get; init; }

    /// <summary>
    /// The name of the subject type in the caller's language, such as "Project", when the application
    /// named the type with <c>AddSubjectType</c>; <see langword="null"/> otherwise.
    /// </summary>
    public string? SubjectTypeName { get; init; }

    /// <summary>
    /// Where the application shows the subject, from the type's link template; <see langword="null"/>
    /// without one.
    /// </summary>
    public string? SubjectLink { get; init; }
}

/// <param name="Thread">The agent's thread about the subject, or <see langword="null"/> before its first run.</param>
/// <param name="CanStart">Whether the caller may start the agent on the subject.</param>
public sealed record NhAssistantThreadLookupDto(
    NhAssistantThreadDto? Thread,
    bool CanStart,
    string Role);

/// <param name="Configured">Whether the agent keeps a working memory at all.</param>
/// <param name="Memory">The memory as JSON, or <see langword="null"/> while it is empty.</param>
public sealed record NhAssistantThreadMemoryDto(
    bool Configured,
    int SchemaVersion,
    JsonElement? Memory,
    DateTimeOffset? UpdatedAt);

/// <param name="Restricted">The artifact came from the agent's own grant and the caller may not read it.</param>
public sealed record NhAssistantArtifactDto(
    Guid Id,
    string Name,
    int Version,
    string ContentType,
    long SizeBytes,
    DateTimeOffset CreatedAt,
    Guid? RunId,
    bool Restricted)
{
    /// <summary>The message whose tool saved this file; null for files without a recorded tool call.</summary>
    public Guid? MessageId { get; init; }
}

public sealed record NhAssistantStartAgentRequest(
    string? AgentId,
    string? SubjectType,
    string? SubjectId,
    string? Message);

public sealed record NhAssistantTriggerReceiptDto(
    string TriggerId,
    string Outcome,
    Guid? RunId,
    Guid? ConversationId,
    string? ReasonCode);

public sealed record NhAssistantRunDto(
    Guid Id,
    Guid ConversationId,
    string TriggerId,
    string Status,
    string? FailureClass,
    string? FailureCode,
    string? InitiatorActorId,
    string AccountableOwnerId,
    int Attempt,
    int AgentVersion,
    int ToolCalls,
    long InputTokens,
    long OutputTokens,
    int ProposalCount,
    string? Summary,
    bool Shadow,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? EndedAt,
    Guid? BackgroundOperationId)
{
    /// <summary>
    /// How the run worked: <c>model</c>, <c>rule</c> without a model, or <c>rule-then-model</c> when
    /// the agent's rules handed it over (see <see cref="NhAssistantRunKinds"/>).
    /// </summary>
    public string Kind { get; init; } = NhAssistantRunKinds.Model;

    /// <summary>
    /// The skill of the agent the run worked in; <see langword="null"/> for the agent's own tools.
    /// </summary>
    public string? Skill { get; init; }

    /// <summary>
    /// Who chose <see cref="Skill"/>: <c>trigger</c>, <c>rules</c>, <c>triage</c> or <c>model</c>.
    /// </summary>
    public string? SkillChosenBy { get; init; }

    /// <summary>
    /// The version of a skill defined as data the run worked in; <see langword="null"/> for a skill
    /// in code.
    /// </summary>
    public int? SkillVersion { get; init; }

    /// <summary>
    /// The run evaluated a candidate version of its skill in the shadow thread.
    /// </summary>
    public bool SkillCandidate { get; init; }

    /// <summary>
    /// The version of the trigger defined as data that started the run; <see langword="null"/> for a
    /// trigger in code or a reserved trigger.
    /// </summary>
    public int? TriggerVersion { get; init; }

    /// <summary>
    /// The run evaluated a candidate version of its data trigger in the shadow thread.
    /// </summary>
    public bool TriggerCandidate { get; init; }

    /// <summary>
    /// The agent that handed the run's work off; <see langword="null"/> for a run no agent asked for.
    /// </summary>
    public string? RequestedByAgentId { get; init; }

    /// <summary>
    /// The thread of the run that handed the work off, only in a thread's run list and only when the
    /// reader may open that thread.
    /// </summary>
    public Guid? RequestedByConversationId { get; init; }

    /// <summary>
    /// How many hand-offs led to the run: 0 for a run no agent asked for.
    /// </summary>
    public int HandOffDepth { get; init; }
}

public sealed record NhAssistantRunListDto(
    IReadOnlyList<NhAssistantRunDto> Items,
    int Total);

/// <param name="Mode"><c>resume</c> continues from the last checkpoint; <c>restart</c> starts a new run in the same thread.</param>
public sealed record NhAssistantRetryRunRequest(string? Mode);

/// <param name="Presentation">
/// The application's localized explanation of the proposal from its
/// <see cref="INhAssistantToolPresenter"/>, written when the proposal was recorded; show it instead
/// of <paramref name="ArgumentsPreview"/>. <see langword="null"/> when no presenter handled the tool.
/// </param>
public sealed record NhAssistantProposalDto(
    Guid ApprovalId,
    Guid ProposalId,
    string ProposalHash,
    Guid ConversationId,
    Guid? RunId,
    string AgentId,
    string SubjectType,
    string SubjectId,
    string? SubjectDisplayName,
    string ToolId,
    string Summary,
    NhAssistantApprovalPresentationDto? Presentation,
    string ArgumentsPreview,
    IReadOnlyList<string> Targets,
    string Status,
    string Mode,
    string? PolicyId,
    string GrantSource,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    string? InitiatorActorId,
    string? DecidedByActorId,
    DateTimeOffset? DecidedAt,
    string? ExecutionResultCode,
    DateTimeOffset? ExecutedAt)
{
    /// <summary>
    /// For a proposal the application executes (<see cref="NhAssistantBuilder.ExecuteInApplication"/>),
    /// until when its report of the latest hand-off is due, on the application's clock: while the
    /// proposal is <c>awaiting-application</c> the deadline after which it becomes
    /// <c>execution-unknown</c>, and afterwards the sign that an approver resolves it with
    /// <c>hand-to-application</c> instead of <c>re-execute</c>. <see langword="null"/> for a proposal that
    /// was never handed to the application.
    /// </summary>
    public DateTimeOffset? ExecutionReportDueAt { get; init; }

    /// <summary>
    /// Why a stale proposal no longer fits: <c>already-done</c>, <c>changed</c> or
    /// <c>not-applicable</c>; <see langword="null"/> for other statuses. The reason code is
    /// <see cref="ExecutionResultCode"/>.
    /// </summary>
    public string? StaleKind { get; init; }

    /// <summary>
    /// The explanation of a stale proposal in the caller's language, when the application gave one,
    /// such as who already did the work.
    /// </summary>
    public string? StaleExplanation { get; init; }

    /// <summary>
    /// Who made the proposal stale, when the application's guard named them.
    /// </summary>
    public string? StaleByActorId { get; init; }

    /// <summary>
    /// The name of <see cref="StaleByActorId"/> from the subject's member snapshot, or
    /// <see langword="null"/> when the snapshot does not know the person.
    /// </summary>
    public string? StaleByDisplayName { get; init; }

    /// <summary>
    /// The application objects the proposal changes, as its guards named them, so clients can group
    /// proposals by object. <c>Targets</c> holds the invocation's execution scopes instead.
    /// </summary>
    public IReadOnlyList<NhAssistantProposalObjectDto> Objects { get; init; } = [];

    /// <summary>
    /// The newer proposal for the same objects that replaced this withdrawn one.
    /// </summary>
    public Guid? SupersededByApprovalId { get; init; }

    /// <summary>
    /// Why the agent's rules proposed it, in the caller's language; <see langword="null"/> for model
    /// proposals.
    /// </summary>
    public string? Rationale { get; init; }

    /// <summary>
    /// The consultation that proposed it, when another assistant consulted the agent on behalf of
    /// <see cref="InitiatorActorId"/>. <see cref="ConsultationRoute"/> says whose rights execute it.
    /// </summary>
    public Guid? ConsultationId { get; init; }

    /// <summary>
    /// How a consultation's proposal is decided and whose rights execute it: <c>asker-decides</c> (the
    /// person who asked decides it in their own conversation), <c>subject-asker-rights</c> (the
    /// subject's approvers; the asker's rights) or <c>subject-agent-rights</c> (the subject's approvers
    /// other than the asker; the agent's own rights). <see langword="null"/> for a run's proposal.
    /// </summary>
    public string? ConsultationRoute { get; init; }

    /// <summary>
    /// The caller's own feedback on the proposal, or <see langword="null"/> when they gave none.
    /// Other people's feedback is shown to administrators only.
    /// </summary>
    public NhAssistantProposalFeedbackDto? Feedback { get; init; }

    /// <summary>
    /// The name of <see cref="DecidedByActorId"/> from the subject's member snapshot, or
    /// <see langword="null"/> when the snapshot does not know the person; show the id then.
    /// </summary>
    public string? DecidedByDisplayName { get; init; }

    /// <summary>
    /// Whether the caller may give or change feedback with <c>PUT approvals/{approvalId}/feedback</c>:
    /// the proposal was rejected, expired, withdrawn or closed as stale, and the caller decided it or
    /// is an approver of the subject.
    /// </summary>
    public bool CanGiveFeedback { get; init; }

    /// <summary>
    /// The name of the subject type in the caller's language, when the application named the type;
    /// <see langword="null"/> otherwise.
    /// </summary>
    public string? SubjectTypeName { get; init; }

    /// <summary>
    /// Where the application shows the subject; <see langword="null"/> without a link template.
    /// </summary>
    public string? SubjectLink { get; init; }

    /// <summary>
    /// The run that placed this proposal here from another subject, such as a run for the whole
    /// application; <see langword="null"/> for a proposal made in this thread. Clients show "Proposed by
    /// a run for …" with a link to that run's thread.
    /// </summary>
    public NhAssistantProposalOriginDto? PlacedBy { get; init; }

    /// <summary>
    /// The subject the proposal's subject belonged to when the proposal was made, such as the project
    /// of a task, as the application's subject access resolver described it; <see langword="null"/>
    /// without one. The grouped inbox groups by it.
    /// </summary>
    public NhAssistantProposalParentDto? Parent { get; init; }
}

/// <summary>
/// The subject a proposal's subject belonged to when the proposal was made. The name is the one
/// recorded then; the type's name and the link follow the application's registration of the type,
/// when it registered one.
/// </summary>
public sealed record NhAssistantProposalParentDto(
    string SubjectType,
    string SubjectId,
    string? DisplayName)
{
    /// <summary>
    /// The name of the parent's type in the caller's language, when the application named the type.
    /// </summary>
    public string? SubjectTypeName { get; init; }

    /// <summary>
    /// Where the application shows the parent; <see langword="null"/> without a link template.
    /// </summary>
    public string? SubjectLink { get; init; }
}

/// <summary>
/// The run that placed a proposal at another object, and the thread it ran in. A reader of the object
/// may not read the run's own subject, so its name is given only for the whole application; opening
/// the thread checks the reader's access as always.
/// </summary>
/// <param name="ConversationId">The thread of the run that placed the proposal.</param>
/// <param name="RunId">The run that placed it.</param>
/// <param name="SubjectType">The run's subject type, such as <c>nh-system</c> for the whole application.</param>
public sealed record NhAssistantProposalOriginDto(
    Guid ConversationId,
    Guid? RunId,
    string? SubjectType)
{
    /// <summary>
    /// The run's subject id for the whole application (<c>global</c> or <c>division-{id}</c>);
    /// <see langword="null"/> for another object.
    /// </summary>
    public string? SubjectId { get; init; }

    /// <summary>
    /// The name of the run's subject for the whole application, in the caller's language;
    /// <see langword="null"/> for another object.
    /// </summary>
    public string? SubjectDisplayName { get; init; }

    /// <summary>
    /// The name of the run's subject type in the caller's language, when the application named it.
    /// </summary>
    public string? SubjectTypeName { get; init; }
}

/// <summary>
/// An application object a proposal changes, such as <c>("project-task", "4711")</c>.
/// </summary>
public sealed record NhAssistantProposalObjectDto(string Type, string Id);

/// <param name="Category">One of <c>incorrect</c>, <c>wrong-value</c>, <c>not-needed</c>, <c>not-now</c>, <c>already-done</c>, <c>not-allowed</c> or <c>other</c>.</param>
/// <param name="Text">Optional explanation of at most 1,000 characters.</param>
public sealed record NhAssistantProposalFeedbackRequest(
    string? Category,
    string? Text);

/// <param name="ApprovalIds">At most 50 proposals that were rejected together.</param>
public sealed record NhAssistantBulkProposalFeedbackRequest(
    IReadOnlyList<Guid>? ApprovalIds,
    string? Category,
    string? Text);

/// <param name="Group"><c>wrong</c>, <c>right-but-not-now</c>, <c>not-allowed</c> or <c>other</c>.</param>
/// <param name="Bulk">The feedback was given once for several proposals rejected together.</param>
public sealed record NhAssistantProposalFeedbackDto(
    Guid ApprovalId,
    string Category,
    string Group,
    string? Text,
    bool Bulk,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record NhAssistantFeedbackOutcomeDto(
    Guid ApprovalId,
    bool Succeeded,
    string? Code);

public sealed record NhAssistantBulkProposalFeedbackDto(IReadOnlyList<NhAssistantFeedbackOutcomeDto> Results);

public sealed record NhAssistantFeedbackCategoryCountDto(
    string Category,
    string Group,
    int Count);

/// <summary>
/// The proposals of one tool and agent version within the report's period and what people said
/// about them.
/// </summary>
/// <param name="AgentVersion">The agent row version of the runs that proposed them; <see langword="null"/> for proposals of consultations.</param>
/// <param name="Approved">Approved proposals, including those that executed, failed, closed as stale or were resolved.</param>
/// <param name="ExecutionFailed">Approved proposals whose execution failed; part of <paramref name="Approved"/>.</param>
/// <param name="Stale">Approved proposals closed right before execution because they no longer fit; part of <paramref name="Approved"/>.</param>
/// <param name="RejectionRate">Rejected divided by approved plus rejected, or <see langword="null"/> before anyone decided.</param>
/// <param name="RejectedWithFeedback">Rejected proposals with at least one feedback.</param>
/// <param name="FeedbackProposals">Proposals of any status with at least one feedback.</param>
/// <param name="FeedbackAuthors">Different people who gave feedback, so one critical approver is visible as one.</param>
public sealed record NhAssistantFeedbackSummaryRowDto(
    string ToolId,
    int? AgentVersion,
    int Pending,
    int Approved,
    int Rejected,
    int Expired,
    int Withdrawn,
    int Stale,
    int ExecutionFailed,
    double? RejectionRate,
    int RejectedWithFeedback,
    int FeedbackProposals,
    int FeedbackAuthors,
    IReadOnlyList<NhAssistantFeedbackCategoryCountDto> Categories)
{
    /// <summary>
    /// Open proposals closed before anyone decided because they no longer fit, such as work a person
    /// already did. They are neither approved nor rejected and do not count in the rejection rate.
    /// </summary>
    public int Invalidated { get; init; }

    /// <summary>
    /// Why proposals closed as stale, per kind and reason code, before and after approval.
    /// </summary>
    public IReadOnlyList<NhAssistantInvalidationCountDto> Invalidations { get; init; } = [];

    /// <summary>
    /// How long people took from the proposal to their decision, for the approved and rejected
    /// proposals a person decided; <see langword="null"/> before anyone decided.
    /// </summary>
    public NhAssistantDecisionTimeDto? DecisionTime { get; init; }
}

/// <summary>
/// How long people took from a proposal to their decision: the median and the 90th percentile, with
/// linear interpolation between the nearest decisions as <c>percentile_cont</c> computes it, in whole
/// seconds. Only proposals a person approved or rejected count, never expired, withdrawn or
/// invalidated ones, nor decisions of agents or of the platform.
/// </summary>
/// <param name="SampleSize">The decisions the times are computed from.</param>
/// <param name="Sampled">
/// True when the group had more decisions than the sample holds (1,000): the times are those of the
/// newest decisions of the period.
/// </param>
public sealed record NhAssistantDecisionTimeDto(
    int SampleSize,
    int MedianSeconds,
    int Percentile90Seconds,
    bool Sampled);

/// <summary>
/// The numbers of one kind of action (tool) in the period: what people decided and how fast.
/// </summary>
/// <param name="Approved">Approved proposals, including those that executed, failed, closed as stale when they ran or were resolved.</param>
/// <param name="Decisions">Approved plus rejected.</param>
/// <param name="Invalidated">Open proposals closed before anyone decided because they no longer fit; not part of the decisions.</param>
/// <param name="StaleAfterApproval">Approved proposals closed right before they ran because they no longer fit; part of <paramref name="Approved"/>.</param>
/// <param name="ExecutionFailed">Approved proposals whose execution failed; part of <paramref name="Approved"/>.</param>
/// <param name="ApprovalRate">Approved divided by the decisions, or <see langword="null"/> before anyone decided.</param>
/// <param name="RejectionRate">Rejected divided by the decisions, or <see langword="null"/> before anyone decided.</param>
/// <param name="DecisionTime">How long people took to decide, or <see langword="null"/> before anyone decided.</param>
/// <param name="LastRejectedAt">When a person last rejected a proposal of the period, or <see langword="null"/>.</param>
public sealed record NhAssistantProposalKindNumbersDto(
    int Pending,
    int Approved,
    int Rejected,
    int Decisions,
    int Expired,
    int Withdrawn,
    int Invalidated,
    int StaleAfterApproval,
    int ExecutionFailed,
    double? ApprovalRate,
    double? RejectionRate,
    NhAssistantDecisionTimeDto? DecisionTime,
    DateTimeOffset? LastRejectedAt);

/// <summary>
/// One agent's proposals of one kind of action in the period, and whether the numbers make the kind a
/// candidate for running without approval for that agent. A candidate is a suggestion only: it changes
/// nothing about how the agent's proposals are decided.
/// </summary>
/// <param name="AgentDisplayName">The agent's name: a translation key for an agent in code (<paramref name="AgentSource"/> <c>code</c>), the name an administrator typed otherwise; <see langword="null"/> for an agent that no longer exists.</param>
/// <param name="AgentSource"><c>code</c> or <c>admin</c>; <see langword="null"/> for an agent that no longer exists.</param>
/// <param name="Candidate">The numbers meet every threshold of <see cref="NhAssistantRoutineCandidateThresholdsDto"/>.</param>
/// <param name="UnmetThresholds">The thresholds the numbers miss, as <see cref="NhAssistantRoutineCandidateReasons"/> codes; empty for a candidate.</param>
public sealed record NhAssistantRoutineCandidateDto(
    string AgentId,
    string? AgentDisplayName,
    string? AgentSource,
    string ToolId,
    NhAssistantProposalKindNumbersDto Numbers,
    bool Candidate,
    IReadOnlyList<string> UnmetThresholds);

/// <summary>
/// One kind of action over all agents: the numbers of every agent together, and per agent the numbers
/// and whether the kind is a candidate for running without approval for it.
/// </summary>
/// <param name="DisplayName">The name the proposal cards show for the kind, from the presentation of its newest proposal in the caller's culture; the tool id without one.</param>
/// <param name="Agents">Per agent, most decisions first.</param>
public sealed record NhAssistantProposalKindDto(
    string ToolId,
    string DisplayName,
    NhAssistantProposalKindNumbersDto Numbers,
    IReadOnlyList<NhAssistantRoutineCandidateDto> Agents);

/// <summary>
/// The thresholds the view applied (<see cref="NhAssistantRoutineCandidateOptions"/>), so it can
/// explain them.
/// </summary>
/// <param name="QuietPeriodDays">The quiet period in days before the period's end, which may be fractional.</param>
public sealed record NhAssistantRoutineCandidateThresholdsDto(
    int MinimumDecisions,
    double MinimumApprovalRate,
    double QuietPeriodDays,
    int MaximumStaleOrFailedAfterApproval);

/// <summary>
/// The view per kind of action over all agents, for administrators: per kind the counts, the rejection
/// rate and the decision times, and per agent whether the numbers make the kind a candidate for running
/// without approval. These are suggestions from the numbers only.
/// </summary>
/// <param name="From">Start of the period; proposals are selected by when they were made.</param>
/// <param name="To">End of the period, exclusive; the quiet period counts back from it.</param>
/// <param name="Kinds">Most decisions first.</param>
public sealed record NhAssistantProposalKindsDto(
    DateTimeOffset From,
    DateTimeOffset To,
    NhAssistantRoutineCandidateThresholdsDto Thresholds,
    IReadOnlyList<NhAssistantProposalKindDto> Kinds);

/// <param name="Kind"><c>already-done</c>, <c>changed</c> or <c>not-applicable</c>.</param>
/// <param name="ReasonCode">The application guard's reason code.</param>
/// <param name="AfterApproval">True when the proposal closed right before execution, after its approval.</param>
public sealed record NhAssistantInvalidationCountDto(
    string Kind,
    string ReasonCode,
    bool AfterApproval,
    int Count);

/// <param name="From">Start of the period; proposals are selected by when they were made.</param>
/// <param name="To">End of the period, exclusive.</param>
public sealed record NhAssistantFeedbackSummaryDto(
    string AgentId,
    DateTimeOffset From,
    DateTimeOffset To,
    IReadOnlyList<NhAssistantFeedbackSummaryRowDto> Rows);

/// <param name="ApprovalStatus">The proposal's status when the feedback was given.</param>
/// <param name="Summary">The proposal's summary as the agent recorded it.</param>
/// <param name="Presentation">The application's explanation of the proposal, as approvers read it.</param>
public sealed record NhAssistantFeedbackItemDto(
    Guid Id,
    Guid ApprovalId,
    Guid ProposalId,
    Guid ConversationId,
    Guid? RunId,
    string ScopeKey,
    string SubjectType,
    string SubjectId,
    string? SubjectDisplayName,
    string ToolId,
    int? AgentVersion,
    string ApprovalStatus,
    string Summary,
    NhAssistantApprovalPresentationDto? Presentation,
    string Category,
    string Group,
    string? Text,
    string AuthorActorId,
    bool Bulk,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    /// <summary>
    /// The name of <see cref="AuthorActorId"/> from the member snapshots, or <see langword="null"/>
    /// when no snapshot knows the person.
    /// </summary>
    public string? AuthorDisplayName { get; init; }
}

/// <summary>
/// One agent on a subject: its thread when it worked on the subject, and whether the caller may
/// start it.
/// </summary>
/// <param name="Thread">The agent's thread about the subject, or <see langword="null"/> before it worked on it.</param>
public sealed record NhAssistantSubjectAgentDto(
    string AgentId,
    NhAssistantThreadDto? Thread,
    bool CanStart)
{
    /// <summary>
    /// The agent's name: a translation key for an agent in code, the text itself for an agent created
    /// in the administration, as <see cref="NhAssistantObjectAgentDto.DisplayNameKey"/>. Screens show
    /// it also for an agent kept out of the chat, which the status does not list.
    /// </summary>
    public string? DisplayNameKey { get; init; }

    /// <summary>
    /// For administrators, the agent's shadow thread about the subject, where its work goes while
    /// the agent or one of its skills works in shadow; <see langword="null"/> otherwise. A shadow
    /// variant's own threads are in <see cref="Thread"/>.
    /// </summary>
    public NhAssistantThreadDto? ShadowThread { get; init; }
}

/// <summary>
/// A proposal on a subject with the caller's live decision right. Only a pending proposal can be
/// decided; for every other status <paramref name="CanDecide"/> is <see langword="false"/> and
/// <paramref name="ReasonCode"/> is <see langword="null"/>.
/// </summary>
/// <param name="ReasonCode">Why the caller may not decide, such as <c>assistant-four-eyes-required</c>.</param>
public sealed record NhAssistantSubjectProposalDto(
    NhAssistantProposalDto Proposal,
    bool CanDecide,
    string? ReasonCode);

/// <summary>
/// The proposals to read with <c>POST approvals/lookup</c>.
/// </summary>
/// <param name="ApprovalIds">Between 1 and <see cref="MaxApprovalIds"/> proposal ids; duplicates count once.</param>
public sealed record NhAssistantProposalLookupRequest(IReadOnlyList<Guid>? ApprovalIds)
{
    /// <summary>
    /// The most proposals one lookup reads. Every subject in a lookup costs a live call to its
    /// access resolver.
    /// </summary>
    public const int MaxApprovalIds = 100;
}

/// <summary>
/// The proposals of a lookup that the caller may see, in the order of the request. Ids the caller
/// may not see, or that do not exist, are left out.
/// </summary>
public sealed record NhAssistantProposalLookupDto(IReadOnlyList<NhAssistantSubjectProposalDto> Items);

/// <summary>
/// All agent work on one subject as the caller may see it: the agents with a thread on it and
/// their open proposals, oldest expiry first.
/// </summary>
/// <param name="Role">The caller's live role on the subject: reader, participant or approver.</param>
public sealed record NhAssistantSubjectWorkDto(
    string SubjectType,
    string SubjectId,
    string? SubjectDisplayName,
    string Role,
    IReadOnlyList<NhAssistantSubjectAgentDto> Agents,
    IReadOnlyList<NhAssistantSubjectProposalDto> OpenProposals)
{
    /// <summary>
    /// The name of the subject type in the caller's language, when the application named the type;
    /// <see langword="null"/> otherwise.
    /// </summary>
    public string? SubjectTypeName { get; init; }

    /// <summary>
    /// Where the application shows the subject; <see langword="null"/> without a link template.
    /// </summary>
    public string? SubjectLink { get; init; }
}

/// <summary>
/// The agents that work on one subject and that the caller may use, as an object's page shows them
/// (<c>GET subjects/{type}/{id}/agents</c>): for each its latest run, its open proposals and whether
/// the caller may run it now. The subject may be an object or the whole application.
/// </summary>
/// <param name="Role">The caller's live role on the subject: reader, participant or approver.</param>
/// <param name="Agents">The agents ordered by id.</param>
public sealed record NhAssistantObjectAgentsDto(
    string SubjectType,
    string SubjectId,
    string? SubjectDisplayName,
    string Role,
    IReadOnlyList<NhAssistantObjectAgentDto> Agents)
{
    /// <summary>
    /// The name of the subject type in the caller's language, when the application named the type;
    /// <see langword="null"/> otherwise.
    /// </summary>
    public string? SubjectTypeName { get; init; }

    /// <summary>
    /// Where the application shows the subject; <see langword="null"/> without a link template.
    /// </summary>
    public string? SubjectLink { get; init; }
}

/// <summary>
/// One agent that works on the subject.
/// </summary>
/// <param name="DisplayNameKey">The agent's name: a translation key for an agent in code, the text itself for one created in the administration, as in the agent picker.</param>
/// <param name="DescriptionKey">The agent's description, in the same way.</param>
/// <param name="CanStart">Whether the caller may run the agent on the subject now (<c>POST threads/start</c>).</param>
/// <param name="ConversationId">The agent's thread about the subject that people open, or <see langword="null"/> before it worked on it.</param>
/// <param name="LatestRun">The agent's newest run on the subject, or <see langword="null"/> before its first.</param>
/// <param name="OpenProposals">The agent's proposals on the subject that wait for a decision.</param>
public sealed record NhAssistantObjectAgentDto(
    string AgentId,
    string DisplayNameKey,
    string DescriptionKey,
    bool CanStart,
    Guid? ConversationId,
    NhAssistantLatestRunDto? LatestRun,
    int OpenProposals);

/// <summary>
/// The newest run of an agent on a subject, with the beginning of its result.
/// </summary>
/// <param name="At">When the run ended, or started, or was queued.</param>
/// <param name="Result">The first 300 characters of the run's stored answer (<c>GET runs/{id}</c> returns all of it), model output to show as untrusted text; for a run without one, such as a run that ended before runs kept their answer, the summary it ended with.</param>
/// <param name="ResultTruncated">The result is longer than <paramref name="Result"/>.</param>
/// <param name="Shadow">The run worked in the agent's shadow thread, which only administrators see.</param>
public sealed record NhAssistantLatestRunDto(
    Guid RunId,
    Guid ConversationId,
    string TriggerId,
    string Status,
    string? FailureCode,
    DateTimeOffset At,
    string? Result,
    bool ResultTruncated,
    bool Shadow);

/// <summary>
/// One run in a run history (<c>GET runs</c> for people, <c>GET admin/agents/{id}/runs</c> for
/// administrators): the agent, the subject it worked on, its trigger, status, usage and times, and the
/// beginning of its result.
/// </summary>
/// <param name="Kind">How the run worked: <c>model</c>, <c>rule</c> or <c>rule-then-model</c>.</param>
/// <param name="Skill">The skill the run worked in; <see langword="null"/> for the agent's own tools.</param>
/// <param name="Result">The first 300 characters of the run's answer, model output to show as untrusted text; for a run without a stored answer, the summary it ended with. <c>GET runs/{id}</c> returns the whole answer.</param>
/// <param name="ResultTruncated">The result is longer than <paramref name="Result"/>.</param>
/// <param name="Shadow">The run worked in the agent's shadow thread: nothing it proposed executes, and only administrators see it.</param>
public sealed record NhAssistantRunHistoryDto(
    Guid Id,
    Guid ConversationId,
    string AgentId,
    string SubjectType,
    string SubjectId,
    string? SubjectDisplayName,
    string TriggerId,
    string Status,
    string? FailureClass,
    string? FailureCode,
    string Kind,
    string? Skill,
    string? InitiatorActorId,
    int ToolCalls,
    int ModelCalls,
    long InputTokens,
    long OutputTokens,
    int ProposalCount,
    string? Result,
    bool ResultTruncated,
    bool Shadow,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? EndedAt)
{
    /// <summary>
    /// The agent's name: a translation key for an agent in code, the text itself for one created in
    /// the administration, as in the agent picker; <see langword="null"/> for an agent that no longer
    /// exists.
    /// </summary>
    public string? AgentDisplayNameKey { get; init; }

    /// <summary>
    /// The name of the subject type in the caller's language, when the application named the type;
    /// <see langword="null"/> otherwise.
    /// </summary>
    public string? SubjectTypeName { get; init; }

    /// <summary>
    /// Where the application shows the subject; <see langword="null"/> without a link template.
    /// </summary>
    public string? SubjectLink { get; init; }

    /// <summary>
    /// The personal MCP servers the run left out because a person's consent to background use or
    /// connection was missing, or because the run acted for someone other than the person who asked.
    /// </summary>
    public IReadOnlyList<NhAssistantRunMcpSkipDto> McpConnectionSkips { get; init; } = [];
}

/// <summary>
/// A personal MCP server a run left out, as the run recorded it, and why:
/// <c>assistant-mcp-consent-required</c>, <c>assistant-mcp-connection-required</c>,
/// <c>assistant-mcp-reauthorization-required</c> or <c>assistant-mcp-initiator-only</c>.
/// </summary>
public sealed record NhAssistantRunMcpSkipDto(string ServerId, string ServerDisplayName, string Code);

/// <summary>
/// A page of a run history, newest first.
/// </summary>
/// <param name="Total">The number of runs that match the filter and that the caller may see.</param>
public sealed record NhAssistantRunHistoryListDto(
    IReadOnlyList<NhAssistantRunHistoryDto> Items,
    int Total)
{
    /// <summary>
    /// The history of <c>GET runs</c> considered only the agent threads with the most recent matching
    /// runs: older threads were left out. Narrow the filter, for example to one object or a period, to
    /// reach them. Always <see langword="false"/> in an agent's runs view for administrators.
    /// </summary>
    public bool Limited { get; init; }
}

/// <summary>
/// One run with its whole result, the proposals it made and the files it saved
/// (<c>GET runs/{id}</c>).
/// </summary>
/// <param name="Run">The run as a history lists it.</param>
/// <param name="Result">The run's whole answer as Markdown, at most 20,000 characters: model output, untrusted text that clients render only with a safe Markdown renderer and never as HTML; <see langword="null"/> while the run has none.</param>
/// <param name="ResultTruncated">The answer was longer than 20,000 characters and <paramref name="Result"/> is its beginning.</param>
/// <param name="Summary">The bounded summary the run ended with, which the agent's next runs start from.</param>
/// <param name="Proposals">The run's proposals the caller may see, oldest first: those in its own thread and those it placed at other objects the caller may read.</param>
/// <param name="HiddenProposals">The proposals the run placed at objects the caller may not read.</param>
/// <param name="Artifacts">The files the run saved, newest first; those of the agent's own grant that the caller may not read are marked restricted.</param>
/// <param name="CanOpenConversation">Whether the caller may open the run's thread conversation.</param>
public sealed record NhAssistantRunResultDto(
    NhAssistantRunHistoryDto Run,
    string? Result,
    bool ResultTruncated,
    string? Summary,
    IReadOnlyList<NhAssistantProposalDto> Proposals,
    int HiddenProposals,
    IReadOnlyList<NhAssistantArtifactDto> Artifacts,
    bool CanOpenConversation)
{
    /// <summary>
    /// The plan the run's agent kept of its work with <c>update_plan</c> (<c>run.KeepPlan()</c>), as it
    /// stood after the run's last update: the agent's own statement, plain text to show as the agent's.
    /// <see langword="null"/> for a run whose agent kept none.
    /// </summary>
    public NhAssistantPlanDto? Plan { get; init; }

    /// <summary>
    /// The typed result the run ended with in a skill with a result schema (AO-11): a JSON object that fits
    /// the schema, model or rule output that clients show as data, never as HTML; <see langword="null"/>
    /// without one.
    /// </summary>
    public string? ResultJson { get; init; }

    /// <summary>
    /// Why the typed result did not fit the result schema of the skill the run ended in (AO-16): the place in the
    /// schema first and what fits there, content-free, at most 512 characters; <see langword="null"/> unless the
    /// run failed with <c>assistant-run-result-invalid</c> or <c>assistant-run-result-missing</c>.
    /// </summary>
    public string? ResultProblem { get; init; }
}

/// <summary>
/// The subjects of one type a search found that the caller may see, in the order the application's
/// search returned them.
/// </summary>
public sealed record NhAssistantSubjectSearchDto(
    string SubjectType,
    IReadOnlyList<NhAssistantSubjectSearchResultDto> Items);

/// <summary>
/// One subject a search found.
/// </summary>
/// <param name="DisplayName">The name <c>DescribeAsync</c> would give; show <paramref name="Id"/> without one.</param>
/// <param name="ScopeKey">The subject's isolation key: <c>tenant:…</c>, <c>division:…</c> or <c>global</c>.</param>
/// <param name="DivisionId">The subject's division, when it has one.</param>
public sealed record NhAssistantSubjectSearchResultDto(
    string Type,
    string Id,
    string? DisplayName,
    string ScopeKey,
    Guid? DivisionId)
{
    /// <summary>
    /// Where the application shows the subject; <see langword="null"/> without a link template.
    /// </summary>
    public string? Link { get; init; }
}

/// <param name="SubjectIds">At most 200 subjects of the route's subject type.</param>
public sealed record NhAssistantSubjectSummaryRequest(IReadOnlyList<string>? SubjectIds);

/// <summary>
/// The agent work on one subject for a list view.
/// </summary>
/// <param name="OpenProposals">Proposals that wait for a decision on the subject.</param>
/// <param name="ProposalsToDecide">The open proposals the caller may decide, counted like the approval inbox; each decision is checked again.</param>
/// <param name="RunActive">An agent works on the subject now.</param>
public sealed record NhAssistantSubjectSummaryDto(
    string SubjectId,
    int OpenProposals,
    int ProposalsToDecide,
    bool RunActive);

/// <param name="Items">One entry per requested subject, in request order; subjects without visible work count zero.</param>
public sealed record NhAssistantSubjectSummaryListDto(
    string SubjectType,
    IReadOnlyList<NhAssistantSubjectSummaryDto> Items);

/// <param name="AgentId">The agent whose conversation about the subject opens.</param>
public sealed record NhAssistantOpenThreadRequest(
    string? AgentId,
    string? SubjectType,
    string? SubjectId);

public sealed record NhAssistantFeedbackListDto(
    IReadOnlyList<NhAssistantFeedbackItemDto> Items,
    int Total);

/// <summary>
/// One line of the JSON Lines export: the feedback, the proposal as approvers read it and the tool
/// input the agent proposed, with the versions it came from. It holds subject data; treat the file
/// like the subjects themselves.
/// </summary>
/// <param name="Arguments">The tool input of the proposal.</param>
public sealed record NhAssistantFeedbackExportRecord(
    NhAssistantFeedbackItemDto Feedback,
    string ToolContractHash,
    string? PromptHash,
    JsonElement Arguments);

/// <summary>
/// One consultation of the thread's agent: who asked through which assistant, how it ended and what
/// it cost. Question and answer stay in the asking conversation.
/// </summary>
/// <param name="AskerDisplayName">The asker's name from the subject's member snapshot, when known.</param>
/// <param name="AskingAgentId">The assistant of this application whose turn consulted, or <see langword="null"/> for a
/// direct call, also one from a reviewed MCP caller of another application that sent its consultation chain.</param>
/// <param name="Depth">How deep the consultation nests: 1 for one that no consultation asked for; for a reviewed MCP
/// caller that sent its chain, one more than that chain's depth.</param>
/// <param name="Status"><c>running</c>, <c>completed</c> or <c>failed</c>.</param>
public sealed record NhAssistantConsultationDto(
    Guid Id,
    string AskerActorId,
    string? AskerDisplayName,
    string? AskingAgentId,
    int Depth,
    string Status,
    string? FailureCode,
    int ToolCalls,
    long InputTokens,
    long OutputTokens,
    int ProposalCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset? EndedAt)
{
    /// <summary>
    /// The proposals the consultation left per route: <c>asker-decides</c>, <c>subject-asker-rights</c>
    /// and <c>subject-agent-rights</c>; routes without proposals are left out.
    /// </summary>
    public IReadOnlyDictionary<string, int> ProposalsByRoute { get; init; } = new Dictionary<string, int>();
}

public sealed record NhAssistantConsultationListDto(
    IReadOnlyList<NhAssistantConsultationDto> Items,
    int Total);

/// <summary>
/// One page of the approval inbox and how many proposals it has in total.
/// </summary>
public sealed record NhAssistantInboxDto(
    IReadOnlyList<NhAssistantProposalDto> Items,
    int Total)
{
    /// <summary>
    /// The status the inbox lists, one of <see cref="NhAssistantInboxStatuses"/>: <c>pending</c>
    /// unless the request asked for <c>awaiting-application</c> or <c>execution-unknown</c>.
    /// </summary>
    public string Status { get; init; } = NhAssistantInboxStatuses.Pending;

    /// <summary>
    /// The scope whose visits mark what is new: <c>global</c>, or <c>division:{id}</c> for an inbox
    /// filtered on a division.
    /// </summary>
    public string ScopeKey { get; init; } = "global";

    /// <summary>
    /// When the caller last looked at the inbox in this scope (<c>POST approvals/inbox/visit</c>),
    /// before this read; <see langword="null"/> before the first visit.
    /// </summary>
    public DateTimeOffset? LastVisitedAt { get; init; }

    /// <summary>
    /// The proposals on this page that were made after <see cref="LastVisitedAt"/>; before the first
    /// visit every proposal on the page.
    /// </summary>
    public IReadOnlyList<Guid> NewApprovalIds { get; init; } = [];

    /// <summary>
    /// With <c>grouped=true</c>, the groups on this page in order, each with its subjects. The items
    /// are contiguous per group and subject: the first <see cref="NhAssistantInboxGroupDto.Count"/>
    /// items belong to the first group, and so on. <see langword="null"/> for the flat inbox.
    /// </summary>
    public IReadOnlyList<NhAssistantInboxGroupDto>? Groups { get; init; }
}

/// <summary>
/// One group on a page of the grouped inbox: the parent its proposals recorded, or the subject of
/// proposals without a parent, which holds that subject's own proposals and those of its children.
/// </summary>
/// <param name="SubjectType">The group's subject type, such as <c>project</c>.</param>
/// <param name="SubjectId">The group's subject id.</param>
/// <param name="DisplayName">The group's name: its subject's own name, or the name its proposals recorded for the parent.</param>
/// <param name="Count">How many of the page's items belong to the group.</param>
/// <param name="Total">How many proposals of the inbox, with its filters, belong to the group.</param>
/// <param name="ContinuesFromPreviousPage">The group started on the page before.</param>
/// <param name="ContinuesOnNextPage">The group goes on on the page after.</param>
/// <param name="Subjects">The subjects of the group on this page, in order, the group's own subject first.</param>
public sealed record NhAssistantInboxGroupDto(
    string SubjectType,
    string SubjectId,
    string? DisplayName,
    int Count,
    int Total,
    bool ContinuesFromPreviousPage,
    bool ContinuesOnNextPage,
    IReadOnlyList<NhAssistantInboxSubjectGroupDto> Subjects)
{
    /// <summary>
    /// The name of the group's subject type in the caller's language, when the application named it.
    /// </summary>
    public string? SubjectTypeName { get; init; }

    /// <summary>
    /// Where the application shows the group's subject; <see langword="null"/> without a link template.
    /// </summary>
    public string? SubjectLink { get; init; }
}

/// <summary>
/// One subject within a group on a page of the grouped inbox. Its name and link are those of its items.
/// </summary>
/// <param name="Count">How many of the page's items belong to the subject in this group.</param>
/// <param name="Total">How many proposals of the inbox belong to the subject in this group.</param>
public sealed record NhAssistantInboxSubjectGroupDto(
    string SubjectType,
    string SubjectId,
    int Count,
    int Total,
    bool ContinuesFromPreviousPage,
    bool ContinuesOnNextPage);

/// <summary>
/// What the approval inbox lists with a filter, counted (<c>GET approvals/inbox/summary</c>): with the
/// inbox's filter and visibility, so every count is what the inbox lists, never what the caller may
/// decide. Deciding still checks each proposal on its own: four-eyes, the approver rules and the
/// tool's approve policy apply only then.
/// </summary>
/// <param name="Total">How many proposals the inbox lists with the filter.</param>
/// <param name="ExpiringSoon">How many of them expire before <see cref="ExpiringBefore"/>, 24 hours from now on the application's clock.</param>
/// <param name="Agents">Per agent how many it lists, the most first.</param>
/// <param name="Tools">Per kind of action how many it lists, the most first, named as its cards name it.</param>
/// <param name="SubjectTypes">Per subject type how many it lists and on how many subjects, the most first.</param>
public sealed record NhAssistantInboxSummaryDto(
    int Total,
    int ExpiringSoon,
    IReadOnlyList<NhAssistantInboxAgentCountDto> Agents,
    IReadOnlyList<NhAssistantInboxToolCountDto> Tools,
    IReadOnlyList<NhAssistantInboxSubjectTypeCountDto> SubjectTypes)
{
    /// <summary>
    /// The status the summary counts, one of <see cref="NhAssistantInboxStatuses"/>.
    /// </summary>
    public string Status { get; init; } = NhAssistantInboxStatuses.Pending;

    /// <summary>
    /// Until when a proposal counts in <see cref="ExpiringSoon"/>: 24 hours after the summary was made.
    /// </summary>
    public DateTimeOffset ExpiringBefore { get; init; }
}

/// <summary>
/// How many proposals of one agent an inbox summary lists.
/// </summary>
public sealed record NhAssistantInboxAgentCountDto(string AgentId, int Count);

/// <summary>
/// How many proposals of one kind of action an inbox summary or a bulk decision's overview lists.
/// </summary>
/// <param name="ToolId">The kind of action: the tool the proposals would run, the value of <c>toolId</c>.</param>
/// <param name="DisplayName">The name the cards show, in the caller's language: the tool's name from the
/// presentation its newest proposal stored, or the tool id when no presenter named it, as for a
/// confidential tool.</param>
/// <param name="Count">How many proposals of the kind it lists.</param>
public sealed record NhAssistantInboxToolCountDto(string ToolId, string DisplayName, int Count);

/// <summary>
/// How many proposals on subjects of one type an inbox summary or a bulk decision's overview lists.
/// </summary>
/// <param name="SubjectTypeName">The type's name in the caller's language, when the application named it.</param>
/// <param name="Count">How many proposals on subjects of the type it lists.</param>
/// <param name="Subjects">On how many distinct subjects of the type.</param>
public sealed record NhAssistantInboxSubjectTypeCountDto(
    string SubjectType,
    string? SubjectTypeName,
    int Count,
    int Subjects);

/// <summary>
/// A recorded visit of the approval inbox in one scope (<c>POST approvals/inbox/visit</c>).
/// </summary>
/// <param name="ScopeKey"><c>global</c>, or <c>division:{id}</c> for the inbox of one division.</param>
/// <param name="VisitedAt">When the visit was recorded.</param>
public sealed record NhAssistantInboxVisitDto(string ScopeKey, DateTimeOffset VisitedAt);

/// <param name="Decision"><c>approve</c> or <c>reject</c>.</param>
public sealed record NhAssistantProposalDecisionRequest(
    string? Decision,
    string? ExpectedProposalHash,
    string? Reason);

/// <summary>
/// An administrator's withdrawal of a proposal (<c>POST admin/approvals/{approvalId}/withdrawal</c>).
/// </summary>
/// <param name="Reason">Why the proposal is withdrawn, 1 to 500 characters; stored with the proposal and
/// left out of the audit.</param>
public sealed record NhAssistantProposalWithdrawalRequest(string? Reason);

public sealed record NhAssistantBulkDecisionRequest(
    IReadOnlyList<Guid>? ApprovalIds,
    string? Decision,
    string? Reason)
{
    /// <summary>
    /// The proposal hash the person saw, per approval id; a proposal whose hash differs now is refused
    /// with <c>assistant-proposal-hash-mismatch</c>. A proposal without one is decided as it is.
    /// </summary>
    public IReadOnlyDictionary<Guid, string>? ExpectedProposalHashes { get; init; }
}

public sealed record NhAssistantDecisionOutcomeDto(
    Guid ApprovalId,
    bool Succeeded,
    string? Code,
    string? Status);

public sealed record NhAssistantBulkDecisionDto(IReadOnlyList<NhAssistantDecisionOutcomeDto> Results);

/// <summary>
/// The filter whose pending proposals a bulk decision's overview puts in its set
/// (<c>POST approvals/bulk-decisions/overview</c>): the inbox's filter, without paging or grouping.
/// </summary>
/// <param name="ToolIds">The kinds of action, as <c>toolId</c> of the inbox; empty for every kind.</param>
/// <param name="ExpiresBefore">Only proposals whose decision deadline is before this time.</param>
/// <param name="Sort">The order the set takes its first proposals in, as the inbox's <c>sort</c>.</param>
public sealed record NhAssistantBulkDecisionOverviewRequest(
    string? SubjectType,
    string? AgentId,
    Guid? DivisionId,
    Guid? RunId,
    IReadOnlyList<string>? ToolIds,
    DateTimeOffset? ExpiresBefore,
    string? Sort);

/// <summary>
/// What a bulk decision of a filter would decide: the set of pending proposals the caller's inbox lists
/// with the filter, at most <see cref="Limit"/>, counted per kind of action and per subject type, with the
/// token that decides exactly that set. Proposals of tools that are decided one by one stay out of the set
/// (<see cref="Individual"/>). Deciding still checks each proposal on its own.
/// </summary>
/// <param name="Token">Decides the set with <c>POST approvals/bulk-decisions</c> until <see cref="ExpiresAt"/>,
/// only for the caller in the caller's tenant; <see langword="null"/> for an empty set.</param>
/// <param name="ExpiresAt">Until when the set may be decided, on the application's clock.</param>
/// <param name="Count">How many proposals the set holds.</param>
/// <param name="Subjects">On how many distinct subjects.</param>
/// <param name="Listed">How many proposals the inbox lists with the filter, those decided one by one included.</param>
/// <param name="Remaining">How many it lists beyond the set's bound, for a next round.</param>
/// <param name="Limit">The most proposals one set holds.</param>
/// <param name="Kinds">Per kind of action and subject type how many and on how many subjects, the most first,
/// for a confirmation such as "212 times Add office task, on 38 projects".</param>
/// <param name="Tools">Per kind of action how many, the most first.</param>
/// <param name="SubjectTypes">Per subject type how many and on how many subjects, the most first.</param>
/// <param name="Individual">The proposals the filter lists that the set leaves out because their tool is
/// decided one by one.</param>
public sealed record NhAssistantBulkDecisionOverviewDto(
    string? Token,
    DateTimeOffset? ExpiresAt,
    int Count,
    int Subjects,
    int Listed,
    int Remaining,
    int Limit,
    IReadOnlyList<NhAssistantBulkDecisionKindDto> Kinds,
    IReadOnlyList<NhAssistantInboxToolCountDto> Tools,
    IReadOnlyList<NhAssistantInboxSubjectTypeCountDto> SubjectTypes,
    NhAssistantBulkDecisionExclusionDto Individual);

/// <summary>
/// One kind of action on one subject type in a bulk decision's set.
/// </summary>
public sealed record NhAssistantBulkDecisionKindDto(
    string ToolId,
    string ToolDisplayName,
    string SubjectType,
    string? SubjectTypeName,
    int Count,
    int Subjects);

/// <summary>
/// The proposals a bulk decision's set leaves out because their tool requires that each is decided on
/// its own (<c>RequireIndividualDecision</c>), per kind of action.
/// </summary>
public sealed record NhAssistantBulkDecisionExclusionDto(int Count, IReadOnlyList<NhAssistantInboxToolCountDto> Tools);

/// <param name="Token">The token of the overview whose set is decided.</param>
/// <param name="Decision"><c>approve</c> or <c>reject</c>.</param>
/// <param name="Reason">An optional reason of at most 500 characters, recorded with every decision.</param>
public sealed record NhAssistantBulkDecisionSetRequest(
    string? Token,
    string? Decision,
    string? Reason);

/// <summary>
/// The outcome of a bulk decision of a set: per proposal and counted. A repeat of the same token reports
/// the stored outcome again (<see cref="Repeated"/>) and decides nothing.
/// </summary>
/// <param name="Token">The set's token, which the audit records as the batch id of every decision.</param>
/// <param name="Decision"><c>approve</c> or <c>reject</c>: the decision the set was decided with.</param>
/// <param name="Succeeded">How many proposals were decided.</param>
/// <param name="Refused">How many a rule of their own refused: four-eyes, the approver rules, the tool's
/// approve policy, a tool decided one by one, or a proposal the caller no longer sees.</param>
/// <param name="Stale">How many were no longer what the overview showed: changed, decided or closed
/// meanwhile, expired, or closed as no longer applying at the decision.</param>
/// <param name="Repeated">Whether this answers a repeat of a token that was already decided.</param>
/// <param name="Items">Per proposal of the set its outcome, in the set's order.</param>
public sealed record NhAssistantBulkDecisionResultDto(
    string Token,
    string Decision,
    int Succeeded,
    int Refused,
    int Stale,
    bool Repeated,
    IReadOnlyList<NhAssistantBulkDecisionItemDto> Items);

/// <summary>
/// The outcome of one proposal of a bulk decision's set.
/// </summary>
/// <param name="Outcome">One of <see cref="NhAssistantBulkDecisionOutcomes"/>.</param>
/// <param name="Code">The failure code of a refused or stale proposal; <see langword="null"/> when it succeeded.</param>
/// <param name="Status">The proposal's status after its decision; <see langword="null"/> when it was not decided.</param>
public sealed record NhAssistantBulkDecisionItemDto(
    Guid ApprovalId,
    string Outcome,
    string? Code,
    string? Status);

/// <summary>
/// The outcomes of the proposals of a bulk decision (<see cref="NhAssistantBulkDecisionItemDto.Outcome"/>).
/// </summary>
public static class NhAssistantBulkDecisionOutcomes
{
    /// <summary>The proposal was decided.</summary>
    public const string Succeeded = "succeeded";

    /// <summary>A rule of the proposal refused the decision.</summary>
    public const string Refused = "refused";

    /// <summary>The proposal was no longer what the overview showed.</summary>
    public const string Stale = "stale";
}

/// <param name="Action"><c>re-execute</c> runs the proposal again; <c>hand-to-application</c> hands a
/// proposal the application executes (one with <see cref="NhAssistantProposalDto.ExecutionReportDueAt"/>)
/// to the application again; <c>mark-resolved</c> confirms the outcome without running it.</param>
public sealed record NhAssistantResolveExecutionRequest(
    string? Action,
    string? Reason);

[JsonSourceGenerationOptions(
    JsonSerializerDefaults.Web,
    DefaultIgnoreCondition = JsonIgnoreCondition.Never)]
[JsonSerializable(typeof(NhAssistantThreadLookupDto))]
[JsonSerializable(typeof(NhAssistantKillSwitchRequest))]
[JsonSerializable(typeof(NhAssistantThreadMemoryDto))]
[JsonSerializable(typeof(NhAssistantArtifactDto[]))]
[JsonSerializable(typeof(NhAssistantKillSwitchDto))]
[JsonSerializable(typeof(NhAssistantAgentState))]
[JsonSerializable(typeof(NhAssistantAgentStateRequest))]
[JsonSerializable(typeof(NhAssistantSkillState))]
[JsonSerializable(typeof(NhAssistantShadowRequest))]
[JsonSerializable(typeof(NhAssistantWithoutApprovalRequest))]
[JsonSerializable(typeof(NhAssistantWithoutApprovalSwitchDto))]
[JsonSerializable(typeof(NhAssistantWithoutApprovalListDto))]
[JsonSerializable(typeof(NhAssistantWithoutApprovalVersionDto[]))]
[JsonSerializable(typeof(NhAssistantWithoutApprovalReportDto))]
[JsonSerializable(typeof(NhAssistantScheduleReportDto))]
[JsonSerializable(typeof(NhAssistantRunCatalogDto))]
[JsonSerializable(typeof(NhAssistantAccountDto[]))]
[JsonSerializable(typeof(NhAssistantAgentConfigurationDto))]
[JsonSerializable(typeof(NhAssistantDataSkillDto))]
[JsonSerializable(typeof(NhAssistantDataSkillVersionDto[]))]
[JsonSerializable(typeof(NhAssistantDataTriggerDto))]
[JsonSerializable(typeof(NhAssistantDataSkillRequest))]
[JsonSerializable(typeof(NhAssistantInstructionAssetListDto))]
[JsonSerializable(typeof(NhAssistantInstructionAssetTextDto))]
[JsonSerializable(typeof(NhAssistantDataTriggerRequest))]
[JsonSerializable(typeof(NhAssistantWebhookSecretDto))]
[JsonSerializable(typeof(NhAssistantDataConsultationDto))]
[JsonSerializable(typeof(NhAssistantDataConsultationRequest))]
[JsonSerializable(typeof(NhAssistantAgentMetadataDto))]
[JsonSerializable(typeof(NhAssistantAgentMetadataDto[]))]
[JsonSerializable(typeof(NhAssistantAgentMetadataRequest))]
[JsonSerializable(typeof(NhAssistantAgentRunSettingsDto))]
[JsonSerializable(typeof(NhAssistantAgentRunSettingsRequest))]
[JsonSerializable(typeof(NhAssistantSkillCandidateRequest))]
[JsonSerializable(typeof(NhAssistantSkillComparisonDto))]
[JsonSerializable(typeof(NhAssistantDataTriggerVersionDto[]))]
[JsonSerializable(typeof(NhAssistantTriggerComparisonDto))]
[JsonSerializable(typeof(NhAssistantConsultationStateRequest))]
[JsonSerializable(typeof(NhAssistantServiceAccountRequest))]
[JsonSerializable(typeof(NhAssistantConsultationRoutesRequest))]
[JsonSerializable(typeof(NhAssistantStartAgentRequest))]
[JsonSerializable(typeof(NhAssistantTriggerReceiptDto))]
[JsonSerializable(typeof(NhAssistantRunDto))]
[JsonSerializable(typeof(NhAssistantRunListDto))]
[JsonSerializable(typeof(NhAssistantRetryRunRequest))]
[JsonSerializable(typeof(NhAssistantProposalDto))]
[JsonSerializable(typeof(NhAssistantProposalDto[]))]
[JsonSerializable(typeof(NhAssistantInboxDto))]
[JsonSerializable(typeof(NhAssistantInboxVisitDto))]
[JsonSerializable(typeof(NhAssistantInboxSummaryDto))]
[JsonSerializable(typeof(NhAssistantProposalDecisionRequest))]
[JsonSerializable(typeof(NhAssistantProposalWithdrawalRequest))]
[JsonSerializable(typeof(NhAssistantBulkDecisionRequest))]
[JsonSerializable(typeof(NhAssistantBulkDecisionDto))]
[JsonSerializable(typeof(NhAssistantBulkDecisionOverviewRequest))]
[JsonSerializable(typeof(NhAssistantBulkDecisionOverviewDto))]
[JsonSerializable(typeof(NhAssistantBulkDecisionSetRequest))]
[JsonSerializable(typeof(NhAssistantBulkDecisionResultDto))]
[JsonSerializable(typeof(NhAssistantBulkDecisionItemDto[]))]
[JsonSerializable(typeof(NhAssistantResolveExecutionRequest))]
[JsonSerializable(typeof(NhAssistantConsultationListDto))]
[JsonSerializable(typeof(NhAssistantProposalFeedbackRequest))]
[JsonSerializable(typeof(NhAssistantBulkProposalFeedbackRequest))]
[JsonSerializable(typeof(NhAssistantProposalFeedbackDto))]
[JsonSerializable(typeof(NhAssistantBulkProposalFeedbackDto))]
[JsonSerializable(typeof(NhAssistantFeedbackSummaryDto))]
[JsonSerializable(typeof(NhAssistantProposalKindsDto))]
[JsonSerializable(typeof(NhAssistantFeedbackListDto))]
[JsonSerializable(typeof(NhAssistantFeedbackExportRecord))]
[JsonSerializable(typeof(NhAssistantEvaluationDto))]
[JsonSerializable(typeof(NhAssistantEvaluationExportRecord))]
[JsonSerializable(typeof(NhAssistantReplayRequest))]
[JsonSerializable(typeof(NhAssistantReplayDto))]
[JsonSerializable(typeof(NhAssistantReplayListDto))]
[JsonSerializable(typeof(NhAssistantSubjectWorkDto))]
[JsonSerializable(typeof(NhAssistantObjectAgentsDto))]
[JsonSerializable(typeof(NhAssistantRunHistoryListDto))]
[JsonSerializable(typeof(NhAssistantRunResultDto))]
[JsonSerializable(typeof(NhAssistantSubjectProposalDto))]
[JsonSerializable(typeof(NhAssistantProposalLookupRequest))]
[JsonSerializable(typeof(NhAssistantProposalLookupDto))]
[JsonSerializable(typeof(NhAssistantSubjectSummaryRequest))]
[JsonSerializable(typeof(NhAssistantSubjectSummaryListDto))]
[JsonSerializable(typeof(NhAssistantOpenThreadRequest))]
[JsonSerializable(typeof(NhAssistantSubjectSearchDto))]
[JsonSerializable(typeof(string[]))]
public sealed partial class NhAssistantAgentRunJsonSerializerContext : JsonSerializerContext;

internal static class NhAssistantAgentRunDtoMapper
{
    public static NhAssistantRunDto ToDto(AssistantRun run)
    {
        return new NhAssistantRunDto(
            run.Id,
            run.ConversationId,
            run.TriggerId,
            run.Status,
            run.FailureClass,
            run.FailureCode,
            run.InitiatorActorId,
            run.AccountableOwnerId,
            run.Attempt,
            run.AgentVersion,
            run.ToolCalls,
            run.InputTokens,
            run.OutputTokens,
            run.ProposalCount,
            run.Summary,
            run.Shadow,
            run.CreatedAt,
            run.StartedAt,
            run.EndedAt,
            run.BackgroundOperationId)
        {
            Kind = run.Kind,
            Skill = run.SkillId,
            SkillChosenBy = run.SkillChosenBy,
            SkillVersion = run.SkillVersion,
            SkillCandidate = run.SkillCandidate,
            TriggerVersion = run.TriggerVersion,
            TriggerCandidate = run.TriggerCandidate,
            RequestedByAgentId = run.RequestedByAgentId,
            HandOffDepth = run.HandOffDepth
        };
    }

    public static NhAssistantProposalDto ToDto(AssistantApproval approval, AssistantThread thread)
    {
        return new NhAssistantProposalDto(
            approval.Id,
            approval.ProposalId,
            approval.ProposalHash,
            approval.ConversationId,
            approval.RunId,
            thread.AgentId,
            thread.SubjectType,
            thread.SubjectId,
            thread.SubjectDisplayName,
            approval.ToolId,
            approval.Summary,
            NhAssistantApprovalPresentationDto.From(
                NhAssistantToolPresentationResolver.Pick(
                    approval.PresentationJson,
                    approval.PresentationsJson,
                    System.Globalization.CultureInfo.CurrentUICulture)),
            approval.ArgumentsPreview,
            ReadTargets(approval.TargetsJson),
            approval.Status,
            approval.Mode,
            approval.PolicyId,
            NhAssistantGrantSources.Name(approval.GrantSource),
            approval.CreatedAt,
            approval.ExpiresAt,
            approval.InitiatorActorId,
            approval.DecidedByActorId,
            approval.DecidedAt,
            approval.ExecutionResultCode,
            approval.ExecutedAt)
        {
            ExecutionReportDueAt = approval.ExecutionReportDueAt,
            ConsultationId = approval.ConsultationId,
            ConsultationRoute = NhAssistantConsultationRoutes.Of(approval.ConsultationId, approval.Mode, approval.GrantSource),
            StaleKind = NhAssistantConversationReader.StaleKindOf(approval),
            StaleExplanation = NhAssistantStaleExplanations.Pick(
                approval.StaleExplanationsJson,
                System.Globalization.CultureInfo.CurrentUICulture),
            StaleByActorId = approval.StaleByActorId,
            SupersededByApprovalId = approval.SupersededByApprovalId,
            Rationale = NhAssistantStaleExplanations.Pick(
                approval.RationalesJson,
                System.Globalization.CultureInfo.CurrentUICulture),
            // The run's subject follows in CompleteAsync.
            PlacedBy = approval.PlacedFromConversationId is { } origin
                ? new NhAssistantProposalOriginDto(origin, approval.RunId, null)
                : null,
            // The type's name and link follow in CompleteAsync.
            Parent = approval is { ParentSubjectType: { } parentType, ParentSubjectId: { } parentId }
                ? new NhAssistantProposalParentDto(parentType, parentId, approval.ParentDisplayName)
                : null
        };
    }

    /// <summary>
    /// Adds what a proposal row does not carry: the objects each proposal changes, the names of who
    /// decided it and who made it stale, from the member snapshot, and the name and link of its
    /// subject's type.
    /// </summary>
    public static async Task<IReadOnlyList<NhAssistantProposalDto>> CompleteAsync(
        IReadOnlyList<NhAssistantProposalDto> proposals,
        NhAssistantRunStore runs,
        NhAssistantSubjectAccessService subjects,
        CancellationToken cancellationToken)
    {
        if (proposals.Count == 0)
        {
            return proposals;
        }

        var keys = await runs.GetApprovalKeysAsync(proposals.Select(proposal => proposal.ApprovalId).ToArray(), cancellationToken);
        var names = await runs.GetDisplayNamesAsync(
            proposals.SelectMany(proposal => new[] { proposal.DecidedByActorId, proposal.StaleByActorId }),
            cancellationToken);
        var origins = await runs.FindThreadsByConversationsAsync(
            proposals
                .Where(proposal => proposal.PlacedBy is not null)
                .Select(proposal => proposal.PlacedBy!.ConversationId)
                .ToArray(),
            cancellationToken);
        return proposals
            .Select(proposal =>
            {
                var (typeName, link) = SubjectOf(subjects, proposal.SubjectType, proposal.SubjectId);
                return proposal with
                {
                    Objects = keys[proposal.ApprovalId].Select(key => new NhAssistantProposalObjectDto(key.Type, key.Id)).ToArray(),
                    DecidedByDisplayName = proposal.DecidedByDisplayName
                        ?? (proposal.DecidedByActorId is { } decidedBy ? names.GetValueOrDefault(decidedBy) : null),
                    StaleByDisplayName = proposal.StaleByActorId is { } staleBy ? names.GetValueOrDefault(staleBy) : null,
                    SubjectDisplayName = DisplayNameOf(subjects, proposal.SubjectType, proposal.SubjectId, proposal.SubjectDisplayName),
                    SubjectTypeName = typeName,
                    SubjectLink = link,
                    PlacedBy = proposal.PlacedBy is { } placedBy ? OriginOf(subjects, placedBy, origins) : null,
                    Parent = proposal.Parent is { } parent ? ParentOf(subjects, parent) : null
                };
            })
            .ToArray();
    }

    /// <summary>
    /// The parent of a proposal's subject with the name of its type and its link, when the application
    /// registered the type.
    /// </summary>
    private static NhAssistantProposalParentDto ParentOf(
        NhAssistantSubjectAccessService subjects,
        NhAssistantProposalParentDto parent)
    {
        var (typeName, link) = SubjectOf(subjects, parent.SubjectType, parent.SubjectId);
        return parent with
        {
            DisplayName = DisplayNameOf(subjects, parent.SubjectType, parent.SubjectId, parent.DisplayName),
            SubjectTypeName = typeName,
            SubjectLink = link
        };
    }

    /// <summary>
    /// The subject of the run that placed a proposal: named for the whole application, only by its kind
    /// for another object, whose name a reader of this one may not read. A removed thread names nothing.
    /// </summary>
    private static NhAssistantProposalOriginDto OriginOf(
        NhAssistantSubjectAccessService subjects,
        NhAssistantProposalOriginDto placedBy,
        IReadOnlyDictionary<Guid, AssistantThread> origins)
    {
        if (!origins.TryGetValue(placedBy.ConversationId, out var origin))
        {
            return placedBy;
        }

        var (typeName, _) = SubjectOf(subjects, origin.SubjectType, origin.SubjectId);
        var system = string.Equals(origin.SubjectType, NhAiSubjectRef.SystemType, StringComparison.Ordinal);
        return placedBy with
        {
            SubjectType = origin.SubjectType,
            SubjectId = system ? origin.SubjectId : null,
            SubjectDisplayName = system
                ? DisplayNameOf(subjects, origin.SubjectType, origin.SubjectId, origin.SubjectDisplayName)
                : null,
            SubjectTypeName = typeName
        };
    }

    /// <summary>
    /// The name of the subject's type in the request's language, when the application named the type,
    /// and the link to the subject, when the type has a link template.
    /// </summary>
    public static (string? TypeName, string? Link) SubjectOf(
        NhAssistantSubjectAccessService subjects,
        string subjectType,
        string subjectId)
    {
        var type = subjects.FindType(subjectType);
        if (type is null)
        {
            return (null, null);
        }

        return (type.IsNamed ? type.NameIn(System.Globalization.CultureInfo.CurrentUICulture) : null, type.LinkFor(subjectId));
    }

    /// <summary>
    /// The name people see of a subject: the stored one, except for the whole application app-wide,
    /// which is named in the request's language.
    /// </summary>
    public static string? DisplayNameOf(
        NhAssistantSubjectAccessService subjects,
        string subjectType,
        string subjectId,
        string? storedName)
    {
        return subjects.FindType(subjectType) is { } type
            ? type.DisplayNameOf(subjectId, storedName, System.Globalization.CultureInfo.CurrentUICulture)
            : storedName;
    }

    public static NhAssistantProposalFeedbackDto ToDto(AssistantProposalFeedback feedback)
    {
        return new NhAssistantProposalFeedbackDto(
            feedback.ApprovalId,
            feedback.Category,
            GroupOf(feedback.Category),
            feedback.Text,
            feedback.Bulk,
            feedback.CreatedAt,
            feedback.UpdatedAt);
    }

    public static NhAssistantFeedbackItemDto ToDto(NhAssistantFeedbackRow row)
    {
        var feedback = row.Feedback;
        return new NhAssistantFeedbackItemDto(
            feedback.Id,
            feedback.ApprovalId,
            row.ProposalId,
            feedback.ConversationId,
            row.RunId,
            feedback.ScopeKey,
            feedback.SubjectType,
            feedback.SubjectId,
            row.SubjectDisplayName,
            feedback.ToolId,
            feedback.AgentVersion,
            feedback.ApprovalStatus,
            row.Summary,
            NhAssistantApprovalPresentationDto.From(
                NhAssistantToolPresentationResolver.Pick(
                    row.PresentationJson,
                    row.PresentationsJson,
                    System.Globalization.CultureInfo.CurrentUICulture)),
            feedback.Category,
            GroupOf(feedback.Category),
            feedback.Text,
            feedback.AuthorActorId,
            feedback.Bulk,
            feedback.CreatedAt,
            feedback.UpdatedAt);
    }

    /// <summary>
    /// The group of a stored category; a category that a later version no longer knows counts as
    /// <c>other</c>.
    /// </summary>
    public static string GroupOf(string category)
    {
        return NhAssistantProposalFeedbackCategories.IsKnown(category)
            ? NhAssistantProposalFeedbackCategories.GroupOf(category)
            : NhAssistantProposalFeedbackGroups.Other;
    }

    public static NhAssistantConsultationDto ToDto(AssistantConsultation consultation, string? askerDisplayName)
    {
        return new NhAssistantConsultationDto(
            consultation.Id,
            consultation.AskerActorId,
            askerDisplayName,
            consultation.AskingAgentId,
            consultation.Depth,
            consultation.Status,
            consultation.FailureCode,
            consultation.ToolCalls,
            consultation.InputTokens,
            consultation.OutputTokens,
            consultation.ProposalCount,
            consultation.CreatedAt,
            consultation.EndedAt);
    }

    public static string RoleName(NhAiSubjectRole role)
    {
        return role switch
        {
            NhAiSubjectRole.Reader => "reader",
            NhAiSubjectRole.Participant => "participant",
            NhAiSubjectRole.Approver => "approver",
            _ => "none"
        };
    }

    private static IReadOnlyList<string> ReadTargets(string json)
    {
        try
        {
            return JsonSerializer.Deserialize(json, NhAssistantAgentRunJsonSerializerContext.Default.StringArray) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
