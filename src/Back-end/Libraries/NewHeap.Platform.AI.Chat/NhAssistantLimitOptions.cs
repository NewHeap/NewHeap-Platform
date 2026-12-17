using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace NewHeap.Platform.AI.Chat;

/// <summary>
/// The limits of agent work that an application may raise at setup (AO-6): the steps of one composition or
/// script call, the length of a script, the writes of one rule script run, the subjects of a dry run, the
/// shadow runs kept per version, the payload of a trigger for rules, the stored arguments and results of a
/// tool call and the result of a run. Each starts at today's value (its <c>Default…</c> constant) and the
/// platform never accepts more than its <c>HardMax…</c> constant; the columns that hold such values are as
/// wide as the hard maximum, so a later change needs no migration.
/// </summary>
/// <remarks>
/// Code sets the ceiling with <see cref="NhAssistantBuilder.ConfigureLimits"/>: a value outside its range
/// stops the host at startup. Configuration (<c>NewHeap:AI:Assistant:Limits</c>) chooses within it per
/// installation: a configured value counts from today's value up to the value code set, and a value
/// outside that range counts as the nearest bound. Without <c>ConfigureLimits</c> configuration cannot
/// raise anything. The limits are read for every piece of work they bound, so a reloaded configuration
/// applies to the next one.
/// <para>
/// Today's value is the floor of every limit (AO-14): running or stored work was validated against it, so
/// no layer goes below it. When the host starts, a configured value that does not take effect as it reads
/// is logged once as a warning that names the key, the configured value and the value in effect: below the
/// floor, above the ceiling of code, or a script length the stored arguments cannot hold. A small
/// installation lowers its load with the agents' script limits, budgets, schedules and the daily maximum of
/// running without approval instead.
/// </para>
/// </remarks>
public sealed class NhAssistantLimitOptions
{
    /// <summary>The default of <see cref="MaxToolSteps"/>.</summary>
    public const int DefaultMaxToolSteps = 64;

    /// <summary>The largest <see cref="MaxToolSteps"/>.</summary>
    public const int HardMaxToolSteps = 256;

    /// <summary>The default of <see cref="MaxScriptLength"/>.</summary>
    public const int DefaultMaxScriptLength = 10_000;

    /// <summary>The largest <see cref="MaxScriptLength"/>.</summary>
    public const int HardMaxScriptLength = 40_000;

    /// <summary>The default of <see cref="MaxRuleScriptWritesPerRun"/>.</summary>
    public const int DefaultMaxRuleScriptWritesPerRun = 16;

    /// <summary>The largest <see cref="MaxRuleScriptWritesPerRun"/>.</summary>
    public const int HardMaxRuleScriptWritesPerRun = 64;

    /// <summary>The default of <see cref="MaxDryRunSubjects"/>.</summary>
    public const int DefaultMaxDryRunSubjects = 20;

    /// <summary>The largest <see cref="MaxDryRunSubjects"/>.</summary>
    public const int HardMaxDryRunSubjects = 100;

    /// <summary>The default of <see cref="MaxShadowRunsKept"/>.</summary>
    public const int DefaultMaxShadowRunsKept = 20;

    /// <summary>The largest <see cref="MaxShadowRunsKept"/>.</summary>
    public const int HardMaxShadowRunsKept = 200;

    /// <summary>The default of <see cref="MaxInputPayloadCharacters"/>.</summary>
    public const int DefaultMaxInputPayloadCharacters = 4_000;

    /// <summary>The largest <see cref="MaxInputPayloadCharacters"/>.</summary>
    public const int HardMaxInputPayloadCharacters = 32_000;

    /// <summary>The default of <see cref="MaxStoredJsonCharacters"/>.</summary>
    public const int DefaultMaxStoredJsonCharacters = 65_536;

    /// <summary>The largest <see cref="MaxStoredJsonCharacters"/>.</summary>
    public const int HardMaxStoredJsonCharacters = 262_144;

