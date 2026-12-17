using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Runtime;
using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.Chat.AspNet;

/// <summary>
/// The thread rules of a turn someone starts in an agent thread, shared by
/// <c>POST conversations/{id}/messages</c>, the decision endpoint and the application's channels
/// (<see cref="INhAssistantConversationTurns"/>, EC-1): the turn is the agent's request turn on the thread's
/// subject with its sender as initiator, an inline proposal is decided by a person the approval policy admits,
/// and a message while a run works waits for the next run.
/// </summary>
internal static class NhAssistantThreadTurns
{
    /// <summary>
    /// The agent side of a turn in <paramref name="thread"/>: its subject and run settings, bound to the
    /// request that starts it, for <paramref name="initiatorActorId"/>; <see langword="null"/> for the turn of
    /// an author the application does not know, which has no initiator.
    /// </summary>
    public static async Task<TaskResult<NhAssistantAgentTurnContext>> CreateRequestTurnAsync(
        IServiceProvider services,
        AssistantThread thread,
        string? initiatorActorId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(thread);
        var created = await services.GetRequiredService<NhAssistantAgentTurnFactory>().CreateAsync(
            thread.ConversationId,
            null,
            NhAssistantConversationKinds.Chat,
            initiatorActorId,
            thread.AccountableOwnerId,
            cancellationToken);
        return created.Success
            ? TaskResult<NhAssistantAgentTurnContext>.Succeeded(created.Data! with { IsRequestTurn = true })
            : created;
    }

    /// <summary>
    /// Leaves a message for the next run of the agent whose run owns the thread, as
    /// <c>POST conversations/{id}/messages</c> answers <c>202</c>: a person's message only when the person may
    /// start the agent by hand (K9), as <c>POST threads/start</c> decides; a message of an author the
    /// application does not know, which the agent allows, without an initiator. The message keeps its
    /// attachments (A13), which an agent that takes no files, or fewer, refuses now rather than in the run.
    /// </summary>
    public static async Task<NhAssistantQueuedMessageOutcome> QueueMessageAsync(
        IServiceProvider services,
        NhAssistantAgentTurnContext agentTurn,
        NhAssistantQueuedMessage message,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(agentTurn);
        ArgumentNullException.ThrowIfNull(message);
        NhAssistantStartClearance? clearance = null;
        if (message.ExternalAuthor is null)
        {
            var cleared = await services.GetRequiredService<NhAssistantManualStarts>().ClearAsync(
                agentTurn.Thread.AgentId,
                agentTurn.Subject.Subject,
                message.ActorId!,
                message.User!,
                cancellationToken);
            if (!cleared.Success)
            {
                // Anyone else finds the thread busy, as a busy chat is, and nothing is created for them.
                return NhAssistantQueuedMessageOutcome.NotCleared;
            }

            clearance = cleared.Data;
        }
        if (message.Files.Count > 0 && QueuedFilesRefusal(services, agentTurn.Thread.AgentId, message.Files.Count) is { } filesCode)
        {
            return new NhAssistantQueuedMessageOutcome(null, filesCode);
        }

        var receipt = await services.GetRequiredService<NhAssistantAgentTriggers>().FireAsync(
            new NhAssistantTriggerFire(
                NhAssistantTriggerIds.QueuedMessage,
                agentTurn.Thread.AgentId,
                agentTurn.Subject.Subject,
                message.ExternalAuthor is null ? message.ActorId : null,
                message.Text.Trim(),
                null,
                NhAssistantTriggerConflict.Coalesce,
                TimeSpan.Zero)
            {
                Files = message.Files,
                StartClearance = clearance,
                Channel = message.Channel,
                ExternalAuthor = message.ExternalAuthor,
                ClientMessageId = message.ClientMessageId
            },
            cancellationToken);
        return new NhAssistantQueuedMessageOutcome(receipt, null);
    }

    /// <summary>
    /// The agent side of the turn that continues after a decision of an inline proposal of
    /// <paramref name="thread"/>, as the decision endpoint builds it: the proposal must wait in the thread and
    /// belong to a person's turn there, not to a run, and <paramref name="actorId"/> must pass the approval
    /// policy as any approver does. The turn keeps its initiator, so a decision of someone else continues the
    /// initiator's turn; a turn of an author the application does not know has none and continues for the
    /// agent (EC-6).
    /// </summary>
    public static async Task<TaskResult<NhAssistantAgentTurnContext>> PrepareInlineDecisionAsync(
        IServiceProvider services,
        AssistantThread thread,
        Guid approvalId,
        string actorId,
        ClaimsPrincipal user,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(thread);
        var approval = await services.GetRequiredService<INhAssistantStore>().FindApprovalAsync(approvalId, cancellationToken);
        if (approval is null || approval.ConversationId != thread.ConversationId)
        {
            return Failed(NhAssistantErrorCodes.ApprovalNotFound, "The approval was not found.");
        }
        if (approval.RunId is not null)
        {
            // A run's proposal is decided through approvals/{approvalId}/decisions.
            return Failed(NhAssistantErrorCodes.ApprovalDecisionInvalid, "A run's proposal is decided as a proposal of the run.");
        }

        var check = await services.GetRequiredService<NhAssistantApproverCheck>().CheckAsync(
            approval,
            thread,
            actorId,
            user,
            cancellationToken);
        if (!check.Success)
        {
            return Failed(NhAssistantErrorCodes.ApprovalPolicyDenied, "The caller is not an approver of this proposal.");
        }

        // A person's turn always has its initiator; only the turn of an external author has none.
        return await CreateRequestTurnAsync(services, thread, approval.InitiatorActorId, cancellationToken);
    }

    /// <summary>
    /// Why a message to a busy agent thread may not wait with <paramref name="count"/> files: the agent
    /// takes no files, or fewer in one message. <see langword="null"/> when they may wait; the run opens
    /// them with the limits of the skill it works in.
    /// </summary>
    private static string? QueuedFilesRefusal(IServiceProvider services, string agentId, int count)
    {
        var limits = services.GetRequiredService<NhAssistantTurnFiles>().LimitsOfAgent(agentId);
        if (limits is null)
        {
            return NhAssistantErrorCodes.FilesNotAccepted;
        }

        return count > limits.MaxFilesPerTurn ? NhAssistantErrorCodes.FileCountLimit : null;
    }

    private static TaskResult<NhAssistantAgentTurnContext> Failed(string code, string message)
    {
        return TaskResult<NhAssistantAgentTurnContext>.Failed(code, message);
    }
}

/// <summary>
/// A message that waits for the next run of a busy agent thread: a person's, with their actor id and
/// principal, or one of an author the application does not know.
/// </summary>
internal sealed record NhAssistantQueuedMessage(
    string? ActorId,
    ClaimsPrincipal? User,
    NhAssistantExternalAuthor? ExternalAuthor,
    string Text,
    IReadOnlyList<NhAiFileReference> Files,
    string? Channel)
{
    /// <summary>
    /// The channel's id of the message, which the waiting input keeps; <see langword="null"/> for the
    /// endpoint's messages.
    /// </summary>
    public string? ClientMessageId { get; init; }
}

/// <summary>
/// What became of a message for a busy agent thread: the receipt of the run it waits for, a refusal of its
/// files, or neither when the sender may not leave a message for a run and finds the thread busy.
/// </summary>
internal sealed record NhAssistantQueuedMessageOutcome(NhAssistantTriggerReceipt? Receipt, string? FilesRefusal)
{
    public static NhAssistantQueuedMessageOutcome NotCleared { get; } = new(null, null);
}
