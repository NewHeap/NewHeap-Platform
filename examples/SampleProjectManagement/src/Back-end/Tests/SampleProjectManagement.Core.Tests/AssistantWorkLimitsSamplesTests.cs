using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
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
/// SPM-408: the limits of agent work at one place (AO-6). The sample raises them at setup with
/// <c>ConfigureLimits</c> (<see cref="SampleWorkLimitsComposition"/>): the document check's rule script may be
/// longer than today's 10,000 characters, and an import of documents reaches its rules with a payload larger
/// than today's 4,000 characters. Configuration chooses within the ceiling of code: the host's
/// <c>NewHeap:AI:Assistant:Limits:MaxDryRunSubjects</c> lowers the 50 subjects code allows to 30. The
/// administration reads the limits in effect from the run catalog and the rule script, each next to its floor.
/// AO-14: a value configured below today's value counts as today's value and the host says so once when it
/// starts, and an import whose payload is larger than the limit in effect is rejected with a code that the
/// application reads from the receipt, without an exception in its own code.
/// </summary>
public sealed class AssistantWorkLimitsSamplesTests(AssistantWorkLimitsSampleHost host) : IClassFixture<AssistantWorkLimitsSampleHost>, IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private const string AgentId = SampleRuleScriptsComposition.AgentId;

    public async ValueTask InitializeAsync()
    {
        await host.BeginTestAsync();
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task SPM_408_a_host_with_raised_limits_accepts_a_longer_rule_script_and_a_larger_trigger_payload()
    {
        var project = await host.CreateProjectAsync("IMPORT", host.OwnerId, ProjectStatus.Active, host.Clock.GetUtcNow().AddDays(10));
        var author = new NhAssistantRuleScriptAuthor("spm-408-author");
        var reviewer = new NhAssistantRuleScriptAuthor("spm-408-reviewer");
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        await using var scope = host.Services.CreateAsyncScope();
        var ruleScripts = scope.ServiceProvider.GetRequiredService<INhAssistantRuleScripts>();

        // The limits in effect, as the administration reads them: the ceiling of code, and within it the
        // configured dry run subjects.
        var limits = (await ruleScripts.GetAsync(AgentId, null))!.Limits!;
        Assert.Equal(
            (SampleWorkLimitsComposition.MaxScriptLength, SampleWorkLimitsComposition.MaxInputPayloadCharacters, 30),
            (limits.MaxScriptLength, limits.MaxInputPayloadCharacters, limits.MaxDryRunSubjects));
        var catalog = (await administrator.GetFromJsonAsync<NhAssistantRunCatalogDto>("/api/assistant/admin/run-catalog", Json))!;
        Assert.Equal(SampleWorkLimitsComposition.MaxInputPayloadCharacters, catalog.Limits!.MaxInputPayloadCharacters);
        // Next to each limit its floor, today's value: what every installation allows (AO-14).
        Assert.Equal(
            (NhAssistantLimitOptions.DefaultMaxScriptLength, NhAssistantLimitOptions.DefaultMaxInputPayloadCharacters, NhAssistantLimitOptions.DefaultMaxDryRunSubjects),
            (catalog.Limits.Floor.MaxScriptLength, catalog.Limits.Floor.MaxInputPayloadCharacters, catalog.Limits.Floor.MaxDryRunSubjects));
        Assert.Equal(catalog.Limits.Floor, limits.Floor);

        // A rule script longer than today's limit is saved and set live by another administrator.
        Assert.InRange(SampleWorkLimitsComposition.ImportAwareScript.Length, NhAssistantRuleScriptLimits.MaxScriptLength + 1, SampleWorkLimitsComposition.MaxScriptLength);
        var saved = await ruleScripts.SaveAsync(
            AgentId,
            null,
            new NhAssistantRuleScriptSaveRequest(SampleWorkLimitsComposition.ImportAwareScript, [ProjectAiReviewTools.RequestReviewToolId], 0, "Handle imports as well."),
            author);
        Assert.True(saved.Success, string.Join(",", saved.GetResultItems().Select(item => item.Name)));
        var live = await ruleScripts.SetLiveAsync(AgentId, null, saved.Data!.Version, new NhAssistantRuleScriptChangeRequest(saved.Data.Revision, "Reviewed."), reviewer);
        Assert.True(live.Success, string.Join(",", live.GetResultItems().Select(item => item.Name)));
        Assert.Equal(SampleWorkLimitsComposition.ImportAwareScript.Length, live.Data!.Version.Script.Length);

        // An import of 300 documents: its payload is larger than today's limit and reaches the rules.
        var names = Enumerable.Range(1, 300).Select(index => $"Import {index:D3} - delivery note.pdf").ToArray();
        var payloadLength = JsonSerializer.Serialize(new { documentNames = names }, JsonSerializerOptions.Web).Length;
        Assert.InRange(payloadLength, NhAssistantLimits.MaxInputPayloadCharacters + 1, SampleWorkLimitsComposition.MaxInputPayloadCharacters);
        var receipts = await scope.ServiceProvider.GetRequiredService<INhAssistantAgentTriggers>()
            .PublishAsync(new ProjectDocumentsImported(project, names), TestContext.Current.CancellationToken);
        var receipt = Assert.Single(receipts, item => item.TriggerId == SampleWorkLimitsComposition.ImportTriggerId);
        Assert.NotEqual(NhAssistantTriggerOutcomes.Rejected, receipt.Outcome);

        using var owner = host.CreateClient(host.OwnerId.ToString());
        var run = Assert.Single(await WaitForRunsAsync(owner, receipt.ConversationId!.Value, 1));
        Assert.Equal((NhAssistantRunStatuses.Completed, NhAssistantRunKinds.Rule), (run.Status, run.Kind));
        Assert.Contains("The import brought 300 document(s)", run.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SPM_408_a_value_configured_below_todays_value_counts_as_todays_value_and_the_host_says_so()
    {
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);

        var catalog = (await administrator.GetFromJsonAsync<NhAssistantRunCatalogDto>("/api/assistant/admin/run-catalog", Json))!;

        // The installation asked for 5 shadow runs; today's 20 hold, because stored work was validated
        // against them, and the run catalog shows the floor next to the value in effect.
        Assert.Equal(
            (NhAssistantLimitOptions.DefaultMaxShadowRunsKept, NhAssistantLimitOptions.DefaultMaxShadowRunsKept),
            (catalog.Limits!.MaxShadowRunsKept, catalog.Limits.Floor.MaxShadowRunsKept));
        // The host said so once when it started, with the key, the configured value and the value in effect.
        var warning = Assert.Single(host.Warnings, message => message.Contains("Limits:MaxShadowRunsKept", StringComparison.Ordinal));
        Assert.StartsWith("NewHeap:AI:Assistant:Limits:MaxShadowRunsKept is 5, below today's value 20", warning, StringComparison.Ordinal);
        Assert.Contains(": 20 is in effect.", warning, StringComparison.Ordinal);
        // The value configuration chose within the ceiling of code takes effect without a word.
        Assert.DoesNotContain(host.Warnings, message => message.Contains("Limits:MaxDryRunSubjects", StringComparison.Ordinal));
    }

    [Fact]
    public async Task SPM_408_an_import_larger_than_the_payload_limit_is_rejected_with_a_code_the_application_reads()
    {
        var project = await host.CreateProjectAsync("BULK", host.OwnerId, ProjectStatus.Active, host.Clock.GetUtcNow().AddDays(10));
        await using var scope = host.Services.CreateAsyncScope();
        // An import of 800 documents: larger than the 16,000 characters this installation allows.
        var names = Enumerable.Range(1, 800).Select(index => $"Import {index:D3} - delivery note.pdf").ToArray();
        var payloadLength = JsonSerializer.Serialize(new { documentNames = names }, JsonSerializerOptions.Web).Length;
        Assert.True(payloadLength > SampleWorkLimitsComposition.MaxInputPayloadCharacters);

        // AO-14: the payload's size depends on the application's data, so PublishAsync answers with a receipt
        // instead of throwing into the application's own code; the application splits the import or raises
        // the limit.
        var receipts = await scope.ServiceProvider.GetRequiredService<INhAssistantAgentTriggers>()
            .PublishAsync(new ProjectDocumentsImported(project, names), TestContext.Current.CancellationToken);

        var receipt = Assert.Single(receipts, item => item.TriggerId == SampleWorkLimitsComposition.ImportTriggerId);
        Assert.Equal(
            (NhAssistantTriggerOutcomes.Rejected, NhAssistantErrorCodes.TriggerPayloadTooLarge, (Guid?)null),
            (receipt.Outcome, receipt.ReasonCode, receipt.RunId));
        Assert.Contains(host.Warnings, message => message.Contains(SampleWorkLimitsComposition.ImportTriggerId, StringComparison.Ordinal)
            && message.Contains(payloadLength.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal));
    }

    private static async Task<NhAssistantRunDto[]> WaitForRunsAsync(HttpClient client, Guid conversationId, int count)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(90);
        NhAssistantRunDto[] runs = [];
        while (DateTimeOffset.UtcNow < deadline)
        {
            runs = (await client.GetFromJsonAsync<NhAssistantRunListDto>($"/api/assistant/threads/{conversationId}/runs", Json))?.Items.ToArray() ?? [];
            if (runs.Length >= count && runs.All(run => NhAssistantRunStatuses.IsTerminal(run.Status)))
            {
                return runs;
            }

            await Task.Delay(AssistantAgentRunSampleHost.PollInterval);
        }

        throw new TimeoutException($"Waited 90 s for {count} ended runs of the document check; it last had {runs.Length}.");
    }
}

