using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace NewHeap.Platform.AI.Chat.AspNet.AgentRuns;

/// <summary>
/// The administration of running a tool without approval (FB82): per agent the tools that allow it in
/// code, with their switches, and the change of one switch with its history; across agents what ran
/// without approval (AO-12, the view "Ran on its own").
/// </summary>
internal static class NhAssistantWithoutApprovalEndpoints
{
    /// <summary>The longest agent id a filter takes, as the runs view.</summary>
    private const int MaxAgentIdLength = 128;

    /// <summary>The longest tool id a filter takes, as the view per kind of action.</summary>
    private const int MaxToolIdLength = 256;

    /// <summary>
    /// Maps the endpoints into the administration group, which already requires the admin policy.
    /// </summary>
    public static void MapAdmin(RouteGroupBuilder admin)
    {
        admin.MapGet("without-approval/report", GetReportAsync)
            .WithName("NhAssistantAdminGetWithoutApprovalReport")
            .WithSummary("Report what ran without approval across agents")
            .WithDescription("Returns what ran without a person's approval over all agents in a period (AO-12, the view \"Ran on its own\"): setting, the application's setting in effect (mode off, shadow-only or allowed, maxRunsPerDay, fallbackAfterFailures and fallbackPeriodHours, and loweredBy, the layer that lowered the mode: code, configuration or the name of the application's source, AO-24); days, per agent, tool and day on the application's clock the runs a live switch let through with their outcomes (succeeded, failed, stale, uncertain, refused and pending), newest day first; runs, the newest runs first, each with its number on its day, the switchVersion that let it run, its source (model, rule-script or rule), executedByApplication with the approvalId of the proposal the switch approved, ranAt, outcome, outcomeCode and closedAt, and the conversationId, invocationId and runId to open it with, and for a rule script's write the ruleScriptHash and ruleScriptVersion; runsTruncated when the period had more runs than listed; switches, the switches that are not off now as they were set (setMode), with who changed them when, maxRunsPerDayInEffect and reasonCode; fallbacks, the switches the platform returned to shadow within the period, newest first, with the version it wrote, the live version it replaced, the reasonCode (repeated-failures) and when; and changes, the history of the switches in the period (AO-30): every version written within it, newest first, at most 500 with changesTruncated when there were more, each with its agentId, toolId, version, kind (went-live, raised-to-shadow, lowered, fell-back or changed when only the daily maximum, the contract or the rule scripts changed), fromMode and toMode, changedBy (assistant-system for the platform) and changedAt, the reasonCode of a version the platform wrote, the reason given with it, and its maxRunsPerDay next to the previousMaxRunsPerDay. Filters: from and to, the first and the last day as yyyy-MM-dd (the last 30 days up to today by default, at most 366 days), agentId and toolId; maxRuns, how many runs to list, from 1 to 1,000 (200 by default). A refused filter answers 400 assistant-run-filter-invalid with the refused parameters in errors: from (after to, after today without to, or a period longer than 366 days), agentId (empty or longer than 128 characters), toolId (empty or longer than 256 characters) and maxRuns. An unknown agent or tool lists nothing. A caller without the administration policy gets 403.")
            .Produces<NhAssistantWithoutApprovalReportDto>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden);
        admin.MapGet("agents/{id}/without-approval", GetAsync)
            .WithName("NhAssistantAdminGetAgentWithoutApproval")
            .WithSummary("List the tools an agent may run without approval")
            .WithDescription("Returns the agent's tools whose code allows running without approval (AllowWithoutApproval) with the switch in effect: off, shadow (every call still becomes a proposal and the platform records that it would have run without approval) or live (the agent's own work runs it without a proposal, audited as run without approval). version is the switch's current version, which a change expects; contractChanged says that the tool's contract changed since the switch was made, so it reads as off until it is switched again, first in shadow; scriptChanged that another rule script of the agent went live since it was put live, so it reads as shadow (AO-2); setMode is the mode it was set to. setting is the application's setting in effect (mode off, shadow-only or allowed, maxRunsPerDay, fallbackAfterFailures and fallbackPeriodHours, AO-1 and AO-5, and loweredBy, the layer that lowered the mode: code, configuration or the name of the application's source, AO-24): under shadow-only a live switch reads as shadow, under off every switch reads as off. Per tool maxRunsPerDay is the administrator's daily maximum, maxRunsPerDayInEffect the lower of it and the application's, runsToday the runs today on the application's clock, reasonCode why the platform set the version itself (repeated-failures after a fallback to shadow), executedByApplication whether the application executes the tool and applies whether a switch can apply to it (AO-3). ruleScripts and rules say whether the agent's rule scripts and code rules may run without approval (AO-2). applies is false for an agent that does no work of its own, such as a chat-only agent or a shadow variant. 404 for an unknown agent.")
            .Produces<NhAssistantWithoutApprovalListDto>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound);
        admin.MapPut("agents/{id}/tools/{toolId}/without-approval", SetAsync)
            .WithName("NhAssistantAdminSetAgentWithoutApproval")
            .WithSummary("Switch whether an agent runs a tool without approval")
            .WithDescription("mode off, shadow or live with expectedVersion, the switch's current version (0 before the first switch), an optional reason of at most 500 characters, which is kept with the version and left out of the audit, and an optional maxRunsPerDay: the administrator's daily maximum of runs without approval, from 1 to the application's maximum (400 maxRunsPerDay not-allowed above it), 0 to remove it, left out to keep it (AO-5). Live only from shadow (409 assistant-without-approval-shadow-first); a mode the application's setting does not allow, live under shadow-only or anything but off under off, answers 409 assistant-without-approval-setting (AO-1) with errors.loweredBy naming the layer that lowered the setting: code, configuration or the name of the application's source (AO-24); a tool that does not allow it in code, is not among the agent's tools, or an agent without work of its own answers 409 assistant-without-approval-not-allowed; a change that leaves the switch in shadow or live, other than lowering it from live to shadow, by a person who could not approve a proposal of the tool themselves (who does not pass the tool's approve policies, or whom an approval policy of the agent's runs whose approvers are all authorization policies shuts out) answers 403 assistant-without-approval-not-approver (AO-19); a stale version 409 assistant-version-conflict. Every change is the next version, audited as AdminAgentToolWithoutApprovalChanged, and applies to the next call on every host; the same mode, maximum and rule scripts again change nothing. Only an agent's own work runs without approval: never a person's chat, a consultation, a shadow run or a call for another object; a rule turn only for an agent whose rule scripts or code rules may (AO-2), and a tool the application executes only when its declaration allows it (AO-3).")
            .Produces<NhAssistantWithoutApprovalSwitchDto>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        admin.MapGet("agents/{id}/tools/{toolId}/without-approval/versions", GetVersionsAsync)
            .WithName("NhAssistantAdminGetAgentWithoutApprovalVersions")
            .WithSummary("List the versions of a switch for running a tool without approval")
            .WithDescription("Returns every version of the agent's switch for the tool, newest first, with its mode, who switched it when, the reason, the contract hash it was made for, the administrator's maxRunsPerDay, the ruleScriptsHash of the agent's live rule scripts and the reasonCode of a version the platform set itself (repeated-failures, by assistant-system); empty when nobody switched it.")
            .Produces<NhAssistantWithoutApprovalVersionDto[]>();
    }

    private static async Task<IResult> GetReportAsync(
        HttpContext httpContext,
        INhAssistantWithoutApprovalReport report,
        DateOnly? from,
        DateOnly? to,
        string? agentId,
        string? toolId,
        int? maxRuns)
    {
        // What the endpoint can check without the application's clock is checked before anything is read,
        // so every refused part answers at once; the report checks a period that ends today itself.
        var errors = new NhAssistantValidationErrors()
            .Require(agentId is null || (!string.IsNullOrWhiteSpace(agentId) && agentId.Length <= MaxAgentIdLength), "agentId", NhAssistantFieldErrors.Invalid)
            .Require(toolId is null || (!string.IsNullOrWhiteSpace(toolId) && toolId.Length <= MaxToolIdLength), "toolId", NhAssistantFieldErrors.Invalid)
            .Require(maxRuns is null or (>= 1 and <= NhAssistantWithoutApprovalReportQuery.MaxRunsLimit), "maxRuns", NhAssistantFieldErrors.Invalid)
            .Require(
                from is not { } start
                    || to is not { } end
                    || (start <= end && end.DayNumber - start.DayNumber < NhAssistantWithoutApprovalReportQuery.MaxDays),
                "from",
                NhAssistantFieldErrors.Invalid);
        if (!errors.IsEmpty)
        {
            return FilterRefused(errors.ToResult());
        }

        var query = new NhAssistantWithoutApprovalReportQuery(from, to)
        {
            AgentId = agentId,
            ToolId = toolId
        };
        if (maxRuns is { } listed)
        {
            query = query with { MaxRuns = listed };
        }

        var read = await report.GetAsync(query, httpContext.RequestAborted);
        if (!read.Success)
        {
            return FilterRefused(read);
        }

        return NhAssistantAdminEndpoints.Json(read.Data!, NhAssistantAgentRunJsonSerializerContext.Default.NhAssistantWithoutApprovalReportDto);
    }

    /// <summary>
    /// A refused filter answers as a refused filter of the runs view: 400
    /// <see cref="NhAssistantErrorCodes.RunFilterInvalid"/> with the refused parameters.
    /// </summary>
    private static IResult FilterRefused(Common.Models.TaskResult result)
    {
        var fieldErrors = NhAssistantResults.FieldErrorsOf(result);
        return fieldErrors.Count > 0
            ? NhAssistantHttpErrors.Error(NhAssistantErrorCodes.RunFilterInvalid, fieldErrors)
            : NhAssistantHttpErrors.Failure(result);
    }

    private static async Task<IResult> GetAsync(string id, HttpContext httpContext, INhAssistantWithoutApprovalSwitches switches)
    {
        var result = await switches.GetAsync(id, httpContext.RequestAborted);
        return result is null
            ? NhAssistantAdminEndpoints.Failure(Common.Models.TaskResult.Failed(NhAssistantErrorCodes.AgentNotFound, "The agent was not found."))
            : NhAssistantAdminEndpoints.Json(result, NhAssistantAgentRunJsonSerializerContext.Default.NhAssistantWithoutApprovalListDto);
    }

    private static async Task<IResult> SetAsync(
        string id,
        string toolId,
        HttpContext httpContext,
        INhAssistantWithoutApprovalSwitches switches)
    {
        var actor = await NhAssistantAdminEndpoints.ActorAsync(httpContext);
        if (actor is null)
        {
            return NhAssistantAdminEndpoints.ContextUnavailable();
        }
        var body = await NhAssistantAdminEndpoints.ReadAsync(
            httpContext,
            NhAssistantAgentRunJsonSerializerContext.Default.NhAssistantWithoutApprovalRequest);
        if (body is null)
        {
            return NhAssistantAdminEndpoints.Validation();
        }

        var result = await switches.SetAsync(id, toolId, body, actor, httpContext.RequestAborted);
        return result.Success
            ? NhAssistantAdminEndpoints.Json(result.Data!, NhAssistantAgentRunJsonSerializerContext.Default.NhAssistantWithoutApprovalSwitchDto)
            : NhAssistantAdminEndpoints.Failure(result);
    }

    private static async Task<IResult> GetVersionsAsync(
        string id,
        string toolId,
        HttpContext httpContext,
        INhAssistantWithoutApprovalSwitches switches)
    {
        var versions = await switches.GetVersionsAsync(id, toolId, httpContext.RequestAborted);
        return NhAssistantAdminEndpoints.Json(
            versions.ToArray(),
            NhAssistantAgentRunJsonSerializerContext.Default.NhAssistantWithoutApprovalVersionDtoArray);
    }
}
