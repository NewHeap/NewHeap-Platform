using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Governance;

namespace NewHeap.Platform.AI.Chat.AspNet.AgentRuns;

/// <summary>
/// Queues the execution of a proposal a live switch approved in place of a person (AO-3) with the same
/// operation a person's approval queues, so the proposal passes the execution checks and is handed to the
/// application at once.
/// </summary>
internal sealed class NhAssistantApprovedProposalQueue(NhAssistantProposalDecisions decisions) : INhAssistantApprovedProposalQueue
{
    public Task EnqueueAsync(AssistantApproval approval, AssistantThread thread, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(approval);
        ArgumentNullException.ThrowIfNull(thread);
        return decisions.EnqueueExecutionAsync(approval, thread, cancellationToken);
    }
}
