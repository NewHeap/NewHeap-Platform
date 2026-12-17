using System.Globalization;
using System.Text.Json;

namespace NewHeap.Platform.AI.Chat;

/// <summary>
/// Runs an agent's headless runs with application rules instead of a language model. Register it
/// with <c>ConfigureAgent(id, agent =&gt; agent.UseRuleHandler&lt;THandler&gt;())</c>. The handler
/// evaluates the subject's current state, proposes through
/// <see cref="NhAssistantRuleContext.ProposeAsync{TInput}"/> and ends the run with a summary, or hands
/// the run over to the agent's model when a case needs judgement. A rule turn calls no model.
/// </summary>
public interface INhAssistantAgentRuleHandler
{
    Task<NhAssistantRuleResult> RunAsync(NhAssistantRuleContext context, CancellationToken cancellationToken);
}

/// <summary>
/// How a rule run ends: with a summary, or handed over to the agent's model.
/// </summary>
public sealed class NhAssistantRuleResult
{
    /// <summary>The longest summary a rule run writes into the thread.</summary>
    public const int MaxSummaryLength = 2_000;

    private NhAssistantRuleResult(
        string? summary,
        string? handOverReason,
        string? skillId = null,
        Func<CultureInfo, string>? localizedSummary = null)
    {
        Summary = summary;
        HandOverReason = handOverReason;
        SkillId = skillId;
        LocalizedSummary = localizedSummary;
    }

    /// <summary>
    /// The alerts the rules raise when the run's rules end, in order; see <see cref="WithAlerts"/>.
    /// </summary>
    public IReadOnlyList<NhAssistantAlert> Alerts { get; private init; } = [];

    /// <summary>
    /// The open alerts the rules resolve when the run's rules end; see <see cref="ResolveAlerts"/>.
    /// </summary>
    public IReadOnlyList<NhAssistantAlertKey> AlertsToResolve { get; private init; } = [];

    /// <summary>
    /// The same result that also raises <paramref name="alerts"/> once the rules end (FB87): warnings for
    /// people, with nothing to approve. Each alert's kind must be listed with the agent's
    /// <c>Alerts(...)</c>; a kind that is not fails the run with
    /// <see cref="NhAssistantAlertCodes.KindNotListed"/> and raises none of them. The same kind, subject
    /// and key update the open alert in place, so a daily round raises the same alert every day without
    /// warning people every day. A paused or stopped agent raises nothing; a shadow run records them as
    /// shadow alerts that reach nobody. <see cref="NhAssistantLimits.MaxAlertsPerRun"/> and
    /// <see cref="NhAssistantLimits.MaxAlertsPerSubjectPerDay"/> bound them.
    /// </summary>
    public NhAssistantRuleResult WithAlerts(params NhAssistantAlert[] alerts)
    {
        ArgumentNullException.ThrowIfNull(alerts);
        if (alerts.Any(alert => alert is null))
        {
            throw new ArgumentException("An alert is missing.", nameof(alerts));
        }
        if (Alerts.Count + alerts.Length > NhAssistantAlertLimits.MaxAlertsPerResult)
        {
            throw new ArgumentException(
                $"A rule result raises at most {NhAssistantAlertLimits.MaxAlertsPerResult} alerts.",
                nameof(alerts));
        }

        return new NhAssistantRuleResult(Summary, HandOverReason, SkillId, LocalizedSummary)
        {
            Alerts = [.. Alerts, .. alerts],
            AlertsToResolve = AlertsToResolve,
            ResultJson = ResultJson
        };
    }

