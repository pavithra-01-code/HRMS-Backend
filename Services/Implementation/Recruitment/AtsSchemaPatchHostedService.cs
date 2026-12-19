using Hrms.DBContext;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Recruitment;

public sealed class AtsSchemaPatchHostedService(
    IServiceScopeFactory scopes,
    ILogger<AtsSchemaPatchHostedService> logger,
    IWebHostEnvironment env) : IHostedService
{
    static readonly string[] Scripts =
    [
        "Alter_20261118_AtsModule.sql",
        "Alter_20261118_AtsJobRequisitionFields.sql",
        "Alter_20261118_AtsApplicantFields.sql",
        "Alter_20261119_OfferLetterTemplate.sql",
        "Alter_20261119_JobPostingChannels.sql",
        "Alter_20261119_JobPostingBookmarks.sql"
    ];

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrmsDbContext>();
        foreach (var file in Scripts)
        {
            try
            {
                var path = Path.Combine(env.ContentRootPath, "Support", "Database", file);
                if (!File.Exists(path))
                {
                    logger.LogWarning("ATS schema script missing at {Path}", path);
                    continue;
                }
                var sql = await File.ReadAllTextAsync(path, cancellationToken);
                var batches = sql.Split(["\nGO", "\r\nGO"], StringSplitOptions.RemoveEmptyEntries);
                foreach (var batch in batches)
                {
                    var statement = batch.Trim();
                    if (statement.Length == 0 || statement.StartsWith("--", StringComparison.Ordinal)) continue;
                    await db.Database.ExecuteSqlRawAsync(statement.Replace("{", "{{").Replace("}", "}}"), cancellationToken);
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "ATS schema patch skipped for {File}. Apply Support/Database/{File} manually.", file, file);
            }
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
