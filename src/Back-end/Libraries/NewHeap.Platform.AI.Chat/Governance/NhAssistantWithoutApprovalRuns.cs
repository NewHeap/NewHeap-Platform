using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.RuleScripts;
using NewHeap.Platform.AI.Chat.Runs;
using NewHeap.Platform.AI.Chat.Runtime;

namespace NewHeap.Platform.AI.Chat.Governance;

/// <summary>
/// The run without approval a live switch reserved for one call (AO-5): the call scope carries it until
/// the call ended, so its outcome closes the run.
/// </summary>
/// <param name="RunId">The reserved run.</param>
/// <param name="SwitchVersion">The version of the switch that let it run.</param>
/// <param name="ApprovesProposal">The application executes the tool, so the switch approves the call's
/// proposal instead of running it (AO-3).</param>
internal sealed record NhAssistantWithoutApprovalReservation(Guid RunId, int SwitchVersion, bool ApprovesProposal);

/// <summary>
/// Where a call of a rule turn came from, when its agent lets rules run without approval (AO-2): a step of
/// the live rule script, with the version's hash, or a code rule's proposal. A rule turn's call without it
/// never runs without approval.
/// </summary>
internal sealed record NhAssistantRuleCall(string Source, string? ScriptHash, int? ScriptVersion);

/// <summary>
/// Queues the execution of an approved deferred proposal as after a person's decision; the ASP.NET package
/// implements it with the execution operations, so a proposal a live switch approved (AO-3) is handed to the
/// application at once. Without it the run maintenance queues the proposal later.
/// </summary>
internal interface INhAssistantApprovedProposalQueue
{
    Task EnqueueAsync(AssistantApproval approval, AssistantThread thread, CancellationToken cancellationToken);
}

