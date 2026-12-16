using System.Globalization;
using System.Text.Json;

namespace NewHeap.Platform.AI.Chat.Runs;

/// <summary>
/// The JSON Schema of the working memory of an agent created in the administration (AO-7), as its run
/// settings store it: the subset of JSON Schema the platform enforces. It is checked when the run settings
/// are saved, and every version of the memory, after each JSON Merge Patch, must fit it, as a memory in code
/// must fit the type of <c>Memory&lt;TMemory&gt;</c>.
/// </summary>
/// <remarks>
/// The root is an object schema (<c>"type": "object"</c>). The keywords the platform enforces are
/// <c>type</c>, <c>properties</c>, <c>required</c>, <c>additionalProperties</c>, <c>minProperties</c>,
/// <c>maxProperties</c>, <c>items</c>, <c>minItems</c>, <c>maxItems</c>, <c>uniqueItems</c>, <c>enum</c>,
/// <c>const</c>, <c>minLength</c>, <c>maxLength</c>, <c>format</c> (<c>date-time</c>, <c>date</c> and
/// <c>uuid</c>), <c>minimum</c>, <c>maximum</c>, <c>exclusiveMinimum</c> and <c>exclusiveMaximum</c>; the
/// annotations <c>$schema</c>, <c>$comment</c>, <c>title</c>, <c>description</c>, <c>default</c> and
/// <c>examples</c> are kept and not enforced. Any other keyword, such as <c>$ref</c>, <c>anyOf</c> or
/// <c>pattern</c>, is refused rather than silently ignored, so a schema never promises a rule it does not keep.
/// </remarks>
internal sealed class NhAssistantMemorySchema
{
    /// <summary>The deepest nesting of schemas below the root.</summary>
    internal const int MaxDepth = 16;

    private const int MaxReportedLength = 60;

    private static readonly string[] Types = ["object", "array", "string", "number", "integer", "boolean", "null"];

    private static readonly string[] Formats = ["date-time", "date", "uuid"];

    private static readonly HashSet<string> Annotations = new(StringComparer.Ordinal)
    {
        "$schema",
        "$comment",
        "title",
        "description",
        "default",
        "examples"
    };

    private static readonly string[] AssertionNames =
    [
        "type",
        "properties",
        "required",
        "additionalProperties",
        "minProperties",
        "maxProperties",
        "items",
        "minItems",
        "maxItems",
        "uniqueItems",
        "enum",
        "const",
        "minLength",
        "maxLength",
        "format",
        "minimum",
        "maximum",
        "exclusiveMinimum",
        "exclusiveMaximum"
    ];

    private static readonly HashSet<string> Assertions = new(AssertionNames, StringComparer.Ordinal);

    /// <summary>The name of what the schema describes, for the memory of an agent.</summary>
    internal const string MemoryName = "memory";

    /// <summary>The name of what the schema describes, for the typed result of a skill (AO-11).</summary>
    internal const string ResultName = "result";

    private NhAssistantMemorySchema(JsonElement root, string json, string name)
    {
        Root = root;
        Json = json;
        Name = name;
    }

    /// <summary>The schema's root object.</summary>
    public JsonElement Root { get; }

    /// <summary>The schema as the run settings store it.</summary>
    public string Json { get; }

    /// <summary>
    /// What the schema describes, <see cref="MemoryName"/> or <see cref="ResultName"/>: the root of the places
    /// a problem names and the word its messages use.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Reads a schema the run settings stored; <see langword="null"/> when <paramref name="json"/> is
    /// <see langword="null"/> or no longer a schema the platform enforces.
    /// </summary>
    public static NhAssistantMemorySchema? Read(string? json)
    {
        return json is null ? null : Parse(json).Schema;
    }

    /// <summary>
    /// Reads the result schema a version of a data skill stored (AO-11); <see langword="null"/> when
    /// <paramref name="json"/> is <see langword="null"/> or no longer a schema the platform enforces.
    /// </summary>
    public static NhAssistantMemorySchema? ReadResult(string? json)
    {
        return json is null ? null : ParseResult(json).Schema;
    }