    /// <summary>
    /// The same result that also resolves the open alerts <paramref name="keys"/> name once the rules
    /// end, such as a warning about a task that was completed meanwhile: they close, and their deliveries
    /// that did not go out are taken back. Each key's kind must be listed with the agent's
    /// <c>Alerts(...)</c>. A shadow run resolves only its shadow alerts. A kind declared with
    /// <see cref="NhAssistantAlertKindBuilder.ResolveWhenNotRaised"/> needs no call for the run's own
    /// subject: what a finished run did not raise again is resolved by omission.
    /// </summary>
    public NhAssistantRuleResult ResolveAlerts(params NhAssistantAlertKey[] keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        if (keys.Any(key => key is null))
        {
            throw new ArgumentException("An alert key is missing.", nameof(keys));
        }
        if (AlertsToResolve.Count + keys.Length > NhAssistantAlertLimits.MaxAlertsPerResult)
        {
            throw new ArgumentException(
                $"A rule result resolves at most {NhAssistantAlertLimits.MaxAlertsPerResult} alerts.",
                nameof(keys));
        }

        return new NhAssistantRuleResult(Summary, HandOverReason, SkillId, LocalizedSummary)
        {
            Alerts = Alerts,
            AlertsToResolve = [.. AlertsToResolve, .. keys],
            ResultJson = ResultJson
        };
    }

    /// <summary>
    /// The typed result the rules end the run with (AO-11), as JSON; see <see cref="WithResult"/>.
    /// <see langword="null"/> without one.
    /// </summary>
    public string? ResultJson { get; private init; }

    /// <summary>
    /// The same result that also ends the run with the typed result <paramref name="result"/> (AO-11),
    /// serialized with the web defaults, for a skill that declares a result schema
    /// (<c>ResultSchema&lt;TResult&gt;()</c> in code, or a schema of a skill defined as data). The run checks it
    /// against that schema when it completes and keeps it, so the application's flow continues on it
    /// (<c>NhAssistantAgentRunFacts.ResultJson</c>); one that does not fit fails the run with
    /// <c>assistant-run-result-invalid</c>. A skill without a schema keeps no result. Only a run that the
    /// rules end with <see cref="Done(string)"/> has one; a hand-over or a skill route continues the run.
    /// </summary>
    /// <exception cref="InvalidOperationException">The result hands the run over or routes it to a skill.</exception>
    /// <exception cref="ArgumentException">The result is no JSON object.</exception>
    public NhAssistantRuleResult WithResult(object result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (HandsOver)
        {
            throw new InvalidOperationException("Only rules that end the run with Done end it with a result.");
        }

        var json = result is JsonElement element
            ? element.GetRawText()
            : JsonSerializer.Serialize(result, result.GetType(), JsonSerializerOptions.Web);
        using (var document = JsonDocument.Parse(json))
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new ArgumentException("A run's result is a JSON object.", nameof(result));
            }
        }

        return new NhAssistantRuleResult(Summary, HandOverReason, SkillId, LocalizedSummary)
        {
            Alerts = Alerts,
            AlertsToResolve = AlertsToResolve,
            ResultJson = json
        };
    }

    /// <summary>
    /// The skill the rules route the run to; <see langword="null"/> otherwise.
    /// </summary>
    public string? SkillId { get; }

    public bool UsesSkill => SkillId is not null;

    /// <summary>
    /// What the rules did, written to the thread as the agent's message and kept as the run summary,
    /// in the culture the run works in.
    /// </summary>
    public string? Summary { get; }

    /// <summary>
    /// The summary in a culture, for the run's result in each language people read it in; set by
    /// <see cref="Done(Func{CultureInfo, string})"/>.
    /// </summary>
    internal Func<CultureInfo, string>? LocalizedSummary { get; }

    /// <summary>
    /// Why the rules hand the run over to the model; <see langword="null"/> when they finished it.
    /// </summary>
    public string? HandOverReason { get; }

    public bool HandsOver => HandOverReason is not null;

    /// <summary>
    /// Ends the run. <paramref name="summary"/> says what the rules did, for example which
    /// proposals they made or that nothing needed doing.
    /// </summary>
    public static NhAssistantRuleResult Done(string summary)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(summary);
        if (summary.Length > MaxSummaryLength)
        {
            throw new ArgumentException($"A rule summary has at most {MaxSummaryLength} characters.", nameof(summary));
        }

        return new NhAssistantRuleResult(summary.Trim(), null);
    }

    /// <summary>
    /// Ends the run with a summary in every language people read its result in. The platform asks
    /// for <paramref name="summary"/> once in the culture the run works in, which the thread shows
    /// and the agent's memory keeps, and once per supported UI culture, with that culture current, for
    /// the run's result: the runs view, the board, the run history and an object's agents show each
    /// reader the summary in their own language. A culture whose summary fails, is empty or is too
    /// long falls back to the run's culture.
    /// </summary>
    public static NhAssistantRuleResult Done(Func<CultureInfo, string> summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        var current = summary(CultureInfo.CurrentUICulture);
        ArgumentException.ThrowIfNullOrWhiteSpace(current, nameof(summary));
        if (current.Length > MaxSummaryLength)
        {
            throw new ArgumentException($"A rule summary has at most {MaxSummaryLength} characters.", nameof(summary));
        }

        return new NhAssistantRuleResult(current.Trim(), null, localizedSummary: summary);
    }

    /// <summary>
    /// Continues the same run with the agent's model, which reads <paramref name="reason"/>.
    /// Proposals the rules already made stay.
    /// </summary>
    public static NhAssistantRuleResult HandOver(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        if (reason.Length > MaxSummaryLength)
        {
            throw new ArgumentException($"A hand-over reason has at most {MaxSummaryLength} characters.", nameof(reason));
        }

        return new NhAssistantRuleResult(null, reason.Trim());
    }

    /// <summary>
    /// Continues the same run in one of the agent's skills, with <paramref name="reason"/> as the
    /// first section of its briefing. Proposals the rules already made stay. A skill that is paused
    /// lets the run's events wait for it; a stopped skill ends the run.
    /// </summary>
    public static NhAssistantRuleResult UseSkill(string skillId, string reason)
    {
        if (!NhAiSubjectRef.IsValidType(skillId))
        {
            throw new ArgumentException("A skill id is a dash-case identifier.", nameof(skillId));
        }
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        if (reason.Length > MaxSummaryLength)
        {
            throw new ArgumentException($"A routing reason has at most {MaxSummaryLength} characters.", nameof(reason));
        }

        return new NhAssistantRuleResult(null, reason.Trim(), skillId);
    }
}

