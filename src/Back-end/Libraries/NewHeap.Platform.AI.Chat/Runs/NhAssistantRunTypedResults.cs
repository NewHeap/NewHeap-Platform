using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace NewHeap.Platform.AI.Chat.Runs;

/// <summary>
/// The typed result of a run in a skill with a result schema (AO-11): found in what the run ended with and
/// checked against the skill's schema. A code rule gives it with <see cref="NhAssistantRuleResult.WithResult"/>,
/// a rule script with <c>done(summary, result)</c>, and a model as the JSON object its final answer ends
/// with, which <see cref="InstructionOf"/> asks for. A skill without a schema keeps no result.
/// </summary>
internal static partial class NhAssistantRunTypedResults
{
    /// <summary>
    /// The longest message of a result that does not fit, as the logs and a dry run record show it.
    /// </summary>
    private const int MaxMessageLength = 300;

    /// <summary>
    /// A result in code is read strictly as its type: no property the type lacks, every required
    /// constructor parameter, and no <see langword="null"/> where the type allows none.
    /// </summary>
    private static readonly JsonSerializerOptions StrictOptions = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true
    };

    /// <summary>
    /// The instruction a model in a skill with a result schema reads last, so its final answer ends with
    /// the result; <see langword="null"/> for a skill without one.
    /// </summary>
    public static string? InstructionOf(NhAssistantSkillOptions? skill)
    {
        if (skill?.ResultSchema is not { } schema)
        {
            return null;
        }

        return "This run ends with a typed result that the application continues on. End your final answer "
            + "with the result as one JSON object in a fenced ```json block, after anything you write for "
            + "people. The object fits this JSON Schema exactly, with no other properties:\n```json\n"
            + schema
            + "\n```";
    }

    /// <summary>
    /// The JSON object a model's final answer ends with: the last fenced code block that holds a JSON
    /// object, or the whole answer when it is one JSON object; <see langword="null"/> when it has none.
    /// </summary>
    public static string? FromAnswer(string? answer)
    {
        if (string.IsNullOrWhiteSpace(answer))
        {
            return null;
        }

        var blocks = FencedBlock().Matches(answer);
        for (var index = blocks.Count - 1; index >= 0; index--)
        {
            if (ObjectOf(blocks[index].Groups["body"].Value) is { } fenced)
            {
                return fenced;
            }
        }

        return ObjectOf(answer);
    }

    /// <summary>
    /// What becomes of <paramref name="candidateJson"/> as the result of a run that ended in
    /// <paramref name="skill"/>: kept when the skill declares a result schema and it fits, refused with
    /// <see cref="NhAssistantErrorCodes.RunResultMissing"/> or <see cref="NhAssistantErrorCodes.RunResultInvalid"/>,
    /// and ignored for a skill without a schema.
    /// </summary>
    /// <param name="maxCharacters">The run result characters of the limits in effect, which bound the result too.</param>
    public static NhAssistantTypedResultCheck Check(NhAssistantSkillOptions? skill, string? candidateJson, int maxCharacters)
    {
        if (skill is null || !skill.HasResultSchema)
        {
            return NhAssistantTypedResultCheck.None;
        }
        if (candidateJson is null)
        {
            return NhAssistantTypedResultCheck.Refused(
                NhAssistantErrorCodes.RunResultMissing,
                "The run ended without the result the schema of skill '" + skill.Id + "' asks for.");
        }

        var json = candidateJson.Trim();
        if (json.Length > maxCharacters)
        {
            return NhAssistantTypedResultCheck.Refused(
                NhAssistantErrorCodes.RunResultInvalid,
                "The result is longer than " + maxCharacters.ToString(CultureInfo.InvariantCulture) + " characters.");
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return NhAssistantTypedResultCheck.Refused(NhAssistantErrorCodes.RunResultInvalid, "The result is no JSON object.");
            }
            if (skill.ResultType is { } type)
            {
                return JsonSerializer.Deserialize(json, type, StrictOptions) is null
                    ? NhAssistantTypedResultCheck.Refused(NhAssistantErrorCodes.RunResultInvalid, "The result does not fit its type.")
                    : NhAssistantTypedResultCheck.Kept(json);
            }

            return skill.ResultSchemaDefinition!.Validate(document.RootElement) is { } problem
                ? NhAssistantTypedResultCheck.Refused(NhAssistantErrorCodes.RunResultInvalid, "The result does not fit its schema: " + problem)
                : NhAssistantTypedResultCheck.Kept(json);
        }
        catch (JsonException exception)
        {
            return NhAssistantTypedResultCheck.Refused(
                NhAssistantErrorCodes.RunResultInvalid,
                "The result does not fit its type: " + Shorten(exception.Message));
        }
    }

    private static string? ObjectOf(string text)
    {
        var trimmed = text.Trim();
        if (trimmed.Length < 2 || trimmed[0] != '{')
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(trimmed);
            return document.RootElement.ValueKind == JsonValueKind.Object ? trimmed : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Shorten(string text)
    {
        return text.Length <= MaxMessageLength ? text : text[..(MaxMessageLength - 1)] + "…";
    }

    [GeneratedRegex("```[ \\t]*(?:json)?[ \\t]*\\r?\\n(?<body>.*?)\\r?\\n[ \\t]*```", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex FencedBlock();
}

/// <summary>
/// What became of the result a run ended with (AO-11).
/// </summary>
/// <param name="Json">The result to keep with the run; <see langword="null"/> when there is none to keep.</param>
/// <param name="Code">Why the result fails the run: <see cref="NhAssistantErrorCodes.RunResultMissing"/> or
/// <see cref="NhAssistantErrorCodes.RunResultInvalid"/>; <see langword="null"/> when it does not.</param>
/// <param name="Message">Why, in English, naming the place that does not fit; never the result's values.</param>
internal sealed record NhAssistantTypedResultCheck(string? Json, string? Code, string? Message)
{
    /// <summary>The skill declares no result schema: the run keeps no result and ends as before.</summary>
    public static NhAssistantTypedResultCheck None { get; } = new(null, null, null);

    public static NhAssistantTypedResultCheck Kept(string json)
    {
        return new NhAssistantTypedResultCheck(json, null, null);
    }

    public static NhAssistantTypedResultCheck Refused(string code, string message)
    {
        return new NhAssistantTypedResultCheck(null, code, message);
    }
}

/// <summary>
/// Which ends of runs the application's run-ended handlers want (AO-11, <c>AddRunEndedHandler</c>): such an end
/// is marked for its signal in the same update that ends it. A handler registered without a filter wants every
/// run; otherwise a run is wanted when one handler's filter matches its agent and what started it.
/// </summary>
internal sealed class NhAssistantRunEndSignalSwitch
{
    private readonly List<NhAssistantRunEndSignalFilter> _filters = [];

    public bool Enabled { get; init; } = true;

    /// <summary>Whether a handler wants every run, so no end needs its agent or trigger kind read.</summary>
    public bool AllRuns { get; private set; }

    /// <summary>Adds what one handler wants; <see langword="null"/> wants every run.</summary>
    public void Add(NhAssistantRunEndSignalFilter? filter)
    {
        if (filter is null || filter.IsEmpty)
        {
            AllRuns = true;
            return;
        }

        _filters.Add(filter);
    }

    /// <summary>Whether a handler wants the end of a run of <paramref name="agentId"/> that <paramref name="triggerKind"/> started.</summary>
    public bool Wants(string agentId, string? triggerKind)
    {
        return AllRuns || _filters.Any(filter => filter.Matches(agentId, triggerKind));
    }
}

/// <summary>
/// The runs one run-ended handler wants (AO-11): of the agents it names, or of any agent without, and started by
/// the trigger kinds it names (<see cref="NhAssistantTriggerKinds"/>), or by anything without.
/// </summary>
internal sealed record NhAssistantRunEndSignalFilter(IReadOnlySet<string> AgentIds, IReadOnlySet<string> TriggerKinds)
{
    public bool IsEmpty => AgentIds.Count == 0 && TriggerKinds.Count == 0;

    public bool Matches(string agentId, string? triggerKind)
    {
        return (AgentIds.Count == 0 || AgentIds.Contains(agentId))
               && (TriggerKinds.Count == 0 || (triggerKind is not null && TriggerKinds.Contains(triggerKind)));
    }
}
