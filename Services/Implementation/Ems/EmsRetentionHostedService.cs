using Hrms.DBContext;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Ems;

/// <summary>
/// Nightly: build ems.DailySummary from ActivityMetric and prune screenshots older than policy retention.
/// Does not touch EMS Master — only HRMS-native data.
/// </summary>
public sealed class EmsRetentionHostedService(
    IServiceScopeFactory scopes,
    ILogger<EmsRetentionHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Stagger startup so schema patch can finish first.
        try { await Task.Delay(TimeSpan.FromMinutes(2), stoppingToken); }
        catch (OperationCanceledException) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "EMS retention/summary job failed.");
            }

            try { await Task.Delay(TimeSpan.FromHours(24), stoppingToken); }
            catch (OperationCanceledException) { return; }
        }
    }

    async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrmsDbContext>();
        var store = scope.ServiceProvider.GetRequiredService<EmsScreenshotFileStore>();

        var policies = await db.EmsPolicies.IgnoreQueryFilters().AsNoTracking()
            .Where(p => !p.IsDeleted && p.Enabled)
            .ToListAsync(cancellationToken);

        foreach (var policy in policies)
        {
            var workDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));
            var dayStart = DateTime.SpecifyKind(workDate.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
            var dayEnd = dayStart.AddDays(1);

            var metrics = await db.EmsActivityMetrics.IgnoreQueryFilters().AsNoTracking()
                .Where(m => m.CompanyId == policy.CompanyId
                    && !m.IsDeleted
                    && m.TimestampUtc >= dayStart
                    && m.TimestampUtc < dayEnd)
                .ToListAsync(cancellationToken);

            var byEmployee = metrics.GroupBy(m => m.EmployeeId);
            foreach (var group in byEmployee)
            {
                var active = group.Sum(m => (int)m.UserActiveSeconds);
                var machine = group.Sum(m => (int)m.MachineActiveSeconds);
                var idle = Math.Max(0, machine - active);
                var productive = group
                    .Where(m => string.Equals(m.Category, "Productive", StringComparison.OrdinalIgnoreCase))
                    .Sum(m => (int)m.UserActiveSeconds);
                var topApp = group
                    .Where(m => !string.IsNullOrWhiteSpace(m.AppName))
                    .GroupBy(m => m.AppName!)
                    .OrderByDescending(g => g.Sum(x => (int)x.UserActiveSeconds))
                    .Select(g => g.Key)
                    .FirstOrDefault();
                var shotCount = await db.EmsScreenshots.IgnoreQueryFilters().AsNoTracking()
                    .CountAsync(s => s.CompanyId == policy.CompanyId
                        && s.EmployeeId == group.Key
                        && !s.IsDeleted
                        && s.CapturedAtUtc >= dayStart
                        && s.CapturedAtUtc < dayEnd, cancellationToken);

                var existing = await db.EmsDailySummaries.IgnoreQueryFilters()
                    .FirstOrDefaultAsync(s => s.CompanyId == policy.CompanyId
                        && s.EmployeeId == group.Key
                        && s.WorkDate == workDate
                        && !s.IsDeleted, cancellationToken);
                if (existing is null)
                {
                    db.EmsDailySummaries.Add(new Entities.EmsDailySummary
                    {
                        CompanyId = policy.CompanyId,
                        EmployeeId = group.Key,
                        WorkDate = workDate,
                        ActiveSeconds = active,
                        IdleSeconds = idle,
                        ProductiveSeconds = productive,
                        ScreenshotCount = shotCount,
                        TopAppName = topApp,
                        ComputedAtUtc = DateTime.UtcNow,
                    });
                }
                else
                {
                    existing.ActiveSeconds = active;
                    existing.IdleSeconds = idle;
                    existing.ProductiveSeconds = productive;
                    existing.ScreenshotCount = shotCount;
                    existing.TopAppName = topApp;
                    existing.ComputedAtUtc = DateTime.UtcNow;
                }
            }

            var retentionDays = Math.Clamp(policy.RetentionDays <= 0 ? 30 : policy.RetentionDays, 1, 3650);
            var cutoff = DateTime.UtcNow.AddDays(-retentionDays);
            var stale = await db.EmsScreenshots.IgnoreQueryFilters()
                .Where(s => s.CompanyId == policy.CompanyId && !s.IsDeleted && s.CapturedAtUtc < cutoff)
                .Take(500)
                .ToListAsync(cancellationToken);

            foreach (var shot in stale)
            {
                try
                {
                    var file = store.Open(shot.RelativePath);
                    if (file is not null && File.Exists(file.FullPath))
                        File.Delete(file.FullPath);
                }
                catch
                {
                    // Best-effort delete.
                }

                shot.IsDeleted = true;
            }

            await db.SaveChangesAsync(cancellationToken);
            if (stale.Count > 0)
                logger.LogInformation("EMS retention pruned {Count} screenshots for company {CompanyId}.", stale.Count, policy.CompanyId);
        }
    }
}