/// <summary>
/// One input of a rule run: an event, schedule tick, webhook call, request or follow-up.
/// </summary>
/// <param name="TriggerId">The trigger that wrote it.</param>
/// <param name="Text">The trigger's message.</param>
/// <param name="PayloadJson">The payload the trigger stored with the event, as JSON.</param>
public sealed record NhAssistantRuleInput(
    string? TriggerId,
    string Text,
    string? PayloadJson,
    DateTimeOffset CreatedAt)
{
    /// <summary>
    /// The payload the trigger stored with <c>Payload(...)</c>, or <see langword="null"/>.
    /// </summary>
    public TPayload? GetPayload<TPayload>()
    {
        return PayloadJson is null ? default : JsonSerializer.Deserialize<TPayload>(PayloadJson, JsonSerializerOptions.Web);
    }
}

/// <summary>
/// An earlier proposal of the thread that people rejected or that closed because it no longer fit.
/// </summary>
/// <param name="ClosedAt">When it was rejected or closed.</param>
/// <param name="Kind">For an invalidation, one of <see cref="NhAssistantStaleKinds"/>.</param>
public sealed record NhAssistantRuleDecision(
    Guid ApprovalId,
    string ToolId,
    DateTimeOffset ClosedAt,
    string? Kind);

/// <summary>
/// What became of a proposal a rule asked for.
/// </summary>
/// <param name="ApprovalId">The recorded proposal, or the open or rejected one that made it unnecessary.</param>
/// <param name="Superseded">Pending proposals for the same objects that the new one replaced.</param>
/// <param name="RejectedAt">When people rejected the same proposal, for <see cref="NhAssistantProposeOutcome.RecentlyRejected"/>.</param>
/// <param name="Code">
/// Why a proposal was refused, or, for <see cref="NhAssistantProposeOutcome.NotNeeded"/>, the reason
/// code of the guard that found it not needed.
/// </param>
public sealed record NhAssistantRuleProposal(
    NhAssistantProposeOutcome Outcome,
    Guid? ApprovalId,
    IReadOnlyList<Guid> Superseded,
    DateTimeOffset? RejectedAt,
    string? Code)
{
    /// <summary>
    /// The object the proposal waits at, when it concerns another object than the run's own and the
    /// platform placed it in the agent's thread there; <see langword="null"/> in the run's own thread.
    /// </summary>
    public NhAiSubjectRef? PlacedAt { get; init; }

    /// <summary>
    /// Why a proposal for another object was not placed there, one of
    /// <see cref="NhAssistantPlacementReasons"/>, when <see cref="Code"/> is
    /// <c>assistant-proposal-not-placed</c>.
    /// </summary>
    public string? PlacementReason { get; init; }

    /// <summary>
    /// For <see cref="NhAssistantProposeOutcome.NotNeeded"/>, why the guard found the proposal not needed:
    /// <see cref="NhAiStaleKind.AlreadyDone"/>, <see cref="NhAiStaleKind.NotApplicable"/> or
    /// <see cref="NhAiStaleKind.Changed"/>, as <see cref="NhAiPreconditionResult.Kind"/> says;
    /// <see langword="null"/> for the other outcomes.
    /// </summary>
    public NhAiStaleKind? NotNeededKind { get; init; }

    /// <summary>
    /// For <see cref="NhAssistantProposeOutcome.NotNeeded"/>, the guard's explanation in the culture the
    /// run works in, such as "Office task completed by Henk on 14 Oct"; <see langword="null"/> when the
    /// guard gives none.
    /// </summary>
    public string? Explanation { get; init; }

    /// <summary>
    /// For <see cref="NhAssistantProposeOutcome.NotNeeded"/>, the guard's explanation in the culture the
    /// run works in and in every supported UI culture, by culture name (case-insensitive), the run's
    /// culture first: the same texts a proposal that becomes stale stores. A culture whose explanation
    /// fails or is empty is missing, and cultures that would make the texts too long are left out.
    /// Empty when the guard gives no explanation and for the other outcomes.
    /// </summary>
    public IReadOnlyDictionary<string, string> Explanations { get; init; } = EmptyExplanations;

    /// <summary>
    /// For <see cref="NhAssistantProposeOutcome.Ran"/>, what the call returned, as the shared tool result
    /// (<see cref="NhAiToolResult"/>); <see langword="null"/> for the other outcomes.
    /// </summary>
    public System.Text.Json.JsonElement? Result { get; init; }

    private static readonly IReadOnlyDictionary<string, string> EmptyExplanations =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    internal static NhAssistantRuleProposal Refused(string code)
    {
        return new NhAssistantRuleProposal(NhAssistantProposeOutcome.Refused, null, [], null, code);
    }
}

