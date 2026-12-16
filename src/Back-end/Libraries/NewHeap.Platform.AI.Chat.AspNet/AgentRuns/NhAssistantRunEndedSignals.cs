using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Runs;
using NewHeap.Platform.AspNet.Common.Services.BackgroundOperations;
using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.Chat.AspNet.AgentRuns;

/// <summary>
/// The application's typed signal that an agent run ended (AO-11), so a flow that uses an agent as a step
/// continues without polling. Register it with <c>NhAssistantBuilder.AddRunEndedHandler&lt;THandler&gt;()</c>.
/// <para>
/// It is called after the run's end is committed, with the run's facts as
/// <see cref="INhAssistantAgentRunLookup.FindRunAsync"/> reads them at that moment: its status, failure code,
/// typed result (<see cref="NhAssistantAgentRunFacts.ResultJson"/>), skill, the event key a typed start gave it
/// (<see cref="NhAssistantAgentRunFacts.TriggerEventKey"/>) and whether it worked in shadow
/// (<see cref="NhAssistantAgentRunFacts.Shadow"/>): a shadow run's result was checked and kept, and the
/// application decides whether its flow continues on shadow work.
/// </para>
/// <para>
/// Delivery is at least once, with the run id as the key: a background operation per end calls every
/// handler, and calls them all again when one throws, a few times with a growing delay. A handler that has
/// already handled the run's end returns. Every run of every agent ends with a signal, also one an event or a
/// person started; a handler ignores what is not its own, by agent, trigger
/// (<see cref="NhAssistantTriggerIds.ApplicationStep"/>) or event key. A run restarted after it ended signals
/// its next end again. The lookup stays, for an application that reads a run when it needs it.
/// </para>
/// </summary>
public interface INhAssistantAgentRunEndedHandler
{
    /// <summary>
    /// Handles the end of <paramref name="run"/>. It runs in a scope of its own, as a background operation
    /// does, without a person: use the application's own services and transactions.
    /// </summary>
    Task HandleAsync(NhAssistantAgentRunFacts run, CancellationToken cancellationToken);
}

/// <summary>
/// The registration of run-ended handlers (AO-11).
/// </summary>
public static class NhAssistantRunEndedHandlerExtensions
{
    /// <summary>
    /// Registers <typeparamref name="THandler"/> as a scoped <see cref="INhAssistantAgentRunEndedHandler"/>, which
    /// learns of every run's end once it is committed, at least once with the run id as the key. The signal
    /// is a background operation of <c>AddAssistantAgentRuns</c>, on the queue of the assistant's operations.
    /// Several handlers may be registered; each is called for every end.
    /// </summary>
    public static NhAssistantBuilder AddRunEndedHandler<THandler>(this NhAssistantBuilder builder)
        where THandler : class, INhAssistantAgentRunEndedHandler
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.TryAddEnumerable(ServiceDescriptor.Scoped<INhAssistantAgentRunEndedHandler, THandler>());
        builder.Services.TryAddSingleton(new NhAssistantRunEndSignalSwitch());
        builder.Services.TryAddScoped<NhAssistantRunEndedSignals>();
        return builder;
    }
}

/// <summary>
/// The background-operation payload that signals the end of a run to the application's
/// <see cref="INhAssistantAgentRunEndedHandler"/>s (AO-11).
/// </summary>
/// <param name="RunId">The run that ended.</param>
/// <param name="EndedAt">When it ended: one signal per end, also for a run that was restarted.</param>
public sealed record NhAssistantRunEndedRequest(Guid RunId, DateTimeOffset EndedAt);

