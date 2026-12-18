using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Runs;
using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.Chat.AspNet.AgentRuns;

/// <summary>
/// What starts the agents when, across agents (AO-12, the data of the view "Schedule"): every trigger in
/// effect, in code and defined as data, with its agent, skill and source, whether its runs work live or in
/// shadow, a candidate version marked, for an event trigger the event, for a schedule its cron, time zone,
/// subjects and the next tick on the application's clock, for a webhook its address, what keeps it from
/// firing now and the last run it started. It reads the triggers through the registration's snapshot of code
/// and data, the same one every fire reads, so a source it does not know is listed by its name. It reads only;
/// <c>GET admin/schedule</c> serves it behind the administration policy, which the view "Schedule" of
/// <c>nh-assistant-admin</c> reads.
/// </summary>
public interface INhAssistantScheduleReport
{
    /// <summary>
    /// The triggers in effect that match the query, schedules first by their next tick, then the other
    /// sources, at most <see cref="NhAssistantScheduleReportQuery.MaxTriggers"/>, with the number that match.
    /// Fails with the field errors <c>agentId</c> and <c>source</c> (empty or too long), <c>mode</c> (other
    /// than <c>live</c> or <c>shadow</c>) and <c>maxTriggers</c> (outside 1 to 1,000).
    /// </summary>
    Task<TaskResult<NhAssistantScheduleReportDto>> GetAsync(
        NhAssistantScheduleReportQuery query,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// The filters of <see cref="INhAssistantScheduleReport.GetAsync"/>. An agent or a source nothing uses
/// lists nothing.
/// </summary>
public sealed record NhAssistantScheduleReportQuery
{
    /// <summary>The most triggers a report lists.</summary>
    public const int MaxTriggersLimit = 1_000;

    /// <summary>The longest agent id a filter takes, as the runs view.</summary>
    public const int MaxAgentIdLength = 128;

    /// <summary>The longest source a filter takes.</summary>
    public const int MaxSourceLength = 32;

    /// <summary>The value of <see cref="Mode"/> for triggers whose runs work live.</summary>
    public const string LiveMode = "live";

    /// <summary>The value of <see cref="Mode"/> for triggers whose runs work in shadow, candidates included.</summary>
    public const string ShadowMode = "shadow";

    /// <summary>Only this agent's triggers.</summary>
    public string? AgentId { get; init; }

    /// <summary>
    /// Only triggers of this source: <c>event</c>, <c>schedule</c>, <c>webhook</c> or another source by its name.
    /// </summary>
    public string? Source { get; init; }

    /// <summary>
    /// Only triggers whose runs work live (<see cref="LiveMode"/>) or in shadow (<see cref="ShadowMode"/>),
    /// as <see cref="NhAssistantScheduleTriggerDto.Shadow"/> says.
    /// </summary>
    public string? Mode { get; init; }

    /// <summary>How many triggers the report lists, from 1 to <see cref="MaxTriggersLimit"/>; 200 by default.</summary>
    public int MaxTriggers { get; init; } = 200;
}

/// <summary>
/// What starts the agents when.
/// </summary>
/// <param name="Now">The application's clock when the report was read, from which every next tick counts.</param>
/// <param name="RunsSchedules">Whether this host runs the schedules (<c>NewHeap:AI:Assistant:RunSchedules</c>);
/// a host that does not still knows them, and the hosts whose Hangfire servers run them tick at the next tick.</param>
/// <param name="AgentWork">Whether agents work on this host now (<c>Enabled</c> and <c>AgentWork</c>).</param>
/// <param name="Total">How many triggers match the query; <see cref="Triggers"/> lists at most
/// <see cref="NhAssistantScheduleReportQuery.MaxTriggers"/> of them.</param>
/// <param name="Triggers">The triggers, schedules first by their next tick, then by source, agent and id.</param>
public sealed record NhAssistantScheduleReportDto(
    DateTimeOffset Now,
    bool RunsSchedules,
    bool AgentWork,
    int Total,
    IReadOnlyList<NhAssistantScheduleTriggerDto> Triggers)
{
    /// <summary>
    /// How many triggers and candidate versions defined as data are out of effect, for the agent of the query
    /// or all agents: they no longer fit the code, fire nothing and are not listed. The agent's run
    /// configuration says why.
    /// </summary>
    public int OutOfEffect { get; init; }
}

/// <summary>
/// One trigger in effect, or the candidate version of a trigger defined as data, which fires next to it.
/// </summary>
/// <param name="AgentId">The agent the trigger starts.</param>
/// <param name="TriggerId">The trigger's id; a candidate has the id of its trigger.</param>
/// <param name="Source"><c>event</c>, <c>schedule</c>, <c>webhook</c> or another source by its name.</param>
/// <param name="Origin"><c>code</c> for a trigger registered in code, <c>data</c> for one defined as data.</param>
/// <param name="SkillId">The skill its runs work in; <see langword="null"/> lets the agent's rules or triage choose.</param>
/// <param name="Shadow">Whether its runs work in the agent's shadow thread now; <see cref="ShadowReason"/> says why.</param>
/// <param name="Candidate">Whether this is the candidate version of a trigger defined as data, which fires in
/// shadow next to the live version.</param>
/// <param name="Version">The version of a trigger defined as data; <see langword="null"/> for one in code.</param>
public sealed record NhAssistantScheduleTriggerDto(
    string AgentId,
    string TriggerId,
    string Source,
    string Origin,
    string? SkillId,
    bool Shadow,
    bool Candidate,
    int? Version)
{
    /// <summary>
    /// Why its runs work in shadow (<see cref="NhAssistantScheduleShadowReasons"/>): <c>candidate</c>,
    /// <c>trigger</c> (a trigger defined as data in shadow), <c>agent</c> or <c>skill</c>;
    /// <see langword="null"/> when they work live.
    /// </summary>
    public string? ShadowReason { get; init; }

    /// <summary>
    /// What keeps the trigger from firing now (<see cref="NhAssistantScheduleBlocks"/>): agent work off on this
    /// host, its agent switched off in code, stopped, paused or off, or its skill stopped, paused or off;
    /// <see langword="null"/> when it fires. A paused agent or skill lets events wait and skips ticks.
    /// </summary>
    public string? BlockedBy { get; init; }

    /// <summary>
    /// The subject type the trigger names up front: an object type, or <c>nh-system</c> for the whole
    /// application; <see langword="null"/> when only a fire knows it.
    /// </summary>
    public string? SubjectType { get; init; }

    /// <summary>
    /// For an event trigger: the trigger event it is defined on, or for a trigger in code the name its event
    /// type is registered under with <c>AddTriggerEvent</c>, else the event type's name.
    /// </summary>
    public string? Event { get; init; }

    /// <summary>For a schedule: its cron expression, in <see cref="TimeZone"/>.</summary>
    public string? Cron { get; init; }

    /// <summary>For a schedule: the id of its time zone.</summary>
    public string? TimeZone { get; init; }

    /// <summary>
    /// For a schedule defined as data: the subject set it starts the agent for; <see langword="null"/> for one
    /// in code, whose subjects its code reads, and for one that runs for the whole application
    /// (<see cref="SubjectType"/> <c>nh-system</c>).
    /// </summary>
    public string? SubjectSet { get; init; }

    /// <summary>
    /// For a schedule: the next minute it ticks after <see cref="NhAssistantScheduleReportDto.Now"/>, in UTC, as
    /// the hosts that run the schedules compute it; <see langword="null"/> for a cron that never ticks or that
    /// they refuse.
    /// </summary>
    public DateTimeOffset? NextTick { get; init; }

    /// <summary>
    /// For a webhook: its address relative to the assistant's endpoints, <c>triggers/{triggerId}</c>; a
    /// candidate shares the address of its trigger.
    /// </summary>
    public string? WebhookPath { get; init; }

    /// <summary>
    /// For a webhook: its full public address, <c>{PublicBaseUrl}/triggers/{triggerId}</c>, when the host has
    /// <c>NewHeap:AI:Assistant:PublicBaseUrl</c> (AO-25); <see langword="null"/> otherwise.
    /// </summary>
    public string? WebhookAddress { get; init; }

    /// <summary>
    /// The newest run the trigger started for its agent, live or in shadow, and for a candidate the newest run
    /// of this candidate version; <see langword="null"/> before its first run.
    /// </summary>
    public NhAssistantScheduleRunDto? LastRun { get; init; }
}

/// <summary>
/// The newest run a trigger started, to open as the runs view opens a run.
/// </summary>
/// <param name="Status"><c>queued</c>, <c>running</c>, <c>waiting-for-approval</c>, <c>completed</c>,
/// <c>failed</c> or <c>cancelled</c>.</param>
/// <param name="FailureCode">Why it failed or was cancelled.</param>
/// <param name="Shadow">Whether it worked in the agent's shadow thread.</param>
/// <param name="CreatedAt">When the trigger started it.</param>
/// <param name="EndedAt">When it ended; <see langword="null"/> while it works.</param>
public sealed record NhAssistantScheduleRunDto(
    Guid RunId,
    Guid ConversationId,
    string Status,
    string? FailureCode,
    bool Shadow,
    DateTimeOffset CreatedAt,
    DateTimeOffset? EndedAt,
    string SubjectType,
    string SubjectId)
{
    /// <summary>The subject's name as the application describes it; <see langword="null"/> when it has none.</summary>
    public string? SubjectDisplayName { get; init; }

    /// <summary>The proposals the run made.</summary>
    public int ProposalCount { get; init; }

    /// <summary>The version of the trigger defined as data that started it; <see langword="null"/> for one in code.</summary>
    public int? TriggerVersion { get; init; }
}

/// <summary>
/// What keeps a trigger from firing now, as <see cref="NhAssistantScheduleTriggerDto.BlockedBy"/> says it, in
/// the order a fire checks it.
/// </summary>
public static class NhAssistantScheduleBlocks
{
    /// <summary>The assistant is disabled on this host (<c>NewHeap:AI:Assistant:Enabled</c>).</summary>
    public const string AssistantDisabled = "assistant-disabled";

    /// <summary>Agent work is off on this host (<c>NewHeap:AI:Assistant:AgentWork</c>).</summary>
    public const string AgentWorkOff = "agent-work-off";

    /// <summary>The agent no longer exists or has no run configuration.</summary>
    public const string AgentNotFound = "agent-not-found";

    /// <summary>The agent is disabled in code with <c>Enabled(false)</c>.</summary>
    public const string AgentConfiguredOff = "agent-configured-off";

    /// <summary>The agent is stopped: its triggers are refused.</summary>
    public const string AgentStopped = "agent-stopped";

    /// <summary>The agent is paused: its events and webhook calls wait and its schedules skip their ticks.</summary>
    public const string AgentPaused = "agent-paused";

    /// <summary>The agent is switched off: its triggers are ignored and nothing waits.</summary>
    public const string AgentOff = "agent-off";

    /// <summary>The skill the trigger names is stopped.</summary>
    public const string SkillStopped = "skill-stopped";

    /// <summary>The skill the trigger names is paused.</summary>
    public const string SkillPaused = "skill-paused";

    /// <summary>The skill the trigger names is switched off.</summary>
    public const string SkillOff = "skill-off";
}

/// <summary>
/// Why a trigger's runs work in the agent's shadow thread, as <see cref="NhAssistantScheduleTriggerDto.ShadowReason"/>
/// says it.
/// </summary>
public static class NhAssistantScheduleShadowReasons
{
    /// <summary>The candidate version of a trigger defined as data always works in shadow.</summary>
    public const string Candidate = "candidate";

    /// <summary>The trigger defined as data is in shadow.</summary>
    public const string Trigger = "trigger";

    /// <summary>The agent works in shadow, or is a shadow variant.</summary>
    public const string Agent = "agent";

    /// <summary>The skill the trigger names works in shadow.</summary>
    public const string Skill = "skill";
}

/// <summary>
/// Reads the triggers in effect from the registration's snapshot, the agents' states from the catalog and the
/// skills' states from the administration store, and the last runs in one query of the run store.
/// </summary>
internal sealed class NhAssistantScheduleReportService(
    NhAssistantRegistrationState registration,
    NhAssistantRunConfigurations configurations,
    NhAssistantAgentCatalog agents,
    NhAssistantAdminStore admin,
    NhAssistantRunStore runs,
    NhAssistantSubjectAccessService subjects,
    IOptionsMonitor<NhAssistantOptions> assistantOptions,
    IServiceProvider services,
    ILogger<NhAssistantScheduleReportService> logger) : INhAssistantScheduleReport
{
    private const string CodeOrigin = "code";
    private const string DataOrigin = "data";

    private static int _unavailableLogged;

    public async Task<TaskResult<NhAssistantScheduleReportDto>> GetAsync(
        NhAssistantScheduleReportQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var errors = new NhAssistantValidationErrors()
            .Require(query.AgentId is null || IsFilterValue(query.AgentId, NhAssistantScheduleReportQuery.MaxAgentIdLength), "agentId", NhAssistantFieldErrors.Invalid)
            .Require(query.Source is null || IsFilterValue(query.Source, NhAssistantScheduleReportQuery.MaxSourceLength), "source", NhAssistantFieldErrors.Invalid)
            .Require(query.Mode is null or NhAssistantScheduleReportQuery.LiveMode or NhAssistantScheduleReportQuery.ShadowMode, "mode", NhAssistantFieldErrors.Invalid)
            .Require(query.MaxTriggers is >= 1 and <= NhAssistantScheduleReportQuery.MaxTriggersLimit, "maxTriggers", NhAssistantFieldErrors.Invalid);
        if (!errors.IsEmpty)
        {
            return TaskResult<NhAssistantScheduleReportDto>.Failed(errors.ToResult());
        }

        // The data of other hosts is in effect here as it is for a fire.
        await configurations.EnsureCurrentAsync(cancellationToken);
        var now = (services.GetService<TimeProvider>() ?? TimeProvider.System).GetUtcNow();
        var options = assistantOptions.CurrentValue;
        var definitions = registration.Triggers.Values
            .Concat(registration.TriggerCandidates.Values)
            .Where(trigger => query.AgentId is null || string.Equals(trigger.AgentId, query.AgentId, StringComparison.Ordinal))
            .Where(trigger => query.Source is null || string.Equals(SourceName(trigger.Source), query.Source, StringComparison.Ordinal))
            .ToArray();

        var states = await StatesAsync(definitions, cancellationToken);
        var hostRefusal = NhAssistantAgentWorkGate.RefusalOf(options);
        var matching = definitions
            .Select(trigger => Describe(trigger, states, hostRefusal, now))
            .Where(trigger => query.Mode is null || trigger.Shadow == (query.Mode == NhAssistantScheduleReportQuery.ShadowMode))
            .OrderBy(trigger => trigger.Source == NhAssistantDataTriggerSources.Schedule ? 0 : 1)
            .ThenBy(trigger => trigger.NextTick ?? DateTimeOffset.MaxValue)
            .ThenBy(trigger => SourceRank(trigger.Source))
            .ThenBy(trigger => trigger.Source, StringComparer.Ordinal)
            .ThenBy(trigger => trigger.AgentId, StringComparer.Ordinal)
            .ThenBy(trigger => trigger.TriggerId, StringComparer.Ordinal)
            .ThenBy(trigger => trigger.Candidate)
            .ToArray();
        var listed = await WithLastRunsAsync(matching.Take(query.MaxTriggers).ToArray(), cancellationToken);
        var outOfEffect = (registration.Snapshot?.Problems ?? [])
            .Count(problem => problem.Kind is NhAssistantRunConfigurationProblems.TriggerKind or NhAssistantRunConfigurationProblems.TriggerCandidateKind
                && (query.AgentId is null || string.Equals(problem.AgentId, query.AgentId, StringComparison.Ordinal)));

        return TaskResult<NhAssistantScheduleReportDto>.Succeeded(new NhAssistantScheduleReportDto(
            now,
            options.RunSchedules,
            hostRefusal is null,
            matching.Length,
            listed)
        {
            OutOfEffect = outOfEffect
        });
    }

    /// <summary>
    /// The state of every agent the triggers start and of the skills they name, read once per agent.
    /// </summary>
    private async Task<AgentStates> StatesAsync(
        IReadOnlyList<NhAssistantTriggerDefinition> definitions,
        CancellationToken cancellationToken)
    {
        var catalog = new Dictionary<string, NhAssistantAgent>(StringComparer.Ordinal);
        if (definitions.Count > 0)
        {
            foreach (var agent in await agents.ListAsync(includeDisabled: true, cancellationToken))
            {
                catalog[agent.Id] = agent;
            }
        }

        var skills = new Dictionary<string, IReadOnlyDictionary<string, AssistantAgentSkillState>>(StringComparer.Ordinal);
        foreach (var agentId in definitions.Where(trigger => trigger.SkillId is not null).Select(trigger => trigger.AgentId).Distinct(StringComparer.Ordinal))
        {
            skills[agentId] = await admin.GetSkillStatesAsync(agentId, cancellationToken);
        }

        return new AgentStates(catalog, skills);
    }

    private NhAssistantScheduleTriggerDto Describe(
        NhAssistantTriggerDefinition trigger,
        AgentStates states,
        string? hostRefusal,
        DateTimeOffset now)
    {
        var source = SourceName(trigger.Source);
        registration.AgentRuns.TryGetValue(trigger.AgentId, out var runOptions);
        states.Agents.TryGetValue(trigger.AgentId, out var agent);
        var skillRow = trigger.SkillId is { } skillId && states.Skills.TryGetValue(trigger.AgentId, out var skillRows)
            ? skillRows.GetValueOrDefault(skillId)
            : null;
        var shadowReason = ShadowReasonOf(trigger, runOptions, agent, skillRow);
        var schedule = trigger.Source == NhAssistantTriggerSource.Schedule;
        return new NhAssistantScheduleTriggerDto(
            trigger.AgentId,
            trigger.Id,
            source,
            trigger.DataVersion is null ? CodeOrigin : DataOrigin,
            trigger.SkillId,
            shadowReason is not null,
            trigger.Candidate,
            trigger.DataVersion)
        {
            ShadowReason = shadowReason,
            BlockedBy = BlockOf(trigger, hostRefusal, runOptions, agent, skillRow),
            SubjectType = trigger.SubjectType,
            Event = trigger.Source == NhAssistantTriggerSource.Event ? EventNameOf(trigger) : null,
            Cron = schedule ? trigger.Cron : null,
            TimeZone = schedule ? trigger.TimeZone.Id : null,
            SubjectSet = schedule && trigger.DataVersion is not null ? trigger.BlockName : null,
            NextTick = schedule && trigger.Cron is { } cron ? NextTickOf(cron, trigger.TimeZone, now) : null,
            WebhookPath = trigger.Source == NhAssistantTriggerSource.Webhook ? NhAssistantWebhookSecretFactory.PathOf(trigger.Id) : null,
            WebhookAddress = trigger.Source == NhAssistantTriggerSource.Webhook
                ? NhAssistantPublicAddresses.WebhookAddressOf(assistantOptions.CurrentValue.PublicBaseUrl, trigger.Id)
                : null
        };
    }

    /// <summary>
    /// Why the trigger's runs work in shadow, as a fire decides it: a candidate, a data trigger in shadow, an
    /// agent in shadow or a shadow variant, or the skill it names in shadow.
    /// </summary>
    private static string? ShadowReasonOf(
        NhAssistantTriggerDefinition trigger,
        NhAssistantAgentRunOptions? runOptions,
        NhAssistantAgent? agent,
        AssistantAgentSkillState? skillRow)
    {
        if (trigger.Candidate)
        {
            return NhAssistantScheduleShadowReasons.Candidate;
        }
        if (trigger.Shadow)
        {
            return NhAssistantScheduleShadowReasons.Trigger;
        }
        if (runOptions is null)
        {
            return null;
        }
        if (NhAssistantShadowModes.IsAgentShadow(runOptions, agent?.ShadowOverride))
        {
            return NhAssistantScheduleShadowReasons.Agent;
        }
        if (trigger.SkillId is { } skillId
            && runOptions.Skills.TryGetValue(skillId, out var skill)
            && NhAssistantShadowModes.IsSkillShadow(runOptions, skill, skillRow))
        {
            return NhAssistantScheduleShadowReasons.Skill;
        }

        return null;
    }

    /// <summary>
    /// What keeps the trigger from firing now, in the order a fire checks it: this host, the agent's code,
    /// the agent's state and the state of the skill it names.
    /// </summary>
    private static string? BlockOf(
        NhAssistantTriggerDefinition trigger,
        string? hostRefusal,
        NhAssistantAgentRunOptions? runOptions,
        NhAssistantAgent? agent,
        AssistantAgentSkillState? skillRow)
    {
        if (hostRefusal == NhAssistantErrorCodes.Disabled)
        {
            return NhAssistantScheduleBlocks.AssistantDisabled;
        }
        if (hostRefusal is not null)
        {
            return NhAssistantScheduleBlocks.AgentWorkOff;
        }
        if (runOptions is null)
        {
            return NhAssistantScheduleBlocks.AgentNotFound;
        }
        if (!runOptions.Enabled)
        {
            return NhAssistantScheduleBlocks.AgentConfiguredOff;
        }
        if (agent is null)
        {
            return NhAssistantScheduleBlocks.AgentNotFound;
        }

        var agentBlock = agent.RunState switch
        {
            NhAssistantAgentRunStates.Stopped => NhAssistantScheduleBlocks.AgentStopped,
            NhAssistantAgentRunStates.Paused => NhAssistantScheduleBlocks.AgentPaused,
            NhAssistantAgentRunStates.Off => NhAssistantScheduleBlocks.AgentOff,
            _ => null
        };
        if (agentBlock is not null || trigger.SkillId is null)
        {
            return agentBlock;
        }

        return skillRow?.RunState switch
        {
            NhAssistantAgentRunStates.Stopped => NhAssistantScheduleBlocks.SkillStopped,
            NhAssistantAgentRunStates.Paused => NhAssistantScheduleBlocks.SkillPaused,
            NhAssistantAgentRunStates.Off => NhAssistantScheduleBlocks.SkillOff,
            _ => null
        };
    }

    /// <summary>
    /// The trigger event of a data trigger, or the name a trigger in code's event type is registered under,
    /// else the type's own name.
    /// </summary>
    private string? EventNameOf(NhAssistantTriggerDefinition trigger)
    {
        if (trigger.DataVersion is not null)
        {
            return trigger.BlockName;
        }
        if (trigger.EventType is not { } eventType)
        {
            return null;
        }

        var registered = registration.TriggerEvents.Values
            .Where(item => item.EventType == eventType)
            .Select(item => item.Name)
            .Order(StringComparer.Ordinal)
            .FirstOrDefault();
        return registered ?? eventType.Name;
    }

    private DateTimeOffset? NextTickOf(string cron, TimeZoneInfo timeZone, DateTimeOffset now)
    {
        if (!NhAssistantScheduleTicks.Available)
        {
            if (Interlocked.Exchange(ref _unavailableLogged, 1) == 0)
            {
                logger.LogWarning(
                    "The next ticks of the assistant's schedules are not shown: this version of Hangfire does not have the cron parser the schedule report reads.");
            }

            return null;
        }

        return NhAssistantScheduleTicks.Next(cron, timeZone, now);
    }

    /// <summary>
    /// The listed triggers with the newest run each started, read in one query: a live trigger's newest run
    /// that is no candidate's, and a candidate's newest run of its own version.
    /// </summary>
    private async Task<IReadOnlyList<NhAssistantScheduleTriggerDto>> WithLastRunsAsync(
        IReadOnlyList<NhAssistantScheduleTriggerDto> listed,
        CancellationToken cancellationToken)
    {
        if (listed.Count == 0)
        {
            return listed;
        }

        var rows = await runs.FindLastTriggerRunsAsync(
            listed.Select(trigger => trigger.TriggerId).ToArray(),
            listed.Select(trigger => trigger.AgentId).ToArray(),
            cancellationToken);
        return listed
            .Select(trigger => rows.FirstOrDefault(row => row.Thread.AgentId == trigger.AgentId
                    && row.Run.TriggerId == trigger.TriggerId
                    && row.Run.TriggerCandidate == trigger.Candidate
                    && (!trigger.Candidate || row.Run.TriggerVersion == trigger.Version)) is { } row
                ? trigger with { LastRun = ToDto(row) }
                : trigger)
            .ToArray();
    }

    private NhAssistantScheduleRunDto ToDto(NhAssistantRunRow row)
    {
        var (run, thread) = (row.Run, row.Thread);
        return new NhAssistantScheduleRunDto(
            run.Id,
            run.ConversationId,
            run.Status,
            run.FailureCode,
            run.Shadow || thread.Shadow,
            run.CreatedAt,
            run.EndedAt,
            thread.SubjectType,
            thread.SubjectId)
        {
            SubjectDisplayName = NhAssistantAgentRunDtoMapper.DisplayNameOf(subjects, thread.SubjectType, thread.SubjectId, thread.SubjectDisplayName),
            ProposalCount = run.ProposalCount,
            TriggerVersion = run.TriggerVersion
        };
    }

    /// <summary>
    /// The source's name as data triggers and runs name it; a source this code does not know by its own name,
    /// so the report never hides a trigger a newer source added.
    /// </summary>
    private static string SourceName(NhAssistantTriggerSource source)
    {
        return source switch
        {
            NhAssistantTriggerSource.Event => NhAssistantDataTriggerSources.Event,
            NhAssistantTriggerSource.Schedule => NhAssistantDataTriggerSources.Schedule,
            NhAssistantTriggerSource.Webhook => NhAssistantDataTriggerSources.Webhook,
            _ => source.ToString().ToLowerInvariant()
        };
    }

    private static int SourceRank(string source)
    {
        return source switch
        {
            NhAssistantDataTriggerSources.Schedule => 0,
            NhAssistantDataTriggerSources.Event => 1,
            NhAssistantDataTriggerSources.Webhook => 2,
            _ => 3
        };
    }

    private static bool IsFilterValue(string value, int maxLength)
    {
        return !string.IsNullOrWhiteSpace(value) && value.Length <= maxLength;
    }

    private sealed record AgentStates(
        IReadOnlyDictionary<string, NhAssistantAgent> Agents,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, AssistantAgentSkillState>> Skills);
}
