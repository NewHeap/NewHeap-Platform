using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Resources;
using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NewHeap.Platform.AI;
using NewHeap.Platform.AI.AspNet;
using NewHeap.Platform.AI.Test;
using NewHeap.Platform.Common.Identity.Claims;
using NewHeap.Platform.Common.Models;
using Npgsql;
using SampleProjectManagement.Api.Composition;
using SampleProjectManagement.Core.Models.AI;
using SampleProjectManagement.Core.Services;
using SampleProjectManagement.DAL.Entities;
using Xunit;

namespace SampleProjectManagement.Core.Tests;

/// <summary>
/// Executable evidence for the NewHeap assistant (SPM-245, SPM-246, SPM-247): the sample
/// composition runs on a real ASP.NET Core host over PostgreSQL, a scripted model drives the
/// curated <c>projects.*</c> tools, and every call goes through the assistant HTTP API.
/// </summary>
public sealed partial class AssistantSamplesTests(AssistantSampleHost host) : IClassFixture<AssistantSampleHost>
{
    private AssistantSampleHost Host => host;

    [Fact]
    public async Task SPM_245_a_conversation_streams_a_turn_that_searches_projects()
    {
        host.Model.Use(new NhAiScriptedChatClient()
            .RespondWithFunctionCall("projects_search_v1", new { input = new { query = "roadmap", limit = 5 } })
            .RespondWithText("One roadmap project is visible in your division."));
        using var client = host.CreateClient("spm-245-user");
        var conversationId = await host.CreateConversationAsync(client);

        var events = await host.SendAsync(client, conversationId, "Which roadmap projects exist?");

        Assert.Equal(
            ["turn.started", "tool.started", "tool.completed", "message.delta", "turn.completed"],
            events.Select(evt => evt.Name).Distinct());
        var completed = events.Single(evt => evt.Name == "tool.completed").Data;
        Assert.Equal("succeeded", completed.GetProperty("status").GetString());
        Assert.Contains("Roadmap", completed.GetProperty("resultPreview").GetString());
        // SPM-248: the sample's result presenter sends a trusted card of the projects found with the call.
        var card = completed.GetProperty("resultPresentation");
        var found = Assert.Single(card.GetProperty("fields").EnumerateArray());
        Assert.Equal("PRJ-1", found.GetProperty("label").GetString());
        Assert.Equal("Roadmap", found.GetProperty("value").GetString());
        Assert.Equal(SampleAssistantToolResultPresenter.ProjectBoardRoute, card.GetProperty("link").GetProperty("url").GetString());
        Assert.Equal("completed", events[^1].Data.GetProperty("status").GetString());
        Assert.Contains(host.DivisionId, host.Projects.SearchedDivisions);
        var conversation = await host.GetJsonAsync(client, $"/api/assistant/conversations/{conversationId}");
        Assert.Equal("idle", conversation.GetProperty("status").GetString());
        Assert.Equal(2, conversation.GetProperty("messages").GetArrayLength());
        // A reloaded conversation shows the same card on the call.
        var call = conversation.GetProperty("messages")[1].GetProperty("parts").EnumerateArray()
            .Single(part => part.GetProperty("type").GetString() == "tool-call");
        Assert.Equal(card.GetProperty("title").GetString(), call.GetProperty("resultPresentation").GetProperty("title").GetString());
    }

    [Fact]
    public async Task SPM_245_a_transient_provider_error_is_retried_once_and_a_failed_turn_keeps_the_conversation_open()
    {
        host.Model.Use(new NhAiScriptedChatClient()
            .RespondWithProviderError("server_is_overloaded")
            .RespondWithText("One roadmap project is visible in your division.")
            .RespondWithProviderError("server_is_overloaded")
            .RespondWithProviderError("server_is_overloaded")
            .RespondWithText("The roadmap project is active."));
        using var client = host.CreateClient("spm-245-provider-user");
        var conversationId = await host.CreateConversationAsync(client);

        // The provider was overloaded once before it answered: the turn calls the model again.
        var retried = await host.SendAsync(client, conversationId, "Which roadmap projects exist?");

        Assert.Equal("completed", retried[^1].Data.GetProperty("status").GetString());

        // It stays overloaded: the turn fails, but the conversation takes the next question.
        var failed = await host.SendAsync(client, conversationId, "Is the roadmap project active?");

        Assert.Equal("failed", failed[^1].Data.GetProperty("status").GetString());
        Assert.Equal("assistant-model-unavailable", failed[^1].Data.GetProperty("errorCode").GetString());
        var afterFailure = await host.GetJsonAsync(client, $"/api/assistant/conversations/{conversationId}");
        Assert.Equal("failed", afterFailure.GetProperty("status").GetString());

        var asked = await host.SendAsync(client, conversationId, "Is the roadmap project active?");

        Assert.Equal("completed", asked[^1].Data.GetProperty("status").GetString());
        var conversation = await host.GetJsonAsync(client, $"/api/assistant/conversations/{conversationId}");
        Assert.Equal("idle", conversation.GetProperty("status").GetString());
    }