    /// <summary>The default of <see cref="MaxRunResultCharacters"/>.</summary>
    public const int DefaultMaxRunResultCharacters = 20_000;

    /// <summary>The largest <see cref="MaxRunResultCharacters"/>.</summary>
    public const int HardMaxRunResultCharacters = 100_000;

    /// <summary>
    /// The characters JSON may need for one character of a script: <c>\uXXXX</c>.
    /// </summary>
    internal const int EscapedCharacterLength = 6;

    /// <summary>
    /// The characters of the stored arguments of a script call around the script itself:
    /// <c>{"script":""}</c>.
    /// </summary>
    internal const int ScriptArgumentsOverhead = 13;

    /// <summary>
    /// The most steps one composition or one script call runs, refused ones included: the most tool calls
    /// a script may make (<c>NhAiScriptLimits.MaxToolCalls</c>), the steps of a composition and the steps of
    /// a rule script run. From <see cref="DefaultMaxToolSteps"/> (64) to <see cref="HardMaxToolSteps"/> (256).
    /// </summary>
    public int MaxToolSteps { get; set; } = DefaultMaxToolSteps;

    /// <summary>
    /// The longest script, in characters: a program of the script tool (<c>NhAiScriptLimits.MaxScriptLength</c>
    /// of an agent may go up to it) and a rule script version. From <see cref="DefaultMaxScriptLength"/>
    /// (10,000) to <see cref="HardMaxScriptLength"/> (40,000); a script must still fit
    /// <see cref="MaxStoredJsonCharacters"/> when every character is escaped, so the activity always shows
    /// the whole script: raise that one too, to at least six times this value and 13.
    /// </summary>
    public int MaxScriptLength { get; set; } = DefaultMaxScriptLength;

    /// <summary>
    /// The most writes one run of a rule script may make under any ceiling: the writes per run an agent's
    /// ceiling (<c>UseRuleScriptsAsData(...).MaxWritesPerRun</c>) may allow. From
    /// <see cref="DefaultMaxRuleScriptWritesPerRun"/> (16) to <see cref="HardMaxRuleScriptWritesPerRun"/> (64).
    /// </summary>
    public int MaxRuleScriptWritesPerRun { get; set; } = DefaultMaxRuleScriptWritesPerRun;

    /// <summary>
    /// The most subjects one dry run of a rule script runs on. From <see cref="DefaultMaxDryRunSubjects"/>
    /// (20) to <see cref="HardMaxDryRunSubjects"/> (100).
    /// </summary>
    public int MaxDryRunSubjects { get; set; } = DefaultMaxDryRunSubjects;

    /// <summary>
    /// The shadow runs of one rule script version the store keeps, the newest. From
    /// <see cref="DefaultMaxShadowRunsKept"/> (20) to <see cref="HardMaxShadowRunsKept"/> (200).
    /// </summary>
    public int MaxShadowRunsKept { get; set; } = DefaultMaxShadowRunsKept;

    /// <summary>
    /// The most characters of JSON a trigger stores with one event for rules, and of the payload of a
    /// hand-off. From <see cref="DefaultMaxInputPayloadCharacters"/> (4,000) to
    /// <see cref="HardMaxInputPayloadCharacters"/> (32,000).
    /// </summary>
    public int MaxInputPayloadCharacters { get; set; } = DefaultMaxInputPayloadCharacters;

    /// <summary>
    /// The most characters stored of the arguments and of the result of one tool call; a longer result is
    /// cut and arguments that do not fit are not stored. From <see cref="DefaultMaxStoredJsonCharacters"/>
    /// (65,536) to <see cref="HardMaxStoredJsonCharacters"/> (262,144).
    /// </summary>
    public int MaxStoredJsonCharacters { get; set; } = DefaultMaxStoredJsonCharacters;

