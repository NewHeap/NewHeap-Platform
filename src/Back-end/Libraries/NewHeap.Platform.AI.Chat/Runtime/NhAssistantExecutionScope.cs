namespace NewHeap.Platform.AI.Chat.Runtime;

/// <summary>
/// Ambient state of the assistant turn that runs in the current asynchronous flow. The turn
/// runner owns it; the invocation-gate decorator, the durable managers, the evidence provider
/// and the audit relay read it. It never carries prompt, argument or result content outside
/// the tool call that captured it.
/// </summary>
internal sealed class NhAssistantTurnScope
{
    private int _toolCalls;
    private int _consultations;
    private int _askerDecisionReserved;
    private NhAiRunPause? _pause;

    public required Guid ConversationId { get; init; }

    public required Guid TurnId { get; init; }

    /// <summary>
    /// Where the time of this turn goes.
    /// </summary>
    public NhAssistantTurnClock Clock { get; init; } = new();

    /// <summary>
    /// The agent as it works in this turn: with the instructions, tools and profile of the skill it
    /// works in, if any.
    /// </summary>
    public required NhAssistantAgentDefinition Agent { get; set; }

    /// <summary>
    /// The accountable human actor who started the turn: the conversation owner or, in a shared
    /// conversation, the participant who sent the message. Tools, budgets and approvals use this actor.
    /// </summary>
    public required string OwnerActorId { get; init; }

    /// <summary>
    /// The owner of the conversation, which differs from <see cref="OwnerActorId"/> when a participant
    /// started the turn.
    /// </summary>
    public string? ConversationOwnerActorId { get; init; }

    /// <summary>
    /// The accountable owner taken from the caller's invocation context, or the owner actor when the
    /// context resolver does not set one. Proposals and tool contexts use this value.
    /// </summary>
    public required string AccountableOwnerId { get; init; }

    public required string ModelProfileName { get; set; }

    public required string PromptVersion { get; set; }

    public required string PromptHash { get; set; }

    /// <summary>
    /// The turn's deadline as it started, which its model and tool calls carry as
    /// <see cref="NhAiInvocationContext.Deadline"/>; <see cref="CurrentDeadline"/> is the deadline as it
    /// stands now.
    /// </summary>
    public required DateTimeOffset Deadline { get; init; }

    /// <summary>
    /// The clock of the turn's own timeout and of <see cref="Pause"/>: the system clock unless a test
    /// host registers another (<see cref="NhAssistantTiming.TurnClock"/>).
    /// </summary>
    public TimeProvider TimeoutClock { get; init; } = TimeProvider.System;

    /// <summary>
    /// The time the turn stands still while its person answers an MCP server's request for input, at
    /// most <see cref="NhAssistantElicitationLimits.MaxTurnPause"/> in all: the turn's own timeout stands
    /// still meanwhile and its deadline moves later by that time.
    /// </summary>
    public NhAiRunPause Pause => LazyInitializer.EnsureInitialized(ref _pause, () => new NhAiRunPause(Deadline, TimeoutClock));

    /// <summary>
    /// The turn's deadline as it stands now: <see cref="Deadline"/> moved later by the time the turn
    /// stood still for its person.
    /// </summary>
    public DateTimeOffset CurrentDeadline => Deadline + Pause.Paused;

    /// <summary>
    /// What is left of the time the turn may stand still for its person.
    /// </summary>
    public TimeSpan PauseLeft => NhAssistantElicitationLimits.MaxTurnPause - Pause.Paused;

    public required NhAssistantLimits Limits { get; init; }

    /// <summary>
    /// The composed instructions of the turn and their content-free identity.
    /// </summary>
    public NhAssistantComposedPrompt? Prompt { get; set; }

    /// <summary>
    /// Set when the turn answers a consultation: the consulted agent then works with the asker's
    /// rights, stores no messages and can only propose changes.
    /// </summary>
    public Runs.NhAssistantConsultationScope? Consultation { get; init; }

    /// <summary>
    /// What the turn's model and tool calls are for, one of <see cref="NhAiBudgetPurposes"/>; budget
    /// requests carry it.
    /// </summary>
    public string BudgetPurpose { get; init; } = NhAiBudgetPurposes.Chat;

    /// <summary>
    /// The agent run the turn belongs to; <see langword="null"/> for a turn in a conversation.
    /// </summary>
    public Guid? RunId { get; init; }

    /// <summary>
    /// The turn belongs to a run in an agent's shadow thread (<see cref="NhAssistantTurnRunner.IsShadowRunTurn"/>):
    /// its work is evaluated, so it never reaches a live agent, neither through a consultation nor
    /// through a request for a run.
    /// </summary>
    public bool ShadowRun { get; init; }