    [Fact]
    public async Task SPM_246_a_status_change_pauses_for_approval_and_resumes_with_verification()
    {
        var projectId = Guid.NewGuid();
        host.Model.Use(new NhAiScriptedChatClient()
            .RespondWithFunctionCall(
                "projects_change_status_v1",
                new { input = new { projectId, status = (int)ProjectStatus.Active } })
            .RespondWithText("The project is active now."));
        using var client = host.CreateClient("spm-246-user");
        client.DefaultRequestHeaders.AcceptLanguage.Clear();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("nl-NL");
        var resources = new ResourceManager(typeof(SampleAssistantToolPresenter));
        var expectedDisplayName = resources.GetString(
            "ToolProjectStatusChange",
            CultureInfo.GetCultureInfo("nl-NL"));
        Assert.NotNull(expectedDisplayName);
        var conversationId = await host.CreateConversationAsync(client);

        var paused = await host.SendAsync(client, conversationId, "Activate the project.");

        var approval = paused.Single(evt => evt.Name == "approval.required").Data;
        Assert.Equal("projects.change-status", approval.GetProperty("toolId").GetString());
        var presentation = approval.GetProperty("presentation");
        Assert.Equal(expectedDisplayName, presentation.GetProperty("toolDisplayName").GetString());
        Assert.Contains("PRJ-APPROVAL", presentation.GetProperty("summary").GetString());
        // The project, and its status with the status it has now: the card shows the change.
        Assert.Equal(2, presentation.GetProperty("fields").GetArrayLength());
        var status = presentation.GetProperty("fields")[1];
        Assert.Equal("changed", status.GetProperty("change").GetString());
        Assert.NotEqual(status.GetProperty("currentValue").GetString(), status.GetProperty("value").GetString());
        Assert.Contains($"division:{host.DivisionId}", approval.GetProperty("targets").EnumerateArray().Select(target => target.GetString()));
        Assert.Equal("waiting-for-approval", paused[^1].Data.GetProperty("status").GetString());
        Assert.DoesNotContain(host.Projects.StatusChanges, change => change.ProjectId == projectId);

        var resumed = await host.DecideAsync(client, conversationId, approval, "approve");

        var completed = resumed.Single(evt => evt.Name == "tool.completed").Data;
        Assert.Equal("succeeded", completed.GetProperty("status").GetString());
        Assert.Equal("completed", resumed[^1].Data.GetProperty("status").GetString());
        Assert.Equal(ProjectStatus.Active, host.Projects.StatusChanges.Single(change => change.ProjectId == projectId).Status);
        Assert.Contains(projectId, host.Projects.VerifiedProjects);
        var conversation = await host.GetJsonAsync(client, $"/api/assistant/conversations/{conversationId}");
        var storedApproval = conversation.GetProperty("messages")
            .EnumerateArray()
            .SelectMany(message => message.GetProperty("parts").EnumerateArray())
            .Single(part => part.GetProperty("type").GetString() == "approval");
        Assert.Equal(
            expectedDisplayName,
            storedApproval.GetProperty("presentation").GetProperty("toolDisplayName").GetString());
        // The presentation keeps within the caps, so it is never dropped for the generic summary.
        Assert.InRange(presentation.GetProperty("fields").GetArrayLength(), 1, NewHeap.Platform.AI.Chat.NhAssistantPresentationLimits.MaxFields);
        Assert.InRange(presentation.GetProperty("summary").GetString()!.Length, 1, NewHeap.Platform.AI.Chat.NhAssistantPresentationLimits.MaxSummaryLength);
        // It was presented in every supported culture: a reader in English reads it in English.
        using var english = host.CreateClient("spm-246-user");
        english.DefaultRequestHeaders.AcceptLanguage.Clear();
        english.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en-US");
        var englishApproval = (await host.GetJsonAsync(english, $"/api/assistant/conversations/{conversationId}"))
            .GetProperty("messages")
            .EnumerateArray()
            .SelectMany(message => message.GetProperty("parts").EnumerateArray())
            .Single(part => part.GetProperty("type").GetString() == "approval");
        Assert.Equal(
            resources.GetString("ToolProjectStatusChange", CultureInfo.GetCultureInfo("en-US")),
            englishApproval.GetProperty("presentation").GetProperty("toolDisplayName").GetString());
        var audit = host.Services.GetRequiredService<SampleAssistantAuditLog>().Events;
        Assert.Contains(audit, evt => evt.Kind == NewHeap.Platform.AI.Chat.NhAssistantAuditEventKind.ApprovalApproved);
        Assert.Contains(audit, evt => evt.ToolId == "projects.change-status" && evt.ResultCode == "succeeded");
    }

