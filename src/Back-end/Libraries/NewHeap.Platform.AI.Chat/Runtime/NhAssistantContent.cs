using System.Text.Json;
using System.Text.Json.Serialization;

namespace NewHeap.Platform.AI.Chat.Runtime;

/// <summary>
/// One stored message part. Tool-call and approval parts reference their authoritative rows.
/// </summary>
internal sealed record NhAssistantStoredPart(
    string Type,
    string? Text = null,
    Guid? InvocationId = null,
    Guid? ApprovalId = null,
    string? ServerId = null,
    string? DisplayName = null,
    string? Reason = null,
    NhAssistantStoredFile? File = null,
    string? Title = null,
    string? LinkUrl = null,
    string? LinkLabel = null,
    string? Sender = null,
    bool? Trusted = null,
    IReadOnlyList<string>? Choices = null,
    string? AddresseeActorId = null,
    DateTimeOffset? ExpiresAt = null,
    string? SkillId = null,
    int? SkillVersion = null,
    NhAssistantToolResultPresentation? ResultPresentation = null,
    IReadOnlyDictionary<string, NhAssistantToolResultPresentation>? ResultPresentations = null,
    Guid? ElicitationId = null,
    string? Mode = null,
    IReadOnlyList<NhAssistantElicitationField>? Fields = null,
    string? Status = null,
    DateTimeOffset? ClosedAt = null,
    IReadOnlyList<NhAssistantPlanStep>? Steps = null,
    Guid? RunId = null,
    DateTimeOffset? UpdatedAt = null)
{
    public const string TextType = "text";

    /// <summary>
    /// A request for input of an MCP server whose tool the turn ran: <see cref="ElicitationId"/> names
    /// it and <see cref="InvocationId"/> the call that waited for it; <see cref="ServerId"/> and
    /// <see cref="DisplayName"/> the server that asked, <see cref="Mode"/> <c>form</c> or <c>url</c>,
    /// <see cref="Text"/> the server's message, <see cref="Fields"/> what a form asked for,
    /// <see cref="LinkUrl"/> the page of a <c>url</c> request, <see cref="AddresseeActorId"/> the person
    /// who answers, <see cref="ExpiresAt"/> the end of its wait, <see cref="Status"/> how it closed
    /// (<see cref="NhAssistantElicitationStatuses"/>) and <see cref="ClosedAt"/> when. Never the answer.
    /// </summary>
    public const string ElicitationType = "elicitation";

    /// <summary>
    /// The plan the agent keeps with <c>update_plan</c> (<c>run.KeepPlan()</c>), as it stood after the
    /// turn's last update in this message: its <see cref="Steps"/>, when it was last changed
    /// (<see cref="UpdatedAt"/>) and, in a headless run, the <see cref="RunId"/> whose plan it is. A
    /// message holds at most one; each update replaces it. It is the agent's own statement, never
    /// replayed to a later turn.
    /// </summary>
    public const string PlanType = "plan";

    /// <summary>
    /// A question the agent asked with <c>ask_question</c> (LS21): <see cref="InvocationId"/> names its
    /// call, which says whether it waits, was answered and with which choice; <see cref="Text"/> is the
    /// question, <see cref="Choices"/> its choices, <see cref="AddresseeActorId"/> the person who
    /// answers it and <see cref="ExpiresAt"/> the end of its wait on the application's clock.
    /// </summary>
    public const string QuestionType = "question";

    /// <summary>
    /// The skill a person's chat turn worked in from here on (LS20): <see cref="SkillId"/>, its
    /// <see cref="SkillVersion"/> for a skill defined as data and who chose it in <see cref="Reason"/>
    /// (<see cref="NhAssistantSkillChoosers"/>).
    /// </summary>
    public const string SkillType = "skill";

    /// <summary>
    /// What the application said about a message it posted, besides its text: the
    /// <see cref="Title"/>, the link (<see cref="LinkUrl"/>, <see cref="LinkLabel"/>) and the name of
    /// the <see cref="Sender"/>, each optional, and <see cref="Trusted"/> <see langword="true"/> for a
    /// message the model follows as the application's instruction (absent for any other).
    /// </summary>
    public const string ApplicationType = "application";
    public const string ToolCallType = "tool-call";

    /// <summary>
    /// The trusted card of what a call returned (<see cref="INhAssistantToolResultPresenter"/>):
    /// <see cref="InvocationId"/> names the call, whose part may be in an earlier message, such as the
    /// one a turn paused in for an approval; <see cref="ResultPresentation"/> is the card in the culture
    /// of the turn and <see cref="ResultPresentations"/> the card by culture name when the application
    /// supports more UI cultures. The conversation shows it on the call, never as a part of its own.
    /// </summary>
    public const string ToolResultType = "tool-result";
    public const string ApprovalType = "approval";

    /// <summary>
    /// A server the person has to connect before the agent can use it: <see cref="ServerId"/>, its
    /// <see cref="DisplayName"/> and the <see cref="Reason"/> (<see cref="NhAssistantMcpConnectionReasons"/>).
    /// </summary>
    public const string ConnectionRequiredType = "connection-required";

    /// <summary>
    /// A file of the message: an attachment of a person's message, or in an agent's message a file a
    /// tool returned (<see cref="InvocationId"/> names the call). <see cref="File"/> is its reference,
    /// never its content; a later turn opens the file again through the application's file source.
    /// </summary>
    public const string FileType = "file";

    /// <summary>
    /// A client tool call that waits for, or waited for, the browser of the person whose turn called it:
    /// <see cref="InvocationId"/> names the call, which says whether it waits and how it ended,
    /// <see cref="AddresseeActorId"/> the person whose browser runs it and <see cref="ExpiresAt"/> the end
    /// of its wait on the application's clock.
    /// </summary>
    public const string ClientToolType = "client-tool";
}