/// <summary>
/// SPM-408: a value beyond the hard maximum set in code stops the host when it is set up, with a message
/// that names the limit; no database or host is needed to see it.
/// </summary>
public sealed class AssistantWorkLimitsSetupSamplesTests
{
    [Fact]
    public void SPM_408_a_limit_beyond_the_hard_maximum_set_in_code_stops_the_host()
    {
        var services = new ServiceCollection();

        var stopped = Assert.Throws<InvalidOperationException>(() => services.AddNewHeapAssistant(assistant => assistant
            .ConfigureLimits(limits => limits.MaxInputPayloadCharacters = NhAssistantLimitOptions.HardMaxInputPayloadCharacters + 1)));

        Assert.Contains("MaxInputPayloadCharacters", stopped.Message, StringComparison.Ordinal);
        Assert.Contains("HardMaxInputPayloadCharacters", stopped.Message, StringComparison.Ordinal);
    }
}

/// <summary>
/// SPM-408: the agent-runs host with the document check of Program.cs and the raised limits of
/// <see cref="SampleWorkLimitsComposition"/>. The installation's configuration lowers the dry run subjects
/// within the ceiling of code.
/// </summary>
public class AssistantWorkLimitsSampleHost(SamplePostgreSqlServer postgreSql) : AssistantAgentRunSampleHost(postgreSql)
{
    private readonly CapturingSampleLoggerProvider _logs = new();

