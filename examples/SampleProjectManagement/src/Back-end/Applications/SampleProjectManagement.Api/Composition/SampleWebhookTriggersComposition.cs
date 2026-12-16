using NewHeap.Platform.AI.Chat;
using NewHeap.Platform.AI.Chat.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.Entities;
using SampleProjectManagement.Core.Services;

namespace SampleProjectManagement.Api.Composition;

/// <summary>
/// SPM-416: webhook triggers as data (AO-10). Code decides that administrators may give the intake reviewer
/// webhook triggers without a deploy, and the limits every call of such a trigger meets: the largest body,
/// the calls per minute per trigger, how far a call's timestamp may be off, and how long the previous secret
/// still verifies calls after a rotation. An administrator then defines the trigger in the administration,
/// as <see cref="ReviewBoardTrigger"/> shows: a message every run receives, and the field of the payload
/// that names the project. The platform generates the trigger's secret, stores it protected and gives it out
/// once; the review board signs every call with it, as it signs the webhook trigger in code of SPM-275. The
/// trigger starts in shadow like every data trigger, and its body reaches the reviewer's rules as the event's
/// payload, never as instructions. Call it after <c>AddSampleIntakeReviewer</c>.
/// </summary>
public static class SampleWebhookTriggersComposition
{
    /// <summary>The trigger an administrator defines; its address is <c>{prefix}/triggers/review-board-verdict</c>.</summary>
    public const string ReviewBoardTriggerId = "review-board-verdict";

    /// <summary>The field of the review board's payload that holds the project's id.</summary>
    public const string ProjectField = "project.id";

    /// <summary>The largest call the review board sends, in bytes.</summary>
    public const int MaxBodyBytes = 16_384;

    /// <summary>The most verified calls of one trigger per minute.</summary>
    public const int MaxCallsPerMinute = 30;

    /// <summary>
    /// The trigger as an administrator saves it in the administration (<c>PUT
    /// admin/agents/{id}/triggers/{triggerId}</c>): a signed call of the review board about one project. The
    /// message is the administrator's; the verdict in the body reaches the rules as the payload only.
    /// </summary>
    public static NhAssistantDataTriggerRequest ReviewBoardTrigger { get; } = new(
        NhAssistantDataTriggerSources.Webhook,
        Message: "The review board sent its verdict on this project. Read it from the payload and propose the status it asks for.",
        DebounceSeconds: 0,
        Reason: "The review board reports its verdicts by webhook.")
    {
        SubjectType = ProjectSubjects.Type,
        SubjectField = ProjectField
    };

    public static IServiceCollection AddSampleWebhookTriggers(this IServiceCollection services)
    {
        // A second AddNewHeapAssistant call extends the assistant registered by AddSampleAssistant.
        services.AddNewHeapAssistant(assistant => assistant
            .UseWebhookTriggersAsData(webhooks => webhooks
                .ForAgent(SampleIntakeReviewerComposition.AgentId)
                .MaxBodyBytes(MaxBodyBytes)
                .MaxCallsPerMinute(MaxCallsPerMinute)
                .AllowedClockSkew(TimeSpan.FromMinutes(5))
                .PreviousSecretValidFor(TimeSpan.FromHours(24))));
        return services;
    }
}
