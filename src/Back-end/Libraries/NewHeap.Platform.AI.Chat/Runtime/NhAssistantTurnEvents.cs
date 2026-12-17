using System.Text.Json;
using NewHeap.Platform.AI.Chat.Collaboration;
using NewHeap.Platform.AI.Chat.Entities;

namespace NewHeap.Platform.AI.Chat.Runtime;

/// <summary>
/// Internal event stream of one turn. The ASP.NET package translates these events to the
/// server-sent events of the assistant contract, and the AG-UI package to AG-UI events. The hierarchy is
/// closed: every event is declared in this assembly, so the compiler checks that each translation covers
/// every event.
/// </summary>
internal closed record NhAssistantTurnEvent;

internal sealed record NhAssistantPageScreenshotRequestedEvent(string Reason) : NhAssistantTurnEvent;

internal sealed record NhAssistantTurnStartedEvent(
    Guid TurnId,
    Guid UserMessageId,
    Guid AssistantMessageId) : NhAssistantTurnEvent;

internal sealed record NhAssistantMessageDeltaEvent(
    Guid MessageId,
    string Text) : NhAssistantTurnEvent;

internal sealed record NhAssistantToolStartedEvent(
    Guid InvocationId,
    string ToolId,
    int ToolVersion,
    string DisplayName,
    string? ArgumentsPreview) : NhAssistantTurnEvent;

internal sealed record NhAssistantToolCompletedEvent(
    Guid InvocationId,
    string Status,
    string? ResultCode,
    string? ResultPreview) : NhAssistantTurnEvent
{
    /// <summary>
    /// The application's card of what the call returned in the culture of the turn
    /// (<see cref="INhAssistantToolResultPresenter"/>); <see langword="null"/> without one and for a
    /// shielded result.
    /// </summary>
    public NhAssistantToolResultPresentation? ResultPresentation { get; init; }
}

internal sealed record NhAssistantApprovalRequiredEvent(
    NhAssistantApprovalView Approval) : NhAssistantTurnEvent
{
    /// <summary>
    /// The tool call of the turn that waits for the decision: the proposing call, or the consult call of a
    /// proposal the person who asked decides. The assistant's own server-sent events leave it out; the
    /// AG-UI endpoint names it as the interrupted tool call.
    /// </summary>
    public Guid? InvocationId { get; init; }
}

/// <summary>
/// The agent asked a person of the conversation a question with <c>ask_question</c>; the turn waits
/// for the answer (LS21).
/// </summary>
internal sealed record NhAssistantQuestionAskedEvent(
    NhAssistantQuestionView Question) : NhAssistantTurnEvent;

/// <summary>
/// The addressee answered the question; the turn continues with the answer (LS21).
/// </summary>
internal sealed record NhAssistantQuestionAnsweredEvent(
    NhAssistantQuestionView Question) : NhAssistantTurnEvent;

/// <summary>
/// The agent set or advanced its plan with <c>update_plan</c> (<c>run.KeepPlan()</c>): the whole plan as
/// it now stands, in the message <paramref name="MessageId"/> of the turn. A snapshot, never a delta, so
/// a client that missed an update shows the right plan with the next.
/// </summary>
internal sealed record NhAssistantPlanUpdatedEvent(
    Guid TurnId,
    Guid MessageId,
    NhAssistantPlanPartView Plan) : NhAssistantTurnEvent;

/// <summary>
/// The agent called a client tool; the turn waits for the browser of <see cref="NhAssistantClientToolView.ActorId"/>
/// to run it. Only the stream of that person's own request carries <see cref="Arguments"/>, the bound
/// arguments the browser's handler receives; what the other sessions and participants receive leaves them
/// out, so no other browser can run it.
/// </summary>
internal sealed record NhAssistantClientToolRequestedEvent(
    NhAssistantClientToolView ClientTool) : NhAssistantTurnEvent
{
    public JsonElement? Arguments { get; init; }
}