    /// <summary>
    /// The governed tools the agent is offered in this turn, set when the model's tools are registered,
    /// so a composition or the script tool can describe its steps before its own call
    /// (<see cref="NhAssistantToolStepTurn"/>).
    /// </summary>
    public IReadOnlyList<NhAiToolDescriptor> OfferedTools { get; set; } = [];

    /// <summary>
    /// The skill the turn works in; <see langword="null"/> while it works with the agent's own tools.
    /// </summary>
    public string? SkillId { get; set; }

    /// <summary>
    /// Whose credential the tools of each loaded MCP server carry, for the audit of their calls.
    /// </summary>
    public IReadOnlyDictionary<string, string>? McpConnectionOwners { get; set; }

    /// <summary>
    /// The application's channel that started the turn through <c>INhAssistantConversationTurns</c>, which
    /// its audit events record; <see langword="null"/> for a turn of the endpoints or a run.
    /// </summary>
    public string? Channel { get; set; }

    /// <summary>
    /// The channel's id of the author the application does not know whose message started the turn (EC-6),
    /// which its audit events record; <see langword="null"/> for a person's turn and a run.
    /// </summary>
    public string? ExternalAuthorId { get; set; }

    /// <summary>
    /// The subject of a person's chat about one (FB25), which the turn's tool calls carry as
    /// <see cref="NhAiInvocationContext.ConversationSubject"/>; <see langword="null"/> otherwise.
    /// </summary>
    public NhAiSubjectRef? ConversationSubject { get; init; }

    /// <summary>
    /// Adds the content-free prompt identity of this turn to an audit event, and the channel and the
    /// external author that started the turn to an event that names none.
    /// </summary>
    public NhAssistantAuditEvent WithPromptIdentity(NhAssistantAuditEvent evt)
    {
        if (Channel is not null && evt.Channel is null)
        {
            evt = evt with { Channel = Channel };
        }
        if (ExternalAuthorId is not null && evt.ExternalAuthorId is null)
        {
            evt = evt with { ExternalAuthorId = ExternalAuthorId };
        }

        return Prompt is null
            ? evt
            : evt with
            {
                ApplicationContextVersion = Prompt.ApplicationContextVersion,
                ApplicationContextHash = Prompt.ApplicationContextHash,
                InstructionsVersion = Prompt.InstructionsVersion,
                InstructionsHash = Prompt.InstructionsHash,
                PreferencesHash = Prompt.PreferencesHash,
                ContextFactCount = Prompt.FactCount,
                PageEntityCount = Prompt.PageEntityCount,
                HadPageContext = Prompt.HadPageContext,
                ApplicationMapHash = Prompt.ApplicationMapHash,
                RetrievedContextHash = Prompt.RetrievedContextHash
            };
    }

    public string? TenantId { get; init; }

    public int ToolCalls => Volatile.Read(ref _toolCalls);

    /// <summary>
    /// Set when the durable daily budget of the accountable actor refused a reservation in this turn.
    /// </summary>
    public bool BudgetExhausted { get; private set; }

    public void MarkBudgetExhausted()
    {
        BudgetExhausted = true;
    }

    public int IncrementToolCalls()
    {
        return Interlocked.Increment(ref _toolCalls);
    }

    /// <summary>
    /// Starts the counts of a turn that continues after a question at what its earlier part used, so
    /// the question does not hand the turn a new allowance.
    /// </summary>
    public void ContinueCounts(int toolCalls, int consultations)
    {
        Volatile.Write(ref _toolCalls, toolCalls);
        Volatile.Write(ref _consultations, consultations);
    }

    /// <summary>
    /// The consultations this turn started, counted against its consultation limit (LS22).
    /// </summary>
    public int Consultations => Volatile.Read(ref _consultations);

    /// <summary>
    /// Counts one more consultation of this turn and returns the new count.
    /// </summary>
    public int IncrementConsultations()
    {
        return Interlocked.Increment(ref _consultations);
    }

    /// <summary>
    /// Reserves the one decision of the turn's person that a consultation of this turn may leave for
    /// them (CP7): the first consultation proposal the person decides in their own conversation.
    /// Returns <see langword="false"/> when one is reserved already.
    /// </summary>
    public bool TryReserveAskerDecision()
    {
        return Interlocked.Exchange(ref _askerDecisionReserved, 1) == 0;
    }

    /// <summary>
    /// Releases a reservation that did not lead to a proposal.
    /// </summary>
    public void ReleaseAskerDecision()
    {
        Volatile.Write(ref _askerDecisionReserved, 0);
    }
}

