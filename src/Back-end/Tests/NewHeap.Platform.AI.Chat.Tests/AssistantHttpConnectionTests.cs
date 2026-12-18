using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NewHeap.Platform.AI.Chat.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.AspNet.Http;
using NewHeap.Platform.AI.Chat.AspNet.Mcp;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Runtime;
using NewHeap.Platform.AI.Chat.Tests.Infrastructure;
using NewHeap.Platform.AI.Test;
using NewHeap.Platform.Common.Models;
using Xunit;

namespace NewHeap.Platform.AI.Chat.Tests;

/// <summary>
/// AO-8: the governed HTTP tool on named connections. Administrators keep connections in the MCP server table as
/// their own kind, with protected secrets that are never returned and a content-free audit, on both relational
/// providers; <c>http.get</c> reads a local stub API with the connection's credential, <c>http.send</c> is a
/// proposal that sends only after a person's approval and records without sending in a shadow run, and the
/// outbound rules refuse a host outside the list, a private address, a redirect, a full address, a too-large
/// answer and a refused content type while sending nothing. Without <c>AddHttpConnections</c> nothing appears.
/// AO-15: where the code allows it, an administrator gives a connection a send tool of its own,
/// <c>http.send.{id}</c>, whose contract names the connection's address and mode, and may let its proposals be
/// decided together.
/// </summary>
public sealed class AssistantHttpConnectionTests(AssistantDatabaseFixture database) : IClassFixture<AssistantDatabaseFixture>
{
    private const string Admin = "admin-1";
    private const string AgentId = "http-reader";
    private const string ConnectionId = "orders";
    private const string Secret = "SECRET-ORDERS-TOKEN-4711";
    private const string GetFunction = NhAssistantHttpConnections.GetExportName;
    private const string SendFunction = NhAssistantHttpConnections.SendExportName;
    private const string OwnSendToolId = "http.send.orders";
    private const string OwnSendFunction = "http_send_orders_v1";

