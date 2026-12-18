using Microsoft.EntityFrameworkCore;
using NewHeap.Platform.AI.Chat.Entities;

namespace NewHeap.Platform.AI.Chat.Persistence;

/// <summary>
/// The append-only versions of the switches that let an agent run a tool without approval (FB82). Every
/// read goes to the database, so switching off takes effect for the next call on every host.
/// </summary>
internal sealed class NhAssistantWithoutApprovalStore(NhAssistantDbContextFactory contextFactory)
{
    /// <summary>
    /// The switch in effect for the agent and the tool: its highest version, or <see langword="null"/>
    /// when nobody ever switched it.
    /// </summary>
    public async Task<AssistantAgentToolSwitch?> FindCurrentAsync(
        string agentId,
        string toolId,
        CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        return await context.AgentToolSwitches
            .AsNoTracking()
            .Where(item => item.AgentId == agentId && item.ToolId == toolId)
            .OrderByDescending(item => item.Version)
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// The switches in effect for every tool of the agent that was ever switched.
    /// </summary>
    public async Task<IReadOnlyList<AssistantAgentToolSwitch>> GetCurrentAsync(
        string agentId,
        CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        return await context.AgentToolSwitches
            .AsNoTracking()
            .Where(item => item.AgentId == agentId
                && !context.AgentToolSwitches.Any(newer => newer.AgentId == item.AgentId
                    && newer.ToolId == item.ToolId
                    && newer.Version > item.Version))
            .OrderBy(item => item.ToolId)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// The switches in effect that are not off, of every agent or of one agent and one tool, by agent and tool.
    /// </summary>
    public async Task<IReadOnlyList<AssistantAgentToolSwitch>> GetCurrentNotOffAsync(
        string? agentId,
        string? toolId,
        CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        var current = context.AgentToolSwitches
            .AsNoTracking()
            .Where(item => !context.AgentToolSwitches.Any(newer => newer.AgentId == item.AgentId
                && newer.ToolId == item.ToolId
                && newer.Version > item.Version));
        if (agentId is not null)
        {
            current = current.Where(item => item.AgentId == agentId);
        }
        if (toolId is not null)
        {
            current = current.Where(item => item.ToolId == toolId);
        }

        return await current
            .Where(item => item.Mode != NhAssistantWithoutApprovalModes.Off)
            .OrderBy(item => item.AgentId)
            .ThenBy(item => item.ToolId)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Every version of the agent's switch for the tool, newest first.
    /// </summary>
    public async Task<IReadOnlyList<AssistantAgentToolSwitch>> GetVersionsAsync(
        string agentId,
        string toolId,
        CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        return await context.AgentToolSwitches
            .AsNoTracking()
            .Where(item => item.AgentId == agentId && item.ToolId == toolId)
            .OrderByDescending(item => item.Version)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Stores the next version; <see langword="false"/> when another change wrote that version first.
    /// </summary>
    public async Task<bool> AddAsync(AssistantAgentToolSwitch version, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(version);
        await using var context = contextFactory.CreateDbContext();
        context.AgentToolSwitches.Add(version);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            // The unique version per agent and tool: someone else switched in between. Any other
            // failure, such as an agent that is gone, is no conflict.
            if (await VersionExistsAsync(version, cancellationToken))
            {
                return false;
            }

            throw;
        }
    }

    private async Task<bool> VersionExistsAsync(AssistantAgentToolSwitch version, CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        return await context.AgentToolSwitches.AnyAsync(
            item => item.AgentId == version.AgentId && item.ToolId == version.ToolId && item.Version == version.Version,
            cancellationToken);
    }

    /// <summary>
    /// The version <paramref name="version"/> of the agent's switch for the tool, or <see langword="null"/>.
    /// </summary>
    public async Task<AssistantAgentToolSwitch?> FindVersionAsync(
        string agentId,
        string toolId,
        int version,
        CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        return await context.AgentToolSwitches
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.AgentId == agentId && item.ToolId == toolId && item.Version == version, cancellationToken);
    }

    /// <summary>
    /// Takes the next number of the run's day for its agent and tool and stores the run, unless the day
    /// already counts <paramref name="maxPerDay"/> runs; <see langword="false"/> then, and nothing is stored.
    /// The count and the highest number are read together, and the number is unique per agent, tool and
    /// day, so two hosts that take a run at once never exceed the maximum: the one that loses the number
    /// counts again.
    /// </summary>
    public async Task<bool> ReserveRunAsync(
        AssistantWithoutApprovalRun run,
        int? maxPerDay,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(run);
        for (var attempt = 0; attempt < MaxReserveAttempts; attempt++)
        {
            await using var context = contextFactory.CreateDbContext();
            var day = await context.WithoutApprovalRuns
                .AsNoTracking()
                .Where(item => item.AgentId == run.AgentId && item.ToolId == run.ToolId && item.Day == run.Day)
                .GroupBy(item => 1)
                .Select(group => new { Count = group.Count(), Highest = group.Max(item => item.Number) })
                .FirstOrDefaultAsync(cancellationToken);
            if (maxPerDay is { } maximum && (day?.Count ?? 0) >= maximum)
            {
                return false;
            }

            run.Number = (day?.Highest ?? 0) + 1;
            context.WithoutApprovalRuns.Add(run);
            try
            {
                await context.SaveChangesAsync(cancellationToken);
                return true;
            }
            catch (DbUpdateException)
            {
                // Another host took the number first; any other failure is no conflict.
                if (!await RunNumberExistsAsync(run, cancellationToken))
                {
                    throw;
                }
            }
        }

        throw new InvalidOperationException(
            $"No run without approval could be numbered for agent '{run.AgentId}' and tool '{run.ToolId}' after {MaxReserveAttempts} attempts.");
    }

    /// <summary>
    /// Removes a run that did not happen after all, such as a proposal the switch was to approve that
    /// could not be recorded, so it does not count toward the day.
    /// </summary>
    public async Task ReleaseRunAsync(Guid runId, CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        await context.WithoutApprovalRuns
            .Where(item => item.Id == runId)
            .ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>
    /// Links a run to the proposal the switch approved for it.
    /// </summary>
    public async Task LinkApprovalAsync(Guid runId, Guid approvalId, CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        await context.WithoutApprovalRuns
            .Where(item => item.Id == runId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.ApprovalId, approvalId), cancellationToken);
    }

    /// <summary>
    /// Records how a run ended; <see langword="null"/> when the run is unknown or already ended the same way.
    /// </summary>
    public async Task<AssistantWithoutApprovalRun?> CloseRunAsync(
        Guid runId,
        string outcome,
        string? code,
        DateTimeOffset closedAt,
        CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        var run = await context.WithoutApprovalRuns.FirstOrDefaultAsync(item => item.Id == runId, cancellationToken);
        if (run is null || (run.Outcome == outcome && run.OutcomeCode == code))
        {
            return null;
        }

        run.Outcome = outcome;
        run.OutcomeCode = code;
        run.ClosedAt = closedAt;
        await context.SaveChangesAsync(cancellationToken);
        return run;
    }

    /// <summary>
    /// The run of the proposal a switch approved, or <see langword="null"/>.
    /// </summary>
    public async Task<AssistantWithoutApprovalRun?> FindRunByApprovalAsync(Guid approvalId, CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        return await context.WithoutApprovalRuns
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.ApprovalId == approvalId, cancellationToken);
    }

    /// <summary>
    /// How many runs of the agent and the tool count for <paramref name="day"/>.
    /// </summary>
    public async Task<int> CountRunsAsync(string agentId, string toolId, DateOnly day, CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        return await context.WithoutApprovalRuns
            .AsNoTracking()
            .CountAsync(item => item.AgentId == agentId && item.ToolId == toolId && item.Day == day, cancellationToken);
    }

    /// <summary>
    /// The runs of every tool of the agent that count for <paramref name="day"/>, by tool.
    /// </summary>
    public async Task<IReadOnlyDictionary<string, int>> CountRunsOfAgentAsync(string agentId, DateOnly day, CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        var counts = await context.WithoutApprovalRuns
            .AsNoTracking()
            .Where(item => item.AgentId == agentId && item.Day == day)
            .GroupBy(item => item.ToolId)
            .Select(group => new { ToolId = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);
        return counts.ToDictionary(item => item.ToolId, item => item.Count, StringComparer.Ordinal);
    }

    /// <summary>
    /// How many runs that version <paramref name="switchVersion"/> of the switch let through ended failed,
    /// stale or uncertain since <paramref name="since"/>, on the application's clock.
    /// </summary>
    public async Task<int> CountFailuresAsync(
        string agentId,
        string toolId,
        int switchVersion,
        DateTimeOffset since,
        CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        return await context.WithoutApprovalRuns
            .AsNoTracking()
            .CountAsync(
                item => item.AgentId == agentId
                    && item.ToolId == toolId
                    && item.SwitchVersion == switchVersion
                    && item.ClosedAt != null
                    && item.ClosedAt >= since
                    && (item.Outcome == NhAssistantWithoutApprovalOutcomes.Failed
                        || item.Outcome == NhAssistantWithoutApprovalOutcomes.Stale
                        || item.Outcome == NhAssistantWithoutApprovalOutcomes.Uncertain),
                cancellationToken);
    }

    /// <summary>
    /// The runs of the period's days, newest first, at most <paramref name="take"/>, optionally of one
    /// agent and one tool.
    /// </summary>
    public async Task<IReadOnlyList<AssistantWithoutApprovalRun>> GetRunsAsync(
        DateOnly from,
        DateOnly to,
        string? agentId,
        string? toolId,
        int take,
        CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        var runs = context.WithoutApprovalRuns
            .AsNoTracking()
            .Where(item => item.Day >= from && item.Day <= to);
        if (agentId is not null)
        {
            runs = runs.Where(item => item.AgentId == agentId);
        }
        if (toolId is not null)
        {
            runs = runs.Where(item => item.ToolId == toolId);
        }

        return await runs
            .OrderByDescending(item => item.RanAt)
            .ThenByDescending(item => item.Number)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// The counts of the period's runs per agent, tool, day and outcome, optionally of one agent and one tool.
    /// </summary>
    public async Task<IReadOnlyList<NhAssistantWithoutApprovalDayCount>> CountDaysAsync(
        DateOnly from,
        DateOnly to,
        string? agentId,
        string? toolId,
        CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        var runs = context.WithoutApprovalRuns
            .AsNoTracking()
            .Where(item => item.Day >= from && item.Day <= to);
        if (agentId is not null)
        {
            runs = runs.Where(item => item.AgentId == agentId);
        }
        if (toolId is not null)
        {
            runs = runs.Where(item => item.ToolId == toolId);
        }

        return await runs
            .GroupBy(item => new { item.AgentId, item.ToolId, item.Day, item.Outcome })
            .Select(group => new NhAssistantWithoutApprovalDayCount(
                group.Key.AgentId,
                group.Key.ToolId,
                group.Key.Day,
                group.Key.Outcome,
                group.Count()))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// The versions the platform set itself within the period, such as switches that fell back to
    /// shadow, newest first, optionally of one agent and one tool.
    /// </summary>
    public async Task<IReadOnlyList<AssistantAgentToolSwitch>> GetPlatformVersionsAsync(
        DateTimeOffset from,
        DateTimeOffset to,
        string? agentId,
        string? toolId,
        CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        var versions = context.AgentToolSwitches
            .AsNoTracking()
            .Where(item => item.ReasonCode != null && item.ChangedAt >= from && item.ChangedAt < to);
        if (agentId is not null)
        {
            versions = versions.Where(item => item.AgentId == agentId);
        }
        if (toolId is not null)
        {
            versions = versions.Where(item => item.ToolId == toolId);
        }

        return await versions
            .OrderByDescending(item => item.ChangedAt)
            .ThenByDescending(item => item.Version)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// The versions of the switches written within the period, newest first, at most <paramref name="take"/>, each
    /// with the mode and daily maximum of the version before it (AO-30): read from the append-only versions in one
    /// query that joins every version to its predecessor, optionally of one agent and one tool.
    /// </summary>
    public async Task<IReadOnlyList<NhAssistantWithoutApprovalSwitchChange>> GetChangesAsync(
        DateTimeOffset from,
        DateTimeOffset to,
        string? agentId,
        string? toolId,
        int take,
        CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        var versions = context.AgentToolSwitches
            .AsNoTracking()
            .Where(item => item.ChangedAt >= from && item.ChangedAt < to);
        if (agentId is not null)
        {
            versions = versions.Where(item => item.AgentId == agentId);
        }
        if (toolId is not null)
        {
            versions = versions.Where(item => item.ToolId == toolId);
        }

        var changes =
            from version in versions
            join previous in context.AgentToolSwitches.AsNoTracking()
                on new { version.AgentId, version.ToolId, Version = version.Version - 1 }
                equals new { previous.AgentId, previous.ToolId, previous.Version } into before
            from previous in before.DefaultIfEmpty()
            orderby version.ChangedAt descending, version.Version descending, version.AgentId, version.ToolId
            select new NhAssistantWithoutApprovalSwitchChange(
                version.AgentId,
                version.ToolId,
                version.Version,
                version.Mode,
                previous == null ? null : previous.Mode,
                version.ChangedBy,
                version.ChangedAt,
                version.ReasonCode,
                version.Reason,
                version.MaxRunsPerDay,
                previous == null ? null : previous.MaxRunsPerDay);
        return await changes.Take(take).ToListAsync(cancellationToken);
    }

    private const int MaxReserveAttempts = 8;

    private async Task<bool> RunNumberExistsAsync(AssistantWithoutApprovalRun run, CancellationToken cancellationToken)
    {
        await using var context = contextFactory.CreateDbContext();
        return await context.WithoutApprovalRuns.AnyAsync(
            item => item.AgentId == run.AgentId && item.ToolId == run.ToolId && item.Day == run.Day && item.Number == run.Number,
            cancellationToken);
    }
}

/// <summary>
/// How many runs without approval of one agent and one tool ended one way on one day.
/// </summary>
internal sealed record NhAssistantWithoutApprovalDayCount(string AgentId, string ToolId, DateOnly Day, string Outcome, int Count);

/// <summary>
/// One version of a switch with the version before it (AO-30): what it changed from and to, by whom and when.
/// </summary>
/// <param name="PreviousMode">The mode of the version before; <see langword="null"/> for the first version.</param>
/// <param name="PreviousMaxRunsPerDay">The daily maximum of the version before.</param>
internal sealed record NhAssistantWithoutApprovalSwitchChange(
    string AgentId,
    string ToolId,
    int Version,
    string Mode,
    string? PreviousMode,
    string ChangedBy,
    DateTimeOffset ChangedAt,
    string? ReasonCode,
    string? Reason,
    int? MaxRunsPerDay,
    int? PreviousMaxRunsPerDay);
