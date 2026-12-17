using NewHeap.Platform.AI;
using NewHeap.Platform.AI.Chat;
using NewHeap.Platform.AI.Chat.AspNet;
using SampleProjectManagement.Api.Services;
using SampleProjectManagement.Core.Services;

namespace SampleProjectManagement.Api.Composition;

/// <summary>
/// SPM-421: composes the team channel assistant, the agent people reach from a project's team channel, a
/// fake chat tool many people read next to the messaging app of SPM-332. The channel's conversation about a
/// project is the agent's thread on that project (<c>UseChannelThreads</c>): the project's resolver decides
/// who reads it in the portal, who types in it and who decides its proposals, and the agent works with its
/// own rights only, so its answers show what the agent may read whoever asked. People the application does
/// not know write in it as external authors within the agent's daily limit (SPM-421), and messages that do
/// not address the agent are kept as context; the application's own event lets the agent's rules decide
/// whether to join in (SPM-422). The application's binding of a team channel to a project decides whether
/// unknown senders write there and whether the agent joins in (<see cref="SampleTeamChannel"/>).
/// Call it after <c>AddSampleIntakeReviewer</c>, which registers the project subject type; the host must call
/// <c>AddAssistantAgentRuns</c> inside <c>WithBackgroundOperations</c>.
/// </summary>
public static class SampleTeamChannelComposition
{
    public const string AgentId = "sample-team-channel-assistant";

    /// <summary>
    /// The channel the turns of the team channel name, which every message keeps and the portal shows as
    /// "via Team channel".
    /// </summary>
    public const string Channel = "team-channel";

    public const string ChannelName = "Team channel";

    public const string TriggerId = "team-channel-message";

    public const string ApprovalPolicyId = "team-channel-changes";

    /// <summary>
    /// The turns of people the application does not know that one project's channel thread takes per day.
    /// </summary>
    public const int ExternalTurnsPerDay = 3;

    /// <summary>
    /// The messages one project's channel thread keeps per day without a mention of the agent.
    /// </summary>
    public const int ContextMessagesPerDay = 200;

    public static IServiceCollection AddSampleTeamChannel(this IServiceCollection services)
    {
        services.AddNewHeapAssistant(assistant => assistant
            .AddAgent(new NhAssistantAgentDefinition(
                Id: AgentId,
                Version: 1,
                DisplayNameKey: "nh-assistant.agents.sample-team-channel-assistant.name",
                DescriptionKey: "nh-assistant.agents.sample-team-channel-assistant.description",
                ProfileName: SampleAssistantComposition.ProfileName,
                Instructions: ProjectAiAssets.TeamChannelAssistantInstructions,
                ToolSelectors: [ProjectAiTools.SearchToolId, ProjectAiTools.ChangeStatusToolId],
                Autonomy: NhAiAutonomyLevel.Execute,
                RequiredPolicy: SampleAssistantComposition.AccessPolicy))
            .AddApprovalPolicy(ApprovalPolicyId, policy => policy
                .Lifetime(TimeSpan.FromDays(3))
                .Approvers(NhAiApprovers.SubjectRole(NhAiSubjectRole.Approver)))
            .ConfigureAgent(AgentId, agent => agent
                .WorksOn(ProjectSubjects.Type)
                // EC-2: the agent's own rights decide what a channel turn reads and changes, whoever wrote.
                // It may propose a status change; the search of a person's division is not granted, so a
                // channel turn never shows the sender's own search results to everyone in the channel.
                .Grant(ProjectAiTools.ChangeStatusToolId)
                .UseApprovalPolicy(ApprovalPolicyId)
                // SPM-422: its runs start at the rules, which decide whether it joins in; a person's
                // message in the thread goes to the model.
                .UseRuleHandler<SampleTeamChannelRules>()
                .Budget(
                    NhAssistantAgentBudget.PerDay(toolCalls: 50, tokens: 50_000),
                    maxConcurrentRuns: 2,
                    maxRunsPerSubjectPerDay: 50))
            .UseChannelThreads(channels => channels
                .ForAgent(AgentId, agent => agent
                    .AllowExternalAuthors(new NhAssistantChannelLimits(PerThreadPerDay: ExternalTurnsPerDay, MaxMessageChars: 2_000))
                    .AllowContextMessages(new NhAssistantChannelLimits(PerThreadPerDay: ContextMessagesPerDay, MaxMessageChars: 2_000)))
                .ForSubjectTypes(ProjectSubjects.Type)
                .Channel(Channel, ChannelName))
            // SPM-422: the application raises its own event for a message the agent kept as context.
            .AddTrigger<SampleTeamChannelMessagePosted>(TriggerId, trigger => trigger
                .StartAgent(AgentId)
                .Subject(ProjectSubjects.Type, evt => ProjectSubjects.IdOf(evt.ProjectId))
                // The thread already holds the message as context; the event only says what happened, and
                // its payload carries the text for the rules.
                .Message(_ => "A message in the team channel did not mention the assistant.")
                .Payload(evt => new SampleTeamChannelJoinIn(evt.Text))
                .Dedupe(evt => evt.DeliveryId)
                .OnBusy(NhAssistantTriggerConflict.Coalesce, TimeSpan.Zero)));
        services.AddScoped<SampleTeamChannel>();
        return services;
    }
}

/// <summary>
/// SPM-422: a message reached a project's team channel without addressing the assistant, and the channel's
/// binding lets the assistant join in. The application raises it after the platform kept the message as
/// context of the project's thread.
/// </summary>
public sealed record SampleTeamChannelMessagePosted(string DeliveryId, Guid ProjectId, string Text);

/// <summary>
/// What a message in the team channel tells the assistant's rules.
/// </summary>
public sealed record SampleTeamChannelJoinIn(string Text);

/// <summary>
/// SPM-422: the team channel assistant's rules decide cheaply whether it joins in, before any model call:
/// a question about a project hands the run over to the model, which answers in the project's thread; small
/// talk ends the run without a model. A message someone addressed to the agent while a run worked always goes
/// to the model.
/// </summary>
public sealed class SampleTeamChannelRules : INhAssistantAgentRuleHandler
{
    public Task<NhAssistantRuleResult> RunAsync(NhAssistantRuleContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Inputs.Any(input => input.TriggerId != SampleTeamChannelComposition.TriggerId))
        {
            return Task.FromResult(NhAssistantRuleResult.HandOver("Someone in the team channel addressed the assistant."));
        }

        var question = context.Inputs
            .Select(input => input.GetPayload<SampleTeamChannelJoinIn>()?.Text)
            .OfType<string>()
            .LastOrDefault(IsQuestionAboutProject);
        return Task.FromResult(question is null
            ? NhAssistantRuleResult.Done("Small talk in the team channel; the assistant stays out.")
            : NhAssistantRuleResult.HandOver("Someone in the team channel asked about the project: " + question));
    }

    /// <summary>
    /// Whether a message asks something about the project: a question that names the project, its status,
    /// its deadline or its tasks.
    /// </summary>
    public static bool IsQuestionAboutProject(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Contains('?')
            && new[] { "project", "status", "deadline", "task" }.Any(word => text.Contains(word, StringComparison.OrdinalIgnoreCase));
    }
}