    /// <summary>
    /// The most characters of the answer a run keeps as its result; a longer answer keeps its beginning
    /// and is marked truncated. From <see cref="DefaultMaxRunResultCharacters"/> (20,000) to
    /// <see cref="HardMaxRunResultCharacters"/> (100,000).
    /// </summary>
    public int MaxRunResultCharacters { get; set; } = DefaultMaxRunResultCharacters;

    /// <summary>
    /// The most characters of the stored arguments a script of <paramref name="scriptLength"/> characters
    /// needs when every character is escaped.
    /// </summary>
    internal static int StoredArgumentsFor(int scriptLength)
    {
        return (scriptLength * EscapedCharacterLength) + ScriptArgumentsOverhead;
    }

    /// <summary>
    /// A copy of these limits.
    /// </summary>
    internal NhAssistantLimitOptions Clone()
    {
        return (NhAssistantLimitOptions)MemberwiseClone();
    }

    /// <summary>
    /// Throws when a limit set in code is outside its range, so the host stops at startup.
    /// </summary>
    internal void Validate()
    {
        Require(nameof(MaxToolSteps), MaxToolSteps, DefaultMaxToolSteps, HardMaxToolSteps, "steps");
        Require(nameof(MaxScriptLength), MaxScriptLength, DefaultMaxScriptLength, HardMaxScriptLength, "characters");
        Require(nameof(MaxRuleScriptWritesPerRun), MaxRuleScriptWritesPerRun, DefaultMaxRuleScriptWritesPerRun, HardMaxRuleScriptWritesPerRun, "writes");
        Require(nameof(MaxDryRunSubjects), MaxDryRunSubjects, DefaultMaxDryRunSubjects, HardMaxDryRunSubjects, "subjects");
        Require(nameof(MaxShadowRunsKept), MaxShadowRunsKept, DefaultMaxShadowRunsKept, HardMaxShadowRunsKept, "shadow runs");
        Require(nameof(MaxInputPayloadCharacters), MaxInputPayloadCharacters, DefaultMaxInputPayloadCharacters, HardMaxInputPayloadCharacters, "characters");
        Require(nameof(MaxStoredJsonCharacters), MaxStoredJsonCharacters, DefaultMaxStoredJsonCharacters, HardMaxStoredJsonCharacters, "characters");
        Require(nameof(MaxRunResultCharacters), MaxRunResultCharacters, DefaultMaxRunResultCharacters, HardMaxRunResultCharacters, "characters");

        var needed = StoredArgumentsFor(MaxScriptLength);
        if (MaxStoredJsonCharacters < needed)
        {
            throw new InvalidOperationException(
                "ConfigureLimits: MaxStoredJsonCharacters must hold a script of MaxScriptLength characters when every character is escaped: "
                + "at least " + Format(needed) + " for a script of " + Format(MaxScriptLength) + " characters, but it is "
                + Format(MaxStoredJsonCharacters) + ". Raise MaxStoredJsonCharacters as well.");
        }
    }

    private static void Require(string name, int value, int minimum, int maximum, string unit)
    {
        if (value < minimum || value > maximum)
        {
            throw new InvalidOperationException(
                "ConfigureLimits: " + name + " is from " + Format(minimum) + " to " + Format(maximum) + " " + unit
                + " (today's value up to NhAssistantLimitOptions.HardMax" + name[3..] + "), but it is " + Format(value) + ".");
        }
    }

    private static string Format(int value)
    {
        return value.ToString("N0", CultureInfo.InvariantCulture);
    }
}

