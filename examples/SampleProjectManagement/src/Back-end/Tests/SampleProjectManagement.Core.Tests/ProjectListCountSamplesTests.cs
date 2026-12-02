using System.ComponentModel;
using Microsoft.EntityFrameworkCore;
using NewHeap.Platform.AspNet.Common.DAL.Entities;
using NewHeap.Platform.AspNet.Common.PostgreSql;
using NewHeap.Platform.Common.Models;
using NewHeap.Platform.Common.Services;
using NewHeap.Platform.Mapping;
using SampleProjectManagement.Core.Models.View;
using SampleProjectManagement.Core.Utilities;
using SampleProjectManagement.DAL;
using SampleProjectManagement.DAL.Entities;
using Xunit;

namespace SampleProjectManagement.Core.Tests;

/// <summary>
/// SPM-022 and SPM-401 on PostgreSQL, with the processing <c>GET /projects</c> runs: an empty status
/// selection sent as <c>IN []</c> finds no projects, so an empty selection never widens the list,
/// and an empty <c>NOT IN []</c> hides none. A <c>countOnly</c> request counts the projects the
/// filters match and returns the envelope without items.
/// </summary>
public sealed class ProjectListCountSamplesTests(SamplePostgreSqlServer postgreSql)
{
    [Fact]
    public async Task EmptyStatusListsAndCountOnlyOnPostgreSql()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var connectionString = await postgreSql.CreateMigratedDatabaseAsync("list_count");
        await using var dbContext = new SampleProjectManagementDbContext(
            new DbContextOptionsBuilder<SampleProjectManagementDbContext>()
                .UseNewHeapPostgreSql(connectionString)
                .Options);

        var divisionId = Guid.NewGuid();
        dbContext.Set<NhDivision>().Add(new NhDivision { Id = divisionId, Name = "List count" });
        dbContext.Projects.AddRange(
            new Project { Id = Guid.NewGuid(), DivisionId = divisionId, Key = "ACT", Name = "Active project", Status = ProjectStatus.Active },
            new Project { Id = Guid.NewGuid(), DivisionId = divisionId, Key = "HLD", Name = "Held project", Status = ProjectStatus.OnHold },
            new Project { Id = Guid.NewGuid(), DivisionId = divisionId, Key = "DON", Name = "Done project", Status = ProjectStatus.Completed });
        await dbContext.SaveChangesAsync(cancellationToken);

        var processor = CreateProcessor();

        var noStatuses = await GetProjectsAsync(processor, dbContext, Request(Status("IN", new List<object>())), cancellationToken);
        Assert.Equal(0, noStatuses.TotalCount);
        Assert.Empty(noStatuses.Items);

        var noneHidden = await GetProjectsAsync(processor, dbContext, Request(Status("NOT IN", new List<object>())), cancellationToken);
        Assert.Equal(["Active project", "Done project", "Held project"], noneHidden.Items.Select(project => project.Name));

        var countOnlyRequest = Request(Status("IN", new List<object> { "Active", "OnHold" }));
        countOnlyRequest.CountOnly = true;
        var counted = await GetProjectsAsync(processor, dbContext, countOnlyRequest, cancellationToken);
        Assert.Equal(2, counted.TotalCount);
        Assert.Equal(0, counted.ResultCount);
        Assert.Empty(counted.Items);
    }

    /// <summary>The processing <c>GET /projects</c> runs: the playground's view model and default order.</summary>
    private static Task<CollectionResultModel<ProjectViewModel>> GetProjectsAsync(
        CollectionProcessingService processor,
        SampleProjectManagementDbContext dbContext,
        CollectionRequestModel request,
        CancellationToken cancellationToken)
    {
        return processor.GetCollectionResultModelAsync<Project, ProjectViewModel>(
            request,
            dbContext.Projects,
            resultQueryableFunc: null,
            cancellationToken: cancellationToken,
            (project => project.Name, ListSortDirection.Ascending));
    }

    private static CollectionProcessingService CreateProcessor()
    {
        var mapper = new Mapper(new MapperConfiguration(configuration =>
            configuration.AddProfile<AutomapperProfileConfiguration>()));
        return new CollectionProcessingService(mapper);
    }

    private static CollectionRequestModel Request(FilterCollectionRequestModel filter)
    {
        return new CollectionRequestModel { Page = 1, ItemsPerPage = 10, Filter = [filter] };
    }

    private static FilterCollectionRequestModel Status(string @operator, List<object> statuses)
    {
        return new FilterCollectionRequestModel { Key = "status", Operator = @operator, Value = statuses };
    }
}