/// <summary>
/// One step of an agent's plan: plain text of at most <see cref="NhAssistantPlanLimits.MaxStepLength"/>
/// characters and one of <see cref="NhAssistantPlanStepStatuses"/>.
/// </summary>
internal sealed record NhAssistantPlanStep(string Text, string Status);

/// <summary>
/// The reference of a file in a stored message: the application's id, name, media type, size and
/// hash, the SHA-256 of what the model read (<c>sha256:&lt;hex&gt;</c>, once read) and how it reached
/// the turn.
/// </summary>
internal sealed record NhAssistantStoredFile(
    string Id,
    string Name,
    string MediaType,
    long Size,
    string? Hash,
    string? Sha256,
    string Origin,
    string? ToolId = null)
{
    public static NhAssistantStoredFile From(NhAiFileReference reference, string? sha256, string origin, string? toolId = null)
    {
        ArgumentNullException.ThrowIfNull(reference);
        return new NhAssistantStoredFile(reference.Id, reference.Name, reference.MediaType, reference.Size, reference.Hash, sha256, origin, toolId);
    }

    public NhAiFileReference ToReference()
    {
        return new NhAiFileReference(Id, Name, MediaType, Size, Hash);
    }
}

/// <summary>
/// Serialization, bounding and redaction of conversation content.
/// </summary>
internal static class NhAssistantContent
{
    public const int PartsVersion = 1;
    public const string Redacted = "[redacted]";

    private static readonly JsonSerializerOptions PartOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static string SerializeParts(IEnumerable<NhAssistantStoredPart> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        return JsonSerializer.Serialize(parts.ToArray(), PartOptions);
    }

    public static IReadOnlyList<NhAssistantStoredPart> DeserializeParts(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }
        try
        {
            return JsonSerializer.Deserialize<NhAssistantStoredPart[]>(json, PartOptions) ?? [];
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException("Stored assistant message parts are corrupt.", exception);
        }
    }

    /// <summary>
    /// The references a queued message carries, as its input stores them (A13); <see langword="null"/>
    /// without files.
    /// </summary>
    public static string? SerializeFiles(IReadOnlyList<NhAiFileReference> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        return files.Count == 0 ? null : JsonSerializer.Serialize(files.ToArray(), PartOptions);
    }

    public static IReadOnlyList<NhAiFileReference> DeserializeFiles(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }
        try
        {
            return JsonSerializer.Deserialize<NhAiFileReference[]>(json, PartOptions) ?? [];
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException("The stored files of a queued input are corrupt.", exception);
        }
    }

    public static string TextOf(IEnumerable<NhAssistantStoredPart> parts)
    {
        return string.Concat(parts
            .Where(part => part.Type == NhAssistantStoredPart.TextType)
            .Select(part => part.Text ?? string.Empty));
    }

    /// <summary>
    /// Serializes model-supplied function arguments; arguments longer than <paramref name="maxCharacters"/>,
    /// the stored maximum of the limits in effect (AO-6), are not stored.
    /// </summary>
    public static string? SerializeArguments(IEnumerable<KeyValuePair<string, object?>>? arguments, int maxCharacters)
    {
        if (arguments is null)
        {
            return null;
        }
        var dictionary = arguments.ToDictionary(item => item.Key, item => item.Value, StringComparer.Ordinal);
        var json = JsonSerializer.Serialize(dictionary, JsonOptions);
        return json.Length <= maxCharacters ? json : null;
    }

    public static Dictionary<string, object?> DeserializeArguments(string? json)
    {
        var arguments = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(json))
        {
            return arguments;
        }
        using var document = JsonDocument.Parse(json);
        foreach (var property in document.RootElement.EnumerateObject())
        {
            arguments[property.Name] = property.Value.Clone();
        }
        return arguments;
    }

    /// <summary>
    /// Serializes a tool result, cut at <paramref name="maxCharacters"/>, the stored maximum of the limits
    /// in effect (AO-6).
    /// </summary>
    public static string? SerializeResult(object? result, int maxCharacters)
    {
        if (result is null)
        {
            return null;
        }
        var json = result is JsonElement element
            ? element.GetRawText()
            : JsonSerializer.Serialize(result, result.GetType(), JsonOptions);
        return Bound(json, maxCharacters);
    }

    /// <summary>
    /// Creates a UI preview that respects the tool's data classification.
    /// </summary>
    public static string? Preview(string? json, NhAiDataClassification classification)
    {
        if (json is null)
        {
            return null;
        }
        if (classification >= NhAiDataClassification.Confidential)
        {
            return Redacted;
        }
        return Bound(json, NhAssistantLimits.MaxPreviewCharacters);
    }

    /// <summary>
    /// Previews the data of a serialized <c>TaskResult</c> envelope, or the whole value.
    /// </summary>
    public static string? ResultPreview(string? json, NhAiDataClassification classification)
    {
        if (json is null)
        {
            return null;
        }
        if (classification >= NhAiDataClassification.Confidential)
        {
            return Redacted;
        }
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("data", out var data))
            {
                return Bound(data.GetRawText(), NhAssistantLimits.MaxPreviewCharacters);
            }
        }
        catch (JsonException)
        {
            // A bounded, truncated result is no longer valid JSON; preview the raw text.
        }
        return Bound(json, NhAssistantLimits.MaxPreviewCharacters);
    }

    public static string Bound(string value, int maximum)
    {
        ArgumentNullException.ThrowIfNull(value);
        return value.Length <= maximum ? value : value[..maximum];
    }
}
