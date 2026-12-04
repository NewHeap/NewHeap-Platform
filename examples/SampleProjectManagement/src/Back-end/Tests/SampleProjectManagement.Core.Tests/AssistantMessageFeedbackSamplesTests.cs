using System.Net;
using Microsoft.Extensions.DependencyInjection;
using NewHeap.Platform.AI.Chat;
using NewHeap.Platform.AI.Test;
using SampleProjectManagement.Api.Composition;
using Xunit;

namespace SampleProjectManagement.Core.Tests;

/// <summary>
/// Executable evidence for message feedback (SPM-403): with <c>NewHeap:AI:Assistant:MessageFeedback</c>
/// on, a person rates an answer of the project assistant, explains a thumb down and takes it back,
/// through the assistant HTTP API of the sample host over PostgreSQL.
/// </summary>
public sealed partial class AssistantSamplesTests
{
    [Fact]
    public async Task SPM_403_a_person_rates_an_answer_explains_a_thumb_down_and_takes_it_back()
    {
        host.Model.Use(new NhAiScriptedChatClient().RespondWithText("One roadmap project is visible in your division."));
        using var client = host.CreateClient("spm-403-user");
        using var colleague = host.CreateClient("spm-403-colleague");
        var conversationId = await host.CreateConversationAsync(client);
        await host.SendAsync(client, conversationId, "Which roadmap projects exist?");

        Assert.True((await host.GetJsonAsync(client, "/api/assistant/status")).GetProperty("messageFeedback").GetBoolean());
        var messages = (await host.GetJsonAsync(client, $"/api/assistant/conversations/{conversationId}")).GetProperty("messages");
        var answer = messages[1];
        var feedbackUrl = $"/api/assistant/conversations/{conversationId}/messages/{answer.GetProperty("id").GetString()}/feedback";
        // Only the assistant's finished answers take a rating.
        Assert.False(messages[0].TryGetProperty("canGiveFeedback", out _));
        Assert.True(answer.GetProperty("canGiveFeedback").GetBoolean());

        // One action stores the thumb down; the reason and the text follow and are optional.
        using var down = await client.PutAsync(feedbackUrl, AssistantSampleHost.Json(new { rating = "down" }));
        Assert.Equal(HttpStatusCode.OK, down.StatusCode);
        using var explained = await client.PutAsync(
            feedbackUrl,
            AssistantSampleHost.Json(new { rating = "down", category = "incomplete", text = "The archived roadmap project is missing." }));
        Assert.Equal(HttpStatusCode.OK, explained.StatusCode);

        var shown = (await host.GetJsonAsync(client, $"/api/assistant/conversations/{conversationId}"))
            .GetProperty("messages")[1].GetProperty("feedback");
        Assert.Equal("down", shown.GetProperty("rating").GetString());
        Assert.Equal("incomplete", shown.GetProperty("category").GetString());
        Assert.Equal("The archived roadmap project is missing.", shown.GetProperty("text").GetString());

        // The application's audit log learns the rating and the reason, never the text.
        var audit = host.Services.GetRequiredService<SampleAssistantAuditLog>().Events
            .Where(evt => evt.Kind == NhAssistantAuditEventKind.MessageFeedbackGiven && evt.ConversationId == conversationId)
            .ToArray();
        Assert.Equal(["down", "down:incomplete"], audit.Select(evt => evt.ResultCode));
        Assert.All(audit, evt => Assert.Equal("spm-403-user", evt.ActorId));

        // Someone who cannot read the conversation cannot rate in it.
        using var refused = await colleague.PutAsync(feedbackUrl, AssistantSampleHost.Json(new { rating = "up" }));
        Assert.Equal(HttpStatusCode.NotFound, refused.StatusCode);

        // Selecting the chosen thumb again takes the rating back.
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync(feedbackUrl)).StatusCode);
        Assert.False((await host.GetJsonAsync(client, $"/api/assistant/conversations/{conversationId}"))
            .GetProperty("messages")[1].TryGetProperty("feedback", out _));
    }
}