/// <summary>
/// The limits of agent work in effect (<see cref="NhAssistantLimitOptions"/>): the ceiling code set with
/// <c>ConfigureLimits</c>, and within it what the configuration chose.
/// </summary>
internal sealed record NhAssistantLimitValues(
    int MaxToolSteps,
    int MaxScriptLength,
    int MaxRuleScriptWritesPerRun,
    int MaxDryRunSubjects,
    int MaxShadowRunsKept,
    int MaxInputPayloadCharacters,
    int MaxStoredJsonCharacters,
    int MaxRunResultCharacters)
{
    /// <summary>
    /// Today's values, which hold without <c>ConfigureLimits</c>.
    /// </summary>
    public static NhAssistantLimitValues Defaults { get; } = new(
        NhAssistantLimitOptions.DefaultMaxToolSteps,
        NhAssistantLimitOptions.DefaultMaxScriptLength,
        NhAssistantLimitOptions.DefaultMaxRuleScriptWritesPerRun,
        NhAssistantLimitOptions.DefaultMaxDryRunSubjects,
        NhAssistantLimitOptions.DefaultMaxShadowRunsKept,
        NhAssistantLimitOptions.DefaultMaxInputPayloadCharacters,
        NhAssistantLimitOptions.DefaultMaxStoredJsonCharacters,
        NhAssistantLimitOptions.DefaultMaxRunResultCharacters);

    /// <summary>
    /// The limits in effect: each configured value from today's value up to the value of
    /// <paramref name="ceiling"/>, a value outside that range as its nearest bound, and a script that
    /// still fits the stored arguments when every character is escaped.
    /// </summary>
    public static NhAssistantLimitValues Resolve(NhAssistantLimitOptions ceiling, NhAssistantLimitOptions? configured)
    {
        ArgumentNullException.ThrowIfNull(ceiling);
        configured ??= ceiling;
        var storedJson = Within(configured.MaxStoredJsonCharacters, NhAssistantLimitOptions.DefaultMaxStoredJsonCharacters, ceiling.MaxStoredJsonCharacters);
        var scriptFits = (storedJson - NhAssistantLimitOptions.ScriptArgumentsOverhead) / NhAssistantLimitOptions.EscapedCharacterLength;
        var scriptLength = Math.Min(
            Within(configured.MaxScriptLength, NhAssistantLimitOptions.DefaultMaxScriptLength, ceiling.MaxScriptLength),
            Math.Max(scriptFits, NhAssistantLimitOptions.DefaultMaxScriptLength));
        return new NhAssistantLimitValues(
            Within(configured.MaxToolSteps, NhAssistantLimitOptions.DefaultMaxToolSteps, ceiling.MaxToolSteps),
            scriptLength,
            Within(configured.MaxRuleScriptWritesPerRun, NhAssistantLimitOptions.DefaultMaxRuleScriptWritesPerRun, ceiling.MaxRuleScriptWritesPerRun),
            Within(configured.MaxDryRunSubjects, NhAssistantLimitOptions.DefaultMaxDryRunSubjects, ceiling.MaxDryRunSubjects),
            Within(configured.MaxShadowRunsKept, NhAssistantLimitOptions.DefaultMaxShadowRunsKept, ceiling.MaxShadowRunsKept),
            Within(configured.MaxInputPayloadCharacters, NhAssistantLimitOptions.DefaultMaxInputPayloadCharacters, ceiling.MaxInputPayloadCharacters),
            storedJson,
            Within(configured.MaxRunResultCharacters, NhAssistantLimitOptions.DefaultMaxRunResultCharacters, ceiling.MaxRunResultCharacters));
    }

    /// <summary>
    /// <paramref name="value"/> within <paramref name="minimum"/> and <paramref name="maximum"/>; a ceiling
    /// below the minimum, which <c>ConfigureLimits</c> refuses, counts as the minimum.
    /// </summary>
    private static int Within(int value, int minimum, int maximum)
    {
        return Math.Clamp(value, minimum, Math.Max(minimum, maximum));
    }
}

