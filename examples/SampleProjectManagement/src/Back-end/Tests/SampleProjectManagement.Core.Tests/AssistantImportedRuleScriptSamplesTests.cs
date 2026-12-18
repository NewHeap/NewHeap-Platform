using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NewHeap.Platform.AI.Chat;
using NewHeap.Platform.AI.Chat.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using SampleProjectManagement.Api.Composition;
using SampleProjectManagement.Core.Services;
using SampleProjectManagement.DAL.Entities;
using Xunit;

namespace SampleProjectManagement.Core.Tests;

/// <summary>
/// SPM-428: on an installation without four eyes on rule scripts that turned on <c>ImportAsCandidate()</c>
/// (<see cref="SampleImportedRuleScriptsComposition"/>, AO-18), the rules an agent package brings arrive as
/// candidates. The first version of the triage desk's package creates the desk with its rule script as the
/// candidate of the administrator who imports it, and nothing runs until that administrator sets it live. The
/// next version's changed rules wait as the candidate of the colleague who imports them, while the desk keeps
/// running by the live rules; the preview says so per part, and the package link counts the candidate as the
/// package's version. Set live through the normal flow, the next rules run. The library tests prove the same,
/// with a folder of files and a promoted variant, on SQL Server and PostgreSQL.
/// </summary>
public sealed class AssistantImportedRuleScriptSamplesTests(AssistantImportAsCandidateSampleHost host) : IClassFixture<AssistantImportAsCandidateSampleHost>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private const string AgentId = SampleImportedRuleScriptsComposition.AgentId;
    private const string RuleScript = $"/api/assistant/admin/agents/{AgentId}/rule-script";

    [Fact]
    public async Task SPM_428_an_imported_rule_script_waits_as_the_candidate_of_the_importing_administrator_while_the_live_rules_run()
    {
        await host.BeginTestAsync();
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        using var colleague = host.CreateClient(host.ColleagueId.ToString(), admin: true);
        using var owner = host.CreateClient(host.OwnerId.ToString());
        var project = await host.CreateProjectAsync("TRI", host.OwnerId, ProjectStatus.Active, host.Clock.GetUtcNow().AddDays(20));

        // The first version creates the desk; its rules arrive as the candidate of the administrator who imports it.
        var first = SampleImportedRuleScriptsComposition.Package(1, SampleImportedRuleScriptsComposition.FirstRules);
        var preview = await PostAsync<NhAssistantAgentPackagePreviewDto>(administrator, NhAssistantAgentPackageRoutes.Preview, first);
        var part = Assert.Single(preview.Parts, item => item.Part == NhAssistantPackagePartKinds.RuleScript);
        Assert.Equal((NhAssistantPackagePartOutcomes.Created, true), (part.Outcome, part.AsCandidate));
        await PostAsync<NhAssistantAgentPackageImportDto>(administrator, NhAssistantAgentPackageRoutes.Import, first);
        var rules = await RuleScriptAsync(administrator);
        Assert.Equal(((int?)null, (int?)1, true, false), (rules.LiveVersion, rules.CandidateVersion, rules.Ceiling.ImportAsCandidate, rules.Ceiling.RequireFourEyes));
        Assert.Equal((NhAssistantRuleScriptStatuses.Candidate, host.OwnerId.ToString()), (rules.Versions[0].Status, rules.Versions[0].AuthorActorId));

        // Without four eyes the administrator who read the candidate sets it live, and the desk runs by it.
        await SetLiveAsync(administrator, 1, rules.Revision);
        var firstRun = await StartAndWaitAsync(owner, project, expectedRuns: 1);
        Assert.Equal((NhAssistantRunStatuses.Completed, NhAssistantRunKinds.Rule), (firstRun.Status, firstRun.Kind));
        Assert.EndsWith("Triaged the project by the first rules.", firstRun.Summary, StringComparison.Ordinal);

        // The next version changes the rules: they wait as the candidate of the colleague who imports them.
        var next = SampleImportedRuleScriptsComposition.Package(2, SampleImportedRuleScriptsComposition.NextRules);
        preview = await PostAsync<NhAssistantAgentPackagePreviewDto>(colleague, NhAssistantAgentPackageRoutes.Preview, next);
        part = Assert.Single(preview.Parts, item => item.Part == NhAssistantPackagePartKinds.RuleScript);
        Assert.Equal((NhAssistantPackagePartOutcomes.Changed, true, false), (part.Outcome, part.AsCandidate, part.ChangedLocally));
        var imported = await PostAsync<NhAssistantAgentPackageImportDto>(colleague, NhAssistantAgentPackageRoutes.Import, next);
        Assert.Equal(2, Assert.Single(imported.Parts, item => item.Part == NhAssistantPackagePartKinds.RuleScript).CandidateVersion);
        rules = await RuleScriptAsync(administrator);
        Assert.Equal(((int?)1, (int?)2), (rules.LiveVersion, rules.CandidateVersion));
        var candidate = rules.Versions.Single(version => version.Version == 2);
        Assert.Equal((SampleImportedRuleScriptsComposition.NextRules, host.ColleagueId.ToString()), (candidate.Script, candidate.AuthorActorId));
        // The package link holds the next version, which waits as the candidate: no local change.
        var agents = (await administrator.GetFromJsonAsync<NhAssistantAdminAgentDto[]>("/api/assistant/admin/agents", Json))!;
        var link = agents.Single(agent => agent.Id == AgentId).Package!;
        Assert.Equal((SampleImportedRuleScriptsComposition.PackageId, 2), (link.PackageId, link.PackageVersion));
        Assert.False(link.Parts.Single(item => item.Part == NhAssistantPackagePartKinds.RuleScript).ChangedLocally);

        // The desk keeps running by the live rules until an administrator sets the candidate live.
        var secondRun = await StartAndWaitAsync(owner, project, expectedRuns: 2);
        Assert.EndsWith("Triaged the project by the first rules.", secondRun.Summary, StringComparison.Ordinal);
        await SetLiveAsync(administrator, 2, rules.Revision);
        var thirdRun = await StartAndWaitAsync(owner, project, expectedRuns: 3);
        Assert.EndsWith("Triaged the project by the next rules.", thirdRun.Summary, StringComparison.Ordinal);
    }

    private static async Task<T> PostAsync<T>(HttpClient administrator, string route, NhAssistantAgentPackage package)
    {
        using var response = await administrator.PostAsJsonAsync(
            "/api/assistant/" + route,
            new { package = JsonSerializer.SerializeToElement(package, NhAssistantAgentPackageFormatJsonSerializerContext.Default.NhAssistantAgentPackage) },
            Json);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private static async Task<NhAssistantRuleScriptDto> RuleScriptAsync(HttpClient administrator)
    {
        return (await administrator.GetFromJsonAsync<NhAssistantRuleScriptDto>(RuleScript, Json))!;
    }

    private static async Task SetLiveAsync(HttpClient administrator, int version, int revision)
    {
        using var live = await administrator.PostAsJsonAsync($"{RuleScript}/versions/{version}/live", new NhAssistantRuleScriptChangeRequest(revision, "Read the imported rules."), Json);
        Assert.True(live.StatusCode == HttpStatusCode.OK, await live.Content.ReadAsStringAsync());
    }

    /// <summary>
    /// Starts the triage desk on the project and waits until its newest run ended; the project's thread keeps every
    /// run, so <paramref name="expectedRuns"/> says how many there are by then.
    /// </summary>
    private static async Task<NhAssistantRunDto> StartAndWaitAsync(HttpClient client, Guid projectId, int expectedRuns)
    {
        using var started = await client.PostAsJsonAsync(
            "/api/assistant/threads/start",
            new NhAssistantStartAgentRequest(AgentId, ProjectSubjects.Type, projectId.ToString("D"), "Triage the project."),
            Json);
        Assert.True(started.StatusCode == HttpStatusCode.Accepted, await started.Content.ReadAsStringAsync());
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

        throw new TimeoutException($"The triage desk's run on project {projectId} did not end within 90 s; it has {runs.Length} runs.");
    }
}

/// <summary>
/// SPM-428: the agent run host of Program.cs's agents on an installation without four eyes on rule scripts, whose
/// ceiling imports rule scripts as candidates (<see cref="SampleImportedRuleScriptsComposition"/>).
/// </summary>
public sealed class AssistantImportAsCandidateSampleHost(SamplePostgreSqlServer postgreSql) : AssistantAgentRunSampleHost(postgreSql)
{
    protected override void ConfigureAssistant(IServiceCollection services)
    {
        base.ConfigureAssistant(services);
        services.AddSampleImportedRuleScripts();
    }
}
