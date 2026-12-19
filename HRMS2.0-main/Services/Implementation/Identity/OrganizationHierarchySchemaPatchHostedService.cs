#nullable enable
using Hrms.DBContext;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Identity;

/// <summary>
/// Additive Option A hierarchy DDL so EF Company.OrganizationGroupId / LegalEntity.CountryRegionId
/// do not break login when the active database has not yet run 900_OrganizationHierarchy.sql.
/// Idempotent; no data backfill (backfill remains Local-only via Support/Database scripts).
/// </summary>
public sealed class OrganizationHierarchySchemaPatchHostedService(
    IServiceScopeFactory scopes,
    ILogger<OrganizationHierarchySchemaPatchHostedService> logger) : IHostedService
{
    const string Patch = """
        SET QUOTED_IDENTIFIER ON;
        SET ANSI_NULLS ON;

        IF OBJECT_ID(N'org.OrganizationGroup', N'U') IS NULL
        BEGIN
            CREATE TABLE [org].[OrganizationGroup]
            (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_org_OrganizationGroup] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_org_OrganizationGroup_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [OrganizationCode] nvarchar(50) NOT NULL,
                [OrganizationName] nvarchar(150) NOT NULL,
                [Description] nvarchar(500) NULL,
                [IsActive] bit NOT NULL CONSTRAINT [DF_org_OrganizationGroup_IsActive] DEFAULT (1),
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_org_OrganizationGroup_IsDeleted] DEFAULT (0),
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_org_OrganizationGroup_CreatedDate] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [DeletedDate] datetime2(3) NULL,
                [DeletedBy] bigint NULL,
                [VersionNo] rowversion NOT NULL
            );
        END

        IF OBJECT_ID(N'org.CountryRegion', N'U') IS NULL
        BEGIN
            CREATE TABLE [org].[CountryRegion]
            (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_org_CountryRegion] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_org_CountryRegion_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [OrganizationGroupId] bigint NOT NULL,
                [RegionCode] nvarchar(50) NOT NULL,
                [CountryName] nvarchar(100) NOT NULL,
                [CountryCode] char(2) NOT NULL,
                [IsActive] bit NOT NULL CONSTRAINT [DF_org_CountryRegion_IsActive] DEFAULT (1),
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_org_CountryRegion_IsDeleted] DEFAULT (0),
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_org_CountryRegion_CreatedDate] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [DeletedDate] datetime2(3) NULL,
                [DeletedBy] bigint NULL,
                [VersionNo] rowversion NOT NULL,
                CONSTRAINT [FK_org_CountryRegion_OrganizationGroup]
                    FOREIGN KEY ([OrganizationGroupId]) REFERENCES [org].[OrganizationGroup]([Id])
            );
        END

        IF COL_LENGTH(N'org.Company', N'OrganizationGroupId') IS NULL
            ALTER TABLE [org].[Company] ADD [OrganizationGroupId] bigint NULL;

        IF COL_LENGTH(N'gp.LegalEntity', N'CountryRegionId') IS NULL
            ALTER TABLE [gp].[LegalEntity] ADD [CountryRegionId] bigint NULL;

        -- Allow blood group "Other" free text on Add Employee / profile.
        IF COL_LENGTH(N'emp.Employee', N'BloodGroup') IS NOT NULL
           AND EXISTS (
                SELECT 1
                FROM sys.columns
                WHERE object_id = OBJECT_ID(N'emp.Employee')
                  AND name = N'BloodGroup'
                  AND max_length < 100)
            ALTER TABLE [emp].[Employee] ALTER COLUMN [BloodGroup] nvarchar(50) NULL;
        """;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<HrmsDbContext>();
            await db.Database.ExecuteSqlRawAsync(Patch, cancellationToken);
            logger.LogInformation("Organization hierarchy schema patch applied (OrganizationGroup/CountryRegion columns).");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Organization hierarchy schema patch failed.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
