using Microsoft.EntityFrameworkCore;
using NewHeap.Platform.AI.Chat.Entities;

namespace NewHeap.Platform.AI.Chat.Persistence;

/// <summary>
/// Persistence of the ratings people give assistant messages in a chat: one record per person and
/// message, which that person may replace or take back.
/// </summary>
internal sealed class NhAssistantMessageFeedbackStore(NhAssistantDbContextFactory contextFactory)
{
    /// <summary>
    /// Stores the rating of one person on one message, replacing what that person said before.
    /// The first record keeps its id and creation time.
    /// </summary>
    public async Task<AssistantMessageFeedback> SaveAsync(
        AssistantMessageFeedback feedback,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(feedback);

        if (await TryReplaceAsync(feedback, cancellationToken) is { } replaced)
        {
            return replaced;
        }

        try
        {
            await using var context = contextFactory.CreateDbContext();
            context.MessageFeedback.Add(feedback);
            await context.SaveChangesAsync(cancellationToken);
            return feedback;
        }
        catch (DbUpdateException)
        {
            // The same person rated the same message at the same moment; the unique index kept one
            // record, which this call now replaces.
            return await TryReplaceAsync(feedback, cancellationToken)
                ?? throw new InvalidOperationException("The message feedback could not be stored.");
        }
    }

    /// <summary>
    /// The ratings <paramref name="authorActorId"/> gave in the conversation, by message.
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, AssistantMessageFeedback>> FindByAuthorAsync(
        Guid conversationId,
        string authorActorId,
        CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        return await context.MessageFeedback
            .AsNoTracking()
            .Where(item => item.ConversationId == conversationId && item.AuthorActorId == authorActorId)
            .ToDictionaryAsync(item => item.MessageId, cancellationToken);
    }

    /// <summary>
    /// Removes the rating of one person on one message and returns it, or <see langword="null"/>
    /// when that person rated nothing there.
    /// </summary>
    public async Task<AssistantMessageFeedback?> RemoveAsync(
        Guid messageId,
        string authorActorId,
        CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        var existing = await context.MessageFeedback
            .AsNoTracking()
            .SingleOrDefaultAsync(
                item => item.MessageId == messageId && item.AuthorActorId == authorActorId,
                cancellationToken);
        if (existing is null)
        {
            return null;
        }

        var removed = await context.MessageFeedback
            .Where(item => item.Id == existing.Id)
            .ExecuteDeleteAsync(cancellationToken);
        // Someone else's request removed it first; this call then withdrew nothing.
        return removed == 0 ? null : existing;
    }

    private async Task<AssistantMessageFeedback?> TryReplaceAsync(
        AssistantMessageFeedback feedback,
        CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        var updated = await context.MessageFeedback
            .Where(item => item.MessageId == feedback.MessageId && item.AuthorActorId == feedback.AuthorActorId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(item => item.AgentVersion, feedback.AgentVersion)
                    .SetProperty(item => item.Rating, feedback.Rating)
                    .SetProperty(item => item.Category, feedback.Category)
                    .SetProperty(item => item.Text, feedback.Text)
                    .SetProperty(item => item.UpdatedAt, feedback.UpdatedAt),
                cancellationToken);
        if (updated == 0)
        {
            return null;
        }

        return await context.MessageFeedback
            .AsNoTracking()
            .SingleAsync(
                item => item.MessageId == feedback.MessageId && item.AuthorActorId == feedback.AuthorActorId,
                cancellationToken);
    }
}
