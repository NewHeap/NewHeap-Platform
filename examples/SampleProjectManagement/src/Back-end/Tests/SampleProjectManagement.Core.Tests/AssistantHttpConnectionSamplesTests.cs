using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NewHeap.Platform.AI.Chat;
using NewHeap.Platform.AI.Chat.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.AspNet.Http;
using SampleProjectManagement.Api.Composition;
using SampleProjectManagement.Api.Services;
using SampleProjectManagement.Core.Services;
using SampleProjectManagement.DAL.Entities;
using Xunit;

namespace SampleProjectManagement.Core.Tests;

/// <summary>
/// SPM-414 and SPM-415: the governed HTTP tool on named connections (AO-8). An administrator sets up the supplier's
/// connection over the administration's endpoints with a secret that is never returned, and tests it. The delivery
/// check's rule script reads the supplier's order through <c>http.get</c> with the connection's credential; asking
/// the supplier for a new date through <c>http.send</c> becomes a proposal for the project's approvers, which a dry
/// run records without sending and a live run leaves waiting (SPM-414). A host outside the configuration's list, an
/// address in a private network the code does not name, a redirect to another host, a full address in a path, a
/// too-large answer and an HTML page are refused with their codes, and nothing refused reaches a server; the private
/// host the code names is let through (SPM-415, AO-17). The supplier is a stub API on loopback, never the internet. Where the code allows it, the administrator gives the supplier's connection a
/// send tool of its own, <c>http.send.supplier</c>, whose requests the project's approver decides with "Decide all"
/// (SPM-414, AO-15). The hosts of the suppliers the application works with also come from its own data, read per call
/// (SPM-414, AO-24).
/// </summary>
public sealed class AssistantHttpConnectionSamplesTests(AssistantHttpConnectionSampleHost host) : IClassFixture<AssistantHttpConnectionSampleHost>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private const string AgentId = SampleHttpConnectionsComposition.AgentId;
    private const string Send = NhAssistantHttpConnections.SendToolId;
    private const string OwnTool = NhAssistantHttpConnections.SendToolPrefix + SampleHttpConnectionsComposition.ConnectionId;
    private const string Secret = "sample-supplier-token-for-tests-only";

    [Fact]
    public async Task SPM_414_a_rule_script_reads_a_supplier_api_through_a_connection_and_its_send_becomes_a_proposal()
    {
        await using var supplier = await SupplierApi.StartAsync();
        var project = await host.CreateProjectAsync("DELIVERY", host.OwnerId, ProjectStatus.Active);
        await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
        using var admin = host.CreateClient(host.OwnerId.ToString(), admin: true);

        // The administrator sets up the connection; the secret goes in once and never comes back.
        using (var created = await admin.PostAsJsonAsync("/api/assistant/admin/http-connections", Connection(SampleHttpConnectionsComposition.ConnectionId, supplier.BaseUrl), Json))
        {
            var body = await created.Content.ReadAsStringAsync();
            Assert.True(created.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict, body);
            Assert.DoesNotContain(Secret, body, StringComparison.Ordinal);
        }
        await ReplaceAddressAsync(admin, SampleHttpConnectionsComposition.ConnectionId, supplier.BaseUrl);
        var tested = await (await admin.PostAsync($"/api/assistant/admin/http-connections/{SampleHttpConnectionsComposition.ConnectionId}/test", null))
            .Content.ReadFromJsonAsync<NhAssistantHttpConnectionTestResultDto>(Json);
        Assert.Equal((true, (int?)200), (tested!.Ok, tested.Status));
        Assert.Equal(("GET", "/api", "Bearer " + Secret), supplier.Requests.Single());

        // The script, with the send opted in as its one write, dry-run on the project: the supplier is read for real,
        // the send is recorded as the proposal it would make, and nothing is sent.
        await using var scope = host.Services.CreateAsyncScope();
        var ruleScripts = scope.ServiceProvider.GetRequiredService<INhAssistantRuleScripts>();
        var catalog = (await ruleScripts.GetCatalogAsync(AgentId, null)).Data!;
        Assert.Contains(catalog.Tools, tool => tool.ToolId == NhAssistantHttpConnections.GetToolId && !tool.Write && tool.Callable);
        Assert.Contains(catalog.Tools, tool => tool.ToolId == Send && tool.Write && tool.InCeiling);
        var version = await SaveAsync(ruleScripts, SampleHttpConnectionsComposition.DeliveryCheckScript, "spm-414-author");
        var dryRun = await ruleScripts.DryRunAsync(
            AgentId,
            null,
            version,
            new NhAssistantRuleScriptDryRunRequest([new NhAssistantRuleScriptSubjectDto(ProjectSubjects.Type, ProjectSubjects.IdOf(project))]),
            new NhAssistantRuleScriptAuthor("spm-414-author"));
        Assert.True(dryRun.Success, string.Join(",", dryRun.GetResultItems().Select(item => item.Name)));
        var onProject = Assert.Single(dryRun.Data!.Subjects);
        Assert.Equal("completed", onProject.Status);
        var write = Assert.Single(onProject.Writes);
        Assert.Equal((Send, NhAssistantRuleScriptWouldOutcomes.Propose), (write.ToolId, write.Outcome));
        Assert.Contains("date-requests", JsonSerializer.Serialize(write), StringComparison.Ordinal);
        Assert.Equal(2, supplier.Requests.Count);
        var read = supplier.Requests.Last();
        Assert.Equal(("GET", $"/api/orders/{ProjectSubjects.IdOf(project)}?fields=status%2Cexpected", "Bearer " + Secret), (read.Method, read.PathAndQuery, read.Authorization));

        // Live, a run reads the supplier again and the send waits for the project's approvers.
        var live = await ruleScripts.SetLiveAsync(AgentId, null, version, new NhAssistantRuleScriptChangeRequest((await ruleScripts.GetAsync(AgentId, null))!.Revision, "The dry run asked for approval."), new NhAssistantRuleScriptAuthor("spm-414-reviewer"));
        Assert.True(live.Success, string.Join(",", live.GetResultItems().Select(item => item.Name)));
        var run = await RunAsync(project);
        Assert.Equal((NhAssistantRunStatuses.Completed, NhAssistantRunKinds.Rule, 1), (run.Status, run.Kind, run.ProposalCount));
        var proposal = Assert.Single(await ProposalsAsync(run), item => item.ToolId == Send);
        Assert.Equal(3, supplier.Requests.Count);
        Assert.DoesNotContain(supplier.Requests, request => request.Method == "POST");
        Assert.DoesNotContain(Secret, JsonSerializer.Serialize(proposal), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SPM_415_the_outbound_rules_refuse_a_host_outside_the_list_a_private_address_a_redirect_and_a_full_address()
    {
        await using var supplier = await SupplierApi.StartAsync();
        var project = await host.CreateProjectAsync("REFUSALS", host.OwnerId, ProjectStatus.Active);
        using var admin = host.CreateClient(host.OwnerId.ToString(), admin: true);

        // Private networks are blocked for HTTP connections by their own switch, on by default, while the MCP servers'
        // switch stays off; only the stock system the code names is reached in a private network (AO-17).
        var settings = (await admin.GetFromJsonAsync<NhAssistantHttpConnectionSettingsDto>("/api/assistant/admin/http-connections/settings", Json))!;
        Assert.True(settings.PrivateNetworksBlocked);
        Assert.Equal([SampleHttpConnectionsComposition.StockHost], settings.AllowedPrivateHosts);

        // A host the configuration does not list is refused when the connection is saved.
        using (var outside = await admin.PostAsJsonAsync("/api/assistant/admin/http-connections", Connection("elsewhere", "https://elsewhere.example.org/api"), Json))
        {
            Assert.Equal(HttpStatusCode.BadRequest, outside.StatusCode);
            Assert.Equal(NhAssistantHttpCodes.HostBlocked, (await outside.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("code").GetString());
        }

        // A listed address in a private network is saved, but never contacted while private networks are blocked and
        // the code does not name it: the address is checked when the connection is made, before a socket opens.
        using (var created = await admin.PostAsJsonAsync("/api/assistant/admin/http-connections", Connection("warehouse", "https://10.20.30.40/api"), Json))
        {
            Assert.True(created.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict);
        }
        var privateTest = await (await admin.PostAsync("/api/assistant/admin/http-connections/warehouse/test", null))
            .Content.ReadFromJsonAsync<NhAssistantHttpConnectionTestResultDto>(Json);
        Assert.Equal((false, NhAssistantHttpCodes.PrivateNetworkBlocked), (privateTest!.Ok, privateTest.Code));

        // The stock system the code names passes the host rules: the test tries to connect, and the sample's test
        // network has no server there, so it fails as unreachable, never as refused by the rules.
        using (var created = await admin.PostAsJsonAsync("/api/assistant/admin/http-connections", Connection("stock", $"https://{SampleHttpConnectionsComposition.StockHost}/api"), Json))
        {
            Assert.True(created.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict);
        }
        var namedTest = await (await admin.PostAsync("/api/assistant/admin/http-connections/stock/test", null))
            .Content.ReadFromJsonAsync<NhAssistantHttpConnectionTestResultDto>(Json);
        Assert.DoesNotContain(namedTest!.Code, new[] { NhAssistantHttpCodes.PrivateNetworkBlocked, NhAssistantHttpCodes.HostBlocked });

        using (var created = await admin.PostAsJsonAsync("/api/assistant/admin/http-connections", Connection("supplier-probe", supplier.BaseUrl), Json))
        {
            Assert.True(created.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict);
        }
        await ReplaceAddressAsync(admin, "supplier-probe", supplier.BaseUrl);

        // A probe the administrator dry-runs: every refusal reaches the script as a code, and the dry run records it.
        const string probe = """
            const codes = [];
            for (const request of [
              { connection: "supplier-probe", path: "https://elsewhere.example.org/api/orders" },
              { connection: "supplier-probe", path: "/orders/../../internal" },
              { connection: "supplier-probe", path: "/redirect" },
              { connection: "supplier-probe", path: "/large" },
              { connection: "supplier-probe", path: "/page" },
              { connection: "warehouse", path: "/orders" }
            ]) {
              const answer = await tools.http_get_v1(request);
              codes.push(answer.success ? "read" : answer.code);
            }
            done(codes.join(" "));
            """;
        await using var scope = host.Services.CreateAsyncScope();
        var ruleScripts = scope.ServiceProvider.GetRequiredService<INhAssistantRuleScripts>();
        var version = await SaveAsync(ruleScripts, probe, "spm-415-author");
        var dryRun = await ruleScripts.DryRunAsync(
            AgentId,
            null,
            version,
            new NhAssistantRuleScriptDryRunRequest([new NhAssistantRuleScriptSubjectDto(ProjectSubjects.Type, ProjectSubjects.IdOf(project))]),
            new NhAssistantRuleScriptAuthor("spm-415-author"));
        Assert.True(dryRun.Success, string.Join(",", dryRun.GetResultItems().Select(item => item.Name)));
        var onProject = Assert.Single(dryRun.Data!.Subjects);
        Assert.Equal(
            string.Join(" ", NhAssistantHttpCodes.PathInvalid, NhAssistantHttpCodes.PathInvalid, NhAssistantHttpCodes.RedirectRefused, NhAssistantHttpCodes.ResponseTooLarge, NhAssistantHttpCodes.ContentTypeRefused, NhAssistantHttpCodes.PrivateNetworkBlocked),
            onProject.End!.Text);

        // The refused paths never left the host; the redirect was not followed to the other host.
        Assert.Equal(["/api/redirect", "/api/large", "/api/page"], supplier.Requests.Select(request => request.PathAndQuery));
    }

    [Fact]
    public async Task SPM_414_the_supplier_connection_gets_a_send_tool_of_its_own_whose_requests_are_decided_together()
    {
        await using var supplier = await SupplierApi.StartAsync();
        var project = await host.CreateProjectAsync("OWN-TOOL", host.OwnerId, ProjectStatus.Active);
        await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
        using var admin = host.CreateClient(host.OwnerId.ToString(), admin: true);

        // The code lets an administrator give a connection a send tool of its own and let its requests be decided together.
        var settings = (await admin.GetFromJsonAsync<NhAssistantHttpConnectionSettingsDto>("/api/assistant/admin/http-connections/settings", Json))!;
        Assert.Equal((true, true), (settings.SendToolPerConnectionAllowed, settings.SendToolWithoutIndividualDecisionAllowed));
        using (var created = await admin.PostAsJsonAsync("/api/assistant/admin/http-connections", Connection(SampleHttpConnectionsComposition.ConnectionId, supplier.BaseUrl), Json))
        {
            Assert.True(created.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict);
        }
        using var own = await admin.PutAsJsonAsync(
            $"/api/assistant/admin/http-connections/{SampleHttpConnectionsComposition.ConnectionId}",
            OwnSendTool(SampleHttpConnectionsComposition.ConnectionId, supplier.BaseUrl),
            Json);
        var connection = (await own.Content.ReadFromJsonAsync<NhAssistantHttpConnectionDto>(Json))!;
        Assert.Equal((OwnTool, true, false), (connection.OwnSendToolId, connection.OwnSendTool, connection.OwnSendToolRequiresIndividualDecision));

        // The ceiling allows the send tools of single connections by their prefix, so the version opts in to the
        // supplier's own tool, which takes the request without the connection.
        await using var scope = host.Services.CreateAsyncScope();
        var ruleScripts = scope.ServiceProvider.GetRequiredService<INhAssistantRuleScripts>();
        var catalog = (await ruleScripts.GetCatalogAsync(AgentId, null)).Data!;
        Assert.Contains(catalog.Tools, tool => tool.ToolId == OwnTool && tool.Name == "http_send_supplier_v1" && tool.Write && tool.InCeiling);
        var version = await SaveAsync(ruleScripts, SampleHttpConnectionsComposition.DeliveryCheckOwnToolScript, "spm-414-author", OwnTool);
        var live = await ruleScripts.SetLiveAsync(AgentId, null, version, new NhAssistantRuleScriptChangeRequest((await ruleScripts.GetAsync(AgentId, null))!.Revision, "The supplier's own tool."), new NhAssistantRuleScriptAuthor("spm-414-reviewer"));
        Assert.True(live.Success, string.Join(",", live.GetResultItems().Select(item => item.Name)));

        // A run asks the supplier with its own tool, which still needs approval: nothing is sent yet.
        var run = await RunAsync(project);
        Assert.Equal((NhAssistantRunStatuses.Completed, 1), (run.Status, run.ProposalCount));
        Assert.Single(await ProposalsAsync(run), item => item.ToolId == OwnTool);
        Assert.DoesNotContain(supplier.Requests, request => request.Method == "POST");

        // The project's approver decides it with "Decide all": a kind of action of its own, decided together.
        using var approver = host.CreateClient(host.ColleagueId.ToString());
        using var overviewResponse = await approver.PostAsJsonAsync(
            "/api/assistant/approvals/bulk-decisions/overview",
            new NhAssistantBulkDecisionOverviewRequest(null, AgentId, null, run.Id, null, null, null),
            Json);
        var overview = (await overviewResponse.Content.ReadFromJsonAsync<NhAssistantBulkDecisionOverviewDto>(Json))!;
        Assert.Equal((1, 0), (overview.Count, overview.Individual.Count));
        Assert.Equal(OwnTool, Assert.Single(overview.Kinds).ToolId);
        var decided = (await (await approver.PostAsJsonAsync(
            "/api/assistant/approvals/bulk-decisions",
            new NhAssistantBulkDecisionSetRequest(overview.Token, "approve", "Routine date request."),
            Json)).Content.ReadFromJsonAsync<NhAssistantBulkDecisionResultDto>(Json))!;
        Assert.Equal((1, 0, 0), (decided.Succeeded, decided.Refused, decided.Stale));

        // Only after that approval the request reaches the supplier, with the connection's credential.
        var posted = await WaitForPostAsync(supplier);
        Assert.Equal(($"/api/orders/{ProjectSubjects.IdOf(project)}/date-requests", "Bearer " + Secret), (posted.PathAndQuery, posted.Authorization));
    }

    [Fact]
    public async Task SPM_414_the_supplier_directory_allows_a_suppliers_host_per_call()
    {
        await using var supplier = await SupplierApi.StartAsync();
        using var admin = host.CreateClient(host.OwnerId.ToString(), admin: true);
        var directory = host.Services.GetRequiredService<SampleSupplierDirectory>();
        var settings = (await admin.GetFromJsonAsync<NhAssistantHttpConnectionSettingsDto>("/api/assistant/admin/http-connections/settings", Json))!;
        Assert.True(settings.HostSource);

        // The supplier's API by its name: no configured list of this host names localhost.
        var byName = supplier.BaseUrl.Replace("127.0.0.1", "localhost", StringComparison.Ordinal);
        using (var refused = await admin.PostAsJsonAsync("/api/assistant/admin/http-connections", Connection("supplier-by-name", byName), Json))
        {
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Equal(NhAssistantHttpCodes.HostBlocked, (await refused.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("code").GetString());
        }

        // AO-24: the application records the supplier in its own data, and the host source allows its host at once.
        directory.Add("sample-supplier", "localhost");
        try
        {
            using (var created = await admin.PostAsJsonAsync("/api/assistant/admin/http-connections", Connection("supplier-by-name", byName), Json))
            {
                Assert.True(created.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict, await created.Content.ReadAsStringAsync());
            }
            await ReplaceAddressAsync(admin, "supplier-by-name", byName);
            var tested = await (await admin.PostAsync("/api/assistant/admin/http-connections/supplier-by-name/test", null))
                .Content.ReadFromJsonAsync<NhAssistantHttpConnectionTestResultDto>(Json);
            Assert.Equal((true, (int?)200), (tested!.Ok, tested.Status));

            // Removed from the data, the host is refused at the next call, before anything is sent.
            directory.Remove("sample-supplier");
            var removed = await (await admin.PostAsync("/api/assistant/admin/http-connections/supplier-by-name/test", null))
                .Content.ReadFromJsonAsync<NhAssistantHttpConnectionTestResultDto>(Json);
            Assert.Equal((false, NhAssistantHttpCodes.HostBlocked), (removed!.Ok, removed.Code));
            Assert.Single(supplier.Requests);
        }
        finally
        {
            directory.Remove("sample-supplier");
        }
    }

    private static object Connection(string id, string url)
    {
        return new
        {
            id,
            displayName = "Supplier orders",
            url,
            authMode = "bearer",
            secret = Secret,
            isEnabled = true
        };
    }

    /// <summary>
    /// The supplier's connection with a send tool of its own whose requests are decided together (AO-15).
    /// </summary>
    private static object OwnSendTool(string id, string url)
    {
        return new
        {
            id,
            displayName = "Supplier orders",
            url,
            authMode = "bearer",
            secret = Secret,
            isEnabled = true,
            ownSendTool = true,
            ownSendToolRequiresIndividualDecision = false
        };
    }

    /// <summary>Waits until the supplier received a POST, which only an approved request sends.</summary>
    private static async Task<(string Method, string PathAndQuery, string Authorization)> WaitForPostAsync(SupplierApi supplier)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(90);
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (supplier.Requests.FirstOrDefault(request => request.Method == "POST") is { Method: not null } posted)
            {
                return posted;
            }

            await Task.Delay(AssistantAgentRunSampleHost.PollInterval);
        }

        throw new TimeoutException("The approved request did not reach the supplier within 90 s.");
    }

    /// <summary>
    /// Points a connection an earlier test of the class may have made at this test's stub, with the secret again.
    /// </summary>
    private static async Task ReplaceAddressAsync(HttpClient admin, string id, string url)
    {
        using var updated = await admin.PutAsJsonAsync($"/api/assistant/admin/http-connections/{id}", Connection(id, url), Json);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
    }

    private static async Task<int> SaveAsync(INhAssistantRuleScripts ruleScripts, string script, string author, string write = Send)
    {
        var current = (await ruleScripts.GetAsync(AgentId, null))!;
        var saved = await ruleScripts.SaveAsync(
            AgentId,
            null,
            new NhAssistantRuleScriptSaveRequest(script, [write], current.Revision, "Ask the supplier about delayed orders."),
            new NhAssistantRuleScriptAuthor(author));
        Assert.True(saved.Success, string.Join(",", saved.GetResultItems().Select(item => item.Name)));
        return saved.Data!.Version;
    }

    /// <summary>Starts the delivery check on the project and waits until the run ended.</summary>
    private async Task<NhAssistantRunDto> RunAsync(Guid project)
    {
        NhAssistantTriggerReceipt started;
        await using (var scope = host.Services.CreateAsyncScope())
        {
            started = await scope.ServiceProvider.GetRequiredService<INhAssistantAgentTriggers>().StartAsync(
                AgentId,
                ProjectSubjects.For(project),
                host.OwnerId.ToString("D"),
                $"Check the supplier's order of project {project:D}.");
        }
        Assert.NotEqual(NhAssistantTriggerOutcomes.Rejected, started.Outcome);
        using var approver = host.CreateClient(host.ColleagueId.ToString());
        var deadline = DateTimeOffset.UtcNow.AddSeconds(90);
        while (DateTimeOffset.UtcNow < deadline)
        {
            var run = (await approver.GetFromJsonAsync<NhAssistantRunListDto>($"/api/assistant/threads/{started.ConversationId}/runs", Json))?.Items
                .FirstOrDefault(item => item.Id == started.RunId && NhAssistantRunStatuses.IsTerminal(item.Status));
            if (run is not null)
            {
                return run;
            }

            await Task.Delay(AssistantAgentRunSampleHost.PollInterval);
        }

        throw new TimeoutException("The delivery check's run did not end within 90 s.");
    }

    private async Task<NhAssistantProposalDto[]> ProposalsAsync(NhAssistantRunDto run)
    {
        using var approver = host.CreateClient(host.ColleagueId.ToString());
        return (await approver.GetFromJsonAsync<NhAssistantProposalDto[]>($"/api/assistant/threads/{run.ConversationId}/proposals", Json))!;
    }

    /// <summary>
    /// The supplier's API on loopback: an order that is delayed, a redirect to another host, an answer larger than
    /// the host reads, an HTML page and the date requests, recording every request it receives.
    /// </summary>
    private sealed class SupplierApi : IAsyncDisposable
    {
        private readonly WebApplication _app;

        private SupplierApi(WebApplication app, string origin)
        {
            _app = app;
            BaseUrl = origin + "/api";
        }

        public string BaseUrl { get; }

        public ConcurrentQueue<(string Method, string PathAndQuery, string Authorization)> Requests { get; } = new();

        public static async Task<SupplierApi> StartAsync()
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            var app = builder.Build();
            SupplierApi? api = null;
            app.Use(async (context, next) =>
            {
                api!.Requests.Enqueue((context.Request.Method, context.Request.Path.Value + context.Request.QueryString.Value, context.Request.Headers.Authorization.ToString()));
                await next(context);
            });
            app.MapGet("/api", () => Results.Text("Supplier orders", "text/plain"));
            app.MapGet("/api/orders/{id}", (string id) => Results.Json(new { id, status = "delayed", expected = "2027-01-15" }));
            app.MapPost("/api/orders/{id}/date-requests", () => Results.Json(new { accepted = true }, statusCode: StatusCodes.Status202Accepted));
            app.MapGet("/api/redirect", () => Results.Redirect("https://elsewhere.example.org/api/orders"));
            app.MapGet("/api/large", () => Results.Text(new string('x', 2_048), "text/plain"));
            app.MapGet("/api/page", () => Results.Text("<html><body>Orders</body></html>", "text/html"));
            await app.StartAsync();
            var origin = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First().TrimEnd('/');
            api = new SupplierApi(app, origin);
            return api;
        }

        public async ValueTask DisposeAsync()
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
    }
}