/// <summary>
/// The turn's person has to connect an MCP server, which each person connects to with OAuth, before
/// the agent can use it; the turn continues without its tools.
/// </summary>
internal sealed record NhAssistantConnectionRequiredEvent(
    string ServerId,
    string DisplayName,
    string Reason) : NhAssistantTurnEvent;

internal sealed record NhAssistantTurnUsage(
    int InputTokens,
    int OutputTokens,
    int ToolCalls);

internal sealed record NhAssistantTurnCompletedEvent(
    Guid TurnId,
    string Status,
    NhAssistantTurnUsage Usage,
    string? ErrorCode) : NhAssistantTurnEvent
{
    /// <summary>
    /// Where the time of the turn went. It stays on the server, in the log and a channel's result.
    /// </summary>
    public NhAssistantTurnTimings? Timings { get; init; }
}

internal sealed record NhAssistantErrorEvent(
    string Code) : NhAssistantTurnEvent
{
    public string MessageKey => NhAssistantErrorCodes.MessageKey(Code);
}

/// <summary>
/// Read model of one conversation with hydrated message parts, seen by one caller.
/// </summary>
internal sealed record NhAssistantConversationView(
    Guid Id,
    string AgentId,
    int AgentVersion,
    string? Title,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<NhAssistantMessageView> Messages,
    NhAssistantApprovalView? PendingApproval)
{
    /// <summary>
    /// The caller's relation: <c>owner</c> or <c>participant</c>.
    /// </summary>
    public string Role { get; init; } = NhAssistantParticipantRoles.Owner;

    /// <summary>
    /// One of the values in <see cref="NhAssistantConversationKinds"/>.
    /// </summary>
    public string Kind { get; init; } = NhAssistantConversationKinds.Chat;

    /// <summary>
    /// The caller's read position; the latest sequence when read state was never tracked.
    /// </summary>
    public int LastReadSequence { get; init; }

    public int LastMessageSequence { get; init; }

    /// <summary>
    /// The owner or participant whose turn is active, or <see langword="null"/>.
    /// </summary>
    public string? ActiveActorId { get; init; }

    /// <summary>
    /// The owner followed by the participants. Empty for an unshared conversation of its owner.
    /// </summary>
    public IReadOnlyList<NhAssistantMemberView> Members { get; init; } = [];

    /// <summary>
    /// The protected invitation-link token; only set for the owner.
    /// </summary>
    public string? ProtectedShareToken { get; init; }

    /// <summary>
    /// The question the waiting turn asked and waits for (LS21); <see langword="null"/> when the
    /// conversation does not wait for a question.
    /// </summary>
    public NhAssistantQuestionView? PendingQuestion { get; init; }

    /// <summary>
    /// The client tool call the waiting turn waits for, which the browser of its person runs;
    /// <see langword="null"/> when the conversation does not wait for one.
    /// </summary>
    public NhAssistantClientToolView? PendingClientTool { get; init; }

    /// <summary>
    /// The subject a person's chat is about (FB25), with how people see it; <see langword="null"/> for a
    /// chat without one and for an agent thread.
    /// </summary>
    public NhAssistantChatSubjectView? Subject { get; init; }
}

/// <summary>
/// The subject of a person's chat as people see it: the name its resolver gave when the chat was
/// created, and the type's name in the request's language and the link to the subject, when the
/// application registered them.
/// </summary>
internal sealed record NhAssistantChatSubjectView(
    NhAiSubjectRef Subject,
    string? DisplayName,
    string? TypeName,
    string? Link)
{
    /// <summary>
    /// The subject of <paramref name="conversation"/> as people see it, or <see langword="null"/> for a
    /// chat without one.
    /// </summary>
    public static NhAssistantChatSubjectView? Of(
        AssistantConversation conversation,
        Runs.NhAssistantSubjectAccessService? subjects)
    {
        if (NhAssistantChatSubjects.SubjectOf(conversation) is not { } subject)
        {
            return null;
        }

        var type = subjects?.FindType(subject.Type);
        return new NhAssistantChatSubjectView(
            subject,
            conversation.SubjectDisplayName,
            type is { IsNamed: true } ? type.NameIn(System.Globalization.CultureInfo.CurrentUICulture) : null,
            type?.LinkFor(subject.Id));
    }
}

