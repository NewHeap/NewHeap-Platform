using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NewHeap.Platform.AspNet.Common.Models.Options;
using Xunit;

namespace NewHeap.Platform.AspNet.Common.Tests;

/// <summary>
/// The read-only switch in a host composed as a consumer composes it, with its value in a file
/// outside the published folder: it turns on and off without a restart, refuses every write with
/// <c>423</c> and the failure code, lets reads, the platform's sign-in paths, <c>/hub</c> and the
/// configured open paths through by whole segments, and answers with the CORS headers a browser needs.
/// The tests change the switch of one shared host, so they run one after the other in this class.
/// </summary>
public sealed class ReadOnlyModeTests(ReadOnlyModeTests.HostFixture host) : IClassFixture<ReadOnlyModeTests.HostFixture>
{
    private const string AllowedOrigin = "https://read-only.example.test";

    private static readonly string[] ProbePaths =
    [
        "/read-only-probe",
        "/authentication/login",
        "/authentication/refresh",
        "/authentication/login-history",
        "/authentication/two-factor/enrollment/email",
        "/hub/updates/negotiate",
        "/maintenance/release",
        "/maintenance/release/confirm",
        "/maintenance/released"
    ];

    [Fact]
    public async Task The_switch_follows_its_file_without_a_restart()
    {
        await host.SetAsync(enabled: true);
        using (var refused = await SendAsync(HttpMethod.Post, "/read-only-probe"))
        {
            Assert.Equal(HttpStatusCode.Locked, refused.StatusCode);
        }

        await host.SetAsync(enabled: false);
        using var accepted = await SendAsync(HttpMethod.Post, "/read-only-probe");
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
    }

    [Fact]
    public async Task Writes_are_refused_with_the_failure_code_while_reads_pass()
    {
        await host.SetAsync(enabled: true);

        foreach (var method in new[] { HttpMethod.Post, HttpMethod.Put, HttpMethod.Patch, HttpMethod.Delete })
        {
            using var response = await SendAsync(method, "/read-only-probe", AllowedOrigin);

            Assert.Equal(HttpStatusCode.Locked, response.StatusCode);
            Assert.Equal(AllowedOrigin, response.Headers.GetValues("Access-Control-Allow-Origin").Single());
            Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
            var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>();
            Assert.Equal(new Dictionary<string, string>
            {
                ["code"] = "read-only",
                ["message"] = "The application is read-only during maintenance. Your change was not saved; try again later."
            }, body);
        }

        foreach (var method in new[] { HttpMethod.Get, HttpMethod.Head, HttpMethod.Options })
        {
            using var response = await SendAsync(method, "/read-only-probe");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    [Fact]
    public async Task Sign_in_hubs_and_configured_paths_stay_open_by_whole_segments()
    {
        await host.SetAsync(enabled: true, message: "Maintenance until 22:00");

        foreach (var open in new[] { "/authentication/login", "/Authentication/Refresh", "/hub/updates/negotiate", "/maintenance/release", "/maintenance/release/confirm" })
        {
            using var response = await SendAsync(HttpMethod.Post, open);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        foreach (var closed in new[] { "/authentication/login-history", "/maintenance/released", "/authentication/two-factor/enrollment/email" })
        {
            using var response = await SendAsync(HttpMethod.Post, closed);
            Assert.Equal(HttpStatusCode.Locked, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>();
            Assert.Equal("read-only", body!["code"]);
            Assert.Equal("Maintenance until 22:00", body["message"]);
        }
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string? origin = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (origin is not null)
        {
            request.Headers.Add("Origin", origin);
        }

        return await host.Client.SendAsync(request);
    }

    public sealed class HostFixture : IAsyncLifetime
    {
        private static readonly TimeSpan ReloadTimeout = TimeSpan.FromSeconds(30);

        private readonly string _directory = Path.Combine(Path.GetTempPath(), "nh-read-only-" + Guid.NewGuid().ToString("N"));
        private WebApplication? _app;

        public HttpClient Client { get; private set; } = null!;

        private string FilePath => Path.Combine(_directory, "read-only-mode.json");

        /// <summary>
        /// Writes the switch to its file and waits until the options report the new value: the file
        /// watcher signals the change asynchronously, and the bound only matters when it never does.
        /// </summary>
        public async Task SetAsync(bool enabled, string? message = null)
        {
            var monitor = _app!.Services.GetRequiredService<IOptionsMonitor<NhReadOnlyModeOptions>>();
            var applied = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var listener = monitor.OnChange(options =>
            {
                if (Matches(options, enabled, message))
                {
                    applied.TrySetResult();
                }
            });

            await WriteAsync(enabled, message);

            if (!Matches(monitor.CurrentValue, enabled, message))
            {
                await applied.Task.WaitAsync(ReloadTimeout);
            }
        }

        public async Task InitializeAsync()
        {
            Directory.CreateDirectory(_directory);
            await WriteAsync(enabled: false, message: null);

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
            builder.WebHost.UseTestServer();
            var settings = TestPlatformHost.Settings();
            settings[$"{NewHeapAspNetCommonOptions.DefaultSettingsPrefix}:Settings:AllowedOrigins:0"] = AllowedOrigin;
            builder.Configuration.AddInMemoryCollection(settings);
            builder.Configuration.AddNewHeapReadOnlyModeFile(FilePath);

            builder.Services
                .AddTestPlatform(NewHeapAspNetCommonOptions.Builder(builder.Configuration).UseEndpointRoutingOnly())
                .AddNewHeapReadOnlyMode(options => options.OpenPaths.Add("maintenance/release"));

            _app = builder.Build();
            _app.UseNewHeapPlatformAspNetCommon(
                _app.Environment,
                _app.Services,
                NewHeapPlatformAspNetCommonApplicationBuilderOptions.Builder
                    .UseHsTs(false)
                    .UseHttpsRedirection(false)
                    .UseEndpoints(endpoints =>
                    {
                        // Anonymous probes that answer 200 for every method, so only the switch refuses them.
                        foreach (var path in ProbePaths)
                        {
                            endpoints.MapMethods(path, ["GET", "HEAD", "OPTIONS", "POST", "PUT", "PATCH", "DELETE"], () => Results.Ok());
                        }
                    })
                    .Build());
            await _app.StartAsync();
            Client = _app.GetTestClient();
        }

        public async Task DisposeAsync()
        {
            Client.Dispose();
            if (_app is not null)
            {
                await _app.DisposeAsync();
            }

            Directory.Delete(_directory, recursive: true);
        }

        private static bool Matches(NhReadOnlyModeOptions options, bool enabled, string? message)
        {
            return options.Enabled == enabled && string.Equals(options.Message ?? "", message ?? "", StringComparison.Ordinal);
        }

        private Task WriteAsync(bool enabled, string? message)
        {
            var readOnlyMode = new Dictionary<string, object> { ["Enabled"] = enabled };
            if (message is not null)
            {
                readOnlyMode["Message"] = message;
            }

            var file = new Dictionary<string, object>
            {
                ["NewHeap"] = new Dictionary<string, object>
                {
                    ["PlatformAspNetCommon"] = new Dictionary<string, object> { ["ReadOnlyMode"] = readOnlyMode }
                }
            };

            return File.WriteAllTextAsync(FilePath, JsonSerializer.Serialize(file));
        }
    }
}
