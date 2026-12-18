using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NewHeap.Platform.AI;
using NewHeap.Platform.AI.Chat;
using NewHeap.Platform.AI.Chat.AspNet;
using SampleProjectManagement.Api.Services;
using SampleProjectManagement.Core.Services;
using SampleProjectManagement.DAL;
using SampleProjectManagement.DAL.Entities;

namespace SampleProjectManagement.Api.Composition;

/// <summary>
/// SPM-409 to SPM-411: running routine work without approval, within bounds (AO-1, AO-2, AO-3, AO-5). The task
/// keeper is an agent without a model whose rules are a rule script stored as data (<see cref="RoutineScript"/>):
/// every working-day evening it ticks off a routine task of each running project (<c>project-tasks.complete</c>)
/// and has the planning desk schedule its next occurrence (<c>project-tasks.schedule-follow-up</c>). Both tools allow in
/// code that an administrator lets the keeper run them without approval, and the keeper's ceiling lets its rule
/// scripts use those switches (<c>AllowWithoutApproval</c> on <c>UseRuleScriptsAsData</c>): first in shadow,
/// where every write still waits for a project approver, then live. The switch remembers the keeper's live
/// script; a new live version reads as shadow until an administrator puts it live again (SPM-409).
/// <para>
/// The application executes the follow-ups itself (<c>ExecuteInApplication</c> with <c>AllowWithoutApproval</c>):
/// a live switch approves the follow-up in place of a person and hands it to the planning desk with the switch as
/// evidence, which the desk records instead of an approver and reports back at once (SPM-410).
/// </para>
/// <para>
/// The application's bounds (<c>ConfigureWithoutApproval</c>, for every agent of the sample): at most
/// <see cref="MaxRunsPerDay"/> runs without approval per agent, tool and day, after which a call becomes the
/// proposal it would have been, and a switch returns to shadow by itself after
/// <see cref="FallbackAfterFailures"/> failed, stale or uncertain outcomes within a day, audited and told to the
/// administrator who put it live. An administrator may set a lower daily maximum with a switch, and an
/// installation may lower everything with <c>NewHeap:AI:Assistant:WithoutApproval</c>, down to
/// <c>ShadowOnly</c>, where nothing runs alone whatever the switches say (SPM-411).
/// </para>
/// <para>
/// AO-23: the planning desk publishes <see cref="SampleRoutineFollowUpScheduled"/> where it schedules a follow-up, as
/// the trigger event <see cref="FollowUpScheduledEvent"/>. Its filter <see cref="NotOwnChangeFilter"/> reads the cause
/// the platform carries for an event published inside the execution of an agent's approved proposal
/// (<c>NhAssistantTriggerFilterContext.IsOwnChange</c>), so a trigger of the keeper on the event skips the keeper's own
/// follow-up on the project without a cause stamped on the event.
/// </para>
/// <para>
/// The application's own data may lower the setting further for the next call: an administrator pauses running
/// without approval in the sample's setting (<see cref="SampleAssistantAutonomy"/>), which
/// <see cref="SampleAutonomySource"/> reads for every call, and the administration names it where it reports the
/// setting (SPM-437).
/// </para>
/// Call it after <c>AddSampleIntakeReviewer</c>, which registers the project subject type and the task tool, and
/// <c>AddSampleEquipmentOrders</c>, whose order desk shares the application's executor.
/// </summary>
public static class SampleRoutineTasksComposition
{
    public const string AgentId = "sample-task-keeper";
    public const string TriggerId = "routine-tasks-evening";
    public const string ApprovalPolicyId = "routine-tasks";

    /// <summary>How long the planning desk may take to report after a hand-off.</summary>
    public static readonly TimeSpan ReportWithin = TimeSpan.FromHours(4);

    /// <summary>The application's most runs without approval per agent, tool and day.</summary>
    public const int MaxRunsPerDay = 20;

    /// <summary>After how many failed, stale or uncertain outcomes within a day a live switch returns to shadow.</summary>
    public const int FallbackAfterFailures = 3;

