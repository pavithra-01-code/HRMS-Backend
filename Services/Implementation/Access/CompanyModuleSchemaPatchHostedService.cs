#nullable enable
using Hrms.DBContext;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Access;

/// <summary>Idempotent startup patch: creates [sec].[CompanyModuleSetting] if it is missing. Additive only.</summary>
public sealed class CompanyModuleSchemaPatchHostedService(
    IServiceScopeFactory scopes,
    ILogger<CompanyModuleSchemaPatchHostedService> logger) : IHostedService
{
    const string Sql = """
        IF OBJECT_ID(N'sec.CompanyModuleSetting', N'U') IS NULL
        BEGIN
            CREATE TABLE [sec].[CompanyModuleSetting] (
                [Id] bigint IDENTITY(1,1) NOT NULL PRIMARY KEY,
                [CompanyId] bigint NOT NULL,
                [ModuleKey] nvarchar(64) NOT NULL,
                [IsEnabled] bit NOT NULL CONSTRAINT [DF_sec_CompanyModuleSetting_IsEnabled] DEFAULT 1,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_sec_CompanyModuleSetting_Created] DEFAULT SYSUTCDATETIME(),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL
            );
            CREATE UNIQUE INDEX [UX_sec_CompanyModuleSetting_Company_Key]
                ON [sec].[CompanyModuleSetting]([CompanyId], [ModuleKey]);
        END
        """;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<HrmsDbContext>();
            await db.Database.ExecuteSqlRawAsync(Sql, cancellationToken);
            logger.LogInformation("Company module settings schema patch applied.");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Company module settings schema patch failed.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
