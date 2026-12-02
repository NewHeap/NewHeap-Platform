using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NewHeap.Platform.AspNet.Common.DAL.Entities;
using NewHeap.Platform.AspNet.Common.Models.Options;
using NSubstitute;
using SampleProjectManagement.Api.Jobs;
using SampleProjectManagement.DAL;
using SampleProjectManagement.DAL.Entities;
using Xunit;

namespace SampleProjectManagement.Core.Tests;

/// <summary>
/// SPM-402 on PostgreSQL: the project maintenance job checks the read-only switch when it runs. A run
/// while the application is read-only changes nothing; the next run after the window puts the
/// overdue project on hold. The platform's <c>ReadOnlyModeTests</c> prove the switch itself.
/// </summary>
public sealed class ReadOnlyModeSamplesTests(SamplePostgreSqlServer postgreSql)
{
    [Fact]
    public async Task MaintenanceJobWaitsForTheEndOfTheWindow()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var connectionString = await postgreSql.CreateMigratedDatabaseAsync("read_only_job");
        var options = new DbContextOptionsBuilder<SampleProjectManagementDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        var projectId = Guid.NewGuid();
        await using (var seed = new SampleProjectManagementDbContext(options))
        {
            var divisionId = Guid.NewGuid();
            seed.Set<NhDivision>().Add(new NhDivision { Id = divisionId, Name = "Read-only window" });
            seed.Projects.Add(new Project
            {
                Id = projectId,
                DivisionId = divisionId,
                Key = "LATE",
                Name = "Overdue project",
                Status = ProjectStatus.Active,
                Deadline = DateTimeOffset.UtcNow.AddDays(-2)
            });
            await seed.SaveChangesAsync(cancellationToken);
        }

        var readOnly = new NhReadOnlyModeOptions { Enabled = true };
        var monitor = Substitute.For<IOptionsMonitor<NhReadOnlyModeOptions>>();
        monitor.CurrentValue.Returns(_ => readOnly);

        await using (var dbContext = new SampleProjectManagementDbContext(options))
        {
            await new ProjectMaintenanceJob(dbContext, monitor, NullLogger<ProjectMaintenanceJob>.Instance)
                .RecalculateOverdueAsync();
        }

        Assert.Equal(ProjectStatus.Active, await StatusAsync(options, projectId, cancellationToken));

        readOnly = new NhReadOnlyModeOptions { Enabled = false };
        await using (var dbContext = new SampleProjectManagementDbContext(options))
        {
            await new ProjectMaintenanceJob(dbContext, monitor, NullLogger<ProjectMaintenanceJob>.Instance)
                .RecalculateOverdueAsync();
        }

        Assert.Equal(ProjectStatus.OnHold, await StatusAsync(options, projectId, cancellationToken));
    }

    private static async Task<ProjectStatus> StatusAsync(
        DbContextOptions<SampleProjectManagementDbContext> options,
        Guid projectId,
        CancellationToken cancellationToken)
    {
        await using var dbContext = new SampleProjectManagementDbContext(options);
        return await dbContext.Projects
            .Where(project => project.Id == projectId)
            .Select(project => project.Status)
            .SingleAsync(cancellationToken);
    }
}
