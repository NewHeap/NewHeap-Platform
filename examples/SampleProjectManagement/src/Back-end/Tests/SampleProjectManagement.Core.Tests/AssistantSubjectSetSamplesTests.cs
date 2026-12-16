using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Hangfire;
using Microsoft.Extensions.DependencyInjection;
using NewHeap.Platform.AI;
using NewHeap.Platform.AI.Chat;
using NewHeap.Platform.AI.Chat.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.Entities;
using SampleProjectManagement.Api.Composition;
using SampleProjectManagement.Core.Services;
using SampleProjectManagement.DAL.Entities;
using Xunit;

namespace SampleProjectManagement.Core.Tests;

/// <summary>
/// SPM-417: an administrator composes a subject set over a gateway resource of the sample without a developer:
/// the active projects that the reading account owns, the earliest deadline first, at most ten a tick. An agent
/// created in the administration answers to a technical account with gateway reads, and its daily data
/// schedule names the set as it names one in code. A tick reads the set with that account's delegated gateway
/// read, so it starts the agent on the account's two active projects in their order and never on a project
/// the account's rights do not list, nor on its project on hold. An agent without gateway reads cannot use the
/// set, and the set keeps its versions.
/// </summary>
public sealed class AssistantSubjectSetSamplesTests(AssistantSubjectSetSampleHost host) : IClassFixture<AssistantSubjectSetSampleHost>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private const string AgentId = "spm-417-own-projects";
    private const string ReaderlessAgentId = "spm-417-without-reads";
    private const string SetName = "operations.active-projects";
    private const string ScheduleId = "spm-417-daily-own-projects";

    [Fact]
    public async Task SPM_417_a_data_schedule_starts_only_on_the_projects_its_set_selects_with_the_agents_own_reads()
    {
        await host.BeginTestAsync();
        var account = await host.CreatePersonAsync("app.project.view");
        var now = host.Clock.GetUtcNow();
        var later = await host.CreateProjectAsync("SS-LATER", account, ProjectStatus.Active, now.AddDays(9));
        var sooner = await host.CreateProjectAsync("SS-SOONER", account, ProjectStatus.Active, now.AddDays(3));
        var onHold = await host.CreateProjectAsync("SS-HOLD", account, ProjectStatus.OnHold, now.AddDays(1));
        // The owner's project is active and due first, but the account's rights do not list it.
        var notRead = await host.CreateProjectAsync("SS-OTHER", host.OwnerId, ProjectStatus.Active, now.AddDays(2));
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true, "app.project.view");

        // Code declares the sources; the administration offers what the gateway offers for them.
        var sets = (await administrator.GetFromJsonAsync<NhAssistantSubjectSetsDto>("/api/assistant/admin/subject-sets", Json))!;
        var source = sets.Sources.Single(item => item.Name == SampleSubjectSetsComposition.OwnProjectSource);
        Assert.Equal((ProjectSubjects.Type, "id", SampleSubjectSetsComposition.MaxProjectsPerTick, true), (source.SubjectType, source.IdField, source.MaxSubjectsPerTick, source.Available));
        // The canonical collection contract filters a project's status as an enum with its operators.
        var status = source.FilterFields.Single(field => string.Equals(field.Key, "status", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(nameof(ProjectStatus.Active), status.EnumValues!);
        var equalTo = status.Operators.First();
        var deadline = source.OrderFields.Single(field => string.Equals(field, "deadline", StringComparison.OrdinalIgnoreCase));

        // The administrator composes the set; a field the resource does not offer is refused with its code.
        using (var refused = await administrator.PutAsJsonAsync($"/api/assistant/admin/subject-sets/{SetName}", new NhAssistantSubjectSetRequest(
            "Active projects of the reading account.",
            source.Name,
            [new NhAssistantSubjectSetFilter("budget", ">=", "1")],
            MaxSubjectsPerTick: 10), Json))
        {
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Equal(NhAssistantErrorCodes.SubjectSetFieldInvalid, (await refused.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("code").GetString());
        }
        using (var saved = await administrator.PutAsJsonAsync($"/api/assistant/admin/subject-sets/{SetName}", new NhAssistantSubjectSetRequest(
            "Active projects of the reading account, the earliest deadline first.",
            source.Name,
            [new NhAssistantSubjectSetFilter(status.Key, equalTo, nameof(ProjectStatus.Active))],
            [new NhAssistantSubjectSetOrder(deadline, NhAssistantSubjectSetDirections.Ascending)],
            MaxSubjectsPerTick: 10,
            Reason: "A daily check of the operations account's active projects."), Json))
        {
            Assert.True(saved.StatusCode == HttpStatusCode.OK, await saved.Content.ReadAsStringAsync());
            var set = (await saved.Content.ReadFromJsonAsync<NhAssistantSubjectSetDto>(Json))!;
            Assert.Equal((1, true, ProjectSubjects.Type), (set.Version, set.InEffect, set.SubjectType));
        }

        try
        {
            await using (var scope = host.Services.CreateAsyncScope())
            {
                var configuration = scope.ServiceProvider.GetRequiredService<INhAssistantAgentConfiguration>();
                var actor = host.OwnerId.ToString("D");
                await CreateAgentAsync(configuration, AgentId, actor, new NhAssistantAgentRunSettingsRequest(
                    NhAssistantAccountabilities.ServiceAccount,
                    account.ToString("D"),
                    AllowGatewayReads: true,
                    RuleHandler: SampleProjectPlannerComposition.ProgressNoteRules));
                await CreateAgentAsync(configuration, ReaderlessAgentId, actor, new NhAssistantAgentRunSettingsRequest(
                    NhAssistantAccountabilities.ServiceAccount,
                    account.ToString("D"),
                    RuleHandler: SampleProjectPlannerComposition.ProgressNoteRules));

                // An agent without gateway reads cannot read the set, so it cannot name it.
                var unreadable = await configuration.SaveTriggerAsync(ReaderlessAgentId, ScheduleId + "-refused", Schedule(), actor);
                Assert.Equal(NhAssistantErrorCodes.SubjectSetUnreadable, unreadable.GetResultItems().First().Name);

                // The data schedule names the set as it names one in code, and goes live.
                var trigger = await configuration.SaveTriggerAsync(AgentId, ScheduleId, Schedule(), actor);
                Assert.True(trigger.Success, string.Join(", ", trigger.AllErrorMessages));
                Assert.True((await configuration.SetTriggerShadowAsync(AgentId, ScheduleId, false, actor)).Success);
                Assert.True((await configuration.GetAsync(AgentId))!.DataTriggers.Single().InEffect);
            }

            // One tick: the account's delegated read lists its two active projects, the earliest deadline first.
            host.AdvanceToNextMinute();
            host.Services.GetRequiredService<IRecurringJobManager>().Trigger("nh-assistant-data-trigger-" + ScheduleId);
            var runs = await WaitForRunsAsync(administrator, 2, refusals: host.Refusals);
            Assert.Equal([sooner.ToString("D"), later.ToString("D")], runs.OrderBy(run => run.CreatedAt).Select(run => run.SubjectId));
            Assert.All(runs, run => Assert.Equal(ScheduleId, run.TriggerId));
            Assert.DoesNotContain(runs, run => run.SubjectId == notRead.ToString("D") || run.SubjectId == onHold.ToString("D"));

            // The set keeps its versions, and the administration names the trigger that uses it, which keeps it.
            var versions = (await administrator.GetFromJsonAsync<NhAssistantSubjectSetVersionDto[]>($"/api/assistant/admin/subject-sets/{SetName}/versions", Json))!;
            Assert.Equal(NhAssistantSkillDefinitionStatuses.Live, Assert.Single(versions).Status);
            var used = (await administrator.GetFromJsonAsync<NhAssistantSubjectSetsDto>("/api/assistant/admin/subject-sets", Json))!.Sets.Single(set => set.Name == SetName);
            Assert.Equal(new NhAssistantSubjectSetUseDto(AgentId, ScheduleId), Assert.Single(used.UsedBy));
            // The runs work by the progress note's rules and end before the agent is removed.
            var ended = await WaitForRunsAsync(administrator, 2, run => NhAssistantRunStatuses.IsTerminal(run.Status));
            Assert.All(ended, run => Assert.Equal(NhAssistantRunKinds.Rule, run.Kind));
        }
        finally
        {
            await using var scope = host.Services.CreateAsyncScope();
            var configuration = scope.ServiceProvider.GetRequiredService<INhAssistantAgentConfiguration>();
            var actor = host.OwnerId.ToString("D");
            await configuration.RemoveTriggerAsync(AgentId, ScheduleId, null, actor, cancellationToken: CancellationToken.None);
            await scope.ServiceProvider.GetRequiredService<INhAssistantSubjectSets>().RemoveAsync(SetName, null, actor, cancellationToken: CancellationToken.None);
            foreach (var agentId in new[] { AgentId, ReaderlessAgentId })
            {
                await configuration.RemoveRunSettingsAsync(agentId, null, actor, cancellationToken: CancellationToken.None);
                using var deleted = await administrator.DeleteAsync($"/api/assistant/admin/agents/{agentId}");
            }
        }
    }

    private static NhAssistantDataTriggerRequest Schedule()
    {
        return new NhAssistantDataTriggerRequest(
            NhAssistantDataTriggerSources.Schedule,
            Cron: "0 7 * * *",
            TimeZone: "Europe/Amsterdam",
            SubjectSet: SetName,
            Message: "Note how far the project is.");
    }

    private static async Task CreateAgentAsync(
        INhAssistantAgentConfiguration configuration,
        string agentId,
        string actor,
        NhAssistantAgentRunSettingsRequest runSettings)
    {
        var created = await configuration.CreateAgentAsync(
            new NhAssistantAgentRequest(
                agentId,
                "Own projects check",
                "Notes how far the operations account's active projects are.",
                "Note how far the project is.",
                [SampleAiBridgeComposition.GatewayToolSetId + ".*"],
                NhAiAutonomyLevel.Propose,
                OfferedInChat: false,
                WorksOnSubjectTypes: [ProjectSubjects.Type],
                WorksOnAllSubjects: false),
            actor);
        Assert.True(created.Success, string.Join(", ", created.AllErrorMessages));
        var saved = await configuration.SaveRunSettingsAsync(agentId, runSettings, actor);
        Assert.True(saved.Success, string.Join(", ", saved.AllErrorMessages));
    }

    /// <summary>
    /// The agent's runs once there are <paramref name="count"/> of them and every one is as
    /// <paramref name="ready"/> asks; the bound only matters when the test fails.
    /// </summary>
    private static async Task<IReadOnlyList<NhAssistantRunHistoryDto>> WaitForRunsAsync(
        HttpClient administrator,
        int count,
        Func<NhAssistantRunHistoryDto, bool>? ready = null,
        SubjectSetRefusals? refusals = null)
    {
        var until = DateTimeOffset.UtcNow.AddSeconds(90);
        while (true)
        {
            var runs = (await administrator.GetFromJsonAsync<NhAssistantRunHistoryListDto>($"/api/assistant/admin/agents/{AgentId}/runs?page=1&itemsPerPage=20", Json))!;
            if ((runs.Items.Count >= count && runs.Items.All(run => ready?.Invoke(run) ?? true)) || DateTimeOffset.UtcNow > until)
            {
                Assert.Empty((refusals?.Events ?? []).Select(evt => evt.ResultCode));
                Assert.Equal(count, runs.Items.Count);
                Assert.All(runs.Items, run => Assert.True(ready?.Invoke(run) ?? true, run.Status));
                return runs.Items;
            }

            await Task.Delay(AssistantAgentRunSampleHost.PollInterval);
        }
    }
}

/// <summary>
/// SPM-417: the agent run host with the sources of subject sets, as Program.cs composes them.
/// </summary>
public sealed class AssistantSubjectSetSampleHost(SamplePostgreSqlServer postgreSql) : AssistantAgentRunSampleHost(postgreSql)
{
    /// <summary>The ticks that could not read their subject set, with the refusal's code.</summary>
    public SubjectSetRefusals Refusals { get; } = new();

    protected override void ConfigureAssistant(IServiceCollection services)
    {
        base.ConfigureAssistant(services);
        // The project controller's collections, which Program.cs registers with the sample's core services.
        services.AddScoped<ProjectCollectionSampleService>();
        services.AddSampleSubjectSets();
        services.AddSingleton(Refusals);
        services.AddNewHeapAssistant(assistant => assistant.AddBusinessAuditSink<SubjectSetRefusals>());
    }
}

/// <summary>
/// The audit of the ticks that did not read their subject set (<c>AgentSubjectSetRefused</c>), content-free.
/// </summary>
public sealed class SubjectSetRefusals : INhAssistantBusinessAuditSink
{
    private readonly System.Collections.Concurrent.ConcurrentQueue<NhAssistantAuditEvent> _events = new();

    public IReadOnlyList<NhAssistantAuditEvent> Events => _events.ToArray();

    public ValueTask RecordAsync(NhAssistantAuditEvent evt, CancellationToken ct)
    {
        if (evt.Kind == NhAssistantAuditEventKind.AgentSubjectSetRefused)
        {
            _events.Enqueue(evt);
        }
        return ValueTask.CompletedTask;
    }
}
