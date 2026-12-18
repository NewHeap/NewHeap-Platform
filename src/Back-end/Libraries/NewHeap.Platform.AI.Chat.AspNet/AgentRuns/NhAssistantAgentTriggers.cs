using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NewHeap.Platform.AI.Chat.Collaboration;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Runs;
using NewHeap.Platform.AI.Chat.Runtime;
using NewHeap.Platform.AspNet.Common.DAL;
using NewHeap.Platform.AspNet.Common.DAL.Entities;
using NewHeap.Platform.AspNet.Common.Models.View;
using NewHeap.Platform.AspNet.Common.Services.BackgroundOperations;
using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.Chat.AspNet.AgentRuns;

/// <summary>
/// Starts agents from application events and from people. Publish an event inside the
/// transaction of the domain change, on the context that holds the background operations: the
/// trigger is then recorded as a background operation that fires once the transaction committed,
/// so a rollback leaves nothing behind and a committed change always reaches its agent. Published
/// after the commit, a trigger fires at once.
/// </summary>
public interface INhAssistantAgentTriggers
{
    /// <summary>
    /// Fires every trigger registered for <typeparamref name="TEvent"/>, and queues the proposal
    /// revalidations registered for it with <c>AddProposalRevalidation</c> when an agent has an open
    /// proposal about the event's subject or objects. Inside the application's transaction each
    /// trigger and revalidation is a background operation that runs only once that transaction
    /// committed, and the receipts read <see cref="NhAssistantTriggerOutcomes.Deferred"/>.
    /// <para>
    /// Each agent's state is read once per call before any of its trigger's lambdas run: with the
    /// assistant disabled every receipt is rejected with <c>assistant-disabled</c> and nothing is
    /// queued; a stopped or code-disabled agent's triggers are rejected, audited once per call and
    /// agent; an agent that is off, or a skill the trigger names that is off, ignores them without
    /// an audit (<see cref="NhAssistantTriggerReasons.AgentOff"/>,
    /// <see cref="NhAssistantTriggerReasons.SkillOff"/>); a trigger's <c>When</c> filter decides
    /// next, and then, after the subject function, the named filters of its trigger event that a data
    /// trigger selected (<see cref="NhAssistantTriggerReasons.Filtered"/>,
    /// <see cref="NhAssistantTriggerReasons.FilterMissing"/>). A paused agent's events wait in their thread
    /// (<see cref="NhAssistantTriggerOutcomes.Waiting"/>) until it resumes.
    /// </para>
    /// <para>
    /// Every trigger also fires for the shadow variants of its agent (<c>ShadowOf</c>), with their
    /// own state; the receipts are those of the live agents.
    /// </para>
    /// <para>
    /// A trigger whose <c>Payload</c> is longer as JSON than the payload limit in effect
    /// (<see cref="NhAssistantLimitOptions.MaxInputPayloadCharacters"/>) is rejected with
    /// <see cref="NhAssistantErrorCodes.TriggerPayloadTooLarge"/> before anything is queued, audited and
    /// logged as a warning, also inside the application's transaction; the event's other triggers still
    /// fire. A payload's size depends on the application's data, so read the receipt: split the work, or
    /// raise the limit (AO-14).
    /// </para>
    /// </summary>
    Task<IReadOnlyList<NhAssistantTriggerReceipt>> PublishAsync<TEvent>(
        TEvent evt,
        CancellationToken cancellationToken = default)
        where TEvent : class;

