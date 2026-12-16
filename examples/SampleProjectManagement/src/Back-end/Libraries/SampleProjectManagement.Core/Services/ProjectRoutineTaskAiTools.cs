using System.ComponentModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using NewHeap.Platform.AI;
using NewHeap.Platform.Common.Models;
using SampleProjectManagement.DAL;
using SampleProjectManagement.DAL.Entities;

namespace SampleProjectManagement.Core.Services;

public sealed record ProjectRoutineTasksInput(Guid ProjectId);

public sealed record ProjectRoutineTaskItem(Guid Id, string Title);

public sealed record ProjectRoutineFollowUpInput(Guid TaskId);

public sealed record ProjectRoutineFollowUp(Guid TaskId, Guid FollowUpTaskId);

/// <summary>
/// SPM-409 to SPM-411: the routine tasks of a project are its tasks whose title starts with
/// <see cref="RoutinePrefix"/>, such as "Routine: weekly status note". The task keeper's rule script reads
/// them, ticks them off (<c>project-tasks.complete</c>) and has the planning desk schedule the next
/// occurrence (<see cref="ScheduleFollowUpToolId"/>). Scheduling a follow-up only adds an open task to the
/// project, which a person removes again, so the tool allows an administrator to let the task keeper run it
/// without approval (<c>AllowWithoutApproval</c>). The sample's application executes it itself
/// (<c>ExecuteInApplication</c>): its planning desk checks the project and schedules the task, and records the
/// switch that approved it in place of a person.
/// </summary>
[Authorize]
[NhAiToolSet("project-tasks")]
public sealed class ProjectRoutineTaskAiTools(SampleProjectManagementDbContext dbContext)
{
    public const string ListRoutineToolId = "project-tasks.list-routine";
    public const string ScheduleFollowUpToolId = "project-tasks.schedule-follow-up";

    /// <summary>How the title of a routine task starts.</summary>
    public const string RoutinePrefix = "Routine:";

    /// <summary>The most routine tasks one call lists.</summary>
    public const int MaxRoutineTasks = 10;

    [NhAiTool(
        "list-routine",
        1,
        NhAiToolEffect.ReadOnly,
        NhAiToolExposure.Local | NhAiToolExposure.Agent,
        AllowAgentGrant = true,
        RequiredCapabilities = new[] { ProjectAiTools.ReadCapability })]
    [Authorize(Policy = ProjectAiTools.ViewPolicy)]
    [Description("List the open routine tasks of one project in the authorized active division: the tasks whose title starts with \"Routine:\".")]
    public async Task<TaskResult<IReadOnlyList<ProjectRoutineTaskItem>>> ListRoutineAsync(
        ProjectRoutineTasksInput input,
        NhAiInvocationContext context,
        CancellationToken cancellationToken)
    {
        if (DivisionOf(context) is not { } divisionId)
        {
            return TaskResult<IReadOnlyList<ProjectRoutineTaskItem>>.Failed(
                ProjectAiTools.DivisionScopeMissingCode,
                "The authorized AI invocation context has no active division.");
        }

        IReadOnlyList<ProjectRoutineTaskItem> tasks = await dbContext.ProjectTasks
            .AsNoTracking()
            .Where(task => task.ProjectId == input.ProjectId
                && task.Project.DivisionId == divisionId
                && !task.IsCompleted
                && task.Title.StartsWith(RoutinePrefix))
            .OrderBy(task => task.Title)
            .ThenBy(task => task.Id)
            .Take(MaxRoutineTasks)
            .Select(task => new ProjectRoutineTaskItem(task.Id, task.Title))
            .ToListAsync(cancellationToken);
        return TaskResult<IReadOnlyList<ProjectRoutineTaskItem>>.Succeeded(tasks);
    }

    /// <summary>
    /// Schedules the next occurrence of a routine task. The application executes approved proposals of
    /// this tool itself (<c>SampleRoutineTasksComposition</c>); this function runs only when a person
    /// approves a call inline in their own turn.
    /// </summary>
    [NhAiTool(
        "schedule-follow-up",
        1,
        NhAiToolEffect.Mutation,
        NhAiToolExposure.Local | NhAiToolExposure.Agent,
        Approval = NhAiApprovalRequirement.Required,
        Idempotency = NhAiIdempotencySupport.Required,
        AllowAgentGrant = true,
        AllowWithoutApproval = true,
        RequiredCapabilities = new[] { ProjectAiTools.ManageCapability })]
    [Authorize(Policy = ProjectAiTools.ManagePolicy)]
    [Description("Have the planning desk schedule the next occurrence of a routine task of a project in the authorized active division, as a new open task with the same title.")]
    public async Task<TaskResult<ProjectRoutineFollowUp>> ScheduleFollowUpAsync(
        ProjectRoutineFollowUpInput input,
        NhAiInvocationContext context,
        CancellationToken cancellationToken)
    {
        if (DivisionOf(context) is not { } divisionId)
        {
            return TaskResult<ProjectRoutineFollowUp>.Failed(
                ProjectAiTools.DivisionScopeMissingCode,
                "The authorized AI invocation context has no active division.");
        }

        var task = await dbContext.ProjectTasks
            .AsNoTracking()
            .Where(item => item.Id == input.TaskId && item.Project.DivisionId == divisionId)
            .Select(item => new { item.ProjectId, item.Title })
            .SingleOrDefaultAsync(cancellationToken);
        if (task is null || !IsRoutine(task.Title))
        {
            return TaskResult<ProjectRoutineFollowUp>.Failed("routine-task-not-found", "The routine task is unavailable in the authorized division scope.");
        }

        var followUp = new ProjectTask { Id = Guid.NewGuid(), ProjectId = task.ProjectId, Title = task.Title };
        dbContext.ProjectTasks.Add(followUp);
        await dbContext.SaveChangesAsync(cancellationToken);
        return TaskResult<ProjectRoutineFollowUp>.Succeeded(new ProjectRoutineFollowUp(input.TaskId, followUp.Id));
    }

    /// <summary>Whether a task with <paramref name="title"/> is a routine task.</summary>
    public static bool IsRoutine(string? title)
    {
        return title?.StartsWith(RoutinePrefix, StringComparison.Ordinal) == true;
    }

    private static Guid? DivisionOf(NhAiInvocationContext context)
    {
        return context.TryGetScopeValue(ProjectAiTools.DivisionScopeKey, out var value) && Guid.TryParse(value, out var divisionId)
            ? divisionId
            : null;
    }
}
