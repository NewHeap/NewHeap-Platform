using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NewHeap.Platform.AI.Chat;
using NewHeap.Platform.AI.Chat.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.Entities;
using SampleProjectManagement.Api.Composition;
using SampleProjectManagement.Api.Services;
using SampleProjectManagement.Core.Services;
using SampleProjectManagement.DAL;
using SampleProjectManagement.DAL.Entities;
using Xunit;

namespace SampleProjectManagement.Core.Tests;

/// <summary>
/// SPM-409 to SPM-411 and SPM-413: the task keeper runs routine work without approval within bounds. Its rule script
/// ticks off a project's routine tasks once its switch went through shadow, and a new live script puts the
/// switch back in shadow (SPM-409). The follow-up it asks for is a tool the sample executes itself: a live
/// switch approves it in place of a person and the planning desk records the switch as evidence and reports
/// back (SPM-410). The daily maximum turns the next call into a proposal, repeated refusals of the desk return
/// the switch to shadow, and with the installation's setting on <c>ShadowOnly</c> nothing runs alone (SPM-411).
/// The administration's "Ran on its own" reads what the keeper ran with the switch version that let it run
/// (SPM-413). The tests share one host, and each sets the switches it needs from where the one before left them.
/// </summary>
public sealed class AssistantWithoutApprovalBoundsSamplesTests(AssistantRoutineTaskSampleHost host)
    : IClassFixture<AssistantRoutineTaskSampleHost>, IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private const string AgentId = SampleRoutineTasksComposition.AgentId;
    private const string Complete = ProjectTaskAiTools.CompleteToolId;
    private const string FollowUp = ProjectRoutineTaskAiTools.ScheduleFollowUpToolId;
    private const string Administrator = "spm-routine-admin";

    public async ValueTask InitializeAsync()
    {
        await host.BeginTestAsync();
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task SPM_409_a_rule_script_ticks_off_a_routine_task_alone_after_shadow_and_a_new_live_script_falls_back_to_shadow()
    {
        var audit = host.Services.GetRequiredService<SampleAssistantAuditLog>();
        await SaveScriptAsync(SampleRoutineTasksComposition.RoutineScript);
        await SwitchAsync(FollowUp, NhAssistantWithoutApprovalModes.Off);

        // In shadow the keeper's write still waits for a project approver, marked as one that would have run.
        await SwitchAsync(Complete, NhAssistantWithoutApprovalModes.Shadow);
        var (shadowProject, shadowTask) = await ProjectWithRoutineTaskAsync("SHADOW-ROUTINE");
        var shadowRun = await RunKeeperAsync(shadowProject);
        Assert.False(await IsCompletedAsync(shadowTask));
        var waiting = Assert.Single(await ProposalsAsync(shadowRun), proposal => proposal.ToolId == Complete);
        Assert.Contains(audit.Events, evt => evt.Kind == NhAssistantAuditEventKind.AgentProposalWouldRunWithoutApproval && evt.ApprovalId == waiting.ApprovalId);

        // Live, the script ticks the task off itself, audited as run without approval with the switch's version.
        var live = await SwitchAsync(Complete, NhAssistantWithoutApprovalModes.Live);
        var (liveProject, liveTask) = await ProjectWithRoutineTaskAsync("LIVE-ROUTINE");
        var liveRun = await RunKeeperAsync(liveProject);
        Assert.True(await IsCompletedAsync(liveTask));
        Assert.DoesNotContain(await ProposalsAsync(liveRun), proposal => proposal.ToolId == Complete);
        Assert.Contains(audit.Events, evt => evt.Kind == NhAssistantAuditEventKind.AgentToolRanWithoutApproval
            && evt.ToolId == Complete
            && evt.WithoutApprovalVersion == live.Version);
        // A dry run of the live script says which writes would run without approval.
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var ruleScripts = scope.ServiceProvider.GetRequiredService<INhAssistantRuleScripts>();
            var current = (await ruleScripts.GetAsync(AgentId, null))!;
            var (dryProject, _) = await ProjectWithRoutineTaskAsync("DRY-ROUTINE");
            var dryRun = await ruleScripts.DryRunAsync(
                AgentId,
                null,
                current.LiveVersion!.Value,
                new NhAssistantRuleScriptDryRunRequest([new NhAssistantRuleScriptSubjectDto(ProjectSubjects.Type, ProjectSubjects.IdOf(dryProject))]),
                new NhAssistantRuleScriptAuthor(Administrator));
            var write = Assert.Single(Assert.Single(dryRun.Data!.Subjects).Writes, item => item.ToolId == Complete);
            Assert.Equal(NhAssistantRuleScriptWouldOutcomes.RunWithoutApproval, write.Outcome);
        }

        // A new live version: the switch reads as shadow with scriptChanged, so new code earns the trust again.
        await SaveScriptAsync(SampleRoutineTasksComposition.RoutineScript + "\n// Reviewed for the new quarter.");
        var changed = await ToolAsync(Complete);
        Assert.Equal((NhAssistantWithoutApprovalModes.Shadow, NhAssistantWithoutApprovalModes.Live, true), (changed.Mode, changed.SetMode, changed.ScriptChanged));
        var (changedProject, changedTask) = await ProjectWithRoutineTaskAsync("CHANGED-ROUTINE");
        var changedRun = await RunKeeperAsync(changedProject);
        Assert.False(await IsCompletedAsync(changedTask));
        Assert.Single(await ProposalsAsync(changedRun), proposal => proposal.ToolId == Complete);
    }

    [Fact]
    public async Task SPM_410_a_tool_the_sample_executes_itself_runs_alone_and_reports_back_with_the_switch_as_evidence()
    {
        var audit = host.Services.GetRequiredService<SampleAssistantAuditLog>();
        var desk = host.Services.GetRequiredService<SampleRoutinePlanningDesk>();
        await SaveScriptAsync(SampleRoutineTasksComposition.RoutineScript);
        await SwitchAsync(Complete, NhAssistantWithoutApprovalModes.Live, maxRunsPerDay: 0);
        var followUp = await SwitchAsync(FollowUp, NhAssistantWithoutApprovalModes.Live);
        Assert.True(followUp.ExecutedByApplication);
        Assert.True(followUp.Applies);

        var (project, task) = await ProjectWithRoutineTaskAsync("FOLLOW-UP");
        var run = await RunKeeperAsync(project);

        // The switch approved the follow-up in place of a person; nothing waits for anyone.
        Assert.True(await IsCompletedAsync(task));
        var approved = Assert.Single(audit.Events, evt => evt.Kind == NhAssistantAuditEventKind.AgentProposalApprovedWithoutApproval
            && evt.ConversationId == run.ConversationId);
        Assert.Equal(followUp.Version, approved.WithoutApprovalVersion);
        // The planning desk got it with the switch as evidence, scheduled the next occurrence and reported back.
        var record = await WaitForAsync(() => desk.Records.SingleOrDefault(item => item.ApprovalId == approved.ApprovalId), "the planning desk's follow-up");
        Assert.Equal(SampleRoutinePlanningDesk.ScheduledCode, record.Code);
        Assert.Equal("assistant-system", record.DecidedBy);
        var evidence = record.WithoutApproval!;
        Assert.Equal((followUp.Version, Administrator, NhAssistantWithoutApprovalSources.RuleScript), (evidence.SwitchVersion, evidence.SwitchedBy, evidence.Source));
        Assert.False(string.IsNullOrEmpty(evidence.RuleScriptHash));
        Assert.Equal(2, await RoutineTasksAsync(project));
        var proposal = await WaitForAsync(
            async () => (await ProposalsAsync(run)).SingleOrDefault(item => item.ApprovalId == approved.ApprovalId && item.Status == NhAssistantApprovalStatuses.Executed),
            "the executed follow-up");
        Assert.Equal(FollowUp, proposal.ToolId);
    }

    [Fact]
    public async Task SPM_411_the_daily_maximum_turns_the_next_call_into_a_proposal_failures_return_the_switch_to_shadow_and_shadow_only_runs_nothing_alone()
    {
        var audit = host.Services.GetRequiredService<SampleAssistantAuditLog>();
        await SaveScriptAsync(SampleRoutineTasksComposition.RoutineScript);
        await SwitchAsync(FollowUp, NhAssistantWithoutApprovalModes.Off);

        // The administrator allows one more completion today than ran so far: the next round's completion
        // becomes the proposal it would have been, saying why.
        var current = await ToolAsync(Complete);
        Assert.Equal(SampleRoutineTasksComposition.MaxRunsPerDay, (await ListAsync()).Setting.MaxRunsPerDay);
        await SwitchAsync(Complete, NhAssistantWithoutApprovalModes.Live, maxRunsPerDay: current.RunsToday + 1);
        var (lastProject, lastTask) = await ProjectWithRoutineTaskAsync("LAST-TODAY");
        await RunKeeperAsync(lastProject);
        Assert.True(await IsCompletedAsync(lastTask));
        var (heldProject, heldTask) = await ProjectWithRoutineTaskAsync("HELD");
        var heldRun = await RunKeeperAsync(heldProject);
        Assert.False(await IsCompletedAsync(heldTask));
        var held = Assert.Single(audit.Events, evt => evt.Kind == NhAssistantAuditEventKind.AgentToolWithoutApprovalHeld
            && evt.ConversationId == heldRun.ConversationId);
        Assert.Equal("assistant-without-approval-daily-maximum", held.ResultCode);
        Assert.Contains(await ProposalsAsync(heldRun), proposal => proposal.ApprovalId == held.ApprovalId && proposal.Status == NhAssistantApprovalStatuses.Pending);
        // Never above the application's maximum.
        using (var administrator = host.CreateClient(Administrator, admin: true))
        {
            using var tooHigh = await administrator.PutAsync(
                $"/api/assistant/admin/agents/{AgentId}/tools/{Complete}/without-approval",
                AssistantSampleHost.Json(new { mode = "live", expectedVersion = (await ToolAsync(Complete)).Version, maxRunsPerDay = SampleRoutineTasksComposition.MaxRunsPerDay + 1 }));
            Assert.Equal(HttpStatusCode.BadRequest, tooHigh.StatusCode);
        }

        // Three refusals of the planning desk within a day return the follow-up's switch to shadow, by the platform.
        await SwitchAsync(Complete, NhAssistantWithoutApprovalModes.Live, maxRunsPerDay: 0);
        var followUp = await SwitchAsync(FollowUp, NhAssistantWithoutApprovalModes.Live);
        var onHold = await host.CreateProjectAsync("ON-HOLD", host.OwnerId, ProjectStatus.OnHold);
        await host.AddMemberAsync(onHold, host.ColleagueId, ProjectMemberRole.Approver);
        for (var index = 0; index < SampleRoutineTasksComposition.FallbackAfterFailures; index++)
        {
            await host.CreateTaskAsync(onHold, $"{ProjectRoutineTaskAiTools.RoutinePrefix} status note {index + 1}");
        }
        // One routine task per round: three rounds, each ticking one off and asking for its follow-up.
        for (var round = 0; round < SampleRoutineTasksComposition.FallbackAfterFailures; round++)
        {
            await RunKeeperAsync(onHold);
        }
        var fellBack = await WaitForAsync(
            async () => await ToolAsync(FollowUp) is { ReasonCode: NhAssistantWithoutApprovalReasons.RepeatedFailures } tool ? tool : null,
            "the follow-up's fallback to shadow");
        Assert.Equal((NhAssistantWithoutApprovalModes.Shadow, followUp.Version + 1, "assistant-system"), (fellBack.Mode, fellBack.Version, fellBack.ChangedBy));
        Assert.Contains(audit.Events, evt => evt.Kind == NhAssistantAuditEventKind.AgentToolWithoutApprovalFellBack
            && evt.ToolId == FollowUp
            && evt.WithoutApprovalVersion == fellBack.Version);
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var report = (await scope.ServiceProvider.GetRequiredService<INhAssistantWithoutApprovalReport>().GetAsync(
                new NhAssistantWithoutApprovalReportQuery { AgentId = AgentId, ToolId = FollowUp })).Data!;
            Assert.Contains(report.Fallbacks, item => item.Version == fellBack.Version && item.LiveVersion == followUp.Version);
            Assert.Equal(
                SampleRoutineTasksComposition.FallbackAfterFailures,
                report.Runs.Count(item => item.SwitchVersion == followUp.Version && item.Outcome == NhAssistantWithoutApprovalOutcomes.Failed));
        }

        // With the installation's setting on ShadowOnly nothing runs alone, whatever the switches say.
        var configuration = (IConfigurationRoot)host.Services.GetRequiredService<IConfiguration>();
        try
        {
            configuration["NewHeap:AI:Assistant:WithoutApproval:Mode"] = "ShadowOnly";
            configuration.Reload();
            var shadowOnly = await ToolAsync(Complete);
            Assert.Equal((NhAssistantWithoutApprovalModes.Shadow, NhAssistantWithoutApprovalModes.Live), (shadowOnly.Mode, shadowOnly.SetMode));
            Assert.Equal(NhAssistantWithoutApprovalSettings.ShadowOnly, (await ListAsync()).Setting.Mode);
            var (shadowOnlyProject, shadowOnlyTask) = await ProjectWithRoutineTaskAsync("SHADOW-ONLY");
            var shadowOnlyRun = await RunKeeperAsync(shadowOnlyProject);
            Assert.False(await IsCompletedAsync(shadowOnlyTask));
            Assert.Single(await ProposalsAsync(shadowOnlyRun), proposal => proposal.ToolId == Complete);
        }
        finally
        {
            configuration["NewHeap:AI:Assistant:WithoutApproval:Mode"] = "Allowed";
            configuration.Reload();
        }
    }

    [Fact]
    public async Task SPM_413_the_administration_reads_what_the_keeper_ran_on_its_own_with_the_switch_version_that_let_it_run()
    {
        await SaveScriptAsync(SampleRoutineTasksComposition.RoutineScript);
        await SwitchAsync(FollowUp, NhAssistantWithoutApprovalModes.Off);
        var live = await SwitchAsync(Complete, NhAssistantWithoutApprovalModes.Live, maxRunsPerDay: 0);
        var (project, task) = await ProjectWithRoutineTaskAsync("RAN-ON-ITS-OWN");
        var run = await RunKeeperAsync(project);
        Assert.True(await IsCompletedAsync(task));

        // The administration's "Ran on its own" reads the keeper's run with the switch version that let it run,
        // its source, its outcome and the run and conversation to open it with.
        using var administrator = host.CreateClient(Administrator, admin: true);
        var report = (await administrator.GetFromJsonAsync<NhAssistantWithoutApprovalReportDto>(
            $"{ReportRoute}?agentId={AgentId}&toolId={Complete}",
            Json))!;
        var ran = Assert.Single(report.Runs, item => item.ConversationId == run.ConversationId);
        Assert.Equal(
            (live.Version, NhAssistantWithoutApprovalSources.RuleScript, NhAssistantWithoutApprovalOutcomes.Succeeded, (Guid?)run.Id),
            (ran.SwitchVersion, ran.Source, ran.Outcome, ran.RunId));
        Assert.False(string.IsNullOrEmpty(ran.RuleScriptHash));
        Assert.Contains(report.Days, day => day.ToolId == Complete && day.Day == ran.Day && day.Succeeded >= 1);
        Assert.Contains(report.Switches, item => item.ToolId == Complete && item.Version == live.Version && item.SetMode == NhAssistantWithoutApprovalModes.Live);
        Assert.Equal(
            (NhAssistantWithoutApprovalSettings.Allowed, SampleRoutineTasksComposition.MaxRunsPerDay, SampleRoutineTasksComposition.FallbackAfterFailures),
            (report.Setting.Mode, report.Setting.MaxRunsPerDay, report.Setting.FallbackAfterFailures));

        // Only the administration reads it, and a refused filter answers 400 as the runs view does.
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        using var forbidden = await colleague.GetAsync(ReportRoute);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        using var refused = await administrator.GetAsync($"{ReportRoute}?maxRuns=0");
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
    }

    private const string ReportRoute = "/api/assistant/admin/without-approval/report";

    private async Task<(Guid Project, Guid Task)> ProjectWithRoutineTaskAsync(string key)
    {
        var project = await host.CreateProjectAsync(key, host.OwnerId, ProjectStatus.Active);
        await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
        var task = await host.CreateTaskAsync(project, ProjectRoutineTaskAiTools.RoutinePrefix + " weekly status note");
        return (project, task);
    }

    /// <summary>Starts the keeper's evening round on the project and waits until the run ended.</summary>
    private async Task<NhAssistantRunDto> RunKeeperAsync(Guid project)
    {
        NhAssistantTriggerReceipt started;
        await using (var scope = host.Services.CreateAsyncScope())
        {
            started = await scope.ServiceProvider.GetRequiredService<INhAssistantAgentTriggers>().StartAsync(
                AgentId,
                ProjectSubjects.For(project),
                host.OwnerId.ToString("D"),
                $"Evening round: tick off the routine tasks of project {project:D}.");
        }
        Assert.NotEqual(NhAssistantTriggerOutcomes.Rejected, started.Outcome);
        using var approver = host.CreateClient(host.ColleagueId.ToString());
        return await WaitForAsync(
            async () => (await approver.GetFromJsonAsync<NhAssistantRunListDto>($"/api/assistant/threads/{started.ConversationId}/runs", Json))?.Items
                .FirstOrDefault(run => run.Id == started.RunId && NhAssistantRunStatuses.IsTerminal(run.Status)),
            "the keeper's run");
    }

    private async Task<NhAssistantProposalDto[]> ProposalsAsync(NhAssistantRunDto run)
    {
        using var approver = host.CreateClient(host.ColleagueId.ToString());
        return (await approver.GetFromJsonAsync<NhAssistantProposalDto[]>($"/api/assistant/threads/{run.ConversationId}/proposals", Json))!;
    }

    private async Task SaveScriptAsync(string script)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var ruleScripts = scope.ServiceProvider.GetRequiredService<INhAssistantRuleScripts>();
        var current = (await ruleScripts.GetAsync(AgentId, null))!;
        var saved = await ruleScripts.SaveAsync(
            AgentId,
            null,
            new NhAssistantRuleScriptSaveRequest(script, [Complete, FollowUp], current.Revision, "Routine tasks of the evening round.", Live: true),
            new NhAssistantRuleScriptAuthor(Administrator));
        Assert.True(saved.Success, string.Join(",", saved.GetResultItems().Select(item => item.Name)));
    }

    /// <summary>
    /// Puts the keeper's switch for the tool in <paramref name="mode"/> from wherever it is, through shadow
    /// before live, as an administrator does; <paramref name="maxRunsPerDay"/> 0 removes the maximum.
    /// </summary>
    private async Task<NhAssistantWithoutApprovalSwitchDto> SwitchAsync(string toolId, string mode, int? maxRunsPerDay = null)
    {
        var current = await ToolAsync(toolId);
        if (mode == NhAssistantWithoutApprovalModes.Live && current.Mode != NhAssistantWithoutApprovalModes.Shadow && current.Mode != NhAssistantWithoutApprovalModes.Live)
        {
            current = await SetAsync(toolId, NhAssistantWithoutApprovalModes.Shadow, current.Version, null);
        }

        return await SetAsync(toolId, mode, current.Version, maxRunsPerDay);
    }

    private async Task<NhAssistantWithoutApprovalSwitchDto> SetAsync(string toolId, string mode, int expectedVersion, int? maxRunsPerDay)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var set = await scope.ServiceProvider.GetRequiredService<INhAssistantWithoutApprovalSwitches>().SetAsync(
            AgentId,
            toolId,
            new NhAssistantWithoutApprovalRequest(mode, expectedVersion, "Routine work of the evening round.") { MaxRunsPerDay = maxRunsPerDay },
            Administrator);
        Assert.True(set.Success, string.Join(",", set.GetResultItems().Select(item => item.Name)));
        return set.Data!;
    }

    private async Task<NhAssistantWithoutApprovalListDto> ListAsync()
    {
        using var administrator = host.CreateClient(Administrator, admin: true);
        return (await administrator.GetFromJsonAsync<NhAssistantWithoutApprovalListDto>($"/api/assistant/admin/agents/{AgentId}/without-approval", Json))!;
    }

    private async Task<NhAssistantWithoutApprovalSwitchDto> ToolAsync(string toolId)
    {
        return Assert.Single((await ListAsync()).Tools, tool => tool.ToolId == toolId);
    }

    private async Task<bool> IsCompletedAsync(Guid taskId)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<SampleProjectManagementDbContext>().ProjectTasks
            .AsNoTracking()
            .Where(item => item.Id == taskId)
            .Select(item => item.IsCompleted)
            .SingleAsync();
    }

    private async Task<int> RoutineTasksAsync(Guid projectId)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<SampleProjectManagementDbContext>().ProjectTasks
            .AsNoTracking()
            .CountAsync(item => item.ProjectId == projectId && item.Title.StartsWith(ProjectRoutineTaskAiTools.RoutinePrefix));
    }

    private static Task<T> WaitForAsync<T>(Func<T?> find, string what)
        where T : class
    {
        return WaitForAsync(() => Task.FromResult(find()), what);
    }

    private static async Task<T> WaitForAsync<T>(Func<Task<T?>> find, string what)
        where T : class
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(90);
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (await find() is { } found)
            {
                return found;
            }

            await Task.Delay(AssistantAgentRunSampleHost.PollInterval);
        }

        throw new TimeoutException($"Waited 90 s for {what}.");
    }
}

/// <summary>
/// SPM-409 to SPM-411: the agent-runs host with the task keeper of Program.cs.
/// </summary>
public class AssistantRoutineTaskSampleHost(SamplePostgreSqlServer postgreSql) : AssistantAgentRunSampleHost(postgreSql)
{
    protected override void ConfigureAssistant(IServiceCollection services)
    {
        base.ConfigureAssistant(services);
        services.AddSampleRoutineTasks();
    }
}