    /// <summary>The warnings the host logged, among them those of its start.</summary>
    public IReadOnlyCollection<string> Warnings => _logs.Messages;

    protected override void ConfigureSettings(IDictionary<string, string?> settings)
    {
        base.ConfigureSettings(settings);
        // As appsettings.Development.json sets it: 30 of the 50 subjects code allows.
        settings["NewHeap:AI:Assistant:Limits:MaxDryRunSubjects"] = "30";
        // AO-14: an operator of a small installation who tries to keep fewer shadow runs than today's 20. It
        // counts as 20 and the host warns once when it starts; less load comes from the agents' script
        // limits, budgets, schedules and the daily maximum instead.
        settings["NewHeap:AI:Assistant:Limits:MaxShadowRunsKept"] = "5";
    }

    protected override void ConfigureLogging(ILoggingBuilder logging)
    {
        logging.SetMinimumLevel(LogLevel.Warning);
        logging.AddProvider(_logs);
    }

    protected override void ConfigureAssistant(IServiceCollection services)
    {
        base.ConfigureAssistant(services);
        services.AddSingleton<IProjectAiDocumentService, NoProjectDocuments>();
        services.AddScoped<ProjectDocumentAiTools>();
        services.AddNewHeapPlatformAI(ai => ai.AddGeneratedToolCatalog<ProjectDocumentAiToolsNhAiCatalog>());
        services.AddSampleRuleScripts();
        services.AddSampleWorkLimits();
    }
}
