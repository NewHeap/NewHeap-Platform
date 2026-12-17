namespace NewHeap.Platform.AI.Chat;

/// <summary>
/// What a conversation delivery (EC-4) is about: what the conversation got, and the end of a turn.
/// </summary>
public static class NhAssistantConversationDeliveryKinds
{
    /// <summary>The assistant's message of a turn.</summary>
    public const string Message = "message";

    /// <summary>The question a turn asks and waits for.</summary>
    public const string Question = "question";

    /// <summary>The approval a turn waits for: a request for the person's decision.</summary>
    public const string Approval = "approval";

    /// <summary>The end of a turn, with how it ended.</summary>
    public const string TurnEnded = "turn-ended";
}

/// <summary>
/// Whom a conversation delivery (EC-4) is for.
/// </summary>
public static class NhAssistantConversationDeliveryAudiences
{
    /// <summary>
    /// The person whose turn reached a chat, or another conversation that is no channel thread, through the
    /// channel: the delivery names them as its reader and shows the conversation as they may read it.
    /// </summary>
    public const string Person = "person";

    /// <summary>
    /// Everyone in the channel of a channel thread (<c>UseChannelThreads</c>), whoever wrote there: the delivery
    /// names no reader and shows the thread as it shows itself to the channel.
    /// </summary>
    public const string Channel = "channel";
}
