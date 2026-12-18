using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Live;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Runs;
using NewHeap.Platform.AspNet.Common.DAL;
using NewHeap.Platform.AspNet.Common.DAL.Entities;
using NewHeap.Platform.AspNet.Common.Services.BackgroundOperations;

namespace NewHeap.Platform.AI.Chat.AspNet.AgentRuns;

/// <summary>
/// Lets the people of a subject see, cancel and retry the agent operations that work on it. An
/// operation of an agent's work for the whole application is for people who pass the agent's view
/// policy as well, as its thread is; one whose agent is not known is left to its owner. An inline
/// approval run is woken only by the person who just recorded the decision.
/// </summary>
internal sealed class NhAssistantBackgroundOperationAccess(
    NhAssistantSubjectAccessService subjects,
    NhAssistantRunStore runs) : INhBackgroundOperationAccess
{
    public async ValueTask<bool> IsAllowedAsync(
        NhBackgroundOperationAccessTarget operation,
        NhBackgroundOperationActor actor,
        NhBackgroundOperationAccessAction action,
        CancellationToken cancellationToken = default)
    {
        if (!NhAssistantAgentRunOperationTypes.IsAgentOperation(operation.OperationType)
            || actor.UserId is not { } userId
            || !NhAiSubjectRef.IsValidType(operation.DomainObjectType)
            || string.IsNullOrWhiteSpace(operation.DomainObjectId)
            || operation.DomainObjectId.Length > NhAiSubjectRef.MaxIdLength)
        {
            return false;
        }

        var actorId = userId.ToString();
        if (action == NhBackgroundOperationAccessAction.Signal)
        {
            return await runs.HasRecentInlineDecisionAsync(operation.OperationId, actorId, cancellationToken);
        }

        var subject = new NhAiSubjectRef(operation.DomainObjectType!, operation.DomainObjectId);
        NhAiSubjectAccess access;
        if (NhAiSystemSubjects.IsSystem(subject))
        {
            var thread = await runs.FindThreadOfOperationAsync(operation.OperationId, cancellationToken);
            if (thread is null
                || !string.Equals(thread.SubjectType, subject.Type, StringComparison.Ordinal)
                || !string.Equals(thread.SubjectId, subject.Id, StringComparison.Ordinal))
            {
                return false;
            }
            access = await subjects.ResolveForAgentAsync(subject, thread.AgentId, actorId, cancellationToken);
        }
        else
        {
            access = await subjects.ResolveAsync(subject, actorId, cancellationToken);
        }
        var required = action switch
        {
            NhBackgroundOperationAccessAction.View => NhAiSubjectRole.Reader,
            NhBackgroundOperationAccessAction.Cancel => NhAiSubjectRole.Participant,
            _ => NhAiSubjectRole.Approver
        };
        return access.Has(required);
    }
}

