using System.Text.Json;
using NewHeap.Platform.AI.Chat.Runs;
using Xunit;

namespace NewHeap.Platform.AI.Chat.Tests;

/// <summary>
/// The JSON Schema of the working memory of an agent created in the administration (AO-7), without a
/// database: a schema is checked when saved against the subset the platform enforces, a keyword outside it
/// is refused rather than ignored, and every memory is checked against it as a memory in code is checked
/// against its type.
/// </summary>
public sealed class AssistantMemorySchemaTests
{
    private const string Schema = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "title": "Intake round",
          "type": "object",
          "required": ["cursor"],
          "properties": {
            "cursor": { "type": "integer", "minimum": 0 },
            "lastRun": { "type": "string", "format": "date-time" },
            "state": { "enum": ["idle", "paging"] },
            "seen": { "type": "array", "items": { "type": "string", "maxLength": 8 }, "maxItems": 3, "uniqueItems": true },
            "page": { "type": ["object", "null"], "properties": { "token": { "type": "string" } }, "additionalProperties": false }
          },
          "additionalProperties": false
        }
        """;

    [Fact]
    public void A_schema_within_the_subset_is_accepted_and_kept_as_written()
    {
        var check = NhAssistantMemorySchema.Parse("  " + Schema + "\n");

        Assert.Null(check.Error);
        Assert.Equal(Schema.Trim(), check.Schema!.Json);
        Assert.Equal(Schema.Trim(), NhAssistantMemorySchema.Read(Schema.Trim())!.Json);
    }

    [Theory]
    [InlineData("{ not json", "not JSON")]
    [InlineData("[]", "describes an object")]
    [InlineData("""{"type":"string"}""", "describes an object")]
    [InlineData("""{"properties":{}}""", "describes an object")]
    [InlineData("""{"type":"object","properties":{"a":{"$ref":"#/$defs/a"}}}""", "memory.a: the keyword \"$ref\" is not supported")]
    [InlineData("""{"type":"object","anyOf":[{"type":"object"}]}""", "memory: the keyword \"anyOf\" is not supported")]
    [InlineData("""{"type":"object","properties":{"code":{"type":"string","pattern":"^A"}}}""", "the keyword \"pattern\" is not supported")]
    [InlineData("""{"type":"object","properties":{"a":{"type":"text"}}}""", "\"type\" is one of")]
    [InlineData("""{"type":"object","properties":{"a":{"type":"string","maxLength":-1}}}""", "\"maxLength\" is a whole number")]
    [InlineData("""{"type":"object","properties":{"a":{"type":"string","format":"email"}}}""", "\"format\" is one of")]
    [InlineData("""{"type":"object","required":["a","a"]}""", "\"required\" is an array of distinct")]
    [InlineData("""{"type":"object","properties":{"a":{"items":[{"type":"string"}]}}}""", "\"items\" is one schema")]
    [InlineData("""{"type":"object","properties":{"a":{"enum":[]}}}""", "\"enum\" is an array of at least one value")]
    public void A_schema_outside_the_subset_is_refused_with_the_place_and_the_reason(string schema, string reason)
    {
        var check = NhAssistantMemorySchema.Parse(schema);

        Assert.Null(check.Schema);
        Assert.Equal(NhAssistantFieldErrors.Invalid, check.Error);
        Assert.Contains(reason, check.Message, StringComparison.Ordinal);
        Assert.Null(NhAssistantMemorySchema.Read(schema));
    }

    [Fact]
    public void A_schema_too_long_or_nested_too_deep_is_refused()
    {
        var tooLong = "{\"type\":\"object\",\"description\":\"" + new string('x', NhAssistantAgentConfigurationLimits.MaxMemorySchemaLength) + "\"}";
        var nested = """{"type":"object","properties":{"a":""" + string.Concat(Enumerable.Repeat("""{"type":"object","properties":{"a":""", NhAssistantMemorySchema.MaxDepth + 1))
            + "true" + string.Concat(Enumerable.Repeat("}}", NhAssistantMemorySchema.MaxDepth + 1)) + "}}";

        Assert.Equal(NhAssistantFieldErrors.TooLong, NhAssistantMemorySchema.Parse(tooLong).Error);
        var deep = NhAssistantMemorySchema.Parse(nested);
        Assert.Equal(NhAssistantFieldErrors.Invalid, deep.Error);
        Assert.Contains("nest at most", deep.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"cursor":0}""", null)]
    [InlineData("""{"cursor":3,"lastRun":"2026-12-16T07:00:00Z","state":"paging","seen":["a","b"],"page":{"token":"x"}}""", null)]
    [InlineData("""{"cursor":3,"page":null}""", null)]
    [InlineData("""{}""", "memory.cursor: required.")]
    [InlineData("""{"cursor":-1}""", "memory.cursor: at least 0.")]
    [InlineData("""{"cursor":1.5}""", "memory.cursor: expected integer, got number.")]
    [InlineData("""{"cursor":"1"}""", "memory.cursor: expected integer, got string.")]
    [InlineData("""{"cursor":1,"other":true}""", "memory.other: not a property of the memory schema.")]
    [InlineData("""{"cursor":1,"lastRun":"yesterday"}""", "memory.lastRun: expected an ISO 8601 date and time.")]
    [InlineData("""{"cursor":1,"state":"busy"}""", "memory.state: expected one of \"idle\", \"paging\".")]
    [InlineData("""{"cursor":1,"seen":["a","b","c","d"]}""", "memory.seen: at most 3 items.")]
    [InlineData("""{"cursor":1,"seen":["a","a"]}""", "memory.seen[1]: the items are unique.")]
    [InlineData("""{"cursor":1,"seen":["a","toolongvalue"]}""", "memory.seen[1]: at most 8 characters.")]
    [InlineData("""{"cursor":1,"page":{"token":1}}""", "memory.page.token: expected string, got integer.")]
    public void A_memory_is_checked_against_the_schema_naming_the_first_place_it_does_not_fit(string memory, string? problem)
    {
        var schema = NhAssistantMemorySchema.Parse(Schema).Schema!;
        using var document = JsonDocument.Parse(memory);

        Assert.Equal(problem, schema.Validate(document.RootElement));
    }

    [Fact]
    public void The_memory_service_checks_a_schema_as_data_and_its_size()
    {
        var options = new NhAssistantAgentRunOptions("intake-round")
        {
            MemorySchemaDefinition = NhAssistantMemorySchema.Parse("""{"type":"object","properties":{"notes":{"type":"string"}}}""").Schema,
            MemorySchemaVersion = 1
        };
        var none = new NhAssistantAgentRunOptions("no-memory");
        var large = JsonSerializer.Serialize(new { notes = new string('x', NhAssistantMemoryService.MaxBytes) });
        using var patch = JsonDocument.Parse("""{"notes":"Seen.","gone":null}""");

        Assert.True(options.HasMemory);
        Assert.False(none.HasMemory);
        Assert.True(NhAssistantMemoryService.Validate(options, """{"notes":"Seen."}""").Success);
        Assert.Equal(NhAssistantErrorCodes.MemoryInvalid, NhAssistantResults.CodeOf(NhAssistantMemoryService.Validate(options, """{"notes":1}""")));
        Assert.Equal(NhAssistantErrorCodes.MemoryInvalid, NhAssistantResults.CodeOf(NhAssistantMemoryService.Validate(options, large)));
        Assert.Equal(NhAssistantErrorCodes.MemoryNotConfigured, NhAssistantResults.CodeOf(NhAssistantMemoryService.Validate(none, "{}")));
        Assert.Equal("""{"notes":"Seen."}""", NhAssistantMemoryService.Merge("""{"gone":true}""", patch.RootElement));
        Assert.Contains("\"notes\"", NhAssistantMemoryService.SchemaOf(options), StringComparison.Ordinal);
        Assert.Null(NhAssistantMemoryService.SchemaOf(none));
    }
}
