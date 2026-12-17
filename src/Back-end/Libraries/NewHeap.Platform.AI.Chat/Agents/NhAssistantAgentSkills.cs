using System.Text.Json;
using Microsoft.Extensions.AI;

namespace NewHeap.Platform.AI.Chat;

/// <summary>
/// One skill of an agent: a part of its role with its own description, instructions, tools, model
/// profile or rules, daily budget, token ceiling, approval policy, state and triggers. A skill
/// shares the agent's identity, grants, accountability, thread, memory, briefing and continuity.
/// A run works in one skill at a time and its model sees only that skill's tools.
/// </summary>
public sealed class NhAssistantSkillOptions
{
    private readonly List<string> _toolSelectors = [];

    internal NhAssistantSkillOptions(string agentId, string id)
    {
        AgentId = agentId;
        Id = id;
    }

    public string AgentId { get; }

    public string Id { get; }

    /// <summary>
    /// What the skill is for, at most 300 characters; triage and <c>use_skill</c> show it.
    /// </summary>
    public string Description { get; internal set; } = string.Empty;

    /// <summary>
    /// The rule handler that runs the skill instead of a model.
    /// </summary>
    public Type? RuleHandlerType { get; internal set; }

    /// <summary>
    /// The model profile of the skill; <see langword="null"/> uses the agent's.
    /// </summary>
    public string? ProfileName { get; internal set; }

    /// <summary>
    /// Instructions appended to the agent's own.
    /// </summary>
    public NhAiTextAsset? Instructions { get; internal set; }

    /// <summary>
    /// The tool selectors the skill narrows the agent's to; empty uses the agent's.
    /// </summary>
    public IReadOnlyList<string> ToolSelectors => _toolSelectors;

    public long? MaxTokensPerRun { get; internal set; }

    public NhAssistantAgentBudget? DailyBudget { get; internal set; }

    public string? ApprovalPolicyId { get; internal set; }

    /// <summary>
    /// The classification of the data the model calls of a run in the skill carry, before the
    /// agent's; <see langword="null"/> uses the agent's.
    /// </summary>
    public NhAiDataClassification? DataClassification { get; internal set; }

    /// <summary>
    /// The skill's lower file limits once it accepts files; <see langword="null"/> while it accepts
    /// none, which is where every skill starts. A run in the skill reads files only when the agent
    /// accepts them too.
    /// </summary>
    public NhAssistantFileLimits? FileLimits { get; internal set; }

    /// <summary>
    /// Whether the skill accepts files.
    /// </summary>
    public bool AcceptsFiles => FileLimits is not null;

    /// <summary>
    /// The skill starts in shadow mode: its work goes to the agent's shadow thread of the subject,
    /// where nobody is notified and nothing executes. Administrators switch it at runtime with
    /// <c>INhAssistantAgentControl.SetSkillShadowAsync</c>.
    /// </summary>
    public bool Shadow { get; internal set; }

    /// <summary>
    /// The skill starts off (<see cref="NhAssistantAgentRunStates.Off"/>) the first time the
    /// application sees it; afterwards its stored state wins, also after a deploy.
    /// </summary>
    public bool StartsOff { get; internal set; }

    /// <summary>
    /// The version of a skill defined as data in the administration; <see langword="null"/> for a
    /// skill in code.
    /// </summary>
    public int? DataVersion { get; internal set; }

    /// <summary>
    /// The name a skill defined as data gives its rule handler.
    /// </summary>
    public string? RuleHandlerName { get; internal set; }

    /// <summary>
    /// The type of the typed result a run in the skill ends with, declared in code with
    /// <see cref="NhAssistantSkillBuilder.ResultSchema{TResult}"/> (AO-11); <see langword="null"/> for a skill
    /// in code without one and for a skill defined as data, whose schema is <see cref="ResultSchema"/>.
    /// </summary>
    public Type? ResultType { get; internal set; }

    /// <summary>
    /// The JSON Schema of the typed result a run in the skill ends with (AO-11): generated from
    /// <see cref="ResultType"/> for a skill in code, or the schema a version of a data skill holds;
    /// <see langword="null"/> for a skill whose runs end with text only.
    /// </summary>
    public string? ResultSchema => ResultType is { } type
        ? _generatedResultSchema ??= AIJsonUtilities.CreateJsonSchema(type).GetRawText()
        : ResultSchemaDefinition?.Json;

    /// <summary>
    /// Whether runs in the skill end with a typed result (AO-11).
    /// </summary>
    public bool HasResultSchema => ResultType is not null || ResultSchemaDefinition is not null;

    /// <summary>The checked result schema of a skill defined as data.</summary>
    internal Runs.NhAssistantMemorySchema? ResultSchemaDefinition { get; set; }