    /// <summary>AO-23: the trigger event of a scheduled follow-up, which data triggers name.</summary>
    public const string FollowUpScheduledEvent = "project.routine-follow-up-scheduled";

    /// <summary>AO-23: the filter of that event that skips an agent's own follow-up on the project.</summary>
    public const string NotOwnChangeFilter = "not-own-change";

    /// <summary>
    /// The script an administrator saves as the keeper's rules (SPM-409): the body of an async function that reads
    /// the project's routine tasks, ticks off the first one and has its next occurrence scheduled, the two writes
    /// the ceiling allows per run; one task per round keeps the round within the sample's tool calls per turn. A
    /// write that needs approval returns a proposal while its switch is off or in shadow; the script then leaves
    /// the follow-up for a later round. It is data, not code.
    /// </summary>
    public const string RoutineScript = """
        const routine = await tools.project_tasks_list_routine_v1({ projectId: subject.id });
        if (!routine.success) {
          handOver("The project's routine tasks could not be read (" + routine.code + ").");
          return;
        }
        if (routine.data.length === 0) {
          done("No routine task is open.");
          return;
        }
        const task = routine.data[0];
        const completed = await tools.project_tasks_complete_v1({ taskId: task.id });
        if (!completed.success) {
          done("The routine task \"" + task.title + "\" waits for approval (" + completed.code + ").");
          return;
        }
        const followUp = await tools.project_tasks_schedule_follow_up_v1({ taskId: task.id });
        done("Ticked off \"" + task.title + "\"; its follow-up is " + (followUp.success ? "scheduled" : followUp.code) + ".");
        """;

