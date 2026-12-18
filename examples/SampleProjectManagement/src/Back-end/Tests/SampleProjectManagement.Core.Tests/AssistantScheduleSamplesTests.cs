using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using NewHeap.Platform.AI.Chat;
using NewHeap.Platform.AI.Chat.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.Entities;
using SampleProjectManagement.Api.Composition;
using SampleProjectManagement.Core.Services;
using Xunit;

namespace SampleProjectManagement.Core.Tests;

/// <summary>
/// SPM-419: the administration shows the schedule of the sample's agents across agents (AO-12, the view
/// "Schedule"): the planner's daily deadline check and the intake reviewer's weekly review with their next tick in
/// Amsterdam on the application's clock, the planner's event trigger by the event it is registered under, the
/// review board's webhook with its address (in full below the public address the sample's settings name, AO-25), the last run a trigger started, and an agent that is paused marked on
/// every trigger of its own. The host is the agent run host of Program.cs's agents, with a class of its own, so
/// the test pauses the planner without touching other evidence.
/// </summary>
public sealed class AssistantScheduleSamplesTests(AssistantAgentRunSampleHost host)
    : IClassFixture<AssistantAgentRunSampleHost>, IAsyncLifetime
{
    private const string Route = "/api/assistant/admin/schedule";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly TimeZoneInfo Amsterdam = TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");

    public async ValueTask InitializeAsync()
    {
        await host.BeginTestAsync();
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task SPM_419_the_administration_shows_what_starts_the_sample_agents_when()
    {
        // A created project starts the intake reviewer, which is the last run of its event trigger.
        var project = await host.CreateProjectAsync("SCHEDULE", ownerId: host.OwnerId);
        var started = Assert.Single(
            await host.PublishProjectCreatedAsync(project, createdBy: host.OwnerId),
            receipt => receipt.TriggerId == SampleIntakeReviewerComposition.TriggerId);
        await host.SettleAsync();

        using var administrator = host.CreateClient(host.ColleagueId.ToString(), admin: true);
        var schedule = (await administrator.GetFromJsonAsync<NhAssistantScheduleReportDto>(Route, Json))!;
        Assert.True(schedule.RunsSchedules);
        Assert.True(schedule.AgentWork);

        // The schedules come first, by their next tick on the application's clock, in their own time zone.
        var schedules = schedule.Triggers.TakeWhile(trigger => trigger.Source == NhAssistantDataTriggerSources.Schedule).ToArray();
        Assert.Equal(schedules.Select(trigger => trigger.NextTick).Order(), schedules.Select(trigger => trigger.NextTick));
        var deadlineCheck = Assert.Single(schedules, trigger => trigger.TriggerId == SampleProjectPlannerComposition.DeadlineCheckTriggerId);
        Assert.Equal(
            (SampleProjectPlannerComposition.AgentId, "code", "0 8 * * 1-5", "Europe/Amsterdam"),
            (deadlineCheck.AgentId, deadlineCheck.Origin, deadlineCheck.Cron, deadlineCheck.TimeZone));
        Assert.Equal(NextAt(schedule.Now, 8, day => day is not DayOfWeek.Saturday and not DayOfWeek.Sunday), deadlineCheck.NextTick);
        var weeklyReview = Assert.Single(schedules, trigger => trigger.TriggerId == SampleIntakeReviewerComposition.DeadlineReviewTriggerId);
        Assert.Equal(NextAt(schedule.Now, 7, day => day == DayOfWeek.Monday), weeklyReview.NextTick);

        // The planner's event trigger reads as the event it is registered under for triggers as data, the review
        // board's webhook with its address, and the intake trigger with the run the project started.
        var taskCompleted = Assert.Single(schedule.Triggers, trigger => trigger.TriggerId == SampleProjectPlannerComposition.TaskTriggerId);
        Assert.Equal((NhAssistantDataTriggerSources.Event, SampleProjectPlannerComposition.TaskCompletedEvent), (taskCompleted.Source, taskCompleted.Event));
        var reviewBoard = Assert.Single(schedule.Triggers, trigger => trigger.TriggerId == SampleIntakeReviewerComposition.ReviewBoardTriggerId);
        Assert.Equal("triggers/" + SampleIntakeReviewerComposition.ReviewBoardTriggerId, reviewBoard.WebhookPath);
        // AO-25: the full address below the public address the sample's settings name, which the administration shows
        // instead of building one from its own origin.
        Assert.Equal(AssistantAgentRunSampleHost.PublicBaseUrl + "/triggers/" + SampleIntakeReviewerComposition.ReviewBoardTriggerId, reviewBoard.WebhookAddress);
        var intake = Assert.Single(schedule.Triggers, trigger => trigger.TriggerId == SampleIntakeReviewerComposition.TriggerId);
        Assert.Equal((started.RunId, started.ConversationId, ProjectSubjects.IdOf(project)), (intake.LastRun?.RunId, (Guid?)intake.LastRun?.ConversationId, intake.LastRun?.SubjectId));

        // A paused planner keeps every trigger of its own from firing; resumed, they fire again.
        var state = $"/api/assistant/admin/agents/{SampleProjectPlannerComposition.AgentId}/state";
        try
        {
            using var paused = await administrator.PostAsJsonAsync(state, new NhAssistantAgentStateRequest(NhAssistantAgentRunStates.Paused, "SPM-419 shows a paused agent in the schedule."), Json);
            Assert.Equal(HttpStatusCode.OK, paused.StatusCode);
            var planner = (await administrator.GetFromJsonAsync<NhAssistantScheduleReportDto>($"{Route}?agentId={SampleProjectPlannerComposition.AgentId}", Json))!;
            Assert.NotEmpty(planner.Triggers);
            Assert.All(planner.Triggers, trigger => Assert.Equal(NhAssistantScheduleBlocks.AgentPaused, trigger.BlockedBy));
            var onlySchedules = (await administrator.GetFromJsonAsync<NhAssistantScheduleReportDto>(
                $"{Route}?agentId={SampleProjectPlannerComposition.AgentId}&source=schedule",
                Json))!;
            Assert.Equal([SampleProjectPlannerComposition.DeadlineCheckTriggerId], onlySchedules.Triggers.Select(trigger => trigger.TriggerId));
        }
        finally
        {
            using var resumed = await administrator.PostAsJsonAsync(state, new NhAssistantAgentStateRequest(NhAssistantAgentRunStates.Active, null), Json);
            Assert.Equal(HttpStatusCode.OK, resumed.StatusCode);
        }

        // Only the administration reads it, and a refused filter answers 400 as the runs view does.
        using var participant = host.CreateClient(host.ParticipantId.ToString());
        using var forbidden = await participant.GetAsync(Route);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        using var refused = await administrator.GetAsync(Route + "?maxTriggers=0");
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
    }

    /// <summary>
    /// The first time after <paramref name="now"/> at <paramref name="hour"/> o'clock in Amsterdam on a day
    /// <paramref name="ticks"/> accepts, in UTC: what a cron of whole hours on those days gives.
    /// </summary>
    private static DateTimeOffset NextAt(DateTimeOffset now, int hour, Func<DayOfWeek, bool> ticks)
    {
        var today = TimeZoneInfo.ConvertTime(now, Amsterdam).Date;
        for (var day = 0; day <= 7; day++)
        {
            var local = today.AddDays(day).AddHours(hour);
            var at = new DateTimeOffset(local, Amsterdam.GetUtcOffset(local));
            if (ticks(local.DayOfWeek) && at > now)
            {
                return at.ToUniversalTime();
            }
        }

        throw new InvalidOperationException("A schedule of whole hours ticks within a week.");
    }
}
