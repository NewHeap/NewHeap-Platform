using NewHeap.Platform.AI.Chat.Entities;

namespace NewHeap.Platform.AI.Chat.Persistence;

/// <summary>
/// Conversation persistence used by the turn runner and the endpoints. Every call uses its own
/// short-lived context; status transitions are compare-and-swap updates.
/// </summary>
internal interface INhAssistantStore
{
    Task AddConversationAsync(
        AssistantConversation conversation,
        CancellationToken cancellationToken);

    /// <summary>
    /// Returns a conversation only when <paramref name="ownerActorId"/> owns it.
    /// </summary>
    Task<AssistantConversation?> FindConversationAsync(
        Guid conversationId,
        string ownerActorId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Returns the caller's access to a conversation that is not archived: as its owner, or as a
    /// participant of the same tenant. Returns <see langword="null"/> otherwise.
    /// </summary>
    Task<NhAssistantConversationAccess?> FindAccessAsync(
        Guid conversationId,
        string actorId,
        string? tenantId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Returns a conversation that is not archived without any access check, for validating an
    /// invitation link. Never return it to a caller before the link was verified.
    /// </summary>
    Task<AssistantConversation?> FindShareableConversationAsync(
        Guid conversationId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Lists the conversations the actor owns or participates in (same tenant), most recently
    /// updated first, with the actor's read state.
    /// </summary>
    Task<(IReadOnlyList<NhAssistantConversationListItem> Items, int Total)> ListConversationsAsync(
        string actorId,
        string? tenantId,
        int page,
        int itemsPerPage,
        CancellationToken cancellationToken);

    /// <summary>
    /// Reads the state other people see change: status, title, active actor, latest message and the
    /// number of participants. Returns <see langword="null"/> for an unknown conversation.
    /// </summary>
    Task<NhAssistantConversationState?> GetConversationStateAsync(
        Guid conversationId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Archives an idle, failed or waiting conversation. Returns false when it is running or unknown.
    /// </summary>
    Task<bool> TryArchiveConversationAsync(
        Guid conversationId,
        string ownerActorId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Atomically moves a conversation from one of <paramref name="expectedStatuses"/> to
    /// <c>running</c> for <paramref name="turnId"/> started by <paramref name="actorId"/>. A running
    /// conversation whose last update is older than <paramref name="staleBefore"/> is treated as
    /// abandoned and may be taken over. The caller has already checked the actor's access.
    /// </summary>
    Task<bool> TryBeginTurnAsync(
        Guid conversationId,
        string actorId,
        IReadOnlyCollection<string> expectedStatuses,
        Guid turnId,
        DateTimeOffset staleBefore,
        CancellationToken cancellationToken);

    /// <summary>
    /// Renews the claim of <paramref name="turnId"/> on its running conversation: moves the
    /// conversation's last update to now, so <see cref="TryBeginTurnAsync"/> does not take it over as
    /// abandoned while the turn stands still for its person. Its status and concurrency stamp stay as
    /// they are. Returns false when the turn no longer owns the conversation.
    /// </summary>
    Task<bool> TryKeepTurnAsync(
        Guid conversationId,
        Guid turnId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Ends the turn that owns the conversation. Returns false when another turn took ownership.
    /// </summary>
    Task<bool> TryEndTurnAsync(
        Guid conversationId,
        Guid turnId,
        string status,
        CancellationToken cancellationToken);

    /// <summary>
    /// Ends the turn that owns the conversation and, in the same transaction, writes what it brings the
    /// conversation to the outbox of its conversation deliveries (EC-4), when an application handler wants
    /// them. Returns false when another turn took ownership; nothing is written then.
    /// </summary>
    Task<bool> TryEndTurnAsync(
        Guid conversationId,
        Guid turnId,
        string status,
        Runtime.NhAssistantTurnDeliveries? deliveries,
        CancellationToken cancellationToken);

    Task SetTitleIfEmptyAsync(
        Guid conversationId,
        string title,
        CancellationToken cancellationToken);

    Task<bool> ClientMessageExistsAsync(
        Guid conversationId,
        string clientMessageId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Adds a message with the next per-conversation sequence number. The messages of one
    /// conversation take turns under its message lock, so no two get the same number.
    /// </summary>
    Task AddMessageAsync(
        AssistantMessage message,
        CancellationToken cancellationToken);

    /// <summary>
    /// Adds a message with the next sequence number unless the conversation already holds a message
    /// of its role with its client message id. The check and the insert happen under the
    /// conversation's message lock, so concurrent adds of the same message store it once. Returns the
    /// earlier message, or <see langword="null"/> when this one was added.
    /// </summary>
    Task<AssistantMessage?> AddMessageOnceAsync(
        AssistantMessage message,
        CancellationToken cancellationToken);

    /// <summary>
    /// Adds a message the application posted with the next sequence number and moves the
    /// conversation's update time to it, unless a turn runs. A message with a client message id (the
    /// application's idempotency key) is added once, as <see cref="AddMessageOnceAsync"/> adds it:
    /// returns the earlier application message with that id, or <see langword="null"/> when this one
    /// was added.
    /// </summary>
    Task<AssistantMessage?> AddApplicationMessageAsync(
        AssistantMessage message,
        CancellationToken cancellationToken);

    Task UpdateMessageAsync(
        Guid messageId,
        string partsJson,
        int inputTokens,
        int outputTokens,
        int toolCalls,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<AssistantMessage>> GetMessagesAsync(
        Guid conversationId,
        int maximum,
        CancellationToken cancellationToken);

    /// <summary>
    /// The first user message of the conversation, which may lie outside the recent history window.
    /// </summary>
    Task<AssistantMessage?> GetFirstUserMessageAsync(
        Guid conversationId,
        CancellationToken cancellationToken);

    Task AddToolInvocationAsync(
        AssistantToolInvocation invocation,
        CancellationToken cancellationToken);

    Task UpdateToolInvocationAsync(
        AssistantToolInvocation invocation,
        CancellationToken cancellationToken);

    Task<AssistantToolInvocation?> FindToolInvocationAsync(
        Guid invocationId,
        CancellationToken cancellationToken);

    /// <summary>
    /// The message with <paramref name="messageId"/> of <paramref name="conversationId"/>, or
    /// <see langword="null"/>.
    /// </summary>
    Task<AssistantMessage?> FindMessageAsync(
        Guid conversationId,
        Guid messageId,
        CancellationToken cancellationToken);

    /// <summary>
    /// The <c>ask_question</c> call of <paramref name="turnId"/> that waits for its answer (LS21), or
    /// <see langword="null"/>.
    /// </summary>
    Task<AssistantToolInvocation?> FindAwaitingQuestionAsync(
        Guid conversationId,
        Guid turnId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Closes a question's call that still waits for its answer: it takes <paramref name="status"/>,
    /// <paramref name="resultCode"/> and <paramref name="resultJson"/>. Returns <see langword="false"/>
    /// when the call no longer waits, so an answer, an expiry and a cancellation close it once.
    /// </summary>
    Task<bool> TryCloseQuestionAsync(
        Guid invocationId,
        string status,
        string? resultCode,
        string? resultJson,
        DateTimeOffset completedAt,
        CancellationToken cancellationToken);

    /// <summary>
    /// The client tool call of <paramref name="turnId"/> that waits for its person's browser, or
    /// <see langword="null"/>.
    /// </summary>
    Task<AssistantToolInvocation?> FindAwaitingClientToolAsync(
        Guid conversationId,
        Guid turnId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Closes a client tool call that still waits for its person's browser: it takes
    /// <paramref name="status"/>, <paramref name="resultCode"/> and <paramref name="resultJson"/>. Returns
    /// <see langword="false"/> when the call no longer waits, so a result, an expiry and a cancellation
    /// close it once.
    /// </summary>
    Task<bool> TryCloseClientToolAsync(
        Guid invocationId,
        string status,
        string? resultCode,
        string? resultJson,
        DateTimeOffset completedAt,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<AssistantToolInvocation>> GetToolInvocationsAsync(
        Guid conversationId,
        IReadOnlyCollection<Guid> invocationIds,
        CancellationToken cancellationToken);

    /// <summary>
    /// The tool and status of every recorded call of one turn, across the parts of a turn that
    /// waited and continued.
    /// </summary>
    Task<IReadOnlyList<NhAssistantTurnToolCall>> GetTurnToolCallsAsync(
        Guid conversationId,
        Guid turnId,
        CancellationToken cancellationToken);

    /// <summary>
    /// The arguments and results of the calls of one turn that ended successfully, oldest first.
    /// </summary>
    Task<IReadOnlyList<NhAssistantTurnToolResult>> GetTurnToolResultsAsync(
        Guid conversationId,
        Guid turnId,
        CancellationToken cancellationToken);

    Task AddApprovalAsync(
        AssistantApproval approval,
        CancellationToken cancellationToken);

    /// <summary>
    /// Marks who wrote a message, such as the rules of an agent.
    /// </summary>
    Task SetMessageAuthorAsync(
        Guid messageId,
        string authorActorId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Adds a proposal together with the application objects it changes.
    /// </summary>
    Task AddApprovalAsync(
        AssistantApproval approval,
        IReadOnlyCollection<AssistantApprovalKey> keys,
        CancellationToken cancellationToken);

    /// <summary>
    /// Adds a proposal with the application objects it changes and the call that waits for it, in one
    /// save, so neither exists without the other: a proposal whose id is taken already adds nothing.
    /// </summary>
    Task AddApprovalAsync(
        AssistantApproval approval,
        IReadOnlyCollection<AssistantApprovalKey> keys,
        AssistantToolInvocation waitingCall,
        CancellationToken cancellationToken);

    Task<AssistantApproval?> FindApprovalAsync(
        Guid approvalId,
        CancellationToken cancellationToken);

    Task<AssistantApproval?> FindPendingApprovalAsync(
        Guid conversationId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<AssistantApproval>> GetApprovalsAsync(
        Guid conversationId,
        IReadOnlyCollection<Guid> approvalIds,
        CancellationToken cancellationToken);

    /// <summary>
    /// Atomically moves a pending approval to a decided status. Returns false when it was already decided.
    /// </summary>
    Task<bool> TryDecideApprovalAsync(
        Guid approvalId,
        string status,
        string? decidedByActorId,
        DateTimeOffset decidedAt,
        DateTimeOffset? approvalExpiresAt,
        string? reason,
        CancellationToken cancellationToken);

    /// <summary>
    /// Moves a conversation that waits for approval back to idle. Returns false when it is not waiting.
    /// The caller has already checked the actor's access.
    /// </summary>
    Task<bool> TryReleaseWaitingConversationAsync(
        Guid conversationId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Moves a conversation that waits for approval in <paramref name="turnId"/> back to idle, such as
    /// when the asker's decision of a consultation proposal expired. Returns false when it does not
    /// wait in that turn.
    /// </summary>
    Task<bool> TryReleaseWaitingTurnAsync(
        Guid conversationId,
        Guid turnId,
        CancellationToken cancellationToken);

    Task<int> GetToolCallsAsync(
        string actorId,
        DateOnly day,
        CancellationToken cancellationToken);

    /// <summary>
    /// How many messages of channels the conversation took since <paramref name="since"/> that count
    /// against its agent's channel limits: with <paramref name="context"/> the messages kept as context
    /// (EC-7), otherwise the messages of external authors that started or wait for a turn (EC-6), including
    /// those that still wait for a run.
    /// </summary>
    Task<int> CountChannelMessagesAsync(
        Guid conversationId,
        bool context,
        DateTimeOffset since,
        CancellationToken cancellationToken);

    /// <summary>
    /// Raises the read position of the owner or a participant to <paramref name="sequence"/>, capped at
    /// the latest message. Never lowers it. Returns the new position, or <see langword="null"/> when
    /// nothing changed.
    /// </summary>
    Task<int?> MarkReadAsync(
        NhAssistantConversationAccess access,
        int sequence,
        CancellationToken cancellationToken);

    /// <summary>
    /// Stores the display name of the owner or participant when it changed.
    /// </summary>
    Task UpdateDisplayNameAsync(
        NhAssistantConversationAccess access,
        string displayName,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<AssistantConversationParticipant>> GetParticipantsAsync(
        Guid conversationId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Adds a participant unless the actor already participates or the conversation reached
    /// <paramref name="maximumParticipants"/>.
    /// </summary>
    Task<NhAssistantParticipantAddResult> TryAddParticipantAsync(
        AssistantConversationParticipant participant,
        int maximumParticipants,
        CancellationToken cancellationToken);

    Task<bool> TryRemoveParticipantAsync(
        Guid conversationId,
        string actorId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Replaces or clears the protected invitation-link token of a conversation the owner owns.
    /// </summary>
    Task<bool> SetProtectedShareTokenAsync(
        Guid conversationId,
        string ownerActorId,
        string? protectedToken,
        CancellationToken cancellationToken);

    /// <summary>
    /// The owner and participant actor ids of a conversation that is not archived; empty when unknown.
    /// </summary>
    Task<IReadOnlyList<string>> GetAudienceAsync(
        Guid conversationId,
        CancellationToken cancellationToken);
}

/// <summary>
/// One recorded tool call of a turn: its tool and how it ended.
/// </summary>
internal sealed record NhAssistantTurnToolCall(string ToolId, string Status);

/// <summary>
/// One successful tool call of a turn with what went in and came out, as stored.
/// </summary>
internal sealed record NhAssistantTurnToolResult(Guid Id, string ToolId, string? ArgumentsJson, string? ResultJson);

/// <summary>
/// The caller's access to one conversation.
/// </summary>
internal sealed record NhAssistantConversationAccess(
    AssistantConversation Conversation,
    string ActorId,
    AssistantConversationParticipant? Participant)
{
    public bool IsOwner => Participant is null;

    public string Role => IsOwner ? NhAssistantParticipantRoles.Owner : NhAssistantParticipantRoles.Participant;

    /// <summary>
    /// The read position; <see langword="null"/> for an owner whose read state was never tracked.
    /// </summary>
    public int? LastReadSequence => IsOwner ? Conversation.OwnerLastReadSequence : Participant!.LastReadSequence;

    /// <summary>
    /// The owner or participant who started the active turn. Turns from before conversations could be
    /// shared belong to the owner.
    /// </summary>
    public string? ActiveActorId => Conversation.ActiveTurnId is null
        ? null
        : Conversation.ActiveActorId ?? Conversation.OwnerActorId;
}

/// <summary>
/// One conversation in the caller's list with the caller's read state.
/// </summary>
internal sealed record NhAssistantConversationListItem(
    AssistantConversation Conversation,
    string Role,
    int ParticipantCount,
    int LastMessageSequence,
    int LastReadSequence);

/// <summary>
/// The shared, caller-independent state of a conversation that live updates announce.
/// </summary>
internal sealed record NhAssistantConversationState(
    Guid ConversationId,
    string Status,
    string? Title,
    DateTimeOffset UpdatedAt,
    string? ActiveActorId,
    int LastMessageSequence,
    int ParticipantCount);

internal enum NhAssistantParticipantAddResult
{
    Added = 0,
    AlreadyParticipant = 1,
    LimitReached = 2
}
