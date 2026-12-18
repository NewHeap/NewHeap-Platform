namespace NewHeap.Platform.AI.Chat;

/// <summary>
/// The approved proposal of an agent that the application executes now (AO-23): set while the platform calls the
/// application's <see cref="INhAssistantProposalExecutor"/> with a hand-off, after a person's approval or a live
/// switch's (AO-3), and cleared afterwards. Read <see cref="Current"/> in the code the executor runs, such as a
/// service that makes the change and publishes the application's event about it, to know that the change is the
/// agent's: which agent, which proposal and run, on which subject and whether a switch approved it.
/// <para>
/// It is ambient (<see cref="AsyncLocal{T}"/>) and flows where .NET's execution context flows: into code the
/// executor awaits, and into a task it starts inside it (<c>Task.Run</c> or a task it does not await), also
/// after <see cref="INhAssistantProposalExecutor.ExecuteAsync"/> returned. It does not flow into work stored to
/// run later, such as a background operation, a scheduled job or a message on a bus, nor into the application's
/// report (<see cref="INhAssistantProposalExecutionReports"/>) made from elsewhere: copy what that work needs
/// from <see cref="Current"/> into its own request, or stamp the cause on the event it publishes.
/// </para>
/// <para>
/// An event the application publishes with <c>INhAssistantAgentTriggers.PublishAsync</c> inside it carries the
/// agent as its cause into the named filters of trigger events (<see cref="NhAssistantTriggerFilterContext.Cause"/>),
/// so a <c>not-own-change</c> filter skips the agent's own change without a cause scope of the application's own.
/// </para>
/// </summary>
/// <param name="AgentId">The agent that proposed the change.</param>
/// <param name="AgentActorId">The actor the agent acts as in its runs, as
/// <see cref="NhAssistantTriggerFilterContext.AgentActorId"/> names it for the agent's triggers.</param>
/// <param name="ApprovalId">The approved proposal, as <see cref="NhAssistantProposalHandOff.ApprovalId"/>.</param>
/// <param name="ProposalId">The proposal's id in its payload, as <see cref="NhAssistantProposalHandOff.ProposalId"/>.</param>
/// <param name="ToolId">The tool the application executes.</param>
/// <param name="Subject">The object the proposal waited at, as <see cref="NhAssistantProposalHandOff.Subject"/>.</param>
public sealed record NhAssistantExecutionContext(
    string AgentId,
    string AgentActorId,
    Guid ApprovalId,
    Guid ProposalId,
    string ToolId,
    NhAiSubjectRef Subject)
{
    private static readonly AsyncLocal<NhAssistantExecutionContext?> CurrentContext = new();

    /// <summary>
    /// The approved proposal the application executes in the current asynchronous flow; <see langword="null"/>
    /// outside an execution.
    /// </summary>
    public static NhAssistantExecutionContext? Current => CurrentContext.Value;

    /// <summary>
    /// The agent run that made the proposal; <see langword="null"/> for a proposal the application recorded for a
    /// person and for one of a person's own turn.
    /// </summary>
    public Guid? RunId { get; init; }

    /// <summary>The tenant of the hand-off, as <see cref="NhAssistantProposalHandOff.TenantId"/>.</summary>
    public string? TenantId { get; init; }

    /// <summary>
    /// An administrator's live switch approved the proposal in place of a person (AO-3), as
    /// <see cref="NhAssistantProposalHandOff.WithoutApproval"/> says; <see langword="false"/> for a person's approval.
    /// </summary>
    public bool ApprovedWithoutApproval { get; init; }

    /// <summary>
    /// A person approved it inline in their own conversation (<see cref="NhAssistantProposalHandOff.Inline"/>).
    /// </summary>
    public bool Inline { get; init; }

    /// <summary>The proposal's execution attempt of this hand-off, as <see cref="NhAssistantProposalHandOff.Attempt"/>.</summary>
    public int Attempt { get; init; }

    /// <summary>
    /// Makes <paramref name="context"/> current until the returned handle is disposed, which restores the context
    /// that was current before.
    /// </summary>
    internal static IDisposable Enter(NhAssistantExecutionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var previous = CurrentContext.Value;
        CurrentContext.Value = context;
        return new Restore(previous);
    }

    private sealed class Restore(NhAssistantExecutionContext? previous) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            CurrentContext.Value = previous;
        }
    }
}

