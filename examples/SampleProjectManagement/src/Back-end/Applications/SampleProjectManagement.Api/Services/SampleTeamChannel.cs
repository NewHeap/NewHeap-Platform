using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using NewHeap.Platform.AI;
using NewHeap.Platform.AI.Chat;
using NewHeap.Platform.AI.Chat.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AspNet.Common.DAL.Entities;
using NewHeap.Platform.AspNet.Common.Services;
using NewHeap.Platform.Common.Identity.Claims;
using NewHeap.Platform.Common.Models;
using SampleProjectManagement.Api.Composition;
using SampleProjectManagement.Core.Services;

namespace SampleProjectManagement.Api.Services;

/// <summary>
/// SPM-421: a project's team channel, a fake chat tool many people read, in which they talk with the team
/// channel assistant next to the messaging app of SPM-332. The transport stays the application's: a project
/// approver binds the project's team channel in the portal, which issues a binding token that names the project
/// and the binding's choices, and the provider delivers every message of the channel with that token to
/// <c>POST assistant-team-channel/deliveries</c>, without a sign-in. The channel's conversation about the project
/// is the agent's thread on the project, which the platform's <see cref="INhAssistantConversationTurns"/> serves
/// (<c>UseChannelThreads</c>):
/// <list type="bullet">
/// <item>A sender the application knows writes as that person, rebuilt from the user store as their own
/// sign-in would be: the project's resolver decides whether they type in the thread, and the turn follows the
/// thread rules, with the agent's own rights only.</item>
/// <item>A sender the application does not know writes as an <see cref="NhAssistantExternalAuthor"/> when the
/// binding lets guests write: the model reads their name, the turn runs on the agent's budget, and the agent's
/// daily limit refuses the turn after the last one allowed.</item>
/// <item>A change the assistant proposes waits for a project approver, who decides it from the channel
/// (<c>POST assistant-team-channel/decisions</c>) or in the portal; a guest decides nothing.</item>
/// <item>A message while a run works in the thread waits for the next run.</item>
/// <item>SPM-422: with joining in on, a message without a mention of the assistant is kept as context of the
/// thread (<see cref="INhAssistantConversationTurns.PostContextAsync(NhAssistantDecidingPerson, Guid, NhAssistantConversationMessage, NhAssistantConversationTurnOptions, CancellationToken)"/>),
/// and the application raises its own event (<see cref="SampleTeamChannelMessagePosted"/>), whose rules let the
/// assistant answer a question about the project and stay out of small talk.</item>
/// </list>
/// Every message keeps the channel, so the portal shows it "via Team channel".
/// </summary>
public sealed class SampleTeamChannel(
    INhAssistantConversationTurns turns,
    INhAssistantAgentTriggers triggers,
    INhUserManager<NhUser> users,
    INhAuthenticationService authentication,
    IDataProtectionProvider dataProtection)
{
    /// <summary>
    /// The refusal of a delivery whose binding token this application did not issue or that expired, or of a
    /// delivery without text or sender.
    /// </summary>
    public const string DeliveryInvalidCode = "sample-team-channel-delivery-invalid";

    /// <summary>
    /// The refusal of a sender the application does not know in a channel whose binding lets no guests write.
    /// </summary>
    public const string GuestsNotAllowedCode = "sample-team-channel-guests-not-allowed";

    /// <summary>
    /// The refusal of a decision a guest delivered: only a person the project's resolver gives the approver
    /// role decides.
    /// </summary>
    public const string GuestCannotDecideCode = "sample-team-channel-guest-cannot-decide";

    /// <summary>
    /// The refusal of a known sender who does not exist or may no longer sign in.
    /// </summary>
    public const string SenderUnavailableCode = "sample-team-channel-sender-unavailable";

    /// <summary>
    /// The refusal of a binding by someone who is no approver of the project.
    /// </summary>
    public const string BindingNotAllowedCode = "sample-team-channel-binding-not-allowed";

    /// <summary>
    /// The prefix the fake provider gives a member it knows as a user of the application: <c>user:</c> and the
    /// user's id. Any other id is a guest of the channel.
    /// </summary>
    public const string UserSenderPrefix = "user:";

    /// <summary>
    /// How long a binding stays valid before an approver binds the channel again.
    /// </summary>
    public static readonly TimeSpan BindingLifetime = TimeSpan.FromDays(90);

    private const string Purpose = "SampleProjectManagement.TeamChannel.v1";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly ITimeLimitedDataProtector _tokens = dataProtection.CreateProtector(Purpose).ToTimeLimitedDataProtector();

    /// <summary>
    /// The HTTP status of a refusal with <paramref name="code"/>: the channel's own codes first, then the status
    /// the portal's endpoints give a platform code.
    /// </summary>
    public static int StatusOf(string code)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        return code switch
        {
            DeliveryInvalidCode => StatusCodes.Status400BadRequest,
            GuestsNotAllowedCode or GuestCannotDecideCode or SenderUnavailableCode or BindingNotAllowedCode => StatusCodes.Status403Forbidden,
            _ => NhAssistantHttpStatuses.Of(code)
        };
    }

    /// <summary>
    /// Binds the project's team channel to the assistant for <paramref name="userId"/>, an approver of the
    /// project in their own session: it opens the assistant's thread on the project and issues the token the
    /// provider delivers the channel's messages with. <paramref name="allowGuests"/> lets people the application
    /// does not know write there, <paramref name="joinIn"/> lets the assistant join in without a mention.
    /// </summary>
    public async Task<TaskResult<SampleTeamChannelBinding>> BindAsync(
        ClaimsPrincipal user,
        Guid userId,
        Guid projectId,
        Guid divisionId,
        bool allowGuests,
        bool joinIn,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (user.HasClaim(claim => claim.Type == NhPlatformClaimTypes.ImpersonateOriginUserId))
        {
            return TaskResult<SampleTeamChannelBinding>.Failed(
                NhAssistantErrorCodes.NotAllowedWhileImpersonating,
                "An impersonation session binds no team channel of the person it acts as.");
        }

        var person = new NhAssistantDecidingPerson(user, userId.ToString("D"), TenantId: null);
        var opened = await turns.OpenThreadAsync(
            person,
            SampleTeamChannelComposition.AgentId,
            ProjectSubjects.For(projectId),
            OptionsOf(divisionId),
            cancellationToken);
        if (!opened.Success)
        {
            return TaskResult<SampleTeamChannelBinding>.Failed(opened);
        }
        if (opened.Data!.Role is not NhAiSubjectRole.Approver)
        {
            return TaskResult<SampleTeamChannelBinding>.Failed(BindingNotAllowedCode, "Only an approver of the project binds its team channel.");
        }

        var expiresAt = DateTimeOffset.UtcNow.Add(BindingLifetime);
        var binding = new BindingToken(projectId, divisionId, opened.Data.ConversationId, allowGuests, joinIn);
        return TaskResult<SampleTeamChannelBinding>.Succeeded(new SampleTeamChannelBinding(
            _tokens.Protect(JsonSerializer.Serialize(binding, Json), expiresAt),
            expiresAt,
            opened.Data.ConversationId));
    }

    /// <summary>
    /// Takes one message the provider delivered from the bound channel: a mention of the assistant starts a
    /// turn in the project's thread, as the sender; any other message is kept as context and offered to the
    /// assistant's rules when the binding lets it join in, and is left alone otherwise. The delivery id is the
    /// message's client message id, so a delivery the provider repeats is refused
    /// (<c>assistant-message-duplicate</c>).
    /// </summary>
    public async Task<TaskResult<SampleTeamChannelReply>> DeliverAsync(
        SampleTeamChannelDelivery delivery,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(delivery);
        if (ReadBinding(delivery.Token) is not { } binding
            || string.IsNullOrWhiteSpace(delivery.Text)
            || string.IsNullOrWhiteSpace(delivery.SenderId))
        {
            return TaskResult<SampleTeamChannelReply>.Failed(DeliveryInvalidCode, "The delivery does not belong to a bound team channel.");
        }

        var sender = await SenderAsync(binding, delivery.SenderId, delivery.SenderName, cancellationToken);
        if (!sender.Success)
        {
            return TaskResult<SampleTeamChannelReply>.Failed(sender);
        }

        var message = new NhAssistantConversationMessage(delivery.Text) { ClientMessageId = delivery.DeliveryId };
        var (person, guest) = sender.Data;
        if (delivery.MentionsAssistant)
        {
            // The provider's webhook may give up; the thread holds the answer.
            var options = OptionsOf(binding.DivisionId) with { KeepTurnAfterCallerLeaves = true };
            var sent = guest is null
                ? await turns.SendAsync(person!, binding.ThreadId, message, options, cancellationToken)
                : await turns.SendAsync(guest, binding.ThreadId, message, options, cancellationToken);
            return sent.Success
                ? TaskResult<SampleTeamChannelReply>.Succeeded(ReplyOf(sent.Data!))
                : TaskResult<SampleTeamChannelReply>.Failed(sent);
        }
        if (!binding.JoinIn)
        {
            // The message is the channel's own; the assistant neither reads nor keeps it.
            return TaskResult<SampleTeamChannelReply>.Succeeded(new SampleTeamChannelReply(SampleTeamChannelReplyStatuses.Ignored, null, null, null));
        }

        var kept = guest is null
            ? await turns.PostContextAsync(person!, binding.ThreadId, message, OptionsOf(binding.DivisionId), cancellationToken)
            : await turns.PostContextAsync(guest, binding.ThreadId, message, OptionsOf(binding.DivisionId), cancellationToken);
        if (!kept.Success)
        {
            return TaskResult<SampleTeamChannelReply>.Failed(kept);
        }

        // SPM-422: the application's own event; the assistant's rules decide whether it joins in.
        await triggers.PublishAsync(
            new SampleTeamChannelMessagePosted(delivery.DeliveryId, binding.ProjectId, delivery.Text.Trim()),
            cancellationToken);
        return TaskResult<SampleTeamChannelReply>.Succeeded(new SampleTeamChannelReply(SampleTeamChannelReplyStatuses.Kept, null, null, null));
    }

    /// <summary>
    /// Decides the approval card a sender answered in the channel, as that person: the project's resolver and
    /// the proposal's policy decide whether they may. A guest decides nothing.
    /// </summary>
    public async Task<TaskResult<SampleTeamChannelReply>> DecideAsync(
        SampleTeamChannelDecision decision,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(decision);
        if (ReadBinding(decision.Token) is not { } binding || string.IsNullOrWhiteSpace(decision.ProposalHash))
        {
            return TaskResult<SampleTeamChannelReply>.Failed(DeliveryInvalidCode, "The decision does not belong to a bound team channel.");
        }
        if (!decision.SenderId.StartsWith(UserSenderPrefix, StringComparison.Ordinal))
        {
            return TaskResult<SampleTeamChannelReply>.Failed(GuestCannotDecideCode, "A guest of the channel decides no proposal.");
        }

        var sender = await SenderAsync(binding, decision.SenderId, null, cancellationToken);
        if (!sender.Success)
        {
            return TaskResult<SampleTeamChannelReply>.Failed(sender);
        }

        var decided = await turns.DecideAsync(
            sender.Data.Person!,
            binding.ThreadId,
            decision.ApprovalId,
            new NhAssistantConversationDecision(
                decision.Approve ? NhAssistantProposalDecision.Approve : NhAssistantProposalDecision.Reject,
                decision.ProposalHash),
            OptionsOf(binding.DivisionId),
            cancellationToken);
        return decided.Success
            ? TaskResult<SampleTeamChannelReply>.Succeeded(ReplyOf(decided.Data!))
            : TaskResult<SampleTeamChannelReply>.Failed(decided);
    }

    /// <summary>
    /// The sender of a delivery: a person the application knows, rebuilt from the user store as their own
    /// sign-in would authenticate them, or a guest of the channel when the binding lets guests write.
    /// </summary>
    private async Task<TaskResult<(NhAssistantDecidingPerson? Person, NhAssistantExternalAuthor? Guest)>> SenderAsync(
        BindingToken binding,
        string senderId,
        string? senderName,
        CancellationToken cancellationToken)
    {
        if (!senderId.StartsWith(UserSenderPrefix, StringComparison.Ordinal))
        {
            if (!binding.AllowGuests)
            {
                return TaskResult<(NhAssistantDecidingPerson?, NhAssistantExternalAuthor?)>.Failed(GuestsNotAllowedCode, "The channel's binding lets no guests write.");
            }

            // The provider vouches for the guest's id and name; the application keeps both as they came.
            return TaskResult<(NhAssistantDecidingPerson?, NhAssistantExternalAuthor?)>.Succeeded(
                (null, new NhAssistantExternalAuthor(SampleTeamChannelComposition.Channel, senderId, string.IsNullOrWhiteSpace(senderName) ? senderId : senderName)));
        }

        if (!Guid.TryParse(senderId[UserSenderPrefix.Length..], out var userId)
            || await users.FindByIdAsync(userId.ToString()) is null
            || !await authentication.MaySignInAsync(userId, cancellationToken))
        {
            return TaskResult<(NhAssistantDecidingPerson?, NhAssistantExternalAuthor?)>.Failed(SenderUnavailableCode, "The sender does not exist or may not sign in.");
        }

        var claims = await users.GetValidClaimsByUserIdAsync(userId, true, cancellationToken);
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SampleTeamChannelComposition.Channel));
        // A host with tenants passes the tenant the person signs in with; the sample has none.
        return TaskResult<(NhAssistantDecidingPerson?, NhAssistantExternalAuthor?)>.Succeeded(
            (new NhAssistantDecidingPerson(principal, userId.ToString("D"), TenantId: null), null));
    }

    private static NhAssistantConversationTurnOptions OptionsOf(Guid divisionId)
    {
        return new NhAssistantConversationTurnOptions(SampleTeamChannelComposition.Channel)
        {
            ActiveDivisionId = divisionId
        };
    }

    /// <summary>
    /// What the channel shows after a turn: its status and code, the assistant's text and the approval card a
    /// project approver answers.
    /// </summary>
    private static SampleTeamChannelReply ReplyOf(NhAssistantConversationTurnResult result)
    {
        var text = result.Message is null
            ? null
            : string.Concat(result.Message.Parts.OfType<NhAssistantTextPartDto>().Select(part => part.Text));
        var approval = result.PendingApprovals.FirstOrDefault();
        return new SampleTeamChannelReply(
            result.Status,
            result.ErrorCode,
            string.IsNullOrWhiteSpace(text) ? null : text,
            approval is null ? null : new SampleAssistantChannelApproval(approval.ApprovalId, approval.ProposalHash, approval.Summary));
    }

    private BindingToken? ReadBinding(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<BindingToken>(_tokens.Unprotect(token, out _), Json);
        }
        catch (Exception exception) when (exception is System.Security.Cryptography.CryptographicException or FormatException or JsonException)
        {
            // Forged, altered or expired.
            return null;
        }
    }

    /// <summary>
    /// What a binding names: the project, its division, the assistant's thread on it, and whether guests write
    /// and the assistant joins in.
    /// </summary>
    private sealed record BindingToken(Guid ProjectId, Guid DivisionId, Guid ThreadId, bool AllowGuests, bool JoinIn);
}