    public static IServiceCollection AddSampleRoutineTasks(this IServiceCollection services)
    {
        services.TryAddScoped<ProjectRoutineTaskAiTools>();
        services.TryAddSingleton<SampleRoutinePlanningDesk>();
        services.TryAddScoped<SampleRoutineFollowUpExecutor>();
        services.TryAddScoped<SampleEquipmentOrderExecutor>();
        services.TryAddSingleton<SampleAssistantAutonomy>();
        services.AddNewHeapPlatformAI(ai => ai.AddGeneratedToolCatalog<ProjectRoutineTaskAiToolsNhAiCatalog>());

        services.AddNewHeapAssistant(assistant => assistant
            .AddAgent(new NhAssistantAgentDefinition(
                Id: AgentId,
                Version: 1,
                DisplayNameKey: "nh-assistant.agents.sample-task-keeper.name",
                DescriptionKey: "nh-assistant.agents.sample-task-keeper.description",
                ProfileName: SampleAssistantComposition.ProfileName,
                Instructions: ProjectAiAssets.ProjectTaskKeeperInstructions,
                ToolSelectors:
                [
                    ProjectRoutineTaskAiTools.ListRoutineToolId,
                    ProjectTaskAiTools.CompleteToolId,
                    ProjectRoutineTaskAiTools.ScheduleFollowUpToolId
                ],
                // Execute: a write runs where its approval allows it, here under an administrator's live switch.
                Autonomy: NhAiAutonomyLevel.Execute,
                RequiredPolicy: SampleAssistantComposition.AccessPolicy))
            .AddApprovalPolicy(ApprovalPolicyId, policy => policy
                .Mode(NhAiApprovalMode.Deferred)
                .Lifetime(TimeSpan.FromDays(3))
                .Approvers(NhAiApprovers.SubjectRole(NhAiSubjectRole.Approver))
                .BindTo(NhAiApprovalBinding.ToolContract))
            .ConfigureAgent(AgentId, agent => agent
                .WorksOn(ProjectSubjects.Type)
                .HideFromChat()
                .Grant(
                    ProjectRoutineTaskAiTools.ListRoutineToolId,
                    ProjectTaskAiTools.CompleteToolId,
                    ProjectRoutineTaskAiTools.ScheduleFollowUpToolId)
                .UseApprovalPolicy(ApprovalPolicyId))
            // AO-2: the keeper may have rule scripts that tick off tasks and schedule their follow-ups, two writes
            // per task, and the administrator's switches apply to their writes. Its writes still count toward the
            // writes per run and pass every guard.
            .UseRuleScriptsAsData(scripts => scripts
                .ForAgent(AgentId, ceiling => ceiling
                    .AllowWrites(ProjectTaskAiTools.CompleteToolId, ProjectRoutineTaskAiTools.ScheduleFollowUpToolId)
                    .MaxWritesPerRun(2)
                    .AllowWithoutApproval()))
            // AO-3: the planning desk executes follow-ups itself; a live switch may approve them in place of a person.
            .ExecuteInApplication(
                ProjectRoutineTaskAiTools.ScheduleFollowUpToolId,
                ReportWithin,
                execution => execution.AllowWithoutApproval())
            // One executor for the application: the order desk and the planning desk.
            .UseProposalExecutor<SampleProposalExecutor>()
            // AO-1 and AO-5: the application's ceiling and bounds of running without approval, for every agent.
            .ConfigureWithoutApproval(options =>
            {
                options.Mode = NhAssistantWithoutApprovalSetting.Allowed;
                options.MaxRunsPerDay = MaxRunsPerDay;
                options.FallbackAfterFailures = FallbackAfterFailures;
                options.FallbackPeriod = TimeSpan.FromDays(1);
            })
            // AO-23: a data trigger on a scheduled follow-up selects the filter, so the keeper's own follow-up, which the
            // planning desk publishes inside the execution of the keeper's approved proposal, does not start the keeper
            // on that project again.
            .AddTriggerEvent<SampleRoutineFollowUpScheduled>(FollowUpScheduledEvent, evt => evt
                .Description("The next occurrence of a routine task of a project was scheduled.")
                .Subject(ProjectSubjects.Type, scheduled => ProjectSubjects.IdOf(scheduled.ProjectId))
                .Message(scheduled => $"A follow-up of a routine task of project {scheduled.ProjectId:D} was scheduled.")
                .Dedupe(scheduled => scheduled.EventId.ToString("N"))
                .Filter(
                    NotOwnChangeFilter,
                    "Skips a follow-up that the agent's own approved proposal scheduled on this project.",
                    (_, trigger) => !trigger.IsOwnChange))
            // AO-24: the sample's own setting may pause running without approval for the whole application, read for
            // every call; it only lowers what code and configuration allow, and the administration names it (SPM-437).
            .AddWithoutApprovalModeSource<SampleAutonomySource>()
            .AddScheduledTrigger(TriggerId, schedule => schedule
                .StartAgent(AgentId)
                .Cron("0 18 * * 1-5", SampleDeadlineAlertsComposition.TimeZone)
                .Subjects(ProjectsWithRoutineTasks)
                .Message(tick => $"Evening round: tick off the routine tasks of project {tick.Subject.Id}.")
                .MaxSubjectsPerTick(100)
                .OnBusy(NhAssistantTriggerConflict.Ignore)));
        return services;
    }

    /// <summary>
    /// The running projects with an open routine task: the subjects of the evening round, server-side on SQL
    /// Server and PostgreSQL alike.
    /// </summary>
    private static async IAsyncEnumerable<NhAiSubjectRef> ProjectsWithRoutineTasks(
        IServiceProvider services,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var dbContext = services.GetRequiredService<SampleProjectManagementDbContext>();
        var projectIds = await dbContext.Projects
            .AsNoTracking()
            .Where(project => project.Status == ProjectStatus.Active
                && project.Tasks.Any(task => !task.IsCompleted && task.Title.StartsWith(ProjectRoutineTaskAiTools.RoutinePrefix)))
            .OrderBy(project => project.Id)
            .Select(project => project.Id)
            .Take(100)
            .ToListAsync(cancellationToken);
        foreach (var projectId in projectIds)
        {
            yield return ProjectSubjects.For(projectId);
        }
    }
}
