using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NewHeap.Platform.AspNet.Common;
using NewHeap.Platform.Common.Models;
using SampleProjectManagement.Api.Composition;
using SampleProjectManagement.Api.Models;
using SampleProjectManagement.Api.Services;

namespace SampleProjectManagement.Api.Controllers;

/// <summary>
/// SPM-421: a project's team channel, a fake chat tool many people read, in which they talk with the team
/// channel assistant. A project approver binds the channel in the portal; the channel's provider then delivers
/// every message and every answer to an approval card with the binding token, so those calls carry no sign-in.
/// <see cref="SampleTeamChannel"/> runs each message in the assistant's thread on the project through the
/// platform's <c>INhAssistantConversationTurns</c>. SPM-422: with joining in on, a message without a mention is
/// kept as context and the assistant's rules decide whether it answers.
/// </summary>
[ApiController]
[Route("assistant-team-channel")]
public sealed class AssistantTeamChannelController(SampleTeamChannel channel) : ControllerBase
{
    [HttpPost("bindings")]
    [Authorize(Policy = SampleAssistantComposition.AccessPolicy)]
    [EndpointSummary("Bind a project's team channel to the assistant")]
    [EndpointDescription("A project approver binds the project's team channel to the team channel assistant, in their active division: the assistant's thread on the project opens, and the answer carries the binding token with which the channel's provider delivers its messages. allowGuests lets people the application does not know write to the assistant; joinIn lets the assistant keep messages without a mention as context and join in. 400 without an active division, 401 without a sign-in, 403 without the assistant's access policy, for someone who is no approver of the project (sample-team-channel-binding-not-allowed) or from an impersonation session (assistant-not-allowed-while-impersonating), 404 for a project the person cannot see (assistant-subject-not-found).")]
    [ProducesResponseType<AssistantTeamChannelBindingViewModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<AssistantChannelErrorViewModel>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<AssistantChannelErrorViewModel>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<AssistantChannelErrorViewModel>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Bind([FromBody] AssistantTeamChannelBindingMutateModel model, CancellationToken cancellationToken)
    {
        if (HttpContext.GetUserId() is not { } userId)
        {
            return Unauthorized();
        }
        if (HttpContext.GetActiveDivisionId() is not { } divisionId)
        {
            return BadRequest(new AssistantChannelErrorViewModel(SampleTeamChannel.DeliveryInvalidCode));
        }

        var bound = await channel.BindAsync(HttpContext.User, userId, model.ProjectId, divisionId, model.AllowGuests, model.JoinIn, cancellationToken);
        if (!bound.Success)
        {
            return Refusal(bound);
        }

        var binding = bound.Data!;
        return Ok(new AssistantTeamChannelBindingViewModel(binding.Token, binding.ExpiresAt, binding.ThreadId));
    }

    [HttpPost("deliveries")]
    [AllowAnonymous]
    [EndpointSummary("Deliver a message of the team channel")]
    [EndpointDescription("The team channel's provider delivers one message of the bound channel with its binding token. A message that mentions the assistant starts a turn in the assistant's thread on the project, as the sender: a person of the application (senderId user:{id}) with the project's role and the assistant's own rights, or a guest as an external author when the binding lets guests write, on the assistant's budget within its daily limit. The answer carries the assistant's text and, when a change waits for a project approver, the approval card; while a run works in the thread the message waits for the next run (queued). A message without a mention is kept as context and offered to the assistant's rules when the binding lets it join in (kept), and left alone otherwise (ignored). 400 for an unknown, altered or expired token or an invalid message, 403 for a guest the binding does not let write, a sender who may no longer sign in or a person who may not type in the thread, 404 for a thread the sender cannot reach, 409 when the delivery repeats one, 429 once the thread took the day's turns of guests or context messages.")]
    [ProducesResponseType<AssistantTeamChannelReplyViewModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<AssistantChannelErrorViewModel>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<AssistantChannelErrorViewModel>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<AssistantChannelErrorViewModel>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<AssistantChannelErrorViewModel>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<AssistantChannelErrorViewModel>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Deliver([FromBody] AssistantTeamChannelDeliveryMutateModel model, CancellationToken cancellationToken)
    {
        var delivered = await channel.DeliverAsync(
            new SampleTeamChannelDelivery(model.DeliveryId, model.Token, model.SenderId, model.SenderName, model.Text, model.MentionsAssistant),
            cancellationToken);
        return delivered.Success ? Ok(ToViewModel(delivered.Data!)) : Refusal(delivered);
    }

    [HttpPost("decisions")]
    [AllowAnonymous]
    [EndpointSummary("Decide an approval card in the team channel")]
    [EndpointDescription("The team channel's provider delivers a sender's answer to an approval card with the binding token. A person of the application decides as themselves, when the project's resolver gives them the approver role and the proposal's policy admits them, and the answer carries the resumed turn's result. A guest decides nothing (sample-team-channel-guest-cannot-decide). 400 for an unknown, altered or expired token, 403 for a guest, a sender who may no longer sign in or someone who may not decide the proposal (assistant-approval-policy-denied), 404 for an unknown approval, 409 for a proposal that no longer waits or changed since the card.")]
    [ProducesResponseType<AssistantTeamChannelReplyViewModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<AssistantChannelErrorViewModel>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<AssistantChannelErrorViewModel>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<AssistantChannelErrorViewModel>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<AssistantChannelErrorViewModel>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Decide([FromBody] AssistantTeamChannelDecisionMutateModel model, CancellationToken cancellationToken)
    {
        var decided = await channel.DecideAsync(
            new SampleTeamChannelDecision(model.Token, model.SenderId, model.ApprovalId, model.ProposalHash, model.Approve),
            cancellationToken);
        return decided.Success ? Ok(ToViewModel(decided.Data!)) : Refusal(decided);
    }

    private static AssistantTeamChannelReplyViewModel ToViewModel(SampleTeamChannelReply reply)
    {
        return new AssistantTeamChannelReplyViewModel(
            reply.Status,
            reply.Code,
            reply.Text,
            reply.Approval is null
                ? null
                : new AssistantChannelApprovalViewModel(reply.Approval.ApprovalId, reply.Approval.ProposalHash, reply.Approval.Summary));
    }

    private IActionResult Refusal(TaskResult result)
    {
        var code = result.GetResultItems()
            .Select(item => item.Name)
            .FirstOrDefault(name => !string.IsNullOrWhiteSpace(name)) ?? SampleTeamChannel.DeliveryInvalidCode;
        return StatusCode(SampleTeamChannel.StatusOf(code), new AssistantChannelErrorViewModel(code));
    }
}
