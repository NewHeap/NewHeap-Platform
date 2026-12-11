using System.Net;
using NewHeap.Platform.AI.Test;
using Xunit;

namespace SampleProjectManagement.Core.Tests;

/// <summary>
/// Executable evidence for the language level of the assistant's answers (SPM-404): a person chooses
/// <c>plain</c> in their own preferences and the next turn of the project assistant carries the fixed
/// line of that level in the language of the request, through the assistant HTTP API of the sample host
/// over PostgreSQL.
/// </summary>
public sealed partial class AssistantSamplesTests
{
    [Fact]
    public async Task SPM_404_a_person_chooses_a_language_level_and_the_next_answer_follows_it()
    {
        var model = new NhAiScriptedChatClient().RespondWithText("Je kunt nog niet opslaan, omdat de einddatum ontbreekt.");
        host.Model.Use(model);
        using var client = host.CreateClient("spm-404-user");
        client.DefaultRequestHeaders.AcceptLanguage.Clear();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("nl-NL");

        // The level is optional and one of three values; another value is refused by field.
        using var refused = await client.PutAsync("/api/assistant/preferences", AssistantSampleHost.Json(new
        {
            style = "default",
            addressForm = "informal",
            responseLength = "normal",
            languageLevel = "simple"
        }), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal(
            "invalid",
            (await AssistantSampleHost.ReadJsonAsync(refused)).GetProperty("errors").GetProperty("languageLevel")[0].GetString());

        using var saved = await client.PutAsync("/api/assistant/preferences", AssistantSampleHost.Json(new
        {
            style = "default",
            addressForm = "informal",
            responseLength = "normal",
            languageLevel = "plain"
        }), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal("plain", (await host.GetJsonAsync(client, "/api/assistant/preferences")).GetProperty("languageLevel").GetString());

        var conversationId = await host.CreateConversationAsync(client);
        await host.SendAsync(client, conversationId, "Why can I not save this project?");

        // The fixed Dutch line of the level, chosen from Accept-Language, stands in the user's preferences:
        // below the library's rules, the application context and the agent's instructions. The start and
        // the end of the line show here; the library's own tests compare the whole line in both languages.
        var instructions = model.Requests[0].Options!.Instructions!;
        Assert.Contains("- Taalniveau: eenvoudig.", instructions);
        Assert.Contains("onder het kopje \"Technische details\".", instructions);
        Assert.True(
            instructions.IndexOf("# Agent instructions", StringComparison.Ordinal)
                < instructions.IndexOf("- Taalniveau: eenvoudig.", StringComparison.Ordinal));
    }
}