/// <summary>
/// Reads the limits of agent work in effect (<see cref="NhAssistantLimitValues"/>) for every piece of work
/// they bound: the ceiling of <c>ConfigureLimits</c> and the configuration within it, so a reloaded
/// configuration applies to the next one.
/// </summary>
internal sealed class NhAssistantLimitResolver(
    NhAssistantRegistrationState registration,
    IOptionsMonitor<NhAssistantOptions>? options = null)
{
    /// <summary>The limits in effect now.</summary>
    public NhAssistantLimitValues Current => NhAssistantLimitValues.Resolve(registration.LimitOptions, options?.CurrentValue.Limits);

    /// <summary>
    /// The limits in effect through <paramref name="services"/>, or today's values where the assistant is
    /// not registered.
    /// </summary>
    public static NhAssistantLimitValues CurrentOf(IServiceProvider? services)
    {
        return services?.GetService(typeof(NhAssistantLimitResolver)) is NhAssistantLimitResolver resolver
            ? resolver.Current
            : NhAssistantLimitValues.Defaults;
    }
}

/// <summary>
/// A package's own check, when the host starts, that the limits it was given in code fit the limits of
/// agent work that <c>ConfigureLimits</c> set (AO-6), such as the script limits of the scripting package.
/// </summary>
internal interface INhAssistantLimitCheck
{
    /// <summary>
    /// Throws <see cref="InvalidOperationException"/> with a message that names the limit when one is more
    /// than <paramref name="ceiling"/> allows.
    /// </summary>
    void Check(NhAssistantLimitOptions ceiling);
}

/// <summary>
/// The startup checks of the limits of agent work (AO-6): what code declared elsewhere must fit the ceiling
/// of <c>ConfigureLimits</c>, so the host stops at startup instead of cutting a composition or a rule script
/// ceiling short at runtime. What configuration chose that does not take effect as it reads only warns
/// (AO-14): configuration may differ per installation, and the value in effect is safe.
/// </summary>
internal static class NhAssistantLimitChecks
{
    public static void Validate(NhAssistantRegistrationState state, IEnumerable<INhAssistantLimitCheck> checks)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(checks);
        var ceiling = state.LimitOptions;
        ceiling.Validate();
        foreach (var composition in state.Compositions)
        {
            if (composition.Steps.Count > ceiling.MaxToolSteps)
            {
                throw new InvalidOperationException(
                    $"Composition '{composition.Id}' has {composition.Steps.Count} steps, more than the {ceiling.MaxToolSteps} steps of one call "
                    + "the limits allow. Raise them with ConfigureLimits(limits => limits.MaxToolSteps = ...), or split the composition.");
            }
        }

        if (state.RuleScriptsAsData is { } ruleScripts)
        {
            var ceilings = ruleScripts.Agents
                .Select(agent => (Owner: "agent '" + agent.Key + "'", Ceiling: agent.Value))
                .Concat(ruleScripts.AgentsCreatedInAdministration is { } created
                    ? [("agents created in the administration", created)]
                    : []);
            foreach (var (owner, agentCeiling) in ceilings)
            {
                if (agentCeiling.MaxWritesPerRun > ceiling.MaxRuleScriptWritesPerRun)
                {
                    throw new InvalidOperationException(
                        $"The rule scripts of {owner} may make {agentCeiling.MaxWritesPerRun} writes per run, more than the "
                        + $"{ceiling.MaxRuleScriptWritesPerRun} the limits allow. Raise them with "
                        + "ConfigureLimits(limits => limits.MaxRuleScriptWritesPerRun = ...), or lower MaxWritesPerRun.");
                }
            }
        }

