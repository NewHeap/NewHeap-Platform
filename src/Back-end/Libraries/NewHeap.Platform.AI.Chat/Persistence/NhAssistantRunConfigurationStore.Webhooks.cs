using Microsoft.EntityFrameworkCore;
using NewHeap.Platform.AI.Chat.Entities;

namespace NewHeap.Platform.AI.Chat.Persistence;

/// <summary>
/// What became of a verified call of a webhook trigger defined as data when its delivery was recorded.
/// </summary>
internal enum NhAssistantWebhookDeliveryOutcome
{
    /// <summary>The delivery is new and within the limit; it fires.</summary>
    Recorded = 0,

    /// <summary>The trigger accepted the delivery id before.</summary>
    Replayed = 1,

    /// <summary>The trigger reached its calls of the last minute.</summary>
    RateLimited = 2
}

/// <summary>
/// The secrets and the recent deliveries of webhook triggers defined as data (AO-10). The secret is stored
/// protected; this store never sees the plain text.
/// </summary>
internal sealed partial class NhAssistantRunConfigurationStore
{
    /// <summary>
    /// The secret of a webhook trigger, or <see langword="null"/> when the trigger has none.
    /// </summary>
    public async Task<AssistantAgentWebhookSecret?> FindWebhookSecretAsync(string triggerId, CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        return await context.AgentWebhookSecrets
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.TriggerId == triggerId, cancellationToken);
    }

    /// <summary>
    /// The secrets of the given triggers, by trigger id, for the administration's view of them: whether one
    /// waits to be fetched and when it was rotated, never the secret itself.
    /// </summary>
    public async Task<IReadOnlyDictionary<string, AssistantAgentWebhookSecret>> ListWebhookSecretsAsync(
        IReadOnlyCollection<string> triggerIds,
        CancellationToken cancellationToken)
    {
        if (triggerIds.Count == 0)
        {
            return new Dictionary<string, AssistantAgentWebhookSecret>(StringComparer.Ordinal);
        }

        await using var context = contextFactory.CreateDbContext();
        var rows = await context.AgentWebhookSecrets
            .AsNoTracking()
            .Where(item => triggerIds.Contains(item.TriggerId))
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(item => item.TriggerId, StringComparer.Ordinal);
    }

    /// <summary>
    /// Marks the secret of <paramref name="triggerId"/> fetched, when it is the version
    /// <paramref name="concurrencyStamp"/> read and still waits to be fetched. Returns whether this call
    /// gave it out: of two fetches at once, one does.
    /// </summary>
    public async Task<bool> MarkWebhookSecretFetchedAsync(
        string triggerId,
        Guid concurrencyStamp,
        string actorId,
        DateTimeOffset fetchedAt,
        CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        var stamp = Guid.NewGuid();
        var changed = await context.AgentWebhookSecrets
            .Where(item => item.TriggerId == triggerId
                           && item.ConcurrencyStamp == concurrencyStamp
                           && item.FetchedAt == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(item => item.FetchedAt, fetchedAt)
                    .SetProperty(item => item.FetchedBy, actorId)
                    .SetProperty(item => item.ConcurrencyStamp, stamp),
                cancellationToken);
        return changed == 1;
    }

    /// <summary>
    /// Replaces the secret of <paramref name="triggerId"/> with <paramref name="protectedSecret"/>, which the
    /// rotation gives out at once, when it is the version <paramref name="concurrencyStamp"/> read. The secret
    /// it replaces verifies calls until <paramref name="previousValidUntil"/>, or no longer when that is not
    /// after <paramref name="rotatedAt"/>. Returns the secret in effect, or <see langword="null"/> when it
    /// changed in the meantime.
    /// </summary>
    public async Task<AssistantAgentWebhookSecret?> RotateWebhookSecretAsync(
        string triggerId,
        Guid concurrencyStamp,
        string protectedSecret,
        DateTimeOffset previousValidUntil,
        string actorId,
        DateTimeOffset rotatedAt,
        CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        var row = await context.AgentWebhookSecrets.SingleOrDefaultAsync(item => item.TriggerId == triggerId, cancellationToken);
        if (row is null || row.ConcurrencyStamp != concurrencyStamp)
        {
            return null;
        }

        var keepsPrevious = previousValidUntil > rotatedAt;
        row.PreviousProtectedSecret = keepsPrevious ? row.ProtectedSecret : null;
        row.PreviousValidUntil = keepsPrevious ? previousValidUntil : null;
        row.ProtectedSecret = protectedSecret;
        row.CreatedAt = rotatedAt;
        row.CreatedBy = actorId;
        // A rotation gives the new secret out at once.
        row.FetchedAt = rotatedAt;
        row.FetchedBy = actorId;
        row.RotatedAt = rotatedAt;
        row.ConcurrencyStamp = Guid.NewGuid();
        return await TrySaveAsync(context, cancellationToken) ? row : null;
    }

    /// <summary>
    /// Records a verified delivery of <paramref name="triggerId"/>: refused as a replay when the trigger
    /// accepted the delivery id before, and as rate limited when the trigger accepted
    /// <paramref name="maxPerMinute"/> deliveries in the minute before <paramref name="receivedAt"/>. A
    /// refused delivery is not recorded. Deliveries older than <paramref name="retention"/> are removed
    /// first. Every host that shares the database counts the same deliveries.
    /// </summary>
    public async Task<NhAssistantWebhookDeliveryOutcome> RecordWebhookDeliveryAsync(
        string triggerId,
        string deliveryId,
        DateTimeOffset receivedAt,
        int maxPerMinute,
        TimeSpan retention,
        CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        var expired = receivedAt - retention;
        await context.WebhookDeliveries
            .Where(item => item.TriggerId == triggerId && item.ReceivedAt < expired)
            .ExecuteDeleteAsync(cancellationToken);
        if (await context.WebhookDeliveries.AnyAsync(item => item.TriggerId == triggerId && item.DeliveryId == deliveryId, cancellationToken))
        {
            return NhAssistantWebhookDeliveryOutcome.Replayed;
        }

        var minuteAgo = receivedAt.AddMinutes(-1);
        var lastMinute = await context.WebhookDeliveries
            .CountAsync(item => item.TriggerId == triggerId && item.ReceivedAt > minuteAgo, cancellationToken);
        if (lastMinute >= maxPerMinute)
        {
            return NhAssistantWebhookDeliveryOutcome.RateLimited;
        }

        context.WebhookDeliveries.Add(new AssistantWebhookDelivery
        {
            TriggerId = triggerId,
            DeliveryId = deliveryId,
            ReceivedAt = receivedAt
        });

        // Of two calls with the same delivery id at once, the key lets one through.
        return await TrySaveAsync(context, cancellationToken)
            ? NhAssistantWebhookDeliveryOutcome.Recorded
            : NhAssistantWebhookDeliveryOutcome.Replayed;
    }

    /// <summary>
    /// Keeps the secret of a webhook trigger in the save's transaction: a new trigger gets
    /// <paramref name="secret"/> in place of whatever an earlier trigger of its id left, a new version keeps
    /// the secret the trigger has and gets <paramref name="secret"/> only when it has none.
    /// </summary>
    private static async Task KeepWebhookSecretAsync(
        NhAssistantDbContext context,
        string triggerId,
        bool newTrigger,
        AssistantAgentWebhookSecret secret,
        CancellationToken cancellationToken)
    {
        var existing = await context.AgentWebhookSecrets.SingleOrDefaultAsync(item => item.TriggerId == triggerId, cancellationToken);
        if (existing is null)
        {
            secret.TriggerId = triggerId;
            secret.ConcurrencyStamp = Guid.NewGuid();
            context.AgentWebhookSecrets.Add(secret);
            return;
        }
        if (!newTrigger)
        {
            return;
        }

        // A new trigger never inherits the secret or the deliveries of an earlier trigger of its id.
        existing.ProtectedSecret = secret.ProtectedSecret;
        existing.PreviousProtectedSecret = null;
        existing.PreviousValidUntil = null;
        existing.CreatedAt = secret.CreatedAt;
        existing.CreatedBy = secret.CreatedBy;
        existing.FetchedAt = null;
        existing.FetchedBy = null;
        existing.RotatedAt = null;
        existing.ConcurrencyStamp = Guid.NewGuid();
        await context.WebhookDeliveries.Where(item => item.TriggerId == triggerId).ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>
    /// Removes the secret and the recorded deliveries of a trigger in the removal's transaction.
    /// </summary>
    private static async Task RemoveWebhookSecretAsync(NhAssistantDbContext context, string triggerId, CancellationToken cancellationToken)
    {
        await context.AgentWebhookSecrets.Where(item => item.TriggerId == triggerId).ExecuteDeleteAsync(cancellationToken);
        await context.WebhookDeliveries.Where(item => item.TriggerId == triggerId).ExecuteDeleteAsync(cancellationToken);
    }
}
