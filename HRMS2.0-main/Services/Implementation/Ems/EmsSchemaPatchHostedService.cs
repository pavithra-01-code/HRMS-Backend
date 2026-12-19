using Hrms.DBContext;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Ems;

/// <summary>Creates the ems schema on databases that predate employee monitoring.</summary>
public sealed class EmsSchemaPatchHostedService(
    IServiceScopeFactory scopes,
    ILogger<EmsSchemaPatchHostedService> logger) : IHostedService
{
    const string SchemaPatch = """
        IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = N'ems')
            EXEC(N'CREATE SCHEMA [ems]');
        """;

    const string TablesPatch = """
        IF OBJECT_ID(N'ems.Policy', N'U') IS NULL
        BEGIN
            CREATE TABLE [ems].[Policy] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ems_Policy] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ems_Policy_PublicId] DEFAULT (NEWID()),
                [CompanyId] bigint NOT NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_ems_Policy_IsDeleted] DEFAULT (0),
                [Enabled] bit NOT NULL CONSTRAINT [DF_ems_Policy_Enabled] DEFAULT (1),
                [SelfView] bit NOT NULL CONSTRAINT [DF_ems_Policy_SelfView] DEFAULT (1),
                [BlurScreenshots] bit NOT NULL CONSTRAINT [DF_ems_Policy_BlurScreenshots] DEFAULT (1),
                [TrackWeekends] bit NOT NULL CONSTRAINT [DF_ems_Policy_TrackWeekends] DEFAULT (0),
                [RetentionDays] int NOT NULL CONSTRAINT [DF_ems_Policy_RetentionDays] DEFAULT (30),
                [IdleThresholdSeconds] int NOT NULL CONSTRAINT [DF_ems_Policy_IdleThresholdSeconds] DEFAULT (300),
                [ScreenshotIntervalSeconds] int NOT NULL CONSTRAINT [DF_ems_Policy_ScreenshotIntervalSeconds] DEFAULT (120),
                [WorkdayStartMinutes] int NOT NULL CONSTRAINT [DF_ems_Policy_WorkdayStartMinutes] DEFAULT (540),
                [WorkdayEndMinutes] int NOT NULL CONSTRAINT [DF_ems_Policy_WorkdayEndMinutes] DEFAULT (1080),
                [NoticeText] nvarchar(1000) NULL,
                [EnrollmentKey] nvarchar(64) NOT NULL,
                [CreatedDate] datetime2 NOT NULL CONSTRAINT [DF_ems_Policy_CreatedDate] DEFAULT (SYSUTCDATETIME()),
                [ModifiedDate] datetime2 NULL
            );
            CREATE UNIQUE INDEX [UX_ems_Policy_Company] ON [ems].[Policy] ([CompanyId]) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'ems.MenuGrant', N'U') IS NULL
        BEGIN
            CREATE TABLE [ems].[MenuGrant] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ems_MenuGrant] PRIMARY KEY,
                [CompanyId] bigint NOT NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_ems_MenuGrant_IsDeleted] DEFAULT (0),
                [RoleKey] nvarchar(40) NOT NULL,
                [MenuKey] nvarchar(40) NOT NULL,
                [IsEnabled] bit NOT NULL,
                [CreatedDate] datetime2 NOT NULL CONSTRAINT [DF_ems_MenuGrant_CreatedDate] DEFAULT (SYSUTCDATETIME())
            );
            CREATE UNIQUE INDEX [UX_ems_MenuGrant_RoleMenu] ON [ems].[MenuGrant] ([CompanyId], [RoleKey], [MenuKey]) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'ems.Device', N'U') IS NULL
        BEGIN
            CREATE TABLE [ems].[Device] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ems_Device] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ems_Device_PublicId] DEFAULT (NEWID()),
                [CompanyId] bigint NOT NULL,
                [EmployeeId] bigint NOT NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_ems_Device_IsDeleted] DEFAULT (0),
                [MachineName] nvarchar(100) NOT NULL,
                [AgentVersion] nvarchar(40) NULL,
                [LastHeartbeatUtc] datetime2 NULL,
                [IsAuthorized] bit NOT NULL CONSTRAINT [DF_ems_Device_IsAuthorized] DEFAULT (1),
                [CreatedDate] datetime2 NOT NULL CONSTRAINT [DF_ems_Device_CreatedDate] DEFAULT (SYSUTCDATETIME())
            );
            CREATE UNIQUE INDEX [UX_ems_Device_Machine] ON [ems].[Device] ([CompanyId], [EmployeeId], [MachineName]) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'ems.ActivityMinute', N'U') IS NULL
        BEGIN
            CREATE TABLE [ems].[ActivityMinute] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ems_ActivityMinute] PRIMARY KEY,
                [CompanyId] bigint NOT NULL,
                [EmployeeId] bigint NOT NULL,
                [DeviceId] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_ems_ActivityMinute_IsDeleted] DEFAULT (0),
                [TimestampUtc] datetime2 NOT NULL,
                [UserActiveSeconds] int NOT NULL,
                [MachineActiveSeconds] int NOT NULL,
                [AppName] nvarchar(150) NULL,
                [Domain] nvarchar(255) NULL,
                [WindowTitle] nvarchar(300) NULL,
                [Category] nvarchar(30) NULL
            );
            CREATE INDEX [IX_ems_ActivityMinute_Employee_Time] ON [ems].[ActivityMinute] ([CompanyId], [EmployeeId], [TimestampUtc]);
        END

        IF OBJECT_ID(N'ems.Screenshot', N'U') IS NULL
        BEGIN
            CREATE TABLE [ems].[Screenshot] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ems_Screenshot] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ems_Screenshot_PublicId] DEFAULT (NEWID()),
                [CompanyId] bigint NOT NULL,
                [EmployeeId] bigint NOT NULL,
                [DeviceId] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_ems_Screenshot_IsDeleted] DEFAULT (0),
                [CapturedAtUtc] datetime2 NOT NULL,
                [RelativePath] nvarchar(500) NOT NULL,
                [Blurred] bit NOT NULL CONSTRAINT [DF_ems_Screenshot_Blurred] DEFAULT (1)
            );
            CREATE UNIQUE INDEX [UX_ems_Screenshot_PublicId] ON [ems].[Screenshot] ([PublicId]);
            CREATE INDEX [IX_ems_Screenshot_Employee_Time] ON [ems].[Screenshot] ([CompanyId], [EmployeeId], [CapturedAtUtc]);
        END

        IF OBJECT_ID(N'ems.ScreenshotView', N'U') IS NULL
        BEGIN
            CREATE TABLE [ems].[ScreenshotView] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ems_ScreenshotView] PRIMARY KEY,
                [CompanyId] bigint NOT NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_ems_ScreenshotView_IsDeleted] DEFAULT (0),
                [ScreenshotId] bigint NOT NULL,
                [ViewerUserId] bigint NOT NULL,
                [ViewedAtUtc] datetime2 NOT NULL
            );
            CREATE INDEX [IX_ems_ScreenshotView_Screenshot] ON [ems].[ScreenshotView] ([ScreenshotId], [ViewedAtUtc]);
        END

        """;

    const string ColumnsPatch = """
        IF COL_LENGTH(N'ems.Device', N'OsVersion') IS NULL
            ALTER TABLE [ems].[Device] ADD [OsVersion] nvarchar(100) NULL;
        IF COL_LENGTH(N'ems.Device', N'LocalIp') IS NULL
            ALTER TABLE [ems].[Device] ADD [LocalIp] nvarchar(45) NULL;
        """;

    const string EmployeeMappingPatch = """
        IF OBJECT_ID(N'ems.EmployeeMapping', N'U') IS NULL
        BEGIN
            CREATE TABLE [ems].[EmployeeMapping] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ems_EmployeeMapping] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ems_EmployeeMapping_PublicId] DEFAULT (NEWID()),
                [CompanyId] bigint NOT NULL,
                [EmployeeId] bigint NOT NULL,
                [EmsEmployeeId] int NOT NULL,
                [EmployeeCode] nvarchar(30) NOT NULL,
                [IsActive] bit NOT NULL CONSTRAINT [DF_ems_EmployeeMapping_IsActive] DEFAULT (1),
                [CreatedDate] datetime2 NOT NULL CONSTRAINT [DF_ems_EmployeeMapping_CreatedDate] DEFAULT (SYSUTCDATETIME()),
                [ModifiedDate] datetime2 NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_ems_EmployeeMapping_IsDeleted] DEFAULT (0)
            );
            CREATE UNIQUE INDEX [UX_ems_EmployeeMapping_CompanyEmployee]
                ON [ems].[EmployeeMapping] ([CompanyId], [EmployeeId])
                WHERE [IsActive] = 1 AND [IsDeleted] = 0;
            CREATE UNIQUE INDEX [UX_ems_EmployeeMapping_CompanyEmsEmployee]
                ON [ems].[EmployeeMapping] ([CompanyId], [EmsEmployeeId])
                WHERE [IsActive] = 1 AND [IsDeleted] = 0;
        END
        """;

    const string TablesPatchTail = """
        IF OBJECT_ID(N'ems.Category', N'U') IS NULL
        BEGIN
            CREATE TABLE [ems].[Category] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ems_Category] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ems_Category_PublicId] DEFAULT (NEWID()),
                [CompanyId] bigint NOT NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_ems_Category_IsDeleted] DEFAULT (0),
                [Kind] nvarchar(10) NOT NULL,
                [Pattern] nvarchar(200) NOT NULL,
                [Category] nvarchar(30) NOT NULL,
                [Weight] decimal(4,2) NOT NULL,
                [CreatedDate] datetime2 NOT NULL CONSTRAINT [DF_ems_Category_CreatedDate] DEFAULT (SYSUTCDATETIME())
            );
            CREATE INDEX [IX_ems_Category_Company] ON [ems].[Category] ([CompanyId]);
        END
        """;

    const string EmployeeAccessPatch = """
        IF OBJECT_ID(N'ems.EmployeeAccess', N'U') IS NULL
        BEGIN
            CREATE TABLE [ems].[EmployeeAccess] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ems_EmployeeAccess] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ems_EmployeeAccess_PublicId] DEFAULT (NEWID()),
                [CompanyId] bigint NOT NULL,
                [EmployeeId] bigint NOT NULL,
                [AccessMode] tinyint NOT NULL CONSTRAINT [DF_ems_EmployeeAccess_AccessMode] DEFAULT (0),
                [LastTicketPrefix] nvarchar(16) NULL,
                [LastTicketExpiresAtUtc] datetime2 NULL,
                [LastTicketGeneratedAtUtc] datetime2 NULL,
                [LastTicketGeneratedByUserId] bigint NULL,
                [ModifiedByUserId] bigint NULL,
                [CreatedDate] datetime2 NOT NULL CONSTRAINT [DF_ems_EmployeeAccess_CreatedDate] DEFAULT (SYSUTCDATETIME()),
                [ModifiedDate] datetime2 NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_ems_EmployeeAccess_IsDeleted] DEFAULT (0)
            );
            CREATE UNIQUE INDEX [UX_ems_EmployeeAccess_CompanyEmployee]
                ON [ems].[EmployeeAccess] ([CompanyId], [EmployeeId])
                WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'ems.DepartmentAccess', N'U') IS NULL
        BEGIN
            CREATE TABLE [ems].[DepartmentAccess] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ems_DepartmentAccess] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ems_DepartmentAccess_PublicId] DEFAULT (NEWID()),
                [CompanyId] bigint NOT NULL,
                [DepartmentId] bigint NOT NULL,
                [IsEnabled] bit NOT NULL CONSTRAINT [DF_ems_DepartmentAccess_IsEnabled] DEFAULT (0),
                [ModifiedByUserId] bigint NULL,
                [CreatedDate] datetime2 NOT NULL CONSTRAINT [DF_ems_DepartmentAccess_CreatedDate] DEFAULT (SYSUTCDATETIME()),
                [ModifiedDate] datetime2 NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_ems_DepartmentAccess_IsDeleted] DEFAULT (0)
            );
            CREATE UNIQUE INDEX [UX_ems_DepartmentAccess_CompanyDepartment]
                ON [ems].[DepartmentAccess] ([CompanyId], [DepartmentId])
                WHERE [IsDeleted] = 0;
        END
        """;

    // Split into separate batches: SQL Server compiles CREATE INDEX against new ALTER columns
    // in the same batch and fails with "Invalid column name".

    const string AgentPolicyPatch = """
        IF COL_LENGTH(N'ems.Policy', N'ScreenshotIntervalSeconds') IS NOT NULL
        BEGIN
            UPDATE [ems].[Policy]
            SET [ScreenshotIntervalSeconds] = 300
            WHERE [IsDeleted] = 0 AND [ScreenshotIntervalSeconds] = 120;
        END
        IF COL_LENGTH(N'ems.Policy', N'ScreenshotsPerInterval') IS NULL
            ALTER TABLE [ems].[Policy] ADD [ScreenshotsPerInterval] int NOT NULL
                CONSTRAINT [DF_ems_Policy_ScreenshotsPerInterval] DEFAULT (5);
        """;

    const string AgentVisibilityPatch = """
        IF OBJECT_ID(N'ems.VisibilityGrant', N'U') IS NULL
        BEGIN
            CREATE TABLE [ems].[VisibilityGrant] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ems_VisibilityGrant] PRIMARY KEY,
                [CompanyId] bigint NOT NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_ems_VisibilityGrant_IsDeleted] DEFAULT (0),
                [RoleKey] nvarchar(40) NOT NULL,
                [FeatureKey] nvarchar(40) NOT NULL,
                [IsEnabled] bit NOT NULL CONSTRAINT [DF_ems_VisibilityGrant_IsEnabled] DEFAULT (1),
                [CreatedDate] datetime2 NOT NULL CONSTRAINT [DF_ems_VisibilityGrant_CreatedDate] DEFAULT (SYSUTCDATETIME()),
                [ModifiedDate] datetime2 NULL
            );
            CREATE UNIQUE INDEX [UX_ems_VisibilityGrant_CompanyRoleFeature]
                ON [ems].[VisibilityGrant] ([CompanyId], [RoleKey], [FeatureKey])
                WHERE [IsDeleted] = 0;
        END
        """;

    const string AgentDeviceColumnsPatch = """
        IF COL_LENGTH(N'ems.Device', N'MacAddress') IS NULL
            ALTER TABLE [ems].[Device] ADD [MacAddress] nvarchar(17) NULL;
        IF COL_LENGTH(N'ems.Device', N'ApiKeyHash') IS NULL
            ALTER TABLE [ems].[Device] ADD [ApiKeyHash] nvarchar(500) NULL;
        IF COL_LENGTH(N'ems.Device', N'ApiKeyPrefix') IS NULL
            ALTER TABLE [ems].[Device] ADD [ApiKeyPrefix] nvarchar(16) NULL;
        IF COL_LENGTH(N'ems.Device', N'PublicIp') IS NULL
            ALTER TABLE [ems].[Device] ADD [PublicIp] nvarchar(45) NULL;
        IF COL_LENGTH(N'ems.Device', N'BlurScreenshots') IS NULL
            ALTER TABLE [ems].[Device] ADD [BlurScreenshots] bit NOT NULL CONSTRAINT [DF_ems_Device_BlurScreenshots] DEFAULT (1);
        IF COL_LENGTH(N'ems.Device', N'CaptureProfile') IS NULL
            ALTER TABLE [ems].[Device] ADD [CaptureProfile] nvarchar(30) NOT NULL CONSTRAINT [DF_ems_Device_CaptureProfile] DEFAULT (N'Normal');
        IF COL_LENGTH(N'ems.Device', N'AllMacAddressesJson') IS NULL
            ALTER TABLE [ems].[Device] ADD [AllMacAddressesJson] nvarchar(max) NULL;
        IF COL_LENGTH(N'ems.Device', N'IsPrimary') IS NULL
            ALTER TABLE [ems].[Device] ADD [IsPrimary] bit NOT NULL CONSTRAINT [DF_ems_Device_IsPrimary] DEFAULT (1);
        IF COL_LENGTH(N'ems.Device', N'IsActive') IS NULL
            ALTER TABLE [ems].[Device] ADD [IsActive] bit NOT NULL CONSTRAINT [DF_ems_Device_IsActive] DEFAULT (1);
        IF COL_LENGTH(N'ems.Device', N'ReplacedByDeviceId') IS NULL
            ALTER TABLE [ems].[Device] ADD [ReplacedByDeviceId] bigint NULL;
        IF COL_LENGTH(N'ems.Device', N'FirstRegisteredUtc') IS NULL
            ALTER TABLE [ems].[Device] ADD [FirstRegisteredUtc] datetime2 NULL;
        """;

    const string AgentScreenshotColumnsPatch = """
        IF COL_LENGTH(N'ems.Screenshot', N'FileSizeBytes') IS NULL
            ALTER TABLE [ems].[Screenshot] ADD [FileSizeBytes] int NULL;
        IF COL_LENGTH(N'ems.Screenshot', N'ResolutionWidth') IS NULL
            ALTER TABLE [ems].[Screenshot] ADD [ResolutionWidth] smallint NULL;
        IF COL_LENGTH(N'ems.Screenshot', N'ResolutionHeight') IS NULL
            ALTER TABLE [ems].[Screenshot] ADD [ResolutionHeight] smallint NULL;
        IF COL_LENGTH(N'ems.Screenshot', N'ClientRecordId') IS NULL
            ALTER TABLE [ems].[Screenshot] ADD [ClientRecordId] nvarchar(64) NULL;
        IF COL_LENGTH(N'ems.Screenshot', N'IsOfflineBuffered') IS NULL
            ALTER TABLE [ems].[Screenshot] ADD [IsOfflineBuffered] bit NOT NULL CONSTRAINT [DF_ems_Screenshot_IsOfflineBuffered] DEFAULT (0);
        IF COL_LENGTH(N'ems.Screenshot', N'CaptureIntervalSeconds') IS NULL
            ALTER TABLE [ems].[Screenshot] ADD [CaptureIntervalSeconds] smallint NULL;
        """;

    const string AgentEnrollmentTicketPatch = """
        IF OBJECT_ID(N'ems.EnrollmentTicket', N'U') IS NULL
        BEGIN
            CREATE TABLE [ems].[EnrollmentTicket] (
                [TicketId] uniqueidentifier NOT NULL CONSTRAINT [PK_ems_EnrollmentTicket] PRIMARY KEY,
                [CompanyId] bigint NOT NULL,
                [EmployeeId] bigint NOT NULL,
                [EmployeeCode] nvarchar(30) NOT NULL,
                [FullName] nvarchar(200) NOT NULL,
                [Department] nvarchar(100) NULL,
                [Designation] nvarchar(100) NULL,
                [Location] nvarchar(100) NULL,
                [TokenHash] nvarchar(500) NOT NULL,
                [TokenPrefix] nvarchar(16) NOT NULL,
                [ExpiresAtUtc] datetime2 NOT NULL,
                [UsedAtUtc] datetime2 NULL,
                [UsedByDeviceId] bigint NULL,
                [IsRevoked] bit NOT NULL CONSTRAINT [DF_ems_EnrollmentTicket_IsRevoked] DEFAULT (0),
                [CreatedAtUtc] datetime2 NOT NULL CONSTRAINT [DF_ems_EnrollmentTicket_CreatedAtUtc] DEFAULT (SYSUTCDATETIME()),
                [CreatedByUserId] bigint NULL
            );
            CREATE INDEX [IX_ems_EnrollmentTicket_Prefix]
                ON [ems].[EnrollmentTicket] ([TokenPrefix]) WHERE [UsedAtUtc] IS NULL AND [IsRevoked] = 0;
        END
        """;

    const string AgentActivityMetricPatch = """
        IF OBJECT_ID(N'ems.ActivityMetric', N'U') IS NULL
        BEGIN
            CREATE TABLE [ems].[ActivityMetric] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ems_ActivityMetric] PRIMARY KEY,
                [CompanyId] bigint NOT NULL,
                [EmployeeId] bigint NOT NULL,
                [DeviceId] bigint NOT NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_ems_ActivityMetric_IsDeleted] DEFAULT (0),
                [TimestampUtc] datetime2 NOT NULL,
                [LocalIp] nvarchar(45) NULL,
                [PublicIp] nvarchar(45) NULL,
                [SessionState] nvarchar(40) NOT NULL CONSTRAINT [DF_ems_ActivityMetric_SessionState] DEFAULT (N'ACTIVE_UNLOCKED'),
                [MachineActiveSeconds] tinyint NOT NULL CONSTRAINT [DF_ems_ActivityMetric_Machine] DEFAULT (0),
                [UserActiveSeconds] tinyint NOT NULL CONSTRAINT [DF_ems_ActivityMetric_User] DEFAULT (0),
                [AppName] nvarchar(150) NULL,
                [WindowTitle] nvarchar(500) NULL,
                [BrowserName] nvarchar(50) NULL,
                [RawUrl] nvarchar(2048) NULL,
                [Domain] nvarchar(255) NULL,
                [Category] nvarchar(30) NULL,
                [IsOfflineBuffered] bit NOT NULL CONSTRAINT [DF_ems_ActivityMetric_Offline] DEFAULT (0),
                [ClientRecordId] nvarchar(64) NULL,
                [MouseEventDeltas] int NOT NULL CONSTRAINT [DF_ems_ActivityMetric_Mouse] DEFAULT (0),
                [KeyboardEventCount] int NOT NULL CONSTRAINT [DF_ems_ActivityMetric_Keyboard] DEFAULT (0),
                [ProductivityWeight] decimal(4,2) NOT NULL CONSTRAINT [DF_ems_ActivityMetric_Weight] DEFAULT (0.50)
            );
            CREATE INDEX [IX_ems_ActivityMetric_CompanyEmployeeTime]
                ON [ems].[ActivityMetric] ([CompanyId], [EmployeeId], [TimestampUtc]) WHERE [IsDeleted] = 0;
            CREATE UNIQUE INDEX [UX_ems_ActivityMetric_ClientRecord]
                ON [ems].[ActivityMetric] ([ClientRecordId]) WHERE [ClientRecordId] IS NOT NULL AND [IsDeleted] = 0;
        END
        """;

    const string AgentDailySummaryPatch = """
        IF OBJECT_ID(N'ems.DailySummary', N'U') IS NULL
        BEGIN
            CREATE TABLE [ems].[DailySummary] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ems_DailySummary] PRIMARY KEY,
                [CompanyId] bigint NOT NULL,
                [EmployeeId] bigint NOT NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_ems_DailySummary_IsDeleted] DEFAULT (0),
                [WorkDate] date NOT NULL,
                [ActiveSeconds] int NOT NULL CONSTRAINT [DF_ems_DailySummary_Active] DEFAULT (0),
                [IdleSeconds] int NOT NULL CONSTRAINT [DF_ems_DailySummary_Idle] DEFAULT (0),
                [ProductiveSeconds] int NOT NULL CONSTRAINT [DF_ems_DailySummary_Productive] DEFAULT (0),
                [ScreenshotCount] int NOT NULL CONSTRAINT [DF_ems_DailySummary_Shots] DEFAULT (0),
                [TopAppName] nvarchar(150) NULL,
                [ComputedAtUtc] datetime2 NOT NULL
            );
            CREATE UNIQUE INDEX [UX_ems_DailySummary_CompanyEmployeeDate]
                ON [ems].[DailySummary] ([CompanyId], [EmployeeId], [WorkDate]) WHERE [IsDeleted] = 0;
        END
        """;

    const string AgentIndexesPatch = """
        IF COL_LENGTH(N'ems.Device', N'MacAddress') IS NOT NULL
           AND COL_LENGTH(N'ems.Device', N'IsActive') IS NOT NULL
           AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ems_Device_CompanyMac' AND object_id = OBJECT_ID(N'ems.Device'))
        BEGIN
            CREATE UNIQUE INDEX [UX_ems_Device_CompanyMac]
                ON [ems].[Device] ([CompanyId], [MacAddress])
                WHERE [MacAddress] IS NOT NULL AND [IsDeleted] = 0 AND [IsActive] = 1;
        END

        IF COL_LENGTH(N'ems.Screenshot', N'ClientRecordId') IS NOT NULL
           AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ems_Screenshot_ClientRecord' AND object_id = OBJECT_ID(N'ems.Screenshot'))
        BEGIN
            CREATE UNIQUE INDEX [UX_ems_Screenshot_ClientRecord]
                ON [ems].[Screenshot] ([ClientRecordId])
                WHERE [ClientRecordId] IS NOT NULL AND [IsDeleted] = 0;
        END
        """;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<HrmsDbContext>();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(120));
            if (!await db.Database.CanConnectAsync(timeout.Token))
            {
                logger.LogWarning("EMS schema patch skipped: database is not reachable.");
                return;
            }

            await db.Database.ExecuteSqlRawAsync(SchemaPatch, timeout.Token);
            await db.Database.ExecuteSqlRawAsync(TablesPatch, timeout.Token);
            await db.Database.ExecuteSqlRawAsync(TablesPatchTail, timeout.Token);
            await db.Database.ExecuteSqlRawAsync(ColumnsPatch, timeout.Token);
            await db.Database.ExecuteSqlRawAsync(EmployeeMappingPatch, timeout.Token);
            await db.Database.ExecuteSqlRawAsync(EmployeeAccessPatch, timeout.Token);
            await db.Database.ExecuteSqlRawAsync(AgentPolicyPatch, timeout.Token);
            await db.Database.ExecuteSqlRawAsync(AgentVisibilityPatch, timeout.Token);
            await db.Database.ExecuteSqlRawAsync(AgentDeviceColumnsPatch, timeout.Token);
            await db.Database.ExecuteSqlRawAsync(AgentScreenshotColumnsPatch, timeout.Token);
            await db.Database.ExecuteSqlRawAsync(AgentEnrollmentTicketPatch, timeout.Token);
            await db.Database.ExecuteSqlRawAsync(AgentActivityMetricPatch, timeout.Token);
            await db.Database.ExecuteSqlRawAsync(AgentDailySummaryPatch, timeout.Token);
            await db.Database.ExecuteSqlRawAsync(AgentIndexesPatch, timeout.Token);
            logger.LogInformation("EMS schema patch applied.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "EMS schema patch failed.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