/// <summary>
/// The owner or a participant of a shared conversation.
/// </summary>
internal sealed record NhAssistantMemberView(
    string ActorId,
    string DisplayName,
    string Role,
    DateTimeOffset JoinedAt);

internal sealed record NhAssistantMessageView(
    Guid Id,
    string Role,
    DateTimeOffset CreatedAt,
    IReadOnlyList<NhAssistantPartView> Parts)
{
    public int Sequence { get; init; }

    /// <summary>
    /// The writer of a user message; the owner for user messages from before sharing.
    /// </summary>
    public string? AuthorActorId { get; init; }

    /// <summary>
    /// The title, link and sender of a message the application posted; <see langword="null"/> for
    /// other messages.
    /// </summary>
    public NhAssistantApplicationMessageView? Application { get; init; }

    /// <summary>
    /// The skill an agent message of a person's chat worked in at its end (LS20); <see langword="null"/>
    /// for a message without a skill and for every other message.
    /// </summary>
    public string? SkillId { get; init; }

    /// <summary>
    /// The application's channel the message came through (EC-3); <see langword="null"/> otherwise.
    /// </summary>
    public string? Channel { get; init; }

    /// <summary>
    /// The name people see of <see cref="Channel"/>, as the application named it with <c>UseChannelThreads</c>;
    /// <see langword="null"/> for a channel it did not name.
    /// </summary>
    public string? ChannelName { get; init; }

    /// <summary>
    /// The name of an author the application does not know (EC-6); <see langword="null"/> for every other
    /// message.
    /// </summary>
    public string? ExternalAuthorName { get; init; }

    /// <summary>
    /// The message reached a channel thread without addressing the agent and started no turn (EC-7).
    /// </summary>
    public bool IsContext { get; init; }

    /// <summary>
    /// One of the values in <see cref="NhAssistantMessageAuthorKinds"/> for a user message, an
    /// agent message a rule run wrote or a message the application posted, or
    /// <see langword="null"/> for the model's messages.
    /// </summary>
    public string? AuthorKind
    {
        get
        {
            if (string.Equals(Role, NhAssistantMessageRoles.Application, StringComparison.Ordinal))
            {
                return NhAssistantMessageAuthorKinds.Application;
            }
            if (!string.Equals(Role, NhAssistantMessageRoles.User, StringComparison.Ordinal))
            {
                return AuthorActorId?.StartsWith(NhAssistantSpeakers.RuleActorPrefix, StringComparison.Ordinal) == true
                    ? NhAssistantMessageAuthorKinds.Rule
                    : null;
            }
            if (ExternalAuthorName is not null)
            {
                return NhAssistantMessageAuthorKinds.External;
            }

            return AuthorActorId?.StartsWith(NhAssistantSpeakers.TriggerActorPrefix, StringComparison.Ordinal) == true
                ? NhAssistantMessageAuthorKinds.Trigger
                : NhAssistantMessageAuthorKinds.Person;
        }
    }

    /// <summary>
    /// This view with the channel, its name, the external author and the context mark of the stored
    /// <paramref name="message"/>, for a view built while the message is written.
    /// </summary>
    public NhAssistantMessageView WithChannelOf(AssistantMessage message, NhAssistantRegistrationState registration)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(registration);
        return this with
        {
            Channel = message.Channel,
            ChannelName = registration.ChannelThreads?.NameOf(message.Channel),
            ExternalAuthorName = message.ExternalAuthorName,
            IsContext = message.IsContext
        };
    }
}

/// <summary>
/// What the application said about a message it posted, besides its text: an optional title, link
/// and name of the sender, and whether the model follows it as the application's instruction
/// (<paramref name="Trusted"/>).
/// </summary>
internal sealed record NhAssistantApplicationMessageView(
    string? Title,
    string? LinkUrl,
    string? LinkLabel,
    string? SenderName,
    bool Trusted)
{
    /// <summary>
    /// The view of the stored application part of a message, or <see langword="null"/> without one.
    /// A part stored without the trusted flag is untrusted.
    /// </summary>
    public static NhAssistantApplicationMessageView? From(IEnumerable<NhAssistantStoredPart> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        var part = parts.FirstOrDefault(item => item.Type == NhAssistantStoredPart.ApplicationType);
        return part is null
            ? null
            : new NhAssistantApplicationMessageView(part.Title, part.LinkUrl, part.LinkLabel, part.Sender, part.Trusted == true);
    }
}