/// <summary>
/// The application's setting of running without approval in effect (AO-1) and the runs a live switch lets
/// through (AO-5): the daily maximum per agent and tool on the application's clock, the outcome of every run,
/// and the fallback that returns a live switch to shadow after repeated failed, stale or uncertain outcomes,
/// audited with the platform as actor and told to the administrator who put it live. It also remembers the
/// agent's live rule scripts for a switch (AO-2) and gives a hand-off the switch as evidence (AO-3).
/// </summary>
internal sealed class NhAssistantWithoutApprovalRuns(
    NhAssistantWithoutApprovalStore store,
    NhAssistantRegistrationState registration,
    IOptionsMonitor<NhAssistantOptions> options,
    IServiceProvider services,
    ILogger<NhAssistantWithoutApprovalRuns> logger)
{
    /// <summary>
    /// The application's clock, which a day of runs, a run's times and a switch's time follow.
    /// </summary>
    private readonly TimeProvider _applicationClock = services.GetService<TimeProvider>() ?? TimeProvider.System;

    /// <summary>The application's clock now.</summary>
    public DateTimeOffset Now => _applicationClock.GetUtcNow();

    /// <summary>The day on the application's clock the runs of now count for.</summary>
    public DateOnly Today => DateOnly.FromDateTime(Now.UtcDateTime);

    /// <summary>
    /// The setting in effect now, read for every call: the stricter of code and the configuration, value by
    /// value, with the mode lowered further by every source of the application's data (AO-24), and the layer that
    /// lowered it. A source that throws counts as off for this call and is logged.
    /// </summary>
    public async Task<NhAssistantWithoutApprovalInEffect> InEffectAsync(CancellationToken cancellationToken)
    {
        var setting = CodeAndConfiguration();
        foreach (var source in services.GetServices<INhAssistantWithoutApprovalModeSource>())
        {
            if (setting.Mode == NhAssistantWithoutApprovalSetting.Off)
            {
                // Nothing can be lower; the layer above already named it.
                break;
            }

            if (await ReadSourceAsync(source, cancellationToken) is { } allowed)
            {
                setting = setting.LoweredTo(allowed, source.Name);
            }
        }

        services.GetService<NhAssistantWithoutApprovalSettingLog>()?.Report(setting);
        return setting;
    }

    /// <summary>
    /// The setting of code and the configuration alone, without the application's sources: the daily maximum and
    /// the fallback, which no source changes.
    /// </summary>
    private NhAssistantWithoutApprovalInEffect CodeAndConfiguration()
    {
        return NhAssistantWithoutApprovalInEffect.Of(registration.WithoutApproval, options.CurrentValue.WithoutApproval);
    }

    /// <summary>
    /// What one source allows; off when it throws, so a setting that cannot be read never lets more run alone.
    /// </summary>
    private async Task<NhAssistantWithoutApprovalSetting?> ReadSourceAsync(
        INhAssistantWithoutApprovalModeSource source,
        CancellationToken cancellationToken)
    {
        try
        {
            return await source.ReadAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "The without-approval mode source {Source} could not be read; running without approval counts as off for this call.",
                source.Name);
            return NhAssistantWithoutApprovalSetting.Off;
        }
    }

    /// <summary>
    /// Whether the ceiling of rule scripts lets the agent's live rule scripts run writes without approval.
    /// </summary>
    public bool RuleScriptsMay(string agentId, string agentSource)
    {
        return NhAssistantRuleScriptRuntime.CeilingOf(registration, agentId, agentSource)?.AllowsWithoutApproval == true;
    }

    /// <summary>
    /// The hash of the agent's live rule scripts, of its own rules and of every skill, which a switch
    /// remembers (AO-2); <see langword="null"/> when its rule scripts may not run without approval.
    /// </summary>
    public async Task<string?> RuleScriptsHashAsync(string agentId, string agentSource, CancellationToken cancellationToken)
    {
        if (!RuleScriptsMay(agentId, agentSource))
        {
            return null;
        }

        var live = await services.GetRequiredService<NhAssistantRuleScriptStore>().GetLiveOfAgentAsync(agentId, cancellationToken);
        var lines = new StringBuilder();
        foreach (var version in live.OrderBy(item => item.SkillId, StringComparer.Ordinal))
        {
            lines.Append(version.SkillId).Append('\n').Append(version.ScriptHash).Append('\n');
        }

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(lines.ToString())));
    }

    /// <summary>
    /// Whether another rule script went live since <paramref name="current"/> was set, which makes a live
    /// switch read as shadow (<c>scriptChanged</c>); never for an agent whose rule scripts may not run
    /// without approval.
    /// </summary>
    public async Task<bool> ScriptChangedAsync(
        AssistantAgentToolSwitch current,
        string agentSource,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(current);
        if (current.Mode != NhAssistantWithoutApprovalModes.Live)
        {
            return false;
        }

        var hash = await RuleScriptsHashAsync(current.AgentId, agentSource, cancellationToken);
        return hash is not null && !string.Equals(hash, current.RuleScriptsHash, StringComparison.Ordinal);
    }

    /// <summary>
    /// The writes of <paramref name="writes"/> that a live switch would let the agent's live rule script run
    /// without approval now (AO-2): the agent executes and its rule scripts may, the setting allows it, the
    /// tool's code allows it, and its switch is live for the tool's contract and the agent's live scripts.
    /// A dry run of the live version reports them as <c>would-run-without-approval</c>.
    /// </summary>
    public async Task<IReadOnlySet<string>> WouldRunWithoutApprovalAsync(
        string agentId,
        string agentSource,
        bool canMutate,
        IEnumerable<NhAiToolDescriptor> writes,
        CancellationToken cancellationToken)
    {
        var tools = new HashSet<string>(StringComparer.Ordinal);
        if (!canMutate
            || !RuleScriptsMay(agentId, agentSource)
            || (await InEffectAsync(cancellationToken)).Mode != NhAssistantWithoutApprovalSetting.Allowed)
        {
            return tools;
        }

        var hash = await RuleScriptsHashAsync(agentId, agentSource, cancellationToken);
        foreach (var descriptor in writes)
        {
            if (!NhAiWithoutApproval.IsAllowedBy(descriptor)
                || (registration.TryGetApplicationExecution(descriptor.Id, out var execution) && !execution.AllowWithoutApproval))
            {
                continue;
            }

            var current = await store.FindCurrentAsync(agentId, descriptor.Id, cancellationToken);
            if (current is { Mode: NhAssistantWithoutApprovalModes.Live }
                && string.Equals(current.ContractHash, descriptor.ContractHash, StringComparison.Ordinal)
                && string.Equals(current.RuleScriptsHash, hash, StringComparison.Ordinal))
            {
                tools.Add(descriptor.Id);
            }
        }

        return tools;
    }

    /// <summary>
    /// Reserves a run for a call a live switch lets through, within the day's maximum of the setting and of
    /// the switch; <see langword="null"/> when the day is full, so the call becomes the proposal it was.
    /// </summary>
    public async Task<NhAssistantWithoutApprovalReservation?> ReserveAsync(
        AssistantAgentToolSwitch current,
        NhAssistantWithoutApprovalInEffect setting,
        NhAssistantToolCallScope call,
        Guid conversationId,
        Guid? runId,
        NhAssistantRuleCall? ruleCall,
        bool executedByApplication,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(setting);
        ArgumentNullException.ThrowIfNull(call);
        var now = Now;
        var run = new AssistantWithoutApprovalRun
        {
            Id = Guid.NewGuid(),
            AgentId = current.AgentId,
            ToolId = current.ToolId,
            Day = DateOnly.FromDateTime(now.UtcDateTime),
            SwitchVersion = current.Version,
            Source = ruleCall?.Source ?? NhAssistantWithoutApprovalSources.Model,
            RuleScriptHash = ruleCall?.ScriptHash,
            RuleScriptVersion = ruleCall?.ScriptVersion,
            ExecutedByApplication = executedByApplication,
            ConversationId = conversationId,
            InvocationId = call.InvocationId,
            RunId = runId,
            RanAt = now,
            Outcome = NhAssistantWithoutApprovalOutcomes.Pending
        };
        if (!await store.ReserveRunAsync(run, setting.MaxRunsPerDayWith(current.MaxRunsPerDay), cancellationToken))
        {
            return null;
        }

        return new NhAssistantWithoutApprovalReservation(run.Id, current.Version, executedByApplication);
    }

    /// <summary>
    /// Gives back a run that did not happen, such as a proposal the switch was to approve that could not be
    /// recorded, so it counts toward nothing.
    /// </summary>
    public Task ReleaseAsync(NhAssistantWithoutApprovalReservation reservation)
    {
        ArgumentNullException.ThrowIfNull(reservation);
        return store.ReleaseRunAsync(reservation.RunId, CancellationToken.None);
    }

    /// <summary>
    /// Links the run to the proposal the switch approved for it (AO-3).
    /// </summary>
    public Task LinkApprovalAsync(NhAssistantWithoutApprovalReservation reservation, Guid approvalId)
    {
        ArgumentNullException.ThrowIfNull(reservation);
        return store.LinkApprovalAsync(reservation.RunId, approvalId, CancellationToken.None);
    }

    /// <summary>
    /// Records how the call a live switch let run ended: succeeded, uncertain when the tool threw, refused
    /// when the call was refused before its tool ran (rights or budgets), otherwise failed with its code.
    /// </summary>
    public async Task CloseCallAsync(
        NhAssistantWithoutApprovalReservation reservation,
        NhAssistantToolExecution execution,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reservation);
        ArgumentNullException.ThrowIfNull(execution);
        var outcome = OutcomeOf(execution);
        await CloseAsync(
            reservation.RunId,
            outcome,
            outcome == NhAssistantWithoutApprovalOutcomes.Succeeded ? null : execution.Outcome.Code,
            cancellationToken);
    }

    /// <summary>
    /// Records how a proposal a live switch approved ended once its status changed (AO-3): executed,
    /// failed, stale or uncertain; nothing while it is still approved or waits for the application, and
    /// nothing for a proposal a person decided.
    /// </summary>
    public async Task CloseApprovalAsync(AssistantApproval approval, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(approval);
        if (approval.WithoutApprovalMark != NhAssistantWithoutApprovalMarks.Approved)
        {
            return;
        }

        var outcome = approval.Status switch
        {
            NhAssistantApprovalStatuses.Executed => NhAssistantWithoutApprovalOutcomes.Succeeded,
            NhAssistantApprovalStatuses.ExecutionFailed => NhAssistantWithoutApprovalOutcomes.Failed,
            NhAssistantApprovalStatuses.Stale => NhAssistantWithoutApprovalOutcomes.Stale,
            NhAssistantApprovalStatuses.ExecutionUnknown => NhAssistantWithoutApprovalOutcomes.Uncertain,
            NhAssistantApprovalStatuses.Resolved => NhAssistantWithoutApprovalOutcomes.Succeeded,
            _ => null
        };
        if (outcome is null)
        {
            return;
        }

        var run = await store.FindRunByApprovalAsync(approval.Id, cancellationToken);
        if (run is null)
        {
            return;
        }

        await CloseAsync(
            run.Id,
            outcome,
            outcome == NhAssistantWithoutApprovalOutcomes.Succeeded ? null : approval.ExecutionResultCode ?? approval.StaleKind,
            cancellationToken);
    }

    /// <summary>
    /// The switch as evidence of a proposal it approved (AO-3), for the hand-off to the application;
    /// <see langword="null"/> for a proposal a person approved.
    /// </summary>
    public async Task<NhAssistantWithoutApprovalEvidence?> EvidenceAsync(
        AssistantApproval approval,
        string agentId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(approval);
        if (approval.WithoutApprovalMark != NhAssistantWithoutApprovalMarks.Approved
            || approval.WithoutApprovalVersion is not { } version)
        {
            return null;
        }

        var switched = await store.FindVersionAsync(agentId, approval.ToolId, version, cancellationToken);
        if (switched is null)
        {
            return null;
        }

        var run = await store.FindRunByApprovalAsync(approval.Id, cancellationToken);
        return new NhAssistantWithoutApprovalEvidence(switched.Version, switched.ChangedBy, switched.ChangedAt, switched.ContractHash)
        {
            Source = run?.Source ?? NhAssistantWithoutApprovalSources.Model,
            RuleScriptHash = run?.RuleScriptHash,
            RuleScriptVersion = run?.RuleScriptVersion,
            ApprovedAt = approval.DecidedAt ?? approval.CreatedAt
        };
    }

    /// <summary>
    /// Queues the execution of a proposal a live switch approved, as a person's approval does.
    /// </summary>
    public async Task EnqueueAsync(AssistantApproval approval, AssistantThread thread, CancellationToken cancellationToken)
    {
        if (services.GetService<INhAssistantApprovedProposalQueue>() is { } queue)
        {
            await queue.EnqueueAsync(approval, thread, cancellationToken);
        }
    }

    private static string OutcomeOf(NhAssistantToolExecution execution)
    {
        if (execution.Outcome.Kind == NhAssistantToolOutcomeKind.Succeeded)
        {
            return NhAssistantWithoutApprovalOutcomes.Succeeded;
        }
        if (execution.Threw)
        {
            return NhAssistantWithoutApprovalOutcomes.Uncertain;
        }

        var records = execution.Call.AuditRecords;
        return records.Count > 0 && records[^1].Outcome is NhAiOutcomeKind.AuthorizationDenied or NhAiOutcomeKind.BudgetExhausted
            ? NhAssistantWithoutApprovalOutcomes.Refused
            : NhAssistantWithoutApprovalOutcomes.Failed;
    }

    private async Task CloseAsync(Guid runId, string outcome, string? code, CancellationToken cancellationToken)
    {
        var bounded = code is null ? null : NhAssistantContent.Bound(code, AssistantWithoutApprovalRun.MaxCodeLength);
        var closed = await store.CloseRunAsync(runId, outcome, bounded, Now, CancellationToken.None);
        if (closed is not null && NhAssistantWithoutApprovalOutcomes.CountsForFallback(outcome))
        {
            await FallBackIfDueAsync(closed, cancellationToken);
        }
    }

    /// <summary>
    /// Returns the switch that let <paramref name="run"/> through to shadow when its runs failed often
    /// enough within the period, once: only while that version is still the switch in effect and live.
    /// </summary>
    private async Task FallBackIfDueAsync(AssistantWithoutApprovalRun run, CancellationToken cancellationToken)
    {
        var setting = CodeAndConfiguration();
        if (setting.FallbackAfterFailures is not { } threshold)
        {
            return;
        }

        var failures = await store.CountFailuresAsync(run.AgentId, run.ToolId, run.SwitchVersion, Now - setting.FallbackPeriod, CancellationToken.None);
        if (failures < threshold)
        {
            return;
        }

        var current = await store.FindCurrentAsync(run.AgentId, run.ToolId, CancellationToken.None);
        if (current is null || current.Version != run.SwitchVersion || current.Mode != NhAssistantWithoutApprovalModes.Live)
        {
            return;
        }

        var fallback = new AssistantAgentToolSwitch
        {
            Id = Guid.NewGuid(),
            AgentId = current.AgentId,
            ToolId = current.ToolId,
            Version = current.Version + 1,
            Mode = NhAssistantWithoutApprovalModes.Shadow,
            ContractHash = current.ContractHash,
            ChangedBy = NhAssistantProposalInvalidation.SystemActorId,
            ChangedAt = Now,
            MaxRunsPerDay = current.MaxRunsPerDay,
            RuleScriptsHash = current.RuleScriptsHash,
            ReasonCode = NhAssistantWithoutApprovalReasons.RepeatedFailures
        };
        if (!await store.AddAsync(fallback, CancellationToken.None))
        {
            // An administrator or another host changed the switch first.
            return;
        }

        logger.LogWarning(
            "The switch of agent {AgentId} for running tool {ToolId} without approval returned to shadow as version {Version} after {Failures} failed, stale or uncertain outcomes.",
            fallback.AgentId,
            fallback.ToolId,
            fallback.Version,
            failures.ToString(CultureInfo.InvariantCulture));
        var thread = await services.GetRequiredService<NhAssistantRunStore>().FindThreadByConversationAsync(run.ConversationId, CancellationToken.None);
        // AO-21: the audit names the run whose outcome tipped the fallback and the object it worked on.
        await services.GetRequiredService<NhAssistantAgentEvents>().AgentToolWithoutApprovalFellBackAsync(
            fallback.AgentId,
            fallback.ToolId,
            fallback.Version,
            fallback.ReasonCode,
            run.RunId,
            thread,
            CancellationToken.None);
        if (thread is not null && services.GetService<NhAssistantAgentNotifier>() is { } notifier)
        {
            await notifier.WithoutApprovalFellBackAsync(
                thread,
                run.RunId,
                fallback.ToolId,
                fallback.Version,
                current.ChangedBy,
                fallback.ReasonCode,
                cancellationToken);
        }
    }
}

