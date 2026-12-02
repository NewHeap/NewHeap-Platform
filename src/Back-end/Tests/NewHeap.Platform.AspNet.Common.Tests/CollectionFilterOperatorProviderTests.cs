using System.ComponentModel;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using NewHeap.Platform.Common.Attributes;
using NewHeap.Platform.Common.Exceptions;
using NewHeap.Platform.Common.Models;
using NewHeap.Platform.Common.Services;
using NewHeap.Platform.Mapping;
using NewHeap.Platform.Tests.Relational;
using Newtonsoft.Json.Linq;
using NSubstitute;
using Xunit;

namespace NewHeap.Platform.AspNet.Common.Tests;

/// <summary>
/// <c>NOT LIKE</c>, empty <c>IN</c> and <c>NOT IN</c> lists and count-only requests find the same rows
/// on SQL Server and PostgreSQL, on the attribute-based and on the options-based path, also inside a
/// collection's items. <c>NOT LIKE</c> keeps the rows without text, as <c>!=</c> does; an empty
/// <c>IN</c> list matches no rows and an empty <c>NOT IN</c> list excludes none.
/// </summary>
public sealed class CollectionFilterOperatorProviderTests
{
    [Theory]
    [InlineData(RelationalTestProvider.SqlServer)]
    [InlineData(RelationalTestProvider.PostgreSql)]
    public async Task Not_like_keeps_the_rows_that_like_does_not_match(RelationalTestProvider provider)
    {
        await using var context = await CreateContextAsync(provider);
        var service = new CollectionProcessingService(Substitute.For<IMapper>());

        foreach (var useOptions in new[] { false, true })
        {
            (await NamesAsync(service, context, useOptions, Filter("code", "LIKE", "ab%"))).Should().Equal("alpha", "beta");
            // The PostgreSQL registration matches with ILIKE, so case is ignored on both providers.
            (await NamesAsync(service, context, useOptions, Filter("code", "not like", "AB%"))).Should().Equal("gamma", "no-code");
            (await NamesAsync(service, context, useOptions, Filter("tags{any}.label", "NOT LIKE", "urgent%"))).Should().Equal("beta");
            // An item without tags has no tag that matches, so it passes {all}.
            (await NamesAsync(service, context, useOptions, Filter("tags{all}.label", "NOT LIKE", "urgent%"))).Should().Equal("beta", "gamma");
        }
    }

    [Theory]
    [InlineData(RelationalTestProvider.SqlServer)]
    [InlineData(RelationalTestProvider.PostgreSql)]
    public async Task An_empty_in_list_matches_no_rows_and_an_empty_not_in_list_excludes_none(RelationalTestProvider provider)
    {
        await using var context = await CreateContextAsync(provider);
        var service = new CollectionProcessingService(Substitute.For<IMapper>());

        // As Newtonsoft.Json binds the query string, as System.Text.Json binds a body, and as a list.
        foreach (var empty in new object[] { new JArray(), JsonSerializer.SerializeToElement(Array.Empty<int>()), new List<object>() })
        {
            foreach (var useOptions in new[] { false, true })
            {
                (await NamesAsync(service, context, useOptions, Filter("rank", "IN", empty))).Should().BeEmpty();
                (await NamesAsync(service, context, useOptions, Filter("rank", "NOT IN", empty))).Should().Equal("alpha", "beta", "gamma", "no-code");
                (await NamesAsync(service, context, useOptions, Filter("tags{any}.label", "IN", empty))).Should().BeEmpty();

                // An empty IN inside an OR group removes only its own branch.
                var group = Filter("rank", "IN", empty);
                group.Ors = [Filter("rank", "==", 3)];
                (await NamesAsync(service, context, useOptions, group)).Should().Equal("gamma");
            }
        }

        (await NamesAsync(service, context, useOptions: true, Filter("rank", "IN", JsonSerializer.SerializeToElement(new[] { 1, 3 })))).Should().Equal("alpha", "gamma");
        (await NamesAsync(service, context, useOptions: false, Filter("rank", "IN", new JArray(2, 4)))).Should().Equal("beta", "no-code");
        (await NamesAsync(service, context, useOptions: false, Filter("rank", "IN", 2))).Should().Equal("beta");
    }