    /// <summary>The code's ceiling of AO-15: send tools per connection, which may drop the individual decision.</summary>
    private static readonly Action<NhAssistantHttpConnectionsBuilder> OwnSendTools =
        http => http.AllowSendToolPerConnection(send => send.AllowWithoutIndividualDecision());

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task Administrators_create_change_test_and_remove_a_connection_whose_secret_is_never_returned(AssistantTestProvider provider)
    {
        await using var api = await HttpApiTestServer.StartAsync();
        await using var host = await CreateHostAsync(provider, new NhAiScriptedChatClient());

        var created = await HttpAsync(host, http => http.CreateAsync(Connection(api) with { Secret = Secret }, Admin));

        Assert.True(created.Success, string.Join(", ", created.AllErrorMessages));
        Assert.Equal((ConnectionId, true, NhAssistantMcpAuthModes.Bearer), (created.Data!.Id, created.Data.HasSecret, created.Data.AuthMode));
        Assert.DoesNotContain(Secret, JsonSerializer.Serialize(created.Data), StringComparison.Ordinal);
        var stored = await FindRowAsync(host, ConnectionId);
        Assert.Equal(NhAssistantMcpServerKinds.Http, stored.Kind);
        Assert.DoesNotContain(Secret, stored.ProtectedSecret!, StringComparison.Ordinal);

        // Null keeps the stored secret; the test request carries it.
        var updated = await HttpAsync(host, http => http.UpdateAsync(Connection(api) with { DisplayName = "Order desk", Secret = null }, Admin));
        Assert.True(updated.Success, string.Join(", ", updated.AllErrorMessages));
        Assert.Equal(("Order desk", true), (updated.Data!.DisplayName, updated.Data.HasSecret));
        var tested = await HttpAsync(host, http => http.TestAsync(ConnectionId, Admin));
        Assert.Equal((true, (string?)null, (int?)200), (tested.Data!.Ok, tested.Data.Code, tested.Data.Status));
        var request = Assert.Single(api.Requests);
        Assert.Equal(("GET", "/api", "Bearer " + Secret), (request.Method, request.PathAndQuery, request.Authorization));
        var listed = Assert.Single(await HttpAsync(host, http => http.ListAsync()));
        Assert.Equal(("Order desk", (string?)null), (listed.DisplayName, listed.LastTestCode));
        Assert.NotNull(listed.LastTestAt);

        // The connection shares the table and the namespace of MCP servers, never their administration.
        Assert.Empty(await McpAsync(host, mcp => mcp.ListAsync()));
        Assert.Equal(NhAssistantAdminErrorCodes.McpServerNotFound, Code(await McpAsync(host, mcp => mcp.DeleteAsync(ConnectionId, Admin))));
        Assert.Equal(NhAssistantAdminErrorCodes.McpServerNotFound, Code(await McpAsync(host, mcp => mcp.TestAsync(ConnectionId, Admin))));
        Assert.Equal(NhAssistantAdminErrorCodes.McpServerNotFound, Code(await McpAsync(host, mcp => mcp.AssignAsync(ConnectionId, AssistantTestData.Agent().Id, Admin))));
        Assert.Equal(NhAssistantAdminErrorCodes.McpServerExists, Code(await McpAsync(host, mcp => mcp.CreateAsync(
            new NhAssistantMcpServerRequest(ConnectionId, "Orders", api.Origin + "/mcp", NhAssistantMcpAuthModes.None, null, null, null, true),
            Admin))));
        Assert.Empty(await host.Services.GetRequiredService<NhAssistantAdminStore>().FindExistingMcpServerIdsAsync([ConnectionId], CancellationToken.None));
        Assert.Equal(NhAssistantHttpCodes.ConnectionExists, Code(await HttpAsync(host, http => http.CreateAsync(Connection(api) with { Secret = Secret }, Admin))));

        var deleted = await HttpAsync(host, http => http.DeleteAsync(ConnectionId, Admin));
        Assert.True(deleted.Success);
        Assert.Empty(await HttpAsync(host, http => http.ListAsync()));
        Assert.Equal(NhAssistantHttpCodes.ConnectionNotFound, Code(await HttpAsync(host, http => http.DeleteAsync(ConnectionId, Admin))));
        Assert.Equal(NhAssistantHttpCodes.ConnectionNotFound, Code(await HttpAsync(host, http => http.TestAsync(ConnectionId, Admin))));

        var events = host.Business.Events.ToArray();
        foreach (var kind in new[]
                 {
                     NhAssistantAuditEventKind.AdminHttpConnectionCreated,
                     NhAssistantAuditEventKind.AdminHttpConnectionUpdated,
                     NhAssistantAuditEventKind.AdminHttpConnectionTested,
                     NhAssistantAuditEventKind.AdminHttpConnectionDeleted
                 })
        {
            var evt = Assert.Single(events, item => item.Kind == kind);
            Assert.Equal((ConnectionId, Admin), (evt.ObjectId, evt.ActorId));
        }
        Assert.Equal("ok", Assert.Single(events, evt => evt.Kind == NhAssistantAuditEventKind.AdminHttpConnectionTested).ResultCode);
        var captured = string.Join("\n", host.Logs.Messages.Concat(events.Select(evt => JsonSerializer.Serialize(evt))));
        Assert.DoesNotContain(Secret, captured, StringComparison.Ordinal);
        Assert.DoesNotContain(api.BaseUrl, string.Join("\n", events.Select(evt => JsonSerializer.Serialize(evt))), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_connection_takes_only_the_modes_and_hosts_the_setup_allows()
    {
        await using var api = await HttpApiTestServer.StartAsync();
        await using var host = await CreateHostAsync(AssistantTestProvider.PostgreSql, new NhAiScriptedChatClient(), allowedHost: "api.example.org");

        var forwarded = await HttpAsync(host, http => http.CreateAsync(Connection(api) with { AuthMode = NhAssistantMcpAuthModes.ForwardUserToken }, Admin));
        var oauth = await HttpAsync(host, http => http.CreateAsync(Connection(api) with { AuthMode = NhAssistantMcpAuthModes.OAuthClientCredentials }, Admin));
        var unknown = await HttpAsync(host, http => http.CreateAsync(Connection(api) with { AuthMode = "telepathy" }, Admin));
        var query = await HttpAsync(host, http => http.CreateAsync(Connection(api) with { Url = "https://api.example.org/v1?key=1", Secret = Secret }, Admin));
        var noSecret = await HttpAsync(host, http => http.CreateAsync(Connection(api) with { Url = "https://api.example.org/v1" }, Admin));
        var outside = await HttpAsync(host, http => http.CreateAsync(Connection(api) with { Secret = Secret }, Admin));
        var metadata = await HttpAsync(host, http => http.CreateAsync(Connection(api) with { Url = "http://169.254.169.254/latest", Secret = Secret }, Admin));
        var allowed = await HttpAsync(host, http => http.CreateAsync(Connection(api) with { Url = "https://api.example.org/v1", Secret = Secret }, Admin));

        Assert.Equal(["authMode:not-allowed"], Fields(forwarded));
        Assert.Equal(["authMode:not-allowed"], Fields(oauth));
        Assert.Equal(["authMode:invalid"], Fields(unknown));
        Assert.Equal(["url:invalid"], Fields(query));
        Assert.Equal(["secret:required"], Fields(noSecret));
        // localhost is not on the connections' own list, whatever the MCP servers may use.
        Assert.Equal(NhAssistantHttpCodes.HostBlocked, Code(outside));
        Assert.Equal(NhAssistantHttpCodes.HostBlocked, Code(metadata));
        Assert.True(allowed.Success, string.Join(", ", allowed.AllErrorMessages));
        Assert.Empty(api.Requests);

        var settings = await HttpAsync(host, http => Task.FromResult(http.GetSettings()));
        Assert.Equal(NhAssistantHttpConnections.DefaultAuthModes, settings.AuthModes);
        Assert.Equal(["api.example.org"], settings.AllowedHosts);
        Assert.True(settings.SendEnabled);

        // A setup that offers a person's credential or OAuth is refused in code.
        Assert.Throws<ArgumentException>(() => CreateBuilder().AllowAuthModes(NhAssistantMcpAuthModes.ForwardUserToken));
        Assert.Throws<ArgumentException>(() => CreateBuilder().AllowAuthModes(NhAssistantMcpAuthModes.OAuth));
    }

    [Fact]
    public async Task Without_an_allowed_host_no_connection_can_be_saved()
    {
        await using var api = await HttpApiTestServer.StartAsync();
        await using var host = await CreateHostAsync(AssistantTestProvider.PostgreSql, new NhAiScriptedChatClient(), allowedHost: null);

        var refused = await HttpAsync(host, http => http.CreateAsync(Connection(api) with { Secret = Secret }, Admin));

        Assert.Equal(NhAssistantHttpCodes.HostBlocked, Code(refused));
    }

    [Fact]
    public async Task Http_get_reads_json_and_csv_of_a_local_api_with_the_connections_credential()
    {
        await using var api = await HttpApiTestServer.StartAsync();
        var model = new NhAiScriptedChatClient()
            .RespondWithFunctionCall(GetFunction, new { input = new { connection = ConnectionId, path = "/orders", query = new { status = "open", limit = 5, all = true } } }, "call-1")
            .RespondWithFunctionCall(GetFunction, new { input = new { connection = ConnectionId, path = "report.csv" } }, "call-2")
            .RespondWithText("Two open orders.");
        await using var host = await CreateHostAsync(AssistantTestProvider.PostgreSql, model);
        Assert.True((await HttpAsync(host, http => http.CreateAsync(Connection(api) with { Secret = Secret }, Admin))).Success);
        var conversation = await host.CreateConversationAsync(agentId: AgentId);

        await host.SendAsync(conversation.Id, "Which orders are open?");

        Assert.Contains(model.Requests[0].Options!.Tools!, tool => tool.Name == GetFunction);
        var orders = ResultOf(model, "call-1");
        Assert.True(orders.GetProperty("success").GetBoolean(), orders.ToString());
        var data = orders.GetProperty("data");
        Assert.Equal((ConnectionId, "GET", "/orders", true, 200), (data.GetProperty("connection").GetString(), data.GetProperty("method").GetString(), data.GetProperty("path").GetString(), data.GetProperty("sent").GetBoolean(), data.GetProperty("status").GetInt32()));
        Assert.True(data.GetProperty("untrusted").GetBoolean());
        Assert.Equal("application/json", data.GetProperty("contentType").GetString());
        Assert.Equal(2, data.GetProperty("json").GetProperty("orders").GetArrayLength());
        var csv = ResultOf(model, "call-2").GetProperty("data");
        Assert.Equal(("text/csv", "id,customer\no-1,Northwind\n"), (csv.GetProperty("contentType").GetString(), csv.GetProperty("text").GetString()));

        Assert.Equal(
            [("GET", "/api/orders?status=open&limit=5&all=true", "Bearer " + Secret), ("GET", "/api/report.csv", "Bearer " + Secret)],
            api.Requests.Select(item => (item.Method, item.PathAndQuery, item.Authorization)));
        // The secret is in no argument, result, audit record or log.
        var captured = string.Join("\n", host.Logs.Messages
            .Concat(host.Audit.Records.Select(record => JsonSerializer.Serialize(record)))
            .Concat(host.Business.Events.Select(evt => JsonSerializer.Serialize(evt)))
            .Concat(model.Requests.SelectMany(item => item.Messages).Select(message => JsonSerializer.Serialize(message))));
        Assert.DoesNotContain(Secret, captured, StringComparison.Ordinal);
        Assert.All(
            host.Audit.Records.Where(record => record.ToolId == NhAssistantHttpConnections.GetToolId),
            record => Assert.Null(record.ResultCode));
    }

    [Fact]
    public async Task The_outbound_rules_refuse_with_a_code_and_send_nothing_they_refuse()
    {
        await using var api = await HttpApiTestServer.StartAsync();
        var calls = new (string CallId, object Input)[]
        {
            ("full-address", new { connection = ConnectionId, path = "https://elsewhere.example.org/api/orders" }),
            ("network-path", new { connection = ConnectionId, path = "//elsewhere.example.org/api/orders" }),
            ("dot-segments", new { connection = ConnectionId, path = "/orders/../../admin/secrets" }),
            ("encoded-dots", new { connection = ConnectionId, path = "%2e%2e/admin/secrets" }),
            ("own-query", new { connection = ConnectionId, path = "/orders?status=open" }),
            ("url-argument", new { connection = ConnectionId, path = "/orders", url = "https://elsewhere.example.org" }),
            ("query-object", new { connection = ConnectionId, path = "/orders", query = new { nested = new { a = 1 } } }),
            ("redirect", new { connection = ConnectionId, path = "/redirect" }),
            ("too-large", new { connection = ConnectionId, path = "/large" }),
            ("html", new { connection = ConnectionId, path = "/page" }),
            ("missing", new { connection = ConnectionId, path = "/orders/missing" }),
            ("unknown-connection", new { connection = "billing", path = "/orders" }),
            ("other-host", new { connection = "loopback-ip", path = "/orders" }),
            ("disabled", new { connection = "switched-off", path = "/orders" })
        };
        var model = new NhAiScriptedChatClient();
        foreach (var (callId, input) in calls)
        {
            // One call per turn, so the turn's limit of tool calls never cuts the list short.
            model.RespondWithFunctionCall(GetFunction, new { input }, callId).RespondWithText("That could not be read.");
        }
        await using var host = await CreateHostAsync(AssistantTestProvider.PostgreSql, model, maxResponseBytes: 1_024);
        Assert.True((await HttpAsync(host, http => http.CreateAsync(Connection(api) with { Secret = Secret }, Admin))).Success);
        Assert.True((await HttpAsync(host, http => http.CreateAsync(Connection(api) with { Id = "switched-off", Secret = Secret, IsEnabled = false }, Admin))).Success);
        // A row saved before the hosts were narrowed: 127.0.0.1 is not on the list, so nothing is sent to it.
        await AddRowAsync(host, "loopback-ip", api.BaseUrl.Replace("localhost", "127.0.0.1", StringComparison.Ordinal));
        var conversation = await host.CreateConversationAsync(agentId: AgentId);

        foreach (var (callId, _) in calls)
        {
            await host.SendAsync(conversation.Id, "Read the orders: " + callId);
        }

        var codes = calls.ToDictionary(call => call.CallId, call => ResultOf(model, call.CallId).GetProperty("code").GetString());
        Assert.Equal(NhAssistantHttpCodes.PathInvalid, codes["full-address"]);
        Assert.Equal(NhAssistantHttpCodes.PathInvalid, codes["network-path"]);
        Assert.Equal(NhAssistantHttpCodes.PathInvalid, codes["dot-segments"]);
        Assert.Equal(NhAssistantHttpCodes.PathInvalid, codes["encoded-dots"]);
        Assert.Equal(NhAssistantHttpCodes.PathInvalid, codes["own-query"]);
        Assert.Equal(NhAiToolFailureCodes.InputInvalid, codes["url-argument"]);
        Assert.Equal(NhAssistantHttpCodes.QueryInvalid, codes["query-object"]);
        Assert.Equal(NhAssistantHttpCodes.RedirectRefused, codes["redirect"]);
        Assert.Equal(NhAssistantHttpCodes.ResponseTooLarge, codes["too-large"]);
        Assert.Equal(NhAssistantHttpCodes.ContentTypeRefused, codes["html"]);
        Assert.Equal(NhAssistantHttpCodes.ErrorStatus, codes["missing"]);
        Assert.Equal(NhAssistantHttpCodes.ConnectionNotFound, codes["unknown-connection"]);
        Assert.Equal(NhAssistantHttpCodes.HostBlocked, codes["other-host"]);
        Assert.Equal(NhAssistantHttpCodes.ConnectionDisabled, codes["disabled"]);
        // A refused status keeps what the server said as data.
        var missing = ResultOf(model, "missing").GetProperty("data");
        Assert.Equal((404, "not found"), (missing.GetProperty("status").GetInt32(), missing.GetProperty("json").GetProperty("error").GetString()));

        // Only the requests the rules let through reached the API; the redirect was not followed.
        Assert.Equal(
            ["/api/redirect", "/api/large", "/api/page", "/api/orders/missing"],
            api.Requests.Select(item => item.PathAndQuery));
        // Every refusal is audited with the code the model read.
        Assert.Contains(host.Audit.Records, record => record.ToolId == NhAssistantHttpConnections.GetToolId && record.ResultCode == NhAssistantHttpCodes.PathInvalid);
    }

    [Fact]
    public async Task A_private_address_is_refused_by_default_whatever_the_MCP_switch_says()
    {
        var model = new NhAiScriptedChatClient()
            .RespondWithFunctionCall(GetFunction, new { input = new { connection = "internal", path = "/orders" } }, "call-1")
            .RespondWithText("It cannot be reached.");
        // AO-17: nothing configures the connections' own switch, and the MCP servers' switch is off.
        await using var host = await CreateHostAsync(
            AssistantTestProvider.PostgreSql,
            model,
            allowedHost: "10.20.30.40",
            mcpBlockPrivateNetworks: false,
            http: setup => setup.AllowPrivateHosts("billing.internal", "stock.internal"),
            connections: options => options.AllowedPrivateHosts.Add("stock.internal"));
        Assert.True((await HttpAsync(host, http => http.CreateAsync(
            new NhAssistantHttpConnectionRequest("internal", "Internal", "https://10.20.30.40/api", NhAssistantMcpAuthModes.Bearer, null, Secret, true),
            Admin))).Success);
        var conversation = await host.CreateConversationAsync(agentId: AgentId);

        await host.SendAsync(conversation.Id, "Read the internal orders.");

        // The address is on the list, but it is in a private network the code does not name: the socket is never opened.
        Assert.Equal(NhAssistantHttpCodes.PrivateNetworkBlocked, ResultOf(model, "call-1").GetProperty("code").GetString());
        var tested = await HttpAsync(host, http => http.TestAsync("internal", Admin));
        Assert.Equal((false, NhAssistantHttpCodes.PrivateNetworkBlocked), (tested.Data!.Ok, tested.Data.Code));
        Assert.Equal(
            NhAssistantHttpCodes.PrivateNetworkBlocked,
            Assert.Single(host.Business.Events, evt => evt.Kind == NhAssistantAuditEventKind.AdminHttpConnectionTested).ResultCode);
        Assert.Contains(host.Audit.Records, record => record.ToolId == NhAssistantHttpConnections.GetToolId && record.ResultCode == NhAssistantHttpCodes.PrivateNetworkBlocked);

        // The administration reads the switch and the private hosts in effect: the code's, as configuration shortened them.
        var settings = await HttpAsync(host, http => Task.FromResult(http.GetSettings()));
        Assert.True(settings.PrivateNetworksBlocked);
        Assert.Equal(["stock.internal"], settings.AllowedPrivateHosts);
        Assert.Equal(StatusCodes.Status400BadRequest, NhAssistantHttpStatuses.Of(NhAssistantHttpCodes.PrivateNetworkBlocked));
    }

    [Fact]
    public async Task A_public_name_whose_DNS_answer_is_private_is_refused_when_the_connection_is_made()
    {
        var model = new NhAiScriptedChatClient()
            .RespondWithFunctionCall(GetFunction, new { input = new { connection = "orders-public", path = "/orders" } }, "call-1")
            .RespondWithText("It cannot be reached.");
        await using var host = await CreateHostAsync(
            AssistantTestProvider.PostgreSql,
            model,
            allowedHost: "orders.example.org",
            resolves: new Dictionary<string, string[]> { ["orders.example.org"] = ["10.1.2.3"] });

        // Saving reads no DNS: the name is on the list and is no address.
        var saved = await HttpAsync(host, http => http.CreateAsync(
            new NhAssistantHttpConnectionRequest("orders-public", "Orders", "https://orders.example.org/api", NhAssistantMcpAuthModes.Bearer, null, Secret, true),
            Admin));
        Assert.True(saved.Success, string.Join(", ", saved.AllErrorMessages));
        var conversation = await host.CreateConversationAsync(agentId: AgentId);

        await host.SendAsync(conversation.Id, "Read the orders.");

        // The answer of the lookup when the connection is made points inward, so the request is refused there.
        Assert.Equal(NhAssistantHttpCodes.PrivateNetworkBlocked, ResultOf(model, "call-1").GetProperty("code").GetString());
        var tested = await HttpAsync(host, http => http.TestAsync("orders-public", Admin));
        Assert.Equal((false, NhAssistantHttpCodes.PrivateNetworkBlocked, (int?)null), (tested.Data!.Ok, tested.Data.Code, tested.Data.Status));
    }

    [Fact]
    public async Task Only_hosts_the_code_names_are_reached_in_a_private_network_and_metadata_never()
    {
        var registration = CreateBuilder().AllowPrivateHosts("billing.internal", "Stock.Internal.", "metadata.internal").Build();
        var resolves = new Dictionary<string, string[]>
        {
            ["billing.internal"] = ["10.0.0.5"],
            ["stock.internal"] = ["192.168.1.5"],
            ["other.internal"] = ["172.16.0.5"],
            ["mixed.example.org"] = ["203.0.113.7", "fd00::9"],
            ["metadata.internal"] = ["169.254.169.254"]
        };
        var (guard, monitor) = Guard(resolves, mcpBlockPrivateNetworks: false);

        // On by default: only the hosts the code names are reached in a private network; one private answer refuses a host.
        var blocked = new NhAssistantHttpConnectionOptions();
        Assert.Equal(["10.0.0.5"], await AddressesAsync(guard, registration, "billing.internal", blocked));
        Assert.Equal(["192.168.1.5"], await AddressesAsync(guard, registration, "STOCK.internal.", blocked));
        Assert.Equal(NhAssistantHttpCodes.PrivateNetworkBlocked, await RefusedAsync(guard, registration, "other.internal", blocked));
        Assert.Equal(NhAssistantHttpCodes.PrivateNetworkBlocked, await RefusedAsync(guard, registration, "mixed.example.org", blocked));

        // Configuration only shortens the code's list: a host it names that the code does not is not added.
        var shortened = new NhAssistantHttpConnectionOptions { AllowedPrivateHosts = ["BILLING.internal", "other.internal"] };
        Assert.Equal(["billing.internal"], registration.PrivateHostsInEffect(shortened));
        Assert.Equal(["10.0.0.5"], await AddressesAsync(guard, registration, "billing.internal", shortened));
        Assert.Equal(NhAssistantHttpCodes.PrivateNetworkBlocked, await RefusedAsync(guard, registration, "stock.internal", shortened));
        Assert.Equal(NhAssistantHttpCodes.PrivateNetworkBlocked, await RefusedAsync(guard, registration, "other.internal", shortened));

        // The switch off lets every private host through; link-local and cloud metadata addresses stay refused under
        // every setting, also for a host the code names.
        var open = new NhAssistantHttpConnectionOptions { BlockPrivateNetworks = false };
        Assert.Equal(["172.16.0.5"], await AddressesAsync(guard, registration, "other.internal", open));
        Assert.Equal(NhAssistantAdminErrorCodes.McpHostBlocked, await RefusedAsync(guard, registration, "metadata.internal", open));
        Assert.Equal(NhAssistantAdminErrorCodes.McpHostBlocked, await RefusedAsync(guard, registration, "metadata.internal", blocked));

        // The switches are independent: the MCP servers' switch off leaves HTTP connections blocked, and the HTTP
        // connections' switch off leaves MCP servers blocked.
        Assert.False(monitor.CurrentValue.Mcp.BlockPrivateNetworks);
        Assert.Equal(["172.16.0.5"], (await guard.ResolveAllowedAsync("other.internal", Uri.UriSchemeHttps, CancellationToken.None)).Select(address => address.ToString()));
        var (mcpBlocking, _) = Guard(resolves, mcpBlockPrivateNetworks: true);
        Assert.Empty(await mcpBlocking.ResolveAllowedAsync("other.internal", Uri.UriSchemeHttps, CancellationToken.None));
        Assert.Equal(["172.16.0.5"], await AddressesAsync(mcpBlocking, registration, "other.internal", open));
    }

    [Theory]
    [InlineData("billing.internal", "billing.internal")]
    [InlineData("Billing.Internal.", "billing.internal")]
    [InlineData("10.20.30.40", "10.20.30.40")]
    [InlineData("[FD00::1]", "fd00::1")]
    [InlineData("bücher.example", "xn--bcher-kva.example")]
    [InlineData("*.internal", null)]
    [InlineData("https://billing.internal", null)]
    [InlineData("billing.internal:8443", null)]
    [InlineData("billing.internal/api", null)]
    [InlineData(" ", null)]
    public void A_private_host_is_named_exactly(string host, string? normalized)
    {
        Assert.Equal(normalized, NhAssistantHttpHostNames.Normalize(host));
        if (normalized is null)
        {
            Assert.Throws<ArgumentException>(() => CreateBuilder().AllowPrivateHosts(host));
        }
        else
        {
            Assert.Equal([normalized], CreateBuilder().AllowPrivateHosts(host, host).Build().PrivateHosts);
        }
    }

    [Fact]
    public async Task Http_send_is_a_proposal_that_sends_only_after_a_persons_approval()
    {
        await using var api = await HttpApiTestServer.StartAsync();
        var model = new NhAiScriptedChatClient()
            .RespondWithFunctionCall(SendFunction, new { input = new { connection = ConnectionId, method = "POST", path = "/orders", body = new { customer = "Fabrikam", lines = 3 } } }, "call-1")
            .RespondWithText("I proposed the order.")
            .RespondWithText("The order was created.");
        await using var host = await CreateHostAsync(AssistantTestProvider.PostgreSql, model);
        Assert.True((await HttpAsync(host, http => http.CreateAsync(Connection(api) with { Secret = Secret }, Admin))).Success);
        var conversation = await host.CreateConversationAsync(agentId: AgentId);

        var proposed = await host.SendAsync(conversation.Id, "Create an order for Fabrikam.");

        var approval = proposed.Single<NhAssistantApprovalRequiredEvent>().Approval;
        Assert.Equal(NhAssistantHttpConnections.SendToolId, approval.ToolId);
        Assert.Empty(api.Requests);

        await host.DecideAsync(conversation.Id, approval, approve: true);

        var sent = Assert.Single(api.Requests);
        Assert.Equal(("POST", "/api/orders", "Bearer " + Secret), (sent.Method, sent.PathAndQuery, sent.Authorization));
        Assert.Equal("Fabrikam", JsonDocument.Parse(sent.Body).RootElement.GetProperty("customer").GetString());

        // The tool is an external side effect with approval that a person decides on its own and that never runs
        // without approval.
        var descriptor = Descriptor(host, NhAssistantHttpConnections.SendToolId);
        Assert.Equal(
            (NhAiToolEffect.ExternalSideEffect, NhAiApprovalRequirement.Required, NhAiIdempotencySupport.Required, true, false, true),
            (descriptor.Effect, descriptor.Approval, descriptor.Idempotency, descriptor.RequireIndividualDecision, NhAiWithoutApproval.IsAllowedBy(descriptor), descriptor.AllowAgentGrant));
        Assert.Equal(NhAiToolEffect.ReadOnly, Descriptor(host, NhAssistantHttpConnections.GetToolId).Effect);
    }

    [Fact]
    public async Task In_a_shadow_run_http_send_records_the_request_without_sending_it()
    {
        await using var api = await HttpApiTestServer.StartAsync();
        await using var host = await CreateHostAsync(AssistantTestProvider.PostgreSql, new NhAiScriptedChatClient());
        Assert.True((await HttpAsync(host, http => http.CreateAsync(Connection(api) with { Secret = Secret }, Admin))).Success);
        var input = JsonSerializer.SerializeToElement(new { connection = ConnectionId, method = "PUT", path = "/orders/o-1", body = new { status = "shipped" } });

        await using var scope = host.Services.CreateAsyncScope();
        var shadowTurn = new NhAssistantTurnScope
        {
            ConversationId = Guid.NewGuid(),
            TurnId = Guid.NewGuid(),
            Agent = AssistantTestData.Agent(AgentId),
            OwnerActorId = AssistantTestHost.UserId,
            AccountableOwnerId = AssistantTestHost.UserId,
            ModelProfileName = "project-chat",
            PromptVersion = "1",
            PromptHash = AssistantTestData.Instructions.Manifest.ContentHash,
            Deadline = DateTimeOffset.UtcNow.AddMinutes(2),
            Limits = new NhAssistantLimits(),
            ShadowRun = true
        };
        using (NhAssistantExecutionScope.EnterTurn(shadowTurn))
        {
            var recorded = await scope.ServiceProvider.GetRequiredService<NhAssistantHttpToolHandler>()
                .SendAsync(input, new NhAiInvocationContext(AssistantTestHost.UserId, "test", new Dictionary<string, string>()), CancellationToken.None);

            Assert.True(recorded.Success, string.Join(", ", recorded.AllErrorMessages));
            Assert.Equal(
                (ConnectionId, "PUT", "/orders/o-1", false, (int?)null, 20),
                (recorded.Data!.Connection, recorded.Data.Method, recorded.Data.Path, recorded.Data.Sent, recorded.Data.Status, recorded.Data.RequestBytes));
        }

        Assert.Empty(api.Requests);
    }

    [Fact]
    public async Task A_person_without_the_tools_policy_cannot_use_them()
    {
        await using var api = await HttpApiTestServer.StartAsync();
        var model = new NhAiScriptedChatClient()
            .RespondWithFunctionCall(GetFunction, new { input = new { connection = ConnectionId, path = "/orders" } }, "call-1")
            .RespondWithText("I may not read the orders.");
        await using var host = await CreateHostAsync(AssistantTestProvider.PostgreSql, model, policy: "app.project.manage");
        Assert.True((await HttpAsync(host, http => http.CreateAsync(Connection(api) with { Secret = Secret }, Admin))).Success);
        var conversation = await host.CreateConversationAsync(agentId: AgentId);

        await host.SendAsync(conversation.Id, "Which orders are open?");

        var refused = ResultOf(model, "call-1");
        Assert.False(refused.GetProperty("success").GetBoolean());
        Assert.Equal(NhAiToolFailureCodes.AuthorizationDenied, refused.GetProperty("code").GetString());
        Assert.Empty(api.Requests);
    }

    [Fact]
    public async Task Without_AddHttpConnections_no_tool_service_or_endpoint_appears()
    {
        await using var host = await AssistantTestHost.CreateAsync(database, AssistantTestProvider.PostgreSql, new NhAiScriptedChatClient());

        Assert.DoesNotContain(
            host.Services.GetServices<INhAiToolCatalog>().SelectMany(catalog => NhAiToolCatalogViews.Of(catalog).Descriptors),
            descriptor => descriptor.Id.StartsWith("http.", StringComparison.Ordinal));
        await using var scope = host.Services.CreateAsyncScope();
        Assert.Null(scope.ServiceProvider.GetService<INhAssistantHttpConnections>());

        await using var app = await AssistantWebApplication.StartAsync(database, new NhAiScriptedChatClient());
        using var admin = app.CreateClient(admin: true);
        using var settings = await admin.GetAsync("/api/assistant/admin/http-connections/settings");
        Assert.Equal(HttpStatusCode.NotFound, settings.StatusCode);
    }

    [Fact]
    public async Task The_endpoints_need_the_admin_policy_and_never_return_the_secret()
    {
        await using var api = await HttpApiTestServer.StartAsync();
        await using var app = await AssistantWebApplication.StartAsync(
            database,
            new NhAiScriptedChatClient(),
            configure: services => services.PostConfigure<NhAssistantOptions>(options => options.HttpConnections.AllowedHosts.Add("localhost")),
            assistantBuilder: assistant => assistant.AddHttpConnections());
        using var user = app.CreateClient();
        using var admin = app.CreateClient(admin: true);
        var body = new
        {
            id = ConnectionId,
            displayName = "Orders",
            url = api.BaseUrl,
            authMode = NhAssistantMcpAuthModes.ApiKeyHeader,
            headerName = "X-Orders-Key",
            secret = Secret,
            isEnabled = true
        };

        using (var forbidden = await user.GetAsync("/api/assistant/admin/http-connections"))
        {
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        }
        using (var forbidden = await user.PostAsJsonAsync("/api/assistant/admin/http-connections", body))
        {
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        }
        using (var created = await admin.PostAsJsonAsync("/api/assistant/admin/http-connections", body))
        {
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            var text = await created.Content.ReadAsStringAsync();
            Assert.DoesNotContain(Secret, text, StringComparison.Ordinal);
            Assert.True(JsonDocument.Parse(text).RootElement.GetProperty("hasSecret").GetBoolean());
        }
        using (var taken = await admin.PostAsJsonAsync("/api/assistant/admin/http-connections", body))
        {
            Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
            Assert.Equal(NhAssistantHttpCodes.ConnectionExists, JsonDocument.Parse(await taken.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString());
        }
        using (var forbidden = await user.PostAsync("/api/assistant/admin/http-connections/orders/test", null))
        {
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        }
        using (var tested = await admin.PostAsync("/api/assistant/admin/http-connections/orders/test", null))
        {
            Assert.Equal(HttpStatusCode.OK, tested.StatusCode);
            Assert.True(JsonDocument.Parse(await tested.Content.ReadAsStringAsync()).RootElement.GetProperty("ok").GetBoolean());
        }
        Assert.Equal(("GET", "/api"), (api.Requests.Single().Method, api.Requests.Single().PathAndQuery));
        using (var listed = await admin.GetAsync("/api/assistant/admin/http-connections"))
        {
            var text = await listed.Content.ReadAsStringAsync();
            Assert.DoesNotContain(Secret, text, StringComparison.Ordinal);
            Assert.Equal(ConnectionId, JsonDocument.Parse(text).RootElement[0].GetProperty("id").GetString());
        }
        using (var forbidden = await user.DeleteAsync("/api/assistant/admin/http-connections/orders"))
        {
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        }
        using (var deleted = await admin.DeleteAsync("/api/assistant/admin/http-connections/orders"))
        {
            Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        }
        using (var gone = await admin.DeleteAsync("/api/assistant/admin/http-connections/orders"))
        {
            Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
        }
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task An_administrator_gives_a_connection_a_send_tool_of_its_own_whose_contract_names_its_address_and_mode(AssistantTestProvider provider)
    {
        await using var api = await HttpApiTestServer.StartAsync();
        await using var host = await CreateHostAsync(provider, new NhAiScriptedChatClient(), http: OwnSendTools);

        var settings = await HttpAsync(host, http => Task.FromResult(http.GetSettings()));
        Assert.Equal((true, true), (settings.SendToolPerConnectionAllowed, settings.SendToolWithoutIndividualDecisionAllowed));

        // Without the setting a connection has only the generic tools.
        var plain = await HttpAsync(host, http => http.CreateAsync(Connection(api) with { Secret = Secret }, Admin));
        Assert.True(plain.Success, string.Join(", ", plain.AllErrorMessages));
        Assert.Equal((false, true, (string?)null), (plain.Data!.OwnSendTool, plain.Data.OwnSendToolRequiresIndividualDecision, plain.Data.OwnSendToolId));
        Assert.Null(await SendToolAsync(host, OwnSendToolId));

        // Switched on, http.send.orders takes the input of http.send without the connection and is decided on its own.
        var on = await HttpAsync(host, http => http.UpdateAsync(Connection(api) with { OwnSendTool = true }, Admin));
        Assert.Equal((true, true, (string?)OwnSendToolId), (on.Data!.OwnSendTool, on.Data.OwnSendToolRequiresIndividualDecision, on.Data.OwnSendToolId));
        var tool = (await SendToolAsync(host, OwnSendToolId))!;
        Assert.Equal(
            (OwnSendFunction, NhAiToolEffect.ExternalSideEffect, NhAiApprovalRequirement.Required, NhAiIdempotencySupport.Required, true, false, true),
            (tool.ExportName, tool.Effect, tool.Approval, tool.Idempotency, tool.RequireIndividualDecision, NhAiWithoutApproval.IsAllowedBy(tool), tool.AllowAgentGrant));
        Assert.Equal(["method", "path", "query", "body"], InputProperties(tool));
        Assert.Equal(["connection", "method", "path", "query", "body"], InputProperties(Descriptor(host, NhAssistantHttpConnections.SendToolId)));
        Assert.Equal((OwnSendToolId, OwnSendFunction), (NhAssistantHttpConnections.SendToolIdOf(ConnectionId), NhAssistantHttpConnections.SendExportNameOf(ConnectionId)));
        Assert.Contains(OwnSendToolId, await IndividualAsync(host));

        // A new display name keeps the contract; a new address or mode is another contract.
        await HttpAsync(host, http => http.UpdateAsync(Connection(api) with { DisplayName = "Order desk" }, Admin));
        var renamed = (await SendToolAsync(host, OwnSendToolId))!;
        Assert.Equal(tool.ContractHash, renamed.ContractHash);
        Assert.Contains("Order desk", renamed.Description, StringComparison.Ordinal);
        await HttpAsync(host, http => http.UpdateAsync(Connection(api) with { Url = api.BaseUrl + "/v2" }, Admin));
        var moved = (await SendToolAsync(host, OwnSendToolId))!;
        Assert.NotEqual(tool.ContractHash, moved.ContractHash);
        await HttpAsync(host, http => http.UpdateAsync(Connection(api) with { Url = api.BaseUrl + "/v2", AuthMode = NhAssistantMcpAuthModes.Basic, UserName = "orders", Secret = Secret }, Admin));
        var basic = (await SendToolAsync(host, OwnSendToolId))!;
        Assert.NotEqual(moved.ContractHash, basic.ContractHash);

        // Without the individual decision its proposals may be decided together; the contract stays.
        var together = await HttpAsync(host, http => http.UpdateAsync(
            Connection(api) with { Url = api.BaseUrl + "/v2", AuthMode = NhAssistantMcpAuthModes.Basic, UserName = "orders", OwnSendToolRequiresIndividualDecision = false },
            Admin));
        Assert.True(together.Success, string.Join(", ", together.AllErrorMessages));
        var decidedTogether = (await SendToolAsync(host, OwnSendToolId))!;
        Assert.Equal((false, basic.ContractHash), (decidedTogether.RequireIndividualDecision, decidedTogether.ContractHash));
        Assert.DoesNotContain(OwnSendToolId, await IndividualAsync(host));
        Assert.Contains(NhAssistantHttpConnections.SendToolId, await IndividualAsync(host));

        // Both settings are stored, and a change that leaves them out keeps them.
        await HttpAsync(host, http => http.UpdateAsync(Connection(api) with { Url = api.BaseUrl + "/v2", AuthMode = NhAssistantMcpAuthModes.Basic, UserName = "orders", DisplayName = "Orders" }, Admin));
        var row = await FindRowAsync(host, ConnectionId);
        Assert.Equal((true, true), (row.OwnSendTool, row.OwnSendToolWithoutIndividualDecision));
        var listed = Assert.Single(await HttpAsync(host, http => http.ListAsync()));
        Assert.Equal((true, false, (string?)OwnSendToolId), (listed.OwnSendTool, listed.OwnSendToolRequiresIndividualDecision, listed.OwnSendToolId));

        // Switched off, the tool is gone; a decision reads a proposal of it as one of http.send, decided on its own.
        await HttpAsync(host, http => http.UpdateAsync(Connection(api) with { Url = api.BaseUrl + "/v2", AuthMode = NhAssistantMcpAuthModes.Basic, UserName = "orders", OwnSendTool = false }, Admin));
        Assert.Null(await SendToolAsync(host, OwnSendToolId));
        await using var scope = host.Services.CreateAsyncScope();
        var gone = scope.ServiceProvider.GetRequiredService<NhAssistantApproverCheck>().FindDescriptor(OwnSendToolId)!;
        Assert.Equal((NhAssistantHttpConnections.SendToolId, true), (gone.Id, gone.RequireIndividualDecision));
        Assert.Empty(api.Requests);
    }

    [Fact]
    public async Task Without_the_codes_ceiling_no_connection_gets_a_send_tool_of_its_own_or_drops_its_individual_decision()
    {
        await using var api = await HttpApiTestServer.StartAsync();
        await using (var host = await CreateHostAsync(AssistantTestProvider.PostgreSql, new NhAiScriptedChatClient()))
        {
            var ownTool = await HttpAsync(host, http => http.CreateAsync(Connection(api) with { Secret = Secret, OwnSendTool = true }, Admin));
            var together = await HttpAsync(host, http => http.CreateAsync(Connection(api) with { Secret = Secret, OwnSendToolRequiresIndividualDecision = false }, Admin));

            Assert.Equal(["ownSendTool:not-allowed"], Fields(ownTool));
            Assert.Equal(["ownSendToolRequiresIndividualDecision:not-allowed"], Fields(together));
            var settings = await HttpAsync(host, http => Task.FromResult(http.GetSettings()));
            Assert.Equal((false, false), (settings.SendToolPerConnectionAllowed, settings.SendToolWithoutIndividualDecisionAllowed));
            Assert.Empty(host.Services.GetServices<INhAiToolCatalog>().OfType<NhAssistantHttpSendToolCatalog>());
        }

        // A ceiling of send tools that keeps the individual decision refuses dropping it, and reads a dropped one stored
        // before the ceiling was lowered as kept.
        await using (var host = await CreateHostAsync(AssistantTestProvider.PostgreSql, new NhAiScriptedChatClient(), http: http => http.AllowSendToolPerConnection()))
        {
            var together = await HttpAsync(host, http => http.CreateAsync(Connection(api) with { Secret = Secret, OwnSendTool = true, OwnSendToolRequiresIndividualDecision = false }, Admin));
            Assert.Equal(["ownSendToolRequiresIndividualDecision:not-allowed"], Fields(together));

            await AddRowAsync(host, ConnectionId, api.BaseUrl, ownSendTool: true, withoutIndividualDecision: true);
            var tool = (await SendToolAsync(host, OwnSendToolId, reload: true))!;
            Assert.True(tool.RequireIndividualDecision);
        }

        // A read-only setup sends nothing, so it can have no send tool per connection.
        Assert.Throws<InvalidOperationException>(() =>
            new NhAssistantBuilder(new ServiceCollection(), new NhAssistantRegistrationState()).AddHttpConnections(http => http.ReadOnly().AllowSendToolPerConnection()));
        Assert.Throws<ArgumentException>(() => NhAssistantHttpConnections.SendToolIdOf("Not A Name"));
        Assert.Equal(ConnectionId, NhAssistantHttpConnections.ConnectionOfSendTool(OwnSendToolId));
        Assert.Null(NhAssistantHttpConnections.ConnectionOfSendTool(NhAssistantHttpConnections.SendToolId));
    }

    [Fact]
    public async Task A_connections_own_send_tool_sends_there_after_approval_and_nothing_once_its_address_changed()
    {
        await using var api = await HttpApiTestServer.StartAsync();
        var model = new NhAiScriptedChatClient()
            .RespondWithFunctionCall(OwnSendFunction, new { input = new { method = "POST", path = "/orders", body = new { customer = "Fabrikam" } } }, "call-1")
            .RespondWithText("The order was created.")
            .RespondWithFunctionCall(OwnSendFunction, new { input = new { method = "PATCH", path = "/orders/o-1", body = new { status = "shipped" } } }, "call-2")
            .RespondWithText("The change was not sent.");
        await using var host = await CreateHostAsync(AssistantTestProvider.PostgreSql, model, http: OwnSendTools);
        Assert.True((await HttpAsync(host, http => http.CreateAsync(Connection(api) with { Secret = Secret, OwnSendTool = true }, Admin))).Success);
        var conversation = await host.CreateConversationAsync(agentId: AgentId);

        var proposed = await host.SendAsync(conversation.Id, "Create an order for Fabrikam.");

        Assert.Contains(model.Requests[0].Options!.Tools!, item => item.Name == OwnSendFunction);
        var approval = proposed.Single<NhAssistantApprovalRequiredEvent>().Approval;
        Assert.Equal(OwnSendToolId, approval.ToolId);
        Assert.Empty(api.Requests);
        await host.DecideAsync(conversation.Id, approval, approve: true);
        var sent = Assert.Single(api.Requests);
        Assert.Equal(("POST", "/api/orders", "Bearer " + Secret), (sent.Method, sent.PathAndQuery, sent.Authorization));

        // An administrator moves the connection while the next proposal waits: its contract is gone, nothing is sent.
        var waiting = (await host.SendAsync(conversation.Id, "Mark o-1 shipped.")).Single<NhAssistantApprovalRequiredEvent>().Approval;
        Assert.True((await HttpAsync(host, http => http.UpdateAsync(Connection(api) with { Url = api.BaseUrl + "/v2" }, Admin))).Success);
        await host.DecideAsync(conversation.Id, waiting, approve: true);
        Assert.Single(api.Requests);

        // A call that names a connection, or that comes after its address changed, fails before anything is sent.
        var catalog = host.Services.GetServices<INhAiChangingToolCatalog>().OfType<NhAssistantHttpSendToolCatalog>().Single();
        var binding = catalog.BindingOf(OwnSendToolId)!;
        await using var scope = host.Services.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<NhAssistantHttpToolHandler>();
        var context = new NhAiInvocationContext(AssistantTestHost.UserId, "test", new Dictionary<string, string>());
        var named = await handler.SendToAsync(binding, JsonSerializer.SerializeToElement(new { connection = "elsewhere", method = "POST", path = "/orders" }), context, CancellationToken.None);
        Assert.Equal(NhAiToolFailureCodes.InputInvalid, Code(named));
        Assert.True((await HttpAsync(host, http => http.UpdateAsync(Connection(api), Admin))).Success);
        var stale = await handler.SendToAsync(binding, JsonSerializer.SerializeToElement(new { method = "POST", path = "/orders" }), context, CancellationToken.None);
        Assert.Equal(NhAssistantHttpCodes.SendToolUnavailable, Code(stale));
        Assert.Single(api.Requests);
    }

    [Fact]
    public async Task The_proposals_of_a_connections_own_send_tool_are_decided_together_only_once_the_administrator_drops_its_individual_decision()
    {
        await using var api = await HttpApiTestServer.StartAsync();
        await using var app = await AssistantInboxOverviewTests.StartInboxAsync(database, AssistantTestProvider.PostgreSql, services =>
        {
            services.PostConfigure<NhAssistantOptions>(options =>
            {
                options.HttpConnections.AllowedHosts.Add("localhost");
                // Approved proposals wait for agent work, which these seeded proposals have no execution for.
                options.AgentWork = false;
            });
            services.AddNewHeapAssistant(assistant => assistant.AddHttpConnections(OwnSendTools));
        });
        using var admin = app.CreateClient(admin: true);
        var body = new { id = ConnectionId, displayName = "Orders", url = api.BaseUrl, authMode = NhAssistantMcpAuthModes.Bearer, secret = Secret, isEnabled = true, ownSendTool = true };
        using (var created = await admin.PostAsJsonAsync("/api/assistant/admin/http-connections", body))
        {
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            Assert.Equal(OwnSendToolId, JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("ownSendToolId").GetString());
        }
        var expiresAt = DateTimeOffset.UtcNow.AddHours(1);
        var run = Guid.NewGuid();
        await AssistantInboxOverviewTests.ProposeAsync(app, AssistantInboxOverviewTests.ProjectRef("n1"), run, expiresAt, toolId: OwnSendToolId);
        await AssistantInboxOverviewTests.ProposeAsync(app, AssistantInboxOverviewTests.ProjectRef("n2"), run, expiresAt, toolId: NhAssistantHttpConnections.SendToolId);
        await AssistantInboxOverviewTests.ProposeAsync(app, AssistantInboxOverviewTests.TaskRef("n1-a"), run, expiresAt, toolId: "projects.add-task");
        using var approver = app.CreateClient(AssistantInboxOverviewTests.Approver);

        // Decided on its own by default, as the generic http.send always is.
        var individual = await OverviewAsync(approver);
        Assert.Equal(1, individual.GetProperty("count").GetInt32());
        Assert.Equal(
            [(NhAssistantHttpConnections.SendToolId, 1), (OwnSendToolId, 1)],
            ExcludedTools(individual));

        // The administrator lets the connection's proposals be decided together; the generic http.send stays out.
        using (var changed = await admin.PutAsJsonAsync($"/api/assistant/admin/http-connections/{ConnectionId}", new { id = ConnectionId, displayName = "Orders", url = api.BaseUrl, authMode = NhAssistantMcpAuthModes.Bearer, isEnabled = true, ownSendToolRequiresIndividualDecision = false }))
        {
            Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        }
        var together = await OverviewAsync(approver);
        Assert.Equal(2, together.GetProperty("count").GetInt32());
        Assert.Contains(together.GetProperty("tools").EnumerateArray(), tool => tool.GetProperty("toolId").GetString() == OwnSendToolId);
        Assert.Equal([(NhAssistantHttpConnections.SendToolId, 1)], ExcludedTools(together));
        var decided = await approver.PostAsJsonAsync(
            "/api/assistant/approvals/bulk-decisions",
            new { token = together.GetProperty("token").GetString(), decision = "approve" });
        Assert.Equal(2, JsonDocument.Parse(await decided.Content.ReadAsStringAsync()).RootElement.GetProperty("succeeded").GetInt32());
        Assert.Empty(api.Requests);
    }

    [Fact]
    public async Task The_tools_read_their_bounds_when_a_reloaded_configuration_changes_them()
    {
        await using var host = await CreateHostAsync(AssistantTestProvider.PostgreSql, new NhAiScriptedChatClient(), http: OwnSendTools);
        await AddRowAsync(host, ConnectionId, "http://localhost:9/api", ownSendTool: true);
        var catalog = host.Services.GetServices<INhAiChangingToolCatalog>().OfType<NhAssistantHttpSendToolCatalog>().Single();
        var tools = host.Services.GetServices<INhAiToolCatalog>().OfType<NhAssistantHttpToolCatalog>().Single();
        var get = Descriptor(host, NhAssistantHttpConnections.GetToolId);
        var send = Descriptor(host, NhAssistantHttpConnections.SendToolId);
        var own = (await SendToolAsync(host, OwnSendToolId, reload: true))!;
        var attestation = tools.AttestationHash;

        // Today's bounds: 30 seconds, 256 KiB answers and 64 KiB bodies, with the invoker's room on top.
        Assert.Equal((TimeSpan.FromSeconds(40), (256 * 1024 * 2) + 4_096), (get.Timeout, get.MaxResultBytes));
        Assert.Equal((TimeSpan.FromSeconds(40), (64 * 1024) + 16_384), (send.Timeout, send.MaxInputBytes));
        Assert.Equal((TimeSpan.FromSeconds(40), (256 * 1024 * 2) + 4_096, (64 * 1024) + 16_384), (own.Timeout, own.MaxResultBytes, own.MaxInputBytes));

        // AO-26: an installation lowers the bounds and reloads its configuration while the host runs.
        var configuration = (IConfigurationRoot)host.Services.GetRequiredService<IConfiguration>();
        configuration["NewHeap:AI:Assistant:HttpConnections:RequestTimeout"] = "00:00:05";
        configuration["NewHeap:AI:Assistant:HttpConnections:MaxResponseBytes"] = "2048";
        configuration["NewHeap:AI:Assistant:HttpConnections:MaxRequestBytes"] = "4096";
        configuration.Reload();

        // The next listing and the functions of the next turn read them; the contracts stay as they were.
        var changedGet = Descriptor(host, NhAssistantHttpConnections.GetToolId);
        var changedSend = Descriptor(host, NhAssistantHttpConnections.SendToolId);
        Assert.Equal((TimeSpan.FromSeconds(15), 8_192, 16_384), (changedGet.Timeout, changedGet.MaxResultBytes, changedGet.MaxInputBytes));
        Assert.Equal((TimeSpan.FromSeconds(15), 8_192, 20_480), (changedSend.Timeout, changedSend.MaxResultBytes, changedSend.MaxInputBytes));
        Assert.Equal((get.ContractHash, send.ContractHash, attestation), (changedGet.ContractHash, changedSend.ContractHash, tools.AttestationHash));
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var function = tools.CreateFunctions(scope.ServiceProvider).OfType<INhAiGovernedAIFunction>().Single(item => item.Descriptor.Id == NhAssistantHttpConnections.SendToolId);
            Assert.Equal((TimeSpan.FromSeconds(15), 20_480), (function.Descriptor.Timeout, function.Descriptor.MaxInputBytes));
            NhAiToolCatalogAttestation.Validate(tools, scope.ServiceProvider);
        }

        // The send tool of the connection follows at the next listing, without waiting for the check interval.
        await catalog.RefreshAsync(CancellationToken.None);
        var changedOwn = (await SendToolAsync(host, OwnSendToolId))!;
        Assert.Equal((TimeSpan.FromSeconds(15), 8_192, 20_480), (changedOwn.Timeout, changedOwn.MaxResultBytes, changedOwn.MaxInputBytes));
        Assert.Equal(own.ContractHash, changedOwn.ContractHash);
    }

    [Fact]
    public async Task A_host_source_allows_the_hosts_of_the_applications_data_per_call_and_never_a_private_network()
    {
        await using var api = await HttpApiTestServer.StartAsync();
        var model = new NhAiScriptedChatClient()
            .RespondWithFunctionCall(GetFunction, new { input = new { connection = ConnectionId, path = "/orders" } }, "call-1")
            .RespondWithText("It cannot be read any more.");
        var data = new ApplicationHosts();
        // AO-24: the configuration allows no host; the application's data, read per call, and a source registered in
        // the service collection do.
        await using var host = await CreateHostAsync(
            AssistantTestProvider.PostgreSql,
            model,
            allowedHost: null,
            http: setup => setup.UseHostSource<ApplicationDataHostSource>(),
            resolves: new Dictionary<string, string[]> { ["orders.example.org"] = ["10.1.2.3"] },
            services: services => services
                .AddSingleton(data)
                .AddScoped<INhAssistantHttpConnectionHostSource, FixedHostSource>());
        var settings = await HttpAsync(host, http => Task.FromResult(http.GetSettings()));
        Assert.Equal((true, 0), (settings.HostSource, settings.AllowedHosts.Count));

        // Until the application's data names the stub's host, it is no allowed host.
        Assert.Equal(NhAssistantHttpCodes.HostBlocked, Code(await HttpAsync(host, http => http.CreateAsync(Connection(api) with { Secret = Secret }, Admin))));
        data.Hosts.Add("localhost");
        Assert.True((await HttpAsync(host, http => http.CreateAsync(Connection(api) with { Secret = Secret }, Admin))).Success);
        var tested = await HttpAsync(host, http => http.TestAsync(ConnectionId, Admin));
        Assert.Equal((true, 200), (tested.Data!.Ok, tested.Data.Status));
        Assert.Single(api.Requests);

        // Removed from the data, the host is refused at the next call, the tools' included, and nothing is sent.
        data.Hosts.Clear();
        var conversation = await host.CreateConversationAsync(agentId: AgentId);
        await host.SendAsync(conversation.Id, "Read the orders.");
        Assert.Equal(NhAssistantHttpCodes.HostBlocked, ResultOf(model, "call-1").GetProperty("code").GetString());
        Assert.Equal(NhAssistantHttpCodes.HostBlocked, (await HttpAsync(host, http => http.TestAsync(ConnectionId, Admin))).Data!.Code);
        Assert.Single(api.Requests);

        // A host a source names never reaches a private network the code does not name.
        Assert.True((await HttpAsync(host, http => http.CreateAsync(
            new NhAssistantHttpConnectionRequest("orders-public", "Orders", "https://orders.example.org/api", NhAssistantMcpAuthModes.None, null, null, true),
            Admin))).Success);
        Assert.Equal(NhAssistantHttpCodes.PrivateNetworkBlocked, (await HttpAsync(host, http => http.TestAsync("orders-public", Admin))).Data!.Code);
    }

    [Fact]
    public void A_rule_scripts_ceiling_allows_the_send_tools_of_single_connections_by_their_prefix()
    {
        var state = new NhAssistantRegistrationState();
        new NhAssistantBuilder(new ServiceCollection(), state).UseRuleScriptsAsData(scripts => scripts
            .ForAgent(AgentId, ceiling => ceiling.AllowWrites(NhAssistantHttpConnections.SendToolPrefix + "*", "projects.add-task")));
        var ceiling = state.RuleScriptsAsData!.Agents[AgentId];

        Assert.True(ceiling.AllowsWrite(OwnSendToolId));
        Assert.True(ceiling.AllowsWrite("projects.add-task"));
        // The prefix never selects the generic tool, and a version opts in to tools, never to a prefix.
        Assert.False(ceiling.AllowsWrite(NhAssistantHttpConnections.SendToolId));
        Assert.False(ceiling.AllowsWrite("http.send.*"));
        Assert.False(ceiling.AllowsWrite("projects.add-task-list"));
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("/orders/42", true)]
    [InlineData("orders/42/lines", true)]
    [InlineData("/orders/a%20b", true)]
    [InlineData("/items/a:b", true)]
    [InlineData("https://elsewhere.example.org/x", false)]
    [InlineData("//elsewhere.example.org/x", false)]
    [InlineData("mailto:someone", false)]
    [InlineData("/a/../b", false)]
    [InlineData("./b", false)]
    [InlineData("%2E%2E/b", false)]
    [InlineData("/a%2fb", false)]
    [InlineData("/a\\b", false)]
    [InlineData("/a?b=1", false)]
    [InlineData("/a#b", false)]
    [InlineData("/a\nb", false)]
    public void A_path_is_relative_to_the_base_address_or_refused(string path, bool relative)
    {
        Assert.Equal(relative, NhAssistantHttpPaths.IsRelativePath(path));
        var target = NhAssistantHttpPaths.Target(new Uri("https://api.example.org/v1"), path, [new KeyValuePair<string, string>("q", "a b&c")]);
        Assert.Equal(relative, target.Success);
        if (relative)
        {
            Assert.StartsWith("https://api.example.org/v1", target.Data!.AbsoluteUri, StringComparison.Ordinal);
            Assert.EndsWith("?q=a%20b%26c", target.Data.AbsoluteUri, StringComparison.Ordinal);
        }
    }

    private static NhAssistantHttpConnectionRequest Connection(HttpApiTestServer api)
    {
        return new NhAssistantHttpConnectionRequest(ConnectionId, "Orders", api.BaseUrl, NhAssistantMcpAuthModes.Bearer, null, null, true);
    }

    private Task<AssistantTestHost> CreateHostAsync(
        AssistantTestProvider provider,
        NhAiScriptedChatClient model,
        string? allowedHost = "localhost",
        int? maxResponseBytes = null,
        bool mcpBlockPrivateNetworks = false,
        string? policy = null,
        Action<NhAssistantHttpConnectionsBuilder>? http = null,
        IReadOnlyDictionary<string, string[]>? resolves = null,
        Action<NhAssistantHttpConnectionOptions>? connections = null,
        Action<IServiceCollection>? services = null)
    {
        return AssistantTestHost.CreateAsync(
            database,
            provider,
            model,
            configure: collection =>
            {
                services?.Invoke(collection);
                collection.PostConfigure<NhAssistantOptions>(options =>
                {
                    if (allowedHost is not null)
                    {
                        options.HttpConnections.AllowedHosts.Add(allowedHost);
                    }
                    if (maxResponseBytes is { } max)
                    {
                        options.HttpConnections.MaxResponseBytes = max;
                    }
                    options.Mcp.BlockPrivateNetworks = mcpBlockPrivateNetworks;
                    connections?.Invoke(options.HttpConnections);
                });
                if (resolves is not null)
                {
                    // The names of the test resolve to the given addresses; any other name through DNS.
                    collection.Replace(ServiceDescriptor.Singleton(provider => new NhAssistantMcpHostGuard(
                        provider.GetRequiredService<IOptionsMonitor<NhAssistantOptions>>(),
                        provider.GetRequiredService<IHostEnvironment>())
                    {
                        Resolve = ResolverOf(resolves)
                    }));
                }
            },
            assistantBuilder: assistant => assistant
                .AddAgent(AssistantTestData.Agent(AgentId) with { ToolSelectors = ["http.*"] })
                .AddHttpConnections(setup =>
                {
                    if (policy is not null)
                    {
                        setup.RequirePolicy(policy);
                    }
                    http?.Invoke(setup);
                }));
    }

    /// <summary>
    /// The host guard of a Development host whose names resolve as <paramref name="resolves"/> says, under the MCP
    /// servers' switch <paramref name="mcpBlockPrivateNetworks"/>.
    /// </summary>
    private static (NhAssistantMcpHostGuard Guard, IOptionsMonitor<NhAssistantOptions> Options) Guard(
        IReadOnlyDictionary<string, string[]> resolves,
        bool mcpBlockPrivateNetworks)
    {
        var services = new ServiceCollection();
        services.AddOptions<NhAssistantOptions>().Configure(options => options.Mcp.BlockPrivateNetworks = mcpBlockPrivateNetworks);
        var monitor = services.BuildServiceProvider().GetRequiredService<IOptionsMonitor<NhAssistantOptions>>();
        var guard = new NhAssistantMcpHostGuard(
            monitor,
            new Microsoft.Extensions.Hosting.Internal.HostingEnvironment { EnvironmentName = "Development" })
        {
            Resolve = ResolverOf(resolves)
        };
        return (guard, monitor);
    }

    /// <summary>The addresses a request of an HTTP connection to <paramref name="host"/> connects to.</summary>
    private static async Task<string[]> AddressesAsync(
        NhAssistantMcpHostGuard guard,
        NhAssistantHttpConnectionRegistration registration,
        string host,
        NhAssistantHttpConnectionOptions settings)
    {
        var addresses = await NhAssistantHttpConnectionClient.ResolveTargetAsync(guard, registration, host, Uri.UriSchemeHttps, settings, CancellationToken.None);
        return addresses.Select(address => address.ToString()).ToArray();
    }

    /// <summary>The code with which a request of an HTTP connection to <paramref name="host"/> is refused at connect time.</summary>
    private static async Task<string> RefusedAsync(
        NhAssistantMcpHostGuard guard,
        NhAssistantHttpConnectionRegistration registration,
        string host,
        NhAssistantHttpConnectionOptions settings)
    {
        var refused = await Assert.ThrowsAnyAsync<NhAssistantMcpException>(
            () => NhAssistantHttpConnectionClient.ResolveTargetAsync(guard, registration, host, Uri.UriSchemeHttps, settings, CancellationToken.None));
        Assert.True(refused.ToolNotRun || refused is NhAssistantMcpHostBlockedException);
        return refused.Code;
    }

    /// <summary>
    /// A resolver whose names answer the given addresses, as a DNS server would; any other name is asked of DNS.
    /// </summary>
    private static Func<string, CancellationToken, Task<IPAddress[]>> ResolverOf(IReadOnlyDictionary<string, string[]> resolves)
    {
        // DNS ignores case and a trailing dot, so the stand-in does too.
        return (host, cancellationToken) => resolves.TryGetValue(host.TrimEnd('.').ToLowerInvariant(), out var addresses)
            ? Task.FromResult(addresses.Select(IPAddress.Parse).ToArray())
            : Dns.GetHostAddressesAsync(host, cancellationToken);
    }

    /// <summary>
    /// The send tool <paramref name="toolId"/> of a connection as the catalog offers it now; <see langword="null"/>
    /// when it offers none. <paramref name="reload"/> reads the connections first, after a row written directly.
    /// </summary>
    private static async Task<NhAiToolDescriptor?> SendToolAsync(AssistantTestHost host, string toolId, bool reload = false)
    {
        var catalog = host.Services.GetServices<INhAiChangingToolCatalog>().OfType<NhAssistantHttpSendToolCatalog>().Single();
        if (reload)
        {
            await catalog.ReloadAsync(CancellationToken.None);
        }

        return catalog.Current.Descriptors.SingleOrDefault(descriptor => descriptor.Id == toolId);
    }

    private static async Task<IReadOnlyList<string>> IndividualAsync(AssistantTestHost host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<NhAssistantApproverCheck>().IndividualDecisionToolIdsAsync(CancellationToken.None);
    }

    private static string[] InputProperties(NhAiToolDescriptor descriptor)
    {
        return JsonDocument.Parse(descriptor.InputSchemaJson).RootElement.GetProperty("properties").EnumerateObject().Select(property => property.Name).ToArray();
    }

    private static async Task<JsonElement> OverviewAsync(HttpClient approver)
    {
        using var response = await approver.PostAsJsonAsync("/api/assistant/approvals/bulk-decisions/overview", new { });
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, text);
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private static (string?, int)[] ExcludedTools(JsonElement overview)
    {
        return overview.GetProperty("individual").GetProperty("tools").EnumerateArray()
            .Select(tool => (tool.GetProperty("toolId").GetString(), tool.GetProperty("count").GetInt32()))
            .OrderBy(tool => tool.Item1, StringComparer.Ordinal)
            .ToArray();
    }

    private static NhAssistantHttpConnectionsBuilder CreateBuilder()
    {
        NhAssistantHttpConnectionsBuilder? captured = null;
        new NhAssistantBuilder(new ServiceCollection(), new NhAssistantRegistrationState()).AddHttpConnections(http => captured = http);
        return captured!;
    }

    private static NhAiToolDescriptor Descriptor(AssistantTestHost host, string toolId)
    {
        return host.Services.GetServices<INhAiToolCatalog>()
            .SelectMany(catalog => catalog.Descriptors)
            .Single(descriptor => descriptor.Id == toolId);
    }

    private static async Task<T> HttpAsync<T>(AssistantTestHost host, Func<INhAssistantHttpConnections, Task<T>> action)
    {
        await using var scope = host.Services.CreateAsyncScope();
        AssistantTestHost.EnterUser(scope.ServiceProvider, Admin);
        return await action(scope.ServiceProvider.GetRequiredService<INhAssistantHttpConnections>());
    }

    private static async Task<T> McpAsync<T>(AssistantTestHost host, Func<INhAssistantMcpServers, Task<T>> action)
    {
        await using var scope = host.Services.CreateAsyncScope();
        AssistantTestHost.EnterUser(scope.ServiceProvider, Admin);
        return await action(scope.ServiceProvider.GetRequiredService<INhAssistantMcpServers>());
    }

    private static async Task<AssistantMcpServer> FindRowAsync(AssistantTestHost host, string id)
    {
        await using var context = host.Services.GetRequiredService<NhAssistantDbContextFactory>().CreateDbContext();
        return await context.McpServers.AsNoTracking().SingleAsync(server => server.Id == id);
    }

    private static async Task AddRowAsync(AssistantTestHost host, string id, string url, bool ownSendTool = false, bool withoutIndividualDecision = false)
    {
        await using var context = host.Services.GetRequiredService<NhAssistantDbContextFactory>().CreateDbContext();
        var now = DateTimeOffset.UtcNow;
        context.McpServers.Add(new AssistantMcpServer
        {
            Id = id,
            Kind = NhAssistantMcpServerKinds.Http,
            DisplayName = id,
            Url = url,
            AuthMode = NhAssistantMcpAuthModes.None,
            IsEnabled = true,
            OwnSendTool = ownSendTool,
            OwnSendToolWithoutIndividualDecision = withoutIndividualDecision,
            CreatedAt = now,
            UpdatedAt = now
        });
        await context.SaveChangesAsync();
    }

    /// <summary>The hosts the application's data names now (AO-24), which a test changes between calls.</summary>
    private sealed class ApplicationHosts
    {
        public System.Collections.Concurrent.ConcurrentBag<string> Hosts { get; } = [];
    }

    /// <summary>A host source registered with <c>UseHostSource</c>: it reads the application's data on every call.</summary>
    private sealed class ApplicationDataHostSource(ApplicationHosts data) : INhAssistantHttpConnectionHostSource
    {
        public ValueTask<IReadOnlyCollection<string>> GetAllowedHostsAsync(CancellationToken cancellationToken)
        {
            return ValueTask.FromResult<IReadOnlyCollection<string>>(data.Hosts.ToArray());
        }
    }

    /// <summary>A host source registered in the service collection, with a blank entry that allows nothing.</summary>
    private sealed class FixedHostSource : INhAssistantHttpConnectionHostSource
    {
        public ValueTask<IReadOnlyCollection<string>> GetAllowedHostsAsync(CancellationToken cancellationToken)
        {
            return ValueTask.FromResult<IReadOnlyCollection<string>>(["orders.example.org", " "]);
        }
    }

    private static JsonElement ResultOf(NhAiScriptedChatClient model, string callId)
    {
        var result = model.Requests
            .SelectMany(request => request.Messages)
            .SelectMany(message => message.Contents.OfType<FunctionResultContent>())
            .Last(content => content.CallId == callId)
            .Result;
        return JsonSerializer.SerializeToElement(result);
    }

    private static string? Code(TaskResult result)
    {
        return result.GetResultItems().Select(item => item.Name).FirstOrDefault(name => !string.IsNullOrWhiteSpace(name));
    }

    private static IReadOnlyList<string> Fields(TaskResult result)
    {
        Assert.Equal(NhAssistantAdminErrorCodes.ValidationFailed, Code(result));
        return NhAssistantResults.FieldErrorsOf(result)
            .SelectMany(field => field.Value.Select(error => field.Key + ":" + error))
            .Order(StringComparer.Ordinal)
            .ToArray();
    }
}
