using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Runtime;

namespace NewHeap.Platform.AI.Chat.Governance;

/// <summary>
/// The administrator's key of running a tool without approval (FB82): the switch an administrator stored
/// for the agent and the tool, read from the database for every call so switching off applies at once.
/// It answers only for a call the model, a step or the agent's rules make in an assistant turn, and only for
/// the contract the switch was made for; a call that does not fit every rule a proposal of it would meet
/// stays off, so it becomes the proposal it was. The application's setting (AO-1) is read for every call
/// too, with the application's own sources of it (AO-24): under <c>ShadowOnly</c> a live switch reads as shadow,
/// under <c>Off</c> as off. A live switch of an
/// agent whose rule scripts may run without approval reads as shadow once another rule script went live
/// (AO-2). Live, the call takes a run of the day within the daily maximum (AO-5); beyond it the call becomes
/// the proposal it would have been, marked as held. For a tool the application executes, a live switch does
/// not run the call: it approves the call's proposal, which the interceptor then hands to the application
/// (AO-3).
/// </summary>
internal sealed class NhAssistantWithoutApprovalSwitches(
    NhAssistantWithoutApprovalStore store,
    NhAssistantWithoutApprovalRuns runs) : INhAiWithoutApprovalSwitches
{
    public async ValueTask<NhAiWithoutApprovalDecision> DecideAsync(
        NhAiToolDescriptor descriptor,
        NhAiInvocationContext context,
        object arguments,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(arguments);

        var call = NhAssistantExecutionScope.CurrentCall;
        if (call?.Interceptor is not { } interceptor
            || !string.Equals(call.Descriptor.Id, descriptor.Id, StringComparison.Ordinal)
            || call.ProposalId is not null
            || string.IsNullOrWhiteSpace(context.AgentId))
        {
            return NhAiWithoutApprovalDecision.Off;
        }

        var setting = await runs.InEffectAsync(cancellationToken);
        if (setting.Mode == NhAssistantWithoutApprovalSetting.Off)
        {
            // Nothing runs without approval in this application, and nothing is recorded as such.
            return NhAiWithoutApprovalDecision.Off;
        }

        var current = await store.FindCurrentAsync(context.AgentId, descriptor.Id, cancellationToken);
        if (current is null
            || !string.Equals(current.ContractHash, descriptor.ContractHash, StringComparison.Ordinal))
        {
            // Never switched, or switched for another contract of the tool.
            return NhAiWithoutApprovalDecision.Off;
        }

        var mode = setting.Reads(NhAssistantWithoutApprovalModes.ToMode(current.Mode));
        if (mode == NhAiWithoutApprovalMode.Off
            || !await interceptor.FitsWithoutApprovalAsync(descriptor, context, arguments, call, cancellationToken))
        {
            return NhAiWithoutApprovalDecision.Off;
        }
        if (mode == NhAiWithoutApprovalMode.Live
            && await runs.ScriptChangedAsync(current, interceptor.AgentSource, cancellationToken))
        {
            // New code earns the trust again: the switch reads as shadow until it is put live again.
            mode = NhAiWithoutApprovalMode.Shadow;
        }
        if (mode == NhAiWithoutApprovalMode.Shadow)
        {
            return new NhAiWithoutApprovalDecision(NhAiWithoutApprovalMode.Shadow, current.Version);
        }

        var approvesProposal = interceptor.ExecutesInApplication(descriptor.Id);
        var reservation = await runs.ReserveAsync(
            current,
            setting,
            call,
            interceptor.ConversationId,
            interceptor.RunId,
            call.RuleCall,
            approvesProposal,
            cancellationToken);
        if (reservation is null)
        {
            // The day's maximum is reached: the call becomes the proposal it would have been, saying why.
            call.WithoutApprovalHeld = current.Version;
            return NhAiWithoutApprovalDecision.Off;
        }

        call.WithoutApproval = reservation;
        // The application executes the tool: the switch approves the proposal the call becomes, which the
        // interceptor hands to the application; the platform never runs the tool's function here.
        return approvesProposal
            ? NhAiWithoutApprovalDecision.Off
            : new NhAiWithoutApprovalDecision(NhAiWithoutApprovalMode.Live, current.Version);
    }
}