    /// <summary>
    /// The schema generated from <see cref="ResultType"/> read as the subset of JSON Schema the platform
    /// enforces (AO-16), to name the place where a result that the type refused does not fit;
    /// <see langword="null"/> for a skill without a type, or when the generated schema uses a keyword
    /// outside the subset. It never decides whether a result fits: the type does.
    /// </summary>
    internal Runs.NhAssistantMemorySchema? ResultTypeSchema => ResultType is null
        ? null
        : (_resultTypeSchema ??= new Lazy<Runs.NhAssistantMemorySchema?>(() => Runs.NhAssistantMemorySchema.ReadResult(ResultSchema))).Value;

    private string? _generatedResultSchema;

    private Lazy<Runs.NhAssistantMemorySchema?>? _resultTypeSchema;

    internal void SetToolSelectors(IEnumerable<string> selectors)
    {
        _toolSelectors.Clear();
        _toolSelectors.AddRange(selectors);
    }
}

/// <summary>
/// Configures a skill; see <see cref="NhAssistantAgentRunBuilder.Skill"/>.
/// </summary>
public sealed class NhAssistantSkillBuilder
{
    public const int MaxDescriptionLength = 300;

    private readonly NhAssistantSkillOptions _options;

    internal NhAssistantSkillBuilder(NhAssistantSkillOptions options)
    {
        _options = options;
    }

    /// <summary>
    /// What the skill is for, at most 300 characters. Triage and the model's <c>use_skill</c>
    /// choose by it, so say which events and questions it handles.
    /// </summary>
    public NhAssistantSkillBuilder Description(string description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        if (description.Length > MaxDescriptionLength)
        {
            throw new ArgumentOutOfRangeException(nameof(description), $"A skill description has at most {MaxDescriptionLength} characters.");
        }

        _options.Description = description.Trim();
        return this;
    }

    /// <summary>
    /// Runs the skill by rules first. When they hand over with <c>HandOver</c>, the model continues
    /// in this skill: with its tools, instructions, profile, run ceiling, budget and state.
    /// </summary>
    public NhAssistantSkillBuilder UseRuleHandler<THandler>()
        where THandler : class, INhAssistantAgentRuleHandler
    {
        _options.RuleHandlerType = typeof(THandler);
        return this;
    }

    /// <summary>
    /// Runs the skill with another model profile than the agent's, for example a stronger one. A
    /// skill with rules uses it for the model after the rules hand over.
    /// </summary>
    public NhAssistantSkillBuilder UseProfile(string profileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(profileName);
        _options.ProfileName = profileName;
        return this;
    }

    /// <summary>
    /// Instructions the model reads after the agent's own while it works in the skill.
    /// </summary>
    public NhAssistantSkillBuilder Instructions(NhAiTextAsset instructions)
    {
        ArgumentNullException.ThrowIfNull(instructions);
        _options.Instructions = instructions;
        return this;
    }