    [Fact]
    public async Task SPM_247_budget_and_idempotency_ledgers_are_durable_in_postgresql()
    {
        const string user = "spm-247-user";
        var projectId = Guid.NewGuid();
        host.Model.Use(new NhAiScriptedChatClient()
            .RespondWithFunctionCall("projects_search_v1", new { input = new { query = "backlog", limit = 5 } })
            .RespondWithFunctionCall(
                "projects_change_status_v1",
                new { input = new { projectId, status = (int)ProjectStatus.OnHold } })
            .RespondWithText("The project is on hold."));
        var usage = host.Services.GetRequiredService<ProjectAiBudgetUsage>();
        var chatCalls = usage.Calls(NhAiBudgetPurposes.Chat, SampleAssistantComposition.AgentId);
        var agentCalls = usage.Calls(NhAiBudgetPurposes.AgentRun);
        using var client = host.CreateClient(user);
        var conversationId = await host.CreateConversationAsync(client);
        var paused = await host.SendAsync(client, conversationId, "Put the backlog project on hold.");
        var approval = paused.Single(evt => evt.Name == "approval.required").Data;
        await host.DecideAsync(client, conversationId, approval, "approve");

        // The application's budget manager reserved the chat's three model and two tool calls as a
        // person's chat with the assistant, not as an agent's work.
        Assert.Equal(5, usage.Calls(NhAiBudgetPurposes.Chat, SampleAssistantComposition.AgentId) - chatCalls);
        Assert.Equal(agentCalls, usage.Calls(NhAiBudgetPurposes.AgentRun));

        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        var toolCalls = await ScalarAsync<int>(
            connection,
            """SELECT "ToolCalls" FROM nhai."AssistantBudgetLedger" WHERE "ActorId" = @actor""",
            ("actor", user));
        var leaseStatus = await ScalarAsync<string>(
            connection,
            """SELECT "Status" FROM nhai."AssistantIdempotencyLease" WHERE "ToolId" = 'projects.change-status' AND "IdempotencyKey" = @key""",
            ("key", "assistant-" + approval.GetProperty("proposalId").GetGuid().ToString("N")));
        Assert.Equal(2, toolCalls);
        Assert.Equal("completed", leaseStatus);

        await using (var exhaust = new NpgsqlCommand(
            """UPDATE nhai."AssistantBudgetLedger" SET "ToolCalls" = 100 WHERE "ActorId" = @actor""",
            connection))
        {
            exhaust.Parameters.AddWithValue("actor", user);
            await exhaust.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }
        host.Model.Use(new NhAiScriptedChatClient()
            .RespondWithFunctionCall("projects_search_v1", new { input = new { query = "backlog", limit = 5 } }));
        var exhausted = await host.SendAsync(client, conversationId, "Search once more.");

        Assert.Equal("error", exhausted[^1].Name);
        Assert.Equal("assistant-budget-exhausted", exhausted[^1].Data.GetProperty("code").GetString());
    }

    private static async Task<T> ScalarAsync<T>(
        NpgsqlConnection connection,
        string sql,
        params (string Name, object Value)[] parameters)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }
        return (T)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }
}

/// <summary>
/// One Kestrel host with the sample assistant composition over a migrated sample database of its own
/// on the shared <see cref="SamplePostgreSqlServer"/>. Project data is served by an in-memory fake so
/// the evidence focuses on the assistant. Derived hosts add compositions (such as the API bridge)
/// through the protected hooks.
/// </summary>
public class AssistantSampleHost(SamplePostgreSqlServer postgreSql) : IAsyncLifetime
{
    protected const string ManagePolicy = "app.active-division.project.manage";

    /// <summary>The assistant's OAuth callback that authorization servers redirect to (SPM-299).</summary>
    public const string OAuthRedirectUri = "https://sample-project-management-api.dev.localhost:5281/api/assistant/mcp/oauth/callback";

    /// <summary>
    /// The header with which a client of the host names the test it belongs to
    /// (<see cref="BeginTestAsync"/>).
    /// </summary>
    private const string TestHeader = "X-Sample-Test";