/// <summary>
/// A part of a message as the conversation shows it. The hierarchy is closed, so the compiler checks that
/// the mapping to the API's parts covers every part.
/// </summary>
internal closed record NhAssistantPartView;

internal sealed record NhAssistantTextPartView(string Text) : NhAssistantPartView;

/// <summary>
/// The plan the agent kept with <c>update_plan</c>, as it stood after the last update in its message:
/// the agent's own statement about its work, plain text people see as the agent's.
/// </summary>
internal sealed record NhAssistantPlanPartView(
    IReadOnlyList<NhAssistantPlanStep> Steps,
    DateTimeOffset UpdatedAt) : NhAssistantPartView;

/// <summary>A server the turn's person had to connect before the agent could use it.</summary>
internal sealed record NhAssistantConnectionRequiredPartView(string ServerId, string DisplayName, string Reason) : NhAssistantPartView;

/// <summary>
/// A file a person attached to a message: what people see of it, never its content, the
/// application's id or a hash.
/// </summary>
internal sealed record NhAssistantFilePartView(string Name, string MediaType, long Size) : NhAssistantPartView
{
    /// <summary>
    /// The view of an attachment as its message stores it.
    /// </summary>
    public static NhAssistantFilePartView From(NhAssistantStoredFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return new NhAssistantFilePartView(file.Name, NhAiMediaTypes.Normalize(file.MediaType) ?? file.MediaType, file.Size);
    }

    /// <summary>
    /// The view of an attachment as the message names it.
    /// </summary>
    public static NhAssistantFilePartView From(NhAiFileReference file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return new NhAssistantFilePartView(file.Name, NhAiMediaTypes.Normalize(file.MediaType) ?? file.MediaType, file.Size);
    }
}

internal sealed record NhAssistantToolCallPartView(
    Guid InvocationId,
    string ToolId,
    int ToolVersion,
    string DisplayName,
    string Status,
    string? ArgumentsPreview,
    string? ResultPreview,
    string? ResultCode) : NhAssistantPartView
{
    /// <summary>
    /// Whose rights the call used: the person's own, delegated from the initiator, or the agent's grant.
    /// </summary>
    public NhAiGrantSource GrantSource { get; init; }

    /// <summary>
    /// The result came from the agent's own grant or a delegated read and the viewer may not see it.
    /// </summary>
    public bool Restricted { get; init; }

    /// <summary>
    /// The application's card of what the call returned, in the viewer's culture
    /// (<see cref="INhAssistantToolResultPresenter"/>); <see langword="null"/> without one and for a
    /// viewer from whom the result is shielded.
    /// </summary>
    public NhAssistantToolResultPresentation? ResultPresentation { get; init; }

    /// <summary>
    /// For a delegated read, the person whose rights the call read with. Never sent to clients.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? ReadForActorId { get; init; }
}

/// <summary>
/// A question the agent asked with <c>ask_question</c> (LS21), as the conversation shows it.
/// </summary>
/// <param name="QuestionId">The id of its <c>ask_question</c> call; the answer names it.</param>
/// <param name="AddresseeActorId">The person who answers it.</param>
/// <param name="ExpiresAt">The end of its wait on the application's clock.</param>
/// <param name="Status">One of <see cref="NhAssistantQuestionStatuses"/>.</param>
internal sealed record NhAssistantQuestionView(
    Guid QuestionId,
    string Question,
    IReadOnlyList<string> Choices,
    string AddresseeActorId,
    DateTimeOffset ExpiresAt,
    string Status) : NhAssistantPartView
{
    /// <summary>
    /// The zero-based index of the chosen answer once it was answered; <see langword="null"/> before.
    /// </summary>
    public int? AnswerIndex { get; init; }

    /// <summary>
    /// When it was answered, expired or cancelled.
    /// </summary>
    public DateTimeOffset? ClosedAt { get; init; }

    /// <summary>
    /// The turn that asked it. Never sent to clients.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Guid TurnId { get; init; }
}