/// <summary>
/// Tells the host's log when the setting of running without approval in effect changes on this host, with the
/// layer that lowered it (AO-24): once per change rather than for every call, so an operator sees why switches read
/// lower without a line per tool call.
/// </summary>
internal sealed class NhAssistantWithoutApprovalSettingLog(ILogger<NhAssistantWithoutApprovalSettingLog> logger)
{
    private readonly object _gate = new();
    private NhAssistantWithoutApprovalSetting _mode = NhAssistantWithoutApprovalSetting.Allowed;
    private string? _loweredBy;

    /// <summary>Logs <paramref name="setting"/> when its mode or the layer that lowered it differs from the last one.</summary>
    public void Report(NhAssistantWithoutApprovalInEffect setting)
    {
        ArgumentNullException.ThrowIfNull(setting);
        lock (_gate)
        {
            if (_mode == setting.Mode && string.Equals(_loweredBy, setting.LoweredBy, StringComparison.Ordinal))
            {
                return;
            }

            _mode = setting.Mode;
            _loweredBy = setting.LoweredBy;
        }

        if (setting.LoweredBy is null)
        {
            logger.LogInformation("Running without approval is allowed again on this host.");
            return;
        }

        logger.LogInformation(
            "Running without approval is {Mode} on this host, lowered by {Layer}.",
            NhAssistantWithoutApprovalSettings.Of(setting.Mode),
            setting.LoweredBy);
    }
}