        foreach (var check in checks)
        {
            check.Check(ceiling);
        }
    }

    /// <summary>
    /// The configured limits (<c>NewHeap:AI:Assistant:Limits</c>) that do not take effect as they read
    /// (AO-14), in the order of <see cref="NhAssistantLimitOptions"/>: a value below today's value counts as
    /// today's value, a value above the ceiling of code as the ceiling, and a script length the stored
    /// arguments cannot hold when every character is escaped as the length they hold. A value configuration
    /// does not name holds the ceiling and never differs.
    /// </summary>
    public static IReadOnlyList<NhAssistantLimitWarning> ConfigurationWarningsOf(
        NhAssistantLimitOptions ceiling,
        NhAssistantLimitOptions configured)
    {
        ArgumentNullException.ThrowIfNull(ceiling);
        ArgumentNullException.ThrowIfNull(configured);
        var inEffect = NhAssistantLimitValues.Resolve(ceiling, configured);
        var warnings = new List<NhAssistantLimitWarning>();
        Compare(warnings, nameof(NhAssistantLimitOptions.MaxToolSteps), configured.MaxToolSteps, NhAssistantLimitOptions.DefaultMaxToolSteps, ceiling.MaxToolSteps, inEffect.MaxToolSteps);
        Compare(warnings, nameof(NhAssistantLimitOptions.MaxScriptLength), configured.MaxScriptLength, NhAssistantLimitOptions.DefaultMaxScriptLength, ceiling.MaxScriptLength, inEffect.MaxScriptLength, inEffect.MaxStoredJsonCharacters);
        Compare(warnings, nameof(NhAssistantLimitOptions.MaxRuleScriptWritesPerRun), configured.MaxRuleScriptWritesPerRun, NhAssistantLimitOptions.DefaultMaxRuleScriptWritesPerRun, ceiling.MaxRuleScriptWritesPerRun, inEffect.MaxRuleScriptWritesPerRun);
        Compare(warnings, nameof(NhAssistantLimitOptions.MaxDryRunSubjects), configured.MaxDryRunSubjects, NhAssistantLimitOptions.DefaultMaxDryRunSubjects, ceiling.MaxDryRunSubjects, inEffect.MaxDryRunSubjects);
        Compare(warnings, nameof(NhAssistantLimitOptions.MaxShadowRunsKept), configured.MaxShadowRunsKept, NhAssistantLimitOptions.DefaultMaxShadowRunsKept, ceiling.MaxShadowRunsKept, inEffect.MaxShadowRunsKept);
        Compare(warnings, nameof(NhAssistantLimitOptions.MaxInputPayloadCharacters), configured.MaxInputPayloadCharacters, NhAssistantLimitOptions.DefaultMaxInputPayloadCharacters, ceiling.MaxInputPayloadCharacters, inEffect.MaxInputPayloadCharacters);
        Compare(warnings, nameof(NhAssistantLimitOptions.MaxStoredJsonCharacters), configured.MaxStoredJsonCharacters, NhAssistantLimitOptions.DefaultMaxStoredJsonCharacters, ceiling.MaxStoredJsonCharacters, inEffect.MaxStoredJsonCharacters);
        Compare(warnings, nameof(NhAssistantLimitOptions.MaxRunResultCharacters), configured.MaxRunResultCharacters, NhAssistantLimitOptions.DefaultMaxRunResultCharacters, ceiling.MaxRunResultCharacters, inEffect.MaxRunResultCharacters);
        return warnings;
    }

    /// <summary>
    /// Logs a warning, once when the host starts, for every configured limit that does not take effect as
    /// it reads (<see cref="ConfigurationWarningsOf"/>): the key, the configured value and the value in
    /// effect, and what to do instead. The host goes on: the value in effect is safe, it is only not what
    /// the operator asked for. A reloaded configuration is not checked again; the run catalog shows the
    /// limits in effect next to their floor.
    /// </summary>
    public static void LogConfigurationWarnings(
        NhAssistantLimitOptions ceiling,
        NhAssistantLimitOptions? configured,
        ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(ceiling);
        ArgumentNullException.ThrowIfNull(logger);
        if (configured is null)
        {
            return;
        }

        foreach (var warning in ConfigurationWarningsOf(ceiling, configured))
        {
            switch (warning.Reason)
            {
                case NhAssistantLimitWarningReasons.BelowFloor:
                    logger.LogWarning(
                        "NewHeap:AI:Assistant:Limits:{Key} is {Configured}, below today's value {Floor}, the lowest this limit may be because running and stored work was validated against it: {InEffect} is in effect. "
                        + "A small installation lowers its load with the agents' script limits, budgets, schedules and the daily maximum of running without approval instead.",
                        warning.Key,
                        warning.Configured,
                        warning.Bound,
                        warning.InEffect);
                    break;
                case NhAssistantLimitWarningReasons.AboveCeiling:
                    logger.LogWarning(
                        "NewHeap:AI:Assistant:Limits:{Key} is {Configured}, above the {Ceiling} the application's code allows: {InEffect} is in effect. "
                        + "Configuration chooses only within the ceiling of code; raise it there first with ConfigureLimits.",
                        warning.Key,
                        warning.Configured,
                        warning.Bound,
                        warning.InEffect);
                    break;
                default:
                    logger.LogWarning(
                        "NewHeap:AI:Assistant:Limits:{Key} is {Configured}, but MaxStoredJsonCharacters of {StoredJsonCharacters} holds a script of at most {InEffect} characters when every character is escaped, so that is in effect. "
                        + "Raise MaxStoredJsonCharacters to at least six times the script length and 13.",
                        warning.Key,
                        warning.Configured,
                        warning.Bound,
                        warning.InEffect);
                    break;
            }
        }
    }

    /// <param name="cutBy">The limit in effect that may cut a value within its range: the stored arguments
    /// (<see cref="NhAssistantLimitOptions.MaxStoredJsonCharacters"/>) for the script length, 0 for the
    /// others.</param>
    private static void Compare(
        List<NhAssistantLimitWarning> warnings,
        string key,
        int configured,
        int floor,
        int ceiling,
        int inEffect,
        int cutBy = 0)
    {
        if (configured < floor)
        {
            warnings.Add(new NhAssistantLimitWarning(key, configured, inEffect, NhAssistantLimitWarningReasons.BelowFloor, floor));
            return;
        }

        var top = Math.Max(floor, ceiling);
        if (configured > top)
        {
            warnings.Add(new NhAssistantLimitWarning(key, configured, inEffect, NhAssistantLimitWarningReasons.AboveCeiling, top));
            return;
        }

        if (configured != inEffect)
        {
            // Only a script length is cut by another limit: the stored arguments that must hold it.
            warnings.Add(new NhAssistantLimitWarning(key, configured, inEffect, NhAssistantLimitWarningReasons.StoredArgumentsTooSmall, cutBy));
        }
    }
}

