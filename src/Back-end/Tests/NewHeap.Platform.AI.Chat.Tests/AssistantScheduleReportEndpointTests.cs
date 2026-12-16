using System.Net;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NewHeap.Platform.AI.AspNet;
using NewHeap.Platform.AI.Chat.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Tests.Infrastructure;
using NewHeap.Platform.AI.Test;
using Xunit;

namespace NewHeap.Platform.AI.Chat.Tests;

/// <summary>
/// AO-12, the view "Schedule" over HTTP: <c>GET admin/schedule</c> answers only an administrator and lists every
/// trigger in effect, in code and defined as data, with its next tick on the application's clock in its time
/// zone, whether its runs work live or in shadow and why, a candidate version marked, what keeps it from firing
/// and the last run it started; it narrows to an agent, a source and a mode within a bound, and refuses a filter
/// with 400 <c>assistant-run-filter-invalid</c>. The last runs are read with a query of their own, so the main
/// test runs on both providers.
/// </summary>
public sealed class AssistantScheduleReportEndpointTests(AssistantDatabaseFixture database) : IClassFixture<AssistantDatabaseFixture>
{
    private const string AgentId = "project-assistant";
    private const string ManagerId = "project-manager";
    private const string WeeklyReview = "weekly-review";
    private const string MorningCount = "morning-count";
    private const string ProjectChangedTrigger = "project-changed";
    private const string ManagerReview = "manager-review";
    private const string ReviewBoard = "review-board";
    private const string MonthlyReview = "monthly-review";
    private const string DataEventTrigger = "project-change-data";
    private const string Administrator = "admin-1";
    private const string Route = "/api/assistant/admin/schedule";

