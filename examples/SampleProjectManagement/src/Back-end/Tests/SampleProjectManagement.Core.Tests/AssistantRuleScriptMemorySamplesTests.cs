using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NewHeap.Platform.AI;
using NewHeap.Platform.AI.Chat;
using NewHeap.Platform.AI.Chat.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using SampleProjectManagement.Api.Composition;
using SampleProjectManagement.Core.Services;
using SampleProjectManagement.DAL.Entities;
using Xunit;

namespace SampleProjectManagement.Core.Tests;

/// <summary>
/// SPM-412: the working memory of a rule script (AO-7). An administrator creates the project round in the
/// administration, gives its run settings a JSON Schema of its working memory and writes its rules as a rule
/// script, which another administrator sets live under four eyes. Each run on a project resumes from the
/// cursor the run before kept in the project's thread and moves it on; a dry run reads the same cursor,
/// records the patch with what the memory would become and leaves the cursor alone. The library tests prove
/// the same on SQL Server and PostgreSQL.
/// </summary>
public sealed class AssistantRuleScriptMemorySamplesTests(AssistantAlertKindsAsDataSampleHost host) : IClassFixture<AssistantAlertKindsAsDataSampleHost>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private const string AgentId = SampleRuleScriptMemoryComposition.AgentId;

    [Fact]
    public async Task SPM_412_a_rule_script_resumes_from_its_cursor_in_memory_and_a_dry_run_leaves_the_cursor_alone()
    {
        var author = new NhAssistantRuleScriptAuthor("spm-412-author");
        var reviewer = new NhAssistantRuleScriptAuthor("spm-412-reviewer");
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        await using var scope = host.Services.CreateAsyncScope();
        var created = await scope.ServiceProvider.GetRequiredService<INhAssistantAgentConfiguration>().CreateAgentAsync(
            new NhAssistantAgentRequest(
                AgentId,
                "Project round",
                "Goes round the projects and remembers where it left off.",
                "Go round the project.",
                [ProjectDocumentAiTools.ReadToolId],
                NhAiAutonomyLevel.Propose,
                OfferedInChat: false,
                WorksOnSubjectTypes: [ProjectSubjects.Type]),
            "spm-412-administrator",
            TestContext.Current.CancellationToken);
        Assert.True(created.Success, string.Join(",", created.GetResultItems().Select(item => item.Name)));

        // The run settings hold the schema of its working memory; one the platform does not enforce is refused.
        const string runSettings = $"/api/assistant/admin/agents/{AgentId}/run-settings";
        using (var refused = await administrator.PutAsJsonAsync(runSettings, new { accountability = "agent", memorySchema = """{"type":"object","properties":{"rounds":{"$ref":"#/count"}}}""", memorySchemaVersion = 1 }, Json))
        {
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            var errors = (await refused.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("errors");
            Assert.Equal(NhAssistantFieldErrors.Invalid, errors.GetProperty("memorySchema")[0].GetString());
        }
        using (var saved = await administrator.PutAsJsonAsync(
                   runSettings,
                   new { accountability = "agent", retryCount = 0, memorySchema = SampleRuleScriptMemoryComposition.MemorySchema, memorySchemaVersion = SampleRuleScriptMemoryComposition.MemorySchemaVersion },
                   Json))
        {
            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
            var settings = (await saved.Content.ReadFromJsonAsync<NhAssistantAgentRunSettingsDto>(Json))!;
            Assert.Equal((SampleRuleScriptMemoryComposition.MemorySchema.Trim(), 1), (settings.MemorySchema, settings.MemorySchemaVersion));
        }

        // Its rule script sees the schema next to memory and updateMemory, and goes live by another administrator.
        var ruleScripts = scope.ServiceProvider.GetRequiredService<INhAssistantRuleScripts>();
        var catalog = (await ruleScripts.GetCatalogAsync(AgentId, null, cancellationToken: TestContext.Current.CancellationToken)).Data!;
        Assert.Equal(SampleRuleScriptMemoryComposition.MemorySchema.Trim(), catalog.MemorySchema);
        Assert.Contains("declare function updateMemory(patch: object)", catalog.PlatformFunctions, StringComparison.Ordinal);
        var version = await SetLiveAsync(ruleScripts, author, reviewer);

        // The first round on a project starts from an empty memory; the next one resumes from its cursor.
        var project = await host.CreateProjectAsync("RND", host.OwnerId, ProjectStatus.Active, host.Clock.GetUtcNow().AddDays(20));
        using var owner = host.CreateClient(host.OwnerId.ToString());
        var first = await StartAndWaitAsync(owner, project);
        Assert.Equal((NhAssistantRunStatuses.Completed, NhAssistantRunKinds.Rule), (first.Status, first.Kind));
        // The run's summary names when and how it ran, then what the script ended with.
        Assert.EndsWith("Round 1, the first on this project.", first.Summary, StringComparison.Ordinal);
        var afterFirst = await MemoryAsync(owner, first.ConversationId);
        Assert.Equal(1, afterFirst.GetProperty("rounds").GetInt32());
        var firstRoundAt = afterFirst.GetProperty("lastRoundAt").GetString()!;

        host.Clock.Advance(TimeSpan.FromDays(1));
        var second = await StartAndWaitAsync(owner, project, expectedRuns: 2);
        Assert.Equal(NhAssistantRunStatuses.Completed, second.Status);
        Assert.EndsWith($"Round 2, picking up after {firstRoundAt}.", second.Summary, StringComparison.Ordinal);
        var afterSecond = await MemoryAsync(owner, second.ConversationId);
        Assert.Equal(2, afterSecond.GetProperty("rounds").GetInt32());
        Assert.NotEqual(firstRoundAt, afterSecond.GetProperty("lastRoundAt").GetString());

        // A dry run reads the same cursor and records the patch with what the memory would become, and the
        // cursor stays where the last live round left it.
        using var dryRun = await administrator.PostAsJsonAsync(
            $"/api/assistant/admin/agents/{AgentId}/rule-script/versions/{version}/dry-run",
            new { subjects = new[] { new { type = ProjectSubjects.Type, id = ProjectSubjects.IdOf(project) } } },
            Json);
        Assert.Equal(HttpStatusCode.OK, dryRun.StatusCode);
        var record = (await dryRun.Content.ReadFromJsonAsync<NhAssistantRuleScriptRunRecordDto>(Json))!;
        var subject = Assert.Single(record.Subjects);
        Assert.Equal("completed", subject.Status);
        Assert.StartsWith("Round 3, picking up after ", subject.End!.Text, StringComparison.Ordinal);
        var patch = Assert.Single(subject.MemoryPatches);
        Assert.Equal(NhAssistantRuleScriptMemoryOutcomes.WouldUpdate, patch.Outcome);
        Assert.Equal(3, JsonDocument.Parse(patch.Memory!).RootElement.GetProperty("rounds").GetInt32());
        Assert.Equal(afterSecond.GetRawText(), (await MemoryAsync(owner, second.ConversationId)).GetRawText());
    }

    /// <summary>
    /// Saves the round's script as the author and sets it live as the reviewer, as four eyes of the sample's
    /// ceiling ask; returns its version.
    /// </summary>
    private static async Task<int> SetLiveAsync(
        INhAssistantRuleScripts ruleScripts,
        NhAssistantRuleScriptAuthor author,
        NhAssistantRuleScriptAuthor reviewer)
    {
        var saved = await ruleScripts.SaveAsync(
            AgentId,
            null,
            new NhAssistantRuleScriptSaveRequest(SampleRuleScriptMemoryComposition.RoundScript, [], 0, "Resume from the cursor."),
            author);
        Assert.True(saved.Success, string.Join(",", saved.GetResultItems().Select(item => item.Name)));
        var live = await ruleScripts.SetLiveAsync(AgentId, null, saved.Data!.Version, new NhAssistantRuleScriptChangeRequest(1, "Looks right."), reviewer);
        Assert.True(live.Success, string.Join(",", live.GetResultItems().Select(item => item.Name)));
        return saved.Data.Version;
    }

    /// <summary>
    /// Starts the round on the project and waits until its newest run ended; the project's thread keeps
    /// every run, so <paramref name="expectedRuns"/> says how many there are by then.
    /// </summary>
    private static async Task<NhAssistantRunDto> StartAndWaitAsync(HttpClient client, Guid projectId, int expectedRuns = 1)
    {
        using var started = await client.PostAsJsonAsync(
            "/api/assistant/threads/start",
            new NhAssistantStartAgentRequest(AgentId, ProjectSubjects.Type, projectId.ToString("D"), "Go round the project."),
            Json);
        Assert.Equal(HttpStatusCode.Accepted, started.StatusCode);
        var conversationId = (await started.Content.ReadFromJsonAsync<NhAssistantTriggerReceiptDto>(Json))!.ConversationId!.Value;
        var deadline = DateTimeOffset.UtcNow.AddSeconds(90);
        NhAssistantRunDto[] runs = [];
        while (DateTimeOffset.UtcNow < deadline)
        {
            runs = (await client.GetFromJsonAsync<NhAssistantRunListDto>($"/api/assistant/threads/{conversationId}/runs", Json))?.Items.ToArray() ?? [];
            var newest = runs.OrderByDescending(run => run.CreatedAt).FirstOrDefault();
            if (runs.Length == expectedRuns && newest is not null && NhAssistantRunStatuses.IsTerminal(newest.Status))
            {
                return newest;
            }

            await Task.Delay(AssistantAgentRunSampleHost.PollInterval);
        }

        throw new TimeoutException($"The project round's run on project {projectId} did not end within 90 s; it has {runs.Length} runs.");
    }

    /// <summary>The working memory of the round's thread about the project, as a reader of the thread sees it.</summary>
    private static async Task<JsonElement> MemoryAsync(HttpClient client, Guid conversationId)
    {
        var memory = (await client.GetFromJsonAsync<NhAssistantThreadMemoryDto>($"/api/assistant/threads/{conversationId}/memory", Json))!;
        Assert.True(memory.Configured);
        Assert.Equal(SampleRuleScriptMemoryComposition.MemorySchemaVersion, memory.SchemaVersion);
        return memory.Memory!.Value;
    }
}
