using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace NewHeap.Platform.AI.Chat.Runs;

/// <summary>
/// The typed result of a run in a skill with a result schema (AO-11): found in what the run ended with and
/// checked against the skill's schema. A code rule gives it with <see cref="NhAssistantRuleResult.WithResult"/>,
/// a rule script with <c>done(summary, result)</c>, and a model with the platform tool <c>submit_result</c>
/// (AO-16), which <see cref="InstructionOf"/> asks for and which checks it at once, so the model can correct
/// it in the same turn. A model that does not call the tool may still end its final answer with the result
/// as a JSON object (<see cref="FromAnswer"/>). A skill without a schema keeps no result.
/// </summary>
internal static partial class NhAssistantRunTypedResults
{
    /// <summary>
    /// How often a model may call <c>submit_result</c> in one turn (AO-16): the call that fits ends the turn,
    /// and the last one that does not fit ends it too, so a model cannot spend the turn on corrections.
    /// </summary>
    public const int MaxSubmissionsPerTurn = 3;

    /// <summary>
    /// The longest problem a run keeps (<see cref="NhAssistantTypedResultCheck.Problem"/>): as wide as its column.
    /// </summary>
    public const int MaxProblemLength = 512;

    /// <summary>
    /// The root of every place a problem names: the result itself, as the schema checks name it.
    /// </summary>
    private const string Root = NhAssistantMemorySchema.ResultName;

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
    /// The instruction a model in a skill with a result schema reads last (AO-16): it gives the result with
    /// <c>submit_result</c>, whose parameters are the schema; <see langword="null"/> for a skill without one.
    /// </summary>
    public static string? InstructionOf(NhAssistantSkillOptions? skill)
    {
        if (skill is not { HasResultSchema: true })
        {
            return null;
        }

        return "This run ends with a typed result that the application continues on. When the work of skill '"
            + skill.Id
            + "' is done, write what people should read first, then call " + NhAssistantMemoryFunction.SubmitResultName
            + " with the result as its arguments, exactly as its parameters describe it. It checks the result: "
            + "when the result does not fit, it names the place and what fits there, so correct the result and call "
            + "it again. A result that fits ends this turn.";
    }

    /// <summary>
    /// The last instruction of the closing call after a tool limit in a turn that still owes its typed result
    /// (AO-16): <c>submit_result</c> is the one tool the call offers, so the result is not lost to the limit.
    /// </summary>
    public static string ClosingInstructionOf(NhAssistantSkillOptions skill)
    {
        ArgumentNullException.ThrowIfNull(skill);
        return "The tool limit for this turn has been reached, so no other tool can be called. Call "
            + NhAssistantMemoryFunction.SubmitResultName
            + " now with the typed result of skill '" + skill.Id + "' from the work so far, exactly as its parameters "
            + "describe it. It is the only tool left.";
    }

    /// <summary>
    /// The instruction a model reads when <c>use_skill</c> moved it from a skill with a result schema to one
    /// without (AO-16): the earlier request for a result no longer applies.
    /// </summary>
    public static string NoResultInstructionOf(NhAssistantSkillOptions skill)
    {
        ArgumentNullException.ThrowIfNull(skill);
        return "Skill '" + skill.Id + "' ends without a typed result: the earlier request for one no longer applies.";
    }

    /// <summary>
    /// The result a model gave as the arguments of <c>submit_result</c>: the arguments as one JSON object, in
    /// the order the model wrote them.
    /// </summary>
    public static string FromArguments(IEnumerable<KeyValuePair<string, object?>> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        var buffer = new System.Buffers.ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            foreach (var (name, value) in arguments)
            {
                writer.WritePropertyName(name);
                if (value is JsonElement element)
                {
                    element.WriteTo(writer);
                }
                else
                {
                    JsonSerializer.Serialize(writer, value, value?.GetType() ?? typeof(object), JsonSerializerOptions.Web);
                }
            }

            writer.WriteEndObject();
        }

