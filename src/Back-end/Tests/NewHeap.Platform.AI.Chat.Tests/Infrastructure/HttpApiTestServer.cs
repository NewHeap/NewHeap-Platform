using System.Collections.Concurrent;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace NewHeap.Platform.AI.Chat.Tests.Infrastructure;

/// <summary>
/// A plain HTTP API on loopback for the HTTP connections (AO-8), never the internet. Below <c>/api</c> it answers
/// JSON orders, a CSV report, a redirect to another host, an answer that is too large, an HTML page and a
/// missing order, and records every request with its method, path and query, <c>Authorization</c> header and body.
/// </summary>
internal sealed class HttpApiTestServer : IAsyncDisposable
{
    private readonly WebApplication _app;

    private HttpApiTestServer(WebApplication app, ConcurrentQueue<HttpApiTestRequest> requests)
    {
        _app = app;
        Requests = requests;
        Origin = LocalhostTestServer.Origin(app);
    }

    /// <summary>The origin with the host name <c>localhost</c>, for example <c>http://localhost:5123</c>.</summary>
    public string Origin { get; }

    /// <summary>The base address of the API, the origin with <c>/api</c>.</summary>
    public string BaseUrl => Origin + "/api";

    public ConcurrentQueue<HttpApiTestRequest> Requests { get; }

    public static async Task<HttpApiTestServer> StartAsync()
    {
        var requests = new ConcurrentQueue<HttpApiTestRequest>();
        var app = await LocalhostTestServer.StartPlainAsync(server =>
        {
            server.Use(async (context, next) =>
            {
                context.Request.EnableBuffering();
                using var reader = new StreamReader(context.Request.Body, Encoding.UTF8, leaveOpen: true);
                var body = await reader.ReadToEndAsync();
                context.Request.Body.Position = 0;
                requests.Enqueue(new HttpApiTestRequest(
                    context.Request.Method,
                    context.Request.Path.Value + context.Request.QueryString.Value,
                    context.Request.Headers.Authorization.ToString(),
                    body));
                await next(context);
            });
            server.MapGet("/api", () => Results.Text("Orders API", "text/plain"));
            server.MapGet("/api/orders", (HttpContext context) => Results.Json(new
            {
                status = context.Request.Query["status"].ToString(),
                orders = new[] { new { id = "o-1", customer = "Northwind" }, new { id = "o-2", customer = "Contoso" } }
            }));
            server.MapPost("/api/orders", () => Results.Json(new { id = "o-3", created = true }, statusCode: StatusCodes.Status201Created));
            server.MapGet("/api/report.csv", () => Results.Text("id,customer\no-1,Northwind\n", "text/csv"));
            server.MapGet("/api/redirect", () => Results.Redirect("https://elsewhere.example.org/api/orders"));
            server.MapGet("/api/large", () => Results.Text(new string('x', 4_096), "text/plain"));
            server.MapGet("/api/page", () => Results.Text("<html><body>Orders</body></html>", "text/html"));
            server.MapGet("/api/orders/missing", () => Results.Json(new { error = "not found" }, statusCode: StatusCodes.Status404NotFound));
            server.MapGet("/admin/secrets", () => Results.Text("outside the base address", "text/plain"));
        });
        return new HttpApiTestServer(app, requests);
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}

/// <param name="PathAndQuery">The path with its query, such as <c>/api/orders?status=open</c>.</param>
internal sealed record HttpApiTestRequest(string Method, string PathAndQuery, string Authorization, string Body);
