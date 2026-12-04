using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.Chat.Collaboration;

/// <summary>
/// Stores how people rate the assistant's messages in a chat. The owner and every participant rate
/// the messages they read; each person keeps one rating per message and may change it or take it
/// back. The audit sink receives the rating and the category only; feedback sinks receive the text
/// as well.
/// </summary>
internal sealed class NhAssistantMessageFeedbackService(
    INhAssistantStore store,
    NhAssistantMessageFeedbackStore feedbackStore,
    IEnumerable<INhAssistantBusinessAuditSink> auditSinks,
    IEnumerable<INhAssistantMessageFeedbackSink> feedbackSinks,
    IOptionsMonitor<NhAssistantOptions> options,
    ILogger<NhAssistantMessageFeedbackService> logger)
{
    private readonly IReadOnlyList<INhAssistantBusinessAuditSink> _auditSinks = auditSinks.ToArray();
    private readonly IReadOnlyList<INhAssistantMessageFeedbackSink> _feedbackSinks = feedbackSinks.ToArray();

    /// <summary>
    /// Whether this host takes ratings (<see cref="NhAssistantOptions.MessageFeedback"/>), read for
    /// every request so that a reloaded configuration applies at once.
    /// </summary>
    public bool Enabled => options.CurrentValue.MessageFeedback;

    /// <summary>
    /// Whether the message takes a rating: an assistant message of a chat whose turn has ended.
    /// </summary>
    public static bool AcceptsFeedback(AssistantConversation conversation, AssistantMessage message)
    {
        ArgumentNullException.ThrowIfNull(conversation);
        ArgumentNullException.ThrowIfNull(message);

        if (!string.Equals(conversation.Kind, NhAssistantConversationKinds.Chat, StringComparison.Ordinal)
            || !string.Equals(message.Role, NhAssistantMessageRoles.Assistant, StringComparison.Ordinal))
        {
            return false;
        }

        // The message of a turn that still runs, or waits for an approval or answer, is not final.
        return message.TurnId is null || message.TurnId != conversation.ActiveTurnId;
    }

    /// <summary>
    /// Stores or replaces the caller's rating of a message of the conversation.
    /// </summary>
    public async Task<TaskResult<AssistantMessageFeedback>> GiveAsync(
        NhAssistantConversationAccess access,
        Guid messageId,
        string? rating,
        string? category,
        string? text,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(access);

        var trimmed = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        var chosen = string.IsNullOrWhiteSpace(category) ? null : category;
        var categoryFits = chosen is null
            || (string.Equals(rating, NhAssistantMessageFeedbackRatings.Down, StringComparison.Ordinal)
                && NhAssistantMessageFeedbackCategories.IsKnown(chosen));
        if (!NhAssistantMessageFeedbackRatings.IsKnown(rating)
            || !categoryFits
            || trimmed is { Length: > NhAssistantLimits.MaxFeedbackCharacters })
        {
            return Failed(
                NhAssistantErrorCodes.FeedbackInvalid,
                "The feedback needs a known rating, a known category on a down rating only, and at most 1,000 characters of text.");
        }

        var message = await store.FindMessageAsync(access.Conversation.Id, messageId, cancellationToken);
        if (message is null)
        {
            return Failed(NhAssistantErrorCodes.MessageNotFound, "The message was not found.");
        }

        if (!Enabled || !AcceptsFeedback(access.Conversation, message))
        {
            return Failed(
                NhAssistantErrorCodes.MessageFeedbackNotAccepted,
                "Only an assistant message of a chat whose turn has ended takes a rating, on a host with message feedback on.");
        }

        var now = DateTimeOffset.UtcNow;
        var saved = await feedbackStore.SaveAsync(
            new AssistantMessageFeedback
            {
                Id = Guid.NewGuid(),
                MessageId = message.Id,
                ConversationId = access.Conversation.Id,
                TurnId = message.TurnId,
                TenantId = access.Conversation.TenantId,
                AgentId = access.Conversation.AgentId,
                AgentVersion = access.Conversation.AgentVersion,
                Rating = rating!,
                Category = chosen,
                Text = trimmed,
                AuthorActorId = access.ActorId,
                CreatedAt = now,
                UpdatedAt = now
            },
            cancellationToken);

        await AuditAsync(
            NhAssistantAuditEventKind.MessageFeedbackGiven,
            access,
            saved,
            saved.Category is null ? saved.Rating : saved.Rating + ":" + saved.Category,
            cancellationToken);
        await PublishAsync(saved, withdrawn: false, cancellationToken);
        return TaskResult<AssistantMessageFeedback>.Succeeded(saved);
    }

    /// <summary>
    /// Takes the caller's rating of a message back. Succeeds when there was none.
    /// </summary>
    public async Task<TaskResult> WithdrawAsync(
        NhAssistantConversationAccess access,
        Guid messageId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(access);

        var message = await store.FindMessageAsync(access.Conversation.Id, messageId, cancellationToken);
        if (message is null)
        {
            return TaskResult.Failed(NhAssistantErrorCodes.MessageNotFound, "The message was not found.");
        }

        var removed = await feedbackStore.RemoveAsync(message.Id, access.ActorId, cancellationToken);
        if (removed is null)
        {
            return TaskResult.Succeeded();
        }

        await AuditAsync(NhAssistantAuditEventKind.MessageFeedbackWithdrawn, access, removed, null, cancellationToken);
        await PublishAsync(removed, withdrawn: true, cancellationToken);
        return TaskResult.Succeeded();
    }

    /// <summary>
    /// The caller's own ratings in the conversation, by message.
    /// </summary>
    public Task<IReadOnlyDictionary<Guid, AssistantMessageFeedback>> FindOwnAsync(
        NhAssistantConversationAccess access,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(access);

        return feedbackStore.FindByAuthorAsync(access.Conversation.Id, access.ActorId, cancellationToken);
    }

    private async Task AuditAsync(
        NhAssistantAuditEventKind kind,
        NhAssistantConversationAccess access,
        AssistantMessageFeedback feedback,
        string? resultCode,
        CancellationToken cancellationToken)
    {
        var evt = new NhAssistantAuditEvent(
            kind,
            access.Conversation.Id,
            feedback.TurnId ?? Guid.Empty,
            access.ActorId,
            feedback.AgentId,
            feedback.AgentVersion,
            DateTimeOffset.UtcNow)
        {
            ObjectId = feedback.MessageId.ToString(),
            ResultCode = resultCode
        };
        foreach (var sink in _auditSinks)
        {
            await sink.RecordAsync(evt, cancellationToken);
        }
    }

    private async Task PublishAsync(
        AssistantMessageFeedback feedback,
        bool withdrawn,
        CancellationToken cancellationToken)
    {
        if (_feedbackSinks.Count == 0)
        {
            return;
        }

        var record = new NhAssistantMessageFeedback(
            feedback.Id,
            feedback.MessageId,
            feedback.ConversationId,
            feedback.TurnId,
            feedback.TenantId,
            feedback.AgentId,
            feedback.AgentVersion,
            feedback.Rating,
            feedback.Category,
            feedback.Text,
            feedback.AuthorActorId,
            feedback.CreatedAt,
            feedback.UpdatedAt,
            withdrawn);
        foreach (var sink in _feedbackSinks)
        {
            try
            {
                await sink.RecordAsync(record, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException and not OutOfMemoryException)
            {
                // The rating is stored; a failing analytics sink must not turn that into an error.
                logger.LogWarning(
                    "Message feedback sink {Sink} failed for message {MessageId} ({ExceptionType}).",
                    sink.GetType().Name,
                    feedback.MessageId,
                    exception.GetType().Name);
            }
        }
    }

    private static TaskResult<AssistantMessageFeedback> Failed(string code, string message)
    {
        return TaskResult<AssistantMessageFeedback>.Failed(code, message);
    }
}