        return System.Text.Encoding.UTF8.GetString(buffer.WrittenSpan);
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
                "The run ended without the result the schema of skill '" + skill.Id + "' asks for.",
                Root + ": missing.");
        }

        var json = candidateJson.Trim();
        if (json.Length > maxCharacters)
        {
            var longer = Root + ": longer than " + maxCharacters.ToString(CultureInfo.InvariantCulture) + " characters.";
            return NhAssistantTypedResultCheck.Refused(NhAssistantErrorCodes.RunResultInvalid, "The result is " + longer[(Root.Length + 2)..], longer);
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            // The parser's message quotes what it could not read, so only the place is kept.
            return NhAssistantTypedResultCheck.Refused(NhAssistantErrorCodes.RunResultInvalid, "The result is no JSON.", Root + ": not JSON.");
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return NhAssistantTypedResultCheck.Refused(
                    NhAssistantErrorCodes.RunResultInvalid,
                    "The result is no JSON object.",
                    Root + ": expected object, got " + KindOf(document.RootElement) + ".");
            }
            if (skill.ResultType is { } type)
            {
                return CheckType(skill, type, json, document.RootElement);
            }

            return skill.ResultSchemaDefinition!.Validate(document.RootElement) is { } problem
                ? NhAssistantTypedResultCheck.Refused(NhAssistantErrorCodes.RunResultInvalid, "The result does not fit its schema: " + problem, problem)
                : NhAssistantTypedResultCheck.Kept(json);
        }
    }

    /// <summary>
    /// The place where <paramref name="problem"/> says a result does not fit: the part before its first
    /// <c>": "</c> outside a quoted property name, such as <c>result.days</c> or <c>result["unit price"]</c>.
    /// </summary>
    public static string PlaceOf(string problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        var quoted = false;
        for (var index = 0; index < problem.Length - 1; index++)
        {
            var character = problem[index];
            if (quoted)
            {
                if (character == '\\')
                {
                    index++;
                }
                else if (character == '"')
                {
                    quoted = false;
                }

                continue;
            }
            if (character == '"')
            {
                quoted = true;
            }
            else if (character == ':' && problem[index + 1] == ' ')
            {
                return problem[..index];
            }
        }

        return Root;
    }

    /// <summary>
    /// A result in code is read strictly as its type, which alone decides whether it fits, as before AO-16. When
    /// it does not, the type's generated schema names the place and what fits there where it reads as the
    /// subset the platform enforces; otherwise the reader's path names the place. The reader's message is never
    /// kept: it may quote the result.
    /// </summary>
    private static NhAssistantTypedResultCheck CheckType(NhAssistantSkillOptions skill, Type type, string json, JsonElement root)
    {
        try
        {
            if (JsonSerializer.Deserialize(json, type, StrictOptions) is not null)
            {
                return NhAssistantTypedResultCheck.Kept(json);
            }

            return Misfit(skill, root, Root, "does not fit the result type.");
        }
        catch (JsonException exception)
        {
            return Misfit(skill, root, PlaceOfPath(exception.Path), WhatOf(exception));
        }
    }

    /// <summary>
    /// The problem of a result the type refused at <paramref name="place"/>: the schema's, when it names that
    /// place or one within it, since the reader accepts some values the schema does not (a number as text); at
    /// the root only a missing property, the one thing the reader refuses there. Otherwise
    /// <paramref name="what"/> at the place.
    /// </summary>
    private static NhAssistantTypedResultCheck Misfit(NhAssistantSkillOptions skill, JsonElement root, string place, string what)
    {
        var problem = place + ": " + what;
        if (skill.ResultTypeSchema?.Validate(root) is { } described
            && IsWithin(PlaceOf(described), place)
            && (place != Root || described.EndsWith(": required.", StringComparison.Ordinal)))
        {
            problem = described;
        }

        return NhAssistantTypedResultCheck.Refused(NhAssistantErrorCodes.RunResultInvalid, "The result does not fit its type: " + problem, problem);
    }

    private static bool IsWithin(string place, string outer)
    {
        return place.StartsWith(outer, StringComparison.Ordinal)
            && (place.Length == outer.Length || place[outer.Length] is '.' or '[');
    }

    /// <summary>
    /// The place of a path the JSON reader names, such as <c>$.items[1].quantity</c>, from the result's root.
    /// </summary>
    private static string PlaceOfPath(string? path)
    {
        if (string.IsNullOrEmpty(path) || path[0] != '$')
        {
            return Root;
        }

        return Shorten(Root + path[1..], MaxProblemLength / 2);
    }

    /// <summary>
    /// What the type refused, in words that quote nothing of the result.
    /// </summary>
    private static string WhatOf(JsonException exception)
    {
        var message = exception.Message;
        if (message.Contains("could not be mapped to any .NET member", StringComparison.Ordinal))
        {
            return "not a property of the result type.";
        }
        if (message.Contains("missing required properties", StringComparison.Ordinal))
        {
            return "a required property is missing.";
        }
        if (message.Contains("null value", StringComparison.Ordinal))
        {
            return "may not be null.";
        }

        return "does not fit the result type.";
    }

    private static string KindOf(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.Array => "array",
            JsonValueKind.String => "string",
            JsonValueKind.Number => "number",
            JsonValueKind.True or JsonValueKind.False => "boolean",
            _ => "null"
        };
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

    private static string Shorten(string text, int maximum)
    {
        return text.Length <= maximum ? text : text[..(maximum - 1)] + "…";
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

    /// <summary>
    /// Where and how the result does not fit (AO-16), the place first, such as
    /// <c>result.days: expected integer, got string.</c>; content-free, at most
    /// <see cref="NhAssistantRunTypedResults.MaxProblemLength"/> characters. The run keeps it, and
    /// <c>submit_result</c> returns it to the model. <see langword="null"/> when the result fits.
    /// </summary>
    public string? Problem { get; init; }

    /// <summary>The place of <see cref="Problem"/>, such as <c>result.days</c>.</summary>
    public string? Place => Problem is null ? null : NhAssistantRunTypedResults.PlaceOf(Problem);

    public static NhAssistantTypedResultCheck Kept(string json)
    {
        return new NhAssistantTypedResultCheck(json, null, null);
    }

    public static NhAssistantTypedResultCheck Refused(string code, string message, string problem)
    {
        return new NhAssistantTypedResultCheck(null, code, message)
        {
            Problem = problem.Length <= NhAssistantRunTypedResults.MaxProblemLength
                ? problem
                : problem[..(NhAssistantRunTypedResults.MaxProblemLength - 1)] + "…"
        };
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
