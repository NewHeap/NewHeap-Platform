using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NewHeap.Platform.AI.Chat;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.Common.Models;
using SampleProjectManagement.Core.Services;
using SampleProjectManagement.DAL;
using SampleProjectManagement.DAL.Entities;

namespace SampleProjectManagement.Api.Services;

/// <summary>
/// One follow-up the planning desk scheduled, with who approved it: a person, or the administrator's
/// switch that let the task keeper run it without approval (SPM-410), which the desk records in place of
/// an approver.
/// </summary>
/// <param name="ApprovalId">The proposal the desk executed.</param>
/// <param name="FollowUpTaskId">The new open task; <see langword="null"/> when the desk refused.</param>
/// <param name="Code">The desk's code: <c>follow-up-scheduled</c> or why it refused.</param>
/// <param name="DecidedBy">The approver, or the platform for a switch.</param>
/// <param name="WithoutApproval">The switch as evidence, for a proposal no person approved.</param>
public sealed record SampleRoutineFollowUpRecord(
    Guid ApprovalId,
    Guid? FollowUpTaskId,
    string Code,
    string DecidedBy,
    NhAssistantWithoutApprovalEvidence? WithoutApproval)
{
    /// <summary>
    /// AO-23: the agent's approved proposal the desk executed, as the platform made it known while the desk ran
    /// (<see cref="NhAssistantExecutionContext.Current"/>): the agent, the run, the object and whether a switch approved it.
    /// </summary>
    public NhAssistantExecutionContext? Execution { get; init; }

    /// <summary>
    /// AO-23: the receipts of the event the desk published about the follow-up it scheduled
    /// (<see cref="SampleRoutineFollowUpScheduled"/>), inside the execution: a trigger whose <c>not-own-change</c>
    /// filter recognises the agent's own change reads <c>ignored</c>.
    /// </summary>
    public IReadOnlyList<NhAssistantTriggerReceipt> Triggers { get; init; } = [];
}

/// <summary>
/// AO-23: the application's event that the next occurrence of a routine task was scheduled on a project, which the
/// planning desk publishes in-process with <c>INhAssistantAgentTriggers.PublishAsync</c> where it makes the change.
/// It names no cause: published inside the execution of an agent's approved proposal, the platform carries the agent
/// as its cause into the filters of the trigger event (<c>project.routine-follow-up-scheduled</c>).
/// </summary>
/// <param name="EventId">The event, which dedupes a repeated delivery.</param>
/// <param name="ProjectId">The project the follow-up is scheduled on.</param>
/// <param name="FollowUpTaskId">The new open task.</param>
public sealed record SampleRoutineFollowUpScheduled(Guid EventId, Guid ProjectId, Guid FollowUpTaskId);

/// <summary>
/// SPM-410: the sample's planning desk, which executes approved proposals of
/// <c>project-tasks.schedule-follow-up</c> itself, as an application does that routes its changes through its
/// own execution step. It checks that the project still runs: a project on hold, completed or archived gets no
/// follow-up (<see cref="ProjectNotActiveCode"/>). Otherwise it adds the next occurrence of the routine task and
/// reports at once. It keeps what it did with the evidence of the hand-off: the approver, or the switch, its
/// version, who set it and when and the rule script's hash.
/// </summary>
public sealed class SampleRoutinePlanningDesk
{
    /// <summary>The code of a follow-up the desk scheduled.</summary>
    public const string ScheduledCode = "follow-up-scheduled";

    /// <summary>The code of a follow-up for a project that does not run.</summary>
    public const string ProjectNotActiveCode = "project-not-active";

    private readonly ConcurrentQueue<SampleRoutineFollowUpRecord> _records = new();

    /// <summary>What the desk did, oldest first.</summary>
    public IReadOnlyList<SampleRoutineFollowUpRecord> Records => _records.ToArray();

    internal void Record(SampleRoutineFollowUpRecord record)
    {
        _records.Enqueue(record);
    }
}

