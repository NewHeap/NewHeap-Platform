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
