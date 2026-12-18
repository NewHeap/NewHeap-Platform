using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace NewHeap.Platform.AI.Chat.AspNet.AgentRuns;

/// <summary>
/// The view "Schedule" across agents over HTTP (AO-12): what starts the agents when.
/// </summary>
internal static class NhAssistantScheduleEndpoints
{
    /// <summary>
    /// Maps the endpoint into the administration group, which already requires the admin policy.
    /// </summary>
    public static void MapAdmin(RouteGroupBuilder admin)
    {
        admin.MapGet("schedule", GetAsync)
            .WithName("NhAssistantAdminGetSchedule")
            .WithSummary("List what starts the agents when")
            .WithDescription("Returns every trigger in effect of every agent, in code and defined as data (AO-12, the view \"Schedule\"): now, the application's clock the next ticks count from; runsSchedules, whether this host runs the schedules (NewHeap:AI:Assistant:RunSchedules); agentWork, whether agents work on this host; total, how many triggers match; outOfEffect, how many triggers defined as data no longer fit the code and are not listed; and triggers, schedules first by their next tick, then events, webhooks and other sources by agent and id, at most maxTriggers. Each trigger has its agentId, triggerId, source (event, schedule, webhook or another source by its name), origin (code or data), skillId, shadow with its shadowReason (candidate, trigger, agent or skill), candidate for the candidate version of a trigger defined as data with its version, blockedBy when something keeps it from firing now (assistant-disabled, agent-work-off, agent-not-found, agent-configured-off, agent-stopped, agent-paused, agent-off, skill-stopped, skill-paused or skill-off), the subjectType it names up front; for an event trigger the event; for a schedule its cron, timeZone, subjectSet and nextTick, the next minute it ticks after now in UTC as the hosts that run the schedules compute it; for a webhook its webhookPath and, when the host has NewHeap:AI:Assistant:PublicBaseUrl, its full webhookAddress (AO-25); and lastRun, the newest run it started for its agent (a candidate: of its own version) with its runId, conversationId, status, failureCode, shadow, createdAt, endedAt, subject, proposalCount and triggerVersion. Filters: agentId, source, mode (live or shadow, as shadow says) and maxTriggers, how many triggers to list, from 1 to 1,000 (200 by default). A refused filter answers 400 assistant-run-filter-invalid with the refused parameters in errors: agentId (empty or longer than 128 characters), source (empty or longer than 32 characters), mode and maxTriggers. An agent or a source nothing uses lists nothing. A caller without the administration policy gets 403.")
            .Produces<NhAssistantScheduleReportDto>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden);
    }

    private static async Task<IResult> GetAsync(
        HttpContext httpContext,
        INhAssistantScheduleReport report,
        string? agentId,
        string? source,
        string? mode,
        int? maxTriggers)
    {
        var query = new NhAssistantScheduleReportQuery
        {
            AgentId = agentId,
            Source = source,
            Mode = mode
        };
        if (maxTriggers is { } listed)
        {
            query = query with { MaxTriggers = listed };
        }

        var read = await report.GetAsync(query, httpContext.RequestAborted);
        if (!read.Success)
        {
            // A refused filter answers as a refused filter of the runs view.
            var fieldErrors = NhAssistantResults.FieldErrorsOf(read);
            return fieldErrors.Count > 0
                ? NhAssistantHttpErrors.Error(NhAssistantErrorCodes.RunFilterInvalid, fieldErrors)
                : NhAssistantHttpErrors.Failure(read);
        }

        return NhAssistantAdminEndpoints.Json(read.Data!, NhAssistantAgentRunJsonSerializerContext.Default.NhAssistantScheduleReportDto);
    }
}
