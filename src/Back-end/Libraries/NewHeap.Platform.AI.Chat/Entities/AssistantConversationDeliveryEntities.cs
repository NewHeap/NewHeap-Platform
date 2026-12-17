namespace NewHeap.Platform.AI.Chat.Entities;

/// <summary>
/// A conversation that a person's turn reached through the application's channel (EC-4,
/// <c>INhAssistantConversationTurns</c>), while the application registers a conversation delivery handler
/// that wants the channel: from then on what the conversation gets is delivered to that channel for that
/// person, as they may read it. One row per conversation, channel and person; it keeps the person's tenant
/// and language of their latest turn there and the last sequence number the conversation's deliveries to
/// them took.
/// </summary>
public sealed class AssistantConversationChannel
{
    /// <summary>
    /// The most characters of <see cref="Channel"/>: those of a channel code.
    /// </summary>
    public const int MaxChannelLength = 50;

    public Guid ConversationId { get; set; }

    /// <summary>
    /// The application's channel, a dash-case code such as <c>messaging-chat</c>.
    /// </summary>
    public string Channel { get; set; } = string.Empty;

    /// <summary>
    /// The person whose turn came through the channel, by actor id: the reader of the deliveries.
    /// </summary>
    public string ActorId { get; set; } = string.Empty;

    /// <summary>
    /// The person's tenant of their latest turn through the channel; <see langword="null"/> without tenants.
    /// </summary>
    public string? TenantId { get; set; }

    /// <summary>
    /// The language of the person's latest turn through the channel, <c>nl</c> or <c>en</c>: the deliveries
    /// show the conversation in it.
    /// </summary>
    public string Language { get; set; } = "en";

    /// <summary>
    /// The sequence number of the last delivery to this channel and person; the next takes the one after.
    /// </summary>
    public long LastSequence { get; set; }

    /// <summary>
    /// When a turn of the person first reached the conversation through the channel.
    /// </summary>
    public DateTimeOffset ReachedAt { get; set; }

    /// <summary>
    /// When the person's latest turn through the channel started.
    /// </summary>
    public DateTimeOffset LastTurnAt { get; set; }
}

/// <summary>
/// One delivery of the outbox (EC-4): what a conversation got, for one channel and person that reached it
/// (<see cref="AssistantConversationChannel"/>), written in the same transaction that ends the turn. A
/// background operation hands it to the application's handlers, at least once, in the order of
/// <see cref="Sequence"/>. It holds no content: the handler gets the content as the person may read it at
/// the time of delivery.
/// </summary>
public sealed class AssistantConversationDelivery
{
    public Guid Id { get; set; }

    public Guid ConversationId { get; set; }

    /// <summary>
    /// The channel of the delivery, as <see cref="AssistantConversationChannel.Channel"/>.
    /// </summary>
    public string Channel { get; set; } = string.Empty;

    /// <summary>
    /// The person the delivery is for, as <see cref="AssistantConversationChannel.ActorId"/>.
    /// </summary>
    public string ActorId { get; set; } = string.Empty;

    /// <summary>
    /// The number of the delivery within the conversation for its channel and person: 1, 2, 3 and on,
    /// without gaps.
    /// </summary>
    public long Sequence { get; set; }

    /// <summary>
    /// What the conversation got: one of <see cref="NhAssistantConversationDeliveryKinds"/>.
    /// </summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>
    /// The turn that brought it.
    /// </summary>
    public Guid TurnId { get; set; }

    /// <summary>
    /// The assistant message, the approval or the question it is about; <see langword="null"/> for the end
    /// of a turn.
    /// </summary>
    public Guid? ItemId { get; set; }

    /// <summary>
    /// How the turn ended, one of <see cref="NhAssistantTurnStatuses"/>, for the end of a turn.
    /// </summary>
    public string? TurnStatus { get; set; }

    /// <summary>
    /// The code the turn ended with, for the end of a turn; <see langword="null"/> otherwise.
    /// </summary>
    public string? ErrorCode { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>
    /// When the delivery was queued as a background operation; <see langword="null"/> while the queuing is
    /// still due, which the maintenance does for one whose queuing after the turn was lost.
    /// </summary>
    public DateTimeOffset? QueuedAt { get; set; }

    /// <summary>
    /// When every handler that wants it took it; <see langword="null"/> while it is still to be delivered.
    /// </summary>
    public DateTimeOffset? DeliveredAt { get; set; }
}
