using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Governance;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Runs;
using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.Chat.AspNet.AgentRuns;

/// <summary>
/// The administrator's key of the one exception to "an agent's effect waits for a person" (FB82): lets
/// one agent run one tool without approval, once the tool allows it in code
/// (<see cref="NhAiToolAttribute.AllowWithoutApproval"/>). A switch goes from off to shadow, where every
/// call still becomes a proposal and the platform records that it would have run without approval, and
/// only from shadow to live, where the agent's own work runs the tool without a proposal and every call
/// is audited as run without approval with the switch's version. Every change is the next version of the
/// switch, stored with who made it, and audited as
/// <see cref="NhAssistantAuditEventKind.AdminAgentToolWithoutApprovalChanged"/>; switching off, or back to
/// shadow, applies to the next call on every host. A switch applies to the tool contract it was made for:
/// a tool whose contract changed reads as off until it is switched again, first in shadow.
/// <c>GET admin/agents/{id}/without-approval</c>, <c>PUT admin/agents/{id}/tools/{toolId}/without-approval</c>
/// and <c>GET .../without-approval/versions</c> use it behind the administration policy.
/// </summary>
public interface INhAssistantWithoutApprovalSwitches
{
    /// <summary>
    /// The agent's tools that allow running without approval, with their switches; <see langword="null"/>
    /// when the agent does not exist.
    /// </summary>
    Task<NhAssistantWithoutApprovalListDto?> GetAsync(string agentId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Every version of the agent's switch for the tool, newest first; empty when nobody switched it.
    /// </summary>
    Task<IReadOnlyList<NhAssistantWithoutApprovalVersionDto>> GetVersionsAsync(
        string agentId,
        string toolId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Switches the tool for the agent to <see cref="NhAssistantWithoutApprovalRequest.Mode"/> when
    /// <see cref="NhAssistantWithoutApprovalRequest.ExpectedVersion"/> is the current version (0 or
    /// <see langword="null"/> before the first switch). Fails with <c>assistant-agent-not-found</c>,
    /// <c>assistant-without-approval-not-allowed</c> (the tool does not allow it in code, is not among the
    /// agent's tools, or the agent does no work of its own), <c>assistant-without-approval-setting</c> (the
    /// application's setting does not allow the mode, AO-1, with the field error <c>loweredBy</c> naming the layer that
    /// lowered it, AO-24), <c>assistant-without-approval-shadow-first</c>
    /// (live from anything but the mode in effect shadow), <c>assistant-without-approval-not-approver</c> (the
    /// person could not approve a proposal of the tool themselves, AO-19), <c>assistant-version-conflict</c>, or
    /// field errors for <c>mode</c>, <c>reason</c> and <c>maxRunsPerDay</c>. The same mode, maximum and rule
    /// scripts again change nothing. Every version remembers the agent's live rule scripts when they may run
    /// without approval (AO-2) and the administrator's daily maximum (AO-5).
    /// </summary>
    /// <remarks>
    /// A change that leaves the switch in shadow or live, except one that lowers it from live to shadow, is made
    /// only by a person who could approve a proposal of the tool by the agent (AO-19): who passes the tool's
    /// approve policies and is not shut out by the approval policies of the agent's runs, evaluated without a
    /// subject. Switching off and lowering to shadow stay open. Switches that are live already stay; their next
    /// change meets the check. An actor the platform knows as no person is application code and decides for itself.
    /// </remarks>
    /// <param name="actorId">Who switches: a person's actor id or the application's own actor, at most
    /// 256 characters.</param>
    Task<TaskResult<NhAssistantWithoutApprovalSwitchDto>> SetAsync(
        string agentId,
        string toolId,
        NhAssistantWithoutApprovalRequest request,
        string actorId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// A change of the switch that lets an agent run a tool without approval.
/// </summary>
/// <param name="Mode"><c>off</c>, <c>shadow</c> or <c>live</c> (<see cref="NhAssistantWithoutApprovalModes"/>).</param>
/// <param name="ExpectedVersion">The switch's current version, 0 or <see langword="null"/> before the first switch.</param>
/// <param name="Reason">Why, at most 500 characters; kept with the version and left out of the business audit.</param>
public sealed record NhAssistantWithoutApprovalRequest(
    string? Mode,
    int? ExpectedVersion,
    string? Reason = null)
{
    /// <summary>
    /// The most runs without approval of the agent and the tool per day the administrator allows (AO-5),
    /// from 1 to the application's maximum (<c>MaxRunsPerDay</c>) or 10,000 without one; 0 removes it, so
    /// the application's maximum alone applies; <see langword="null"/> keeps the switch's current maximum.
    /// A higher value than the application's answers the field error <c>maxRunsPerDay</c> <c>not-allowed</c>.
    /// </summary>
    public int? MaxRunsPerDay { get; init; }
}

/// <summary>
/// One tool of an agent that allows running without approval, with the switch in effect.
/// </summary>
/// <param name="ToolId">The tool.</param>
/// <param name="Description">The tool's description in code.</param>
/// <param name="Effect">The tool's effect: <c>idempotent-mutation</c> or <c>mutation</c>.</param>
/// <param name="Mode">The mode in effect: <c>off</c>, <c>shadow</c> or <c>live</c>; <c>off</c> while the
/// tool's contract differs from the one the switch was made for.</param>
/// <param name="Version">The switch's version, 0 when nobody switched it; the next change expects it.</param>
/// <param name="ContractChanged">Whether the tool's contract changed since the switch was made, which
/// makes it read as off until it is switched again, first in shadow.</param>
/// <param name="ChangedBy">Who switched it last.</param>
/// <param name="ChangedAt">When it was switched last.</param>
/// <param name="Reason">The reason given with the last switch.</param>
public sealed record NhAssistantWithoutApprovalSwitchDto(
    string ToolId,
    string Description,
    string Effect,
    string Mode,
    int Version,
    bool ContractChanged,
    string? ChangedBy,
    DateTimeOffset? ChangedAt,
    string? Reason)
{
    /// <summary>
    /// The mode the switch was set to, which <see cref="Mode"/> may read lower: under the application's
    /// setting (AO-1), after a changed contract or after a changed rule script (AO-2).
    /// </summary>
    public string SetMode { get; init; } = NhAssistantWithoutApprovalModes.Off;

    /// <summary>
    /// Whether another rule script of the agent went live since the switch was put live (AO-2), which makes
    /// it read as shadow until it is put live again.
    /// </summary>
    public bool ScriptChanged { get; init; }

    /// <summary>The administrator's daily maximum stored with the switch (AO-5); <see langword="null"/> without one.</summary>
    public int? MaxRunsPerDay { get; init; }

    /// <summary>
    /// The daily maximum in effect: the lower of the administrator's and the application's;
    /// <see langword="null"/> without either.
    /// </summary>
    public int? MaxRunsPerDayInEffect { get; init; }

    /// <summary>The runs without approval of the agent and the tool today, on the application's clock.</summary>
    public int RunsToday { get; init; }

    /// <summary>
    /// Why the platform set the current version itself, such as <c>repeated-failures</c> when a live switch
    /// fell back to shadow (AO-5); <see langword="null"/> when a person or the application set it.
    /// </summary>
    public string? ReasonCode { get; init; }

    /// <summary>
    /// Whether the application executes the tool (<c>ExecuteInApplication</c>): a live switch then approves
    /// its proposals for the application, which <see cref="Applies"/> says the declaration allows (AO-3).
    /// </summary>
    public bool ExecutedByApplication { get; init; }

    /// <summary>
    /// Whether a switch can apply to the tool: false for a tool the application executes without
    /// <c>AllowWithoutApproval</c> on its declaration (AO-3), whose switch never applies.
    /// </summary>
    public bool Applies { get; init; } = true;
}

/// <summary>
/// The agent's tools that allow running without approval.
/// </summary>
/// <param name="AgentId">The agent.</param>
/// <param name="Applies">Whether the agent does work of its own, where a switch can apply: false for a
/// chat-only agent, a shadow variant and an agent without runs, whose tools then list without a way to switch.</param>
/// <param name="Tools">The tools, by id.</param>
public sealed record NhAssistantWithoutApprovalListDto(
    string AgentId,
    bool Applies,
    IReadOnlyList<NhAssistantWithoutApprovalSwitchDto> Tools)
{
    /// <summary>
    /// The application's setting of running without approval in effect (AO-1, AO-5), which every switch
    /// reads under.
    /// </summary>
    public NhAssistantWithoutApprovalSettingDto Setting { get; init; } = NhAssistantWithoutApprovalSettingDto.Allowed;

    /// <summary>
    /// Whether the agent's live rule scripts may run writes without approval (AO-2,
    /// <c>UseRuleScriptsAsData(... AllowWithoutApproval())</c>).
    /// </summary>
    public bool RuleScripts { get; init; }

    /// <summary>
    /// Whether the agent's code rules may run their proposals without approval (AO-2,
    /// <c>AllowRulesWithoutApproval</c>).
    /// </summary>
    public bool Rules { get; init; }
}

/// <summary>
/// The application's setting of running without approval in effect: the stricter of code and the
/// configuration (AO-1, AO-5).
/// </summary>
/// <param name="Mode"><c>off</c>, <c>shadow-only</c> or <c>allowed</c> (<see cref="NhAssistantWithoutApprovalSettings"/>).</param>
/// <param name="MaxRunsPerDay">The application's most runs per agent, tool and day; <see langword="null"/> for none.</param>
/// <param name="FallbackAfterFailures">After how many failed, stale or uncertain outcomes within
/// <paramref name="FallbackPeriodHours"/> a live switch returns to shadow; <see langword="null"/> for no fallback.</param>
/// <param name="FallbackPeriodHours">How far back the failures count, in hours.</param>
public sealed record NhAssistantWithoutApprovalSettingDto(
    string Mode,
    int? MaxRunsPerDay,
    int? FallbackAfterFailures,
    int FallbackPeriodHours)
{
    /// <summary>Everything allowed, without a maximum or a fallback: the default.</summary>
    public static NhAssistantWithoutApprovalSettingDto Allowed { get; } = new(
        NhAssistantWithoutApprovalSettings.Allowed,
        null,
        null,
        (int)NhAssistantWithoutApprovalOptions.DefaultFallbackPeriod.TotalHours);

    /// <summary>
    /// The layer that lowered <see cref="Mode"/> below <c>allowed</c> (AO-24): <c>code</c>, <c>configuration</c>
    /// (<see cref="NhAssistantWithoutApprovalLayers"/>) or the name of the application's
    /// <see cref="INhAssistantWithoutApprovalModeSource"/>; <see langword="null"/> while everything is allowed. When
    /// layers agree, the one above names it: code before configuration before a source.
    /// </summary>
    public string? LoweredBy { get; init; }

    /// <summary>The DTO of the setting in effect.</summary>
    internal static NhAssistantWithoutApprovalSettingDto Of(NhAssistantWithoutApprovalInEffect setting)
    {
        return new NhAssistantWithoutApprovalSettingDto(
            NhAssistantWithoutApprovalSettings.Of(setting.Mode),
            setting.MaxRunsPerDay,
            setting.FallbackAfterFailures,
            (int)Math.Round(setting.FallbackPeriod.TotalHours))
        {
            LoweredBy = setting.LoweredBy
        };
    }
}

/// <summary>
/// One version of a switch: what it was switched to, by whom and when.
/// </summary>
public sealed record NhAssistantWithoutApprovalVersionDto(
    int Version,
    string Mode,
    string ChangedBy,
    DateTimeOffset ChangedAt,
    string? Reason,
    string ContractHash)
{
    /// <summary>The administrator's daily maximum set with the version (AO-5).</summary>
    public int? MaxRunsPerDay { get; init; }

    /// <summary>
    /// Why the platform set the version itself, such as <c>repeated-failures</c> (AO-5); then
    /// <see cref="ChangedBy"/> is <c>assistant-system</c>.
    /// </summary>
    public string? ReasonCode { get; init; }

    /// <summary>The hash of the agent's live rule scripts the version was set for (AO-2).</summary>
    public string? RuleScriptsHash { get; init; }
}

internal sealed class NhAssistantWithoutApprovalService(
    NhAssistantAgentCatalog agents,
    NhAssistantRegistrationState registration,
    IEnumerable<INhAiToolCatalog> catalogs,
    NhAssistantWithoutApprovalStore store,
    NhAssistantWithoutApprovalRuns runs,
    NhAssistantAgentEvents events,
    TimeProvider? timeProvider = null,
    INhAssistantAgentRightsGate? rightsGate = null,
    NhAssistantWithoutApprovalApprovers? approvers = null) : INhAssistantWithoutApprovalSwitches
{
    private const int MaxActorIdLength = 256;

    /// <summary>
    /// The field error of <see cref="NhAssistantErrorCodes.WithoutApprovalSetting"/> that names the layer that lowered
    /// the setting (AO-24): <c>code</c>, <c>configuration</c> or the name of the application's source.
    /// </summary>
    internal const string LoweredByField = "loweredBy";

    /// <summary>
    /// The application's clock, which a switch's time follows as a decision's does; the audit keeps the system clock.
    /// </summary>
    private readonly TimeProvider _applicationClock = timeProvider ?? TimeProvider.System;

    public async Task<NhAssistantWithoutApprovalListDto?> GetAsync(string agentId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(agentId);
        var agent = await agents.FindAsync(agentId, includeDisabled: true, cancellationToken);
        if (agent is null)
        {
            return null;
        }

        var setting = await runs.InEffectAsync(cancellationToken);
        var tools = await AllowedToolsAsync(agent, cancellationToken);
        var switches = (await store.GetCurrentAsync(agentId, cancellationToken))
            .ToDictionary(item => item.ToolId, StringComparer.Ordinal);
        var today = await store.CountRunsOfAgentAsync(agentId, runs.Today, cancellationToken);
        var scripts = await runs.RuleScriptsHashAsync(agentId, agent.Source, cancellationToken);
        return new NhAssistantWithoutApprovalListDto(
            agentId,
            DoesOwnWork(agentId),
            tools.Select(tool => ToDto(tool, switches.GetValueOrDefault(tool.Id), setting, scripts, today.GetValueOrDefault(tool.Id))).ToArray())
        {
            Setting = NhAssistantWithoutApprovalSettingDto.Of(setting),
            RuleScripts = scripts is not null,
            Rules = registration.AgentRuns.TryGetValue(agentId, out var options) && options.RulesWithoutApproval
        };
    }

    public async Task<IReadOnlyList<NhAssistantWithoutApprovalVersionDto>> GetVersionsAsync(
        string agentId,
        string toolId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(agentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(toolId);
        return (await store.GetVersionsAsync(agentId, toolId, cancellationToken))
            .Select(version => new NhAssistantWithoutApprovalVersionDto(
                version.Version,
                version.Mode,
                version.ChangedBy,
                version.ChangedAt,
                version.Reason,
                version.ContractHash)
            {
                MaxRunsPerDay = version.MaxRunsPerDay,
                ReasonCode = version.ReasonCode,
                RuleScriptsHash = version.RuleScriptsHash
            })
            .ToArray();
    }

    public Task<TaskResult<NhAssistantWithoutApprovalSwitchDto>> SetAsync(
        string agentId,
        string toolId,
        NhAssistantWithoutApprovalRequest request,
        string actorId,
        CancellationToken cancellationToken = default)
    {
        return SetCoreAsync(agentId, toolId, request, actorId, person: false, cancellationToken);
    }

    /// <summary>
    /// <see cref="SetAsync"/> for an actor the caller knows is a person, such as the person who chats with the
    /// agent builder: one the platform cannot rebuild is refused by the rights check of AO-19 instead of read as
    /// application code.
    /// </summary>
    internal Task<TaskResult<NhAssistantWithoutApprovalSwitchDto>> SetForPersonAsync(
        string agentId,
        string toolId,
        NhAssistantWithoutApprovalRequest request,
        string personActorId,
        CancellationToken cancellationToken = default)
    {
        return SetCoreAsync(agentId, toolId, request, personActorId, person: true, cancellationToken);
    }

    private async Task<TaskResult<NhAssistantWithoutApprovalSwitchDto>> SetCoreAsync(
        string agentId,
        string toolId,
        NhAssistantWithoutApprovalRequest request,
        string actorId,
        bool person,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(agentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(toolId);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(actorId);
        if (actorId.Length > MaxActorIdLength)
        {
            throw new ArgumentOutOfRangeException(nameof(actorId), $"An actor id has at most {MaxActorIdLength} characters.");
        }

        if (request.Mode is null)
        {
            return TaskResult<NhAssistantWithoutApprovalSwitchDto>.Failed(NhAssistantValidationErrors.Failed("mode", NhAssistantFieldErrors.Required));
        }
        if (!NhAssistantWithoutApprovalModes.IsKnown(request.Mode))
        {
            return TaskResult<NhAssistantWithoutApprovalSwitchDto>.Failed(NhAssistantValidationErrors.Failed("mode", NhAssistantFieldErrors.Invalid));
        }
        var reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
        if (reason?.Length > AssistantAgentToolSwitch.MaxReasonLength)
        {
            return TaskResult<NhAssistantWithoutApprovalSwitchDto>.Failed(NhAssistantValidationErrors.Failed("reason", NhAssistantFieldErrors.TooLong));
        }
        var setting = await runs.InEffectAsync(cancellationToken);
        if (request.MaxRunsPerDay is < 0 or > NhAssistantWithoutApprovalOptions.MaxRunsPerDayLimit)
        {
            return TaskResult<NhAssistantWithoutApprovalSwitchDto>.Failed(NhAssistantValidationErrors.Failed("maxRunsPerDay", NhAssistantFieldErrors.Invalid));
        }
        if (request.MaxRunsPerDay > setting.MaxRunsPerDay)
        {
            // An administrator may only lower the application's maximum.
            return TaskResult<NhAssistantWithoutApprovalSwitchDto>.Failed(NhAssistantValidationErrors.Failed("maxRunsPerDay", NhAssistantFieldErrors.NotAllowed));
        }

        var agent = await agents.FindAsync(agentId, includeDisabled: true, cancellationToken);
        if (agent is null)
        {
            return TaskResult<NhAssistantWithoutApprovalSwitchDto>.Failed(NhAssistantErrorCodes.AgentNotFound, "The agent was not found.");
        }
        var tool = (await AllowedToolsAsync(agent, cancellationToken))
            .FirstOrDefault(item => string.Equals(item.Id, toolId, StringComparison.Ordinal));
        if (tool is null || !DoesOwnWork(agentId))
        {
            // The first key is missing: the tool does not allow it in code or the agent cannot use it,
            // or the agent never does work of its own.
            return TaskResult<NhAssistantWithoutApprovalSwitchDto>.Failed(
                NhAssistantErrorCodes.WithoutApprovalNotAllowed,
                "The tool does not allow running without approval for this agent.");
        }

        var requested = NhAssistantWithoutApprovalModes.ToMode(request.Mode);
        if (!setting.Permits(requested))
        {
            // AO-1: the application's setting is the ceiling of every switch; switching off stays open. AO-24: the
            // refusal names the layer that lowered the setting, so the administrator sees why.
            var loweredBy = setting.LoweredBy ?? NhAssistantWithoutApprovalLayers.Code;
            return TaskResult<NhAssistantWithoutApprovalSwitchDto>.Failed(new NhAssistantValidationErrors()
                .Add(LoweredByField, loweredBy)
                .ToResult(
                    NhAssistantErrorCodes.WithoutApprovalSetting,
                    $"The application's setting of running without approval, lowered by {loweredBy}, does not allow this mode."));
        }

        var current = await store.FindCurrentAsync(agentId, toolId, cancellationToken);
        if ((request.ExpectedVersion ?? 0) != (current?.Version ?? 0))
        {
            return TaskResult<NhAssistantWithoutApprovalSwitchDto>.Failed(
                NhAssistantAdminErrorCodes.VersionConflict,
                "The switch changed since it was read.");
        }

        var scripts = await runs.RuleScriptsHashAsync(agentId, agent.Source, cancellationToken);
        var today = await store.CountRunsAsync(agentId, toolId, runs.Today, cancellationToken);
        // Left out, the switch keeps its maximum, so a change of the mode never widens it by omission.
        var maximum = request.MaxRunsPerDay switch
        {
            null => current?.MaxRunsPerDay,
            0 => null,
            { } value => value
        };
        var sameContract = current is not null && string.Equals(current.ContractHash, tool.ContractHash, StringComparison.Ordinal);
        if (current is not null
            && sameContract
            && current.Mode == request.Mode
            && current.MaxRunsPerDay == maximum
            && string.Equals(current.RuleScriptsHash, scripts, StringComparison.Ordinal))
        {
            return TaskResult<NhAssistantWithoutApprovalSwitchDto>.Succeeded(ToDto(tool, current, setting, scripts, today));
        }

        var inEffect = ModeInEffect(current, tool, scripts);
        if (request.Mode == NhAssistantWithoutApprovalModes.Live
            && inEffect is not (NhAssistantWithoutApprovalModes.Shadow or NhAssistantWithoutApprovalModes.Live))
        {
            return TaskResult<NhAssistantWithoutApprovalSwitchDto>.Failed(
                NhAssistantErrorCodes.WithoutApprovalShadowFirst,
                "Switch the tool to shadow first; it goes live only from shadow.");
        }
        // AO-19: a switch stays above off only for a person who could approve a proposal of the tool themselves;
        // switching off and lowering from live to shadow stay open to everyone.
        if (KeepsOrRaises(request.Mode, inEffect)
            && approvers is not null
            && await approvers.RefusalAsync(agentId, toolId, actorId, person, cancellationToken) is { } notApprover)
        {
            return TaskResult<NhAssistantWithoutApprovalSwitchDto>.Failed(notApprover);
        }
        // Going live is what lets the tool run without a person; off and shadow stay open to everyone here.
        if (request.Mode == NhAssistantWithoutApprovalModes.Live
            && rightsGate is not null
            && await rightsGate.CheckAsync(agentId, [NhAssistantAgentRights.WithoutApprovalMode], actorId, cancellationToken) is { } rightsRefused)
        {
            return TaskResult<NhAssistantWithoutApprovalSwitchDto>.Failed(rightsRefused);
        }

        var next = new AssistantAgentToolSwitch
        {
            Id = Guid.NewGuid(),
            AgentId = agentId,
            ToolId = toolId,
            Version = (current?.Version ?? 0) + 1,
            Mode = request.Mode,
            ContractHash = tool.ContractHash,
            ChangedBy = actorId,
            ChangedAt = _applicationClock.GetUtcNow(),
            Reason = reason,
            MaxRunsPerDay = maximum,
            RuleScriptsHash = scripts
        };
        if (!await store.AddAsync(next, cancellationToken))
        {
            return TaskResult<NhAssistantWithoutApprovalSwitchDto>.Failed(
                NhAssistantAdminErrorCodes.VersionConflict,
                "The switch changed since it was read.");
        }

        await events.AgentToolWithoutApprovalChangedAsync(agentId, toolId, tool.Version, actorId, next.Mode, next.Version, cancellationToken);
        return TaskResult<NhAssistantWithoutApprovalSwitchDto>.Succeeded(ToDto(tool, next, setting, scripts, today));
    }

    /// <summary>
    /// Whether a change to <paramref name="requested"/> from the mode in effect <paramref name="inEffect"/> needs the
    /// rights check of AO-19: it leaves the switch in shadow or live, and does not lower it from live to shadow.
    /// </summary>
    private static bool KeepsOrRaises(string requested, string inEffect)
    {
        return requested switch
        {
            NhAssistantWithoutApprovalModes.Live => true,
            NhAssistantWithoutApprovalModes.Shadow => inEffect != NhAssistantWithoutApprovalModes.Live,
            _ => false
        };
    }

    /// <summary>
    /// Whether the agent does work of its own, where a switch can apply.
    /// </summary>
    private bool DoesOwnWork(string agentId)
    {
        return registration.AgentRuns.TryGetValue(agentId, out var options)
            && !options.ChatOnly
            && options.ShadowOfAgentId is null;
    }

    /// <summary>
    /// The tools within the agent's tool selectors whose contract allows running without approval, at
    /// their highest version.
    /// </summary>
    private async Task<IReadOnlyList<NhAiToolDescriptor>> AllowedToolsAsync(NhAssistantAgent agent, CancellationToken cancellationToken)
    {
        var selectors = agent.Definition.ToolSelectors.Select(selector => new NhAiAgentGrant(selector)).ToArray();
        var tools = new List<NhAiToolDescriptor>();
        foreach (var listed in catalogs)
        {
            if (listed is INhAiChangingToolCatalog changing)
            {
                await changing.RefreshAsync(cancellationToken);
            }

            tools.AddRange(NhAiToolCatalogViews.Of(listed).Descriptors
                .Where(descriptor => NhAiWithoutApproval.IsAllowedBy(descriptor)
                    && selectors.Any(selector => selector.Matches(descriptor.Id))));
        }

        return tools
            .GroupBy(descriptor => descriptor.Id, StringComparer.Ordinal)
            .Select(group => group.OrderByDescending(descriptor => descriptor.Version).First())
            .OrderBy(descriptor => descriptor.Id, StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>
    /// The mode a stored switch is in for the tool's contract and the agent's live rule scripts, before the
    /// application's setting: off for another contract, shadow after another live rule script (AO-2).
    /// </summary>
    private static string ModeInEffect(AssistantAgentToolSwitch? current, NhAiToolDescriptor tool, string? scripts)
    {
        if (current is null || !string.Equals(current.ContractHash, tool.ContractHash, StringComparison.Ordinal))
        {
            return NhAssistantWithoutApprovalModes.Off;
        }

        return current.Mode == NhAssistantWithoutApprovalModes.Live && ScriptChanged(current, scripts)
            ? NhAssistantWithoutApprovalModes.Shadow
            : current.Mode;
    }

    private static bool ScriptChanged(AssistantAgentToolSwitch current, string? scripts)
    {
        return current.Mode == NhAssistantWithoutApprovalModes.Live
            && scripts is not null
            && !string.Equals(current.RuleScriptsHash, scripts, StringComparison.Ordinal);
    }

    private NhAssistantWithoutApprovalSwitchDto ToDto(
        NhAiToolDescriptor tool,
        AssistantAgentToolSwitch? current,
        NhAssistantWithoutApprovalInEffect setting,
        string? scripts,
        int runsToday)
    {
        var contractChanged = current is not null
            && !string.Equals(current.ContractHash, tool.ContractHash, StringComparison.Ordinal);
        var inEffect = ModeInEffect(current, tool, scripts);
        var executed = registration.TryGetApplicationExecution(tool.Id, out var execution);
        return new NhAssistantWithoutApprovalSwitchDto(
            tool.Id,
            tool.Description,
            tool.Effect == NhAiToolEffect.Mutation ? "mutation" : "idempotent-mutation",
            ModeName(setting.Reads(NhAssistantWithoutApprovalModes.ToMode(inEffect))),
            current?.Version ?? 0,
            contractChanged,
            current?.ChangedBy,
            current?.ChangedAt,
            current?.Reason)
        {
            SetMode = current?.Mode ?? NhAssistantWithoutApprovalModes.Off,
            ScriptChanged = current is not null && !contractChanged && ScriptChanged(current, scripts),
            MaxRunsPerDay = current?.MaxRunsPerDay,
            MaxRunsPerDayInEffect = setting.MaxRunsPerDayWith(current?.MaxRunsPerDay),
            RunsToday = runsToday,
            ReasonCode = current?.ReasonCode,
            ExecutedByApplication = executed,
            Applies = !executed || execution!.AllowWithoutApproval
        };
    }

    private static string ModeName(NhAiWithoutApprovalMode mode)
    {
        return mode switch
        {
            NhAiWithoutApprovalMode.Live => NhAssistantWithoutApprovalModes.Live,
            NhAiWithoutApprovalMode.Shadow => NhAssistantWithoutApprovalModes.Shadow,
            _ => NhAssistantWithoutApprovalModes.Off
        };
    }
}