/// <summary>
/// What became of a request to record a proposal.
/// </summary>
public enum NhAssistantProposeOutcome
{
    /// <summary>The proposal was recorded and waits for people.</summary>
    Created = 0,

    /// <summary>
    /// The same proposal, or one for the same objects, already waits for a decision or its execution.
    /// </summary>
    AlreadyOpen = 1,

    /// <summary>People rejected the same proposal within the policy's rejection cooldown.</summary>
    RecentlyRejected = 2,

    /// <summary>
    /// The tool may not be proposed this way: the agent may not use it, it needs no approval or the
    /// arguments do not fit.
    /// </summary>
    Refused = 3,

    /// <summary>
    /// A proposal guard that checks at proposal time (<see cref="NhAiProposalGuardStages.Proposal"/>)
    /// found the proposal not needed, for example because the work is already done. Nothing was
    /// recorded; <see cref="NhAssistantRuleProposal.Explanation"/> says why.
    /// </summary>
    NotNeeded = 4,

    /// <summary>
    /// An administrator's live switch for the agent and the tool let the call run without a proposal
    /// (AO-2), which the agent's registration allows (<see cref="NhAssistantAgentRunBuilder.AllowRulesWithoutApproval"/>).
    /// <see cref="NhAssistantRuleProposal.Result"/> is the tool's result and <see cref="NhAssistantRuleProposal.Code"/>
    /// its failure code when it failed. For a tool the application executes the switch approved the
    /// proposal instead, which <see cref="NhAssistantRuleProposal.ApprovalId"/> names and the application
    /// executes later. Never occurs without that registration.
    /// </summary>
    Ran = 5
}

