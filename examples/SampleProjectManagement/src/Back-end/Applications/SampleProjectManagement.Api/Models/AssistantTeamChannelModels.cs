using System.ComponentModel.DataAnnotations;

namespace SampleProjectManagement.Api.Models;

/// <summary>
/// SPM-421: a project approver binds the project's team channel to the team channel assistant.
/// </summary>
public sealed class AssistantTeamChannelBindingMutateModel
{
    /// <summary>
    /// The project whose team channel is bound.
    /// </summary>
    [Required]
    public Guid ProjectId { get; set; }

    /// <summary>
    /// Whether people the application does not know, such as guests of the channel, may write to the assistant.
    /// </summary>
    public bool AllowGuests { get; set; }

    /// <summary>
    /// SPM-422: whether the assistant keeps messages without a mention as context and may join in.
    /// </summary>
    public bool JoinIn { get; set; }
}

/// <summary>
/// SPM-421: a message the team channel's provider delivers to <c>POST assistant-team-channel/deliveries</c>.
/// </summary>
public sealed class AssistantTeamChannelDeliveryMutateModel
{
    /// <summary>
    /// The provider's id of the delivery; a delivery repeated with the same id is refused.
    /// </summary>
    [Required]
    [MaxLength(128)]
    public string DeliveryId { get; set; } = "";

    /// <summary>
    /// The binding token of the project's team channel.
    /// </summary>
    [Required]
    [MaxLength(4_000)]
    public string Token { get; set; } = "";

    /// <summary>
    /// The sender as the channel knows them: <c>user:</c> and the user's id for a person of the application,
    /// any other id for a guest.
    /// </summary>
    [Required]
    [MaxLength(256)]
    public string SenderId { get; set; } = "";

    /// <summary>
    /// The sender's name as the channel shows it, which the assistant reads for a guest.
    /// </summary>
    [MaxLength(120)]
    public string? SenderName { get; set; }

    /// <summary>
    /// The message.
    /// </summary>
    [Required]
    [MaxLength(8_000)]
    public string Text { get; set; } = "";

    /// <summary>
    /// Whether the message mentions the assistant, which then answers it.
    /// </summary>
    public bool MentionsAssistant { get; set; }
}

/// <summary>
/// SPM-421: an answer to an approval card in the team channel.
/// </summary>
public sealed class AssistantTeamChannelDecisionMutateModel
{
    /// <summary>
    /// The binding token of the project's team channel.
    /// </summary>
    [Required]
    [MaxLength(4_000)]
    public string Token { get; set; } = "";

    /// <summary>
    /// The sender who answered the card, as the channel knows them.
    /// </summary>
    [Required]
    [MaxLength(256)]
    public string SenderId { get; set; } = "";

    /// <summary>
    /// The approval the card showed.
    /// </summary>
    [Required]
    public Guid ApprovalId { get; set; }

    /// <summary>
    /// The hash of the proposal the card showed.
    /// </summary>
    [Required]
    [MaxLength(128)]
    public string ProposalHash { get; set; } = "";

    /// <summary>
    /// Whether the sender approves; rejects otherwise.
    /// </summary>
    public bool Approve { get; set; }
}

/// <summary>
/// SPM-421: the binding token the provider delivers the channel's messages with, until when it is valid, and
/// the assistant's thread on the project, which the portal opens.
/// </summary>
public sealed record AssistantTeamChannelBindingViewModel(string Token, DateTimeOffset ExpiresAt, Guid ThreadId);

/// <summary>
/// SPM-421: what the team channel shows after a delivery: <c>completed</c>, <c>waiting-for-approval</c>,
/// <c>queued</c> or <c>failed</c> for a message to the assistant, <c>kept</c> or <c>ignored</c> for a message
/// without a mention; the code of a failed turn, the assistant's text and the approval card.
/// </summary>
public sealed record AssistantTeamChannelReplyViewModel(
    string Status,
    string? Code,
    string? Text,
    AssistantChannelApprovalViewModel? Approval);
