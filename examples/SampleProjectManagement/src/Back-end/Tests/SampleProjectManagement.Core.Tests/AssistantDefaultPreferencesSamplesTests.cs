using System.Net;
using Microsoft.Extensions.DependencyInjection;
using NewHeap.Platform.AI.Chat;
using NewHeap.Platform.AI.Test;
using SampleProjectManagement.Api.Composition;
using Xunit;

namespace SampleProjectManagement.Core.Tests;

/// <summary>
/// Executable evidence for the application's default preferences (SPM-405): the sample sets a default
/// language level in code, a person who chose nothing gets it, an administrator changes the defaults
/// with their version, and a person's own choice wins, through the assistant HTTP API of the sample
/// host over PostgreSQL.
/// </summary>
public sealed partial class AssistantSamplesTests
{
    [Fact]
    public async Task SPM_405_the_application_defaults_apply_until_a_person_chooses_and_an_administrator_edits_them()
    {
        var model = new NhAiScriptedChatClient()
            .RespondWithText("Two projects are active.")
            .RespondWithText("Two projects are active.")
            .RespondWithText("Two projects are active.");
        host.Model.Use(model);
        using var admin = host.CreateClient("spm-405-admin", admin: true);
        using var person = host.CreateClient("spm-405-person");
        var cancellation = TestContext.Current.CancellationToken;

        // The defaults of UseDefaultPreferences: a person who chose nothing gets them and sees whose they are.
        var defaults = await host.GetJsonAsync(admin, "/api/assistant/admin/default-preferences");
        var version = defaults.GetProperty("version").GetInt32();
        var initial = await host.GetJsonAsync(person, "/api/assistant/preferences");
        Assert.True(version >= 1);
        Assert.False(initial.GetProperty("chosen").GetBoolean());
        Assert.False(initial.GetProperty("languageLevelChosen").GetBoolean());
        Assert.Equal(
            defaults.GetProperty("languageLevel").GetString(),
            initial.GetProperty("applicationDefaults").GetProperty("languageLevel").GetString());

        try
        {
            // An administrator changes the defaults with the version they read; a stale version is refused.
            using var changed = await admin.PutAsync("/api/assistant/admin/default-preferences", AssistantSampleHost.Json(new
            {
                style = "default",
                addressForm = "informal",
                responseLength = "short",
                languageLevel = "plain",
                expectedVersion = version
            }), cancellation);
            using var stale = await admin.PutAsync("/api/assistant/admin/default-preferences", AssistantSampleHost.Json(new
            {
                style = "default",
                addressForm = "informal",
                responseLength = "normal",
                expectedVersion = version
            }), cancellation);
            Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
            version = (await AssistantSampleHost.ReadJsonAsync(changed)).GetProperty("version").GetInt32();

            // The next turn of a person who chose nothing follows the new defaults.
            var conversationId = await host.CreateConversationAsync(person);
            await host.SendAsync(person, conversationId, "Which projects are active?");
            Assert.Contains("- Response length: short.\n- Language level: plain.", model.Requests[0].Options!.Instructions!);

            // Saved preferences replace the defaults as a whole; the level they leave out follows the default.
            using var own = await person.PutAsync("/api/assistant/preferences", AssistantSampleHost.Json(new
            {
                style = "direct",
                addressForm = "informal",
                responseLength = "long"
            }), cancellation);
            var ownBody = await AssistantSampleHost.ReadJsonAsync(own);
            Assert.True(ownBody.GetProperty("chosen").GetBoolean());
            Assert.Equal("plain", ownBody.GetProperty("languageLevel").GetString());
            Assert.False(ownBody.GetProperty("languageLevelChosen").GetBoolean());
            await host.SendAsync(person, conversationId, "And which are on hold?");
            Assert.Contains("- Response length: long.\n- Language level: plain.", model.Requests[1].Options!.Instructions!);

            // A level of the person's own wins over the application's.
            using var level = await person.PutAsync("/api/assistant/preferences", AssistantSampleHost.Json(new
            {
                style = "direct",
                addressForm = "informal",
                responseLength = "long",
                languageLevel = "technical"
            }), cancellation);
            Assert.True((await AssistantSampleHost.ReadJsonAsync(level)).GetProperty("languageLevelChosen").GetBoolean());
            await host.SendAsync(person, conversationId, "And which are archived?");
            Assert.Contains("- Language level: technical.", model.Requests[2].Options!.Instructions!);

            // The audit log names who changed the defaults, never the values.
            Assert.Contains(
                host.Services.GetRequiredService<SampleAssistantAuditLog>().Events,
                evt => evt.Kind == NhAssistantAuditEventKind.AdminDefaultPreferencesUpdated && evt.ActorId == "spm-405-admin");
        }
        finally
        {
            // The other cases of this host run with the defaults of the sample's code.
            using var restored = await admin.PutAsync("/api/assistant/admin/default-preferences", AssistantSampleHost.Json(new
            {
                style = defaults.GetProperty("style").GetString(),
                addressForm = defaults.GetProperty("addressForm").GetString(),
                responseLength = defaults.GetProperty("responseLength").GetString(),
                languageLevel = defaults.GetProperty("languageLevel").GetString(),
                expectedVersion = version
            }), cancellation);
            Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
        }
    }
}