    [Theory]
    [InlineData(RelationalTestProvider.SqlServer)]
    [InlineData(RelationalTestProvider.PostgreSql)]
    public async Task A_count_only_request_counts_without_reading_the_page(RelationalTestProvider provider)
    {
        await using var context = await CreateContextAsync(provider);
        var service = new CollectionProcessingService(Substitute.For<IMapper>());
        var resultQueryableCalls = 0;

        var request = new CollectionRequestModel
        {
            Page = 1,
            ItemsPerPage = 1,
            CountOnly = true,
            Filter = [Filter("code", "NOT LIKE", "g%")]
        };
        var result = await service.GetCollectionResultModelAsync<Item, Item>(
            request,
            context.Items,
            options => { },
            (query, _) =>
            {
                resultQueryableCalls++;
                return Task.FromResult(query);
            },
            asNoTracking: true,
            cancellationToken: default,
            (item => (object)item.Rank, ListSortDirection.Ascending));

        result.TotalCount.Should().Be(3);
        result.ResultCount.Should().Be(0);
        result.Items.Should().BeEmpty();
        result.Page.Should().Be(1);
        result.ItemsPerPage.Should().Be(1);
        result.Filter.Should().ContainSingle().Which.Operator.Should().Be("NOT LIKE");
        resultQueryableCalls.Should().Be(0);

        var attributePath = await service.GetSimpleCollectionResultModelAsync<Item, Item>(
            new CollectionRequestModel { Page = 1, ItemsPerPage = 1, CountOnly = true },
            context.Items,
            resultQueryableFunc: null,
            asNoTracking: true,
            cancellationToken: default,
            (item => (object)item.Rank, ListSortDirection.Ascending));
        attributePath.TotalCount.Should().Be(4);
        attributePath.Items.Should().BeEmpty();
    }

    private static async Task<string[]> NamesAsync(
        CollectionProcessingService service,
        ItemDbContext context,
        bool useOptions,
        FilterCollectionRequestModel filter)
    {
        var request = new CollectionRequestModel { Page = 1, ItemsPerPage = 20, Filter = [filter] };
        var result = useOptions
            ? await service.GetCollectionResultModelAsync<Item, Item>(
                request,
                context.Items,
                options => { },
                resultQueryableFunc: null,
                asNoTracking: true,
                cancellationToken: default,
                (item => (object)item.Rank, ListSortDirection.Ascending))
            : await service.GetCollectionResultModelAsync<Item, Item>(
                request,
                context.Items,
                resultQueryableFunc: null,
                asNoTracking: true,
                cancellationToken: default,
                (item => (object)item.Rank, ListSortDirection.Ascending));

        return result.Items.Select(item => item.Name).ToArray();
    }

    private static FilterCollectionRequestModel Filter(string key, string @operator, object value)
    {
        return new FilterCollectionRequestModel { Key = key, Operator = @operator, Value = value };
    }

    private static async Task<ItemDbContext> CreateContextAsync(RelationalTestProvider provider)
    {
        var database = await ProviderTestDatabase.CreateAsync(provider);
        var optionsBuilder = new DbContextOptionsBuilder<ItemDbContext>();
        database.UseNewHeapProvider(optionsBuilder);
        var context = new ItemDbContext(optionsBuilder.Options);
        await context.Database.EnsureCreatedAsync();
        context.Items.AddRange(
            new Item { Name = "alpha", Code = "ABC-1", Rank = 1, Tags = [new Tag { Label = "urgent" }] },
            new Item { Name = "beta", Code = "abd-2", Rank = 2, Tags = [new Tag { Label = "later" }] },
            new Item { Name = "gamma", Code = "GHI-3", Rank = 3 },
            new Item { Name = "no-code", Code = null, Rank = 4, Tags = [new Tag { Label = "urgent" }, new Tag { Label = "urgent too" }] });
        await context.SaveChangesAsync();
        return context;
    }

    private sealed class ItemDbContext(DbContextOptions<ItemDbContext> options) : DbContext(options)
    {
        public DbSet<Item> Items => Set<Item>();
    }

    private sealed class Item
    {
        public int Id { get; set; }

        public required string Name { get; set; }

        [Filterable]
        public string? Code { get; set; }

        [Filterable]
        public int Rank { get; set; }

        [Filterable]
        public List<Tag> Tags { get; set; } = [];
    }

    private sealed class Tag
    {
        public int Id { get; set; }

        [Filterable]
        public required string Label { get; set; }
    }
}