/// <summary>
/// What a rule handler knows about its run and what it may do. Read the application's own data
/// directly; propose through <see cref="ProposeAsync{TInput}"/>.
/// </summary>
public sealed class NhAssistantRuleContext
{
    private readonly Func<string, object, Func<CultureInfo, string?>?, CancellationToken, Task<NhAssistantRuleProposal>> _propose;
    private readonly Func<object, CancellationToken, Task<bool>> _updateMemory;
    private readonly Func<string, NhAiSubjectRef, string, object?, CancellationToken, Task<NhAssistantHandOffReceipt>> _handOff;

    internal NhAssistantRuleContext(
        string agentId,
        Guid runId,
        string triggerId,
        NhAssistantSkillOptions? skill,
        bool skillCandidate,
        NhAiSubjectInfo subject,
        string? initiatorActorId,
        string accountableOwnerId,
        bool shadow,
        IReadOnlyList<NhAssistantRuleInput> inputs,
        string? memoryJson,
        IReadOnlyList<string> recentSummaries,
        IReadOnlyList<NhAssistantRuleDecision> recentRejections,
        IReadOnlyList<NhAssistantRuleDecision> recentInvalidations,
        Func<string, object, Func<CultureInfo, string?>?, CancellationToken, Task<NhAssistantRuleProposal>> propose,
        Func<object, CancellationToken, Task<bool>> updateMemory,
        Func<string, NhAiSubjectRef, string, object?, CancellationToken, Task<NhAssistantHandOffReceipt>> handOff)
    {
        AgentId = agentId;
        RunId = runId;
        TriggerId = triggerId;
        SkillId = skill?.Id;
        SkillVersion = skill?.DataVersion;
        SkillCandidate = skill is null ? null : skillCandidate;
        Subject = subject;
        InitiatorActorId = initiatorActorId;
        AccountableOwnerId = accountableOwnerId;
        Shadow = shadow;
        Inputs = inputs;
        MemoryJson = memoryJson;
        RecentSummaries = recentSummaries;
        RecentRejections = recentRejections;
        RecentInvalidations = recentInvalidations;
        _propose = propose;
        _updateMemory = updateMemory;
        _handOff = handOff;
    }

    public string AgentId { get; }

    public Guid RunId { get; }

    /// <summary>The trigger that started the run, such as an event trigger or <c>manual</c>.</summary>
    public string TriggerId { get; }

    /// <summary>
    /// The skill the run works in while these rules run; <see langword="null"/> for the agent's own
    /// rules outside a skill. A handler registered once with <c>AddRuleHandler</c> and named by several
    /// skills reads here which one it runs for.
    /// </summary>
    public string? SkillId { get; }

    /// <summary>
    /// The version of the skill defined as data in the administration; <see langword="null"/> for a
    /// skill in code and outside a skill.
    /// </summary>
    public int? SkillVersion { get; }

    /// <summary>
    /// <see langword="true"/> when the run evaluates the candidate version of its skill in the shadow
    /// thread, next to the live version's run on the same event; <see langword="false"/> for the
    /// version in effect; <see langword="null"/> outside a skill.
    /// </summary>
    public bool? SkillCandidate { get; }

    /// <summary>The subject as its resolver describes it now.</summary>
    public NhAiSubjectInfo Subject { get; }

    public string? InitiatorActorId { get; }

    public string AccountableOwnerId { get; }

    /// <summary>The run is a shadow run: its proposals are recorded for evaluation only.</summary>
    public bool Shadow { get; }

