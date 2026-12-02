using System.ComponentModel;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NewHeap.Platform.AspNet.Common.DAL.Entities;
using NewHeap.Platform.AspNet.Common.Models.Mutate;
using NewHeap.Platform.AspNet.Common.Models.Options;
using NewHeap.Platform.AspNet.Common.Services;
using NewHeap.Platform.Common.Attributes;
using NewHeap.Platform.Common.Models;
using Xunit;

namespace NewHeap.Platform.AspNet.Common.Tests;

/// <summary>
/// The collection contract over HTTP in a host composed as a consumer composes it: a filter that
/// collection processing rejects is a <c>400</c> with the readable message under the empty
/// model-state key, as the base controllers have always answered, also in a custom action that does
/// not catch it and for an operator that used to fail as a <c>500</c>. <c>countOnly=true</c> returns
/// the envelope with the count alone, from a bound request model and from the query string.
/// </summary>
public sealed class CollectionHttpContractTests(CollectionHttpContractTests.HostFixture host)
    : IClassFixture<CollectionHttpContractTests.HostFixture>
{
    [Theory]
    [InlineData("""[{"key":"name","operator":"EQUALS","value":"alpha"}]""", "Invalid operator 'EQUALS'")]
    [InlineData("""[{"key":"rank","operator":"LIKE","value":"1%"}]""", "The operator 'LIKE' does not apply to filter field 'rank'")]
    [InlineData("""[{"key":"secret","operator":"==","value":"x"}]""", "Invalid filter field 'secret'")]
    [InlineData("""[{"key":"rank","operator":"==","value":"first"}]""", "Invalid value for filter field 'rank'")]
    [InlineData("""[{"key":"rank","operator":"","value":1}]""", "Invalid filter field 'rank'")]
    public async Task A_rejected_filter_is_a_400_with_the_readable_message(string filter, string message)
    {
        foreach (var path in new[] { "collection-contract", "collection-contract/query-string" })
        {
            using var response = await host.Client.GetAsync($"{path}?filter={Uri.EscapeDataString(filter)}");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string[]>>();
            var error = Assert.Single(body!);
            Assert.Equal("", error.Key);
            Assert.Equal([message], error.Value);
        }
    }

    [Fact]
    public async Task Count_only_returns_the_envelope_with_the_count_alone()
    {
        foreach (var path in new[] { "collection-contract", "collection-contract/query-string" })
        {
            var notGamma = Uri.EscapeDataString("""[{"key":"rank","operator":"NOT IN","value":[3]}]""");

            var counted = await GetEnvelopeAsync($"{path}?countOnly=true&itemsPerPage=1&filter={notGamma}");
            Assert.Equal(2, counted.GetProperty("totalCount").GetInt64());
            Assert.Equal(0, counted.GetProperty("resultCount").GetInt32());
            Assert.Equal(0, counted.GetProperty("items").GetArrayLength());
            Assert.Equal(1, counted.GetProperty("itemsPerPage").GetInt32());

            var page = await GetEnvelopeAsync($"{path}?countOnly=false&itemsPerPage=1&filter={notGamma}");
            Assert.Equal(2, page.GetProperty("totalCount").GetInt64());
            Assert.Equal(1, page.GetProperty("items").GetArrayLength());

            var emptyIn = Uri.EscapeDataString("""[{"key":"rank","operator":"IN","value":[]}]""");
            var none = await GetEnvelopeAsync($"{path}?filter={emptyIn}");
            Assert.Equal(0, none.GetProperty("totalCount").GetInt64());
        }
    }

    private async Task<JsonElement> GetEnvelopeAsync(string uri)
    {
        using var response = await host.Client.GetAsync(uri);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public sealed class HostFixture : IAsyncLifetime
    {
        private WebApplication? _app;

        public HttpClient Client { get; private set; } = null!;

        public async Task InitializeAsync()
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
            builder.WebHost.UseTestServer();
            builder.Configuration.AddInMemoryCollection(TestPlatformHost.Settings());

            builder.Services
                .AddTestPlatform(NewHeapAspNetCommonOptions.Builder(builder.Configuration).UseEndpointRoutingOnly())
                .AddControllers()
                .AddApplicationPart(typeof(CollectionHttpContractTests).Assembly);

            _app = builder.Build();
            _app.UseNewHeapPlatformAspNetCommon(
                _app.Environment,
                _app.Services,
                NewHeapPlatformAspNetCommonApplicationBuilderOptions.Builder
                    .UseHsTs(false)
                    .UseHttpsRedirection(false)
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
        }
    }
}

public sealed class CollectionContractRow
{
    [Filterable]
    public string Name { get; set; } = "";

    [Filterable]
    public int Rank { get; set; }

    public string Secret { get; set; } = "";
}

/// <summary>
/// Custom collection actions that do not catch the filter failure: one binds the request model, the
/// other reads the query string itself.
/// </summary>
[ApiController]
[Route("collection-contract")]
[AllowAnonymous]
public sealed class CollectionContractProbeController(IHttpCollectionProcessingService collections) : ControllerBase
{
    private static readonly CollectionContractRow[] Rows =
    [
        new() { Name = "alpha", Rank = 1 },
        new() { Name = "beta", Rank = 2 },
        new() { Name = "gamma", Rank = 3 }
    ];

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] CollectionRequestModel request, CancellationToken cancellationToken)
    {
        return Ok(await ReadAsync(request, cancellationToken));
    }

    [HttpGet("query-string")]
    public async Task<IActionResult> GetFromQueryString(CancellationToken cancellationToken)
    {
        return Ok(await ReadAsync(collections.GetCollectionRequestModel(), cancellationToken));
    }

    private Task<CollectionResultModel<CollectionContractRow>> ReadAsync(
        ICollectionRequestModel request,
        CancellationToken cancellationToken)
    {
        return collections.GetCollectionResultModelAsync<CollectionContractRow, CollectionContractRow>(
            request,
            Rows.AsQueryable(),
            options => { },
            resultQueryableFunc: null,
            asNoTracking: true,
            cancellationToken,
            (row => (object)row.Rank, ListSortDirection.Ascending));
    }
}