/// <summary>
/// Ambient state of one governed tool call inside a turn.
/// </summary>
internal sealed class NhAssistantToolCallScope
{
    private readonly object _sync = new();
    private readonly List<NhAiAuditRecord> _auditRecords = [];

    public required Guid InvocationId { get; init; }

    public required NhAiToolDescriptor Descriptor { get; init; }

    public required string IdempotencyKey { get; init; }

    public Guid? ProposalId { get; init; }

    public Guid? ApprovalId { get; init; }

    /// <summary>
    /// The exact typed arguments the invoker evaluated when it asked for approval evidence.
    /// </summary>
    public object? CapturedArguments { get; private set; }

    /// <summary>
    /// The invocation context the invoker evaluated when it asked for approval evidence.
    /// </summary>
    public NhAiInvocationContext? CapturedContext { get; private set; }

    /// <summary>
    /// Set by a consultation this call ran when the consulted agent left a proposal that the turn's
    /// person decides in their own conversation: the turn then waits for that decision.
    /// </summary>
    public Runs.NhAssistantAskerDecision? AskerDecision { get; set; }

    /// <summary>
    /// The interceptor of the model loop that made the call, through which a composition or script the
    /// call runs runs its steps; <see langword="null"/> for a call the model did not make, such as an
    /// approved proposal that executes.
    /// </summary>
    public NhAssistantToolCallInterceptor? Interceptor { get; init; }

    /// <summary>
    /// The call's tool invocation row, which the steps of a composition or script it runs belong to.
    /// </summary>
    public Entities.AssistantToolInvocation? Row { get; init; }

    /// <summary>
    /// Set by the step runtime when the call runs a composition or script: how the chain ended, which
    /// decides how the call itself ends.
    /// </summary>
    public INhAssistantStepChain? Chain { get; set; }

    /// <summary>
    /// Where a call of a rule turn came from when its agent lets rules run without approval (AO-2);
    /// <see langword="null"/> for every other call, which in a rule turn never runs without approval.
    /// </summary>
    public Governance.NhAssistantRuleCall? RuleCall { get; init; }

    /// <summary>
    /// Set when a live switch let the call through (AO-5): the run it reserved, which the call's outcome
    /// closes, and whether the switch approves the call's proposal for the application instead (AO-3).
    /// </summary>
    public Governance.NhAssistantWithoutApprovalReservation? WithoutApproval { get; set; }

    /// <summary>
    /// Set when a live switch would have let the call through but the daily maximum held it (AO-5): the
    /// switch's version, which the proposal the call becomes records.
    /// </summary>
    public int? WithoutApprovalHeld { get; set; }

    public IReadOnlyList<NhAiAuditRecord> AuditRecords
    {
        get
        {
            lock (_sync)
            {
                return _auditRecords.ToArray();
            }
        }
    }

    public void CaptureApprovalRequest(object arguments, NhAiInvocationContext context)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(context);
        CapturedArguments = arguments;
        CapturedContext = context;
    }

    public void RecordAudit(NhAiAuditRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        lock (_sync)
        {
            _auditRecords.Add(record);
        }
    }
}

internal static class NhAssistantExecutionScope
{
    private static readonly AsyncLocal<NhAssistantTurnScope?> CurrentTurnValue = new();
    private static readonly AsyncLocal<NhAssistantToolCallScope?> CurrentCallValue = new();

    public static NhAssistantTurnScope? CurrentTurn => CurrentTurnValue.Value;

    public static NhAssistantToolCallScope? CurrentCall => CurrentCallValue.Value;

    /// <summary>
    /// Enters a turn for the calling asynchronous flow and everything it awaits.
    /// </summary>
    public static IDisposable EnterTurn(NhAssistantTurnScope turn)
    {
        ArgumentNullException.ThrowIfNull(turn);
        var previousTurn = CurrentTurnValue.Value;
        var previousCall = CurrentCallValue.Value;
        CurrentTurnValue.Value = turn;
        CurrentCallValue.Value = null;
        return new Restore(() =>
        {
            CurrentTurnValue.Value = previousTurn;
            CurrentCallValue.Value = previousCall;
        });
    }

    /// <summary>
    /// Enters one governed tool call inside the current turn.
    /// </summary>
    public static IDisposable EnterCall(NhAssistantToolCallScope call)
    {
        ArgumentNullException.ThrowIfNull(call);
        if (CurrentTurnValue.Value is null)
        {
            throw new InvalidOperationException("An assistant tool call requires an active assistant turn.");
        }
        var previous = CurrentCallValue.Value;
        CurrentCallValue.Value = call;
        return new Restore(() => CurrentCallValue.Value = previous);
    }

    private sealed class Restore(Action restore) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                restore();
            }
        }
    }
}
