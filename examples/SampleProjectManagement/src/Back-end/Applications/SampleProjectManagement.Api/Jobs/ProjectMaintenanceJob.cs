using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NewHeap.Platform.AspNet.Common.Models.Options;
using NewHeap.Platform.Common.Utilities;
using SampleProjectManagement.DAL;
using SampleProjectManagement.DAL.Entities;

namespace SampleProjectManagement.Api.Jobs;

public sealed class ProjectMaintenanceJob
{
    private readonly SampleProjectManagementDbContext _dbContext;
    private readonly IOptionsMonitor<NhReadOnlyModeOptions> _readOnlyMode;
    private readonly ILogger<ProjectMaintenanceJob> _logger;

    public ProjectMaintenanceJob(
        SampleProjectManagementDbContext dbContext,
        IOptionsMonitor<NhReadOnlyModeOptions> readOnlyMode,
        ILogger<ProjectMaintenanceJob> logger)
    {
        _dbContext = dbContext;
        _readOnlyMode = readOnlyMode;
        _logger = logger;
    }

    public async Task RecalculateOverdueAsync()
    {
        if (IsReadOnly(nameof(RecalculateOverdueAsync)))
        {
            return;
        }

        using var projectLock = await StringKeyedSemaphore.LockAsync("project-overdue-recalculation");
        // Midnight UTC as a DateTimeOffset: a DateTime would take the host's offset, which PostgreSQL refuses.
        var today = new DateTimeOffset(DateTimeOffset.UtcNow.UtcDateTime.Date, TimeSpan.Zero);
        var affected = await _dbContext.Projects
            .Where(project => project.Status == ProjectStatus.Active)
            .Where(project => project.Deadline < today)
            .ExecuteUpdateAsync(update => update
                .SetProperty(project => project.Status, ProjectStatus.OnHold)
                .SetProperty(project => project.LastModifiedDateTime, DateTimeOffset.UtcNow));

        _logger.LogInformation(
            "Recalculated {AffectedTaskCount} overdue projects",
            affected);
    }

    public async Task DeleteAbandonedDraftsAsync(DateTimeOffset cutoff)
    {
        if (IsReadOnly(nameof(DeleteAbandonedDraftsAsync)))
        {
            return;
        }

        using var projectLock = await StringKeyedSemaphore.LockAsync("project-draft-cleanup");
        var affected = await _dbContext.Projects
            .Where(project => project.Status == ProjectStatus.Draft)
            .Where(project => project.LastModifiedDateTime < cutoff)
            .Where(project => !project.Tasks.Any())
            .ExecuteDeleteAsync();

        _logger.LogInformation(
            "Deleted {AffectedProjectCount} abandoned draft projects",
            affected);
    }

    /// <summary>
    /// SPM-402: a job that writes checks the read-only switch when it runs, so a run that falls in a
    /// maintenance window changes nothing and the next run after the window does the work.
    /// </summary>
    private bool IsReadOnly(string work)
    {
        if (!_readOnlyMode.CurrentValue.Enabled)
        {
            return false;
        }

        _logger.LogInformation("Skipped {Work}: the application is read-only", work);
        return true;
    }
}