    /// <summary>The inputs the run received, oldest first.</summary>
    public IReadOnlyList<NhAssistantRuleInput> Inputs { get; }

    /// <summary>The thread's working memory as JSON, or <see langword="null"/>.</summary>
    public string? MemoryJson { get; }

    /// <summary>The summaries of the thread's last runs, newest first.</summary>
    public IReadOnlyList<string> RecentSummaries { get; }

    /// <summary>Proposals of the thread that people rejected recently, newest first.</summary>
    public IReadOnlyList<NhAssistantRuleDecision> RecentRejections { get; }

    /// <summary>
    /// Proposals of the thread that closed recently because the work was already done or no longer
    /// applied, newest first.
    /// </summary>
    public IReadOnlyList<NhAssistantRuleDecision> RecentInvalidations { get; }

    /// <summary>The working memory as <typeparamref name="TMemory"/>, or <see langword="null"/>.</summary>
    public TMemory? GetMemory<TMemory>()
        where TMemory : class
    {
        return MemoryJson is null ? null : JsonSerializer.Deserialize<TMemory>(MemoryJson, JsonSerializerOptions.Web);
    }

    /// <summary>
    /// Records a proposal of <paramref name="toolId"/> through the same governed flow as a model's
    /// tool call: the agent's tools and grants, the approval policy (always deferred for rules), the
    /// presentation in every supported culture, guards, deduplication, audit and live updates.
    /// <paramref name="rationale"/> says why, in each culture; approvers read it with the proposal
    /// and the model reads it when a person asks about it in the thread. Only tools that change
    /// state can be proposed; nothing executes before people approve.
    /// </summary>
    public Task<NhAssistantRuleProposal> ProposeAsync<TInput>(
        string toolId,
        TInput arguments,
        Func<CultureInfo, string?>? rationale = null,
        CancellationToken cancellationToken = default)
        where TInput : notnull
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(toolId);
        ArgumentNullException.ThrowIfNull(arguments);
        return _propose(toolId, arguments, rationale, cancellationToken);
    }

    /// <summary>
    /// Applies a JSON Merge Patch to the working memory, under the same schema rules as the model's
    /// memory function. Returns false when the patch does not fit the schema.
    /// </summary>
    public Task<bool> UpdateMemoryAsync(object patch, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(patch);
        return _updateMemory(patch, cancellationToken);
    }

    /// <summary>
    /// Hands work on <paramref name="subject"/> to another agent that accepts hand-offs from this
    /// agent (<c>AcceptHandOffs</c>). The target works in its own thread, under its own grants and
    /// approval policies, with <paramref name="message"/> as data from this agent and
    /// <paramref name="payload"/> for its rule handler. The subject must belong to the same scope
    /// key as this run's subject. A paused target lets the work wait; a refusal carries its code, also
    /// a payload longer as JSON than the payload limit in effect
    /// (<see cref="NhAssistantLimitOptions.MaxInputPayloadCharacters"/>), which is refused with
    /// <see cref="NhAssistantErrorCodes.HandOffPayloadTooLarge"/>. The same run hands the same subject to
    /// the same agent once.
    /// </summary>
    /// <exception cref="ArgumentException">The target is no agent id, or the message is empty or longer
    /// than <see cref="NhAssistantHandOffTools.MaxMessageChars"/>.</exception>
    public Task<NhAssistantHandOffReceipt> HandOffAsync(
        string targetAgentId,
        NhAiSubjectRef subject,
        string message,
        object? payload = null,
        CancellationToken cancellationToken = default)
    {
        NhAssistantNames.ValidateSegment(targetAgentId, nameof(targetAgentId));
        ArgumentNullException.ThrowIfNull(subject);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        if (message.Length > NhAssistantHandOffTools.MaxMessageChars)
        {
            throw new ArgumentException(
                $"A hand-off message has at most {NhAssistantHandOffTools.MaxMessageChars} characters.",
                nameof(message));
        }

        return _handOff(targetAgentId, subject, message.Trim(), payload, cancellationToken);
    }
}