    /// <summary>
    /// Checks <paramref name="text"/> as the result schema of a skill (AO-11) by the rules of a memory
    /// schema: at most <see cref="NhAssistantAgentConfigurationLimits.MaxResultSchemaLength"/> characters,
    /// JSON, an object schema at its root and only the keywords the platform enforces.
    /// </summary>
    public static NhAssistantMemorySchemaCheck ParseResult(string text)
    {
        return Parse(text, ResultName, NhAssistantAgentConfigurationLimits.MaxResultSchemaLength);
    }

    /// <summary>
    /// Checks <paramref name="text"/> as the memory schema of run settings: at most
    /// <see cref="NhAssistantAgentConfigurationLimits.MaxMemorySchemaLength"/> characters, JSON, an object
    /// schema at its root and only the keywords the platform enforces, with valid values.
    /// </summary>
    public static NhAssistantMemorySchemaCheck Parse(string text)
    {
        return Parse(text, MemoryName, NhAssistantAgentConfigurationLimits.MaxMemorySchemaLength);
    }

    private static NhAssistantMemorySchemaCheck Parse(string text, string name, int maxLength)
    {
        ArgumentNullException.ThrowIfNull(text);
        var trimmed = text.Trim();
        if (trimmed.Length > maxLength)
        {
            return NhAssistantMemorySchemaCheck.Refused(
                NhAssistantFieldErrors.TooLong,
                $"The {name} schema is longer than {maxLength.ToString(CultureInfo.InvariantCulture)} characters.");
        }

        JsonElement root;
        try
        {
            using var document = JsonDocument.Parse(trimmed, new JsonDocumentOptions { MaxDepth = MaxDepth * 2 + 8 });
            root = document.RootElement.Clone();
        }
        catch (JsonException exception)
        {
            return NhAssistantMemorySchemaCheck.Refused(
                NhAssistantFieldErrors.Invalid,
                $"The {name} schema is not JSON: " + Shorten(exception.Message, 200));
        }

        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("type", out var type)
            || !(type.ValueKind == JsonValueKind.String && type.GetString() == "object"
                || type.ValueKind == JsonValueKind.Array && type.GetArrayLength() == 1 && type[0].ValueKind == JsonValueKind.String && type[0].GetString() == "object"))
        {
            return NhAssistantMemorySchemaCheck.Refused(
                NhAssistantFieldErrors.Invalid,
                $"The {name} schema describes an object: its root has \"type\": \"object\".");
        }