/// <summary>
/// SPM-414 and SPM-415: the agent-runs host with the delivery check of Program.cs. Its configuration allows the
/// loopback address of the tests' supplier, one address in a private network the code does not name and the stock
/// system's address the code names. It configures no switch of private networks: HTTP connections block them by
/// default (AO-17), while the MCP servers' switch stays off. A short connect timeout bounds the attempt to reach the
/// stock system, which has no server in the test network.
/// </summary>
public class AssistantHttpConnectionSampleHost(SamplePostgreSqlServer postgreSql) : AssistantAgentRunSampleHost(postgreSql)
{
    protected override void ConfigureSettings(IDictionary<string, string?> settings)
    {
        base.ConfigureSettings(settings);
        settings["NewHeap:AI:Assistant:HttpConnections:AllowedHosts:0"] = "127.0.0.1";
        settings["NewHeap:AI:Assistant:HttpConnections:AllowedHosts:1"] = "10.20.30.40";
        settings["NewHeap:AI:Assistant:HttpConnections:AllowedHosts:2"] = SampleHttpConnectionsComposition.StockHost;
        settings["NewHeap:AI:Assistant:HttpConnections:MaxResponseBytes"] = "1024";
        settings["NewHeap:AI:Assistant:Mcp:BlockPrivateNetworks"] = "false";
        settings["NewHeap:AI:Assistant:Mcp:ConnectTimeout"] = "00:00:03";
    }

    protected override void ConfigureAssistant(IServiceCollection services)
    {
        base.ConfigureAssistant(services);
        services.AddSampleHttpConnections();
    }
}