/// <summary>
/// SPM-410: hands an approved follow-up to the planning desk and reports how it ended. It runs in the
/// background operation that executes the approved proposal, after the platform's checks.
/// </summary>
/// <para>
/// AO-23: while the desk runs, the platform makes the agent and its proposal known
/// (<see cref="NhAssistantExecutionContext.Current"/>): the desk records them with the follow-up, and the event it
/// publishes about the follow-up carries the agent as its cause, so the task keeper's <c>not-own-change</c> filter
/// skips the keeper's own follow-up while a follow-up scheduled any other way still starts it.
/// </para>
public sealed class SampleRoutineFollowUpExecutor(
    SampleRoutinePlanningDesk desk,
    SampleProjectManagementDbContext dbContext,
    INhAssistantProposalExecutionReports reports,
    INhAssistantAgentTriggers triggers) : INhAssistantProposalExecutor
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<TaskResult> ExecuteAsync(NhAssistantProposalHandOff handOff, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(handOff);
        ProjectRoutineFollowUpInput? input;
        try
        {
            input = handOff.Proposal.Arguments.Deserialize<ProjectRoutineFollowUpInput>(Json);
        }
        catch (JsonException)
        {
            input = null;
        }
        if (input is null)
        {
            return TaskResult.Failed("follow-up-invalid", "The approved follow-up names no task.");
        }

        var task = await dbContext.ProjectTasks
            .AsNoTracking()
            .Where(item => item.Id == input.TaskId)
            .Select(item => new { item.ProjectId, item.Title, item.Project.Status })
            .SingleOrDefaultAsync(cancellationToken);
        if (task is null || !ProjectRoutineTaskAiTools.IsRoutine(task.Title))
        {
            return TaskResult.Failed("routine-task-not-found", "The routine task no longer exists.");
        }
        if (task.Status is ProjectStatus.OnHold or ProjectStatus.Completed or ProjectStatus.Archived)
        {
            // The desk's own rule: a project that does not run gets no next occurrence. The proposal closes
            // as failed with this code, which counts toward the switch's fallback.
            desk.Record(new SampleRoutineFollowUpRecord(handOff.ApprovalId, null, SampleRoutinePlanningDesk.ProjectNotActiveCode, handOff.DecidedByActorId, handOff.WithoutApproval));
            return TaskResult.Failed(SampleRoutinePlanningDesk.ProjectNotActiveCode, "The project does not run, so the desk schedules no follow-up.");
        }

        var followUp = new ProjectTask { Id = Guid.NewGuid(), ProjectId = task.ProjectId, Title = task.Title };
        dbContext.ProjectTasks.Add(followUp);
        await dbContext.SaveChangesAsync(cancellationToken);
        // AO-23: the event about the change, published where the change is made, inside the execution: the platform
        // carries the keeper as its cause into the filters, so the application stamps nothing on it.
        var receipts = await triggers.PublishAsync(
            new SampleRoutineFollowUpScheduled(Guid.NewGuid(), task.ProjectId, followUp.Id),
            cancellationToken);
        // The application records who approved it: a person, or the switch in their place, and the agent's proposal
        // it executed.
        desk.Record(new SampleRoutineFollowUpRecord(handOff.ApprovalId, followUp.Id, SampleRoutinePlanningDesk.ScheduledCode, handOff.DecidedByActorId, handOff.WithoutApproval)
        {
            Execution = NhAssistantExecutionContext.Current,
            Triggers = receipts
        });
        var reported = await reports.ReportExecutionAsync(
            NhAssistantExecutionReport.For(handOff, NhAssistantExecutionOutcome.Completed, SampleRoutinePlanningDesk.ScheduledCode, SummaryOf(handOff, task.Title)),
            cancellationToken);
        return reported.Success ? TaskResult.Succeeded() : TaskResult.Failed(reported);
    }

    /// <summary>
    /// What the agent's thread reads about the follow-up: the task and who approved it, the switch as the
    /// evidence of a run without approval.
    /// </summary>
    private static string SummaryOf(NhAssistantProposalHandOff handOff, string title)
    {
        return handOff.WithoutApproval is { } evidence
            ? string.Create(
                CultureInfo.InvariantCulture,
                $"Scheduled the next \"{title}\" without approval, under version {evidence.SwitchVersion} of the switch that {evidence.SwitchedBy} set on {evidence.SwitchedAt:yyyy-MM-dd}.")
            : $"Scheduled the next \"{title}\".";
    }
}

/// <summary>
/// The sample executes two tools itself, and an application registers one executor
/// (<c>UseProposalExecutor</c>): this one hands each approved proposal to the executor of its tool, the order
/// desk (SPM-314) or the planning desk (SPM-410).
/// </summary>
public sealed class SampleProposalExecutor(IServiceProvider services) : INhAssistantProposalExecutor
{
    public Task<TaskResult> ExecuteAsync(NhAssistantProposalHandOff handOff, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(handOff);
        INhAssistantProposalExecutor executor = handOff.ToolId == ProjectRoutineTaskAiTools.ScheduleFollowUpToolId
            ? services.GetRequiredService<SampleRoutineFollowUpExecutor>()
            : services.GetRequiredService<SampleEquipmentOrderExecutor>();
        return executor.ExecuteAsync(handOff, cancellationToken);
    }
}
