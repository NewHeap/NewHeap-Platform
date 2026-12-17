using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NewHeap.Platform.AI.AspNet;
using NewHeap.Platform.AI.Chat.Runs;
using NewHeap.Platform.Common.Actors;
using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.Chat.AspNet.AgentRuns;

/// <summary>
/// Whether a person may put a switch that lets an agent run a tool without approval in shadow or live (AO-19):
/// only when they could approve a proposal of that tool by that agent themselves, so nobody hands out a standing
/// approval they could not give once. It applies the checks of a decision (<see cref="NhAssistantApproverCheck"/>)
/// in their subject-free form, because a switch belongs to no proposal and no subject:
/// <list type="bullet">
/// <item>the tool's approve policies (<see cref="NhAiToolDescriptor.ApproverPolicies"/>: its <c>ApprovalPolicy</c>,
/// otherwise its authorization policies) must all pass;</item>
/// <item>every approval policy code resolves for the agent's runs of the tool (the agent's policy for the tool,
/// that of each of its skills and of each trigger that names one, else <c>trigger-default</c>) must not shut the
/// person out (<see cref="NhAssistantApproverCheck.MayQualifyWithoutSubjectAsync"/>): a policy whose approvers are
/// all authorization policies needs one the person passes, a subject role or the initiator can only be decided at
/// a proposal and never refuses here.</item>
/// </list>
/// Both hold in one scope where a proposal could wait: first without a resource, as the administration's own
/// policies are evaluated, so a division policy reads the division the person works in now; otherwise in one of the
/// divisions the application lists (<see cref="INhDivisionDirectory"/>), as the whole application in that division,
/// which also serves a person rebuilt outside a request. The application's approval policy selector is not asked:
/// it chooses per proposal, from its subject and arguments. An agent never passes. The person is the request's user
/// when they sent the request, otherwise the principal the factory rebuilds; an actor the platform knows as no
/// person is application code, whose change is the application's own decision, unless the caller knows the actor
/// is a person, as the agent builder does.
/// </summary>
internal sealed class NhAssistantWithoutApprovalApprovers(
    NhAssistantApproverCheck approvers,
    NhAssistantApprovalPolicies policies,
    NhAssistantRegistrationState registration,
    IServiceProvider services,
    ILogger<NhAssistantWithoutApprovalApprovers> logger)
{
    /// <summary>The purpose of the authorization resource of a division a switch is checked in.</summary>
    private const string Purpose = "approval";

    /// <summary>
    /// The refusal <see cref="NhAssistantErrorCodes.WithoutApprovalNotApprover"/> when <paramref name="actorId"/> could
    /// not approve a proposal of <paramref name="toolId"/> by <paramref name="agentId"/>; <see langword="null"/> when
    /// they could, or when the actor is application code.
    /// </summary>
    /// <param name="person">The caller knows the actor is a person, so one the platform cannot rebuild is refused
    /// instead of read as application code.</param>
    public async Task<TaskResult?> RefusalAsync(
        string agentId,
        string toolId,
        string actorId,
        bool person,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(agentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(toolId);
        ArgumentException.ThrowIfNullOrWhiteSpace(actorId);
        if (actorId.StartsWith(NhAssistantAgentEvents.AgentActorPrefix, StringComparison.Ordinal))
        {
            // An agent never approves, so it never hands out an approval either.
            return Refused(agentId, toolId, "an agent");
        }

        var principal = await NhAssistantCallerPrincipal.ResolveAsync(services, agentId, actorId, cancellationToken);
        if (principal is null)
        {
            return person ? Refused(agentId, toolId, "a person the platform cannot rebuild") : null;
        }

        var applying = PoliciesOf(agentId, toolId);
        await foreach (var scope in ScopesAsync(cancellationToken))
        {
            if (await MayApproveInAsync(toolId, applying, principal, scope))
            {
                return null;
            }
        }

        return Refused(agentId, toolId, "in no scope the tool's approve policies and the approval policies");
    }

    /// <summary>
    /// Whether the person passes the tool's approve policies and is shut out by none of the approval policies in
    /// <paramref name="scope"/>.
    /// </summary>
    private async Task<bool> MayApproveInAsync(
        string toolId,
        IReadOnlyList<NhAiApprovalPolicy> applying,
        ClaimsPrincipal principal,
        NhAiSubjectAuthorizationResource? scope)
    {
        if (!await approvers.SatisfiesToolPoliciesAsync(toolId, () => ValueTask.FromResult<ClaimsPrincipal?>(principal), scope))
        {
            return false;
        }

        foreach (var policy in applying)
        {
            if (!await approvers.MayQualifyWithoutSubjectAsync(policy, principal, scope))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Where a proposal could wait, without a subject: first no resource at all, then the whole application in
    /// each division the application lists.
    /// </summary>
    private async IAsyncEnumerable<NhAiSubjectAuthorizationResource?> ScopesAsync(
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        yield return null;
        if (services.GetService<INhDivisionDirectory>() is not { } directory)
        {
            yield break;
        }

        foreach (var division in await directory.ListAsync(NhDivisionInfo.MaxListLimit, cancellationToken))
        {
            yield return new NhAiSubjectAuthorizationResource(
                NhAiSystemSubjects.ForDivision(division.Id),
                NhAiSubjectInfo.CreateScopeKey(null, division.Id),
                division.Id,
                Purpose);
        }
    }

    /// <summary>
    /// The approval policies code resolves for a run of the agent with the tool: without a skill and trigger, in
    /// each of the agent's skills, and for each trigger of the agent that names a policy, by id.
    /// </summary>
    private IReadOnlyList<NhAiApprovalPolicy> PoliciesOf(string agentId, string toolId)
    {
        var found = new Dictionary<string, NhAiApprovalPolicy>(StringComparer.Ordinal);
        void Add(NhAiApprovalPolicy policy)
        {
            found.TryAdd(policy.Id, policy);
        }

        Add(policies.Resolve(agentId, toolId, triggerId: null, isRun: true));
        if (registration.AgentRuns.TryGetValue(agentId, out var options))
        {
            foreach (var skillId in options.Skills.Keys)
            {
                Add(policies.Resolve(agentId, toolId, triggerId: null, isRun: true, skillId));
            }
        }

        foreach (var trigger in registration.Triggers.Values)
        {
            if (string.Equals(trigger.AgentId, agentId, StringComparison.Ordinal) && trigger.ApprovalPolicyId is not null)
            {
                Add(policies.Resolve(agentId, toolId, trigger.Id, isRun: true));
            }
        }

        return found.Values.OrderBy(policy => policy.Id, StringComparer.Ordinal).ToArray();
    }

    private TaskResult Refused(string agentId, string toolId, string reason)
    {
        // Content-free: why it was refused, never the person's claims.
        logger.LogInformation(
            "A switch of agent {AgentId} for running tool {ToolId} without approval was refused: the person could not approve such a proposal ({Reason}).",
            agentId,
            toolId,
            reason);
        return TaskResult.Failed(
            NhAssistantErrorCodes.WithoutApprovalNotApprover,
            "Only a person who could approve a proposal of this tool may let it run without approval or try it in shadow.");
    }
}
