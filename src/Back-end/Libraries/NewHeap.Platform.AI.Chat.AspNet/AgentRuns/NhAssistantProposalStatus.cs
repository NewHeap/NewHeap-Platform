using Microsoft.Extensions.DependencyInjection;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Runs;
using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.Chat.AspNet.AgentRuns;

/// <summary>
/// Reads a proposal's status by its id for the application's own code, without a person (AO-20): a background
/// flow that waits for a proposal it recorded, or that a run or a hand-off named, learns whether people decided
/// it, whether it expired or was withdrawn, and how its execution ended, without reading the assistant's
/// tables. It is a server API; there is no endpoint for it, and it checks no person's access, so show what it
/// reads only to people the application lets see the agent's work on the subject.
/// </summary>
public interface INhAssistantProposalStatus
{
    /// <summary>
    /// The status of the proposal <paramref name="approvalId"/> (the approval id a rule's
    /// <c>ProposeAsync</c>, <see cref="INhAssistantProposals.ProposeForAsync"/> or a hand-off names), content-free:
    /// its status, tool, agent, subject, run, policy, when it was created, expires, was decided and executed,
    /// and the execution's code; never the arguments, the presentation, a reason or a result. It reads a proposal
    /// of an agent thread and one of a person's chat.
    /// <para>
    /// With <paramref name="tenantId"/> it reads only a proposal of that tenant, or of the whole application when
    /// the tenant takes part in it, as <see cref="INhAssistantAgentRunLookup.FindRunAsync"/> does; another tenant's
    /// proposal reads as unknown. An unknown id fails with <c>assistant-approval-not-found</c>; it never throws
    /// for one.
    /// </para>
    /// </summary>
    Task<TaskResult<NhAssistantProposalStatusInfo>> GetAsync(
        Guid approvalId,
        string? tenantId = null,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// A proposal's status as <see cref="INhAssistantProposalStatus.GetAsync"/> reads it for the application (AO-20).
/// Content-wise it holds identifiers, codes and times only.
/// </summary>
/// <param name="ApprovalId">The proposal.</param>
/// <param name="ProposalId">The proposal's id in its payload (<see cref="NhAiProposal.ProposalId"/>).</param>
/// <param name="Status">Its status, one of <see cref="NhAssistantApprovalStatuses"/>, such as <c>pending</c>,
/// <c>approved</c>, <c>rejected</c>, <c>expired</c>, <c>withdrawn</c>, <c>stale</c>, <c>awaiting-application</c>,
/// <c>executed</c>, <c>execution-failed</c> or <c>execution-unknown</c>.</param>
/// <param name="ToolId">The tool it proposes.</param>
/// <param name="AgentId">The agent whose proposal it is.</param>
/// <param name="Subject">The object it waits at: the subject of the agent's thread. A proposal of a person's chat
/// names its first target, or the whole application (<see cref="NhAiSystemSubjects.Global"/>).</param>
/// <param name="CreatedAt">When it was recorded.</param>
/// <param name="ExpiresAt">Until when people may decide it, on the application's clock; after an escalation the
/// escalation's end.</param>
public sealed record NhAssistantProposalStatusInfo(
    Guid ApprovalId,
    Guid ProposalId,
    string Status,
    string ToolId,
    string AgentId,
    NhAiSubjectRef Subject,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt)
{
    /// <summary>
    /// How it waits for a decision: <c>deferred</c> or <c>inline</c> (<see cref="NhAssistantApprovalModes"/>).
    /// </summary>
    public string Mode { get; init; } = NhAssistantApprovalModes.Deferred;

    /// <summary>The agent thread or the person's chat it waits in.</summary>
    public Guid ConversationId { get; init; }

    /// <summary>
    /// The run that made it; <see langword="null"/> for a proposal the application recorded for a person and
    /// for one of a person's turn.
    /// </summary>
    public Guid? RunId { get; init; }

    /// <summary>The tenant of the thread or chat; <see langword="null"/> for the whole application's work.</summary>
    public string? TenantId { get; init; }

    /// <summary>The approval policy it waits or waited under; <see langword="null"/> in a person's own chat.</summary>
    public string? PolicyId { get; init; }

    /// <summary>
    /// Whether people may decide it now: it is <c>pending</c> and its expiry has not passed on the application's
    /// clock. A pending proposal past its expiry is closed as expired, or escalated, by the next pass of the run
    /// maintenance.
    /// </summary>
    public bool CanBeDecided { get; init; }

    /// <summary>
    /// When its approval policy escalated it; <see langword="null"/> when it was not escalated. An escalated
    /// proposal that expires is withdrawn at the end of its escalation.
    /// </summary>
    public DateTimeOffset? EscalatedAt { get; init; }

    /// <summary>
    /// Who decided it: a person's actor id, the platform (<c>assistant-system</c>) for a switch's approval or an
    /// administrator who withdrew it; <see langword="null"/> while nobody did and for an expiry.
    /// </summary>
    public string? DecidedByActorId { get; init; }

    /// <summary>When it was decided, on the application's clock; <see langword="null"/> while it was not.</summary>
    public DateTimeOffset? DecidedAt { get; init; }

    /// <summary>
    /// An administrator's live switch approved it in place of a person (AO-3); <see cref="DecidedByActorId"/> is
    /// then the platform.
    /// </summary>
    public bool ApprovedWithoutApproval { get; init; }

    /// <summary>When its execution ended; <see langword="null"/> while it did not.</summary>
    public DateTimeOffset? ExecutedAt { get; init; }

    /// <summary>
    /// The code of its execution: the application's report code for a tool the application executes (such as
    /// <c>order-placed</c>), or the platform's code such as <c>report-overdue</c> or a failure code;
    /// <see langword="null"/> without one.
    /// </summary>
    public string? ExecutionCode { get; init; }

    /// <summary>
    /// Until when the platform waits for the application's report of a proposal handed to it; <see langword="null"/>
    /// for every other proposal.
    /// </summary>
    public DateTimeOffset? ExecutionReportDueAt { get; init; }

    /// <summary>Whether the proposal is closed and nothing more happens to it.</summary>
    public bool IsClosed => NhAssistantApprovalStatuses.IsClosed(Status);
}

internal sealed class NhAssistantProposalStatusReader(
    INhAssistantStore store,
    NhAssistantRunStore runs,
    NhAssistantTenancy tenancy,
    IServiceProvider services) : INhAssistantProposalStatus
{
    /// <summary>
    /// The application's clock (a registered <see cref="TimeProvider"/>, otherwise the system clock), which a
    /// proposal's lifetime follows.
    /// </summary>
    private readonly TimeProvider _applicationClock = services.GetService<TimeProvider>() ?? TimeProvider.System;

    public async Task<TaskResult<NhAssistantProposalStatusInfo>> GetAsync(
        Guid approvalId,
        string? tenantId = null,
        CancellationToken cancellationToken = default)
    {
        var approval = await store.FindApprovalAsync(approvalId, cancellationToken);
        if (approval is null)
        {
            return NotFound();
        }

        if (await runs.FindThreadByConversationAsync(approval.ConversationId, cancellationToken) is { } thread)
        {
            if (tenantId is not null && !tenancy.Reaches(thread, tenantId))
            {
                return NotFound();
            }

            return TaskResult<NhAssistantProposalStatusInfo>.Succeeded(
                InfoOf(approval, thread.AgentId, new NhAiSubjectRef(thread.SubjectType, thread.SubjectId), thread.TenantId));
        }

        // A person's chat belongs to no object: it reads in the chat's own tenant only.
        var conversation = await store.FindShareableConversationAsync(approval.ConversationId, cancellationToken);
        if (conversation is null
            || (tenantId is not null && !string.Equals(conversation.TenantId, tenantId, StringComparison.Ordinal)))
        {
            return NotFound();
        }

        return TaskResult<NhAssistantProposalStatusInfo>.Succeeded(
            InfoOf(approval, conversation.AgentId, NhAssistantApplicationExecutions.ChatSubjectOf(approval), conversation.TenantId));
    }

    private NhAssistantProposalStatusInfo InfoOf(
        AssistantApproval approval,
        string agentId,
        NhAiSubjectRef subject,
        string? tenantId)
    {
        return new NhAssistantProposalStatusInfo(
            approval.Id,
            approval.ProposalId,
            approval.Status,
            approval.ToolId,
            agentId,
            subject,
            approval.CreatedAt,
            approval.ExpiresAt)
        {
            Mode = approval.Mode,
            ConversationId = approval.ConversationId,
            RunId = approval.RunId,
            TenantId = tenantId,
            PolicyId = approval.PolicyId,
            CanBeDecided = approval.Status == NhAssistantApprovalStatuses.Pending
                && approval.ExpiresAt > _applicationClock.GetUtcNow(),
            EscalatedAt = approval.EscalatedAt,
            DecidedByActorId = approval.DecidedByActorId,
            DecidedAt = approval.DecidedAt,
            ApprovedWithoutApproval = string.Equals(
                approval.WithoutApprovalMark,
                NhAssistantWithoutApprovalMarks.Approved,
                StringComparison.Ordinal),
            ExecutedAt = approval.ExecutedAt,
            ExecutionCode = approval.ExecutionResultCode,
            ExecutionReportDueAt = approval.ExecutionReportDueAt
        };
    }

    private static TaskResult<NhAssistantProposalStatusInfo> NotFound()
    {
        return TaskResult<NhAssistantProposalStatusInfo>.Failed(NhAssistantErrorCodes.ApprovalNotFound, "The proposal was not found.");
    }
}
