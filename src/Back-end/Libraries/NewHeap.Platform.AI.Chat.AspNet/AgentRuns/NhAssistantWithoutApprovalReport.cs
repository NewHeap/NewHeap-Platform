using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Governance;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.Chat.AspNet.AgentRuns;

/// <summary>
/// What ran without approval across agents (AO-5, the data of the view "Ran on its own" of AO-12): per
/// agent, tool and day the runs a live switch let through with their outcomes, the newest runs with the
/// version of the switch that let each run, the switches that are not off with their daily maximum in
/// effect, the switches the platform returned to shadow and why, and the history of the switches in the period:
/// every version that put one live, raised it to shadow, lowered it or let it fall back, by whom and when (AO-30).
/// Runs count on the application's clock
/// (UTC dates). It reads only; <c>GET admin/without-approval/report</c> serves it behind the administration
/// policy, which the view "Ran on its own" of <c>nh-assistant-admin</c> reads.
/// </summary>
public interface INhAssistantWithoutApprovalReport
{
    /// <summary>
    /// The report of the query's period: the last 30 days up to today by default, at most 366 days. Fails
    /// with the field errors <c>from</c> (after <c>to</c>, or a period longer than 366 days) and
    /// <c>maxRuns</c> (outside 1 to 1,000).
    /// </summary>
    Task<TaskResult<NhAssistantWithoutApprovalReportDto>> GetAsync(
        NhAssistantWithoutApprovalReportQuery query,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// The period and filters of <see cref="INhAssistantWithoutApprovalReport.GetAsync"/>.
/// </summary>
/// <param name="From">The first day, on the application's clock; 29 days before <paramref name="To"/> by default.</param>
/// <param name="To">The last day; today by default.</param>
public sealed record NhAssistantWithoutApprovalReportQuery(DateOnly? From = null, DateOnly? To = null)
{
    /// <summary>The most runs a report lists.</summary>
    public const int MaxRunsLimit = 1_000;

    /// <summary>The longest period in days.</summary>
    public const int MaxDays = 366;

    /// <summary>Only this agent's runs and switches.</summary>
    public string? AgentId { get; init; }

    /// <summary>Only this tool's runs and switches.</summary>
    public string? ToolId { get; init; }

    /// <summary>How many of the newest runs the report lists, from 1 to <see cref="MaxRunsLimit"/>; 200 by default.</summary>
    public int MaxRuns { get; init; } = 200;

    /// <summary>The most changes of the switches a report lists (AO-30), the newest first.</summary>
    public const int MaxChanges = 500;
}

/// <summary>
/// What ran without approval in a period.
/// </summary>
/// <param name="Setting">The application's setting in effect now.</param>
/// <param name="From">The first day of the period.</param>
/// <param name="To">The last day of the period.</param>
/// <param name="Days">Per agent, tool and day the runs and how they ended, by day, agent and tool.</param>
/// <param name="Runs">The newest runs, newest first.</param>
/// <param name="RunsTruncated">Whether the period had more runs than <see cref="Runs"/> lists.</param>
/// <param name="Switches">The switches that are not off now, with their daily maximum in effect.</param>
/// <param name="Fallbacks">The switches the platform returned to shadow within the period, newest first.</param>
public sealed record NhAssistantWithoutApprovalReportDto(
    NhAssistantWithoutApprovalSettingDto Setting,
    DateOnly From,
    DateOnly To,
    IReadOnlyList<NhAssistantWithoutApprovalDayDto> Days,
    IReadOnlyList<NhAssistantWithoutApprovalRunDto> Runs,
    bool RunsTruncated,
    IReadOnlyList<NhAssistantWithoutApprovalReportSwitchDto> Switches,
    IReadOnlyList<NhAssistantWithoutApprovalFallbackDto> Fallbacks)
{
    /// <summary>
    /// The history of the switches in the period (AO-30): every version written within it, newest first, at most
    /// <see cref="NhAssistantWithoutApprovalReportQuery.MaxChanges"/>, with what it changed from and to, by whom
    /// and when; read from the switches' append-only versions.
    /// </summary>
    public IReadOnlyList<NhAssistantWithoutApprovalSwitchChangeDto> Changes { get; init; } = [];

    /// <summary>Whether the period had more changes than <see cref="Changes"/> lists.</summary>
    public bool ChangesTruncated { get; init; }
}

/// <summary>
/// The runs without approval of one agent and one tool on one day and how they ended
/// (<see cref="NhAssistantWithoutApprovalOutcomes"/>).
/// </summary>
public sealed record NhAssistantWithoutApprovalDayDto(
    string AgentId,
    string ToolId,
    DateOnly Day,
    int Runs,
    int Succeeded,
    int Failed,
    int Stale,
    int Uncertain,
    int Refused,
    int Pending);

/// <summary>
/// One run without approval: a call a live switch let run, or a proposal of a tool the application executes
/// that it approved.
/// </summary>
/// <param name="Number">The run's number on its day for the agent and the tool, from 1.</param>
/// <param name="SwitchVersion">The version of the switch that let it run.</param>
/// <param name="Source"><c>model</c>, <c>rule-script</c> or <c>rule</c> (<see cref="NhAssistantWithoutApprovalSources"/>).</param>
/// <param name="Outcome">How it ended (<see cref="NhAssistantWithoutApprovalOutcomes"/>).</param>
/// <param name="OutcomeCode">The failure code, or the application's code of its report.</param>
public sealed record NhAssistantWithoutApprovalRunDto(
    Guid Id,
    string AgentId,
    string ToolId,
    DateOnly Day,
    int Number,
    int SwitchVersion,
    string Source,
    bool ExecutedByApplication,
    DateTimeOffset RanAt,
    string Outcome,
    string? OutcomeCode,
    DateTimeOffset? ClosedAt)
{
    /// <summary>The agent's thread of the call.</summary>
    public Guid ConversationId { get; init; }

    /// <summary>The call's tool invocation.</summary>
    public Guid InvocationId { get; init; }

    /// <summary>The proposal the switch approved, for a tool the application executes.</summary>
    public Guid? ApprovalId { get; init; }

    /// <summary>The agent run of the call.</summary>
    public Guid? RunId { get; init; }

    /// <summary>The hash of the live rule script version whose write it was.</summary>
    public string? RuleScriptHash { get; init; }

    /// <summary>The number of that rule script version.</summary>
    public int? RuleScriptVersion { get; init; }
}

/// <summary>
/// A switch that is not off, as stored: <paramref name="SetMode"/> is the mode it was set to, which the
/// application's setting, a changed contract or a changed rule script may make read lower
/// (<see cref="INhAssistantWithoutApprovalSwitches.GetAsync"/> says how it reads).
/// </summary>
/// <param name="MaxRunsPerDayInEffect">The lower of the administrator's and the application's daily maximum.</param>
/// <param name="ReasonCode">Why the platform set the version itself, such as <c>repeated-failures</c>.</param>
public sealed record NhAssistantWithoutApprovalReportSwitchDto(
    string AgentId,
    string ToolId,
    int Version,
    string SetMode,
    string ChangedBy,
    DateTimeOffset ChangedAt,
    int? MaxRunsPerDayInEffect,
    string? ReasonCode);

/// <summary>
/// A switch the platform returned to shadow by itself (AO-5).
/// </summary>
/// <param name="Version">The version the fallback wrote.</param>
/// <param name="ReasonCode">Why: <c>repeated-failures</c> (<see cref="NhAssistantWithoutApprovalReasons"/>).</param>
/// <param name="At">When, on the application's clock.</param>
/// <param name="LiveVersion">The live version it replaced.</param>
public sealed record NhAssistantWithoutApprovalFallbackDto(
    string AgentId,
    string ToolId,
    int Version,
    string ReasonCode,
    DateTimeOffset At,
    int LiveVersion);

/// <summary>
/// One version of a switch in the period (AO-30): what it did (<see cref="NhAssistantWithoutApprovalChangeKinds"/>:
/// <c>went-live</c>, <c>raised-to-shadow</c>, <c>lowered</c>, <c>fell-back</c> or <c>changed</c>), from which mode to
/// which, by whom and when.
/// </summary>
/// <param name="Version">The version written.</param>
/// <param name="Kind">What the version did.</param>
/// <param name="FromMode">The mode of the version before it, <c>off</c> for the first version.</param>
/// <param name="ToMode">The mode it set: <c>off</c>, <c>shadow</c> or <c>live</c>.</param>
/// <param name="ChangedBy">Who wrote it: a person's or the application's actor, <c>assistant-system</c> for the platform.</param>
/// <param name="ChangedAt">When, on the application's clock.</param>
public sealed record NhAssistantWithoutApprovalSwitchChangeDto(
    string AgentId,
    string ToolId,
    int Version,
    string Kind,
    string FromMode,
    string ToMode,
    string ChangedBy,
    DateTimeOffset ChangedAt)
{
    /// <summary>
    /// Why the platform wrote the version itself, such as <c>repeated-failures</c>
    /// (<see cref="NhAssistantWithoutApprovalReasons"/>); <see langword="null"/> for a person's or the application's.
    /// </summary>
    public string? ReasonCode { get; init; }

    /// <summary>The reason given with the version, as the switch's versions show it.</summary>
    public string? Reason { get; init; }

    /// <summary>The administrator's daily maximum the version set; <see langword="null"/> without one.</summary>
    public int? MaxRunsPerDay { get; init; }

    /// <summary>The administrator's daily maximum of the version before it.</summary>
    public int? PreviousMaxRunsPerDay { get; init; }
}

internal sealed class NhAssistantWithoutApprovalReportService(
    NhAssistantWithoutApprovalStore store,
    NhAssistantWithoutApprovalRuns runs) : INhAssistantWithoutApprovalReport
{
    public async Task<TaskResult<NhAssistantWithoutApprovalReportDto>> GetAsync(
        NhAssistantWithoutApprovalReportQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var to = query.To ?? runs.Today;
        var from = query.From ?? to.AddDays(-29);
        if (from > to || to.DayNumber - from.DayNumber >= NhAssistantWithoutApprovalReportQuery.MaxDays)
        {
            return TaskResult<NhAssistantWithoutApprovalReportDto>.Failed(NhAssistantValidationErrors.Failed("from", NhAssistantFieldErrors.Invalid));
        }
        if (query.MaxRuns is < 1 or > NhAssistantWithoutApprovalReportQuery.MaxRunsLimit)
        {
            return TaskResult<NhAssistantWithoutApprovalReportDto>.Failed(NhAssistantValidationErrors.Failed("maxRuns", NhAssistantFieldErrors.Invalid));
        }

        var setting = await runs.InEffectAsync(cancellationToken);
        var counts = await store.CountDaysAsync(from, to, query.AgentId, query.ToolId, cancellationToken);
        var days = counts
            .GroupBy(item => (item.AgentId, item.ToolId, item.Day))
            .Select(group => new NhAssistantWithoutApprovalDayDto(
                group.Key.AgentId,
                group.Key.ToolId,
                group.Key.Day,
                group.Sum(item => item.Count),
                CountOf(group, NhAssistantWithoutApprovalOutcomes.Succeeded),
                CountOf(group, NhAssistantWithoutApprovalOutcomes.Failed),
                CountOf(group, NhAssistantWithoutApprovalOutcomes.Stale),
                CountOf(group, NhAssistantWithoutApprovalOutcomes.Uncertain),
                CountOf(group, NhAssistantWithoutApprovalOutcomes.Refused),
                CountOf(group, NhAssistantWithoutApprovalOutcomes.Pending)))
            .OrderByDescending(item => item.Day)
            .ThenBy(item => item.AgentId, StringComparer.Ordinal)
            .ThenBy(item => item.ToolId, StringComparer.Ordinal)
            .ToArray();
        var listed = await store.GetRunsAsync(from, to, query.AgentId, query.ToolId, query.MaxRuns + 1, cancellationToken);
        var switches = await store.GetCurrentNotOffAsync(query.AgentId, query.ToolId, cancellationToken);
        var periodStart = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var periodEnd = new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var fallbacks = await store.GetPlatformVersionsAsync(periodStart, periodEnd, query.AgentId, query.ToolId, cancellationToken);
        var changes = await store.GetChangesAsync(
            periodStart,
            periodEnd,
            query.AgentId,
            query.ToolId,
            NhAssistantWithoutApprovalReportQuery.MaxChanges + 1,
            cancellationToken);
        return TaskResult<NhAssistantWithoutApprovalReportDto>.Succeeded(new NhAssistantWithoutApprovalReportDto(
            NhAssistantWithoutApprovalSettingDto.Of(setting),
            from,
            to,
            days,
            listed.Take(query.MaxRuns).Select(ToDto).ToArray(),
            listed.Count > query.MaxRuns,
            switches
                .Select(item => new NhAssistantWithoutApprovalReportSwitchDto(
                    item.AgentId,
                    item.ToolId,
                    item.Version,
                    item.Mode,
                    item.ChangedBy,
                    item.ChangedAt,
                    setting.MaxRunsPerDayWith(item.MaxRunsPerDay),
                    item.ReasonCode))
                .ToArray(),
            fallbacks
                .Where(item => item.ReasonCode is not null)
                .Select(item => new NhAssistantWithoutApprovalFallbackDto(
                    item.AgentId,
                    item.ToolId,
                    item.Version,
                    item.ReasonCode!,
                    item.ChangedAt,
                    item.Version - 1))
                .ToArray())
        {
            Changes = changes.Take(NhAssistantWithoutApprovalReportQuery.MaxChanges).Select(ToDto).ToArray(),
            ChangesTruncated = changes.Count > NhAssistantWithoutApprovalReportQuery.MaxChanges
        });
    }

    private static NhAssistantWithoutApprovalSwitchChangeDto ToDto(NhAssistantWithoutApprovalSwitchChange change)
    {
        return new NhAssistantWithoutApprovalSwitchChangeDto(
            change.AgentId,
            change.ToolId,
            change.Version,
            NhAssistantWithoutApprovalChangeKinds.Of(change.PreviousMode, change.Mode, change.ReasonCode),
            change.PreviousMode ?? NhAssistantWithoutApprovalModes.Off,
            change.Mode,
            change.ChangedBy,
            change.ChangedAt)
        {
            ReasonCode = change.ReasonCode,
            Reason = change.Reason,
            MaxRunsPerDay = change.MaxRunsPerDay,
            PreviousMaxRunsPerDay = change.PreviousMaxRunsPerDay
        };
    }

    private static int CountOf(IEnumerable<NhAssistantWithoutApprovalDayCount> counts, string outcome)
    {
        return counts.Where(item => item.Outcome == outcome).Sum(item => item.Count);
    }

    private static NhAssistantWithoutApprovalRunDto ToDto(AssistantWithoutApprovalRun run)
    {
        return new NhAssistantWithoutApprovalRunDto(
            run.Id,
            run.AgentId,
            run.ToolId,
            run.Day,
            run.Number,
            run.SwitchVersion,
            run.Source,
            run.ExecutedByApplication,
            run.RanAt,
            run.Outcome,
            run.OutcomeCode,
            run.ClosedAt)
        {
            ConversationId = run.ConversationId,
            InvocationId = run.InvocationId,
            ApprovalId = run.ApprovalId,
            RunId = run.RunId,
            RuleScriptHash = run.RuleScriptHash,
            RuleScriptVersion = run.RuleScriptVersion
        };
    }
}
