using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NewHeap.Platform.AI.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Runs;
using NewHeap.Platform.AI.Chat.Tests.Infrastructure;
using NewHeap.Platform.AI.Test;
using Xunit;

namespace NewHeap.Platform.AI.Chat.Tests;

/// <summary>
/// AO-12, the view "Ran on its own" over HTTP: <c>GET admin/without-approval/report</c> answers only an
/// administrator, answers what <see cref="INhAssistantWithoutApprovalReport"/> answers for the same query,
/// narrows to an agent, a tool and a period with a bounded list of runs, and refuses a filter with 400
/// <c>assistant-run-filter-invalid</c> and the refused parameters, as the runs view does. The endpoint adds no
/// query of its own: the report's queries are proven on both providers by
/// <see cref="AssistantWithoutApprovalBoundsTests"/>, so this runs on PostgreSQL.
/// </summary>
public sealed class AssistantWithoutApprovalReportEndpointTests(AssistantDatabaseFixture database) : IClassFixture<AssistantDatabaseFixture>
{
    private const string AgentId = "project-assistant";
    private const string ServiceAccount = "approver-1";
    private const string Administrator = "admin-1";
    private const string Route = "/api/assistant/admin/without-approval/report";
    private static readonly DateTimeOffset Start = new(2026, 12, 16, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = DateOnly.FromDateTime(Start.UtcDateTime);

    [Theory]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task Only_an_administrator_reads_what_ran_without_approval_as_the_report_answers_it_within_its_filters(AssistantTestProvider provider)
    {
        await using var app = await AssistantWebApplication.StartAsync(
            database,
            new NhAiScriptedChatClient(),
            configure: services =>
            {
                services.AddSingleton<TimeProvider>(new AssistantTestClock(Start));
                services.AddSingleton<WithoutApprovalToolRecorder>();
                services.AddNewHeapPlatformAI(ai => ai.AddGeneratedToolCatalog<WithoutApprovalToolCatalog>());
            },
            assistantBuilder: assistant => assistant
                .ConfigureWithoutApproval(options =>
                {
                    options.MaxRunsPerDay = 10;
                    options.FallbackAfterFailures = 3;
                })
                .ConfigureAgent(AgentId, agent => agent.ServiceAccount(ServiceAccount)),
            provider: provider);
        var (live, fellBack) = await SeedAsync(app);
        using var user = app.CreateClient();
        using var admin = app.CreateClient(Administrator, admin: true);

        // A person without the administration policy reads nothing.
        using var forbidden = await user.GetAsync(Route);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal("assistant-forbidden", (await ReadJsonAsync(forbidden)).GetProperty("code").GetString());

        // The administrator reads what the report answers for the same query, to the character.
        using var all = await admin.GetAsync(Route);
        Assert.Equal(HttpStatusCode.OK, all.StatusCode);
        Assert.Equal(await ReportJsonAsync(app, new NhAssistantWithoutApprovalReportQuery()), await all.Content.ReadAsStringAsync());
        var body = await ReadJsonAsync(all);
        Assert.Equal(("allowed", 10, 3), (
            body.GetProperty("setting").GetProperty("mode").GetString(),
            body.GetProperty("setting").GetProperty("maxRunsPerDay").GetInt32(),
            body.GetProperty("setting").GetProperty("fallbackAfterFailures").GetInt32()));
        Assert.Equal(("2026-11-17", "2026-12-16"), (body.GetProperty("from").GetString(), body.GetProperty("to").GetString()));
        Assert.Equal(4, body.GetProperty("runs").GetArrayLength());
        var order = Assert.Single(body.GetProperty("runs").EnumerateArray(), run => run.GetProperty("toolId").GetString() == WithoutApprovalToolCatalog.Order.Id);
        Assert.True(order.GetProperty("executedByApplication").GetBoolean());
        Assert.False(order.GetProperty("approvalId").ValueKind == JsonValueKind.Null);
        var fallback = Assert.Single(body.GetProperty("fallbacks").EnumerateArray());
        Assert.Equal((fellBack, live, "repeated-failures"), (fallback.GetProperty("version").GetInt32(), fallback.GetProperty("liveVersion").GetInt32(), fallback.GetProperty("reasonCode").GetString()));

        // An agent, a tool and a period narrow it, and maxRuns bounds the list of runs.
        var narrowed = $"{Route}?agentId={AgentId}&toolId={WithoutApprovalToolCatalog.Tick.Id}&from=2026-12-16&to=2026-12-16&maxRuns=1";
        using var today = await admin.GetAsync(narrowed);
        Assert.Equal(
            await ReportJsonAsync(app, new NhAssistantWithoutApprovalReportQuery(Today, Today) { AgentId = AgentId, ToolId = WithoutApprovalToolCatalog.Tick.Id, MaxRuns = 1 }),
            await today.Content.ReadAsStringAsync());
        var tick = await ReadJsonAsync(today);
        var day = Assert.Single(tick.GetProperty("days").EnumerateArray());
        Assert.Equal((2, 1, 1), (day.GetProperty("runs").GetInt32(), day.GetProperty("succeeded").GetInt32(), day.GetProperty("failed").GetInt32()));
        Assert.Equal(1, tick.GetProperty("runs").GetArrayLength());
        Assert.True(tick.GetProperty("runsTruncated").GetBoolean());
        using var yesterday = await admin.GetAsync($"{Route}?from=2026-12-15&to=2026-12-15");
        var before = await ReadJsonAsync(yesterday);
        Assert.Equal(1, Assert.Single(before.GetProperty("days").EnumerateArray()).GetProperty("runs").GetInt32());
        // An agent nobody knows lists nothing, as the view per kind of action.
        using var nobody = await admin.GetAsync($"{Route}?agentId=someone-else");
        var empty = await ReadJsonAsync(nobody);
        Assert.Equal((0, 0, 0, 0), (empty.GetProperty("days").GetArrayLength(), empty.GetProperty("runs").GetArrayLength(), empty.GetProperty("switches").GetArrayLength(), empty.GetProperty("fallbacks").GetArrayLength()));

        // Refused filters answer 400 with every refused parameter at once, as the runs view does.
        var tooLong = new string('a', 257);
        using var refused = await admin.GetAsync($"{Route}?from=2026-12-20&to=2026-12-10&agentId={tooLong[..129]}&toolId={tooLong}&maxRuns=0");
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        var errors = await ReadJsonAsync(refused);
        Assert.Equal(NhAssistantErrorCodes.RunFilterInvalid, errors.GetProperty("code").GetString());
        Assert.Equal(
            ["agentId", "from", "maxRuns", "toolId"],
            errors.GetProperty("errors").EnumerateObject().Select(field => field.Name).Order(StringComparer.Ordinal).ToArray());
        using var tooHigh = await admin.GetAsync($"{Route}?maxRuns=1001");
        Assert.Equal(["maxRuns"], (await ReadJsonAsync(tooHigh)).GetProperty("errors").EnumerateObject().Select(field => field.Name).ToArray());
        using var tooLongAPeriod = await admin.GetAsync($"{Route}?from=2025-12-15&to=2026-12-16");
        Assert.Equal(HttpStatusCode.BadRequest, tooLongAPeriod.StatusCode);
        // A period of 366 days is the longest one.
        using var longest = await admin.GetAsync($"{Route}?from=2025-12-16&to=2026-12-16");
        Assert.Equal(HttpStatusCode.OK, longest.StatusCode);
        // A first day after today, which only the report knows on the application's clock, answers the same way.
        using var future = await admin.GetAsync($"{Route}?from=2026-12-17");
        Assert.Equal(HttpStatusCode.BadRequest, future.StatusCode);
        var futureErrors = await ReadJsonAsync(future);
        Assert.Equal(
            (NhAssistantErrorCodes.RunFilterInvalid, "invalid"),
            (futureErrors.GetProperty("code").GetString(), futureErrors.GetProperty("errors").GetProperty("from")[0].GetString()));
    }

    /// <summary>
    /// The tick tool's switch went live and fell back to shadow by the platform; three runs of it, two today
    /// and one the day before, and one approved order the application executes today.
    /// </summary>
    private static async Task<(int Live, int FellBack)> SeedAsync(AssistantWebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        // The agent's row, which every run belongs to.
        await services.GetRequiredService<NhAssistantAgentCatalog>().FindAsync(AgentId, false, CancellationToken.None);
        var switches = services.GetRequiredService<INhAssistantWithoutApprovalSwitches>();
        var shadow = await switches.SetAsync(AgentId, WithoutApprovalToolCatalog.Tick.Id, new NhAssistantWithoutApprovalRequest(NhAssistantWithoutApprovalModes.Shadow, 0), Administrator);
        var live = await switches.SetAsync(AgentId, WithoutApprovalToolCatalog.Tick.Id, new NhAssistantWithoutApprovalRequest(NhAssistantWithoutApprovalModes.Live, shadow.Data!.Version), Administrator);
        Assert.True(live.Success);

        var store = services.GetRequiredService<NhAssistantWithoutApprovalStore>();
        var current = (await store.FindCurrentAsync(AgentId, WithoutApprovalToolCatalog.Tick.Id, CancellationToken.None))!;
        Assert.True(await store.AddAsync(
            new AssistantAgentToolSwitch
            {
                Id = Guid.NewGuid(),
                AgentId = AgentId,
                ToolId = WithoutApprovalToolCatalog.Tick.Id,
                Version = current.Version + 1,
                Mode = NhAssistantWithoutApprovalModes.Shadow,
                ContractHash = current.ContractHash,
                ChangedBy = NhAssistantProposalInvalidation.SystemActorId,
                ChangedAt = Start.AddHours(-1),
                ReasonCode = NhAssistantWithoutApprovalReasons.RepeatedFailures
            },
            CancellationToken.None));

        await RunAsync(store, WithoutApprovalToolCatalog.Tick.Id, Today.AddDays(-1), 0, current.Version, NhAssistantWithoutApprovalOutcomes.Succeeded);
        await RunAsync(store, WithoutApprovalToolCatalog.Tick.Id, Today, 1, current.Version, NhAssistantWithoutApprovalOutcomes.Succeeded);
        await RunAsync(store, WithoutApprovalToolCatalog.Tick.Id, Today, 2, current.Version, NhAssistantWithoutApprovalOutcomes.Failed);
        await RunAsync(store, WithoutApprovalToolCatalog.Order.Id, Today, 3, 1, NhAssistantWithoutApprovalOutcomes.Pending, executedByApplication: true);
        return (current.Version, current.Version + 1);
    }

    private static async Task RunAsync(
        NhAssistantWithoutApprovalStore store,
        string toolId,
        DateOnly day,
        int minute,
        int switchVersion,
        string outcome,
        bool executedByApplication = false)
    {
        // Each run at a minute of its own, so the newest first is one order.
        var ranAt = new DateTimeOffset(day.ToDateTime(new TimeOnly(7, minute)), TimeSpan.Zero);
        Assert.True(await store.ReserveRunAsync(
            new AssistantWithoutApprovalRun
            {
                Id = Guid.NewGuid(),
                AgentId = AgentId,
                ToolId = toolId,
                Day = day,
                SwitchVersion = switchVersion,
                Source = executedByApplication ? NhAssistantWithoutApprovalSources.Rule : NhAssistantWithoutApprovalSources.RuleScript,
                ExecutedByApplication = executedByApplication,
                ConversationId = Guid.NewGuid(),
                InvocationId = Guid.NewGuid(),
                ApprovalId = executedByApplication ? Guid.NewGuid() : null,
                RunId = Guid.NewGuid(),
                RanAt = ranAt,
                Outcome = outcome,
                OutcomeCode = outcome == NhAssistantWithoutApprovalOutcomes.Failed ? "task-failed" : null,
                ClosedAt = outcome == NhAssistantWithoutApprovalOutcomes.Pending ? null : ranAt.AddMinutes(1)
            },
            null,
            CancellationToken.None));
    }

    /// <summary>What the report answers for <paramref name="query"/>, as the endpoint writes it.</summary>
    private static async Task<string> ReportJsonAsync(AssistantWebApplication app, NhAssistantWithoutApprovalReportQuery query)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var report = await scope.ServiceProvider.GetRequiredService<INhAssistantWithoutApprovalReport>().GetAsync(query);
        Assert.True(report.Success);
        return JsonSerializer.Serialize(report.Data!, NhAssistantAgentRunJsonSerializerContext.Default.NhAssistantWithoutApprovalReportDto);
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }
}
