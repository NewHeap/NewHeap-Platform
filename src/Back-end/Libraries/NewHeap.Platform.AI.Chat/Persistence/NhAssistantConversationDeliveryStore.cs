using Microsoft.EntityFrameworkCore;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Runtime;

namespace NewHeap.Platform.AI.Chat.Persistence;

/// <summary>
/// The persistence of conversation deliveries (EC-4): the channels and people that reached a conversation
/// and its outbox. A turn's deliveries are written in the transaction that ends the turn
/// (<see cref="RecordAsync"/>), so a turn that ended always has them; every other call uses its own
/// short-lived context. Times are on the system clock: they say when a delivery was written, queued and
/// delivered, which no deadline of the application follows.
/// </summary>
internal sealed class NhAssistantConversationDeliveryStore(NhAssistantDbContextFactory contextFactory)
{
    /// <summary>
    /// The stored parts of an assistant message that holds nothing yet.
    /// </summary>
    private const string NoParts = "[]";

    /// <summary>
    /// Records that a turn of <paramref name="actorId"/>, or for <see cref="AssistantConversationChannel.ChannelAudience"/>
    /// any turn of a channel thread, reached the conversation through <paramref name="channel"/>, with the
    /// tenant and language of that turn, so the conversation's next deliveries go there too. A second turn
    /// keeps the sequence and updates the tenant and language.
    /// </summary>
    public async Task ReachAsync(
        Guid conversationId,
        string channel,
        string actorId,
        string? tenantId,
        string language,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(channel);
        ArgumentNullException.ThrowIfNull(actorId);
        if (actorId.Length > 0 && string.IsNullOrWhiteSpace(actorId))
        {
            throw new ArgumentException("A person is named by an actor id; the channel's audience by none.", nameof(actorId));
        }

        var now = DateTimeOffset.UtcNow;
        if (await TouchAsync(conversationId, channel, actorId, tenantId, language, now, cancellationToken))
        {
            return;
        }

        await using var context = contextFactory.CreateDbContext();
        context.ConversationChannels.Add(new AssistantConversationChannel
        {
            ConversationId = conversationId,
            Channel = channel,
            ActorId = actorId,
            TenantId = tenantId,
            Language = language,
            LastSequence = 0,
            ReachedAt = now,
            LastTurnAt = now
        });
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // A turn of the same person through the same channel recorded it first.
            await TouchAsync(conversationId, channel, actorId, tenantId, language, now, cancellationToken);
        }
    }

    private async Task<bool> TouchAsync(
        Guid conversationId,
        string channel,
        string actorId,
        string? tenantId,
        string language,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        var updated = await context.ConversationChannels
            .Where(item => item.ConversationId == conversationId && item.Channel == channel && item.ActorId == actorId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(item => item.TenantId, tenantId)
                    .SetProperty(item => item.Language, language)
                    .SetProperty(item => item.LastTurnAt, now),
                cancellationToken);
        return updated > 0;
    }

    /// <summary>
    /// Writes what a turn that ends brings its conversation for every channel and person that reached it and
    /// that a handler wants, on <paramref name="context"/> inside the transaction that ends the turn: per
    /// channel and person the next sequence numbers, in the order message, approval or question, end of the
    /// turn. Returns how many deliveries it wrote.
    /// </summary>
    public static async Task<int> RecordAsync(
        NhAssistantDbContext context,
        Guid conversationId,
        NhAssistantTurnDeliveries turn,
        NhAssistantConversationDeliverySwitch wanted,
        CancellationToken cancellationToken)
    {
        var targets = (await context.ConversationChannels
                .AsNoTracking()
                .Where(item => item.ConversationId == conversationId)
                .Select(item => new { item.Channel, item.ActorId })
                .ToListAsync(cancellationToken))
            .Where(target => wanted.Wants(target.Channel, turn.AgentId))
            .ToArray();
        if (targets.Length == 0)
        {
            return 0;
        }

        var items = new List<(string Kind, Guid? ItemId)>(4);
        if (turn.AssistantMessageId is { } messageId
            && await context.Messages.AnyAsync(message => message.Id == messageId && message.PartsJson != NoParts, cancellationToken))
        {
            items.Add((NhAssistantConversationDeliveryKinds.Message, messageId));
        }
        if (turn.ApprovalId is { } approvalId)
        {
            items.Add((NhAssistantConversationDeliveryKinds.Approval, approvalId));
        }
        if (turn.QuestionId is { } questionId)
        {
            items.Add((NhAssistantConversationDeliveryKinds.Question, questionId));
        }
        items.Add((NhAssistantConversationDeliveryKinds.TurnEnded, null));

        var now = DateTimeOffset.UtcNow;
        foreach (var target in targets)
        {
            // The update holds the row until the transaction ends, so the numbers of two turns never mix.
            await context.ConversationChannels
                .Where(item => item.ConversationId == conversationId && item.Channel == target.Channel && item.ActorId == target.ActorId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.LastSequence, item => item.LastSequence + items.Count), cancellationToken);
            var last = await context.ConversationChannels
                .Where(item => item.ConversationId == conversationId && item.Channel == target.Channel && item.ActorId == target.ActorId)
                .Select(item => item.LastSequence)
                .SingleAsync(cancellationToken);
            var sequence = last - items.Count;
            foreach (var (kind, itemId) in items)
            {
                sequence++;
                var ended = kind == NhAssistantConversationDeliveryKinds.TurnEnded;
                context.ConversationDeliveries.Add(new AssistantConversationDelivery
                {
                    Id = Guid.NewGuid(),
                    ConversationId = conversationId,
                    Channel = target.Channel,
                    ActorId = target.ActorId,
                    Sequence = sequence,
                    Kind = kind,
                    TurnId = turn.TurnId,
                    ItemId = itemId,
                    TurnStatus = ended ? turn.Status : null,
                    ErrorCode = ended ? turn.ErrorCode : null,
                    CreatedAt = now
                });
            }
        }

        await context.SaveChangesAsync(cancellationToken);
        return targets.Length * items.Count;
    }

    /// <summary>
    /// The channel and person a delivery goes to, with their tenant; <see langword="null"/> once the
    /// conversation is gone.
    /// </summary>
    public async Task<AssistantConversationChannel?> FindChannelAsync(
        Guid conversationId,
        string channel,
        string actorId,
        CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        return await context.ConversationChannels
            .AsNoTracking()
            .SingleOrDefaultAsync(
                item => item.ConversationId == conversationId && item.Channel == channel && item.ActorId == actorId,
                cancellationToken);
    }

    public async Task<AssistantConversationDelivery?> FindAsync(Guid deliveryId, CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        return await context.ConversationDeliveries
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == deliveryId, cancellationToken);
    }

    /// <summary>
    /// The deliveries of <paramref name="delivery"/>'s channel and person up to and with it that are still to
    /// be delivered, in the order of their numbers.
    /// </summary>
    public async Task<IReadOnlyList<AssistantConversationDelivery>> GetUndeliveredAsync(
        AssistantConversationDelivery delivery,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(delivery);
        await using var context = contextFactory.CreateDbContext();
        return await context.ConversationDeliveries
            .AsNoTracking()
            .Where(item => item.ConversationId == delivery.ConversationId
                && item.Channel == delivery.Channel
                && item.ActorId == delivery.ActorId
                && item.Sequence <= delivery.Sequence
                && item.DeliveredAt == null)
            .OrderBy(item => item.Sequence)
            .ToListAsync(cancellationToken);
    }

    public async Task MarkDeliveredAsync(Guid deliveryId, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        await using var context = contextFactory.CreateDbContext();
        await context.ConversationDeliveries
            .Where(item => item.Id == deliveryId && item.DeliveredAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.DeliveredAt, now), cancellationToken);
    }

    /// <summary>
    /// Per channel and person of the conversation, the last delivery whose queuing is still due.
    /// </summary>
    public async Task<IReadOnlyList<AssistantConversationDelivery>> GetUnqueuedAsync(
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        var unqueued = await context.ConversationDeliveries
            .AsNoTracking()
            .Where(item => item.ConversationId == conversationId && item.QueuedAt == null)
            .ToListAsync(cancellationToken);
        return LastPerTarget(unqueued);
    }

    /// <summary>
    /// Per channel and person, the last delivery whose queuing is due since before <paramref name="createdBefore"/>,
    /// among the oldest <paramref name="take"/> such deliveries.
    /// </summary>
    public async Task<IReadOnlyList<AssistantConversationDelivery>> GetUnqueuedBeforeAsync(
        DateTimeOffset createdBefore,
        int take,
        CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        var unqueued = await context.ConversationDeliveries
            .AsNoTracking()
            .Where(item => item.QueuedAt == null && item.CreatedAt < createdBefore)
            .OrderBy(item => item.CreatedAt)
            .ThenBy(item => item.Id)
            .Take(take)
            .ToListAsync(cancellationToken);
        return LastPerTarget(unqueued);
    }

    /// <summary>
    /// Marks the deliveries of <paramref name="last"/>'s channel and person up to and with it as queued.
    /// </summary>
    public async Task MarkQueuedAsync(AssistantConversationDelivery last, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(last);
        var now = DateTimeOffset.UtcNow;
        await using var context = contextFactory.CreateDbContext();
        await context.ConversationDeliveries
            .Where(item => item.ConversationId == last.ConversationId
                && item.Channel == last.Channel
                && item.ActorId == last.ActorId
                && item.Sequence <= last.Sequence
                && item.QueuedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.QueuedAt, now), cancellationToken);
    }

    /// <summary>
    /// Removes the deliveries written before <paramref name="createdBefore"/>, delivered or not. The channels
    /// keep their sequence, so later deliveries continue the numbers.
    /// </summary>
    public async Task<int> RemoveBeforeAsync(DateTimeOffset createdBefore, CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        return await context.ConversationDeliveries
            .Where(item => item.CreatedAt < createdBefore)
            .ExecuteDeleteAsync(cancellationToken);
    }

    private static AssistantConversationDelivery[] LastPerTarget(IEnumerable<AssistantConversationDelivery> deliveries)
    {
        return deliveries
            .GroupBy(item => (item.ConversationId, item.Channel, item.ActorId))
            .Select(group => group.MaxBy(item => item.Sequence)!)
            .OrderBy(item => item.CreatedAt)
            .ToArray();
    }
}