/// <summary>
/// Queues the signal of a run's end (AO-11): at once after the end, and from the maintenance for an end whose
/// queuing was lost. The end marks the run in the same update (<c>EndSignalPending</c>); queuing clears the
/// mark, and the idempotency key of the end lets a second queuing of the same end add nothing.
/// </summary>
internal sealed class NhAssistantRunEndedSignals(
    NhAssistantRunStore runs,
    IServiceProvider services,
    ILogger<NhAssistantRunEndedSignals> logger)
{
    /// <summary>
    /// How long an end stays to its own queuing before the maintenance queues its signal.
    /// </summary>
    internal static readonly TimeSpan MaintenanceDelay = TimeSpan.FromMinutes(1);

    /// <summary>
    /// The idempotency key of the signal of one end of a run.
    /// </summary>
    internal static string KeyOf(Guid runId, DateTimeOffset endedAt)
    {
        return "run-ended:" + runId.ToString("N") + ":" + endedAt.UtcTicks.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Queues the signal of the run's end, when it ended and is marked for it. A failure is logged and left
    /// to the maintenance.
    /// </summary>
    public async Task QueueAsync(Guid runId, CancellationToken cancellationToken)
    {
        try
        {
            if (await runs.FindRunAsync(runId, cancellationToken) is not { EndSignalPending: true, EndedAt: { } endedAt })
            {
                return;
            }

            await QueueAsync(runId, endedAt, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException and not OutOfMemoryException)
        {
            logger.LogWarning(
                "The end of run {RunId} was not signalled yet ({ExceptionType}); the maintenance signals it.",
                runId,
                exception.GetType().Name);
        }
    }

    /// <summary>
    /// Queues the signals of the ends whose queuing was lost, oldest first, at most <paramref name="take"/>.
    /// </summary>
    public async Task<int> QueuePendingAsync(int take, CancellationToken cancellationToken)
    {
        var pending = await runs.GetPendingEndSignalsAsync(DateTimeOffset.UtcNow - MaintenanceDelay, take, cancellationToken);
        var queued = 0;
        foreach (var (runId, endedAt) in pending)
        {
            if (await QueueAsync(runId, endedAt, cancellationToken))
            {
                queued++;
            }
        }

        return queued;
    }

    private async Task<bool> QueueAsync(Guid runId, DateTimeOffset endedAt, CancellationToken cancellationToken)
    {
        if (services.GetService<INhBackgroundOperationService>() is not { } operations)
        {
            return false;
        }

        var enqueued = await operations.EnqueueAsync(
            new NhAssistantRunEndedRequest(runId, endedAt),
            new NhBackgroundOperationEnqueueOptions
            {
                OwnerAgentKey = NhAssistantProposalInvalidation.SystemActorId,
                IdempotencyKey = KeyOf(runId, endedAt),
                CorrelationId = runId.ToString("N")
            },
            cancellationToken);
        if (!enqueued.Success)
        {
            logger.LogWarning("The end of run {RunId} could not be signalled; the maintenance tries again.", runId);
            return false;
        }

        await runs.ClearEndSignalAsync(runId, endedAt, cancellationToken);
        return true;
    }
}

/// <summary>
/// Calls the application's <see cref="INhAssistantAgentRunEndedHandler"/>s with the facts of a run that ended
/// (AO-11). A handler that throws fails the attempt, so the operation calls every handler again on its retry.
/// A run that no longer exists, or that was restarted and has not ended again, is not signalled.
/// </summary>
internal sealed class NhAssistantRunEndedOperation(
    INhAssistantAgentRunLookup lookup,
    IEnumerable<INhAssistantAgentRunEndedHandler> handlers,
    ILogger<NhAssistantRunEndedOperation> logger) : INhBackgroundOperationHandler<NhAssistantRunEndedRequest>
{
    public async Task<TaskResult> ExecuteAsync(
        NhAssistantRunEndedRequest request,
        INhBackgroundOperationContext context,
        CancellationToken cancellationToken)
    {
        var facts = await lookup.FindRunAsync(request.RunId, cancellationToken: cancellationToken);
        if (facts?.EndedAt is null)
        {
            logger.LogInformation("Run {RunId} is gone or no longer ended; its end is not signalled.", request.RunId);
            return TaskResult.Succeeded();
        }

        foreach (var handler in handlers)
        {
            await handler.HandleAsync(facts, cancellationToken);
        }

        return TaskResult.Succeeded();
    }
}