/// <summary>
/// A client tool call as the conversation shows it: the call, its tool, the person whose browser runs it,
/// the end of its wait and its status.
/// </summary>
/// <param name="InvocationId">The call; the browser's report names it.</param>
/// <param name="ActorId">The person whose turn called it and whose browser runs it.</param>
/// <param name="ExpiresAt">The end of its wait on the application's clock.</param>
/// <param name="Status">One of <see cref="NhAssistantClientToolStatuses"/>.</param>
internal sealed record NhAssistantClientToolView(
    Guid InvocationId,
    string ToolId,
    string ActorId,
    DateTimeOffset ExpiresAt,
    string Status)
{
    /// <summary>
    /// When its result came, or it expired or was cancelled.
    /// </summary>
    public DateTimeOffset? ClosedAt { get; init; }

    /// <summary>
    /// The turn that called it. Never sent to clients.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Guid TurnId { get; init; }
}

internal sealed record NhAssistantApprovalView(
    Guid ApprovalId,
    Guid ProposalId,
    string ProposalHash,
    string ToolId,
    string Summary,
    NhAssistantApprovalPresentation? Presentation,
    string ArgumentsPreview,
    IReadOnlyList<string> Targets,
    DateTimeOffset ExpiresAt,
    string Status) : NhAssistantPartView
{
    /// <summary>
    /// Why a stale proposal no longer fits, one of <see cref="NhAssistantStaleKinds"/>.
    /// </summary>
    public string? StaleKind { get; init; }

    /// <summary>
    /// The explanation of a stale proposal in the viewer's culture.
    /// </summary>
    public string? StaleExplanation { get; init; }

    /// <summary>
    /// Why the agent's rules proposed it, in the viewer's culture.
    /// </summary>
    public string? Rationale { get; init; }

    /// <summary>
    /// The newer proposal for the same objects that replaced this withdrawn one.
    /// </summary>
    public Guid? SupersededByApprovalId { get; init; }

    /// <summary>
    /// The consultation that proposed it, when another agent proposed it while the conversation's
    /// assistant consulted it and the person who asked decides it here; <see langword="null"/> for the
    /// conversation's own proposals.
    /// </summary>
    public NhAssistantApprovalConsultationView? Consultation { get; init; }

    /// <summary>
    /// The person who approved it; <see langword="null"/> while it waits for a decision.
    /// </summary>
    public string? DecidedByActorId { get; init; }

    /// <summary>
    /// The result of its execution, such as the application's code or <c>report-overdue</c>.
    /// </summary>
    public string? ExecutionResultCode { get; init; }

    /// <summary>
    /// Until when the application's report is due, once it was handed to the application.
    /// </summary>
    public DateTimeOffset? ExecutionReportDueAt { get; init; }
}

/// <summary>
/// Where a proposal the person who asked decides in their own conversation comes from.
/// </summary>
/// <param name="AgentId">The consulted agent that proposed it.</param>
/// <param name="LeaveRoute">
/// The route at the subject the person may leave it for instead of deciding it, one of
/// <see cref="NhAssistantConsultationRoutes"/>; <see langword="null"/> when none applies.
/// </param>
internal sealed record NhAssistantApprovalConsultationView(
    Guid ConsultationId,
    string AgentId,
    string SubjectType,
    string SubjectId,
    string? SubjectDisplayName,
    string? LeaveRoute)
{
    /// <summary>
    /// The consulted agent's answer, bounded as a preview, when its classification allows a preview.
    /// </summary>
    public string? Answer { get; init; }

    /// <summary>
    /// The proposal that replaced this one at the subject after the person left it for the subject's
    /// approvers.
    /// </summary>
    public Guid? MovedToApprovalId { get; init; }
}
