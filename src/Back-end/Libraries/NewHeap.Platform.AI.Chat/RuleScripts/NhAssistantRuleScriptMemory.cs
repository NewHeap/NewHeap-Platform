using System.Text.Json;
using NewHeap.Platform.AI.Chat.Runs;
using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.Chat.RuleScripts;

/// <summary>
/// The working memory of a rule script (AO-7): <c>memory</c>, the thread's memory as the run started, and
/// <c>updateMemory(patch)</c>, with the rules of <see cref="NhAssistantRuleContext.UpdateMemoryAsync"/>. A
/// live run keeps a patch that fits the memory schema; a shadow run and a dry run check it against the same
/// schema, record it with what the memory would become and keep nothing.
/// </summary>
internal static class NhAssistantRuleScriptMemory
{
    /// <summary>
    /// What a script reads as <c>memory</c>: the thread's memory, an empty object before anything was kept,
    /// or <see langword="null"/> when the agent keeps no working memory.
    /// </summary>
    public static string? ValueOf(NhAssistantAgentRunOptions options, string? memoryJson)
    {
        return options.HasMemory ? memoryJson ?? "{}" : null;
    }

    /// <summary>
    /// <c>updateMemory</c> of a live run in the thread of <paramref name="conversationId"/>: the patch is
    /// applied and kept as the code rule's <see cref="NhAssistantRuleContext.UpdateMemoryAsync"/> keeps it.
    /// </summary>
    public static Func<JsonElement, CancellationToken, Task<NhAssistantRuleScriptMemoryUpdate>> Live(
        NhAssistantMemoryService memory,
        Guid conversationId,
        NhAssistantAgentRunOptions options)
    {
        return async (patch, cancellationToken) =>
        {
            var updated = await memory.UpdateAsync(conversationId, options, patch, cancellationToken);
            return updated.Success
                ? NhAssistantRuleScriptMemoryUpdate.Kept(updated.Data!)
                : NhAssistantRuleScriptMemoryUpdate.Refused(
                    NhAssistantResults.CodeOf(updated, NhAssistantErrorCodes.MemoryInvalid),
                    MessageOf(updated));
        };
    }

    /// <summary>
    /// <c>updateMemory</c> of a run without effects, a shadow run or a dry run: each patch applies to what the
    /// memory would be after the patches before it, starting from <paramref name="memoryJson"/>, is checked
    /// against the memory schema and recorded in <paramref name="recording"/>; nothing is kept.
    /// </summary>
    public static Func<JsonElement, CancellationToken, Task<NhAssistantRuleScriptMemoryUpdate>> Recorded(
        NhAssistantAgentRunOptions options,
        string? memoryJson,
        NhAssistantRuleScriptRecording recording)
    {
        var current = memoryJson;
        return (patch, _) =>
        {
            var update = Check(options, current, patch);
            if (update.MemoryJson is { } wouldBe)
            {
                current = wouldBe;
            }

            recording.AddMemoryPatch(patch, update);
            return Task.FromResult(update);
        };
    }

    private static NhAssistantRuleScriptMemoryUpdate Check(NhAssistantAgentRunOptions options, string? current, JsonElement patch)
    {
        if (!options.HasMemory)
        {
            return NhAssistantRuleScriptMemoryUpdate.Refused(NhAssistantErrorCodes.MemoryNotConfigured, "The agent keeps no working memory.");
        }
        if (patch.ValueKind != JsonValueKind.Object)
        {
            return NhAssistantRuleScriptMemoryUpdate.Refused(NhAssistantErrorCodes.MemoryInvalid, "A memory patch is a JSON object.");
        }

        var json = NhAssistantMemoryService.Merge(current, patch);
        var validated = NhAssistantMemoryService.Validate(options, json);
        return validated.Success
            ? NhAssistantRuleScriptMemoryUpdate.Recorded(json)
            : NhAssistantRuleScriptMemoryUpdate.Refused(
                NhAssistantResults.CodeOf(validated, NhAssistantErrorCodes.MemoryInvalid),
                MessageOf(validated));
    }

    private static string? MessageOf(TaskResult result)
    {
        return result.GetResultItems()
            .SelectMany(item => item.ErrorMessages)
            .Select(message => message.ToString())
            .FirstOrDefault(message => !string.IsNullOrWhiteSpace(message));
    }
}
