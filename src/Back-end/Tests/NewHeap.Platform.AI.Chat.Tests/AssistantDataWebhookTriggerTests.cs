using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NewHeap.Platform.AI.Chat.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Tests.Infrastructure;
using NewHeap.Platform.AI.Test;
using Xunit;

namespace NewHeap.Platform.AI.Chat.Tests;

/// <summary>
/// Webhook triggers defined as data (AO-10): off unless code allows them per agent, signed as webhook
/// triggers in code are, with a secret the platform generates, gives out once and keeps valid for a while
/// after a rotation, within the ceiling's limits on body size, calls per minute and clock skew. A signed
/// call starts the agent in shadow with the body as the payload for rules; a replay, a stale timestamp, a
/// wrong signature, an oversized body, too many calls, an unknown or removed trigger and one the code no
/// longer allows are refused with their codes. The secret never appears in a DTO, the audit, the store or a
/// package. The persistence on both relational providers.
/// </summary>
public sealed class AssistantDataWebhookTriggerTests(AssistantDatabaseFixture database) : IClassFixture<AssistantDatabaseFixture>
{
    private const string AgentId = "project-assistant";
    private const string OtherAgentId = "project-manager";
    private const string TriggerId = "review-board-data";
    private const string Admin = "admin-1";
    private const string BasePath = "/api/assistant/";

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_signed_call_starts_the_agent_in_shadow_and_every_other_call_is_refused_with_its_code(AssistantTestProvider provider)
    {
        var audit = new CapturedBusinessAuditSink();
        await using var app = await StartAsync(provider, audit);
        using var admin = app.CreateClient(admin: true);
        using var board = app.CreateClient(user: null, access: false);

        // Saved by an administrator, the trigger starts in shadow at a stable address with a secret that
        // waits to be fetched; the response names no secret.
        using var saved = await admin.PutAsJsonAsync(
            BasePath + $"admin/agents/{AgentId}/triggers/{TriggerId}",
            new
            {
                source = NhAssistantDataTriggerSources.Webhook,
                subjectType = "project",
                subjectField = "project.id",
                message = "The review board answered.",
                debounceSeconds = 0
            });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var trigger = (await saved.Content.ReadFromJsonAsync<NhAssistantDataTriggerDto>())!;
        Assert.Equal((true, "project", "project.id"), (trigger.Shadow, trigger.SubjectType, trigger.SubjectField));
        Assert.Equal(("triggers/" + TriggerId, true), (trigger.Webhook!.Path, trigger.Webhook.SecretToFetch));

        // The secret is given out once.
        var secret = await FetchSecretAsync(admin);
        using (var again = await admin.PostAsync(BasePath + $"admin/agents/{AgentId}/triggers/{TriggerId}/webhook-secret", null))
        {
            Assert.Equal((HttpStatusCode.Conflict, NhAssistantErrorCodes.WebhookSecretFetched), (again.StatusCode, await CodeAsync(again)));
        }

        // A signed call starts the agent in its shadow thread, with the body as the payload for rules and
        // the stored message, never text of the body.
        var project = Guid.NewGuid().ToString("N");
        var first = await DeliverAsync(board, secret, project, "delivery-1");
        Assert.Equal(HttpStatusCode.Accepted, first.Status);
        Assert.Equal(NhAssistantTriggerOutcomes.Started, first.Receipt!.Outcome);
        await using (var context = Context(app))
        {
            var run = await context.Runs.AsNoTracking().SingleAsync(item => item.Id == first.Receipt.RunId);
            Assert.Equal((true, NhAssistantTriggerKinds.Webhook, (int?)1, false), (run.Shadow, run.TriggerKind, run.TriggerVersion, run.TriggerCandidate));
            var input = await context.QueuedInputs.AsNoTracking().SingleAsync(item => item.ConversationId == run.ConversationId);
            Assert.Equal(("The review board answered.", Body(project, "approved")), (input.Text, input.PayloadJson));
            var thread = await context.Threads.AsNoTracking().SingleAsync(item => item.ConversationId == run.ConversationId);
            Assert.Equal(("project", project), (thread.SubjectType, thread.SubjectId));
        }

        // A replay, a stale timestamp, a wrong signature and an oversized body start nothing.
        Assert.Equal((HttpStatusCode.Conflict, NhAssistantErrorCodes.WebhookReplayed), Refusal(await DeliverAsync(board, secret, project, "delivery-1")));
        Assert.Equal(
            (HttpStatusCode.Unauthorized, NhAssistantErrorCodes.WebhookTimestampInvalid),
            Refusal(await DeliverAsync(board, secret, project, "delivery-2", sentAt: DateTimeOffset.UtcNow.AddMinutes(-10))));
        Assert.Equal(
            (HttpStatusCode.Unauthorized, NhAssistantErrorCodes.WebhookSignatureInvalid),
            Refusal(await DeliverAsync(board, NhAssistantWebhookSecretFactory.Generate(), project, "delivery-3")));
        Assert.Equal(
            (HttpStatusCode.RequestEntityTooLarge, NhAssistantErrorCodes.WebhookPayloadTooLarge),
            Refusal(await DeliverAsync(board, secret, project, "delivery-4", note: new string('x', 5_000))));
        Assert.Equal(
            (HttpStatusCode.BadRequest, NhAssistantErrorCodes.SubjectInvalid),
            Refusal(await DeliverAsync(board, secret, project: null, "delivery-5")));

        // The ceiling lets three verified calls through per minute: the first, the one without a subject and this one.
        Assert.Equal(HttpStatusCode.Accepted, (await DeliverAsync(board, secret, Guid.NewGuid().ToString("N"), "delivery-6")).Status);
        Assert.Equal(
            (HttpStatusCode.TooManyRequests, NhAssistantErrorCodes.WebhookRateLimited),
            Refusal(await DeliverAsync(board, secret, Guid.NewGuid().ToString("N"), "delivery-7")));

        // An unknown trigger answers as one in code would.
        Assert.Equal((HttpStatusCode.NotFound, NhAssistantErrorCodes.TriggerNotFound), Refusal(await DeliverAsync(board, secret, project, "delivery-8", triggerId: "unknown-trigger")));

        // The secret is stored protected and never shown: not in the configuration, the history or the audit.
        await using (var context = Context(app))
        {
            var row = await context.AgentWebhookSecrets.AsNoTracking().SingleAsync(item => item.TriggerId == TriggerId);
            Assert.DoesNotContain(secret, row.ProtectedSecret, StringComparison.Ordinal);
            Assert.NotNull(row.FetchedAt);
        }

        var configuration = await admin.GetStringAsync(BasePath + $"admin/agents/{AgentId}/configuration");
        Assert.DoesNotContain(secret, configuration, StringComparison.Ordinal);
        Assert.Contains("\"secretToFetch\":false", configuration, StringComparison.Ordinal);
        Assert.DoesNotContain(secret, await admin.GetStringAsync(BasePath + $"admin/agents/{AgentId}/triggers/{TriggerId}/versions"), StringComparison.Ordinal);
        var fetched = Assert.Single(audit.Events, item => item.Kind == NhAssistantAuditEventKind.AdminAgentWebhookSecretFetched);
        Assert.Equal((TriggerId, TriggerId), (fetched.ObjectId, fetched.TriggerId));
        Assert.DoesNotContain(audit.Events, item => JsonSerializer.Serialize(item).Contains(secret, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_rotation_keeps_the_previous_secret_valid_for_the_period_the_code_chose(AssistantTestProvider provider)
    {
        var clock = new AssistantManualClock(DateTimeOffset.UtcNow);
        var audit = new CapturedBusinessAuditSink();
        await using var app = await StartAsync(provider, audit, clock);
        using var admin = app.CreateClient(admin: true);
        using var board = app.CreateClient(user: null, access: false);
        await SaveAsync(app, AgentId);
        var previous = await FetchSecretAsync(admin);

        using var rotation = await admin.PostAsync(BasePath + $"admin/agents/{AgentId}/triggers/{TriggerId}/webhook-secret/rotate", null);
        Assert.Equal(HttpStatusCode.OK, rotation.StatusCode);
        Assert.Equal("no-store", rotation.Headers.CacheControl?.ToString());
        var rotated = (await rotation.Content.ReadFromJsonAsync<NhAssistantWebhookSecretDto>())!;
        Assert.NotEqual(previous, rotated.Secret);
        Assert.Equal(clock.GetUtcNow().AddHours(1), rotated.PreviousSecretValidUntil);

        // The rotation gave the new secret out; it is not fetched again.
        using (var fetch = await admin.PostAsync(BasePath + $"admin/agents/{AgentId}/triggers/{TriggerId}/webhook-secret", null))
        {
            Assert.Equal(NhAssistantErrorCodes.WebhookSecretFetched, await CodeAsync(fetch));
        }

        // Both secrets verify calls within the period, only the new one after it.
        Assert.Equal(HttpStatusCode.Accepted, (await DeliverAsync(board, previous, Guid.NewGuid().ToString("N"), "rotation-1")).Status);
        Assert.Equal(HttpStatusCode.Accepted, (await DeliverAsync(board, rotated.Secret, Guid.NewGuid().ToString("N"), "rotation-2")).Status);
        clock.Advance(TimeSpan.FromHours(1) + TimeSpan.FromMinutes(1));
        Assert.Equal(
            (HttpStatusCode.Unauthorized, NhAssistantErrorCodes.WebhookSignatureInvalid),
            Refusal(await DeliverAsync(board, previous, Guid.NewGuid().ToString("N"), "rotation-3")));
        Assert.Equal(HttpStatusCode.Accepted, (await DeliverAsync(board, rotated.Secret, Guid.NewGuid().ToString("N"), "rotation-4")).Status);

        var configuration = await admin.GetStringAsync(BasePath + $"admin/agents/{AgentId}/configuration");
        Assert.DoesNotContain(rotated.Secret, configuration, StringComparison.Ordinal);
        Assert.DoesNotContain(previous, configuration, StringComparison.Ordinal);
        var change = Assert.Single(audit.Events, item => item.Kind == NhAssistantAuditEventKind.AdminAgentWebhookSecretRotated);
        Assert.Equal(TriggerId, change.TriggerId);
        Assert.DoesNotContain(audit.Events, item => JsonSerializer.Serialize(item).Contains(rotated.Secret, StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_trigger_the_code_does_not_allow_a_removed_one_and_one_of_an_agent_that_is_off_start_nothing()
    {
        await using var app = await StartAsync(AssistantTestProvider.PostgreSql, new CapturedBusinessAuditSink());
        using var admin = app.CreateClient(admin: true);
        using var board = app.CreateClient(user: null, access: false);

        // Code allows webhook triggers for one agent only; the other's save is refused.
        var refused = await ConfigureAsync(app, configuration => configuration.SaveTriggerAsync(OtherAgentId, "other-board", Request(), Admin));
        Assert.Equal(NhAssistantErrorCodes.WebhookTriggersNotAllowed, NhAssistantResults.CodeOf(refused));

        // A webhook stays a webhook: a change to another source is refused.
        await SaveAsync(app, AgentId);
        var secret = await FetchSecretAsync(admin);
        var changed = await ConfigureAsync(app, configuration => configuration.SaveTriggerAsync(
            AgentId,
            TriggerId,
            new NhAssistantDataTriggerRequest(NhAssistantDataTriggerSources.Schedule, Cron: "0 7 * * 1", Message: "Weekly", ExpectedVersion: 1),
            Admin));
        Assert.Contains("field:source", changed.GetResultItems().Select(item => item.Name));

        // A trigger stored before the code stopped allowing it is out of effect: a verified call is refused.
        var factory = app.Services.GetRequiredService<NhAssistantWebhookSecretFactory>();
        var stale = NhAssistantWebhookSecretFactory.Generate();
        await using (var context = Context(app))
        {
            var now = DateTimeOffset.UtcNow;
            context.AgentTriggerDefinitions.Add(new AssistantAgentTriggerDefinition
            {
                Id = "other-board",
                AgentId = OtherAgentId,
                Source = NhAssistantDataTriggerSources.Webhook,
                SubjectType = "project",
                SubjectField = "project.id",
                Message = "The review board answered.",
                Conflict = "coalesce",
                CreatedAt = now,
                CreatedBy = Admin,
                UpdatedAt = now,
                UpdatedBy = Admin,
                ConcurrencyStamp = Guid.NewGuid()
            });
            context.AgentWebhookSecrets.Add(new AssistantAgentWebhookSecret
            {
                TriggerId = "other-board",
                ProtectedSecret = factory.Protect(stale),
                CreatedAt = now,
                CreatedBy = Admin,
                ConcurrencyStamp = Guid.NewGuid()
            });
            await context.SaveChangesAsync();
        }

        await app.Services.GetRequiredService<NhAssistantRunConfigurations>().ReloadAsync(CancellationToken.None);
        Assert.Contains(
            app.Services.GetRequiredService<NhAssistantRunConfigurations>().Problems,
            problem => problem.Id == "other-board" && problem.Code == NhAssistantRunConfigurationProblems.OutsideCeiling);
        Assert.Equal(
            (HttpStatusCode.Forbidden, NhAssistantErrorCodes.WebhookTriggerNotAllowed),
            Refusal(await DeliverAsync(board, stale, Guid.NewGuid().ToString("N"), "stale-1", triggerId: "other-board")));

        // An agent that is off ignores the call, as for a webhook trigger in code.
        await using (var scope = app.Services.CreateAsyncScope())
        {
            Assert.True((await scope.ServiceProvider.GetRequiredService<INhAssistantAgentControl>().SwitchOffAsync(AgentId, Admin)).Success);
        }

        var ignored = await DeliverAsync(board, secret, Guid.NewGuid().ToString("N"), "off-1");
        Assert.Equal((HttpStatusCode.Accepted, NhAssistantTriggerOutcomes.Ignored, NhAssistantTriggerReasons.AgentOff), (ignored.Status, ignored.Receipt!.Outcome, ignored.Receipt.ReasonCode));

        // A removed trigger takes its secret with it: its address answers as an unknown one.
        Assert.True((await ConfigureAsync(app, configuration => configuration.RemoveTriggerAsync(AgentId, TriggerId, 1, Admin))).Success);
        Assert.Equal((HttpStatusCode.NotFound, NhAssistantErrorCodes.TriggerNotFound), Refusal(await DeliverAsync(board, secret, Guid.NewGuid().ToString("N"), "removed-1")));
    }

    [Fact]
    public async Task A_package_carries_the_webhook_without_its_secret_and_an_import_creates_a_new_one_to_fetch()
    {
        await using var app = await StartAsync(AssistantTestProvider.PostgreSql, new CapturedBusinessAuditSink());
        using var admin = app.CreateClient(admin: true);
        await SaveAsync(app, AgentId);
        var secret = await FetchSecretAsync(admin);

        NhAssistantAgentPackageExportDto export;
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var packages = scope.ServiceProvider.GetRequiredService<INhAssistantAgentPackages>();
            export = (await packages.ExportAsync([AgentId], new NhAssistantAgentPackageExportOptions(), Admin)).Data!;
        }

        var part = Assert.Single(export.Package.Agents.Single().Triggers!);
        Assert.Equal((NhAssistantDataTriggerSources.Webhook, "project", "project.id"), (part.Source, part.SubjectType, part.SubjectField));
        Assert.DoesNotContain(secret, JsonSerializer.Serialize(export.Package), StringComparison.Ordinal);

        // Imported where the trigger is gone, it is created with a new secret an administrator must fetch.
        Assert.True((await ConfigureAsync(app, configuration => configuration.RemoveTriggerAsync(AgentId, TriggerId, 1, Admin))).Success);
        NhAssistantAgentPackageImportDto imported;
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var packages = scope.ServiceProvider.GetRequiredService<INhAssistantAgentPackages>();
            var result = await packages.ImportAsync(export.Package, new NhAssistantAgentPackageImportOptions(), Admin);
            Assert.True(result.Success, string.Join(", ", result.GetResultItems().Select(item => item.Name)));
            imported = result.Data!;
        }

        var created = Assert.Single(imported.Parts, item => item.Part == "trigger:" + TriggerId);
        Assert.Equal((NhAssistantPackagePartOutcomes.Created, (bool?)true), (created.Outcome, created.WebhookSecretToFetch));
        var renewed = await FetchSecretAsync(admin);
        Assert.NotEqual(secret, renewed);
    }

    [Fact]
    public void A_public_base_url_is_an_absolute_https_address_and_names_every_webhook_trigger_below_it()
    {
        // AO-25: the trigger's address below the assistant's public address, with or without a trailing slash.
        Assert.Equal("https://api.example.com/api/assistant/triggers/review-board", NhAssistantPublicAddresses.WebhookAddressOf("https://api.example.com/api/assistant", "review-board"));
        Assert.Equal("https://api.example.com/api/assistant/triggers/review-board", NhAssistantPublicAddresses.WebhookAddressOf(" https://api.example.com/api/assistant/ ", "review-board"));
        Assert.Null(NhAssistantPublicAddresses.WebhookAddressOf(null, "review-board"));
        Assert.Null(NhAssistantPublicAddresses.WebhookAddressOf("  ", "review-board"));

        // Checked when the host starts: https, or http on a loopback host outside Production; nothing else.
        NhAssistantPublicAddresses.Validate(null, allowLoopbackHttp: false);
        NhAssistantPublicAddresses.Validate("https://api.example.com/api/assistant", allowLoopbackHttp: false);
        NhAssistantPublicAddresses.Validate("http://localhost:5000/api/assistant", allowLoopbackHttp: true);
        Assert.Throws<InvalidOperationException>(() => NhAssistantPublicAddresses.Validate("http://localhost:5000/api/assistant", allowLoopbackHttp: false));
        Assert.Throws<InvalidOperationException>(() => NhAssistantPublicAddresses.Validate("http://api.example.com/api/assistant", allowLoopbackHttp: true));
        Assert.Throws<InvalidOperationException>(() => NhAssistantPublicAddresses.Validate("/api/assistant", allowLoopbackHttp: true));
        Assert.Throws<InvalidOperationException>(() => NhAssistantPublicAddresses.Validate("https://api.example.com/api/assistant?tenant=1", allowLoopbackHttp: false));
        Assert.Throws<InvalidOperationException>(() => NhAssistantPublicAddresses.Validate("https://user:secret@api.example.com/api/assistant", allowLoopbackHttp: false));
        Assert.Throws<InvalidOperationException>(() => NhAssistantPublicAddresses.Validate("https://api.example.com/api/assistant#triggers", allowLoopbackHttp: false));
    }

    [Fact]
    public async Task With_a_public_base_url_the_platform_reports_the_full_address_of_a_webhook_trigger_wherever_it_names_its_path()
    {
        const string publicBase = "https://api.example.com/api/assistant/";
        const string address = "https://api.example.com/api/assistant/triggers/" + TriggerId;
        await using var app = await StartAsync(AssistantTestProvider.PostgreSql, new CapturedBusinessAuditSink(), publicBaseUrl: publicBase);
        using var admin = app.CreateClient(admin: true);
        await SaveAsync(app, AgentId);

        // The run configuration and the secret's one response name the address next to the path.
        using (var read = await admin.GetAsync(BasePath + $"admin/agents/{AgentId}/configuration"))
        {
            Assert.Equal(HttpStatusCode.OK, read.StatusCode);
            var webhook = (await read.Content.ReadFromJsonAsync<NhAssistantAgentConfigurationDto>())!.DataTriggers.Single().Webhook!;
            Assert.Equal(("triggers/" + TriggerId, address), (webhook.Path, webhook.Address));
        }
        using (var fetched = await admin.PostAsync(BasePath + $"admin/agents/{AgentId}/triggers/{TriggerId}/webhook-secret", null))
        {
            Assert.Equal(address, (await fetched.Content.ReadFromJsonAsync<NhAssistantWebhookSecretDto>())!.Address);
        }

        // The view "Schedule" and an agent package's import name it too.
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var schedule = (await scope.ServiceProvider.GetRequiredService<INhAssistantScheduleReport>().GetAsync(new NhAssistantScheduleReportQuery { AgentId = AgentId })).Data!;
            var listed = Assert.Single(schedule.Triggers, item => item.TriggerId == TriggerId);
            Assert.Equal(("triggers/" + TriggerId, address), (listed.WebhookPath, listed.WebhookAddress));

            var packages = scope.ServiceProvider.GetRequiredService<INhAssistantAgentPackages>();
            var export = (await packages.ExportAsync([AgentId], new NhAssistantAgentPackageExportOptions(), Admin)).Data!;
            Assert.True((await ConfigureAsync(app, configuration => configuration.RemoveTriggerAsync(AgentId, TriggerId, 1, Admin))).Success);
            var imported = (await packages.ImportAsync(export.Package, new NhAssistantAgentPackageImportOptions(), Admin)).Data!;
            var part = Assert.Single(imported.Parts, item => item.Part == "trigger:" + TriggerId);
            Assert.Equal(((bool?)true, address), (part.WebhookSecretToFetch, part.WebhookAddress));
        }
    }

    private Task<AssistantWebApplication> StartAsync(AssistantTestProvider provider, CapturedBusinessAuditSink audit, TimeProvider? clock = null, string? publicBaseUrl = null)
    {
        return AssistantWebApplication.StartAsync(
            database,
            new NhAiScriptedChatClient(),
            configure: services =>
            {
                services.AddSingleton(new TestSubjects());
                services.AddSingleton<RecordingOperations>();
                services.AddSingleton(serviceProvider => serviceProvider.GetRequiredService<RecordingOperations>().Service);
                services.AddSingleton(audit);
                if (clock is not null)
                {
                    services.AddSingleton(clock);
                }
                if (publicBaseUrl is not null)
                {
                    // AO-25: the public address of the assistant's endpoints.
                    services.Configure<NhAssistantOptions>(options => options.PublicBaseUrl = publicBaseUrl);
                }

                // Runs are recorded, not executed: the startup check would require their background operations.
                services.Remove(services.Single(descriptor => descriptor.ImplementationType == typeof(NhAssistantStartupValidator)));
            },
            assistantBuilder: assistant => assistant
                .AddBusinessAuditSink<CapturedBusinessAuditSinkAdapter>()
                .AddSubjectType<TestSubjectResolver>()
                .ConfigureAgent(AgentId, run => run.WorksOn("project"))
                .ConfigureAgent(OtherAgentId, run => run.WorksOn("project"))
                .UseWebhookTriggersAsData(webhooks => webhooks
                    .ForAgent(AgentId)
                    .MaxCallsPerMinute(3)
                    .AllowedClockSkew(TimeSpan.FromMinutes(5))
                    .PreviousSecretValidFor(TimeSpan.FromHours(1))),
            provider: provider);
    }

    private static NhAssistantDataTriggerRequest Request()
    {
        return new NhAssistantDataTriggerRequest(NhAssistantDataTriggerSources.Webhook, Message: "The review board answered.", DebounceSeconds: 0)
        {
            SubjectType = "project",
            SubjectField = "project.id"
        };
    }

    private static async Task SaveAsync(AssistantWebApplication app, string agentId)
    {
        var saved = await ConfigureAsync(app, configuration => configuration.SaveTriggerAsync(agentId, TriggerId, Request(), Admin));
        Assert.True(saved.Success, string.Join(", ", saved.GetResultItems().Select(item => item.Name)));
    }

    private static async Task<T> ConfigureAsync<T>(AssistantWebApplication app, Func<INhAssistantAgentConfiguration, Task<T>> action)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<INhAssistantAgentConfiguration>());
    }

    private static async Task<string> FetchSecretAsync(HttpClient admin)
    {
        using var response = await admin.PostAsync(BasePath + $"admin/agents/{AgentId}/triggers/{TriggerId}/webhook-secret", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var secret = (await response.Content.ReadFromJsonAsync<NhAssistantWebhookSecretDto>())!;
        Assert.Equal(("triggers/" + TriggerId, 43), (secret.Path, secret.Secret.Length));
        return secret.Secret;
    }

    /// <summary>
    /// The body of a review board's call: the project in a nested field, and a note.
    /// </summary>
    private static string Body(string? project, string note)
    {
        return project is null
            ? JsonSerializer.Serialize(new { note })
            : JsonSerializer.Serialize(new { project = new { id = project }, note });
    }

    /// <summary>
    /// Posts one call signed with <paramref name="secret"/>, as the review board signs it.
    /// </summary>
    private static async Task<Delivery> DeliverAsync(
        HttpClient client,
        string secret,
        string? project,
        string deliveryId,
        DateTimeOffset? sentAt = null,
        string note = "approved",
        string triggerId = TriggerId)
    {
        var body = Encoding.UTF8.GetBytes(Body(project, note));
        var timestamp = (sentAt ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var signed = Encoding.UTF8.GetBytes(timestamp + "." + deliveryId + ".");
        var signature = Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), (byte[])[.. signed, .. body]));
        using var request = new HttpRequestMessage(HttpMethod.Post, BasePath + "triggers/" + triggerId)
        {
            Content = new ByteArrayContent(body)
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        request.Headers.Add(NhAssistantWebhookEndpoints.TimestampHeader, timestamp);
        request.Headers.Add(NhAssistantWebhookEndpoints.DeliveryHeader, deliveryId);
        request.Headers.Add(NhAssistantWebhookEndpoints.SignatureHeader, "sha256=" + signature);
        using var response = await client.SendAsync(request);
        return response.StatusCode == HttpStatusCode.Accepted
            ? new Delivery(response.StatusCode, await response.Content.ReadFromJsonAsync<NhAssistantTriggerReceiptDto>(), null)
            : new Delivery(response.StatusCode, null, await CodeAsync(response));
    }

    private static (HttpStatusCode Status, string? Code) Refusal(Delivery delivery)
    {
        Assert.Null(delivery.Receipt);
        return (delivery.Status, delivery.Code);
    }

    private static async Task<string?> CodeAsync(HttpResponseMessage response)
    {
        return (await response.Content.ReadFromJsonAsync<NhAssistantErrorDto>())?.Code;
    }

    private static NhAssistantDbContext Context(AssistantWebApplication app)
    {
        return app.Services.GetRequiredService<NhAssistantDbContextFactory>().CreateDbContext();
    }

    private sealed record Delivery(HttpStatusCode Status, NhAssistantTriggerReceiptDto? Receipt, string? Code);
}