    /// <summary>A Wednesday at 08:00 UTC, 09:00 in Amsterdam.</summary>
    private static readonly DateTimeOffset Start = new(2026, 12, 16, 8, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task Only_an_administrator_reads_every_trigger_with_its_next_tick_mode_state_and_last_run(AssistantTestProvider provider)
    {
        var clock = new AssistantTestClock(Start);
        await using var app = await StartAsync(provider, clock);
        var (weekly, monthly, candidate) = await SeedAsync(app);
        using var user = app.CreateClient();
        using var admin = app.CreateClient(Administrator, admin: true);

        // A person without the administration policy reads nothing.
        using var forbidden = await user.GetAsync(Route);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal("assistant-forbidden", (await ReadJsonAsync(forbidden)).GetProperty("code").GetString());

        // The administrator reads what the report answers for the same query, to the character.
        using var all = await admin.GetAsync(Route);
        Assert.Equal(HttpStatusCode.OK, all.StatusCode);
        Assert.Equal(await ReportJsonAsync(app, new NhAssistantScheduleReportQuery()), await all.Content.ReadAsStringAsync());
        var body = await ReadJsonAsync(all);
        Assert.Equal((Start, false, true, 8, 0), (
            body.GetProperty("now").GetDateTimeOffset(),
            body.GetProperty("runsSchedules").GetBoolean(),
            body.GetProperty("agentWork").GetBoolean(),
            body.GetProperty("total").GetInt32(),
            body.GetProperty("outOfEffect").GetInt32()));

        // Schedules first by their next tick, in their own time zone, then events and webhooks by agent and id.
        var triggers = body.GetProperty("triggers").EnumerateArray().ToArray();
        Assert.Equal(
            [
                (MorningCount, false), (WeeklyReview, false), (MonthlyReview, true), (MonthlyReview, false),
                (DataEventTrigger, false), (ProjectChangedTrigger, false), (ManagerReview, false), (ReviewBoard, false)
            ],
            triggers.Select(item => (item.GetProperty("triggerId").GetString()!, item.GetProperty("candidate").GetBoolean())).ToArray());
        var morning = triggers[0];
        Assert.Equal(("schedule", "code", "30 9 * * *", "Europe/Amsterdam", "nh-system"), (
            morning.GetProperty("source").GetString(),
            morning.GetProperty("origin").GetString(),
            morning.GetProperty("cron").GetString(),
            morning.GetProperty("timeZone").GetString(),
            morning.GetProperty("subjectType").GetString()));
        Assert.Equal(new DateTimeOffset(2026, 12, 16, 8, 30, 0, TimeSpan.Zero), morning.GetProperty("nextTick").GetDateTimeOffset());
        Assert.Equal(JsonValueKind.Null, morning.GetProperty("lastRun").ValueKind);

        // The weekly review's last run failed; its subjects are read in code, so it names no set.
        var weeklyRow = triggers[1];
        Assert.Equal(new DateTimeOffset(2026, 12, 21, 7, 0, 0, TimeSpan.Zero), weeklyRow.GetProperty("nextTick").GetDateTimeOffset());
        Assert.Equal(JsonValueKind.Null, weeklyRow.GetProperty("subjectSet").ValueKind);
        var weeklyRun = weeklyRow.GetProperty("lastRun");
        Assert.Contains(weeklyRun.GetProperty("runId").GetGuid(), weekly);
        Assert.Equal((NhAssistantRunStatuses.Failed, "assistant-model-unavailable", "project", false), (
            weeklyRun.GetProperty("status").GetString(),
            weeklyRun.GetProperty("failureCode").GetString(),
            weeklyRun.GetProperty("subjectType").GetString(),
            weeklyRun.GetProperty("shadow").GetBoolean()));

        // The data schedule is live with a candidate next to it; each has the last run of its own version.
        var candidateRow = triggers[2];
        Assert.Equal(("data", 2, true, "candidate", "later-projects"), (
            candidateRow.GetProperty("origin").GetString(),
            candidateRow.GetProperty("version").GetInt32(),
            candidateRow.GetProperty("shadow").GetBoolean(),
            candidateRow.GetProperty("shadowReason").GetString(),
            candidateRow.GetProperty("subjectSet").GetString()));
        Assert.Equal(new DateTimeOffset(2027, 1, 1, 6, 0, 0, TimeSpan.Zero), candidateRow.GetProperty("nextTick").GetDateTimeOffset());
        Assert.Equal((candidate, 2, true), (
            candidateRow.GetProperty("lastRun").GetProperty("runId").GetGuid(),
            candidateRow.GetProperty("lastRun").GetProperty("triggerVersion").GetInt32(),
            candidateRow.GetProperty("lastRun").GetProperty("shadow").GetBoolean()));
        var monthlyRow = triggers[3];
        Assert.Equal((1, false, JsonValueKind.Null), (
            monthlyRow.GetProperty("version").GetInt32(),
            monthlyRow.GetProperty("shadow").GetBoolean(),
            monthlyRow.GetProperty("shadowReason").ValueKind));
        Assert.Equal(new DateTimeOffset(2027, 1, 1, 7, 0, 0, TimeSpan.Zero), monthlyRow.GetProperty("nextTick").GetDateTimeOffset());
        Assert.Equal((monthly, 1, false), (
            monthlyRow.GetProperty("lastRun").GetProperty("runId").GetGuid(),
            monthlyRow.GetProperty("lastRun").GetProperty("triggerVersion").GetInt32(),
            monthlyRow.GetProperty("lastRun").GetProperty("shadow").GetBoolean()));

        // Events by the name they are registered under, a new data trigger in shadow, and the stopped agent's
        // trigger kept from firing.
        Assert.Equal(("project.changed", true, "trigger", JsonValueKind.Null), (
            triggers[4].GetProperty("event").GetString(),
            triggers[4].GetProperty("shadow").GetBoolean(),
            triggers[4].GetProperty("shadowReason").GetString(),
            triggers[4].GetProperty("nextTick").ValueKind));
        Assert.Equal(("project.changed", "code", JsonValueKind.Null), (
            triggers[5].GetProperty("event").GetString(),
            triggers[5].GetProperty("origin").GetString(),
            triggers[5].GetProperty("blockedBy").ValueKind));
        Assert.Equal((ManagerId, NhAssistantScheduleBlocks.AgentStopped), (
            triggers[6].GetProperty("agentId").GetString(),
            triggers[6].GetProperty("blockedBy").GetString()));
        Assert.Equal(("webhook", "triggers/" + ReviewBoard), (
            triggers[7].GetProperty("source").GetString(),
            triggers[7].GetProperty("webhookPath").GetString()));

        // An agent, a source and a mode narrow it, maxTriggers bounds it with the total, and a source nothing
        // uses lists nothing rather than being refused.
        Assert.Equal([ManagerReview], await TriggerIdsAsync(admin, $"?agentId={ManagerId}"));
        Assert.Equal([MorningCount, WeeklyReview, MonthlyReview, MonthlyReview], await TriggerIdsAsync(admin, "?source=schedule"));
        Assert.Equal([MonthlyReview, DataEventTrigger], await TriggerIdsAsync(admin, "?mode=shadow"));
        Assert.Equal(6, (await TriggerIdsAsync(admin, "?mode=live")).Length);
        Assert.Empty(await TriggerIdsAsync(admin, "?source=carrier-pigeon"));
        using (var bounded = await admin.GetAsync(Route + "?maxTriggers=1"))
        {
            var first = await ReadJsonAsync(bounded);
            Assert.Equal((8, MorningCount), (first.GetProperty("total").GetInt32(), Assert.Single(first.GetProperty("triggers").EnumerateArray()).GetProperty("triggerId").GetString()));
        }

        // Refused filters answer 400 with every refused parameter at once, as the runs view does.
        using var refused = await admin.GetAsync($"{Route}?agentId={new string('a', 129)}&source={new string('s', 33)}&mode=paused&maxTriggers=0");
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        var errors = await ReadJsonAsync(refused);
        Assert.Equal(NhAssistantErrorCodes.RunFilterInvalid, errors.GetProperty("code").GetString());
        Assert.Equal(
            ["agentId", "maxTriggers", "mode", "source"],
            errors.GetProperty("errors").EnumerateObject().Select(field => field.Name).Order(StringComparer.Ordinal).ToArray());
        using var tooMany = await admin.GetAsync(Route + "?maxTriggers=1001");
        Assert.Equal(["maxTriggers"], (await ReadJsonAsync(tooMany)).GetProperty("errors").EnumerateObject().Select(field => field.Name).ToArray());

        // A paused agent keeps every trigger of its own from firing, and the next tick follows the clock.
        await using (var scope = app.Services.CreateAsyncScope())
        {
            Assert.True((await scope.ServiceProvider.GetRequiredService<INhAssistantAgentControl>().PauseAsync(AgentId, Administrator)).Success);
        }
        clock.Advance(TimeSpan.FromHours(1));
        using var later = await admin.GetAsync($"{Route}?agentId={AgentId}");
        var paused = (await ReadJsonAsync(later)).GetProperty("triggers").EnumerateArray().ToArray();
        Assert.All(paused, item => Assert.Equal(NhAssistantScheduleBlocks.AgentPaused, item.GetProperty("blockedBy").GetString()));
        var nextMorning = Assert.Single(paused, item => item.GetProperty("triggerId").GetString() == MorningCount);
        Assert.Equal(new DateTimeOffset(2026, 12, 17, 8, 30, 0, TimeSpan.Zero), nextMorning.GetProperty("nextTick").GetDateTimeOffset());
    }

    [Fact]
    public async Task With_agent_work_off_on_the_host_every_trigger_is_kept_from_firing()
    {
        await using var app = await StartAsync(AssistantTestProvider.PostgreSql, new AssistantTestClock(Start), agentWork: false);
        using var admin = app.CreateClient(Administrator, admin: true);

        using var response = await admin.GetAsync(Route);
        var body = await ReadJsonAsync(response);
        Assert.False(body.GetProperty("agentWork").GetBoolean());
        var triggers = body.GetProperty("triggers").EnumerateArray().ToArray();
        Assert.Equal(5, triggers.Length);
        Assert.All(triggers, item => Assert.Equal(NhAssistantScheduleBlocks.AgentWorkOff, item.GetProperty("blockedBy").GetString()));
    }

    private Task<AssistantWebApplication> StartAsync(AssistantTestProvider provider, TimeProvider clock, bool agentWork = true)
    {
        return AssistantWebApplication.StartAsync(
            database,
            new NhAiScriptedChatClient(),
            configure: services =>
            {
                services.AddSingleton(clock);
                services.AddSingleton(new TestSubjects());
                services.AddSingleton<RecordingOperations>();
                services.AddSingleton(serviceProvider => serviceProvider.GetRequiredService<RecordingOperations>().Service);
                services.Replace(ServiceDescriptor.Singleton<INhAiPrincipalFactory, TestPrincipalFactory>());
                // A host next to the one whose Hangfire server runs the schedules: it knows them and registers no job.
                services.Configure<NhAssistantOptions>(options =>
                {
                    options.RunSchedules = false;
                    options.AgentWork = agentWork;
                });
                // Runs are recorded, not executed: the startup check would require their background operations.
                services.Remove(services.Single(descriptor => descriptor.ImplementationType == typeof(NhAssistantStartupValidator)));
            },
            assistantBuilder: assistant => assistant
                .AddSubjectType<TestSubjectResolver>()
                .AddSubjectSet("later-projects", "Two projects for the monthly review", LaterProjectsAsync)
                .AddTriggerEvent<ProjectChanged>("project.changed", evt => evt
                    .Description("A project changed.")
                    .Subject(change => new NhAiSubjectRef("project", change.ProjectId.ToString("N")))
                    .Message(change => change.Change))
                .ConfigureAgent(AgentId, run => run.WorksOn("project").WorksOnApplication())
                .ConfigureAgent(ManagerId, run => run.WorksOn("project"))
                .AddScheduledTrigger(WeeklyReview, schedule => schedule
                    .StartAgent(AgentId)
                    .Cron("0 7 * * 1")
                    .Subjects(WeeklyProjectsAsync)
                    .Message(tick => "Weekly review of " + tick.Subject.Id + "."))
                .AddScheduledTrigger(MorningCount, schedule => schedule
                    .StartAgent(AgentId)
                    .Cron("30 9 * * *", TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam"))
                    .Message(_ => "Count the open projects."))
                .AddTrigger<ProjectChanged>(ProjectChangedTrigger, trigger => trigger
                    .StartAgent(AgentId)
                    .Subject(evt => new NhAiSubjectRef("project", evt.ProjectId.ToString("N")))
                    .Message(evt => "The project changed: " + evt.Change))
                .AddTrigger<ProjectChanged>(ManagerReview, trigger => trigger
                    .StartAgent(ManagerId)
                    .Subject(evt => new NhAiSubjectRef("project", evt.ProjectId.ToString("N")))
                    .Message(evt => "Review the change: " + evt.Change))
                .AddWebhookTrigger(ReviewBoard, webhook => webhook
                    .StartAgent(AgentId)
                    .Secret(_ => new string('s', 40))
                    .Subject(body => new NhAiSubjectRef("project", body.GetProperty("projectId").GetString()!))
                    .Message(_ => "The review board answered.")),
            provider: provider);
    }

    /// <summary>
    /// The data schedule live with a candidate, a data event trigger in shadow, the manager stopped, and one tick
    /// of the weekly review, whose runs failed, and of both versions of the data schedule.
    /// </summary>
    private static async Task<(IReadOnlyList<Guid> Weekly, Guid Monthly, Guid Candidate)> SeedAsync(AssistantWebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var configuration = services.GetRequiredService<INhAssistantAgentConfiguration>();
        var schedule = new NhAssistantDataTriggerRequest(
            NhAssistantDataTriggerSources.Schedule,
            Cron: "0 7 1 * *",
            SubjectSet: "later-projects",
            Message: "Monthly review");
        Assert.True((await configuration.SaveTriggerAsync(AgentId, MonthlyReview, schedule, Administrator)).Success);
        Assert.True((await configuration.SetTriggerShadowAsync(AgentId, MonthlyReview, false, Administrator)).Success);
        var candidate = await configuration.SaveTriggerAsync(
            AgentId,
            MonthlyReview,
            schedule with { Cron = "0 6 1 * *", ExpectedVersion = 1, Apply = NhAssistantSkillApplyModes.Shadow },
            Administrator);
        Assert.True(candidate.Success);
        Assert.True((await configuration.SaveTriggerAsync(
            AgentId,
            DataEventTrigger,
            new NhAssistantDataTriggerRequest(NhAssistantDataTriggerSources.Event, Event: "project.changed", DebounceSeconds: 0),
            Administrator)).Success);
        Assert.True((await services.GetRequiredService<INhAssistantAgentControl>().StopAsync(ManagerId, Administrator)).Success);

        var job = services.GetRequiredService<NhAssistantScheduledTriggerJob>();
        var weekly = await job.RunAsync(WeeklyReview, Start, CancellationToken.None);
        var monthly = await job.RunAsync(MonthlyReview, Start, CancellationToken.None);
        var tried = await job.RunCandidateAsync(MonthlyReview, Start, CancellationToken.None);
        Assert.All(weekly.Concat(monthly).Concat(tried), receipt => Assert.Equal(NhAssistantTriggerOutcomes.Started, receipt.Outcome));
        var weeklyRuns = weekly.Select(receipt => receipt.RunId!.Value).ToArray();
        await using (var context = services.GetRequiredService<NhAssistantDbContextFactory>().CreateDbContext())
        {
            await context.Runs
                .Where(run => weeklyRuns.Contains(run.Id))
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(run => run.Status, NhAssistantRunStatuses.Failed)
                    .SetProperty(run => run.FailureCode, "assistant-model-unavailable")
                    .SetProperty(run => run.EndedAt, Start.AddMinutes(1)));
        }

        return (weeklyRuns, Assert.Single(monthly).RunId!.Value, Assert.Single(tried).RunId!.Value);
    }

    private static async Task<string[]> TriggerIdsAsync(HttpClient admin, string query)
    {
        using var response = await admin.GetAsync(Route + query);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await ReadJsonAsync(response)).GetProperty("triggers").EnumerateArray()
            .Select(item => item.GetProperty("triggerId").GetString()!)
            .ToArray();
    }

    /// <summary>What the report answers for <paramref name="query"/>, as the endpoint writes it.</summary>
    private static async Task<string> ReportJsonAsync(AssistantWebApplication app, NhAssistantScheduleReportQuery query)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var report = await scope.ServiceProvider.GetRequiredService<INhAssistantScheduleReport>().GetAsync(query);
        Assert.True(report.Success);
        return JsonSerializer.Serialize(report.Data!, NhAssistantAgentRunJsonSerializerContext.Default.NhAssistantScheduleReportDto);
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    private static async IAsyncEnumerable<NhAiSubjectRef> WeeklyProjectsAsync(
        IServiceProvider services,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await Task.Yield();
        yield return new NhAiSubjectRef("project", "11111111111111111111111111111111");
        yield return new NhAiSubjectRef("project", "22222222222222222222222222222222");
    }

    /// <summary>Another project than the weekly review's, so the two schedules' runs never meet in one thread.</summary>
    private static async IAsyncEnumerable<NhAiSubjectRef> LaterProjectsAsync(
        IServiceProvider services,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await Task.Yield();
        yield return new NhAiSubjectRef("project", "33333333333333333333333333333333");
    }
}
