using Microsoft.EntityFrameworkCore;
using NewHeap.Platform.AI.Chat.Entities;

namespace NewHeap.Platform.AI.Chat.Persistence;

/// <summary>
/// The subject sets an administrator composed over gateway resources (AO-9): append-only versions, of
/// which the live one is in effect. Every change changes the stamp in the same transaction, so every host
/// reloads the run configuration, and data schedules that name a set read its live version.
/// </summary>
internal sealed partial class NhAssistantRunConfigurationStore
{
    /// <summary>The live versions of every subject set as data, ordered by name.</summary>
    public async Task<IReadOnlyList<AssistantSubjectSetDefinition>> ListLiveSubjectSetsAsync(CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        return await LiveSubjectSetsAsync(context, cancellationToken);
    }

    /// <summary>Every version of one subject set as data, newest first; empty for an unknown name.</summary>
    public async Task<IReadOnlyList<AssistantSubjectSetDefinition>> ListSubjectSetVersionsAsync(string name, CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        return await context.SubjectSetDefinitions
            .AsNoTracking()
            .Where(item => item.Name == name)
            .OrderByDescending(item => item.Version)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// The data triggers in effect, live or candidate, that name a subject set, by set name; a trigger with a
    /// candidate that names the same set counts once.
    /// </summary>
    public async Task<IReadOnlyList<(string Name, string AgentId, string TriggerId)>> ListSubjectSetUsesAsync(CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        var uses = await context.AgentTriggerDefinitions
            .AsNoTracking()
            .Where(item => item.SubjectSetName != null
                           && (item.Status == NhAssistantSkillDefinitionStatuses.Live
                               || item.Status == NhAssistantSkillDefinitionStatuses.Candidate))
            .Select(item => new { item.SubjectSetName, item.AgentId, item.Id })
            .Distinct()
            .ToListAsync(cancellationToken);
        return uses
            .OrderBy(use => use.SubjectSetName, StringComparer.Ordinal)
            .ThenBy(use => use.AgentId, StringComparer.Ordinal)
            .ThenBy(use => use.Id, StringComparer.Ordinal)
            .Select(use => (use.SubjectSetName!, use.AgentId, use.Id))
            .ToArray();
    }

    /// <summary>
    /// Adds the next version of a subject set as data, which becomes its live version at once; the live
    /// version before it becomes history. <paramref name="expectedVersion"/> is the live version the change
    /// was made on, <see langword="null"/> for a new set or one whose versions are all history. Fails with
    /// <see cref="NhAssistantStoreOutcome.Conflict"/> when another version is live by now.
    /// </summary>
    public async Task<NhAssistantStoreResult<AssistantSubjectSetDefinition>> SaveSubjectSetAsync(
        AssistantSubjectSetDefinition set,
        int? expectedVersion,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(set);
        await using var context = contextFactory.CreateDbContext();
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var saved = await SaveSubjectSetAsync(context, set, expectedVersion, cancellationToken);
        if (!saved.Succeeded || !await ChangeStampAsync(context, cancellationToken))
        {
            return NhAssistantStoreResult<AssistantSubjectSetDefinition>.Failed(NhAssistantStoreOutcome.Conflict);
        }

        await transaction.CommitAsync(cancellationToken);
        return saved;
    }

    /// <summary>
    /// The transactional path of <see cref="SaveSubjectSetAsync(AssistantSubjectSetDefinition, int?, CancellationToken)"/>:
    /// saves in <paramref name="context"/>, inside the caller's transaction, without changing the stamp, as an
    /// import of an agent package writes a set with the rest of the package.
    /// </summary>
    internal static async Task<NhAssistantStoreResult<AssistantSubjectSetDefinition>> SaveSubjectSetAsync(
        NhAssistantDbContext context,
        AssistantSubjectSetDefinition set,
        int? expectedVersion,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(set);
        var versions = await context.SubjectSetDefinitions
            .Where(item => item.Name == set.Name)
            .ToListAsync(cancellationToken);
        var live = versions.SingleOrDefault(item => item.Status == NhAssistantSkillDefinitionStatuses.Live);
        if (live?.Version != expectedVersion)
        {
            return NhAssistantStoreResult<AssistantSubjectSetDefinition>.Failed(NhAssistantStoreOutcome.Conflict);
        }

        if (live is not null)
        {
            live.Status = NhAssistantSkillDefinitionStatuses.Superseded;
            live.UpdatedAt = set.CreatedAt;
            live.UpdatedBy = set.CreatedBy;
        }

        set.Version = versions.Count == 0 ? 1 : versions.Max(item => item.Version) + 1;
        set.Status = NhAssistantSkillDefinitionStatuses.Live;
        set.UpdatedAt = set.CreatedAt;
        set.UpdatedBy = set.CreatedBy;
        context.SubjectSetDefinitions.Add(set);
        return await TrySaveAsync(context, cancellationToken)
            ? NhAssistantStoreResult<AssistantSubjectSetDefinition>.Ok(set)
            : NhAssistantStoreResult<AssistantSubjectSetDefinition>.Failed(NhAssistantStoreOutcome.Conflict);
    }

    /// <summary>
    /// Takes a subject set as data out of effect: its live version becomes history, as its earlier versions
    /// are. Fails with <see cref="NhAssistantStoreOutcome.NotFound"/> without a live version, with
    /// <see cref="NhAssistantStoreOutcome.Conflict"/> when <paramref name="expectedVersion"/> is given and
    /// another version is live, and with <see cref="NhAssistantStoreOutcome.Rejected"/> while a data trigger
    /// in effect, live or candidate, names it.
    /// </summary>
    public async Task<NhAssistantStoreResult<AssistantSubjectSetDefinition>> RemoveSubjectSetAsync(
        string name,
        int? expectedVersion,
        string actorId,
        CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var live = await context.SubjectSetDefinitions.SingleOrDefaultAsync(
            item => item.Name == name && item.Status == NhAssistantSkillDefinitionStatuses.Live,
            cancellationToken);
        if (live is null)
        {
            return NhAssistantStoreResult<AssistantSubjectSetDefinition>.Failed(NhAssistantStoreOutcome.NotFound);
        }
        if (expectedVersion is not null && live.Version != expectedVersion)
        {
            return NhAssistantStoreResult<AssistantSubjectSetDefinition>.Failed(NhAssistantStoreOutcome.Conflict);
        }

        var used = await context.AgentTriggerDefinitions.AnyAsync(
            item => item.SubjectSetName == name
                    && (item.Status == NhAssistantSkillDefinitionStatuses.Live
                        || item.Status == NhAssistantSkillDefinitionStatuses.Candidate),
            cancellationToken);
        if (used)
        {
            return NhAssistantStoreResult<AssistantSubjectSetDefinition>.Failed(NhAssistantStoreOutcome.Rejected);
        }

        live.Status = NhAssistantSkillDefinitionStatuses.Superseded;
        live.UpdatedAt = DateTimeOffset.UtcNow;
        live.UpdatedBy = actorId;
        if (!await TrySaveAsync(context, cancellationToken) || !await ChangeStampAsync(context, cancellationToken))
        {
            return NhAssistantStoreResult<AssistantSubjectSetDefinition>.Failed(NhAssistantStoreOutcome.Conflict);
        }

        await transaction.CommitAsync(cancellationToken);
        return NhAssistantStoreResult<AssistantSubjectSetDefinition>.Ok(live);
    }

    private static async Task<IReadOnlyList<AssistantSubjectSetDefinition>> LiveSubjectSetsAsync(
        NhAssistantDbContext context,
        CancellationToken cancellationToken)
    {
        return await context.SubjectSetDefinitions
            .AsNoTracking()
            .Where(item => item.Status == NhAssistantSkillDefinitionStatuses.Live)
            .OrderBy(item => item.Name)
            .ToListAsync(cancellationToken);
    }
}
