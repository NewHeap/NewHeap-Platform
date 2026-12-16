using System.Text.Json;
using NewHeap.Platform.AI.Chat;
using Xunit;

namespace NewHeap.Platform.AI.Scripting.Tests;

/// <summary>
/// The working memory of rule scripts on the script engine without a database (AO-7): a script reads the
/// thread's memory as the frozen value <c>memory</c>, <c>null</c> for an agent without one, and changes it
/// with <c>await updateMemory(patch)</c>, which hands the patch to the platform and tells the script whether
/// it was kept, the memory and, when nothing was kept, the code; a patch that is no object is a TypeError.
/// </summary>
public sealed class NhAiRuleScriptMemoryTests
{
    [Fact]
    public async Task A_script_reads_the_frozen_memory_and_resumes_from_its_cursor()
    {
        var patches = new List<string>();

        var outcome = await RunAsync(
            """
            const cursor = memory?.cursor ?? 0;
            try { memory.cursor = 99; } catch (error) { console.log(error.name); }
            const saved = await updateMemory({ cursor: cursor + 2, seen: null });
            done("From " + cursor + " to " + saved.memory.cursor + " (" + saved.updated + ", " + memory.cursor + ").");
            """,
            """{"cursor":3,"seen":["a"]}""",
            (patch, _) =>
            {
                patches.Add(patch.GetRawText());
                return Task.FromResult(NhAssistantRuleScriptMemoryUpdate.Kept("""{"cursor":5}"""));
            });

        Assert.True(outcome.Completed, outcome.Message);
        Assert.Equal("From 3 to 5 (true, 3).", outcome.End!.Text);
        Assert.Equal("TypeError", Assert.Single(outcome.Logs));
        Assert.Equal("""{"cursor":5,"seen":null}""", Assert.Single(patches));
        // updateMemory is a platform function, not a tool call of the run.
        Assert.Empty(outcome.Calls);
    }

    [Fact]
    public async Task Without_a_working_memory_memory_is_null_and_updateMemory_is_refused_with_a_code_the_script_sees()
    {
        var outcome = await RunAsync(
            """
            const saved = await updateMemory({ cursor: 1 });
            done([memory === null, saved.updated, saved.memory, saved.code].join("|"));
            """,
            memoryJson: null,
            update: null);

        Assert.True(outcome.Completed, outcome.Message);
        Assert.Equal("true|false||" + NhAssistantErrorCodes.MemoryNotConfigured, outcome.End!.Text);
    }

    [Fact]
    public async Task A_refused_or_recorded_patch_tells_the_script_why_and_a_patch_that_is_no_object_is_a_type_error()
    {
        var invalid = await RunAsync(
            """
            const saved = await updateMemory({ cursor: "three" });
            done(saved.updated + "|" + saved.code + "|" + saved.message);
            """,
            "{}",
            (_, _) => Task.FromResult(NhAssistantRuleScriptMemoryUpdate.Refused(NhAssistantErrorCodes.MemoryInvalid, "memory.cursor: expected integer, got string.")));
        var recorded = await RunAsync(
            """
            const saved = await updateMemory({ cursor: 4 });
            done(saved.updated + "|" + saved.code + "|" + saved.memory.cursor);
            """,
            "{}",
            (_, _) => Task.FromResult(NhAssistantRuleScriptMemoryUpdate.Recorded("""{"cursor":4}""")),
            NhAssistantRuleScriptMode.DryRun);
        var notAnObject = await RunAsync(
            """
            try { await updateMemory(4); } catch (error) { console.log(error.name + ": " + error.message); }
            await updateMemory([1]);
            """,
            "{}",
            (_, _) => throw new InvalidOperationException("The platform is never asked."));

        Assert.Equal("false|" + NhAssistantErrorCodes.MemoryInvalid + "|memory.cursor: expected integer, got string.", invalid.End!.Text);
        Assert.Equal("false|" + NhAssistantRuleScriptCodes.DryRunWrite + "|4", recorded.End!.Text);
        Assert.StartsWith("TypeError: updateMemory takes one object", Assert.Single(notAnObject.Logs), StringComparison.Ordinal);
        Assert.False(notAnObject.Completed);
        Assert.Equal(NhAiScriptCodes.RuntimeError, notAnObject.Code);
    }

    [Fact]
    public void The_platform_functions_declare_memory_and_updateMemory()
    {
        var options = new NhAiScriptingOptions();
        var engine = new NhAiRuleScriptEngine(options, new NhAiScriptRunner(options));

        var declarations = engine.Describe("agent", [], new HashSet<string>(StringComparer.Ordinal));

        Assert.Contains("declare const memory:", declarations.PlatformFunctions, StringComparison.Ordinal);
        Assert.Contains("declare function updateMemory(patch: object)", declarations.PlatformFunctions, StringComparison.Ordinal);
    }

    private static async Task<NhAssistantRuleScriptOutcome> RunAsync(
        string script,
        string? memoryJson,
        Func<JsonElement, CancellationToken, Task<NhAssistantRuleScriptMemoryUpdate>>? update,
        NhAssistantRuleScriptMode mode = NhAssistantRuleScriptMode.Live)
    {
        var options = new NhAiScriptingOptions();
        var engine = new NhAiRuleScriptEngine(options, new NhAiScriptRunner(options));
        var run = new NhAssistantRuleScriptRun((_, _, _, _) => Task.FromResult(
            new NhAssistantRuleProposal(NhAssistantProposeOutcome.Refused, null, [], null, "assistant-proposal-refused")))
        {
            AgentId = "sample-task-intake",
            Version = 1,
            Script = script,
            Mode = mode,
            Subject = new NhAiSubjectInfo(NhAiSystemSubjects.Global, "global"),
            TriggerId = "intake-round",
            RunId = Guid.NewGuid(),
            Now = new DateTimeOffset(2026, 12, 16, 7, 0, 0, TimeSpan.Zero),
            MemoryJson = memoryJson,
            UpdateMemory = update
        };

        return await engine.RunAsync(run, new FakeScriptHost(), CancellationToken.None);
    }
}