    private string? _connectionString;
    private WebApplication? _app;
    private Uri? _baseAddress;
    private int _runningTest;

    public Guid DivisionId { get; } = Guid.NewGuid();

    public SwitchableChatClient Model { get; } = new();

    public FakeProjects Projects { get; } = new();

    /// <summary>The connection string of the host's own database.</summary>
    public string ConnectionString => _connectionString!;

    public IServiceProvider Services => _app!.Services;

    public virtual async ValueTask InitializeAsync()
    {
        _connectionString = CreatesOwnSchema
            ? await postgreSql.CreateDatabaseAsync("assistant_sample")
            : await postgreSql.CreateMigratedDatabaseAsync("assistant_sample");

        await OnDatabaseCreatedAsync();
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = EnvironmentName });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        ConfigureLogging(builder.Logging);
        var settings = new Dictionary<string, string?>
        {
            ["Database:ConnectionStringName"] = "DefaultConnection",
            ["ConnectionStrings:DefaultConnection"] = ConnectionString,
            ["NewHeap:AI:Assistant:Enabled"] = "true",
            // SPM-403: as in appsettings.Development.json, people rate the assistant's answers.
            ["NewHeap:AI:Assistant:MessageFeedback"] = "true",
            // SPM-299: as in appsettings.Development.json; the tests play the browser themselves.
            ["NewHeap:AI:Assistant:Mcp:OAuth:RedirectUri"] = OAuthRedirectUri
        };
        ConfigureSettings(settings);
        builder.Configuration.AddInMemoryCollection(settings);
        var services = builder.Services;
        services.AddAuthentication(SampleTestAuthenticationHandler.Scheme)
            .AddScheme<AuthenticationSchemeOptions, SampleTestAuthenticationHandler>(SampleTestAuthenticationHandler.Scheme, _ => { });
        services.AddAuthorization(options =>
        {
            options.AddPolicy(SampleAssistantComposition.AccessPolicy, policy => policy.RequireAuthenticatedUser());
            options.AddPolicy(SampleAssistantComposition.AdminPolicy, policy => policy.RequireClaim("permission", "app.project.manage"));
            ConfigureAuthorization(options);
        });
        services.AddSingleton(Projects);
        services.AddSingleton<IProjectAiReadService>(Projects);
        services.AddSingleton<IProjectAiMutationService>(Projects);
        services.AddSingleton<IProjectAiContextService>(Projects);
        services.AddScoped<ProjectAiTools>();
        services.AddKeyedSingleton<IChatClient>(SampleAssistantComposition.ModelKey, Model);
        // The sample's participant directory reads users and divisions through the sample DAL.
        services.AddDbContext<SampleProjectManagement.DAL.SampleProjectManagementDbContext>(options =>
            options.UseNpgsql(ConnectionString));

        // The same AI composition order as SampleProjectManagement.Api/Program.cs.
        services.AddSampleProjectManagementAi();
        services.AddNewHeapPlatformAIAspNet(ai => ai
            .UseToolInvocationPurpose("project-assistance")
            .AddActiveDivisionScope(SampleAssistantComposition.AccessPolicy)
            .AddCapabilityGrant(ProjectAiTools.ReadCapability, SampleAssistantComposition.AccessPolicy)
            .AddCapabilityGrant(ProjectAiTools.ManageCapability, ManagePolicy));
        ConfigureServices(services);
        services.AddSampleAssistant(builder.Environment, builder.Configuration);
        ConfigureAssistant(services);
        services.Configure<RequestLocalizationOptions>(options =>
        {
            var supportedCultures = new[]
            {
                CultureInfo.GetCultureInfo("en-US"),
                CultureInfo.GetCultureInfo("nl-NL")
            };
            options.DefaultRequestCulture = new RequestCulture(supportedCultures[0]);
            options.SupportedCultures = supportedCultures;
            options.SupportedUICultures = supportedCultures;
        });

        _app = builder.Build();
        // A request of one of the host's clients carries its test into the turn it starts.
        _app.Use((context, next) =>
        {
            SampleTestRequests.Current = int.TryParse(
                context.Request.Headers[TestHeader],
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var test)
                ? test
                : null;
            return next(context);
        });
        _app.UseRequestLocalization();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapSampleAssistant();
        MapEndpoints(_app);
        await _app.StartAsync();
        _baseAddress = new Uri(_app.Urls.First());
    }

    /// <summary>The address the host listens on.</summary>
    public Uri BaseAddress => _baseAddress!;

    /// <summary>
    /// The number of the test that runs on this host, counted by <see cref="BeginTestAsync"/>; zero while
    /// the class that shares the host does not count its tests.
    /// </summary>
    protected int RunningTest => Volatile.Read(ref _runningTest);

    /// <summary>
    /// Starts the next test of a class that shares this host; the class calls it before every test. The
    /// clients the host creates from now on belong to that test, so the host can tell the turns the test
    /// starts from work that earlier tests left behind. A derived host with work in the background first
    /// lets that work end.
    /// </summary>
    public virtual Task BeginTestAsync()
    {
        Interlocked.Increment(ref _runningTest);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Whether the calling flow descends from a request that a client of the running test made, as the
    /// chat turn does that such a request starts.
    /// </summary>
    protected bool IsRequestOfRunningTest()
    {
        return SampleTestRequests.Current == RunningTest;
    }

    /// <summary>
    /// The environment the host runs in: Development, as the sample runs locally, unless a derived
    /// host runs as a test host of another environment (SPM-331).
    /// </summary>
    protected virtual string EnvironmentName => "Development";

    /// <summary>Maps endpoints after the assistant's, such as the API's controllers.</summary>
    protected virtual void MapEndpoints(WebApplication app)
    {
    }

    /// <summary>
    /// Whether the host's application creates its own schema, such as the partner portal. Such a host
    /// gets an empty database of its own instead of a migrated sample database.
    /// </summary>
    protected virtual bool CreatesOwnSchema => false;

    /// <summary>
    /// Runs after the host's database is ready and before the host is built, for example to create
    /// the application's own schema or rows that hosted services need from their first run.
    /// </summary>
    protected virtual Task OnDatabaseCreatedAsync()
    {
        return Task.CompletedTask;
    }

    /// <summary>
    /// Adds services after <c>AddSampleAssistant</c>, the position of <c>AddSampleIntakeReviewer</c>
    /// in Program.cs.
    /// </summary>
    protected virtual void ConfigureAssistant(IServiceCollection services)
    {
    }

    /// <summary>Adds logging providers; the base host logs nothing.</summary>
    protected virtual void ConfigureLogging(ILoggingBuilder logging)
    {
    }

    /// <summary>Adds configuration values before the host is built.</summary>
    protected virtual void ConfigureSettings(IDictionary<string, string?> settings)
    {
    }

    /// <summary>
    /// Registers the manage policy. The base host lets every signed-in user manage projects of
    /// the active division; derived hosts can tie it to a permission.
    /// </summary>
    protected virtual void ConfigureAuthorization(Microsoft.AspNetCore.Authorization.AuthorizationOptions options)
    {
        options.AddPolicy(ManagePolicy, policy => policy.RequireAuthenticatedUser());
    }

    /// <summary>
    /// Adds services after <c>AddNewHeapPlatformAIAspNet</c> and before <c>AddSampleAssistant</c>,
    /// the position of <c>AddSampleAiBridge</c> in Program.cs.
    /// </summary>
    protected virtual void ConfigureServices(IServiceCollection services)
    {
    }

    public virtual async ValueTask DisposeAsync()
    {
        if (_app is not null)
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
    }

    /// <summary>
    /// A client without a signed-in user, such as an external system that calls a webhook.
    /// </summary>
    public HttpClient CreateAnonymousClient()
    {
        var client = new HttpClient { BaseAddress = _baseAddress, Timeout = TimeSpan.FromMinutes(2) };
        client.DefaultRequestHeaders.Add(TestHeader, RunningTest.ToString(CultureInfo.InvariantCulture));
        return client;
    }

    public HttpClient CreateClient(string user, bool admin = false, params string[] permissions)
    {
        var client = new HttpClient { BaseAddress = _baseAddress, Timeout = TimeSpan.FromMinutes(2) };
        client.DefaultRequestHeaders.Add(TestHeader, RunningTest.ToString(CultureInfo.InvariantCulture));
        client.DefaultRequestHeaders.Add(SampleTestAuthenticationHandler.UserHeader, user);
        // The bridge forwards the caller's bearer token to the API; the test scheme ignores it.
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "token-of-" + user);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en-US");
        if (admin)
        {
            client.DefaultRequestHeaders.Add(SampleTestAuthenticationHandler.AdminHeader, "true");
        }
        if (permissions.Length > 0)
        {
            client.DefaultRequestHeaders.Add(SampleTestAuthenticationHandler.PermissionsHeader, string.Join(',', permissions));
        }
        client.DefaultRequestHeaders.Add("X-NH-ActiveDivisionId", DivisionId.ToString());
        return client;
    }

    /// <summary>
    /// A client of an impersonation session in which <paramref name="impersonatedBy"/> acts as
    /// <paramref name="user"/>, with the NewHeap impersonation origin on the principal.
    /// </summary>
    public HttpClient CreateImpersonationClient(string user, string impersonatedBy)
    {
        var client = CreateClient(user);
        client.DefaultRequestHeaders.Add(SampleTestAuthenticationHandler.ImpersonatedByHeader, impersonatedBy);
        return client;
    }

    public async Task<Guid> CreateConversationAsync(HttpClient client)
    {
        using var response = await client.PostAsync(
            "/api/assistant/conversations",
            Json(new { agentId = SampleAssistantComposition.AgentId }),
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ReadJsonAsync(response)).GetProperty("id").GetGuid();
    }

    public Task<IReadOnlyList<SampleServerSentEvent>> SendAsync(HttpClient client, Guid conversationId, string text)
    {
        return SendAsync(client, conversationId, text, null);
    }

    public async Task<IReadOnlyList<SampleServerSentEvent>> SendAsync(
        HttpClient client,
        Guid conversationId,
        string text,
        object? clientContext)
    {
        using var response = await client.PostAsync(
            $"/api/assistant/conversations/{conversationId}/messages",
            Json(new { text, clientMessageId = Guid.NewGuid().ToString("N"), clientContext }),
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadEventsAsync(response);
    }

    /// <summary>
    /// SPM-305: sends a message that carries the references of files uploaded to the conversation.
    /// </summary>
    public async Task<IReadOnlyList<SampleServerSentEvent>> SendWithFilesAsync(
        HttpClient client,
        Guid conversationId,
        string text,
        params JsonElement[] files)
    {
        using var response = await client.PostAsync(
            $"/api/assistant/conversations/{conversationId}/messages",
            Json(new { text, clientMessageId = Guid.NewGuid().ToString("N"), files }),
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadEventsAsync(response);
    }

    public async Task<IReadOnlyList<SampleServerSentEvent>> DecideAsync(
        HttpClient client,
        Guid conversationId,
        JsonElement approval,
        string decision)
    {
        using var response = await client.PostAsync(
            $"/api/assistant/conversations/{conversationId}/approvals/{approval.GetProperty("approvalId").GetGuid()}/decide",
            Json(new { decision, expectedProposalHash = approval.GetProperty("proposalHash").GetString() }),
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadEventsAsync(response);
    }

    /// <summary>
    /// SPM-334: answers the question a chat's turn waits for with the choice at <paramref name="choice"/>.
    /// Returns the status and, on success, the events of the resumed turn, otherwise the error body.
    /// </summary>
    public async Task<(HttpStatusCode Status, IReadOnlyList<SampleServerSentEvent> Events, JsonElement? Error)> AnswerQuestionAsync(
        HttpClient client,
        Guid conversationId,
        Guid questionId,
        int choice)
    {
        using var response = await client.PostAsync(
            $"/api/assistant/conversations/{conversationId}/questions/{questionId}/answer",
            Json(new { choice }),
            TestContext.Current.CancellationToken);
        return response.StatusCode == HttpStatusCode.OK
            ? (response.StatusCode, await ReadEventsAsync(response), null)
            : (response.StatusCode, [], await ReadJsonAsync(response));
    }

    public async Task<JsonElement> GetJsonAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);
        return await ReadJsonAsync(response);
    }

    public static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return document.RootElement.Clone();
    }

    private static async Task<IReadOnlyList<SampleServerSentEvent>> ReadEventsAsync(HttpResponseMessage response)
    {
        var events = new List<SampleServerSentEvent>();
        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken));
        string? name = null;
        while (await reader.ReadLineAsync(TestContext.Current.CancellationToken) is { } line)
        {
            if (line.StartsWith("event: ", StringComparison.Ordinal))
            {
                name = line["event: ".Length..];
            }
            else if (line.StartsWith("data: ", StringComparison.Ordinal) && name is not null)
            {
                using var document = JsonDocument.Parse(line["data: ".Length..]);
                events.Add(new SampleServerSentEvent(name, document.RootElement.Clone()));
                name = null;
            }
        }
        return events;
    }

    public static StringContent Json(object body)
    {
        var content = new StringContent(JsonSerializer.Serialize(body, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return content;
    }
}

public sealed record SampleServerSentEvent(string Name, JsonElement Data);

/// <summary>
/// In-memory project data for the assistant evidence.
/// </summary>
public sealed class FakeProjects : IProjectAiReadService, IProjectAiMutationService, IProjectAiContextService
{
    /// <summary>
    /// The project descriptions per division that context searches return; empty unless a test sets them.
    /// </summary>
    public ConcurrentDictionary<Guid, IReadOnlyList<ProjectAiContextDocument>> ContextDocuments { get; } = new();

    public ConcurrentQueue<(Guid DivisionId, string Query)> ContextSearches { get; } = new();

    public Task<IReadOnlyList<ProjectAiContextDocument>> SearchContextForAiAsync(
        Guid divisionId,
        string query,
        int limit,
        CancellationToken cancellationToken = default)
    {
        ContextSearches.Enqueue((divisionId, query));
        IReadOnlyList<ProjectAiContextDocument> documents = ContextDocuments.TryGetValue(divisionId, out var stored)
            ? stored.Take(limit).ToArray()
            : [];
        return Task.FromResult(documents);
    }

    private readonly ConcurrentDictionary<Guid, ProjectStatus> _statuses = new();

    public ConcurrentQueue<Guid> SearchedDivisions { get; } = new();

    public ConcurrentQueue<(Guid ProjectId, ProjectStatus Status)> StatusChanges { get; } = new();

    /// <summary>
    /// The agent cause of every status change, as the tool passes it on for the status event (SPM-308,
    /// SPM-342).
    /// </summary>
    public ConcurrentQueue<(Guid ProjectId, ProjectAgentCause? Cause)> ChangeCauses { get; } = new();

    public ConcurrentQueue<Guid> VerifiedProjects { get; } = new();

    public Task<ProjectAiApprovalItem?> GetForAiApprovalAsync(
        Guid divisionId,
        Guid projectId,
        CancellationToken cancellationToken = default)
    {
        var status = _statuses.GetValueOrDefault(projectId, ProjectStatus.Draft);
        return Task.FromResult<ProjectAiApprovalItem?>(new ProjectAiApprovalItem(
            projectId,
            "PRJ-APPROVAL",
            "Approval evidence",
            status));
    }

    /// <summary>
    /// What one search allocates while it runs, as a search over a large catalog does; none by default
    /// (SPM-373).
    /// </summary>
    public int SearchWorkBytes { get; set; }

    public Task<IReadOnlyList<ProjectAiSearchItem>> SearchForAiAsync(
        Guid divisionId,
        string? query,
        int limit,
        CancellationToken cancellationToken = default)
    {
        if (SearchWorkBytes > 0)
        {
            var work = new byte[SearchWorkBytes];
            work[^1] = 1;
            GC.KeepAlive(work);
        }
        SearchedDivisions.Enqueue(divisionId);
        IReadOnlyList<ProjectAiSearchItem> items = [new ProjectAiSearchItem(Guid.NewGuid(), "PRJ-1", "Roadmap")];
        return Task.FromResult(items);
    }

    public Task<TaskResult<ProjectAiStatusChangeReport>> ChangeStatusForAiAsync(
        Guid divisionId,
        Guid projectId,
        ProjectStatus status,
        ProjectAgentCause? agentCause,
        CancellationToken cancellationToken = default)
    {
        var previous = _statuses.GetValueOrDefault(projectId, ProjectStatus.Draft);
        _statuses[projectId] = status;
        StatusChanges.Enqueue((projectId, status));
        ChangeCauses.Enqueue((projectId, agentCause));
        return Task.FromResult(TaskResult<ProjectAiStatusChangeReport>.Succeeded(
            new ProjectAiStatusChangeReport(projectId, previous, status, true)));
    }

    public Task<ProjectStatus?> GetStatusForAiAsync(
        Guid divisionId,
        Guid projectId,
        CancellationToken cancellationToken = default)
    {
        VerifiedProjects.Enqueue(projectId);
        return Task.FromResult<ProjectStatus?>(_statuses.TryGetValue(projectId, out var status) ? status : null);
    }
}

/// <summary>
/// Lets each test install its own scripted model on the shared host. A script installed with
/// <see cref="UseFor"/> answers only the turns of that agent, so a run another agent starts on its own,
/// such as the intake reviewer on every new project once the outbox delivers the event, never takes
/// the test's scripted answers; those turns get the client <see cref="Use"/> installed. A script installed
/// with <see cref="UseForChats"/> answers only people's chats, such as a chat with the agent builder
/// (SPM-394), which has no agent scope of its own; runs keep the other client. On a host that tells
/// its tests apart (<see cref="UseForOtherWork"/>), none of them answers work the running test did not
/// start, such as a run about a project of an earlier test or a turn nobody typed that an earlier
/// test's report starts two seconds later.
/// </summary>
public sealed class SwitchableChatClient : IChatClient
{
    private IChatClient _current = new NhAiScriptedChatClient();
    private (string AgentId, IChatClient Client)? _agent;
    private IChatClient? _chats;
    private (IChatClient Client, Func<bool> StartedByRunningTest)? _otherWork;

    /// <summary>Installs <paramref name="client"/> for every turn and forgets a script of one agent or of chats.</summary>
    public void Use(IChatClient client)
    {
        _agent = null;
        _chats = null;
        _current = client;
    }

    /// <summary>Installs <paramref name="client"/> for people's chats only: turns without an agent scope.</summary>
    public void UseForChats(IChatClient client)
    {
        _chats = client;
    }

    /// <summary>Installs <paramref name="client"/> for the turns of <paramref name="agentId"/> only.</summary>
    public void UseFor(string agentId, IChatClient client)
    {
        _agent = (agentId, client);
    }

    /// <summary>
    /// Gives <paramref name="client"/> every turn that <paramref name="startedByRunningTest"/> does not
    /// call the running test's own, whatever the test installs. The host sets it once, with the model it
    /// answers with when no test installed one.
    /// </summary>
    public void UseForOtherWork(IChatClient client, Func<bool> startedByRunningTest)
    {
        _otherWork = (client, startedByRunningTest);
    }

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        return Client().GetResponseAsync(messages, options, cancellationToken);
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await foreach (var update in Client().GetStreamingResponseAsync(messages, options, cancellationToken))
        {
            yield return update;
        }
    }

    /// <summary>
    /// The client of the agent whose turn calls, by the turn's ambient agent scope, or of a person's chat,
    /// which has none.
    /// </summary>
    private IChatClient Client()
    {
        if (_otherWork is { } otherWork && !otherWork.StartedByRunningTest())
        {
            return otherWork.Client;
        }

        if (_chats is { } chats && NhAiAgentInvocationScopes.Current is null)
        {
            return chats;
        }

        return _agent is { } agent
               && string.Equals(NhAiAgentInvocationScopes.Current?.AgentId, agent.AgentId, StringComparison.Ordinal)
            ? agent.Client
            : _current;
    }

    public object? GetService(Type serviceType, object? serviceKey = null)
    {
        return serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;
    }

    public void Dispose()
    {
    }
}

