using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NewHeap.Platform.AI.Chat;
using NewHeap.Platform.AI.Chat.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.Entities;
using SampleProjectManagement.Api.Composition;
using SampleProjectManagement.Core.Services;
using SampleProjectManagement.DAL.Entities;
using Xunit;

namespace SampleProjectManagement.Core.Tests;

/// <summary>
/// SPM-416: webhook triggers as data (AO-10). Code lets administrators give the intake reviewer webhook
/// triggers (<see cref="SampleWebhookTriggersComposition"/>); an administrator defines the review board's
/// trigger in the administration and fetches its secret once. A call the review board signs with that secret
/// starts the reviewer in shadow, with the body as the payload for its rules; a replay, a stale timestamp and
/// a wrong signature start nothing and say why.
/// </summary>
public sealed class AssistantWebhookTriggerSamplesTests(AssistantWebhookTriggerSampleHost host) : IClassFixture<AssistantWebhookTriggerSampleHost>, IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private const string AgentId = SampleIntakeReviewerComposition.AgentId;
    private const string TriggerId = SampleWebhookTriggersComposition.ReviewBoardTriggerId;

    public async ValueTask InitializeAsync()
    {
        await host.BeginTestAsync();
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task SPM_416_a_signed_webhook_defined_as_data_starts_an_agent_in_shadow_and_a_replay_a_stale_call_and_a_forgery_do_not()
    {
        var project = await host.CreateProjectAsync("BOARD", host.OwnerId, ProjectStatus.Active, host.Clock.GetUtcNow().AddDays(10));
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        using var reviewBoard = host.CreateAnonymousClient();

        // The administration offers the webhook source for the reviewer, within the limits code set.
        var catalog = (await administrator.GetFromJsonAsync<NhAssistantRunCatalogDto>("/api/assistant/admin/run-catalog", Json))!;
        Assert.Equal([AgentId], catalog.WebhookTriggers!.Agents);
        Assert.Equal(
            (SampleWebhookTriggersComposition.MaxBodyBytes, SampleWebhookTriggersComposition.MaxCallsPerMinute),
            (catalog.WebhookTriggers.MaxBodyBytes, catalog.WebhookTriggers.MaxCallsPerMinute));

        // An administrator defines the trigger: it starts in shadow, with a secret that waits to be fetched.
        using var saved = await administrator.PutAsJsonAsync(
            $"/api/assistant/admin/agents/{AgentId}/triggers/{TriggerId}",
            SampleWebhookTriggersComposition.ReviewBoardTrigger,
            Json);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var trigger = (await saved.Content.ReadFromJsonAsync<NhAssistantDataTriggerDto>(Json))!;
        Assert.Equal((true, "triggers/" + TriggerId, true), (trigger.Shadow, trigger.Webhook!.Path, trigger.Webhook.SecretToFetch));

        // The secret is given out once; the review board keeps it in its own secret store.
        using var fetched = await administrator.PostAsync($"/api/assistant/admin/agents/{AgentId}/triggers/{TriggerId}/webhook-secret", null);
        var secret = (await fetched.Content.ReadFromJsonAsync<NhAssistantWebhookSecretDto>(Json))!.Secret;
        using (var again = await administrator.PostAsync($"/api/assistant/admin/agents/{AgentId}/triggers/{TriggerId}/webhook-secret", null))
        {
            Assert.Equal(NhAssistantErrorCodes.WebhookSecretFetched, (await again.Content.ReadFromJsonAsync<NhAssistantErrorDto>(Json))!.Code);
        }

        // A signed call starts the reviewer in shadow; the verdict travels as the payload for its rules.
        var body = JsonSerializer.SerializeToUtf8Bytes(new { project = new { id = ProjectSubjects.IdOf(project) }, verdict = "approved" });
        using (var started = await PostAsync(reviewBoard, body, "verdict-1", secret, DateTimeOffset.UtcNow))
        {
            Assert.Equal(HttpStatusCode.Accepted, started.StatusCode);
            var receipt = (await started.Content.ReadFromJsonAsync<NhAssistantTriggerReceiptDto>(Json))!;
            Assert.Equal(NhAssistantTriggerOutcomes.Started, receipt.Outcome);
            var runs = (await administrator.GetFromJsonAsync<NhAssistantRunListDto>($"/api/assistant/threads/{receipt.ConversationId}/runs", Json))!;
            var run = Assert.Single(runs.Items, item => item.Id == receipt.RunId);
            Assert.Equal((TriggerId, true), (run.TriggerId, run.Shadow));
        }

        // The same delivery again, a call signed ten minutes ago and a call signed with another secret start
        // nothing, each with its code.
        await AssertRefusedAsync(
            await PostAsync(reviewBoard, body, "verdict-1", secret, DateTimeOffset.UtcNow),
            HttpStatusCode.Conflict,
            NhAssistantErrorCodes.WebhookReplayed);
        await AssertRefusedAsync(
            await PostAsync(reviewBoard, body, "verdict-2", secret, DateTimeOffset.UtcNow.AddMinutes(-10)),
            HttpStatusCode.Unauthorized,
            NhAssistantErrorCodes.WebhookTimestampInvalid);
        await AssertRefusedAsync(
            await PostAsync(reviewBoard, body, "verdict-3", "a-forged-secret-the-review-board-never-had", DateTimeOffset.UtcNow),
            HttpStatusCode.Unauthorized,
            NhAssistantErrorCodes.WebhookSignatureInvalid);
    }

    /// <summary>
    /// Posts one call as the review board signs it: HMAC-SHA256 over <c>{timestamp}.{deliveryId}.{body}</c>.
    /// </summary>
    private static Task<HttpResponseMessage> PostAsync(HttpClient client, byte[] body, string deliveryId, string secret, DateTimeOffset sentAt)
    {
        var timestamp = sentAt.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var prefix = Encoding.UTF8.GetBytes(timestamp + "." + deliveryId + ".");
        var signature = Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), (byte[])[.. prefix, .. body]));
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/assistant/triggers/" + TriggerId)
        {
            Content = new ByteArrayContent(body)
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        request.Headers.Add("X-NH-Timestamp", timestamp);
        request.Headers.Add("X-NH-Delivery", deliveryId);
        request.Headers.Add("X-NH-Signature", "sha256=" + signature);
        return client.SendAsync(request);
    }

    private static async Task AssertRefusedAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        using (response)
        {
            Assert.Equal(status, response.StatusCode);
            Assert.Equal(code, (await response.Content.ReadFromJsonAsync<NhAssistantErrorDto>(Json))!.Code);
        }
    }
}

/// <summary>
/// The agent run sample host with the webhook triggers as data of Program.cs (SPM-416).
/// </summary>
public class AssistantWebhookTriggerSampleHost(SamplePostgreSqlServer postgreSql) : AssistantAgentRunSampleHost(postgreSql)
{
    protected override void ConfigureAssistant(IServiceCollection services)
    {
        base.ConfigureAssistant(services);
        services.AddSampleWebhookTriggers();
    }
}
