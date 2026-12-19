using Hrms.DBContext;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Identity;

/// <summary>
/// Idempotent auth/org columns required for sign-in.
/// Company.CountryCode is applied here in its own batch so login does not depend on the larger payroll patch
/// (SQL Server can fail a multi-statement batch that ALTER+UPDATE the same new column).
/// </summary>
public sealed class AuthSchemaPatchHostedService(
    IServiceScopeFactory scopes,
    ILogger<AuthSchemaPatchHostedService> logger) : IHostedService
{
    const string CompanyCountryCodePatch = """
        IF COL_LENGTH(N'org.Company', N'CountryCode') IS NULL
            ALTER TABLE [org].[Company] ADD [CountryCode] nvarchar(2) NULL;
        IF COL_LENGTH(N'org.Branch', N'CountryCode') IS NULL
            ALTER TABLE [org].[Branch] ADD [CountryCode] nvarchar(2) NULL;
        """;

    const string PasswordResetTokenPatch = """
        IF OBJECT_ID(N'sec.PasswordResetToken', N'U') IS NULL
        BEGIN
            CREATE TABLE [sec].[PasswordResetToken] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_sec_PasswordResetToken] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_sec_PasswordResetToken_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [UserId] bigint NOT NULL,
                [TokenHash] nvarchar(128) NOT NULL,
                [ExpiresAt] datetime2(3) NOT NULL,
                [ConsumedAt] datetime2(3) NULL,
                [RequestedByIp] nvarchar(64) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_sec_PasswordResetToken_CreatedDate] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL
            );
        END

        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_sec_PasswordResetToken_TokenHash' AND object_id = OBJECT_ID(N'sec.PasswordResetToken'))
            CREATE UNIQUE NONCLUSTERED INDEX [UX_sec_PasswordResetToken_TokenHash] ON [sec].[PasswordResetToken] ([TokenHash]);

        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_sec_PasswordResetToken_UserId' AND object_id = OBJECT_ID(N'sec.PasswordResetToken'))
            CREATE NONCLUSTERED INDEX [IX_sec_PasswordResetToken_UserId] ON [sec].[PasswordResetToken] ([CompanyId], [UserId]);
        """;

    const string GlobalIdentityTablesPatch = """
        IF OBJECT_ID(N'sec.GlobalIdentity', N'U') IS NULL
        BEGIN
            CREATE TABLE [sec].[GlobalIdentity] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_sec_GlobalIdentity] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_sec_GlobalIdentity_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [Email] nvarchar(256) NOT NULL,
                [NormalizedEmail] nvarchar(256) NOT NULL,
                [PasswordHash] nvarchar(500) NULL,
                [EmailVerified] bit NOT NULL CONSTRAINT [DF_sec_GlobalIdentity_EmailVerified] DEFAULT (0),
                [IsActive] bit NOT NULL CONSTRAINT [DF_sec_GlobalIdentity_IsActive] DEFAULT (1),
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_sec_GlobalIdentity_CreatedDate] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_sec_GlobalIdentity_IsDeleted] DEFAULT (0)
            );
            CREATE UNIQUE INDEX [UX_sec_GlobalIdentity_PublicId] ON [sec].[GlobalIdentity]([PublicId]);
            CREATE UNIQUE INDEX [UX_sec_GlobalIdentity_NormalizedEmail] ON [sec].[GlobalIdentity]([NormalizedEmail]) WHERE [IsDeleted] = 0;
        END
        IF OBJECT_ID(N'sec.GlobalIdentityUser', N'U') IS NULL
        BEGIN
            CREATE TABLE [sec].[GlobalIdentityUser] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_sec_GlobalIdentityUser] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_sec_GlobalIdentityUser_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [GlobalIdentityId] bigint NOT NULL,
                [UserId] bigint NOT NULL,
                [CompanyId] bigint NOT NULL,
                [LinkStatus] nvarchar(20) NOT NULL CONSTRAINT [DF_sec_GlobalIdentityUser_LinkStatus] DEFAULT (N'Verified'),
                [LinkedAt] datetime2(3) NOT NULL CONSTRAINT [DF_sec_GlobalIdentityUser_LinkedAt] DEFAULT (SYSUTCDATETIME()),
                [LinkedBy] bigint NULL,
                [LinkReason] nvarchar(200) NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_sec_GlobalIdentityUser_IsDeleted] DEFAULT (0)
            );
            CREATE UNIQUE INDEX [UX_sec_GlobalIdentityUser_Identity_User] ON [sec].[GlobalIdentityUser]([GlobalIdentityId], [UserId]) WHERE [IsDeleted] = 0;
            CREATE UNIQUE INDEX [UX_sec_GlobalIdentityUser_UserId] ON [sec].[GlobalIdentityUser]([UserId]) WHERE [IsDeleted] = 0;
        END
        IF OBJECT_ID(N'sec.GlobalIdentityEmployee', N'U') IS NULL
        BEGIN
            CREATE TABLE [sec].[GlobalIdentityEmployee] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_sec_GlobalIdentityEmployee] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_sec_GlobalIdentityEmployee_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [GlobalIdentityId] bigint NOT NULL,
                [EmployeeId] bigint NOT NULL,
                [CompanyId] bigint NOT NULL,
                [LegalEntityId] bigint NULL,
                [CountryCode] nvarchar(2) NULL,
                [LinkStatus] nvarchar(20) NOT NULL CONSTRAINT [DF_sec_GlobalIdentityEmployee_LinkStatus] DEFAULT (N'Verified'),
                [LinkedAt] datetime2(3) NOT NULL CONSTRAINT [DF_sec_GlobalIdentityEmployee_LinkedAt] DEFAULT (SYSUTCDATETIME()),
                [LinkedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_sec_GlobalIdentityEmployee_IsDeleted] DEFAULT (0)
            );
            CREATE UNIQUE INDEX [UX_sec_GlobalIdentityEmployee_Identity_Emp] ON [sec].[GlobalIdentityEmployee]([GlobalIdentityId], [EmployeeId]) WHERE [IsDeleted] = 0;
        END
        IF OBJECT_ID(N'sec.UserEntityAccess', N'U') IS NULL
        BEGIN
            CREATE TABLE [sec].[UserEntityAccess] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_sec_UserEntityAccess] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_sec_UserEntityAccess_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [GlobalIdentityId] bigint NOT NULL,
                [UserId] bigint NOT NULL,
                [CompanyId] bigint NOT NULL,
                [LegalEntityId] bigint NOT NULL,
                [IsActive] bit NOT NULL CONSTRAINT [DF_sec_UserEntityAccess_IsActive] DEFAULT (1),
                [LinkStatus] nvarchar(20) NOT NULL CONSTRAINT [DF_sec_UserEntityAccess_LinkStatus] DEFAULT (N'Verified'),
                [GrantedAt] datetime2(3) NOT NULL CONSTRAINT [DF_sec_UserEntityAccess_GrantedAt] DEFAULT (SYSUTCDATETIME()),
                [GrantedBy] bigint NULL,
                [RevokedAt] datetime2(3) NULL,
                [GrantReason] nvarchar(200) NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_sec_UserEntityAccess_IsDeleted] DEFAULT (0)
            );
            CREATE UNIQUE INDEX [UX_sec_UserEntityAccess_User_LE] ON [sec].[UserEntityAccess]([UserId], [LegalEntityId]) WHERE [IsDeleted] = 0;
            CREATE INDEX [IX_sec_UserEntityAccess_Identity_LE] ON [sec].[UserEntityAccess]([GlobalIdentityId], [LegalEntityId]) WHERE [IsDeleted] = 0;
        END
        """;

    const string EntitySessionColumnsPatch = """
        IF COL_LENGTH(N'sec.UserSession', N'GlobalIdentityId') IS NULL ALTER TABLE [sec].[UserSession] ADD [GlobalIdentityId] bigint NULL;
        IF COL_LENGTH(N'sec.UserSession', N'LegalEntityId') IS NULL ALTER TABLE [sec].[UserSession] ADD [LegalEntityId] bigint NULL;
        IF COL_LENGTH(N'sec.UserSession', N'LegalEntityPublicId') IS NULL ALTER TABLE [sec].[UserSession] ADD [LegalEntityPublicId] uniqueidentifier NULL;
        IF COL_LENGTH(N'sec.UserSession', N'CountryCode') IS NULL ALTER TABLE [sec].[UserSession] ADD [CountryCode] nvarchar(2) NULL;
        IF COL_LENGTH(N'sec.RefreshToken', N'GlobalIdentityId') IS NULL ALTER TABLE [sec].[RefreshToken] ADD [GlobalIdentityId] bigint NULL;
        IF COL_LENGTH(N'sec.RefreshToken', N'LegalEntityId') IS NULL ALTER TABLE [sec].[RefreshToken] ADD [LegalEntityId] bigint NULL;
        IF COL_LENGTH(N'sec.RefreshToken', N'LegalEntityPublicId') IS NULL ALTER TABLE [sec].[RefreshToken] ADD [LegalEntityPublicId] uniqueidentifier NULL;
        IF COL_LENGTH(N'sec.RefreshToken', N'CountryCode') IS NULL ALTER TABLE [sec].[RefreshToken] ADD [CountryCode] nvarchar(2) NULL;
        """;

    const string GlobalIdentityBackfillPatch = """
        SET QUOTED_IDENTIFIER ON;
        SET ANSI_NULLS ON;
        INSERT INTO [sec].[GlobalIdentity] ([PublicId], [Email], [NormalizedEmail], [PasswordHash], [EmailVerified], [IsActive], [CreatedDate], [IsDeleted])
        SELECT NEWID(), u.[Email], u.[NormalizedEmail], u.[PasswordHash], u.[EmailConfirmed], 1, SYSUTCDATETIME(), 0
        FROM [sec].[User] u
        WHERE u.[IsDeleted] = 0
          AND NOT EXISTS (SELECT 1 FROM [sec].[GlobalIdentity] g WHERE g.[NormalizedEmail] = u.[NormalizedEmail] AND g.[IsDeleted] = 0)
          AND NOT EXISTS (SELECT 1 FROM [sec].[GlobalIdentityUser] giu WHERE giu.[UserId] = u.[Id] AND giu.[IsDeleted] = 0);

        INSERT INTO [sec].[GlobalIdentityUser] ([PublicId], [GlobalIdentityId], [UserId], [CompanyId], [LinkStatus], [LinkedAt], [LinkReason], [IsDeleted])
        SELECT NEWID(), g.[Id], u.[Id], u.[CompanyId], N'Verified', SYSUTCDATETIME(), N'1:1 legacy backfill', 0
        FROM [sec].[User] u
        JOIN [sec].[GlobalIdentity] g ON g.[NormalizedEmail] = u.[NormalizedEmail] AND g.[IsDeleted] = 0
        WHERE u.[IsDeleted] = 0
          AND NOT EXISTS (SELECT 1 FROM [sec].[GlobalIdentityUser] giu WHERE giu.[UserId] = u.[Id] AND giu.[IsDeleted] = 0);

        INSERT INTO [sec].[GlobalIdentityEmployee] ([PublicId], [GlobalIdentityId], [EmployeeId], [CompanyId], [LinkStatus], [LinkedAt], [IsDeleted])
        SELECT NEWID(), giu.[GlobalIdentityId], u.[EmployeeId], u.[CompanyId], N'Verified', SYSUTCDATETIME(), 0
        FROM [sec].[User] u
        JOIN [sec].[GlobalIdentityUser] giu ON giu.[UserId] = u.[Id] AND giu.[IsDeleted] = 0 AND giu.[LinkStatus] = N'Verified'
        WHERE u.[IsDeleted] = 0 AND u.[EmployeeId] IS NOT NULL
          AND NOT EXISTS (
              SELECT 1 FROM [sec].[GlobalIdentityEmployee] gie
              WHERE gie.[GlobalIdentityId] = giu.[GlobalIdentityId] AND gie.[EmployeeId] = u.[EmployeeId] AND gie.[IsDeleted] = 0);

        ;WITH SingleLe AS (
            SELECT le.[CompanyId], MIN(le.[Id]) AS LegalEntityId
            FROM [gp].[LegalEntity] le
            WHERE le.[IsDeleted] = 0 AND le.[Status] = N'Active'
            GROUP BY le.[CompanyId]
            HAVING COUNT(*) = 1
        )
        INSERT INTO [sec].[UserEntityAccess]
            ([PublicId], [GlobalIdentityId], [UserId], [CompanyId], [LegalEntityId], [IsActive], [LinkStatus], [GrantedAt], [GrantReason], [IsDeleted])
        SELECT NEWID(), giu.[GlobalIdentityId], u.[Id], u.[CompanyId], s.[LegalEntityId], 1, N'Verified', SYSUTCDATETIME(),
               N'Single-entity company backfill', 0
        FROM [sec].[User] u
        JOIN [sec].[GlobalIdentityUser] giu ON giu.[UserId] = u.[Id] AND giu.[IsDeleted] = 0 AND giu.[LinkStatus] = N'Verified'
        JOIN SingleLe s ON s.[CompanyId] = u.[CompanyId]
        WHERE u.[IsDeleted] = 0
          AND OBJECT_ID(N'sec.UserEntityAccess', N'U') IS NOT NULL
          AND NOT EXISTS (
              SELECT 1 FROM [sec].[UserEntityAccess] a
              WHERE a.[UserId] = u.[Id] AND a.[LegalEntityId] = s.[LegalEntityId] AND a.[IsDeleted] = 0);

        INSERT INTO [sec].[UserEntityAccess]
            ([PublicId], [GlobalIdentityId], [UserId], [CompanyId], [LegalEntityId], [IsActive], [LinkStatus], [GrantedAt], [GrantReason], [IsDeleted])
        SELECT NEWID(), giu.[GlobalIdentityId], giu.[UserId], giu.[CompanyId], gie.[LegalEntityId], 1, N'Verified', SYSUTCDATETIME(),
               N'From GlobalIdentityEmployee mapping', 0
        FROM [sec].[GlobalIdentityEmployee] gie
        JOIN [sec].[GlobalIdentityUser] giu
          ON giu.[GlobalIdentityId] = gie.[GlobalIdentityId]
         AND giu.[CompanyId] = gie.[CompanyId]
         AND giu.[IsDeleted] = 0 AND giu.[LinkStatus] = N'Verified'
        WHERE gie.[IsDeleted] = 0 AND gie.[LinkStatus] = N'Verified' AND gie.[LegalEntityId] IS NOT NULL
          AND OBJECT_ID(N'sec.UserEntityAccess', N'U') IS NOT NULL
          AND NOT EXISTS (
              SELECT 1 FROM [sec].[UserEntityAccess] a
              WHERE a.[UserId] = giu.[UserId] AND a.[LegalEntityId] = gie.[LegalEntityId] AND a.[IsDeleted] = 0);
        """;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<HrmsDbContext>();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
            if (!await db.Database.CanConnectAsync(linked.Token))
            {
                logger.LogWarning("Auth schema patch skipped: database is not reachable.");
                return;
            }

            // Own batches: ADD must commit before any later statement references the column.
            await db.Database.ExecuteSqlRawAsync(CompanyCountryCodePatch, linked.Token);
            await db.Database.ExecuteSqlRawAsync(PasswordResetTokenPatch, linked.Token);
            await db.Database.ExecuteSqlRawAsync(GlobalIdentityTablesPatch, linked.Token);
            await db.Database.ExecuteSqlRawAsync(EntitySessionColumnsPatch, linked.Token);
            await db.Database.ExecuteSqlRawAsync(GlobalIdentityBackfillPatch, linked.Token);
            logger.LogInformation("Auth schema patch applied (CountryCode, PasswordResetToken, GlobalIdentity, entity session).");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Auth schema patch failed.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