/// <summary>
/// The binding token of a project's team channel, until when it is valid, and the assistant's thread on the
/// project, which the portal opens.
/// </summary>
public sealed record SampleTeamChannelBinding(string Token, DateTimeOffset ExpiresAt, Guid ThreadId);

/// <summary>
/// A message the team channel's provider delivered: its own id, the binding token, the sender's id and name
/// as the channel knows them, the text and whether it mentions the assistant.
/// </summary>
public sealed record SampleTeamChannelDelivery(
    string DeliveryId,
    string Token,
    string SenderId,
    string? SenderName,
    string Text,
    bool MentionsAssistant);

/// <summary>
/// An answer to an approval card in the team channel: the binding token, the sender, the approval and the
/// proposal hash the card showed, and whether the sender approves.
/// </summary>
public sealed record SampleTeamChannelDecision(string Token, string SenderId, Guid ApprovalId, string ProposalHash, bool Approve);

/// <summary>
/// What the team channel shows after a delivery: the turn's status, or <see cref="SampleTeamChannelReplyStatuses.Kept"/>
/// and <see cref="SampleTeamChannelReplyStatuses.Ignored"/> for a message without a mention; the turn's code,
/// the assistant's text and the approval card.
/// </summary>
public sealed record SampleTeamChannelReply(
    string Status,
    string? Code,
    string? Text,
    SampleAssistantChannelApproval? Approval);

/// <summary>
/// The statuses of a delivery without a mention of the assistant, next to a turn's statuses.
/// </summary>
public static class SampleTeamChannelReplyStatuses
{
    /// <summary>
    /// The message is kept as context of the project's thread and offered to the assistant's rules.
    /// </summary>
    public const string Kept = "kept";

    /// <summary>
    /// The binding does not let the assistant join in: it neither reads nor keeps the message.
    /// </summary>
    public const string Ignored = "ignored";
}