/// <summary>
/// The agent's work an application event was published in (AO-23), which a named filter of a trigger event reads as
/// <see cref="NhAssistantTriggerFilterContext.Cause"/>: the agent's approved proposal that the application executes
/// (<see cref="NhAssistantExecutionContext"/>), or the agent's own tool call or rule in one of its runs or
/// consultations (<see cref="NhAiAgentInvocationScopes.Current"/>, its own work). A person's own turn, a job and a
/// request of a person outside agent work have no cause.
/// </summary>
/// <param name="AgentId">The agent whose work it is.</param>
/// <param name="AgentActorId">The actor the agent acts as; compare it with
/// <see cref="NhAssistantTriggerFilterContext.AgentActorId"/>.</param>
/// <param name="Subject">The object the agent works on: the proposal's object, or the subject of the agent's turn.
/// Compare it with <see cref="NhAssistantTriggerFilterContext.Subject"/> to skip only a change on the same object.</param>
/// <param name="Source">Where the cause comes from, one of <see cref="NhAssistantTriggerCauseSources"/>.</param>
public sealed record NhAssistantTriggerCause(
    string AgentId,
    string AgentActorId,
    NhAiSubjectRef Subject,
    string Source)
{
    /// <summary>The agent run of the work; <see langword="null"/> outside a run.</summary>
    public Guid? RunId { get; init; }

    /// <summary>
    /// The approved proposal the application executes, for <see cref="NhAssistantTriggerCauseSources.ApplicationExecution"/>;
    /// <see langword="null"/> otherwise.
    /// </summary>
    public Guid? ApprovalId { get; init; }

    /// <summary>
    /// The tool of that proposal, for <see cref="NhAssistantTriggerCauseSources.ApplicationExecution"/>;
    /// <see langword="null"/> otherwise.
    /// </summary>
    public string? ToolId { get; init; }

    /// <summary>A live switch approved that proposal in place of a person (AO-3).</summary>
    public bool ApprovedWithoutApproval { get; init; }

    /// <summary>
    /// The cause of the current asynchronous flow: the application's execution of an approved proposal first, then
    /// the agent's own work in a turn; <see langword="null"/> without either.
    /// </summary>
    internal static NhAssistantTriggerCause? Current()
    {
        if (NhAssistantExecutionContext.Current is { } execution)
        {
            return new NhAssistantTriggerCause(
                execution.AgentId,
                execution.AgentActorId,
                execution.Subject,
                NhAssistantTriggerCauseSources.ApplicationExecution)
            {
                RunId = execution.RunId,
                ApprovalId = execution.ApprovalId,
                ToolId = execution.ToolId,
                ApprovedWithoutApproval = execution.ApprovedWithoutApproval
            };
        }

        if (NhAiAgentInvocationScopes.Current is { IsAgentWork: true } scope)
        {
            return new NhAssistantTriggerCause(
                scope.AgentId,
                scope.AgentActorId,
                scope.Subject.Subject,
                NhAssistantTriggerCauseSources.AgentWork)
            {
                RunId = scope.AgentRunId
            };
        }

        return null;
    }
}

/// <summary>
/// Where a <see cref="NhAssistantTriggerCause"/> comes from.
/// </summary>
public static class NhAssistantTriggerCauseSources
{
    /// <summary>The application executes the agent's approved proposal (<see cref="NhAssistantExecutionContext"/>).</summary>
    public const string ApplicationExecution = "application-execution";

    /// <summary>The agent's own tool call or rule in its run or consultation.</summary>
    public const string AgentWork = "agent-work";
}
