namespace NewHeap.Platform.AI.Chat.Runtime;

/// <summary>
/// Which conversations the application's conversation delivery handlers want (EC-4,
/// <c>AddConversationDeliveryHandler</c>): the channels and agents their filters name. Without a handler
/// nothing is recorded or delivered. A handler registered without a filter wants every channel and agent.
/// </summary>
internal sealed class NhAssistantConversationDeliverySwitch
{
    private readonly List<NhAssistantConversationDeliveryFilter> _filters = [];
    private bool _all;

    /// <summary>Adds what one handler wants; <see langword="null"/> wants every channel and agent.</summary>
    public void Add(NhAssistantConversationDeliveryFilter? filter)
    {
        if (filter is null || filter.IsEmpty)
        {
            _all = true;
            return;
        }

        _filters.Add(filter);
    }

    /// <summary>Whether a handler wants what a conversation of <paramref name="agentId"/> gets for <paramref name="channel"/>.</summary>
    public bool Wants(string channel, string agentId)
    {
        return _all || _filters.Any(filter => filter.Matches(channel, agentId));
    }
}

/// <summary>
/// What one conversation delivery handler wants (EC-4): the channels it names, or any without, and the
/// conversations of the agents it names, or of any agent without.
/// </summary>
internal sealed record NhAssistantConversationDeliveryFilter(IReadOnlySet<string> Channels, IReadOnlySet<string> AgentIds)
{
    public bool IsEmpty => Channels.Count == 0 && AgentIds.Count == 0;

    public bool Matches(string channel, string agentId)
    {
        return (Channels.Count == 0 || Channels.Contains(channel))
               && (AgentIds.Count == 0 || AgentIds.Contains(agentId));
    }
}

/// <summary>
/// What a turn that ends brings its conversation (EC-4), in order: the assistant's message, the approval
/// or the question it waits for, and its end. The outbox records it for every channel and person that
/// reached the conversation, in the transaction that ends the turn.
/// </summary>
/// <param name="AgentId">The conversation's agent, for the handlers' filters.</param>
/// <param name="AssistantMessageId">The turn's assistant message; delivered only when it holds something.</param>
/// <param name="ApprovalId">The approval the turn waits for; <see langword="null"/> without one.</param>
/// <param name="QuestionId">The question the turn waits for; <see langword="null"/> without one.</param>
/// <param name="Status">How the turn ended, one of <see cref="NhAssistantTurnStatuses"/>.</param>
/// <param name="ErrorCode">The code the turn ended with.</param>
internal sealed record NhAssistantTurnDeliveries(
    Guid TurnId,
    string AgentId,
    Guid? AssistantMessageId,
    Guid? ApprovalId,
    Guid? QuestionId,
    string Status,
    string? ErrorCode);

/// <summary>
/// Queues the deliveries a conversation's outbox holds after the turn that wrote them committed (EC-4).
/// The ASP.NET package implements it with background operations; a failure is left to the maintenance,
/// and never fails the turn.
/// </summary>
internal interface INhAssistantConversationDeliveryQueue
{
    Task QueueAsync(Guid conversationId, CancellationToken cancellationToken);
}