/// <summary>
/// A configured limit of agent work that does not take effect as it reads (AO-14).
/// </summary>
/// <param name="Key">The limit's key under <c>NewHeap:AI:Assistant:Limits</c>, such as <c>MaxShadowRunsKept</c>.</param>
/// <param name="Configured">The value the configuration holds.</param>
/// <param name="InEffect">The value in effect.</param>
/// <param name="Reason">One of <see cref="NhAssistantLimitWarningReasons"/>.</param>
/// <param name="Bound">The bound that decided: the floor, the ceiling of code, or the stored arguments in
/// effect (<see cref="NhAssistantLimitOptions.MaxStoredJsonCharacters"/>) that cut a script length.</param>
internal sealed record NhAssistantLimitWarning(string Key, int Configured, int InEffect, string Reason, int Bound);

/// <summary>
/// Why a configured limit of agent work does not take effect as it reads.
/// </summary>
internal static class NhAssistantLimitWarningReasons
{
    /// <summary>Below today's value, the floor: today's value is in effect.</summary>
    public const string BelowFloor = "below-floor";

    /// <summary>Above the ceiling <c>ConfigureLimits</c> set, today's value without it: the ceiling is in effect.</summary>
    public const string AboveCeiling = "above-ceiling";

    /// <summary>A script length the stored arguments cannot hold when every character is escaped.</summary>
    public const string StoredArgumentsTooSmall = "stored-arguments-too-small";
}