/// <summary>
/// Keeps agent proposals and runs moving without a person: expires and escalates proposals,
/// queues approved executions that have none, marks interrupted non-idempotent executions and
/// proposals the application executes whose report deadline passed as <c>execution-unknown</c>,
/// cancels runs whose trigger transaction rolled back, ends runs whose
/// background operation ended without them, such as a run that waited inline for a decision when an
/// operator cancelled its operation, and withdraws approved inline proposals that a run never
/// executed because it ended first, such as after a person's cancel. Once per
/// <see cref="NhAssistantLimits.GoneSubjectCheckInterval"/> it closes the open proposals whose object no
/// longer exists. Once an hour it removes board
/// visits older than <see cref="NhAssistantLimits.BoardVisitRetention"/> and those of groups that
/// are no longer registered, and the sets of bulk decisions a day after their lifetime. In a host with
/// alert kinds it closes the alerts whose expiry passed and purges closed alerts after
/// <see cref="NhAssistantLimits.AlertRetention"/>, on the application's clock (FB87), and then sends the
/// deliveries of alerts that are due while the assistant is enabled. In a host with a conversation delivery
/// handler it queues the deliveries to the application's channels whose queuing was lost and removes those
/// older than a week (EC-4). Every change is a compare-and-set update or a conditional delete, so
/// several instances can run it at the same time. A proposal's expiry, escalation, reminders and decision
/// follow the application's clock (a registered <see cref="TimeProvider"/>, otherwise the system
/// clock); runs, background-operation liveness and board visits keep the system clock. One instance
/// serves the hosted loop and <see cref="INhAssistantMaintenance"/>, and its passes never overlap.
/// </summary>
internal sealed class NhAssistantRunMaintenance(
    IServiceScopeFactory scopeFactory,
    NhAssistantRegistrationState registration,
    ILogger<NhAssistantRunMaintenance> logger,
    TimeProvider? timeProvider = null) : BackgroundService, INhAssistantMaintenance
{
    private const int BatchSize = 100;

    private readonly TimeProvider _applicationClock = timeProvider ?? TimeProvider.System;

    /// <summary>
    /// One pass at a time in this instance, whether the interval or a caller of
    /// <see cref="INhAssistantMaintenance.RunOnceAsync"/> started it: the pass keeps where the check of
    /// runs continues and when board visits were cleaned up. It is not disposed: it holds no wait handle,
    /// and the container may dispose this instance while a caller's pass still releases it.
    /// </summary>
    private readonly SemaphoreSlim _pass = new(1, 1);

    /// <summary>
    /// How often board visits are cleaned up; they change once per person, group and visit.
    /// </summary>
    internal static readonly TimeSpan BoardVisitCleanupInterval = TimeSpan.FromHours(1);

    private DateTimeOffset _boardVisitsCleanedAt = DateTimeOffset.MinValue;

    /// <summary>
    /// Where the check of runs against their background operations continues: the creation time and
    /// id of the last run the previous round checked, or <see langword="null"/> to start at the
    /// oldest run.
    /// </summary>
    private (DateTimeOffset CreatedAt, Guid Id)? _operationCheckAfter;

    /// <summary>
    /// When the last look for proposals whose object no longer exists started, on the system clock.
    /// </summary>
    private DateTimeOffset _goneSubjectsCheckedAt = DateTimeOffset.MinValue;

    /// <summary>
    /// Where a look for proposals whose object no longer exists continues: the creation time and id of
    /// the last proposal it read, or <see langword="null"/> when no look is under way.
    /// </summary>
    private (DateTimeOffset CreatedAt, Guid Id)? _goneSubjectCheckAfter;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(registration.Limits.MaintenanceInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                logger.LogWarning(exception, "Assistant run maintenance failed; it runs again at the next interval.");
            }
        }
    }

    /// <summary>
    /// Runs one pass, after a pass that is already running in this instance ended.
    /// </summary>
    public async Task RunOnceAsync(CancellationToken cancellationToken = default)
    {
        await _pass.WaitAsync(cancellationToken);
        try
        {
            await RunPassAsync(cancellationToken);
        }
        finally
        {
            _pass.Release();
        }
    }

    private async Task RunPassAsync(CancellationToken cancellationToken)
    {
        // FB87: alerts need maintenance with or without agent runs, since the application's code raises
        // them too; a host without alert kinds has none.
        if (registration.AlertKinds.Count > 0)
        {
            await using var alertScope = scopeFactory.CreateAsyncScope();
            await alertScope.ServiceProvider
                .GetRequiredService<Alerts.NhAssistantAlertService>()
                .MaintainAsync(cancellationToken);
            // A person's mutes of a kind about a subject that ended have no effect; remove a bounded batch.
            await alertScope.ServiceProvider
                .GetRequiredService<NhAssistantAlertSubjectMuteStore>()
                .DeleteEndedAsync(_applicationClock.GetUtcNow(), BatchSize, cancellationToken);
            // Then the delivery sends what is due, after expired alerts left their waiting digests. With
            // the assistant disabled nothing goes out; the deliveries wait.
            await DispatchAlertsAsync(alertScope.ServiceProvider, cancellationToken);
        }

        // EC-4: deliveries to the application's channels, whose queuing after the turn was lost, are queued
        // with or without agent runs, since a person's chat delivers too.
        await QueuePendingDeliveriesAsync(cancellationToken);

        // Chat-only agents never run, so they leave nothing to maintain (FB8).
        if (registration.AgentRuns.Values.All(options => options.ChatOnly))
        {
            // Without agent runs only a person's inline approval handed to the application waits for
            // a report (LS17); its deadline still makes it uncertain.
            if (registration.ApplicationExecutions.Values.Any(execution => execution.AlsoInline))
            {
                await using var reportScope = scopeFactory.CreateAsyncScope();
                await reportScope.ServiceProvider
                    .GetRequiredService<NhAssistantApplicationExecutions>()
                    .ExpireReportsAsync(_applicationClock.GetUtcNow(), BatchSize, cancellationToken);
            }

            return;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var runs = services.GetRequiredService<NhAssistantRunStore>();
        var policies = services.GetRequiredService<NhAssistantApprovalPolicies>();
        var decisions = services.GetRequiredService<NhAssistantProposalDecisions>();
        var operations = services.GetService<IRepository<NhBackgroundOperation>>();

        var notifier = services.GetRequiredService<NhAssistantAgentNotifier>();
        var events = services.GetRequiredService<NhAssistantAgentEvents>();
        var workUpdates = services.GetRequiredService<NhAssistantAgentWorkUpdates>();
        // A proposal's expiry, reminders and decisions follow the application's clock; the board
        // visits below keep the system clock.
        var proposalTime = _applicationClock.GetUtcNow();
        await ExpireAsync(runs, policies, notifier, workUpdates, proposalTime, cancellationToken, services);
        // A proposal the application executes whose report deadline passed becomes uncertain; an
        // approver hands it to the application again or marks it resolved.
        await services.GetRequiredService<NhAssistantApplicationExecutions>().ExpireReportsAsync(proposalTime, BatchSize, cancellationToken);
        var assistantOptions = services.GetRequiredService<Microsoft.Extensions.Options.IOptionsMonitor<NhAssistantOptions>>();
        if (assistantOptions.CurrentValue.Enabled)
        {
            // With the assistant disabled nobody is reminded. People keep deciding while agent work is
            // off, so they are reminded then too.
            await RemindAsync(runs, notifier, proposalTime, cancellationToken);
        }
        // With the assistant disabled or agent work off nothing is queued for execution: approved
        // proposals wait, and the first pass once agents work again queues them (FB17).
        var agentWork = NhAssistantAgentWorkGate.IsOn(assistantOptions);
        if (agentWork)
        {
            await QueueMissingExecutionsAsync(runs, decisions, proposalTime, cancellationToken);
        }
        if (operations is not null)
        {
            await DetectInterruptedExecutionsAsync(runs, operations, notifier, events, workUpdates, cancellationToken);
            if (agentWork)
            {
                // A run that lost its operation stays queued while agents do not work, and is queued
                // again once they do.
                await RecoverOrphanedRunsAsync(runs, operations, services.GetRequiredService<NhAssistantAgentTriggers>(), cancellationToken);
            }
            // An operation counts as ended once it has been terminal for as long as the background
            // operations take an attempt to be stale: liveness, on the system clock.
            var settled = services.GetService<NhBackgroundOperationsOptions>()?.StaleAttemptTimeout ?? TimeSpan.FromMinutes(2);
            var ending = services.GetRequiredService<NhAssistantRunEnding>();
            await EndRunsOfEndedOperationsAsync(runs, operations, ending, settled, cancellationToken);
            await WithdrawUnexecutedApprovalsOfEndedRunsAsync(runs, operations, ending, settled, cancellationToken);
            // AO-11: the signal of an end whose queuing was lost, such as one the maintenance itself or a
            // proposal's expiry ended, reaches the application's run-ended handlers.
            if (services.GetService<NhAssistantRunEndedSignals>() is { } endSignals)
            {
                await endSignals.QueuePendingAsync(BatchSize, cancellationToken);
            }
        }
        var now = DateTimeOffset.UtcNow;
        if (now - _boardVisitsCleanedAt >= BoardVisitCleanupInterval)
        {
            await RemoveStaleBoardVisitsAsync(services.GetRequiredService<NhAssistantBoardStore>(), now, cancellationToken);
            // A bulk decision's set is read again only by a repeat soon after its decision.
            await RemoveExpiredDecisionSetsAsync(services.GetRequiredService<NhAssistantDecisionBatchStore>(), proposalTime, cancellationToken);
            _boardVisitsCleanedAt = now;
        }

        await CloseProposalsOfGoneSubjectsAsync(services.GetRequiredService<NhAssistantProposalRevalidation>(), now, cancellationToken);
    }

    /// <summary>
    /// Queues the conversation deliveries whose queuing was lost (EC-4) and removes those past their retention,
    /// in a host whose application registers a conversation delivery handler.
    /// </summary>
    private async Task QueuePendingDeliveriesAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        if (scope.ServiceProvider.GetService<Runtime.NhAssistantConversationDeliverySwitch>() is null)
        {
            return;
        }

        await scope.ServiceProvider
            .GetRequiredService<NhAssistantConversationDeliveries>()
            .QueuePendingAsync(BatchSize, cancellationToken);
    }

    /// <summary>
    /// Closes the open proposals of agent runs and consultations whose object no longer exists, such as
    /// a record an import removed without the application's own deletion, as not applicable
    /// (<see cref="NhAssistantErrorCodes.ProposalSubjectGone"/>). A look starts once per
    /// <see cref="NhAssistantLimits.GoneSubjectCheckInterval"/> on the system clock, a cadence like the
    /// cleanup of board visits; it reads at most <see cref="NhAssistantLimits.MaxGoneSubjectChecksPerPass"/>
    /// proposals per pass, in the order they were made, and the next pass continues where it stopped.
    /// </summary>
    internal async Task<int> CloseProposalsOfGoneSubjectsAsync(
        NhAssistantProposalRevalidation revalidation,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (_goneSubjectCheckAfter is null)
        {
            if (now - _goneSubjectsCheckedAt < registration.Limits.GoneSubjectCheckInterval)
            {
                return 0;
            }

            _goneSubjectsCheckedAt = now;
        }

        var read = 0;
        var closed = 0;
        do
        {
            var page = await revalidation.CloseProposalsOfGoneSubjectsAsync(_goneSubjectCheckAfter, BatchSize, cancellationToken);
            read += page.Read;
            closed += page.Closed;
            _goneSubjectCheckAfter = page.Next;
        }
        while (_goneSubjectCheckAfter is not null && read < NhAssistantLimits.MaxGoneSubjectChecksPerPass);

        if (closed > 0)
        {
            logger.LogInformation("Assistant run maintenance closed {Count} proposals whose object no longer exists.", closed);
        }
        return closed;
    }

    /// <summary>
    /// Sends the alerts that are due (FB87, lane AB). Claims keep several instances from sending one
    /// delivery twice. A failed pass is logged and tried again at the next interval, so it never stops
    /// the maintenance of runs and proposals.
    /// </summary>
    private async Task DispatchAlertsAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        if (!services.GetRequiredService<Microsoft.Extensions.Options.IOptionsMonitor<NhAssistantOptions>>().CurrentValue.Enabled)
        {
            return;
        }

        try
        {
            await services.GetRequiredService<Alerts.NhAssistantAlertDispatcher>().DispatchAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException and not OutOfMemoryException)
        {
            logger.LogWarning(
                "The delivery of alerts failed ({ExceptionType}); it runs again at the next interval.",
                exception.GetType().Name);
        }
    }

    /// <summary>
    /// How long after its lifetime the set of a bulk decision is kept, so a repeat of its token still
    /// reports its outcome.
    /// </summary>
    internal static readonly TimeSpan DecisionSetRetention = TimeSpan.FromDays(1);

    /// <summary>
    /// Removes the sets of bulk decisions whose lifetime, on the application's clock, ended more than
    /// <see cref="DecisionSetRetention"/> ago.
    /// </summary>
    internal async Task<int> RemoveExpiredDecisionSetsAsync(
        NhAssistantDecisionBatchStore batches,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var removed = await batches.RemoveExpiredAsync(now - DecisionSetRetention, cancellationToken);
        if (removed > 0)
        {
            logger.LogInformation("Assistant run maintenance removed {Count} sets of bulk decisions.", removed);
        }
        return removed;
    }

    /// <summary>
    /// Removes board visits older than the retention and those of groups no longer registered.
    /// </summary>
    internal async Task<int> RemoveStaleBoardVisitsAsync(
        NhAssistantBoardStore boards,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var removed = await boards.RemoveStaleVisitsAsync(
            now - registration.Limits.BoardVisitRetention,
            registration.AgentGroups.Keys.ToArray(),
            cancellationToken);
        if (removed > 0)
        {
            logger.LogInformation("Assistant run maintenance removed {Count} board visits.", removed);
        }
        return removed;
    }

    /// <summary>
    /// Expires the pending proposals of agent threads whose expiry <paramref name="now"/> of the
    /// application's clock reached, or escalates a deferred one once; an escalation starts the
    /// escalation policy's lifetime and reminders at that time. A deferred proposal whose policy
    /// says <see cref="NhAiApprovalExpiryAction.FailRun"/> fails its run; a run that waits inline
    /// for its proposal is ended by its own operation, by the same policy. The escalations of one
    /// pass reach each person once per run (RN6).
    /// </summary>
    private static async Task ExpireAsync(
        NhAssistantRunStore runs,
        NhAssistantApprovalPolicies policies,
        NhAssistantAgentNotifier notifier,
        NhAssistantAgentWorkUpdates workUpdates,
        DateTimeOffset now,
        CancellationToken cancellationToken,
        IServiceProvider services)
    {
        var escalations = new List<(AssistantApproval Approval, AssistantThread Thread)>();
        foreach (var approval in await runs.GetPendingThreadApprovalsAsync(now, BatchSize, cancellationToken))
        {
            var policy = approval.PolicyJson is null ? null : NhAssistantApprovalPolicySnapshot.Deserialize(approval.PolicyJson);
            var escalation = policy is { OnExpiry: NhAiApprovalExpiryAction.Escalate, EscalationPolicyId: { } escalationId }
                ? policies.Find(escalationId)
                : null;
            // An inline run waits on a fixed expiry, so only deferred proposals escalate.
            if (escalation is not null
                && approval.EscalatedAt is null
                && approval.Mode == NhAssistantApprovalModes.Deferred)
            {
                var escalated = await runs.TryTransitionApprovalAsync(
                    approval.Id,
                    [NhAssistantApprovalStatuses.Pending],
                    NhAssistantApprovalStatuses.Pending,
                    new NhAssistantApprovalTransition
                    {
                        ExpiresAt = now.Add(escalation.Lifetime),
                        PolicyJson = NhAssistantApprovalPolicySnapshot.Serialize(escalation),
                        EscalatedAt = now,
                        NextReminderAt = NhAssistantApprovalReminders.Next(escalation, now, 0, now.Add(escalation.Lifetime)),
                        ResetReminders = true
                    },
                    cancellationToken);
                if (escalated && await runs.FindThreadByConversationAsync(approval.ConversationId, cancellationToken) is { } escalatedThread)
                {
                    await workUpdates.PublishAsync(
                        approval.ConversationId,
                        NhAssistantAgentWorkReasons.Proposal,
                        approval.Id,
                        approval.RunId,
                        cancellationToken);
                    // AO-20: the business audit learns that the proposal waits on under the escalation policy.
                    await services.GetRequiredService<NhAssistantAgentEvents>().ProposalAsync(
                        NhAssistantAuditEventKind.AgentProposalEscalated,
                        escalatedThread,
                        approval,
                        NhAssistantProposalInvalidation.SystemActorId,
                        escalation.Id,
                        cancellationToken);
                    escalations.Add((approval, escalatedThread));
                }
                continue;
            }

            var expired = await runs.TryTransitionApprovalAsync(
                approval.Id,
                [NhAssistantApprovalStatuses.Pending],
                NhAssistantApprovalStatuses.Expired,
                NhAssistantApprovalTransition.None,
                cancellationToken);
            if (expired)
            {
                await workUpdates.PublishAsync(
                    approval.ConversationId,
                    NhAssistantAgentWorkReasons.Proposal,
                    approval.Id,
                    approval.RunId,
                    cancellationToken);
                if (approval.Mode == NhAssistantApprovalModes.Deferred)
                {
                    await DeferredProposalExpiredAsync(runs, services, approval, policy, cancellationToken);
                }
                if (approval.ConsultationId is not null)
                {
                    await ConsultationProposalExpiredAsync(runs, notifier, services, approval, cancellationToken);
                }
            }
            // A run that waits inline for the proposal ends through its own operation, whose wait
            // expires at the same time on the same clock: it applies the policy's OnExpiry there,
            // also when this job expired the proposal first. A deferred proposal's run did not
            // wait for it, so its policy fails that run here.
            if (expired
                && policy?.OnExpiry == NhAiApprovalExpiryAction.FailRun
                && approval.Mode == NhAssistantApprovalModes.Deferred
                && approval.RunId is { } runId)
            {
                await runs.TrySetRunStatusAsync(
                    runId,
                    [NhAssistantRunStatuses.Queued, NhAssistantRunStatuses.Running, NhAssistantRunStatuses.WaitingForApproval, NhAssistantRunStatuses.Completed],
                    NhAssistantRunStatuses.Failed,
                    cancellationToken,
                    NhAssistantRunFailureClasses.Policy,
                    NhAssistantErrorCodes.ApprovalExpired);
            }
        }

        await NotifyPerRunAsync(notifier, NhAssistantAgentNotificationKind.ProposalEscalated, escalations, cancellationToken);
    }

    /// <summary>
    /// Records that a deferred proposal expired without a decision (AO-20): as
    /// <see cref="NhAssistantAuditEventKind.AgentProposalWithdrawnAfterEscalation"/> at the end of its escalation,
    /// otherwise as <see cref="NhAssistantAuditEventKind.AgentProposalExpired"/>, with what its policy did on expiry,
    /// the run and the object. A proposal whose thread is gone records nothing.
    /// </summary>
    private static async Task DeferredProposalExpiredAsync(
        NhAssistantRunStore runs,
        IServiceProvider services,
        AssistantApproval approval,
        NhAiApprovalPolicy? policy,
        CancellationToken cancellationToken)
    {
        if (await runs.FindThreadByConversationAsync(approval.ConversationId, cancellationToken) is not { } thread)
        {
            return;
        }

        await services.GetRequiredService<NhAssistantAgentEvents>().ProposalAsync(
            approval.EscalatedAt is null
                ? NhAssistantAuditEventKind.AgentProposalExpired
                : NhAssistantAuditEventKind.AgentProposalWithdrawnAfterEscalation,
            thread,
            approval,
            NhAssistantProposalInvalidation.SystemActorId,
            NhAssistantProposalExpiryActions.Of(policy?.OnExpiry),
            cancellationToken);
    }

    /// <summary>
    /// Ends what waited for an expired consultation proposal (CP24): the audit records the expiry with
    /// its route, a proposal the asker would have decided frees the asking conversation and ends its
    /// consult call, and the asker of a proposal that executes with the agent's rights is told.
    /// </summary>
    private static async Task ConsultationProposalExpiredAsync(
        NhAssistantRunStore runs,
        NhAssistantAgentNotifier notifier,
        IServiceProvider services,
        AssistantApproval approval,
        CancellationToken cancellationToken)
    {
        var thread = await runs.FindThreadByConversationAsync(approval.ConversationId, cancellationToken);
        var expired = await services.GetRequiredService<INhAssistantStore>().FindApprovalAsync(approval.Id, cancellationToken) ?? approval;
        if (thread is not null)
        {
            await services.GetRequiredService<NhAssistantAgentEvents>().ProposalAsync(
                NhAssistantAuditEventKind.ApprovalExpired,
                thread,
                expired,
                NhAssistantAgentEvents.AgentActorPrefix + thread.AgentId,
                NhAssistantErrorCodes.ApprovalExpired,
                cancellationToken);
            await notifier.ConsultationProposalEndedAsync(thread, expired, cancellationToken);
        }

        if (approval.Mode != NhAssistantApprovalModes.Inline
            || await runs.FindConsultationAsync(approval.ConsultationId!.Value, cancellationToken) is not { AskingConversationId: { } askingConversationId } consultation)
        {
            return;
        }

        await runs.EndAskingCallAsync(
            askingConversationId,
            approval.Id,
            NhAssistantToolCallStatuses.Failed,
            NhAssistantErrorCodes.ApprovalExpired,
            cancellationToken);
        if (consultation.AskingTurnId is { } askingTurnId
            && await services.GetRequiredService<INhAssistantStore>().TryReleaseWaitingTurnAsync(askingConversationId, askingTurnId, cancellationToken))
        {
            await services.GetRequiredService<NhAssistantLivePublisher>().PublishChangedAsync(askingConversationId, CancellationToken.None);
        }
    }

    /// <summary>
    /// Sends the reminders of deferred proposals that still wait and are due at <paramref name="now"/>
    /// of the application's clock, each once: every proposal records its reminder, and the reminders
    /// of one pass reach each person once per run (RN6).
    /// </summary>
    private static async Task RemindAsync(
        NhAssistantRunStore runs,
        NhAssistantAgentNotifier notifier,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var reminders = new List<(AssistantApproval Approval, AssistantThread Thread)>();
        foreach (var approval in await runs.GetDueRemindersAsync(now, BatchSize, cancellationToken))
        {
            var policy = approval.PolicyJson is null ? null : NhAssistantApprovalPolicySnapshot.Deserialize(approval.PolicyJson);
            var next = policy is null
                ? null
                : NhAssistantApprovalReminders.Next(policy, NhAssistantApprovalReminders.Since(approval), approval.RemindersSent + 1, approval.ExpiresAt);
            if (!await runs.TryRecordReminderAsync(approval.Id, approval.RemindersSent, next, cancellationToken))
            {
                continue;
            }

            if (await runs.FindThreadByConversationAsync(approval.ConversationId, cancellationToken) is { } thread)
            {
                reminders.Add((approval, thread));
            }
        }

        await NotifyPerRunAsync(notifier, NhAssistantAgentNotificationKind.ProposalExpiring, reminders, cancellationToken);
    }

    /// <summary>
    /// Tells people once per run about the reminders or escalations of one pass (RN6). The policy is
    /// asked per proposal with <paramref name="kind"/>, as before; each recipient then hears once
    /// about the run's objects it picked them for. Proposals without a run are bundled per
    /// consultation, and those of neither each by themselves.
    /// </summary>
    private static async Task NotifyPerRunAsync(
        NhAssistantAgentNotifier notifier,
        NhAssistantAgentNotificationKind kind,
        IReadOnlyList<(AssistantApproval Approval, AssistantThread Thread)> due,
        CancellationToken cancellationToken)
    {
        var sets = due.GroupBy(item => item.Approval.RunId is { } runId
            ? (Set: "run", Id: runId)
            : item.Approval.ConsultationId is { } consultationId
                ? (Set: "consultation", Id: consultationId)
                : (Set: "proposal", Id: item.Approval.Id));
        foreach (var set in sets)
        {
            var first = set.First().Approval;
            // The run's own thread: where its own proposals wait and where it placed the others from.
            var runConversationId = first.RunId is null ? (Guid?)null : first.PlacedFromConversationId ?? first.ConversationId;
            await notifier.NotifyProposalsAsync(
                kind,
                first.RunId,
                runConversationId,
                first.InitiatorActorId,
                shadow: false,
                set.Select(item => new NhAssistantProposalNotice(item.Thread, [item.Approval], item.Approval.InitiatorActorId, 1)).ToArray(),
                cancellationToken);
        }
    }

    /// <summary>
    /// Queues approved deferred proposals that have no execution, of runs and consultations alike,
    /// for example after their agent was stopped. The query leaves out the proposals that stopped
    /// and code-disabled agents hold, so they never hide the ones behind them.
    /// </summary>
    /// <remarks>
    /// Decisions are recorded on the application's clock, so a decision settles a minute after it on
    /// that clock. A forward jump may queue an execution while its decider still does; the
    /// execution's idempotency key makes that one operation.
    /// </remarks>
    private async Task QueueMissingExecutionsAsync(
        NhAssistantRunStore runs,
        NhAssistantProposalDecisions decisions,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var settled = now.AddMinutes(-1);
        var configuredOff = registration.AgentRuns
            .Where(item => !item.Value.Enabled)
            .Select(item => item.Key)
            .ToArray();
        foreach (var approval in await runs.GetHeldExecutionsAsync(settled, configuredOff, BatchSize, cancellationToken))
        {
            var thread = await runs.FindThreadByConversationAsync(approval.ConversationId, cancellationToken);
            if (thread is not null)
            {
                await decisions.EnqueueExecutionAsync(approval, thread, cancellationToken);
            }
        }
    }

    private static async Task DetectInterruptedExecutionsAsync(
        NhAssistantRunStore runs,
        IRepository<NhBackgroundOperation> operations,
        NhAssistantAgentNotifier notifier,
        NhAssistantAgentEvents events,
        NhAssistantAgentWorkUpdates workUpdates,
        CancellationToken cancellationToken)
    {
        var executing = await runs.GetApprovalsInStatusAsync(NhAssistantApprovalStatuses.Executing, BatchSize, cancellationToken);
        if (executing.Count == 0)
        {
            return;
        }

        var operationIds = executing
            .Where(approval => approval.ExecutionOperationId.HasValue)
            .Select(approval => approval.ExecutionOperationId!.Value)
            .ToArray();
        var states = await operations.GetAll()
            .AsNoTracking()
            .Where(operation => operationIds.Contains(operation.Id))
            .Select(operation => new { operation.Id, operation.Status, operation.OperationType })
            .ToDictionaryAsync(operation => operation.Id, cancellationToken);
        foreach (var approval in executing)
        {
            if (approval.ExecutionOperationId is not { } operationId
                || !states.TryGetValue(operationId, out var state)
                || state.Status is not (NhBackgroundOperationStatus.Failed
                    or NhBackgroundOperationStatus.TimedOut
                    or NhBackgroundOperationStatus.Cancelled
                    or NhBackgroundOperationStatus.Succeeded))
            {
                continue;
            }

            // The operation ended while the proposal still says executing: the tool may or may not
            // have written. Only a read or idempotent tool is known to be safe to treat as failed.
            var onceOnly = state.OperationType == NhAssistantAgentRunOperationTypes.ExecuteProposalOnce;
            var status = onceOnly ? NhAssistantApprovalStatuses.ExecutionUnknown : NhAssistantApprovalStatuses.ExecutionFailed;
            var interrupted = await runs.TryTransitionApprovalAsync(
                approval.Id,
                [NhAssistantApprovalStatuses.Executing],
                status,
                new NhAssistantApprovalTransition
                {
                    ExecutionResultCode = onceOnly ? "execution-interrupted" : "execution-failed"
                },
                cancellationToken);
            if (!interrupted || await runs.FindThreadByConversationAsync(approval.ConversationId, cancellationToken) is not { } thread)
            {
                continue;
            }

            await workUpdates.PublishAsync(
                approval.ConversationId,
                NhAssistantAgentWorkReasons.Proposal,
                approval.Id,
                approval.RunId,
                cancellationToken);

            await events.ProposalAsync(
                NhAssistantAuditEventKind.AgentProposalExecuted,
                thread,
                approval,
                NhAssistantAgentEvents.AgentActorPrefix + thread.AgentId,
                status,
                cancellationToken);
            if (onceOnly)
            {
                await notifier.NotifyAsync(
                    NhAssistantAgentNotificationKind.ExecutionUnknown,
                    thread,
                    approval.RunId,
                    approval,
                    approval.InitiatorActorId,
                    shadow: false,
                    cancellationToken);
            }
        }
    }

    /// <summary>
    /// Ends the runs whose background operation ended without ending them: a run that waited inline
    /// for a decision when an operator cancelled its operation, reconciliation failed it as
    /// <c>dispatch-stalled</c> or it failed for good in another way, and a queued or running run whose
    /// operation failed, timed out or succeeded before its handler ended it. The handler never runs
    /// again, so such a run, and the thread it waits in, would otherwise wait for good. Each round
    /// checks one page of runs that have not ended, after the last run it checked, against their
    /// operations by id; an operation that waits, is due or runs is left alone. An operation counts
    /// once it has been terminal for <paramref name="settled"/> on the system clock, its liveness
    /// clock. A running or waiting run whose operation is gone, removed by the cleanup of ended
    /// operations, counts once its last recorded change, its start (or its creation when it never
    /// started), is as long ago. A queued run without its operation is left to
    /// <see cref="RecoverOrphanedRunsAsync"/>, which queues it again. The run ends through
    /// <see cref="NhAssistantRunEnding.EndAfterOperationEndedAsync"/>, whose compare-and-set ends it
    /// once; a later round no longer finds it.
    /// </summary>
    private async Task EndRunsOfEndedOperationsAsync(
        NhAssistantRunStore runs,
        IRepository<NhBackgroundOperation> operations,
        NhAssistantRunEnding ending,
        TimeSpan settled,
        CancellationToken cancellationToken)
    {
        var page = await runs.GetActiveRunsWithOperationAsync(_operationCheckAfter, BatchSize, cancellationToken);
        // A page that is not full reached the newest run: the next round starts at the oldest again.
        _operationCheckAfter = page.Count < BatchSize ? null : (page[^1].CreatedAt, page[^1].Id);
        if (page.Count == 0)
        {
            return;
        }

        var operationIds = page
            .Select(run => run.BackgroundOperationId!.Value)
            .Distinct()
            .ToArray();
        var found = await operations.GetAll()
            .AsNoTracking()
            .Where(operation => operationIds.Contains(operation.Id))
            .Select(operation => new
            {
                operation.Id,
                operation.Status,
                operation.FailureCode,
                EndedAt = operation.CompletedAt ?? operation.LastModifiedDateTime
            })
            .ToDictionaryAsync(operation => operation.Id, cancellationToken);

        var settledBefore = DateTimeOffset.UtcNow - settled;
        foreach (var run in page)
        {
            if (found.TryGetValue(run.BackgroundOperationId!.Value, out var operation))
            {
                if (operation.Status is not (NhBackgroundOperationStatus.Succeeded
                        or NhBackgroundOperationStatus.Failed
                        or NhBackgroundOperationStatus.Cancelled
                        or NhBackgroundOperationStatus.TimedOut)
                    || operation.EndedAt > settledBefore)
                {
                    continue;
                }

                await ending.EndAfterOperationEndedAsync(run, operation.Status, operation.FailureCode, cancellationToken);
                continue;
            }

            // The cleanup removes only operations that ended, so a run that started has outlived its
            // operation; how it ended is no longer known.
            if (run.Status == NhAssistantRunStatuses.Queued || (run.StartedAt ?? run.CreatedAt) > settledBefore)
            {
                continue;
            }

            await ending.EndAfterOperationEndedAsync(run, null, null, cancellationToken);
        }
    }

    /// <summary>
    /// Withdraws the approved inline proposals that their run never executed because it ended first,
    /// such as a run that a person (<c>POST runs/{id}/cancel</c>), the kill switch or subject
    /// retention cancelled after the approval. The cancel leaves such a proposal approved: the run's
    /// operation may still be starting and about to execute it. The job therefore waits until that
    /// operation has been terminal for <paramref name="settled"/> on the system clock, or, when it is
    /// gone, until the run ended as long ago, and then withdraws the proposal through
    /// <see cref="NhAssistantRunEnding.CloseInlineProposalsOfEndedRunAsync"/>, once and without
    /// executing it. An operation that waits, is due or runs is left alone, and so is a proposal that
    /// is executing or whose execution is unknown: <see cref="DetectInterruptedExecutionsAsync"/>
    /// recovers those. Deferred proposals keep their own lifecycle.
    /// </summary>
    private static async Task WithdrawUnexecutedApprovalsOfEndedRunsAsync(
        NhAssistantRunStore runs,
        IRepository<NhBackgroundOperation> operations,
        NhAssistantRunEnding ending,
        TimeSpan settled,
        CancellationToken cancellationToken)
    {
        var ended = await runs.GetEndedRunsWithApprovedInlineProposalsAsync(BatchSize, cancellationToken);
        if (ended.Count == 0)
        {
            return;
        }

        var operationIds = ended
            .Where(run => run.BackgroundOperationId.HasValue)
            .Select(run => run.BackgroundOperationId!.Value)
            .Distinct()
            .ToArray();
        var found = await operations.GetAll()
            .AsNoTracking()
            .Where(operation => operationIds.Contains(operation.Id))
            .Select(operation => new
            {
                operation.Id,
                operation.Status,
                EndedAt = operation.CompletedAt ?? operation.LastModifiedDateTime
            })
            .ToDictionaryAsync(operation => operation.Id, cancellationToken);

        var settledBefore = DateTimeOffset.UtcNow - settled;
        foreach (var run in ended)
        {
            DateTimeOffset quietSince;
            if (run.BackgroundOperationId is { } operationId && found.TryGetValue(operationId, out var operation))
            {
                if (operation.Status is not (NhBackgroundOperationStatus.Succeeded
                    or NhBackgroundOperationStatus.Failed
                    or NhBackgroundOperationStatus.Cancelled
                    or NhBackgroundOperationStatus.TimedOut))
                {
                    continue;
                }

                quietSince = operation.EndedAt;
            }
            else
            {
                // The cleanup removes only operations that ended; the run's end is the last change
                // that is still known.
                quietSince = run.EndedAt ?? run.StartedAt ?? run.CreatedAt;
            }

            if (quietSince > settledBefore)
            {
                continue;
            }

            await ending.CloseInlineProposalsOfEndedRunAsync(run, cancellationToken);
        }
    }

    /// <summary>
    /// Queues a run again whose background operation never committed, because the process stopped
    /// between writing the run and enqueuing its operation; its input is committed. A run whose
    /// thread, agent or subject is gone is cancelled.
    /// </summary>
    private static async Task RecoverOrphanedRunsAsync(
        NhAssistantRunStore runs,
        IRepository<NhBackgroundOperation> operations,
        NhAssistantAgentTriggers triggers,
        CancellationToken cancellationToken)
    {
        var stale = await runs.GetStaleQueuedRunsAsync(DateTimeOffset.UtcNow.AddMinutes(-10), BatchSize, cancellationToken);
        if (stale.Count == 0)
        {
            return;
        }

        var operationIds = stale
            .Where(run => run.BackgroundOperationId.HasValue)
            .Select(run => run.BackgroundOperationId!.Value)
            .ToArray();
        var existing = await operations.GetAll()
            .AsNoTracking()
            .Where(operation => operationIds.Contains(operation.Id))
            .Select(operation => operation.Id)
            .ToListAsync(cancellationToken);
        foreach (var run in stale)
        {
            if (run.BackgroundOperationId is { } operationId && existing.Contains(operationId))
            {
                continue;
            }

            if (await triggers.RequeueOrphanAsync(run, cancellationToken))
            {
                continue;
            }

            await runs.TrySetRunStatusAsync(
                run.Id,
                [NhAssistantRunStatuses.Queued],
                NhAssistantRunStatuses.Cancelled,
                cancellationToken,
                NhAssistantRunFailureClasses.Internal,
                NhAssistantRunStore.OrphanedRunCode);
        }
    }
}