    /// <summary>
    /// Instructions the model reads after the agent's own while it works in the skill.
    /// </summary>
    public NhAssistantSkillBuilder Instructions(string instructions)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instructions);
        _options.Instructions = NhAiTextAssetFactory.Create(
            $"skill-{_options.AgentId}-{_options.Id}",
            1,
            instructions.Trim(),
            "assistant-skill:" + _options.AgentId,
            NhAiAssetRole.SystemInstructions,
            NhAiContextTrust.TrustedApplication,
            NhAiModelCapability.Chat,
            [],
            "default",
            NhAiDataClassification.Internal,
            NhAiRetentionCategory.Operational,
            $"{_options.AgentId}-{_options.Id}-v1");
        return this;
    }

    /// <summary>
    /// The tools of the skill, by id or <c>prefix.*</c> selector; each must be covered by the
    /// agent's own selectors. The model sees only these tools while it works in the skill.
    /// </summary>
    public NhAssistantSkillBuilder Tools(params string[] toolSelectors)
    {
        ArgumentNullException.ThrowIfNull(toolSelectors);
        if (toolSelectors.Length == 0 || toolSelectors.Any(selector => !NhAssistantAgentDefinition.IsValidSelector(selector)))
        {
            throw new ArgumentException("A skill names one or more valid tool selectors.", nameof(toolSelectors));
        }

        _options.SetToolSelectors(toolSelectors.Distinct(StringComparer.Ordinal));
        return this;
    }

    /// <summary>
    /// The token ceiling of a run while it works in the skill, instead of the agent's.
    /// </summary>
    public NhAssistantSkillBuilder MaxTokensPerRun(long tokens)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(tokens, 1);
        _options.MaxTokensPerRun = tokens;
        return this;
    }

    /// <summary>
    /// A daily budget of the skill next to the agent's; a run in the skill checks both.
    /// </summary>
    public NhAssistantSkillBuilder Budget(NhAssistantAgentBudget perDay)
    {
        ArgumentNullException.ThrowIfNull(perDay);
        _options.DailyBudget = perDay;
        return this;
    }

    /// <summary>
    /// The classification of the data the skill's model calls carry, instead of the agent's, for a
    /// skill that reads more sensitive data than the rest of its agent. The model profile the skill
    /// uses must permit it (<c>PermitDataClassifications</c>); otherwise its fallbacks are tried and
    /// the model call is refused when none permits it. Startup logs a warning when none does.
    /// </summary>
    public NhAssistantSkillBuilder DataClassification(NhAiDataClassification classification)
    {
        if (!Enum.IsDefined(classification))
        {
            throw new ArgumentOutOfRangeException(nameof(classification));
        }

        _options.DataClassification = classification;
        return this;
    }

    /// <summary>
    /// Lets a run in the skill read files, when the agent accepts them too
    /// (<see cref="NhAssistantAgentRunBuilder.AcceptsFiles"/>). A skill accepts no files until it is
    /// switched on here or, for a skill created there, in the administration. <paramref name="limits"/>
    /// can only lower the application's <see cref="NhAssistantLimits"/>; a turn in the skill uses the
    /// lowest limits of the application, the agent and the skill.
    /// </summary>
    public NhAssistantSkillBuilder AcceptsFiles(Action<NhAssistantFileLimits>? limits = null)
    {
        var fileLimits = new NhAssistantFileLimits();
        limits?.Invoke(fileLimits);
        _options.FileLimits = fileLimits;
        return this;
    }

    /// <summary>
    /// The approval policy of the skill's proposals, before the agent's.
    /// </summary>
    public NhAssistantSkillBuilder UseApprovalPolicy(string policyId)
    {
        if (!NhAiSubjectRef.IsValidType(policyId))
        {
            throw new ArgumentException("An approval policy id is a dash-case identifier.", nameof(policyId));
        }

        _options.ApprovalPolicyId = policyId;
        return this;
    }

    /// <summary>
    /// Starts the skill in shadow mode, so a team evaluates it on real events while the agent's
    /// other skills work live: the work that reaches the skill goes to the agent's shadow thread of
    /// the subject. An administrator puts it live at runtime without a deploy.
    /// </summary>
    public NhAssistantSkillBuilder Shadow(bool enabled = true)
    {
        _options.Shadow = enabled;
        return this;
    }

    /// <summary>
    /// Starts the skill off the first time the application sees it, while the agent's other skills
    /// work: triggers that name it are ignored and rules and triage do not route to it until an
    /// administrator switches it on. Only the first start applies it; after that the stored state
    /// wins, also after a deploy.
    /// </summary>
    public NhAssistantSkillBuilder StartsOff()
    {
        _options.StartsOff = true;
        return this;
    }

    /// <summary>
    /// Lets every run in the skill end with a typed result of <typeparamref name="TResult"/> (AO-11), for an
    /// application whose own flow uses the agent as a step (<c>INhAssistantAgentTriggers.StartAsync</c> with
    /// an <c>NhAssistantAgentStart</c>). A code rule ends with <c>NhAssistantRuleResult.Done(...).WithResult(result)</c>,
    /// a rule script with <c>done(summary, result)</c>, and a model gives the result as the JSON object its
    /// final answer ends with, which the run asks for with the schema generated from the type. The result is
    /// checked by reading it strictly as <typeparamref name="TResult"/>: a property the type does not have, a
    /// missing required constructor parameter or a <see langword="null"/> where the type does not allow one
    /// fails the run with <c>assistant-run-result-invalid</c>, and a run that ends without one fails with
    /// <c>assistant-run-result-missing</c>. The run keeps it as JSON, which
    /// <c>NhAssistantAgentRunFacts.GetResult&lt;TResult&gt;()</c> reads.
    /// </summary>
    public NhAssistantSkillBuilder ResultSchema<TResult>()
        where TResult : class
    {
        _options.ResultType = typeof(TResult);
        return this;
    }
}

/// <summary>
/// Configures the model triage of an agent with skills; see <see cref="NhAssistantAgentRunBuilder.Triage"/>.
/// </summary>
public sealed class NhAssistantTriageBuilder
{
    private readonly NhAssistantAgentRunOptions _options;

    internal NhAssistantTriageBuilder(NhAssistantAgentRunOptions options)
    {
        _options = options;
    }

    /// <summary>
    /// The model profile of the triage call, typically a small and cheap one with structured output.
    /// </summary>
    public NhAssistantTriageBuilder UseProfile(string profileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(profileName);
        _options.TriageProfileName = profileName;
        return this;
    }
}

/// <summary>
/// Who chose the skill a run works in.
/// </summary>
public static class NhAssistantSkillChoosers
{
    /// <summary>The trigger names the skill.</summary>
    public const string Trigger = "trigger";

    /// <summary>The agent's rule handler returned <c>UseSkill</c>.</summary>
    public const string Rules = "rules";

    /// <summary>The agent's model triage chose it.</summary>
    public const string Triage = "triage";

    /// <summary>The model switched to it with <c>use_skill</c>.</summary>
    public const string Model = "model";

    /// <summary>
    /// The run follows up a proposal that people decided or that finished executing, and continues
    /// in the skill of the run that made it.
    /// </summary>
    public const string FollowUp = "follow-up";
}
