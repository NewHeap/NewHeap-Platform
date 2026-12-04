using NewHeap.Platform.AI.Chat;

namespace SampleProjectManagement.Api.Composition;

/// <summary>
/// Forwards the ratings people give the assistant's answers to the application's analytics; the
/// sample writes a structured log entry per rating and per withdrawal. The text is a person's words
/// about their work, so it stays in the assistant's store instead of the log.
/// </summary>
public sealed class SampleMessageFeedbackLog(ILogger<SampleMessageFeedbackLog> logger) : INhAssistantMessageFeedbackSink
{
    public ValueTask RecordAsync(NhAssistantMessageFeedback feedback, CancellationToken cancellationToken)
    {
        if (feedback.Withdrawn)
        {
            logger.LogInformation(
                "A {Rating} rating of an answer of agent {AgentId} version {AgentVersion} was withdrawn.",
                feedback.Rating,
                feedback.AgentId,
                feedback.AgentVersion);
            return ValueTask.CompletedTask;
        }

        logger.LogInformation(
            "Agent {AgentId} version {AgentVersion} received a {Rating} rating ({Category}) of an answer in conversation {ConversationId}.",
            feedback.AgentId,
            feedback.AgentVersion,
            feedback.Rating,
            feedback.Category ?? "no reason",
            feedback.ConversationId);
        return ValueTask.CompletedTask;
    }
}