    /// <summary>
    /// Starts an agent on a subject for a person, who becomes the run's initiator. The caller must
    /// already have checked that the person may start the agent. An agent that is off
    /// (<see cref="NhAssistantAgentRunStates.Off"/>) still starts for a person. Inside the
    /// application's transaction the start is deferred until the commit, as in
    /// <see cref="PublishAsync{TEvent}"/>.
    /// </summary>
    Task<NhAssistantTriggerReceipt> StartAsync(
        string agentId,
        NhAiSubjectRef subject,
        string initiatorActorId,
        string? message,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Starts an agent as a step of the application's own flow (AO-11): on a subject, in the skill
    /// <see cref="NhAssistantAgentStart.SkillId"/> names, with <see cref="NhAssistantAgentStart.Payload"/> for
    /// its rules and an idempotency key. Each start is a run of its own (trigger
    /// <see cref="NhAssistantTriggerIds.ApplicationStep"/>), which ends with the typed result of a skill that
    /// declares a result schema; an <c>INhAssistantAgentRunEndedHandler</c> learns when it ended, and
    /// <see cref="INhAssistantAgentRunLookup.FindRunAsync"/> reads it. The start is the application's own work:
    /// an agent or skill that is off ignores it (<see cref="NhAssistantTriggerReasons.AgentOff"/>,
    /// <see cref="NhAssistantTriggerReasons.SkillOff"/>), a paused one lets it wait
    /// (<see cref="NhAssistantTriggerOutcomes.Waiting"/>). A skill the agent does not declare is rejected with
    /// <c>assistant-skill-not-found</c>, a payload longer than the payload of a trigger may be with
    /// <c>assistant-agent-start-payload-too-large</c>. A second start with the same idempotency key for the
    /// same agent answers <see cref="NhAssistantTriggerOutcomes.Deduplicated"/> with the first start's run,
    /// thread and input, whatever it names. Inside the application's transaction the start is deferred until
    /// the commit, as in <see cref="PublishAsync{TEvent}"/>.
    /// </summary>
    /// <exception cref="ArgumentException">The start names no agent or subject, a skill id that is not
    /// dash-case, an empty initiator or an idempotency key that is empty or longer than
    /// <see cref="NhAssistantAgentStart.MaxIdempotencyKeyLength"/>.</exception>
    Task<NhAssistantTriggerReceipt> StartAsync(
        NhAssistantAgentStart start,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Withdraws a step of the application's own flow (AO-22) that <see cref="StartAsync(NhAssistantAgentStart, CancellationToken)"/>
    /// started with <paramref name="idempotencyKey"/> for <paramref name="agentId"/>, for example because the flow was
    /// cancelled or timed out. The key is per agent, across subjects and the agent's live and shadow threads, as for
    /// the start. What happened is the receipt's <see cref="NhAssistantStepWithdrawal.Outcome"/>
    /// (<see cref="NhAssistantStepWithdrawalOutcomes"/>), never an exception:
    /// <list type="bullet">
    /// <item><c>withdrawn</c>: nothing of the step had run. Its input waited, while the agent was paused, or its run
    /// was queued: the input is dropped and that run ends as <c>cancelled</c> before it starts.</item>
    /// <item><c>cancelled</c>: the run that took the step had started; it ends as <c>cancelled</c> at its next safe
    /// point, as a person's cancel ends it, and its open proposals are withdrawn. A call that already ran stays
    /// done.</item>
    /// <item><c>already-ended</c>: the step's run ended before, or the step was withdrawn before; nothing changes.</item>
    /// <item><c>not-found</c>: no step with the key: never started, rejected or ignored, or deferred inside the
    /// application's transaction and not yet fired (withdraw it once the transaction committed, or roll it back).</item>
    /// </list>
    /// A run that ends as <c>cancelled</c> signals its end to the application's
    /// <c>INhAssistantAgentRunEndedHandler</c> as every cancelled run does (status <c>cancelled</c>, failure class
    /// <c>cancelled</c>); a step withdrawn before it had a run signals nothing. The key stays used: a later start with
    /// it answers <c>deduplicated</c>. <c>withdrawn</c> and <c>cancelled</c> are audited as
    /// <see cref="NhAssistantAuditEventKind.AgentStepWithdrawn"/>, by the application.
    /// </summary>
    /// <exception cref="ArgumentException">The agent id is empty, or the key is empty or longer than
    /// <see cref="NhAssistantAgentStart.MaxIdempotencyKeyLength"/>.</exception>
    Task<NhAssistantStepWithdrawal> WithdrawStepAsync(
        string agentId,
        string idempotencyKey,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// What <see cref="INhAssistantAgentTriggers.WithdrawStepAsync"/> did with a step of the application's flow (AO-22).
/// </summary>
/// <param name="Outcome">One of <see cref="NhAssistantStepWithdrawalOutcomes"/>.</param>
/// <param name="RunId">The run of the step, when it had one: the queued run that ended unstarted, the run that is
/// cancelled, or the run that ended before.</param>
/// <param name="ConversationId">The agent's thread the step went to; <see langword="null"/> for <c>not-found</c>.</param>
/// <param name="InputId">The step's input in that thread; <see langword="null"/> for <c>not-found</c>.</param>
public sealed record NhAssistantStepWithdrawal(
    string Outcome,
    Guid? RunId,
    Guid? ConversationId,
    Guid? InputId);

/// <summary>
/// The outcomes of <see cref="INhAssistantAgentTriggers.WithdrawStepAsync"/> (AO-22).
/// </summary>
public static class NhAssistantStepWithdrawalOutcomes
{
    /// <summary>Nothing of the step had run: its input was dropped and a queued run of it ended unstarted.</summary>
    public const string Withdrawn = "withdrawn";

    /// <summary>The step's run had started and ends as cancelled at its next safe point.</summary>
    public const string Cancelled = "cancelled";

    /// <summary>The step's run ended, or the step was withdrawn, before; nothing changed.</summary>
    public const string AlreadyEnded = "already-ended";

    /// <summary>The agent has no step with the key.</summary>
    public const string NotFound = "not-found";
}

/// <summary>
/// A start of an agent as a step of the application's own flow (AO-11), for
/// <see cref="INhAssistantAgentTriggers.StartAsync(NhAssistantAgentStart, CancellationToken)"/>. The platform
/// adds no flow engine: the order of steps, people and waiting stay with the application, which continues on
/// the run's typed result once its end is signalled.
/// </summary>
/// <param name="AgentId">The agent that works on the step.</param>
/// <param name="Subject">What the step is about: the subject of the agent's thread.</param>
public sealed record NhAssistantAgentStart(string AgentId, NhAiSubjectRef Subject)
{
    /// <summary>The longest idempotency key.</summary>
    public const int MaxIdempotencyKeyLength = 200;

    /// <summary>
    /// The skill of the agent the run works in, whose result schema its typed result fits;
    /// <see langword="null"/> lets the agent's rules or triage choose, as for an event without a skill.
    /// </summary>
    public string? SkillId { get; init; }

    /// <summary>
    /// The typed input of the step for the agent's rules: serialized as JSON with the web defaults (a
    /// <see cref="System.Text.Json.JsonElement"/> as it is), at most the payload characters of the limits in
    /// effect (<see cref="NhAssistantLimitOptions.MaxInputPayloadCharacters"/>). A code rule reads it with
    /// <see cref="NhAssistantRuleInput.GetPayload{TPayload}"/>, a rule script as <c>inputs[0].payload</c>; a
    /// model reads <see cref="Message"/>.
    /// </summary>
    public object? Payload { get; init; }

    /// <summary>
    /// The application's key of the step, at most <see cref="MaxIdempotencyKeyLength"/> characters, such as
    /// the id of its flow and step: the same key for the same agent starts one run, and the run records it
    /// as its event key (<see cref="NhAssistantAgentRunFacts.TriggerEventKey"/>). <see langword="null"/> starts
    /// a run each time.
    /// </summary>
    public string? IdempotencyKey { get; init; }

    /// <summary>
    /// The person on whose behalf the application starts the step, when there is one: the run's initiator,
    /// as for an event trigger's <c>Initiator</c>. The application checked that the person may have the
    /// agent work on the subject. <see langword="null"/> for the application's own work.
    /// </summary>
    public string? InitiatorActorId { get; init; }

    /// <summary>
    /// What the agent reads as the step's message, such as the question the step answers; a default text
    /// when left out.
    /// </summary>
    public string? Message { get; init; }
}

/// <param name="TriggerId">The trigger that fired.</param>
/// <param name="Outcome">One of <see cref="NhAssistantTriggerOutcomes"/>.</param>
/// <param name="RunId">The run that received the event, when there is one.</param>
/// <param name="ConversationId">The agent thread; <see langword="null"/> for a deferred trigger.</param>
/// <param name="ReasonCode">Why the trigger was rejected, ignored or deduplicated.</param>
public sealed record NhAssistantTriggerReceipt(
    string TriggerId,
    string Outcome,
    Guid? RunId,
    Guid? ConversationId,
    string? ReasonCode)
{
    /// <summary>
    /// The queued input that holds the event in the agent's thread: the input this fire wrote when it
    /// started, queued, coalesced or let the event wait, and for a deferred fire the input it writes
    /// once the application's transaction committed. Find the run that took it with
    /// <see cref="INhAssistantAgentRunLookup.FindByInputAsync"/>. <see langword="null"/> when the fire
    /// wrote no input: rejected, ignored, deduplicated against an earlier delivery, and a resume.
    /// </summary>
    public Guid? InputId { get; init; }
}

public static class NhAssistantTriggerOutcomes
{
    public const string Started = "started";
    public const string Queued = "queued";
    public const string Coalesced = "coalesced";
    public const string Superseded = "superseded";
    public const string Ignored = "ignored";
    public const string Deduplicated = "deduplicated";
    public const string Rejected = "rejected";

    /// <summary>
    /// The agent is paused: the event waits in its thread, deduplicated by its dedupe key, and
    /// one run per thread claims the waiting events when the agent resumes.
    /// </summary>
    public const string Waiting = "waiting";

    /// <summary>
    /// Published inside the application's transaction: the trigger fires once the transaction
    /// committed, and not at all after a rollback. The receipt names no run or thread yet.
    /// </summary>
    public const string Deferred = "deferred";
}

/// <summary>
/// Why a trigger did not start a run, as <see cref="NhAssistantTriggerReceipt.ReasonCode"/> names it.
/// </summary>
public static class NhAssistantTriggerReasons
{
    /// <summary>
    /// The agent already ran <c>MaxRunsPerSubjectPerDay</c> times on the subject in the last day; the
    /// trigger is rejected. A start by hand answers it as an error with this code (<c>409</c>).
    /// </summary>
    public const string RateLimited = "assistant-trigger-rate-limited";
    public const string Busy = "busy";
    public const string Deduplicated = "deduplicated";

    /// <summary>
    /// The trigger's <c>When</c> filter, or a named filter of its trigger event that a data trigger
    /// selected, refused the event; the outcome is <see cref="NhAssistantTriggerOutcomes.Ignored"/>
    /// and nothing is audited.
    /// </summary>
    public const string Filtered = "filtered";

    /// <summary>
    /// A data trigger selected a filter that its trigger event no longer registers, for example after
    /// a deploy removed it. The trigger fails closed: every event is
    /// <see cref="NhAssistantTriggerOutcomes.Ignored"/> without an audit, and a warning is logged,
    /// until the filter is removed from the trigger or registered again. The run configuration lists
    /// the trigger with the problem <c>unknown-filter</c>.
    /// </summary>
    public const string FilterMissing = "filter-missing";

    /// <summary>
    /// The agent is switched off (<see cref="NhAssistantAgentRunStates.Off"/>): the outcome is
    /// <see cref="NhAssistantTriggerOutcomes.Ignored"/>, no lambda of the trigger ran, nothing waits
    /// and nothing is audited, as for <see cref="Filtered"/>.
    /// </summary>
    public const string AgentOff = "agent-off";

    /// <summary>
    /// The skill the trigger names is switched off while its agent is on; ignored as for
    /// <see cref="AgentOff"/>.
    /// </summary>
    public const string SkillOff = "skill-off";
}

internal sealed record NhAssistantTriggerFire(
    string TriggerId,
    string AgentId,
    NhAiSubjectRef Subject,
    string? InitiatorActorId,
    string Message,
    string? EventKey,
    NhAssistantTriggerConflict Conflict,
    TimeSpan Debounce)
{
    /// <summary>
    /// The payload the trigger stores with the event for the agent's rule handler, as JSON.
    /// </summary>
    public string? PayloadJson { get; init; }

    /// <summary>
    /// The files a person's message carries that waits for the next run (A13); the input keeps their
    /// references, and the run opens them as attachments with the person as actor.
    /// </summary>
    public IReadOnlyList<NhAiFileReference> Files { get; init; } = [];

    /// <summary>
    /// The application's channel a message that waits for the next run came through (EC-3), which its
    /// message in the thread keeps.
    /// </summary>
    public string? Channel { get; init; }

    /// <summary>
    /// The author the application does not know whose message waits for the next run (EC-6). The fire has
    /// no initiator then, and needs no clearance of the start rule: the application vouched for the author
    /// and the agent allows external authors within its limits. Only a <see cref="NhAssistantTriggerIds.QueuedMessage"/>
    /// fire carries one.
    /// </summary>
    public NhAssistantExternalAuthor? ExternalAuthor { get; init; }

    /// <summary>
    /// The channel's id of a message that waits for the next run, so the channel's repeated delivery is
    /// recognized; <see langword="null"/> without one.
    /// </summary>
    public string? ClientMessageId { get; init; }

    /// <summary>
    /// The id of the input this fire writes. A deferred fire carries it, so a retried operation
    /// finds the input it wrote and fires only once.
    /// </summary>
    public Guid? InputId { get; init; }

    /// <summary>
    /// A run for inputs that waited while the agent was paused: the fire writes no input of its
    /// own, and its run claims the waiting ones.
    /// </summary>
    public bool Resume { get; init; }

    /// <summary>
    /// The thread the inputs of a resume wait in. When the work now belongs in the agent's other
    /// thread, because its shadow mode changed, the inputs move there first.
    /// </summary>
    public Guid? ResumeConversationId { get; init; }

    /// <summary>
    /// Who chose <see cref="SkillId"/> when it was not the trigger: the rules or triage of a run
    /// whose work moved to the shadow thread.
    /// </summary>
    public string? SkillChosenBy { get; init; }

    /// <summary>
    /// The skill the trigger names; <see langword="null"/> lets the agent's rules or triage choose.
    /// </summary>
    public string? SkillId { get; init; }

    /// <summary>
    /// The run of another agent whose recorded inputs this fire replays; its run records it.
    /// </summary>
    public Guid? ReplayOfRunId { get; init; }

    /// <summary>
    /// The fire evaluates the candidate version <see cref="SkillVersion"/> of its data skill: its run
    /// works in the agent's shadow thread, next to the live version's run on the same event.
    /// </summary>
    public bool SkillCandidate { get; init; }

    /// <summary>
    /// The version of the data skill a candidate fire evaluates.
    /// </summary>
    public int? SkillVersion { get; init; }

    /// <summary>
    /// The fire evaluates the candidate version <see cref="TriggerVersion"/> of the data trigger
    /// <see cref="TriggerId"/>: its run works in the agent's shadow thread, in the live version of its
    /// skill, next to the live trigger's work, which it never joins.
    /// </summary>
    public bool TriggerCandidate { get; init; }

    /// <summary>
    /// The version of the data trigger the fire's run records; <see langword="null"/> takes the
    /// version of <see cref="TriggerId"/> in effect, which a trigger in code does not have.
    /// </summary>
    public int? TriggerVersion { get; init; }

    /// <summary>
    /// The fire continues work in shadow, such as the follow-up of a hand-off whose target or source
    /// worked in shadow: its run works in the agent's shadow thread whatever the agent's own mode, so
    /// shadow work never starts live work. While the agent or skill is paused it is ignored, because
    /// a resume would move a waiting input to the live thread of an agent that works live by then.
    /// </summary>
    public bool Shadow { get; init; }

    /// <summary>
    /// The further recorded inputs of the replayed run, written after the fire's own input.
    /// </summary>
    public IReadOnlyList<NhAssistantReplayedInput> ReplayedInputs { get; init; } = [];

    /// <summary>
    /// What started the work, one of <see cref="NhAssistantTriggerKinds"/>, when the fire continues
    /// the work of an earlier run, which recorded it; <see langword="null"/> takes the kind of
    /// <see cref="TriggerId"/>.
    /// </summary>
    public string? TriggerKind { get; init; }

    /// <summary>
    /// The tenant of the person who starts the work by hand or asks an agent for it: the subject must
    /// be described in that tenant and its thread stored under it, or the fire is refused as for an
    /// unknown subject before a thread or run is made. <see langword="null"/> for the application's
    /// events, schedules, webhooks and follow-ups, which name their subject themselves.
    /// </summary>
    public NhAssistantTenantBinding? Tenant { get; init; }

    /// <summary>
    /// That the start rule admitted <see cref="InitiatorActorId"/> to start <see cref="AgentId"/> on
    /// <see cref="Subject"/> (K9). A fire a person asks for, a start by hand, a message to a busy
    /// thread or a request through another assistant, creates nothing without it.
    /// </summary>
    public NhAssistantStartClearance? StartClearance { get; init; }

    /// <summary>
    /// The person's chat a request through another assistant was made in, where its run posts the
    /// answer once it completes (FB29); its run keeps it. <see langword="null"/> for every other fire.
    /// </summary>
    public Guid? AskingConversationId { get; init; }

    /// <summary>
    /// The turn of <see cref="AskingConversationId"/> that made the request.
    /// </summary>
    public Guid? AskingTurnId { get; init; }
}

/// <summary>
/// One recorded input a replay writes again.
/// </summary>
internal sealed record NhAssistantReplayedInput(string? TriggerId, string Text, string? PayloadJson);

internal sealed class NhAssistantAgentTriggers(
    NhAssistantRegistrationState registration,
    NhAssistantAgentCatalog agents,
    NhAssistantSubjectAccessService subjects,
    NhAssistantThreadService threads,
    NhAssistantRunStore runs,
    NhAssistantAgentEvents events,
    IOptionsMonitor<NhAssistantOptions> assistantOptions,
    NhAssistantAdminStore admin,
    NhAssistantRunConfigurations configurations,
    IServiceProvider services,
    ILogger<NhAssistantAgentTriggers> logger,
    NhAssistantWorksOnRule worksOn,
    NhAssistantTenancy tenancy) : INhAssistantAgentTriggers
{
    /// <summary>
    /// The threads one resume starts runs for per batch; a resume continues with further batches.
    /// </summary>
    private const int ResumeBatchSize = 100;

    /// <summary>
    /// Background operations are needed only once an agent runs; hosts without agents do not
    /// register them.
    /// </summary>
    private INhBackgroundOperationService Operations => services.GetRequiredService<INhBackgroundOperationService>();

    public async Task<IReadOnlyList<NhAssistantTriggerReceipt>> PublishAsync<TEvent>(
        TEvent evt,
        CancellationToken cancellationToken = default)
        where TEvent : class
    {
        ArgumentNullException.ThrowIfNull(evt);
        await configurations.EnsureCurrentAsync(cancellationToken);
        var matching = registration.Triggers.Values
            .Where(trigger => trigger.Source == NhAssistantTriggerSource.Event && trigger.EventType == typeof(TEvent))
            .ToArray();
        if (NhAssistantAgentWorkGate.RefusalOf(assistantOptions) is { } refusal)
        {
            // Off means off: no trigger's lambda runs and nothing is queued or audited. With agent work
            // off the open proposals the event concerns are still revalidated, because people keep
            // deciding them (FB17).
            if (refusal == NhAssistantErrorCodes.AgentWorkOff)
            {
                await QueueRevalidationsAsync(evt, cancellationToken);
            }

            return matching
                .Select(trigger => new NhAssistantTriggerReceipt(
                    trigger.Id,
                    NhAssistantTriggerOutcomes.Rejected,
                    null,
                    null,
                    refusal))
                .ToArray();
        }

        await QueueRevalidationsAsync(evt, cancellationToken);
        var receipts = new List<NhAssistantTriggerReceipt>();
        var refusals = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var trigger in matching)
        {
            var live = await RefuseAgentAsync(trigger, trigger.AgentId, trigger.SkillId, refusals, cancellationToken);
            var variants = await AcceptingVariantsAsync(trigger, refusals, refusePaused: false, cancellationToken);
            if (live is not null && variants.Count == 0)
            {
                receipts.Add(live);
                continue;
            }
            if (FilterRefusal(trigger, evt, out var subject) is { } filtered)
            {
                receipts.Add(live ?? Ignored(trigger.Id, filtered));
                continue;
            }

            var fire = new NhAssistantTriggerFire(
                trigger.Id,
                trigger.AgentId,
                subject ?? trigger.Subject(evt),
                trigger.Initiator(evt),
                trigger.Message(evt),
                trigger.Dedupe(evt),
                trigger.Conflict,
                trigger.Debounce)
            {
                SkillId = trigger.SkillId
            };
            if (PayloadRefusal(trigger, evt, out var payloadJson) is { } tooLarge)
            {
                // AO-14: the payload's size depends on the application's data, so the publisher reads the
                // refusal from the receipt; the event's other triggers still fire.
                receipts.Add(live ?? await RefuseFireAsync(fire, tooLarge, cancellationToken));
                foreach (var variant in variants)
                {
                    await RefuseFireAsync(fire with { AgentId = variant, SkillId = SkillFor(trigger, variant) }, tooLarge, cancellationToken);
                }

                continue;
            }

            fire = fire with { PayloadJson = payloadJson };
            receipts.Add(live ?? await FireOrRefuseAsync(fire, cancellationToken));
            foreach (var variant in variants)
            {
                // A variant gets the same event; publishers read the live agent's receipt.
                await FireOrRefuseAsync(fire with { AgentId = variant, SkillId = SkillFor(trigger, variant) }, cancellationToken);
            }
        }

        await FireTriggerCandidatesAsync(evt, refusals, cancellationToken);
        return receipts;
    }

    /// <summary>
    /// Fires the candidate versions of data triggers on the event: each with its own filters, subject,
    /// conflict and debounce, for the trigger's own agent only, into its shadow thread. Publishers read
    /// the live triggers' receipts; a candidate adds none, and what becomes of it never changes the
    /// live version's work.
    /// </summary>
    private async Task FireTriggerCandidatesAsync<TEvent>(
        TEvent evt,
        Dictionary<string, string?> refusals,
        CancellationToken cancellationToken)
        where TEvent : class
    {
        var candidates = registration.TriggerCandidates.Values
            .Where(trigger => trigger.Source == NhAssistantTriggerSource.Event && trigger.EventType == typeof(TEvent))
            .ToArray();
        foreach (var candidate in candidates)
        {
            if (await RefuseAgentAsync(candidate, candidate.AgentId, candidate.SkillId, refusals, cancellationToken) is not null
                || FilterRefusal(candidate, evt, out var subject) is not null)
            {
                continue;
            }

            var fire = CandidateFire(
                candidate,
                new NhAssistantTriggerFire(
                    candidate.Id,
                    candidate.AgentId,
                    subject ?? candidate.Subject(evt),
                    candidate.Initiator(evt),
                    candidate.Message(evt),
                    candidate.Dedupe(evt),
                    candidate.Conflict,
                    candidate.Debounce)
                {
                    SkillId = candidate.SkillId
                });
            if (PayloadRefusal(candidate, evt, out var payloadJson) is { } tooLarge)
            {
                await RefuseFireAsync(fire, tooLarge, cancellationToken);
                continue;
            }

            await FireOrRefuseAsync(fire with { PayloadJson = payloadJson }, cancellationToken);
        }
    }

    /// <summary>
    /// The fire of a trigger's candidate version: it records the candidate's version and the kind of
    /// its source, and its dedupe key is the event's own per candidate version, so a repeated delivery
    /// starts one candidate run as it starts one live run, and the two never deduplicate each other.
    /// </summary>
    private static NhAssistantTriggerFire CandidateFire(NhAssistantTriggerDefinition candidate, NhAssistantTriggerFire fire)
    {
        return fire with
        {
            TriggerCandidate = true,
            TriggerVersion = candidate.DataVersion,
            TriggerKind = candidate.Source switch
            {
                NhAssistantTriggerSource.Schedule => NhAssistantTriggerKinds.Schedule,
                NhAssistantTriggerSource.Webhook => NhAssistantTriggerKinds.Webhook,
                _ => NhAssistantTriggerKinds.Event
            },
            EventKey = TriggerCandidateKey(fire.EventKey, candidate.DataVersion)
        };
    }

    /// <summary>
    /// The dedupe key of a trigger candidate's fire: the event's own, per candidate version.
    /// </summary>
    internal static string? TriggerCandidateKey(string? eventKey, int? version)
    {
        if (eventKey is null)
        {
            return null;
        }

        var suffix = ":trigger-candidate-" + version?.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return eventKey.Length + suffix.Length <= 256
            ? eventKey + suffix
            : NhAssistantAgentCatalog.ComputeHash(eventKey) + suffix;
    }

    /// <summary>
    /// Fires or defers a published event, or refuses it at once when the agent does not work on the
    /// event's subject type: the type is known only now, and a refusal needs no background operation.
    /// The refusal is audited like every fire.
    /// </summary>
    private async Task<NhAssistantTriggerReceipt> FireOrRefuseAsync(
        NhAssistantTriggerFire fire,
        CancellationToken cancellationToken)
    {
        if (worksOn.RefusalOf(fire.AgentId, fire.Subject) is { } refusal)
        {
            var receipt = Rejected(fire, null, refusal);
            await AuditFireAsync(fire, receipt, cancellationToken);
            return receipt;
        }

        return await FireOrDeferAsync(fire, cancellationToken);
    }

    /// <summary>
    /// Whether the trigger is defined as data and in shadow: its runs work in the shadow thread.
    /// </summary>
    internal bool IsTriggerShadow(string? triggerId)
    {
        return triggerId is not null && registration.Triggers.TryGetValue(triggerId, out var trigger) && trigger.Shadow;
    }

    /// <summary>
    /// The shadow variants of an agent (<c>ShadowOf</c>), which receive its triggers too.
    /// </summary>
    internal IReadOnlyList<string> VariantsOf(string agentId)
    {
        return registration.AgentRuns.Values
            .Where(options => string.Equals(options.ShadowOfAgentId, agentId, StringComparison.Ordinal))
            .Select(options => options.AgentId)
            .ToArray();
    }

    /// <summary>
    /// Who chose the skill of a run that a fire names: the follow-up of a proposal continues in the
    /// skill of the run that made it; every other fire names its trigger's skill.
    /// </summary>
    private static string ChooserOf(string triggerId)
    {
        return triggerId is NhAssistantTriggerIds.ProposalExecuted or NhAssistantTriggerIds.ProposalDecided
            ? NhAssistantSkillChoosers.FollowUp
            : NhAssistantSkillChoosers.Trigger;
    }

    /// <summary>
    /// The skill a trigger names for <paramref name="agentId"/>: the trigger's skill when the agent
    /// declares it. A variant without that skill routes the run itself.
    /// </summary>
    internal string? SkillFor(NhAssistantTriggerDefinition trigger, string agentId)
    {
        return trigger.SkillId is { } skillId
               && registration.AgentRuns.TryGetValue(agentId, out var options)
               && options.Skills.ContainsKey(skillId)
            ? skillId
            : null;
    }

    /// <summary>
    /// The variants of the trigger's agent that take it now, each refusal audited once per agent in
    /// <paramref name="refusals"/>. With <paramref name="refusePaused"/> a paused variant takes none,
    /// as for schedule ticks.
    /// </summary>
    internal async Task<IReadOnlyList<string>> AcceptingVariantsAsync(
        NhAssistantTriggerDefinition trigger,
        Dictionary<string, string?>? refusals,
        bool refusePaused,
        CancellationToken cancellationToken)
    {
        var accepting = new List<string>();
        foreach (var variant in VariantsOf(trigger.AgentId))
        {
            if (await RefuseAgentAsync(trigger, variant, SkillFor(trigger, variant), refusals, cancellationToken, refusePaused) is null)
            {
                accepting.Add(variant);
            }
        }

        return accepting;
    }

    /// <summary>
    /// Why the trigger takes no interest in the event, before its message, dedupe or payload
    /// functions run: its <c>When</c> refuses it, a named filter its data trigger selected refuses it
    /// (<see cref="NhAssistantTriggerReasons.Filtered"/>), or its event no longer registers such a
    /// filter (<see cref="NhAssistantTriggerReasons.FilterMissing"/>). <see langword="null"/> when
    /// the event concerns the trigger. The filters run after the subject function and learn the
    /// subject; <paramref name="subject"/> is that subject when the filters read it, so the fire does
    /// not ask for it again. The filters decide for the trigger's own agent; its shadow variants
    /// receive what that agent receives.
    /// </summary>
    private string? FilterRefusal(NhAssistantTriggerDefinition trigger, object evt, out NhAiSubjectRef? subject)
    {
        subject = null;
        if (trigger.When is { } when && !when(evt))
        {
            return NhAssistantTriggerReasons.Filtered;
        }
        if (trigger.MissingFilters.Count > 0)
        {
            // Fail closed: without the filter nobody knows what it would have skipped.
            logger.LogWarning(
                "Data trigger {TriggerId} of agent {AgentId} ignored an event because its event no longer registers the filters {Filters}.",
                trigger.Id,
                trigger.AgentId,
                string.Join(", ", trigger.MissingFilters));
            return NhAssistantTriggerReasons.FilterMissing;
        }
        if (trigger.Filters.Count == 0)
        {
            return null;
        }

        subject = trigger.Subject(evt);
        var context = new NhAssistantTriggerFilterContext(
            trigger.AgentId,
            trigger.SkillId,
            trigger.Id,
            NhAssistantAgentEvents.AgentActorPrefix + trigger.AgentId,
            subject)
        {
            // AO-23: the agent's work the event is published in, read where the publisher runs.
            Cause = NhAssistantTriggerCause.Current()
        };
        foreach (var filter in trigger.Filters)
        {
            if (!filter.Accepts(evt, context))
            {
                return NhAssistantTriggerReasons.Filtered;
            }
        }

        return null;
    }

    /// <summary>
    /// Queues one revalidation per registration for <typeparamref name="TEvent"/> whose subject or
    /// objects have open agent proposals; most events find none and queue nothing. The operation
    /// joins the application's transaction like a run does. A proposal made between this check and
    /// the commit is not revalidated, but the decision and the execution still check it.
    /// </summary>
    private async Task QueueRevalidationsAsync<TEvent>(TEvent evt, CancellationToken cancellationToken)
        where TEvent : class
    {
        if (!registration.ProposalGuards.Any(guard => guard.Stages.HasFlag(NhAiProposalGuardStages.Revalidation)))
        {
            // Without a guard that revalidates, nothing could close.
            return;
        }

        foreach (var revalidation in registration.Revalidations.Where(item => item.EventType == typeof(TEvent)))
        {
            var subject = revalidation.Subject?.Invoke(evt);
            var keys = (revalidation.Keys?.Invoke(evt) ?? [])
                .Where(key => key is not null)
                .Distinct()
                .Take(NhAssistantLimits.MaxRevalidationKeys)
                .ToArray();
            var scopeKey = keys.Length == 0 ? null : revalidation.ScopeKey(evt);
            if (subject is not null && !await runs.HasOpenProposalsForSubjectAsync(subject, cancellationToken))
            {
                subject = null;
            }
            if (keys.Length > 0
                && !await runs.HasOpenProposalsByKeysAsync(
                    scopeKey ?? NhAiSubjectInfo.CreateScopeKey(null, null),
                    keys,
                    cancellationToken))
            {
                keys = [];
            }
            if (subject is null && keys.Length == 0)
            {
                continue;
            }

            var operations = services.GetService<INhBackgroundOperationService>();
            if (operations is null)
            {
                logger.LogWarning(
                    "Proposal revalidation for {EventType} needs background operations with AddAssistantAgentRuns.",
                    typeof(TEvent).Name);
                return;
            }

            var enqueued = await operations.EnqueueAsync(
                new NhAssistantRevalidateProposalsRequest(subject, keys, keys.Length == 0 ? null : scopeKey),
                new NhBackgroundOperationEnqueueOptions
                {
                    OwnerAgentKey = NhAssistantProposalInvalidation.SystemActorId,
                    IdempotencyKey = Guid.NewGuid().ToString("N"),
                    DomainObjectType = subject?.Type,
                    DomainObjectId = subject?.Id
                },
                cancellationToken);
            if (!enqueued.Success)
            {
                logger.LogWarning(
                    "Proposal revalidation for {EventType} could not be queued.",
                    typeof(TEvent).Name);
            }
        }
    }

    public async Task<NhAssistantTriggerReceipt> StartAsync(
        string agentId,
        NhAiSubjectRef subject,
        string initiatorActorId,
        string? message,
        CancellationToken cancellationToken = default)
    {
        // The application checked that the person may start the agent, as this method asks of it.
        var fire = Manual(agentId, subject, initiatorActorId, message) with
        {
            StartClearance = new NhAssistantStartClearance(agentId, subject, initiatorActorId)
        };
        if (await RefusalOfAsync(agentId, refusePaused: false, cancellationToken) is { } refusal)
        {
            if (!NhAssistantAgentWorkGate.IsHostRefusal(refusal))
            {
                await events.TriggerAsync(agentId, null, fire.TriggerId, null, subject, initiatorActorId, refusal, accepted: false, cancellationToken);
            }

            return Rejected(fire, null, refusal);
        }

        return await FireOrDeferAsync(fire, cancellationToken);
    }

    /// <summary>
    /// The message of a typed start that names none.
    /// </summary>
    internal const string DefaultStepMessage = "Work on this step of the application's flow.";

    public async Task<NhAssistantTriggerReceipt> StartAsync(
        NhAssistantAgentStart start,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(start);
        ArgumentException.ThrowIfNullOrWhiteSpace(start.AgentId, nameof(start));
        ArgumentNullException.ThrowIfNull(start.Subject, nameof(start));
        if (start.SkillId is not null && !NhAiSubjectRef.IsValidType(start.SkillId))
        {
            throw new ArgumentException("A skill id is a dash-case identifier.", nameof(start));
        }
        if (start.IdempotencyKey is { } key
            && (string.IsNullOrWhiteSpace(key) || key.Length > NhAssistantAgentStart.MaxIdempotencyKeyLength))
        {
            throw new ArgumentException(
                $"An idempotency key has 1 to {NhAssistantAgentStart.MaxIdempotencyKeyLength} characters.",
                nameof(start));
        }
        if (start.InitiatorActorId is not null && string.IsNullOrWhiteSpace(start.InitiatorActorId))
        {
            throw new ArgumentException("An initiator is an actor id.", nameof(start));
        }

        var fire = new NhAssistantTriggerFire(
            NhAssistantTriggerIds.ApplicationStep,
            start.AgentId,
            start.Subject,
            start.InitiatorActorId,
            string.IsNullOrWhiteSpace(start.Message) ? DefaultStepMessage : start.Message.Trim(),
            start.IdempotencyKey,
            // Every step is a run of its own: it never joins or replaces the work of another one.
            NhAssistantTriggerConflict.Queue,
            TimeSpan.Zero)
        {
            SkillId = start.SkillId
        };
        if (await RefusalOfAsync(start.AgentId, refusePaused: false, cancellationToken) is { } refusal)
        {
            if (!NhAssistantAgentWorkGate.IsHostRefusal(refusal))
            {
                await events.TriggerAsync(start.AgentId, null, fire.TriggerId, null, start.Subject, start.InitiatorActorId, refusal, accepted: false, cancellationToken, start.SkillId);
            }

            return Rejected(fire, null, refusal);
        }

        var refused = StepRefusal(start, out var payloadJson);
        if (refused is not null)
        {
            var receipt = Rejected(fire, null, refused);
            await AuditFireAsync(fire, receipt, cancellationToken);
            return receipt;
        }
        if (start.IdempotencyKey is { } idempotencyKey
            && await services.GetRequiredService<INhAssistantAgentRunLookup>()
                .FindByEventAsync(start.AgentId, NhAssistantTriggerIds.ApplicationStep, idempotencyKey, cancellationToken: cancellationToken) is { } first)
        {
            // The first start with the key, in whatever thread it went: its run, thread and input.
            var repeated = new NhAssistantTriggerReceipt(
                fire.TriggerId,
                NhAssistantTriggerOutcomes.Deduplicated,
                first.RunId,
                first.ConversationId,
                NhAssistantTriggerReasons.Deduplicated)
            {
                InputId = first.InputId
            };
            await AuditFireAsync(fire, repeated, cancellationToken);
            return repeated;
        }

        return await FireOrDeferAsync(fire with { PayloadJson = payloadJson }, cancellationToken);
    }

    public async Task<NhAssistantStepWithdrawal> WithdrawStepAsync(
        string agentId,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(agentId);
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > NhAssistantAgentStart.MaxIdempotencyKeyLength)
        {
            throw new ArgumentException(
                $"An idempotency key has 1 to {NhAssistantAgentStart.MaxIdempotencyKeyLength} characters.",
                nameof(idempotencyKey));
        }

        // The first input with the key, in whatever thread the step went, as the start's deduplication finds it.
        var found = await runs.FindEventInputAsync(
            agentId,
            NhAssistantTriggerIds.ApplicationStep,
            idempotencyKey,
            tenantId: null,
            tenantTakesPartInWholeApplication: false,
            cancellationToken);
        if (found is not { } match)
        {
            return new NhAssistantStepWithdrawal(NhAssistantStepWithdrawalOutcomes.NotFound, null, null, null);
        }

        var input = match.Input;
        var thread = match.Thread;

        if (input.ConsumedAt is null)
        {
            // The step has not started: its input waits, alone while the agent is paused or for the run it queued.
            var stepRun = await runs.FindRunByEventKeyAsync(thread.ConversationId, NhAssistantTriggerIds.ApplicationStep, idempotencyKey, cancellationToken);
            if (await runs.TryDropWaitingInputAsync(input.Id, cancellationToken))
            {
                // A queued run of the step ends before it starts; one that started before it claimed the input ends
                // at its next safe point.
                var outcome = NhAssistantStepWithdrawalOutcomes.Withdrawn;
                if (stepRun is not null && !NhAssistantRunStatuses.IsTerminal(stepRun.Status))
                {
                    await CancelStepRunAsync(stepRun, thread, cancellationToken);
                    if (stepRun.Status != NhAssistantRunStatuses.Queued)
                    {
                        outcome = NhAssistantStepWithdrawalOutcomes.Cancelled;
                    }
                }

                await events.StepWithdrawnAsync(thread, stepRun?.Id, input.SkillId, outcome, cancellationToken);
                return new NhAssistantStepWithdrawal(outcome, stepRun?.Id, thread.ConversationId, input.Id);
            }

            // A run claimed the input at the same moment: the step has started after all.
            input = (await runs.FindInputWithThreadAsync(input.Id, cancellationToken))?.Input ?? input;
        }

        if (input.ConsumedByRunId is not { } runId)
        {
            // Dropped before: withdrawn earlier, or with its thread when its subject was gone.
            return new NhAssistantStepWithdrawal(NhAssistantStepWithdrawalOutcomes.AlreadyEnded, null, thread.ConversationId, input.Id);
        }

        var run = await runs.FindRunAsync(runId, cancellationToken);
        if (run is null || NhAssistantRunStatuses.IsTerminal(run.Status))
        {
            return new NhAssistantStepWithdrawal(NhAssistantStepWithdrawalOutcomes.AlreadyEnded, runId, thread.ConversationId, input.Id);
        }

        await CancelStepRunAsync(run, thread, cancellationToken);
        await events.StepWithdrawnAsync(thread, run.Id, run.SkillId, NhAssistantStepWithdrawalOutcomes.Cancelled, cancellationToken);
        return new NhAssistantStepWithdrawal(NhAssistantStepWithdrawalOutcomes.Cancelled, run.Id, thread.ConversationId, input.Id);
    }

    /// <summary>
    /// Cancels the run of a withdrawn step as a person's cancel does, in the application's name and as the run's
    /// owner: open proposals are withdrawn, a queued run ends now and a running one at its next safe point, and the
    /// end is signalled to the application's handlers.
    /// </summary>
    private Task CancelStepRunAsync(AssistantRun run, AssistantThread thread, CancellationToken cancellationToken)
    {
        return services.GetRequiredService<NhAssistantRunCancellation>().CancelAsync(
            run,
            NhAssistantSpeakers.ApplicationActorId,
            OwnerActor(thread, run.AccountableOwnerId),
            cancellationToken);
    }

    /// <summary>
    /// Why a typed start is refused before anything is queued: a skill its agent does not declare, or a
    /// payload over the limit in effect (AO-6); <paramref name="payloadJson"/> is the payload as JSON.
    /// </summary>
    private string? StepRefusal(NhAssistantAgentStart start, out string? payloadJson)
    {
        payloadJson = null;
        if (start.SkillId is { } skillId
            && !(registration.AgentRuns.TryGetValue(start.AgentId, out var options) && options.Skills.ContainsKey(skillId)))
        {
            return NhAssistantErrorCodes.SkillNotFound;
        }
        if (start.Payload is not { } payload)
        {
            return null;
        }

        payloadJson = payload is JsonElement element
            ? element.GetRawText()
            : JsonSerializer.Serialize(payload, payload.GetType(), JsonSerializerOptions.Web);
        return payloadJson.Length > NhAssistantLimitResolver.CurrentOf(services).MaxInputPayloadCharacters
            ? NhAssistantErrorCodes.AgentStartPayloadTooLarge
            : null;
    }

    /// <summary>
    /// Why the agent takes no triggers now, before any of a trigger's lambdas runs: the assistant
    /// is disabled or agent work is off on this host (<see cref="NhAssistantAgentWorkGate"/>), the
    /// agent is not configured, disabled in code or stopped, with <paramref name="refusePaused"/>
    /// paused, or with <paramref name="refuseOff"/> switched off
    /// (<see cref="NhAssistantErrorCodes.AgentOff"/>). <see langword="null"/> when it takes them.
    /// People's own starts pass <paramref name="refuseOff"/> <see langword="false"/>: an agent that
    /// is off still works for them.
    /// </summary>
    internal async Task<string?> RefusalOfAsync(
        string agentId,
        bool refusePaused,
        CancellationToken cancellationToken,
        bool refuseOff = false)
    {
        if (NhAssistantAgentWorkGate.RefusalOf(assistantOptions) is { } refusal)
        {
            return refusal;
        }

        return await AgentRefusalOfAsync(agentId, refusePaused, cancellationToken, refuseOff);
    }

    /// <summary>
    /// Why the agent itself takes nothing now, whatever this host allows: the agent is not configured,
    /// disabled in code or stopped, with <paramref name="refusePaused"/> paused, or with
    /// <paramref name="refuseOff"/> switched off. <see cref="RefusalOfAsync"/> asks the gate of agent
    /// work first; what is no agent work, such as a proposal the application records for a person
    /// (<see cref="INhAssistantProposals"/>), checks that the assistant is enabled and then asks this
    /// alone.
    /// </summary>
    internal async Task<string?> AgentRefusalOfAsync(
        string agentId,
        bool refusePaused,
        CancellationToken cancellationToken,
        bool refuseOff = false)
    {
        if (!registration.AgentRuns.TryGetValue(agentId, out var runOptions))
        {
            return NhAssistantErrorCodes.AgentNotConfigured;
        }
        if (!runOptions.Enabled)
        {
            return NhAssistantErrorCodes.AgentConfiguredOff;
        }

        return await agents.FindRunStateAsync(agentId, cancellationToken) switch
        {
            null => NhAssistantErrorCodes.AgentNotFound,
            NhAssistantAgentRunStates.Stopped => NhAssistantErrorCodes.AgentStopped,
            NhAssistantAgentRunStates.Paused when refusePaused => NhAssistantErrorCodes.AgentPaused,
            NhAssistantAgentRunStates.Off when refuseOff => NhAssistantErrorCodes.AgentOff,
            _ => null
        };
    }

    /// <summary>
    /// Whether a fire is work the agent takes on by itself, which an agent or skill that is off
    /// ignores: events, schedules, webhooks, hand-offs, follow-ups and replays. People's own starts,
    /// their messages and requests through another assistant still start it, and so does the
    /// continuation of work it already accepted.
    /// </summary>
    private static bool IsAutomatic(NhAssistantTriggerFire fire)
    {
        return !fire.Resume && !NhAssistantTriggerIds.IsAskedByPerson(fire.TriggerId);
    }

    /// <summary>
    /// Whether the fire starts work a person asks for, which needs the start rule's clearance: a start
    /// by hand, a message to a busy thread or a request through another assistant. The continuation of
    /// work the agent already accepted and a replay into a shadow variant start nothing new for anyone.
    /// </summary>
    private static bool NeedsStartClearance(NhAssistantTriggerFire fire)
    {
        return !fire.Resume
               && fire.ReplayOfRunId is null
               && fire.ExternalAuthor is null
               && NhAssistantTriggerIds.IsAskedByPerson(fire.TriggerId);
    }

    private static NhAssistantTriggerReceipt Ignored(string triggerId, string reason)
    {
        return new NhAssistantTriggerReceipt(triggerId, NhAssistantTriggerOutcomes.Ignored, null, null, reason);
    }

    /// <summary>
    /// Whether a receipt says that an agent or skill that is off ignored the trigger, which is not
    /// audited.
    /// </summary>
    internal static bool IsIgnoredWhileOff(NhAssistantTriggerReceipt receipt)
    {
        return receipt.Outcome == NhAssistantTriggerOutcomes.Ignored
               && receipt.ReasonCode is NhAssistantTriggerReasons.AgentOff or NhAssistantTriggerReasons.SkillOff;
    }

    /// <summary>
    /// The stored state of one skill of an agent: active without a row.
    /// </summary>
    internal async Task<string> SkillStateAsync(string agentId, string skillId, CancellationToken cancellationToken)
    {
        var states = await admin.GetSkillStatesAsync(agentId, cancellationToken);
        return states.TryGetValue(skillId, out var row) ? row.RunState : NhAssistantAgentRunStates.Active;
    }

    /// <summary>
    /// The receipt of a trigger that ends before its subject, message or payload lambdas run: its
    /// agent takes no triggers, audited once per agent in <paramref name="refusals"/>, or its
    /// <c>When</c> filter or a named filter refuses the event, which is not audited.
    /// <see langword="null"/> when the trigger fires.
    /// </summary>
    internal async Task<NhAssistantTriggerReceipt?> RefuseEarlyAsync(
        NhAssistantTriggerDefinition trigger,
        object evt,
        Dictionary<string, string?>? refusals,
        CancellationToken cancellationToken)
    {
        if (await RefuseAgentAsync(trigger, trigger.AgentId, trigger.SkillId, refusals, cancellationToken) is { } refused)
        {
            return refused;
        }

        return FilterRefusal(trigger, evt, out _) is { } filtered ? Ignored(trigger.Id, filtered) : null;
    }

    /// <summary>
    /// The receipt of a trigger that <paramref name="agentId"/> takes no event of now: the agent
    /// takes no triggers, audited once per agent in <paramref name="refusals"/>, the skill the
    /// trigger names for it is stopped, or the agent or that skill is off, which ignores the
    /// trigger without an audit. <see langword="null"/> when the agent takes it.
    /// </summary>
    private async Task<NhAssistantTriggerReceipt?> RefuseAgentAsync(
        NhAssistantTriggerDefinition trigger,
        string agentId,
        string? skillId,
        Dictionary<string, string?>? refusals,
        CancellationToken cancellationToken,
        bool refusePaused = false)
    {
        string? refusal;
        if (refusals is null || !refusals.TryGetValue(agentId, out refusal))
        {
            refusal = await RefusalOfAsync(agentId, refusePaused, cancellationToken, refuseOff: true);
            if (refusals is not null)
            {
                refusals[agentId] = refusal;
            }
            if (refusal is not null && !NhAssistantAgentWorkGate.IsHostRefusal(refusal) && refusal != NhAssistantErrorCodes.AgentOff)
            {
                await events.TriggerAsync(agentId, null, trigger.Id, null, null, null, refusal, accepted: false, cancellationToken);
            }
        }

        if (refusal is null && skillId is not null)
        {
            var skillState = await SkillStateAsync(agentId, skillId, cancellationToken);
            if (skillState == NhAssistantAgentRunStates.Stopped)
            {
                // A stopped skill evaluates none of its triggers' lambdas either.
                refusal = NhAssistantErrorCodes.SkillStopped;
                await events.TriggerAsync(agentId, null, trigger.Id, null, null, null, refusal, accepted: false, cancellationToken, skillId);
            }
            else if (skillState == NhAssistantAgentRunStates.Off)
            {
                refusal = NhAssistantErrorCodes.SkillOff;
            }
        }
        if (refusal is null)
        {
            return null;
        }
        if (refusal == NhAssistantErrorCodes.AgentOff)
        {
            // An agent that is off ignores its triggers silently, as a When filter does.
            return Ignored(trigger.Id, NhAssistantTriggerReasons.AgentOff);
        }
        if (refusal == NhAssistantErrorCodes.SkillOff)
        {
            return Ignored(trigger.Id, NhAssistantTriggerReasons.SkillOff);
        }

        logger.LogInformation(
            "Trigger {TriggerId} for agent {AgentId} was rejected ({Reason}).",
            trigger.Id,
            agentId,
            refusal);
        return new NhAssistantTriggerReceipt(trigger.Id, NhAssistantTriggerOutcomes.Rejected, null, null, refusal);
    }

    /// <summary>
    /// Starts one run for every thread of the agent with inputs that waited while it was paused,
    /// with the trigger and initiator of the thread's oldest waiting input; the run claims them all.
    /// Threads whose subject is gone drop their inputs. Returns the runs it started.
    /// </summary>
    internal async Task<int> ResumeWaitingAsync(string agentId, CancellationToken cancellationToken, string? onlySkill = null)
    {
        // Events of skills that are still paused or stopped keep waiting.
        var held = onlySkill is null
            ? (await admin.GetSkillStatesAsync(agentId, cancellationToken)).Values
                .Where(row => row.RunState != NhAssistantAgentRunStates.Active)
                .Select(row => row.SkillId)
                .ToArray()
            : [];
        var started = 0;
        while (true)
        {
            var waiting = await runs.GetUnclaimedWaitingInputsAsync(agentId, ResumeBatchSize, cancellationToken, held, onlySkill);
            var progress = 0;
            foreach (var (thread, input) in waiting)
            {
                var receipt = await FireAsync(
                    new NhAssistantTriggerFire(
                        input.TriggerId ?? NhAssistantTriggerIds.Manual,
                        agentId,
                        new NhAiSubjectRef(thread.SubjectType, thread.SubjectId),
                        input.InitiatorActorId ?? input.AuthorActorId,
                        input.Text,
                        input.EventKey,
                        NhAssistantTriggerConflict.Queue,
                        TimeSpan.Zero)
                    {
                        Resume = true,
                        ResumeConversationId = thread.ConversationId,
                        SkillId = input.SkillId
                    },
                    cancellationToken);
                if (receipt.Outcome is NhAssistantTriggerOutcomes.Started or NhAssistantTriggerOutcomes.Queued)
                {
                    started++;
                    progress++;
                }
                else if (receipt.ReasonCode is NhAssistantErrorCodes.SubjectNotFound
                         or NhAssistantErrorCodes.NoAccountableOwner
                         or NhAssistantErrorCodes.AgentDoesNotWorkOn)
                {
                    logger.LogWarning(
                        "The inputs that waited in thread {ConversationId} of agent {AgentId} were dropped ({Reason}).",
                        thread.ConversationId,
                        agentId,
                        receipt.ReasonCode);
                    await runs.DiscardWaitingInputsAsync(thread.ConversationId, cancellationToken);
                    progress++;
                }
            }

            if (waiting.Count < ResumeBatchSize || progress == 0)
            {
                return started;
            }
        }
    }

    /// <summary>
    /// Starts an agent for a person at once, for the assistant's own endpoints, whose callers need
    /// the run and its thread even when the application wraps the request in a transaction. The
    /// clearance of the start rule names the agent, the subject and the person, who becomes the run's
    /// initiator.
    /// </summary>
    /// <param name="tenant">The person's tenant: a subject it does not reach is refused as unknown. The
    /// endpoints always pass it.</param>
    internal Task<NhAssistantTriggerReceipt> StartNowAsync(
        NhAssistantStartClearance clearance,
        string? message,
        CancellationToken cancellationToken,
        NhAssistantTenantBinding? tenant = null)
    {
        ArgumentNullException.ThrowIfNull(clearance);
        return FireAsync(
            Manual(clearance.AgentId, clearance.Subject, clearance.ActorId, message) with
            {
                Tenant = tenant,
                StartClearance = clearance
            },
            cancellationToken);
    }

    private static NhAssistantTriggerFire Manual(
        string agentId,
        NhAiSubjectRef subject,
        string initiatorActorId,
        string? message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(agentId);
        ArgumentNullException.ThrowIfNull(subject);
        ArgumentException.ThrowIfNullOrWhiteSpace(initiatorActorId);
        return new NhAssistantTriggerFire(
            NhAssistantTriggerIds.Manual,
            agentId,
            subject,
            initiatorActorId,
            string.IsNullOrWhiteSpace(message) ? "Start working on this subject." : message.Trim(),
            null,
            NhAssistantTriggerConflict.Queue,
            TimeSpan.Zero);
    }

    /// <summary>
    /// Starts a follow-up run after a proposal was rejected or finished executing, so the agent
    /// continues with the outcome. An approved proposal follows up once its execution ended. The
    /// run continues in the skill of the run that made the proposal while the agent declares it, so
    /// that skill's state applies: a paused skill lets the follow-up wait, a stopped one refuses it.
    /// The follow-up continues the work of the run that made the proposal, so it keeps that work's
    /// initiator (<see cref="FollowUpInitiatorOf"/>); the person who decided stays in the approval and
    /// its audit and never lends rights to the follow-up.
    /// </summary>
    internal async Task<NhAssistantTriggerReceipt> StartFollowUpAsync(
        AssistantThread thread,
        AssistantApproval approval,
        CancellationToken cancellationToken)
    {
        var skillId = approval.RunId is { } runId
                      && await runs.FindRunAsync(runId, cancellationToken) is { SkillId: { } skill }
                      && registration.AgentRuns.TryGetValue(thread.AgentId, out var options)
                      && options.Skills.ContainsKey(skill)
            ? skill
            : null;
        var executed = approval.Status is not (NhAssistantApprovalStatuses.Approved or NhAssistantApprovalStatuses.Rejected);
        // The application executes the proposal: each hand-off follows up once with its own outcome,
        // so a proposal handed to the application again follows up again.
        var byApplication = approval.ExecutionReportDueAt is not null && executed;
        var outcome = byApplication
            ? ApplicationOutcomeOf(approval)
            : approval.Status switch
            {
                NhAssistantApprovalStatuses.Rejected => "rejected",
                NhAssistantApprovalStatuses.Executed => "approved and executed",
                NhAssistantApprovalStatuses.ExecutionFailed => "approved, but its execution failed",
                NhAssistantApprovalStatuses.ExecutionUnknown => "approved, but the outcome of its execution is unknown",
                NhAssistantApprovalStatuses.Stale => "approved, but closed as stale because the subject changed",
                _ => approval.Status
            };
        var eventKey = byApplication
            ? approval.Id.ToString("N") + "-" + approval.ExecutionAttempts.ToString(System.Globalization.CultureInfo.InvariantCulture)
            : approval.Id.ToString("N");
        return await FireAsync(
            new NhAssistantTriggerFire(
                executed ? NhAssistantTriggerIds.ProposalExecuted : NhAssistantTriggerIds.ProposalDecided,
                thread.AgentId,
                new NhAiSubjectRef(thread.SubjectType, thread.SubjectId),
                FollowUpInitiatorOf(approval),
                $"Proposal {approval.ProposalId:N} for tool {approval.ToolId} was {outcome}.",
                eventKey,
                NhAssistantTriggerConflict.Coalesce,
                TimeSpan.FromSeconds(30))
            {
                SkillId = skillId
            },
            cancellationToken);
    }

    /// <summary>
    /// The initiator of the follow-up run of <paramref name="approval"/>: the person who started the
    /// work that made the proposal, or <see langword="null"/> for trigger work and for a proposal a run
    /// placed at another object, whose follow-up in that object's thread is nobody's request. Never the
    /// person who decided: a decider neither asked for the follow-up nor approved what it does.
    /// </summary>
    internal static string? FollowUpInitiatorOf(AssistantApproval approval)
    {
        ArgumentNullException.ThrowIfNull(approval);
        return approval.PlacedFromConversationId is null ? approval.InitiatorActorId : null;
    }

    /// <summary>
    /// How the execution of a proposal the application executes ended, for the follow-up run: the
    /// status with its execution code, which is a dash-case code (the application's code is checked when
    /// it reports). The application's summary is not part of it: it waits in the thread as an
    /// application message, which the model reads as information, never as instructions.
    /// </summary>
    private static string ApplicationOutcomeOf(AssistantApproval approval)
    {
        var code = approval.ExecutionResultCode is { } resultCode && NhAssistantExecutionReport.IsValidCode(resultCode)
            ? $" (code {resultCode})"
            : string.Empty;
        return approval.Status switch
        {
            NhAssistantApprovalStatuses.Executed => $"approved and executed by the application{code}",
            NhAssistantApprovalStatuses.ExecutionFailed => $"approved, but the application could not execute it{code}",
            NhAssistantApprovalStatuses.ExecutionUnknown => $"approved, but the application did not confirm its execution, so an approver has to look at it{code}",
            NhAssistantApprovalStatuses.Stale => "approved, but closed as stale because the subject changed",
            _ => approval.Status
        };
    }

    /// <summary>
    /// Fires a scheduled trigger for one subject of one tick, for its agent or one of its variants.
    /// </summary>
    internal Task<NhAssistantTriggerReceipt> FireScheduledAsync(
        NhAssistantTriggerDefinition trigger,
        NhAssistantScheduledTick tick,
        CancellationToken cancellationToken,
        string? agentId = null)
    {
        var target = agentId ?? trigger.AgentId;
        return FireAsync(Create(trigger, tick, initiatorActorId: null) with { AgentId = target, SkillId = SkillFor(trigger, target) }, cancellationToken);
    }

    /// <summary>
    /// Fires the candidate version of a data schedule for one subject of its own tick, for the
    /// trigger's agent only, into its shadow thread.
    /// </summary>
    internal Task<NhAssistantTriggerReceipt> FireScheduledCandidateAsync(
        NhAssistantTriggerDefinition candidate,
        NhAssistantScheduledTick tick,
        CancellationToken cancellationToken)
    {
        return FireAsync(CandidateFire(candidate, Create(candidate, tick, initiatorActorId: null)), cancellationToken);
    }

    /// <summary>
    /// Fires a webhook trigger for one verified delivery whose body names a subject.
    /// </summary>
    internal Task<NhAssistantTriggerReceipt> FireWebhookAsync(
        NhAssistantTriggerDefinition trigger,
        NhAssistantWebhookDelivery delivery,
        CancellationToken cancellationToken)
    {
        return FireAsync(Create(trigger, delivery, initiatorActorId: null), cancellationToken);
    }

    /// <summary>
    /// Fires a verified webhook delivery for the variants of the trigger's agent that take it,
    /// whatever became of the live agent's fire.
    /// </summary>
    internal async Task MirrorWebhookAsync(
        NhAssistantTriggerDefinition trigger,
        NhAssistantWebhookDelivery delivery,
        CancellationToken cancellationToken)
    {
        var variants = await AcceptingVariantsAsync(trigger, null, refusePaused: false, cancellationToken);
        if (variants.Count == 0
            || (trigger.When is { } when && !when(delivery))
            || trigger.WebhookSubject?.Invoke(delivery.Body) is null)
        {
            return;
        }

        foreach (var variant in variants)
        {
            await FireAsync(
                Create(trigger, delivery, initiatorActorId: null) with { AgentId = variant, SkillId = SkillFor(trigger, variant) },
                cancellationToken);
        }
    }

    /// <summary>
    /// Fires a verified delivery of a webhook trigger defined as data (AO-10) for the subject its mapping
    /// read, with the body as the event's payload for rules, within the payload limit the endpoint
    /// checked. A <paramref name="trigger"/> that is a candidate version fires as a candidate: for its own
    /// agent, into the shadow thread.
    /// </summary>
    internal Task<NhAssistantTriggerReceipt> FireDataWebhookAsync(
        NhAssistantTriggerDefinition trigger,
        NhAssistantWebhookDelivery delivery,
        NhAiSubjectRef subject,
        string payloadJson,
        CancellationToken cancellationToken)
    {
        var fire = DataWebhookFire(trigger, delivery, subject, payloadJson);
        return FireAsync(trigger.Candidate ? CandidateFire(trigger, fire) : fire, cancellationToken);
    }

    /// <summary>
    /// Fires the candidate version of a webhook trigger defined as data next to its live version, with its
    /// own subject mapping; nothing when its agent takes no triggers now or the body names no subject for
    /// it. The caller reads the live version's receipt.
    /// </summary>
    internal async Task FireDataWebhookCandidateAsync(
        NhAssistantTriggerDefinition candidate,
        NhAssistantWebhookDelivery delivery,
        string payloadJson,
        CancellationToken cancellationToken)
    {
        if (await RefuseAgentAsync(candidate, candidate.AgentId, candidate.SkillId, null, cancellationToken) is not null
            || candidate.WebhookSubject?.Invoke(delivery.Body) is not { } subject)
        {
            return;
        }

        await FireAsync(CandidateFire(candidate, DataWebhookFire(candidate, delivery, subject, payloadJson)), cancellationToken);
    }

    /// <summary>
    /// Fires a verified delivery of a live webhook trigger defined as data for the shadow variants of its
    /// agent that take it, whatever became of the live agent's fire.
    /// </summary>
    internal async Task MirrorDataWebhookAsync(
        NhAssistantTriggerDefinition trigger,
        NhAssistantWebhookDelivery delivery,
        NhAiSubjectRef subject,
        string payloadJson,
        CancellationToken cancellationToken)
    {
        foreach (var variant in await AcceptingVariantsAsync(trigger, null, refusePaused: false, cancellationToken))
        {
            await FireAsync(
                DataWebhookFire(trigger, delivery, subject, payloadJson) with { AgentId = variant, SkillId = SkillFor(trigger, variant) },
                cancellationToken);
        }
    }

    private static NhAssistantTriggerFire DataWebhookFire(
        NhAssistantTriggerDefinition trigger,
        NhAssistantWebhookDelivery delivery,
        NhAiSubjectRef subject,
        string payloadJson)
    {
        return new NhAssistantTriggerFire(
            trigger.Id,
            trigger.AgentId,
            subject,
            null,
            trigger.Message(delivery),
            trigger.Dedupe(delivery),
            trigger.Conflict,
            trigger.Debounce)
        {
            PayloadJson = payloadJson,
            SkillId = trigger.SkillId,
            TriggerKind = NhAssistantTriggerKinds.Webhook
        };
    }

    private static NhAssistantTriggerFire Create(NhAssistantTriggerDefinition trigger, object evt, string? initiatorActorId)
    {
        return new NhAssistantTriggerFire(
            trigger.Id,
            trigger.AgentId,
            trigger.Subject(evt),
            initiatorActorId,
            trigger.Message(evt),
            trigger.Dedupe(evt),
            trigger.Conflict,
            trigger.Debounce)
        {
            SkillId = trigger.SkillId
        };
    }

    /// <summary>
    /// Fires a trigger the application published: inside the application's transaction it is
    /// deferred until the commit, otherwise it fires at once. The assistant's own endpoints, jobs
    /// and tools fire at once, because their callers need the run.
    /// </summary>
    private Task<NhAssistantTriggerReceipt> FireOrDeferAsync(
        NhAssistantTriggerFire fire,
        CancellationToken cancellationToken)
    {
        return InApplicationTransaction()
            ? DeferAsync(fire, cancellationToken)
            : FireAsync(fire, cancellationToken);
    }

    internal async Task<NhAssistantTriggerReceipt> FireAsync(
        NhAssistantTriggerFire fire,
        CancellationToken cancellationToken)
    {
        var receipt = await FireCoreAsync(fire, cancellationToken);
        await AuditFireAsync(fire, receipt, cancellationToken);
        await FireCandidateAsync(fire, receipt, cancellationToken);
        return receipt;
    }

    /// <summary>
    /// The candidate version of the fire's data skill takes the same event as the live version, as a
    /// second run in the agent's shadow thread, where nothing it proposes executes. Only triggers that
    /// name the skill start it; routing by rules or triage reaches the live version. A trigger's
    /// candidate evaluates its own change against the live version of its skill and starts no skill
    /// candidate.
    /// </summary>
    private async Task FireCandidateAsync(
        NhAssistantTriggerFire fire,
        NhAssistantTriggerReceipt receipt,
        CancellationToken cancellationToken)
    {
        if (fire.SkillCandidate
            || fire.TriggerCandidate
            || fire.Resume
            || fire.ReplayOfRunId is not null
            || fire.SkillId is not { } skillId
            || !registration.Triggers.ContainsKey(fire.TriggerId)
            || receipt.Outcome is not (NhAssistantTriggerOutcomes.Started
                or NhAssistantTriggerOutcomes.Queued
                or NhAssistantTriggerOutcomes.Coalesced
                or NhAssistantTriggerOutcomes.Superseded
                or NhAssistantTriggerOutcomes.Deduplicated)
            || !registration.AgentRuns.TryGetValue(fire.AgentId, out var options)
            || !options.SkillCandidates.TryGetValue(skillId, out var candidate))
        {
            return;
        }

        await FireAsync(
            fire with
            {
                SkillCandidate = true,
                SkillVersion = candidate.DataVersion,
                EventKey = CandidateKey(fire.EventKey, candidate.DataVersion),
                InputId = null,
                // One candidate run per event, which never joins the live version's work.
                Conflict = NhAssistantTriggerConflict.Queue,
                Debounce = TimeSpan.Zero
            },
            cancellationToken);
    }

    /// <summary>
    /// The dedupe key of a candidate's fire: the event's own, per candidate version, so a repeated
    /// delivery starts one candidate run as it starts one live run.
    /// </summary>
    internal static string? CandidateKey(string? eventKey, int? version)
    {
        if (eventKey is null)
        {
            return null;
        }

        var suffix = ":candidate-" + version?.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return eventKey.Length + suffix.Length <= 256
            ? eventKey + suffix
            : NhAssistantAgentCatalog.ComputeHash(eventKey) + suffix;
    }

    private async Task AuditFireAsync(
        NhAssistantTriggerFire fire,
        NhAssistantTriggerReceipt receipt,
        CancellationToken cancellationToken)
    {
        if (IsIgnoredWhileOff(receipt))
        {
            // What an agent or skill that is off ignores leaves no trace, as a When filter does.
            return;
        }

        var accepted = receipt.Outcome is NhAssistantTriggerOutcomes.Started
            or NhAssistantTriggerOutcomes.Queued
            or NhAssistantTriggerOutcomes.Coalesced
            or NhAssistantTriggerOutcomes.Superseded
            or NhAssistantTriggerOutcomes.Waiting;
        await events.TriggerAsync(
            fire.AgentId,
            receipt.ConversationId,
            fire.TriggerId,
            receipt.RunId,
            fire.Subject,
            fire.InitiatorActorId,
            accepted ? receipt.Outcome : receipt.ReasonCode ?? receipt.Outcome,
            accepted,
            cancellationToken,
            fire.SkillId);
    }

    /// <summary>
    /// Fires a trigger that was published inside the application's transaction, now that the
    /// transaction committed. A retried operation finds the input it already wrote and stops.
    /// </summary>
    internal async Task<NhAssistantTriggerReceipt> FireDeferredAsync(
        NhAssistantFireTriggerRequest request,
        CancellationToken cancellationToken)
    {
        if (await runs.QueuedInputExistsAsync(request.InputId, cancellationToken))
        {
            // The same fire ran before and wrote its input; the receipt names that input.
            return new NhAssistantTriggerReceipt(
                request.TriggerId,
                NhAssistantTriggerOutcomes.Deduplicated,
                null,
                null,
                NhAssistantTriggerReasons.Deduplicated)
            {
                InputId = request.InputId
            };
        }

        if (request.TriggerCandidateVersion is { } candidateVersion)
        {
            await configurations.EnsureCurrentAsync(cancellationToken);
            if (!registration.TriggerCandidates.TryGetValue(request.TriggerId, out var candidate)
                || candidate.DataVersion != candidateVersion)
            {
                // The candidate was promoted, discarded or replaced before the commit: the live
                // version had the event.
                return Ignored(request.TriggerId, NhAssistantErrorCodes.TriggerCandidateNotFound);
            }

            return await FireAsync(
                new NhAssistantTriggerFire(
                    request.TriggerId,
                    request.AgentId,
                    request.Subject,
                    request.InitiatorActorId,
                    request.Message,
                    request.EventKey,
                    request.Conflict,
                    request.Debounce)
                {
                    PayloadJson = request.PayloadJson,
                    InputId = request.InputId,
                    SkillId = candidate.SkillId,
                    TriggerCandidate = true,
                    TriggerVersion = candidateVersion,
                    TriggerKind = NhAssistantTriggerKinds.Event
                },
                cancellationToken);
        }

        return await FireAsync(
            new NhAssistantTriggerFire(
                request.TriggerId,
                request.AgentId,
                request.Subject,
                request.InitiatorActorId,
                request.Message,
                request.EventKey,
                request.Conflict,
                request.Debounce)
            {
                PayloadJson = request.PayloadJson,
                InputId = request.InputId,
                SkillId = request.SkillId
                    ?? (registration.Triggers.TryGetValue(request.TriggerId, out var trigger) ? SkillFor(trigger, request.AgentId) : null),
                // Only StartAsync defers a start a person asks for; the application checked it before
                // its transaction committed.
                StartClearance = NhAssistantTriggerIds.IsAskedByPerson(request.TriggerId) && request.InitiatorActorId is { } initiator
                    ? new NhAssistantStartClearance(request.AgentId, request.Subject, initiator)
                    : null
            },
            cancellationToken);
    }

    /// <summary>
    /// Fires the recorded inputs of <paramref name="sourceRun"/> into the shadow variant
    /// <paramref name="variantId"/> as one new run that records the run it replays, with the trigger,
    /// text and payload of each input and without an initiator. A retried replay finds the run it
    /// already started.
    /// </summary>
    internal Task<NhAssistantTriggerReceipt> ReplayAsync(
        string variantId,
        AssistantRun sourceRun,
        AssistantThread sourceThread,
        IReadOnlyList<AssistantQueuedInput> inputs,
        CancellationToken cancellationToken)
    {
        var first = inputs[0];
        var skillId = first.SkillId is { } skill
                      && registration.AgentRuns.TryGetValue(variantId, out var options)
                      && options.Skills.ContainsKey(skill)
            ? skill
            : null;
        return FireAsync(
            new NhAssistantTriggerFire(
                first.TriggerId ?? sourceRun.TriggerId,
                variantId,
                new NhAiSubjectRef(sourceThread.SubjectType, sourceThread.SubjectId),
                null,
                first.Text,
                "replay:" + sourceRun.Id.ToString("N"),
                NhAssistantTriggerConflict.Queue,
                TimeSpan.Zero)
            {
                PayloadJson = first.PayloadJson,
                SkillId = skillId,
                ReplayOfRunId = sourceRun.Id,
                ReplayedInputs = inputs
                    .Skip(1)
                    .Select(input => new NhAssistantReplayedInput(input.TriggerId, input.Text, input.PayloadJson))
                    .ToArray()
            },
            cancellationToken);
    }

    /// <summary>
    /// Queues a run again whose background operation never committed, for example because the
    /// process stopped between writing the run and enqueuing its operation. Returns
    /// <see langword="false"/> when its thread, agent or subject is gone or the agent is disabled.
    /// </summary>
    internal async Task<bool> RequeueOrphanAsync(AssistantRun run, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(run);
        var thread = await runs.FindThreadByConversationAsync(run.ConversationId, cancellationToken);
        if (thread is null
            || !registration.AgentRuns.TryGetValue(thread.AgentId, out var options)
            || !options.Enabled)
        {
            return false;
        }

        var agent = await agents.FindAsync(thread.AgentId, includeDisabled: false, cancellationToken);
        var subject = agent is null
            ? null
            : await subjects.DescribeAsync(new NhAiSubjectRef(thread.SubjectType, thread.SubjectId), cancellationToken);
        if (agent is null || subject is null)
        {
            return false;
        }

        var enqueued = await EnqueueRunAsync(run.Id, thread, agent, subject, run.AccountableOwnerId, null, cancellationToken);
        if (!enqueued.Success)
        {
            return false;
        }

        await runs.SetRunAttemptAsync(run.Id, run.Attempt, enqueued.Data!.Id, cancellationToken);
        logger.LogWarning(
            "Run {RunId} of agent {AgentId} had no background operation and was queued again.",
            run.Id,
            thread.AgentId);
        return true;
    }

    /// <summary>
    /// Moves a run that has not started to the agent's shadow thread of its subject when the agent
    /// or the run's skill went into shadow after the run was queued, so nothing live starts once
    /// shadow mode is on. Returns the moved run, or <see langword="null"/> when it stays.
    /// </summary>
    internal async Task<AssistantRun?> MoveQueuedRunToShadowAsync(AssistantRun run, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(run);
        if (run.Status != NhAssistantRunStatuses.Queued || run.Shadow)
        {
            return null;
        }

        var thread = await runs.FindThreadByConversationAsync(run.ConversationId, cancellationToken);
        if (thread is null || thread.Shadow || !registration.AgentRuns.ContainsKey(thread.AgentId))
        {
            return null;
        }

        var shadowModes = services.GetRequiredService<NhAssistantShadowModes>();
        if (!IsTriggerShadow(run.TriggerId) && !await shadowModes.IsShadowAsync(thread.AgentId, run.SkillId, cancellationToken))
        {
            return null;
        }

        var agent = await agents.FindAsync(thread.AgentId, includeDisabled: true, cancellationToken);
        var subject = agent is null
            ? null
            : await subjects.DescribeAsync(new NhAiSubjectRef(thread.SubjectType, thread.SubjectId), cancellationToken);
        if (agent is null || subject is null)
        {
            return null;
        }

        var shadowThread = await threads.GetOrCreateAsync(agent, subject, cancellationToken, shadow: true);
        if (!shadowThread.Success
            || !await runs.MoveQueuedRunToShadowAsync(run.Id, run.ConversationId, shadowThread.Data!.ConversationId, run.SkillId, cancellationToken))
        {
            return null;
        }

        logger.LogInformation(
            "Run {RunId} of agent {AgentId} moved to its shadow thread before it started.",
            run.Id,
            thread.AgentId);
        return await runs.FindRunAsync(run.Id, cancellationToken);
    }

    /// <summary>
    /// Starts the run in the agent's shadow thread that takes the events a live run handed on
    /// because its rules or triage routed it to a skill in shadow. The new run works in that skill,
    /// chosen as the live run recorded.
    /// </summary>
    internal Task<NhAssistantTriggerReceipt> ContinueInShadowAsync(
        AssistantRun run,
        AssistantThread thread,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(thread);
        return FireAsync(
            new NhAssistantTriggerFire(
                run.TriggerId,
                thread.AgentId,
                new NhAiSubjectRef(thread.SubjectType, thread.SubjectId),
                run.InitiatorActorId,
                string.Empty,
                null,
                NhAssistantTriggerConflict.Queue,
                TimeSpan.Zero)
            {
                Resume = true,
                ResumeConversationId = thread.ConversationId,
                SkillId = run.SkillId,
                SkillChosenBy = run.SkillChosenBy,
                TriggerKind = run.TriggerKind,
                TriggerVersion = run.TriggerVersion
            },
            cancellationToken);
    }

    /// <summary>
    /// Records a fire published inside the application's transaction as a background operation in
    /// that transaction. Nothing is written to the assistant's own tables before the commit.
    /// </summary>
    private async Task<NhAssistantTriggerReceipt> DeferAsync(
        NhAssistantTriggerFire fire,
        CancellationToken cancellationToken)
    {
        var inputId = Guid.NewGuid();
        var message = fire.Message.Length > registration.Limits.MaxMessageChars
            ? fire.Message[..registration.Limits.MaxMessageChars]
            : fire.Message;
        var enqueued = await Operations.EnqueueAsync(
            new NhAssistantFireTriggerRequest(
                inputId,
                fire.TriggerId,
                fire.AgentId,
                fire.Subject,
                fire.InitiatorActorId,
                message,
                fire.EventKey,
                fire.Conflict,
                fire.Debounce,
                fire.PayloadJson)
            {
                TriggerCandidateVersion = fire.TriggerCandidate ? fire.TriggerVersion : null,
                // A typed start names its skill itself (AO-11); a trigger's skill is read again after the commit.
                SkillId = fire.TriggerId == NhAssistantTriggerIds.ApplicationStep ? fire.SkillId : null
            },
            new NhBackgroundOperationEnqueueOptions
            {
                OwnerAgentKey = NhAssistantProposalInvalidation.SystemActorId,
                IdempotencyKey = inputId.ToString("N"),
                // The fires of one agent and subject run one at a time, in the order of publishing.
                ConcurrencyKey = $"agent-trigger:{fire.AgentId}:{fire.Subject.Type}:{fire.Subject.Id}",
                ConflictBehavior = NhBackgroundOperationConflictBehavior.Queue,
                DomainObjectType = fire.Subject.Type,
                DomainObjectId = fire.Subject.Id
            },
            cancellationToken);
        if (!enqueued.Success)
        {
            logger.LogWarning(
                "Trigger {TriggerId} for agent {AgentId} could not be deferred until the commit.",
                fire.TriggerId,
                fire.AgentId);
            return Rejected(fire, null, NhAssistantRunStore.OrphanedRunCode);
        }

        return new NhAssistantTriggerReceipt(fire.TriggerId, NhAssistantTriggerOutcomes.Deferred, null, null, null)
        {
            InputId = inputId
        };
    }

    /// <summary>
    /// Whether the caller works inside the application's transaction: the one on the context that
    /// holds the background operations, which a run's operation would join.
    /// </summary>
    private bool InApplicationTransaction()
    {
        var operations = services.GetService<IRepository<NhBackgroundOperation>>();
        return operations?.Context.Database.CurrentTransaction is not null;
    }

    /// <summary>
    /// Whether the person's tenant reaches the subject as described now and the agent's thread there,
    /// when it exists: work a person starts or asks for stays in that person's tenant
    /// (<see cref="NhAssistantWholeApplicationTenancy"/>).
    /// </summary>
    private async Task<bool> ReachesAsync(
        NhAssistantTenantBinding tenant,
        NhAssistantAgent agent,
        NhAiSubjectInfo subject,
        bool shadow,
        CancellationToken cancellationToken)
    {
        if (!tenancy.Reaches(subject, tenant.TenantId))
        {
            return false;
        }

        var existing = await runs.FindThreadAsync(subject.ScopeKey, agent.Id, subject.Subject, cancellationToken, shadow);
        return existing is null || tenancy.Reaches(existing, tenant.TenantId);
    }

    private async Task<NhAssistantTriggerReceipt> FireCoreAsync(
        NhAssistantTriggerFire fire,
        CancellationToken cancellationToken)
    {
        if (NeedsStartClearance(fire) && fire.StartClearance?.Covers(fire) != true)
        {
            // Every path that lets a person start an agent applies the start rule first (K9); a fire
            // without its clearance is a defect of that path, never something a person may do.
            throw new InvalidOperationException(
                $"Trigger '{fire.TriggerId}' for agent '{fire.AgentId}' names a person as initiator without the clearance of the start rule.");
        }
        if (fire.ExternalAuthor is not null
            && (fire.InitiatorActorId is not null || fire.TriggerId != NhAssistantTriggerIds.QueuedMessage))
        {
            // Only a waiting message of an author the application does not know carries one, and it has no
            // initiator: it never lends anyone's rights (EC-6).
            throw new InvalidOperationException(
                $"Trigger '{fire.TriggerId}' for agent '{fire.AgentId}' carries an external author next to an initiator or outside a waiting message.");
        }
        // Every fire, from events, schedules, webhooks, people, requests, hand-offs, follow-ups,
        // replays and resumes, passes the gate of agent work first (FB17).
        if (NhAssistantAgentWorkGate.RefusalOf(assistantOptions) is { } refusal)
        {
            return Rejected(fire, null, refusal);
        }

        await configurations.EnsureCurrentAsync(cancellationToken);
        if (!registration.AgentRuns.TryGetValue(fire.AgentId, out var options))
        {
            return Rejected(fire, null, NhAssistantErrorCodes.AgentNotConfigured);
        }
        if (!options.Enabled)
        {
            return Rejected(fire, null, NhAssistantErrorCodes.AgentConfiguredOff);
        }

        var agent = await agents.FindAsync(fire.AgentId, includeDisabled: true, cancellationToken);
        if (agent is null)
        {
            return Rejected(fire, null, NhAssistantErrorCodes.AgentNotFound);
        }
        if (agent.RunState == NhAssistantAgentRunStates.Stopped)
        {
            return Rejected(fire, null, NhAssistantErrorCodes.AgentStopped);
        }

        // An agent that is off ignores the work it would take on by itself; people still start it.
        var automatic = IsAutomatic(fire);
        if (automatic && agent.RunState == NhAssistantAgentRunStates.Off)
        {
            return Ignored(fire.TriggerId, NhAssistantTriggerReasons.AgentOff);
        }

        // Every start, from events, schedules, webhooks, people, requests, hand-offs and follow-ups,
        // is on a subject type the agent works on, and for the whole application on the scope that
        // fits it (app-wide or a division); nothing waits for a type it does not.
        if (worksOn.RefusalOf(fire.AgentId, fire.Subject) is { } notWorkedOn)
        {
            return Rejected(fire, null, notWorkedOn);
        }

        var skillRow = fire.SkillId is { } skillId
            ? (await admin.GetSkillStatesAsync(fire.AgentId, cancellationToken)).GetValueOrDefault(skillId)
            : null;
        var skillState = fire.SkillId is null ? null : skillRow?.RunState ?? NhAssistantAgentRunStates.Active;
        if (skillState == NhAssistantAgentRunStates.Stopped)
        {
            return Rejected(fire, null, NhAssistantErrorCodes.SkillStopped);
        }
        if (automatic && skillState == NhAssistantAgentRunStates.Off)
        {
            return Ignored(fire.TriggerId, NhAssistantTriggerReasons.SkillOff);
        }

        // Work of an agent, a skill or a data trigger in shadow goes to the agent's shadow thread of
        // the subject, and so does a candidate version's, of a skill or of a trigger, and work that
        // continues shadow work.
        var shadow = NhAssistantShadowModes.IsAgentShadow(options, agent.ShadowOverride)
            || (fire.SkillId is { } shadowSkill
                && options.Skills.TryGetValue(shadowSkill, out var skillOptions)
                && NhAssistantShadowModes.IsSkillShadow(options, skillOptions, skillRow))
            || (!fire.TriggerCandidate && IsTriggerShadow(fire.TriggerId))
            || fire.SkillCandidate
            || fire.TriggerCandidate
            || fire.Shadow;

        // A paused agent or a paused skill lets the event wait.
        var paused = (agent.RunState == NhAssistantAgentRunStates.Paused || skillState == NhAssistantAgentRunStates.Paused)
            && !fire.Resume;
        if (paused && (fire.SkillCandidate || fire.TriggerCandidate || fire.Shadow))
        {
            // A candidate evaluates work as it happens, and work that continues shadow work could
            // reach the live thread after a resume; neither lets anything wait for a resume.
            return new NhAssistantTriggerReceipt(
                fire.TriggerId,
                NhAssistantTriggerOutcomes.Ignored,
                null,
                null,
                agent.RunState == NhAssistantAgentRunStates.Paused ? NhAssistantErrorCodes.AgentPaused : NhAssistantErrorCodes.SkillPaused);
        }

        var subject = await subjects.DescribeAsync(fire.Subject, cancellationToken);
        if (subject is null)
        {
            return Rejected(fire, null, NhAssistantErrorCodes.SubjectNotFound);
        }
        if (fire.Tenant is { } tenant && !await ReachesAsync(tenant, agent, subject, shadow, cancellationToken))
        {
            return Rejected(fire, null, NhAssistantErrorCodes.SubjectNotFound);
        }

        var accountable = threads.ResolveAccountableOwner(agent, subject);
        if (!accountable.Success)
        {
            return Rejected(fire, null, NhAssistantErrorCodes.NoAccountableOwner);
        }

        var created = await threads.GetOrCreateAsync(agent, subject, cancellationToken, shadow);
        if (!created.Success)
        {
            return Rejected(fire, null, NhAssistantErrorCodes.NoAccountableOwner);
        }

        var thread = created.Data!;
        var conversationId = thread.ConversationId;
        if (fire.Resume && fire.ResumeConversationId is { } waitingIn && waitingIn != conversationId)
        {
            // The shadow mode changed while the inputs waited: they move to the thread the work
            // belongs in now, where this run claims them.
            await runs.MoveWaitingInputsAsync(waitingIn, conversationId, fire.SkillId, cancellationToken);
        }
        if (!fire.Resume && fire.EventKey is { } eventKey)
        {
            if (await runs.FindRunByEventKeyAsync(conversationId, fire.TriggerId, eventKey, cancellationToken) is { } duplicate)
            {
                return new NhAssistantTriggerReceipt(
                    fire.TriggerId,
                    NhAssistantTriggerOutcomes.Deduplicated,
                    duplicate.Id,
                    conversationId,
                    NhAssistantTriggerReasons.Deduplicated);
            }
            // A run records the key of the event that started it only: an event that waited, joined a
            // pending run or was claimed by one is known through its input, which stays after the
            // claim, so a redelivery starts no second run.
            if (await runs.FindEventInputInThreadAsync(conversationId, fire.TriggerId, eventKey, cancellationToken) is { } known)
            {
                return new NhAssistantTriggerReceipt(
                    fire.TriggerId,
                    NhAssistantTriggerOutcomes.Deduplicated,
                    known.ConsumedByRunId,
                    conversationId,
                    NhAssistantTriggerReasons.Deduplicated);
            }
        }

        // Events join a queued run of the same skill only, and a trigger's candidate only its own.
        var queued = await runs.FindQueuedRunAsync(
            conversationId,
            cancellationToken,
            fire.SkillId,
            fire.SkillCandidate,
            fire.TriggerCandidate ? fire.TriggerId : null);
        var active = await runs.FindActiveRunForConflictAsync(conversationId, fire.TriggerCandidate ? fire.TriggerId : null, cancellationToken);
        if (paused)
        {
            if (fire.Conflict == NhAssistantTriggerConflict.Ignore && active is not null)
            {
                return new NhAssistantTriggerReceipt(
                    fire.TriggerId,
                    NhAssistantTriggerOutcomes.Ignored,
                    active.Id,
                    conversationId,
                    NhAssistantTriggerReasons.Busy);
            }

            // Rate limits count runs; the input waits for the resume, which starts one run per thread.
            var waiting = CreateInput(fire, conversationId);
            await runs.AddQueuedInputAsync(waiting, cancellationToken);
            return new NhAssistantTriggerReceipt(
                fire.TriggerId,
                NhAssistantTriggerOutcomes.Waiting,
                null,
                conversationId,
                agent.RunState == NhAssistantAgentRunStates.Paused ? NhAssistantErrorCodes.AgentPaused : NhAssistantErrorCodes.SkillPaused)
            {
                InputId = waiting.Id
            };
        }
        if (fire.Resume && queued is not null)
        {
            // A queued run claims the waiting inputs when it starts.
            return new NhAssistantTriggerReceipt(fire.TriggerId, NhAssistantTriggerOutcomes.Coalesced, queued.Id, conversationId, null);
        }

        var since = DateTimeOffset.UtcNow.AddDays(-1);
        if (!fire.Resume
            && await runs.CountRunsSinceAsync(conversationId, since, cancellationToken, fire.TriggerCandidate ? fire.TriggerId : null) >= options.MaxRunsPerSubjectPerDay)
        {
            return Rejected(fire, conversationId, NhAssistantTriggerReasons.RateLimited);
        }

        if (fire.Conflict == NhAssistantTriggerConflict.Ignore && active is not null)
        {
            logger.LogInformation(
                "Trigger {TriggerId} for agent {AgentId} was ignored because a run is active.",
                fire.TriggerId,
                fire.AgentId);
            return new NhAssistantTriggerReceipt(
                fire.TriggerId,
                NhAssistantTriggerOutcomes.Ignored,
                active.Id,
                conversationId,
                NhAssistantTriggerReasons.Busy);
        }

        var input = CreateInput(fire, conversationId);
        if (fire.Conflict == NhAssistantTriggerConflict.Coalesce && queued is not null)
        {
            // The pending run claims every waiting input when it starts.
            await runs.AddQueuedInputAsync(input, cancellationToken);
            return new NhAssistantTriggerReceipt(
                fire.TriggerId,
                NhAssistantTriggerOutcomes.Coalesced,
                queued.Id,
                conversationId,
                null)
            {
                InputId = input.Id
            };
        }

        var superseded = false;
        if (fire.Conflict == NhAssistantTriggerConflict.Supersede && active?.BackgroundOperationId is { } activeOperationId)
        {
            var cancelled = await Operations.RequestCancellationForActorAsync(
                activeOperationId,
                OwnerActor(thread, accountable.Data!),
                cancellationToken);
            superseded = cancelled.Success;
        }

        var run = new AssistantRun
        {
            Id = Guid.NewGuid(),
            ConversationId = conversationId,
            TriggerId = fire.TriggerId,
            TriggerEventKey = fire.EventKey,
            TriggerKind = fire.TriggerKind ?? NhAssistantTriggerKinds.Of(fire.TriggerId, fire.ReplayOfRunId, registration.Triggers),
            TriggerVersion = fire.TriggerVersion
                ?? (fire.ReplayOfRunId is null && registration.Triggers.TryGetValue(fire.TriggerId, out var startedBy) ? startedBy.DataVersion : null),
            TriggerCandidate = fire.TriggerCandidate,
            InitiatorActorId = fire.InitiatorActorId,
            AccountableOwnerId = accountable.Data!,
            Status = NhAssistantRunStatuses.Queued,
            AgentVersion = agent.Definition.Version,
            Shadow = shadow,
            SkillId = fire.SkillId,
            SkillChosenBy = fire.SkillId is null ? null : fire.SkillChosenBy ?? ChooserOf(fire.TriggerId),
            SkillVersion = fire.SkillVersion
                ?? (fire.SkillId is { } versionedSkill && options.Skills.TryGetValue(versionedSkill, out var versioned) ? versioned.DataVersion : null),
            SkillCandidate = fire.SkillCandidate,
            ReplayOfRunId = fire.ReplayOfRunId,
            // A shadow run never answers in a person's chat (FB29).
            AskingConversationId = shadow ? null : fire.AskingConversationId,
            AskingTurnId = shadow ? null : fire.AskingTurnId,
            CreatedAt = DateTimeOffset.UtcNow,
            ConcurrencyStamp = Guid.NewGuid()
        };
        await runs.AddRunAsync(run, cancellationToken);
        if (!fire.Resume)
        {
            await runs.AddQueuedInputAsync(input, cancellationToken);
            foreach (var replayed in fire.ReplayedInputs)
            {
                await runs.AddQueuedInputAsync(
                    CreateInput(
                        fire with
                        {
                            TriggerId = replayed.TriggerId ?? fire.TriggerId,
                            Message = replayed.Text,
                            PayloadJson = replayed.PayloadJson,
                            EventKey = null,
                            InputId = null
                        },
                        conversationId),
                    cancellationToken);
            }
        }

        // The debounce runs on the application's clock, which the background-operation dispatcher
        // also reads, so a test that advances its clock starts the run without waiting it out.
        var dueClock = services.GetService<TimeProvider>() ?? TimeProvider.System;
        var notBefore = fire.Conflict == NhAssistantTriggerConflict.Coalesce && fire.Debounce > TimeSpan.Zero
            ? dueClock.GetUtcNow().Add(fire.Debounce)
            : (DateTimeOffset?)null;
        var enqueued = await EnqueueRunAsync(run.Id, thread, agent, subject, accountable.Data!, notBefore, cancellationToken);
        if (!enqueued.Success)
        {
            logger.LogWarning(
                "Trigger {TriggerId} for agent {AgentId} could not enqueue run {RunId}.",
                fire.TriggerId,
                fire.AgentId,
                run.Id);
            await runs.TrySetRunStatusAsync(
                run.Id,
                [NhAssistantRunStatuses.Queued],
                NhAssistantRunStatuses.Failed,
                CancellationToken.None,
                NhAssistantRunFailureClasses.Internal,
                NhAssistantRunStore.OrphanedRunCode);
            return Rejected(fire, conversationId, NhAssistantRunStore.OrphanedRunCode);
        }

        await runs.SetRunAttemptAsync(run.Id, 0, enqueued.Data!.Id, cancellationToken);
        var outcome = superseded
            ? NhAssistantTriggerOutcomes.Superseded
            : active is null ? NhAssistantTriggerOutcomes.Started : NhAssistantTriggerOutcomes.Queued;
        return new NhAssistantTriggerReceipt(fire.TriggerId, outcome, run.Id, conversationId, null)
        {
            InputId = fire.Resume ? null : input.Id
        };
    }

    /// <summary>
    /// Enqueues the background operation of a run, owned by the agent or its accountable user and
    /// serialized per agent and subject.
    /// </summary>
    private Task<TaskResult<NhBackgroundOperationViewModel>> EnqueueRunAsync(
        Guid runId,
        AssistantThread thread,
        NhAssistantAgent agent,
        NhAiSubjectInfo subject,
        string accountableOwnerId,
        DateTimeOffset? notBefore,
        CancellationToken cancellationToken)
    {
        var owner = OwnerActor(thread, accountableOwnerId);
        return Operations.EnqueueAsync(
            new NhAssistantAgentRunRequest(runId),
            new NhBackgroundOperationEnqueueOptions
            {
                OwnerUserId = owner.UserId,
                OwnerAgentKey = owner.Key,
                DivisionId = subject.DivisionId,
                IdempotencyKey = runId.ToString("N"),
                ConcurrencyKey = $"agent:{agent.Id}:subject:{subject.ScopeKey}:{subject.Subject.Type}:{subject.Subject.Id}",
                ConflictBehavior = NhBackgroundOperationConflictBehavior.Queue,
                DomainObjectType = subject.Subject.Type,
                DomainObjectId = subject.Subject.Id,
                CorrelationId = runId.ToString("N"),
                NotBefore = notBefore
            },
            cancellationToken);
    }

    /// <summary>
    /// The background-operation owner of a run: the agent when it answers for itself, otherwise the
    /// accountable user.
    /// </summary>
    internal static NhBackgroundOperationActor OwnerActor(AssistantThread thread, string accountableOwnerId)
    {
        if (!string.Equals(thread.Accountability, NhAssistantAccountabilities.Agent, StringComparison.Ordinal)
            && Guid.TryParse(accountableOwnerId, out var userId))
        {
            return NhBackgroundOperationActor.ForUser(userId);
        }

        // The actor of an agent in code and of an agent created in the administration alike.
        return NhBackgroundOperationActor.ForAgent(NhAssistantAgentEvents.AgentActorPrefix + thread.AgentId);
    }

    private AssistantQueuedInput CreateInput(NhAssistantTriggerFire fire, Guid conversationId)
    {
        var personal = NhAssistantTriggerIds.IsAskedByPerson(fire.TriggerId);
        var text = fire.Message.Length > registration.Limits.MaxMessageChars
            ? fire.Message[..registration.Limits.MaxMessageChars]
            : fire.Message;
        return new AssistantQueuedInput
        {
            Id = fire.InputId ?? Guid.NewGuid(),
            ConversationId = conversationId,
            Kind = personal ? NhAssistantQueuedInputKinds.Message : NhAssistantQueuedInputKinds.Event,
            AuthorActorId = personal ? fire.InitiatorActorId : null,
            // A message of an author the application does not know keeps that author (EC-6).
            ExternalAuthorId = personal ? fire.ExternalAuthor?.ExternalId : null,
            ExternalAuthorName = personal ? fire.ExternalAuthor?.StoredName : null,
            Channel = fire.Channel,
            ClientMessageId = personal ? fire.ClientMessageId : null,
            TriggerId = fire.TriggerId,
            Text = text,
            PayloadJson = fire.PayloadJson,
            EventKey = fire.EventKey,
            InitiatorActorId = fire.InitiatorActorId,
            SkillId = fire.SkillId,
            SkillCandidate = fire.SkillCandidate,
            TriggerCandidate = fire.TriggerCandidate,
            // Only a person's message carries files: the run opens them with that person as actor.
            FilesJson = personal && fire.InitiatorActorId is not null ? NhAssistantContent.SerializeFiles(fire.Files) : null,
            CreatedAt = DateTimeOffset.UtcNow
        };
    }

    /// <summary>
    /// The event's payload for rule handlers as JSON in <paramref name="payloadJson"/>, and why the trigger
    /// cannot fire with it: <see cref="NhAssistantErrorCodes.TriggerPayloadTooLarge"/> when it is longer
    /// than the payload limit in effect (AO-6), which is logged as a warning with the payload's length and
    /// the limit, never its content (AO-14). <see langword="null"/> when the payload fits or there is none.
    /// </summary>
    private string? PayloadRefusal(NhAssistantTriggerDefinition trigger, object evt, out string? payloadJson)
    {
        payloadJson = null;
        if (trigger.Payload?.Invoke(evt) is not { } payload)
        {
            return null;
        }

        var json = JsonSerializer.Serialize(payload, payload.GetType(), JsonSerializerOptions.Web);
        var maxCharacters = NhAssistantLimitResolver.CurrentOf(services).MaxInputPayloadCharacters;
        if (json.Length > maxCharacters)
        {
            logger.LogWarning(
                "The payload of trigger {TriggerId} for agent {AgentId} has {PayloadCharacters} characters of JSON, more than the {MaxCharacters} of the limits in effect (MaxInputPayloadCharacters); the trigger is rejected ({Reason}).",
                trigger.Id,
                trigger.AgentId,
                json.Length,
                maxCharacters,
                NhAssistantErrorCodes.TriggerPayloadTooLarge);
            return NhAssistantErrorCodes.TriggerPayloadTooLarge;
        }

        payloadJson = json;
        return null;
    }

    /// <summary>
    /// Rejects a fire before anything is queued, audited like every fire.
    /// </summary>
    private async Task<NhAssistantTriggerReceipt> RefuseFireAsync(
        NhAssistantTriggerFire fire,
        string reason,
        CancellationToken cancellationToken)
    {
        var receipt = Rejected(fire, null, reason);
        await AuditFireAsync(fire, receipt, cancellationToken);
        return receipt;
    }

    private NhAssistantTriggerReceipt Rejected(NhAssistantTriggerFire fire, Guid? conversationId, string reason)
    {
        logger.LogInformation(
            "Trigger {TriggerId} for agent {AgentId} was rejected ({Reason}).",
            fire.TriggerId,
            fire.AgentId,
            reason);
        return new NhAssistantTriggerReceipt(fire.TriggerId, NhAssistantTriggerOutcomes.Rejected, null, conversationId, reason);
    }
}