        var problem = CheckSchema(root, name, name, 0);
        return problem is null
            ? NhAssistantMemorySchemaCheck.Valid(new NhAssistantMemorySchema(root, trimmed, name))
            : NhAssistantMemorySchemaCheck.Refused(NhAssistantFieldErrors.Invalid, problem);
    }

    /// <summary>
    /// Why <paramref name="memory"/> does not fit the schema, naming the first place that does not, or
    /// <see langword="null"/> when it fits.
    /// </summary>
    public string? Validate(JsonElement memory)
    {
        return Validate(Root, memory, Name, Name, 0);
    }

    private static string? CheckSchema(JsonElement schema, string name, string path, int depth)
    {
        if (schema.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            return null;
        }
        if (schema.ValueKind != JsonValueKind.Object)
        {
            return path + ": a schema is an object or true or false.";
        }
        if (depth > MaxDepth)
        {
            return path + $": schemas nest at most {MaxDepth.ToString(CultureInfo.InvariantCulture)} levels deep.";
        }

        foreach (var keyword in schema.EnumerateObject())
        {
            var problem = CheckKeyword(keyword, name, path, depth);
            if (problem is not null)
            {
                return problem;
            }
        }

        return null;
    }

    private static string? CheckKeyword(JsonProperty keyword, string schemaName, string path, int depth)
    {
        var name = keyword.Name;
        var value = keyword.Value;
        if (Annotations.Contains(name))
        {
            return name switch
            {
                "$schema" or "$comment" or "title" or "description" when value.ValueKind != JsonValueKind.String =>
                    path + ": \"" + name + "\" is a string.",
                "examples" when value.ValueKind != JsonValueKind.Array => path + ": \"examples\" is an array.",
                _ => null
            };
        }
        if (!Assertions.Contains(name))
        {
            return path + ": the keyword \"" + Shorten(name, MaxReportedLength) + "\" is not supported. A " + schemaName + " schema uses "
                + string.Join(", ", AssertionNames) + ".";
        }

        switch (name)
        {
            case "type":
                return CheckType(value, path);
            case "properties":
                if (value.ValueKind != JsonValueKind.Object)
                {
                    return path + ": \"properties\" is an object of schemas.";
                }

                foreach (var property in value.EnumerateObject())
                {
                    var problem = CheckSchema(property.Value, schemaName, Join(path, property.Name), depth + 1);
                    if (problem is not null)
                    {
                        return problem;
                    }
                }

                return null;
            case "required":
                return value.ValueKind == JsonValueKind.Array
                    && value.EnumerateArray().All(item => item.ValueKind == JsonValueKind.String)
                    && value.EnumerateArray().Select(item => item.GetString()).Distinct(StringComparer.Ordinal).Count() == value.GetArrayLength()
                        ? null
                        : path + ": \"required\" is an array of distinct property names.";
            case "additionalProperties":
                return CheckSchema(value, schemaName, path + ".*", depth + 1);
            case "items":
                return value.ValueKind == JsonValueKind.Array
                    ? path + ": \"items\" is one schema for every item."
                    : CheckSchema(value, schemaName, path + "[]", depth + 1);
            case "minProperties" or "maxProperties" or "minItems" or "maxItems" or "minLength" or "maxLength":
                return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var count) && count >= 0
                    ? null
                    : path + ": \"" + name + "\" is a whole number of 0 or more.";
            case "uniqueItems":
                return value.ValueKind is JsonValueKind.True or JsonValueKind.False
                    ? null
                    : path + ": \"uniqueItems\" is true or false.";
            case "enum":
                return value.ValueKind == JsonValueKind.Array && value.GetArrayLength() > 0
                    ? null
                    : path + ": \"enum\" is an array of at least one value.";
            case "format":
                return value.ValueKind == JsonValueKind.String && Formats.Contains(value.GetString(), StringComparer.Ordinal)
                    ? null
                    : path + ": \"format\" is one of " + string.Join(", ", Formats) + ".";
            case "minimum" or "maximum" or "exclusiveMinimum" or "exclusiveMaximum":
                return value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var bound) && double.IsFinite(bound)
                    ? null
                    : path + ": \"" + name + "\" is a number.";
            default:
                // const takes any value.
                return null;
        }
    }

    private static string? CheckType(JsonElement value, string path)
    {
        var names = value.ValueKind switch
        {
            JsonValueKind.String => [value.GetString()],
            JsonValueKind.Array => value.EnumerateArray().Select(item => item.ValueKind == JsonValueKind.String ? item.GetString() : null).ToArray(),
            _ => []
        };
        var valid = names.Length > 0
            && names.All(type => type is not null && Types.Contains(type, StringComparer.Ordinal))
            && names.Distinct(StringComparer.Ordinal).Count() == names.Length;
        return valid
            ? null
            : path + ": \"type\" is one of " + string.Join(", ", Types) + ", or an array of distinct ones.";
    }

    private static string? Validate(JsonElement schema, JsonElement value, string name, string path, int depth)
    {
        if (schema.ValueKind == JsonValueKind.True || depth > MaxDepth + 1)
        {
            return null;
        }
        if (schema.ValueKind == JsonValueKind.False)
        {
            return path + ": not allowed.";
        }

        if (schema.TryGetProperty("const", out var constant) && !JsonElement.DeepEquals(constant, value))
        {
            return path + ": expected " + Literal(constant) + ".";
        }
        if (schema.TryGetProperty("enum", out var values) && !values.EnumerateArray().Any(item => JsonElement.DeepEquals(item, value)))
        {
            return path + ": expected one of " + string.Join(", ", values.EnumerateArray().Take(10).Select(Literal)) + ".";
        }
        if (schema.TryGetProperty("type", out var type))
        {
            var types = type.ValueKind == JsonValueKind.String
                ? [type.GetString()!]
                : type.EnumerateArray().Select(item => item.GetString()!).ToArray();
            if (!types.Any(name => Matches(name, value)))
            {
                return path + ": expected " + string.Join(" or ", types) + ", got " + Describe(value) + ".";
            }
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => ValidateString(schema, value, path),
            JsonValueKind.Number => ValidateNumber(schema, value, path),
            JsonValueKind.Array => ValidateArray(schema, value, name, path, depth),
            JsonValueKind.Object => ValidateObject(schema, value, name, path, depth),
            _ => null
        };
    }

    private static string? ValidateString(JsonElement schema, JsonElement value, string path)
    {
        var text = value.GetString()!;
        var length = text.EnumerateRunes().Count();
        if (schema.TryGetProperty("minLength", out var minLength) && length < minLength.GetInt32())
        {
            return path + ": at least " + minLength.GetInt32().ToString(CultureInfo.InvariantCulture) + " characters.";
        }
        if (schema.TryGetProperty("maxLength", out var maxLength) && length > maxLength.GetInt32())
        {
            return path + ": at most " + maxLength.GetInt32().ToString(CultureInfo.InvariantCulture) + " characters.";
        }
        if (!schema.TryGetProperty("format", out var format))
        {
            return null;
        }

        return format.GetString() switch
        {
            "date-time" when !DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out _) =>
                path + ": expected an ISO 8601 date and time.",
            "date" when !DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _) =>
                path + ": expected a date as yyyy-MM-dd.",
            "uuid" when !Guid.TryParseExact(text, "D", out _) => path + ": expected a uuid.",
            _ => null
        };
    }

    private static string? ValidateNumber(JsonElement schema, JsonElement value, string path)
    {
        var number = value.GetDouble();
        if (schema.TryGetProperty("minimum", out var minimum) && number < minimum.GetDouble())
        {
            return path + ": at least " + minimum.GetRawText() + ".";
        }
        if (schema.TryGetProperty("maximum", out var maximum) && number > maximum.GetDouble())
        {
            return path + ": at most " + maximum.GetRawText() + ".";
        }
        if (schema.TryGetProperty("exclusiveMinimum", out var exclusiveMinimum) && number <= exclusiveMinimum.GetDouble())
        {
            return path + ": more than " + exclusiveMinimum.GetRawText() + ".";
        }
        if (schema.TryGetProperty("exclusiveMaximum", out var exclusiveMaximum) && number >= exclusiveMaximum.GetDouble())
        {
            return path + ": less than " + exclusiveMaximum.GetRawText() + ".";
        }

        return null;
    }

    private static string? ValidateArray(JsonElement schema, JsonElement value, string name, string path, int depth)
    {
        var count = value.GetArrayLength();
        if (schema.TryGetProperty("minItems", out var minItems) && count < minItems.GetInt32())
        {
            return path + ": at least " + minItems.GetInt32().ToString(CultureInfo.InvariantCulture) + " items.";
        }
        if (schema.TryGetProperty("maxItems", out var maxItems) && count > maxItems.GetInt32())
        {
            return path + ": at most " + maxItems.GetInt32().ToString(CultureInfo.InvariantCulture) + " items.";
        }
        if (schema.TryGetProperty("uniqueItems", out var unique) && unique.ValueKind == JsonValueKind.True)
        {
            var items = value.EnumerateArray().ToArray();
            for (var index = 1; index < items.Length; index++)
            {
                for (var earlier = 0; earlier < index; earlier++)
                {
                    if (JsonElement.DeepEquals(items[earlier], items[index]))
                    {
                        return path + "[" + index.ToString(CultureInfo.InvariantCulture) + "]: the items are unique.";
                    }
                }
            }
        }
        if (!schema.TryGetProperty("items", out var itemSchema))
        {
            return null;
        }

        var position = 0;
        foreach (var item in value.EnumerateArray())
        {
            var problem = Validate(itemSchema, item, name, path + "[" + position.ToString(CultureInfo.InvariantCulture) + "]", depth + 1);
            if (problem is not null)
            {
                return problem;
            }

            position++;
        }

        return null;
    }

    private static string? ValidateObject(JsonElement schema, JsonElement value, string name, string path, int depth)
    {
        var count = value.EnumerateObject().Count();
        if (schema.TryGetProperty("minProperties", out var minProperties) && count < minProperties.GetInt32())
        {
            return path + ": at least " + minProperties.GetInt32().ToString(CultureInfo.InvariantCulture) + " properties.";
        }
        if (schema.TryGetProperty("maxProperties", out var maxProperties) && count > maxProperties.GetInt32())
        {
            return path + ": at most " + maxProperties.GetInt32().ToString(CultureInfo.InvariantCulture) + " properties.";
        }
        if (schema.TryGetProperty("required", out var required))
        {
            foreach (var requiredName in required.EnumerateArray().Select(item => item.GetString()!))
            {
                if (!value.TryGetProperty(requiredName, out _))
                {
                    return Join(path, requiredName) + ": required.";
                }
            }
        }

        var hasProperties = schema.TryGetProperty("properties", out var properties);
        var hasAdditional = schema.TryGetProperty("additionalProperties", out var additional);
        foreach (var property in value.EnumerateObject())
        {
            if (hasProperties && properties.TryGetProperty(property.Name, out var propertySchema))
            {
                var problem = Validate(propertySchema, property.Value, name, Join(path, property.Name), depth + 1);
                if (problem is not null)
                {
                    return problem;
                }

                continue;
            }
            if (!hasAdditional)
            {
                continue;
            }
            if (additional.ValueKind == JsonValueKind.False)
            {
                return Join(path, property.Name) + ": not a property of the " + name + " schema.";
            }

            var additionalProblem = Validate(additional, property.Value, name, Join(path, property.Name), depth + 1);
            if (additionalProblem is not null)
            {
                return additionalProblem;
            }
        }

        return null;
    }

    private static bool Matches(string type, JsonElement value)
    {
        return type switch
        {
            "object" => value.ValueKind == JsonValueKind.Object,
            "array" => value.ValueKind == JsonValueKind.Array,
            "string" => value.ValueKind == JsonValueKind.String,
            "number" => value.ValueKind == JsonValueKind.Number,
            "integer" => value.ValueKind == JsonValueKind.Number && IsInteger(value),
            "boolean" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
            "null" => value.ValueKind == JsonValueKind.Null,
            _ => false
        };
    }

    private static bool IsInteger(JsonElement value)
    {
        return value.TryGetInt64(out _)
            || (value.TryGetDecimal(out var number) && decimal.Truncate(number) == number);
    }

    private static string Describe(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.Object => "object",
            JsonValueKind.Array => "array",
            JsonValueKind.String => "string",
            JsonValueKind.Number => IsInteger(value) ? "integer" : "number",
            JsonValueKind.True or JsonValueKind.False => "boolean",
            _ => "null"
        };
    }

    private static string Literal(JsonElement value)
    {
        return Shorten(value.GetRawText(), MaxReportedLength);
    }

    private static string Join(string path, string name)
    {
        var simple = name.Length is > 0 and <= MaxReportedLength
            && (char.IsAsciiLetter(name[0]) || name[0] == '_' || name[0] == '$')
            && name.All(character => char.IsAsciiLetterOrDigit(character) || character is '_' or '$');
        return simple ? path + "." + name : path + "[" + JsonSerializer.Serialize(Shorten(name, MaxReportedLength)) + "]";
    }

    private static string Shorten(string text, int maximum)
    {
        return text.Length <= maximum ? text : text[..(maximum - 1)] + "…";
    }
}

/// <summary>
/// The outcome of checking a memory schema: the schema, or the field error of the run settings and why.
/// </summary>
/// <param name="Error"><see cref="NhAssistantFieldErrors.Invalid"/> or <see cref="NhAssistantFieldErrors.TooLong"/>.</param>
internal sealed record NhAssistantMemorySchemaCheck(NhAssistantMemorySchema? Schema, string? Error, string? Message)
{
    public static NhAssistantMemorySchemaCheck Valid(NhAssistantMemorySchema schema)
    {
        return new NhAssistantMemorySchemaCheck(schema, null, null);
    }

    public static NhAssistantMemorySchemaCheck Refused(string error, string message)
    {
        return new NhAssistantMemorySchemaCheck(null, error, message);
    }
}