/// <summary>
/// The test whose client made the request the calling flow descends from. A chat turn runs in a flow of
/// the request that starts it, so it carries that test; a run in the background and a turn nobody typed
/// start in a flow of their own and carry none.
/// </summary>
internal static class SampleTestRequests
{
    private static readonly AsyncLocal<int?> CurrentTest = new();

    public static int? Current
    {
        get => CurrentTest.Value;
        set => CurrentTest.Value = value;
    }
}

internal sealed class SampleTestAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string Scheme = "sample-test";
    public const string UserHeader = "X-Sample-User";
    public const string AdminHeader = "X-Sample-Admin";
    public const string PermissionsHeader = "X-Sample-Permissions";
    public const string NameHeader = "X-Sample-Name";
    public const string RolesHeader = "X-Sample-Roles";

    /// <summary>
    /// The user who impersonates the signed-in user: the principal then carries the NewHeap impersonation
    /// origin, as the access token of an impersonation session does.
    /// </summary>
    public const string ImpersonatedByHeader = "X-Sample-Impersonated-By";

    /// <summary>
    /// The issuer of the caller's token, as its <c>iss</c> claim: another application's when it calls
    /// the API for one of its people (SPM-366).
    /// </summary>
    public const string IssuerHeader = "X-Sample-Issuer";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var user = Request.Headers[UserHeader].ToString();
        if (string.IsNullOrWhiteSpace(user))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, user) };
        if (Request.Headers.ContainsKey(AdminHeader))
        {
            claims.Add(new Claim("permission", "app.project.manage"));
        }
        if (Request.Headers[NameHeader].ToString() is { Length: > 0 } name)
        {
            claims.Add(new Claim(ClaimTypes.Name, name));
        }
        foreach (var role in Request.Headers[RolesHeader].ToString()
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }
        foreach (var permission in Request.Headers[PermissionsHeader].ToString()
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            claims.Add(new Claim("permission", permission));
        }
        if (Request.Headers[ImpersonatedByHeader].ToString() is { Length: > 0 } impersonatedBy)
        {
            claims.Add(new Claim(NhPlatformClaimTypes.ImpersonateOriginUserId, impersonatedBy));
        }
        if (Request.Headers[IssuerHeader].ToString() is { Length: > 0 } issuer)
        {
            claims.Add(new Claim("iss", issuer));
        }
        var identity = new ClaimsIdentity(claims, Scheme);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme)));
    }
}
