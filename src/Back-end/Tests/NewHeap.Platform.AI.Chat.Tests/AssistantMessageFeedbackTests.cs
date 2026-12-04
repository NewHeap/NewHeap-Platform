using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Tests.Infrastructure;
using NewHeap.Platform.AI.Test;
using Xunit;
using static NewHeap.Platform.AI.Chat.Tests.Infrastructure.ServerSentEventReader;

namespace NewHeap.Platform.AI.Chat.Tests;

/// <summary>
/// Ratings of the assistant's messages in a chat: who rates what, what the conversation, the audit
/// and the sinks show, and that a rating leaves with its conversation, on both relational providers.
/// </summary>
public sealed class AssistantMessageFeedbackTests(AssistantDatabaseFixture database) : IClassFixture<AssistantDatabaseFixture>
{
    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_person_rates_an_answer_changes_the_rating_and_takes_it_back(AssistantTestProvider provider)
    {
        var model = new NhAiScriptedChatClient().RespondWithText("The roadmap has three milestones.");
        await using var app = await StartAsync(provider, model);
        using var owner = app.CreateClient("user-1");
        using var stranger = app.CreateClient("user-2");
        var id = await CreateConversationAsync(owner);
        await SendAsync(owner, id, "Plan the roadmap.");
        Assert.True((await ReadJsonAsync(await owner.GetAsync("/api/assistant/status"))).GetProperty("messageFeedback").GetBoolean());
        var messages = (await GetConversationAsync(owner, id)).GetProperty("messages").EnumerateArray().ToArray();
        var question = messages[0];
        var answer = messages[1];
        var answerId = answer.GetProperty("id").GetString()!;

        // Only the assistant's own messages take a rating, and an unrated message carries none.
        Assert.False(question.TryGetProperty("canGiveFeedback", out _));
        Assert.True(answer.GetProperty("canGiveFeedback").GetBoolean());
        Assert.False(answer.TryGetProperty("feedback", out _));

        Assert.Equal("assistant-feedback-invalid", await CodeAsync(await RateAsync(owner, id, answerId, new { rating = "great" }), HttpStatusCode.BadRequest));
        Assert.Equal("assistant-feedback-invalid", await CodeAsync(await RateAsync(owner, id, answerId, new { rating = "up", category = "incorrect" }), HttpStatusCode.BadRequest));
        Assert.Equal("assistant-feedback-invalid", await CodeAsync(await RateAsync(owner, id, answerId, new { rating = "down", category = "bad" }), HttpStatusCode.BadRequest));
        Assert.Equal("assistant-feedback-invalid", await CodeAsync(await RateAsync(owner, id, answerId, new { rating = "down", text = new string('x', 1_001) }), HttpStatusCode.BadRequest));
        Assert.Equal(
            "assistant-message-feedback-not-accepted",
            await CodeAsync(await RateAsync(owner, id, question.GetProperty("id").GetString()!, new { rating = "up" }), HttpStatusCode.Conflict));
        Assert.Equal(
            "assistant-message-not-found",
            await CodeAsync(await RateAsync(owner, id, Guid.NewGuid().ToString(), new { rating = "up" }), HttpStatusCode.NotFound));
        // Someone who cannot read the conversation cannot tell that it exists.
        Assert.Equal(
            "assistant-conversation-not-found",
            await CodeAsync(await RateAsync(stranger, id, answerId, new { rating = "up" }), HttpStatusCode.NotFound));

        using var rated = await RateAsync(owner, id, answerId, new { rating = "down", category = "incomplete", text = "  The dates are missing.  " });
        Assert.Equal(HttpStatusCode.OK, rated.StatusCode);
        var given = await ReadJsonAsync(rated);
        Assert.Equal("down", given.GetProperty("rating").GetString());
        Assert.Equal("incomplete", given.GetProperty("category").GetString());
        Assert.Equal("The dates are missing.", given.GetProperty("text").GetString());

        // The conversation shows the caller their own rating.
        var shown = (await GetConversationAsync(owner, id)).GetProperty("messages")[1].GetProperty("feedback");
        Assert.Equal("down", shown.GetProperty("rating").GetString());
        Assert.Equal("incomplete", shown.GetProperty("category").GetString());

        // The audit sink learns the rating and its category, never the text.
        var audit = Assert.Single(app.Services.GetRequiredService<CapturedBusinessAuditSink>().Events, evt => evt.Kind == NhAssistantAuditEventKind.MessageFeedbackGiven);
        Assert.Equal("down:incomplete", audit.ResultCode);
        Assert.Equal(answerId, audit.ObjectId);
        Assert.Equal("user-1", audit.ActorId);
        // The feedback sink receives the text, for the application's own analysis.
        var recorded = app.Services.GetRequiredService<RecordedMessageFeedback>();
        var record = Assert.Single(recorded.Records);
        Assert.Equal("The dates are missing.", record.Text);
        Assert.Equal("project-assistant", record.AgentId);
        Assert.Equal(Guid.Parse(id), record.ConversationId);
        Assert.False(record.Withdrawn);

        // A person changes their rating instead of adding a second record.
        using var changed = await RateAsync(owner, id, answerId, new { rating = "up" });
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var replaced = await ReadJsonAsync(changed);
        Assert.Equal("up", replaced.GetProperty("rating").GetString());
        Assert.Equal(JsonValueKind.Null, replaced.GetProperty("category").ValueKind);
        Assert.Equal(JsonValueKind.Null, replaced.GetProperty("text").ValueKind);
        Assert.Equal(record.Id, recorded.Records.Last().Id);
        await using (var context = app.Services.GetRequiredService<NhAssistantDbContextFactory>().CreateDbContext())
        {
            Assert.Equal(1, await context.MessageFeedback.CountAsync(item => item.MessageId == Guid.Parse(answerId)));
        }

        // Taking the rating back removes it, tells the sinks, and may be repeated.
        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync(FeedbackUrl(id, answerId))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync(FeedbackUrl(id, answerId))).StatusCode);
        Assert.False((await GetConversationAsync(owner, id)).GetProperty("messages")[1].TryGetProperty("feedback", out _));
        Assert.True(recorded.Records.Last().Withdrawn);
        Assert.Single(app.Services.GetRequiredService<CapturedBusinessAuditSink>().Events, evt => evt.Kind == NhAssistantAuditEventKind.MessageFeedbackWithdrawn);
        Assert.Equal(3, recorded.Records.Count);
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task Each_person_of_a_shared_conversation_keeps_their_own_rating_and_it_leaves_with_the_conversation(AssistantTestProvider provider)
    {
        var model = new NhAiScriptedChatClient().RespondWithText("The roadmap has three milestones.");
        await using var app = await StartAsync(provider, model);
        using var owner = app.CreateClient("user-1");
        using var participant = app.CreateClient("user-2");
        var id = await CreateConversationAsync(owner);
        await SendAsync(owner, id, "Plan the roadmap.");
        using var link = await owner.PostAsync($"/api/assistant/conversations/{id}/share-link", null);
        var token = (await ReadJsonAsync(link)).GetProperty("token").GetString();
        using var joined = await participant.PostAsync($"/api/assistant/conversations/{id}/join", Json(new { token }));
        Assert.Equal(HttpStatusCode.OK, joined.StatusCode);
        var answerId = (await GetConversationAsync(owner, id)).GetProperty("messages")[1].GetProperty("id").GetString()!;

        Assert.Equal(HttpStatusCode.OK, (await RateAsync(owner, id, answerId, new { rating = "up" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RateAsync(participant, id, answerId, new { rating = "down", category = "incorrect" })).StatusCode);

        // Nobody reads another person's rating in the conversation.
        Assert.Equal("up", (await GetConversationAsync(owner, id)).GetProperty("messages")[1].GetProperty("feedback").GetProperty("rating").GetString());
        Assert.Equal("down", (await GetConversationAsync(participant, id)).GetProperty("messages")[1].GetProperty("feedback").GetProperty("rating").GetString());

        // The participant's withdrawal leaves the owner's rating alone.
        Assert.Equal(HttpStatusCode.NoContent, (await participant.DeleteAsync(FeedbackUrl(id, answerId))).StatusCode);
        await using var context = app.Services.GetRequiredService<NhAssistantDbContextFactory>().CreateDbContext();
        var left = Assert.Single(await context.MessageFeedback.Where(item => item.MessageId == Guid.Parse(answerId)).ToListAsync());
        Assert.Equal("user-1", left.AuthorActorId);

        // Removing the conversation's rows removes its ratings: the message cascades to them.
        await context.Conversations.Where(item => item.Id == Guid.Parse(id)).ExecuteDeleteAsync();
        Assert.Equal(0, await context.MessageFeedback.CountAsync(item => item.ConversationId == Guid.Parse(id)));
    }

    [Fact]
    public async Task A_host_that_leaves_message_feedback_off_takes_no_rating_and_reports_none()
    {
        var model = new NhAiScriptedChatClient().RespondWithText("The roadmap has three milestones.");
        await using var app = await StartAsync(AssistantTestProvider.PostgreSql, model, messageFeedback: false);
        using var owner = app.CreateClient("user-1");
        var id = await CreateConversationAsync(owner);
        await SendAsync(owner, id, "Plan the roadmap.");
        var answer = (await GetConversationAsync(owner, id)).GetProperty("messages")[1];

        Assert.False((await ReadJsonAsync(await owner.GetAsync("/api/assistant/status"))).GetProperty("messageFeedback").GetBoolean());
        Assert.False(answer.TryGetProperty("canGiveFeedback", out _));
        Assert.Equal(
            "assistant-message-feedback-not-accepted",
            await CodeAsync(await RateAsync(owner, id, answer.GetProperty("id").GetString()!, new { rating = "up" }), HttpStatusCode.Conflict));
        Assert.Empty(app.Services.GetRequiredService<RecordedMessageFeedback>().Records);
    }

    private Task<AssistantWebApplication> StartAsync(AssistantTestProvider provider, NhAiScriptedChatClient model, bool messageFeedback = true)
    {
        return AssistantWebApplication.StartAsync(
            database,
            model,
            configure: services =>
            {
                services.AddSingleton<RecordedMessageFeedback>();
                services.AddSingleton<CapturedBusinessAuditSink>();
                services.PostConfigure<NhAssistantOptions>(options => options.MessageFeedback = messageFeedback);
            },
            assistantBuilder: assistant => assistant
                .AddMessageFeedbackSink<RecordingMessageFeedbackSink>()
                .AddBusinessAuditSink<CapturedBusinessAuditSinkAdapter>(),
            provider: provider);
    }

    private static string FeedbackUrl(string conversationId, string messageId)
    {
        return $"/api/assistant/conversations/{conversationId}/messages/{messageId}/feedback";
    }

    private static Task<HttpResponseMessage> RateAsync(HttpClient client, string conversationId, string messageId, object body)
    {
        return client.PutAsync(FeedbackUrl(conversationId, messageId), Json(body));
    }

    private static async Task<string?> CodeAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        using (response)
        {
            Assert.Equal(expected, response.StatusCode);
            return (await ReadJsonAsync(response)).GetProperty("code").GetString();
        }
    }

    private static async Task SendAsync(HttpClient client, string id, string text)
    {
        using var response = await client.PostAsync(
            $"/api/assistant/conversations/{id}/messages",
            Json(new { text, clientMessageId = Guid.NewGuid().ToString("N") }));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await ReadAllAsync(response);
    }

    private static async Task<string> CreateConversationAsync(HttpClient client)
    {
        using var created = await client.PostAsync("/api/assistant/conversations", Json(new { agentId = "project-assistant" }));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        return (await ReadJsonAsync(created)).GetProperty("id").GetString()!;
    }

    private static async Task<JsonElement> GetConversationAsync(HttpClient client, string id)
    {
        using var response = await client.GetAsync($"/api/assistant/conversations/{id}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadJsonAsync(response);
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }
}

public sealed class RecordedMessageFeedback
{
    public ConcurrentQueue<NhAssistantMessageFeedback> Records { get; } = new();
}

public sealed class RecordingMessageFeedbackSink(RecordedMessageFeedback recorded) : INhAssistantMessageFeedbackSink
{
    public ValueTask RecordAsync(NhAssistantMessageFeedback feedback, CancellationToken cancellationToken)
    {
        recorded.Records.Enqueue(feedback);
        return ValueTask.CompletedTask;
    }
}
