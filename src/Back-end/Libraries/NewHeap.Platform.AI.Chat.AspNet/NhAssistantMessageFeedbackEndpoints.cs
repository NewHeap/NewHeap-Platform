using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using NewHeap.Platform.AI.Chat.Collaboration;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Persistence;

namespace NewHeap.Platform.AI.Chat.AspNet;

/// <summary>
/// Ratings of the assistant's messages in a chat: the owner and the participants say whether an
/// answer helped, change that rating or take it back.
/// </summary>
internal static class NhAssistantMessageFeedbackEndpoints
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPut("conversations/{id:guid}/messages/{messageId:guid}/feedback", GiveAsync)
            .WithName("NhAssistantGiveMessageFeedback")
            .WithSummary("Rate an assistant message")
            .WithDescription("Stores or replaces the caller's rating of an assistant message of a chat they own or participate in: `up` or `down`, with `down` optionally a category (`incorrect`, `incomplete`, `not-what-i-asked`, `wrong-action` or `other`), and an optional text of at most 1,000 characters. Returns 409 for a message that takes no rating: any message while the host has message feedback off (`NewHeap:AI:Assistant:MessageFeedback`), a message of a person or the application, a message of an agent thread, or the message of a turn that still runs.")
            .Produces<NhAssistantMessageFeedbackDto>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        group.MapDelete("conversations/{id:guid}/messages/{messageId:guid}/feedback", WithdrawAsync)
            .WithName("NhAssistantWithdrawMessageFeedback")
            .WithSummary("Take a message rating back")
            .WithDescription("Removes the caller's rating of a message. Succeeds when the caller rated nothing there.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound);
    }

    /// <summary>
    /// Adds to the assistant messages of a chat whether the caller may rate them and the rating
    /// they gave. An agent thread stays as it is, since its proposals take feedback instead, and so
    /// does every conversation of a host with message feedback off.
    /// </summary>
    public static async Task<NhAssistantConversationDto> WithFeedbackAsync(
        NhAssistantConversationDto conversation,
        NhAssistantConversationAccess access,
        NhAssistantMessageFeedbackService feedback,
        CancellationToken cancellationToken)
    {
        if (!feedback.Enabled
            || !string.Equals(access.Conversation.Kind, NhAssistantConversationKinds.Chat, StringComparison.Ordinal))
        {
            return conversation;
        }

        var own = await feedback.FindOwnAsync(access, cancellationToken);
        var messages = new List<NhAssistantMessageDto>(conversation.Messages.Count);
        foreach (var message in conversation.Messages)
        {
            if (!string.Equals(message.Role, NhAssistantMessageRoles.Assistant, StringComparison.Ordinal))
            {
                messages.Add(message);
                continue;
            }

            messages.Add(message with
            {
                // The last message of a conversation whose turn runs or waits belongs to that turn.
                CanGiveFeedback = !IsOfOpenTurn(conversation, message),
                Feedback = own.TryGetValue(message.Id, out var given) ? ToDto(given) : null
            });
        }

        return conversation with { Messages = messages };
    }

    public static NhAssistantMessageFeedbackDto ToDto(AssistantMessageFeedback feedback)
    {
        return new NhAssistantMessageFeedbackDto(
            feedback.MessageId,
            feedback.Rating,
            feedback.Category,
            feedback.Text,
            feedback.CreatedAt,
            feedback.UpdatedAt);
    }

    private static bool IsOfOpenTurn(NhAssistantConversationDto conversation, NhAssistantMessageDto message)
    {
        return conversation.Status is NhAssistantConversationStatuses.Running or NhAssistantConversationStatuses.WaitingForApproval
            && message.Sequence == conversation.Messages.Max(item => item.Sequence);
    }

    private static async Task<IResult> GiveAsync(
        Guid id,
        Guid messageId,
        HttpContext httpContext,
        NhAssistantMessageFeedbackService feedback)
    {
        var resolved = await NhAssistantEndpointRouteBuilderExtensions.ResolveAccessAsync(httpContext, id);
        if (resolved.Error is not null)
        {
            return resolved.Error;
        }

        var request = await NhAssistantEndpointRouteBuilderExtensions.ReadBodyAsync(
            httpContext,
            NhAssistantJsonSerializerContext.Default.NhAssistantMessageFeedbackRequest);
        if (request is null)
        {
            return NhAssistantEndpointRouteBuilderExtensions.Error(NhAssistantErrorCodes.FeedbackInvalid);
        }

        var given = await feedback.GiveAsync(
            resolved.Access!,
            messageId,
            request.Rating,
            request.Category,
            request.Text,
            httpContext.RequestAborted);
        if (!given.Success)
        {
            return NhAssistantHttpErrors.Failure(given);
        }

        return TypedResults.Json(
            ToDto(given.Data!),
            NhAssistantJsonSerializerContext.Default.NhAssistantMessageFeedbackDto);
    }

    private static async Task<IResult> WithdrawAsync(
        Guid id,
        Guid messageId,
        HttpContext httpContext,
        NhAssistantMessageFeedbackService feedback)
    {
        var resolved = await NhAssistantEndpointRouteBuilderExtensions.ResolveAccessAsync(
            httpContext,
            id,
            agentCheck: NhAssistantAgentCheck.None,
            subjectCheck: false);
        if (resolved.Error is not null)
        {
            return resolved.Error;
        }

        var withdrawn = await feedback.WithdrawAsync(resolved.Access!, messageId, httpContext.RequestAborted);
        return withdrawn.Success ? TypedResults.NoContent() : NhAssistantHttpErrors.Failure(withdrawn);
    }
}
