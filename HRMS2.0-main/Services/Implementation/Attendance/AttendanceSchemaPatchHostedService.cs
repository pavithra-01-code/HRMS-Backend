using Hrms.DBContext;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Attendance;

/// <summary>Applies idempotent attendance DDL so EF models match older databases (e.g. AllowWebPunch).</summary>
public sealed class AttendanceSchemaPatchHostedService(
    IServiceScopeFactory scopes,
    IHostEnvironment environment,
    ILogger<AttendanceSchemaPatchHostedService> logger) : IHostedService
{
    const string AllowWebPunchPatch = """
        IF COL_LENGTH(N'att.AttendanceRegularization', N'AllowWebPunch') IS NULL
            ALTER TABLE [att].[AttendanceRegularization] ADD [AllowWebPunch] bit NOT NULL
                CONSTRAINT [DF_att_AttendanceRegularization_AllowWebPunch] DEFAULT (0);
        """;

    const string FeaturePackPatch = """
        IF COL_LENGTH(N'lve.LeavePolicy', N'ApprovalJson') IS NULL
            ALTER TABLE [lve].[LeavePolicy] ADD [ApprovalJson] nvarchar(max) NOT NULL
                CONSTRAINT [DF_lve_LeavePolicy_ApprovalJson]
                DEFAULT (N'{"required":true,"managerApproval":true,"hrApproval":false}');

        IF COL_LENGTH(N'lve.LeaveType', N'IsDescriptionMandatory') IS NULL
            ALTER TABLE [lve].[LeaveType] ADD [IsDescriptionMandatory] bit NOT NULL
                CONSTRAINT [DF_lve_LeaveType_IsDescriptionMandatory] DEFAULT (1);
        IF COL_LENGTH(N'lve.LeaveType', N'AdvanceNoticeValue') IS NULL
            ALTER TABLE [lve].[LeaveType] ADD [AdvanceNoticeValue] int NULL;
        IF COL_LENGTH(N'lve.LeaveType', N'AdvanceNoticeUnit') IS NULL
            ALTER TABLE [lve].[LeaveType] ADD [AdvanceNoticeUnit] nvarchar(10) NULL;
        IF COL_LENGTH(N'lve.LeaveType', N'LateSubmissionGraceDays') IS NULL
            ALTER TABLE [lve].[LeaveType] ADD [LateSubmissionGraceDays] int NULL;
        IF COL_LENGTH(N'emp.Employee', N'IsWebCheckIn') IS NULL
            ALTER TABLE [emp].[Employee] ADD [IsWebCheckIn] bit NOT NULL
                CONSTRAINT [DF_emp_Employee_IsWebCheckIn] DEFAULT (0);

        IF OBJECT_ID(N'att.AttendanceRequestSetting', N'U') IS NULL
        BEGIN
            CREATE TABLE [att].[AttendanceRequestSetting] (
                [Id] bigint IDENTITY(1,1) NOT NULL PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_AttendanceRequestSetting_PublicId] DEFAULT (newid()),
                [CompanyId] bigint NOT NULL,
                [RequestType] nvarchar(40) NOT NULL,
                [IsEnabled] bit NOT NULL CONSTRAINT [DF_att_AttendanceRequestSetting_IsEnabled] DEFAULT (1),
                [BeforeValue] int NULL,
                [BeforeUnit] nvarchar(10) NULL,
                [AfterDays] int NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_AttendanceRequestSetting_CreatedDate] DEFAULT (sysutcdatetime()),
                [ModifiedDate] datetime2(3) NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_AttendanceRequestSetting_IsDeleted] DEFAULT (0)
            );
        END

        INSERT INTO [att].[AttendanceRequestSetting] ([CompanyId], [RequestType], [IsEnabled], [CreatedDate])
        SELECT c.[Id], t.[RequestType], 1, SYSUTCDATETIME()
        FROM [org].[Company] c
        CROSS JOIN (VALUES (N'Regularization'), (N'OnDuty'), (N'WorkFromHome'), (N'HourlyPermission')) t([RequestType])
        WHERE c.[IsDeleted] = 0
          AND NOT EXISTS (
              SELECT 1 FROM [att].[AttendanceRequestSetting] s
              WHERE s.[CompanyId] = c.[Id] AND s.[RequestType] = t.[RequestType] AND s.[IsDeleted] = 0);

        IF OBJECT_ID(N'att.VendorPunchQueue', N'U') IS NULL
        BEGIN
            CREATE TABLE [att].[VendorPunchQueue] (
                [Id] bigint IDENTITY(1,1) NOT NULL PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_VendorPunchQueue_PublicId] DEFAULT (newid()),
                [CompanyId] bigint NOT NULL,
                [EmployeeCode] nvarchar(40) NOT NULL,
                [PunchTime] datetime2(3) NOT NULL,
                [PunchType] nvarchar(10) NOT NULL,
                [Status] nvarchar(20) NOT NULL CONSTRAINT [DF_att_VendorPunchQueue_Status] DEFAULT (N'Queued'),
                [Error] nvarchar(400) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_VendorPunchQueue_CreatedDate] DEFAULT (sysutcdatetime()),
                [ProcessedDate] datetime2(3) NULL
            );
        END

        IF OBJECT_ID(N'onb.CandidateScreening', N'U') IS NULL
        BEGIN
            CREATE TABLE [onb].[CandidateScreening] (
                [Id] bigint IDENTITY(1,1) NOT NULL PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_onb_CandidateScreening_PublicId] DEFAULT (newid()),
                [CompanyId] bigint NOT NULL,
                [InvitationId] bigint NOT NULL,
                [CheckType] nvarchar(40) NOT NULL,
                [Status] nvarchar(20) NOT NULL,
                [Summary] nvarchar(1000) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_onb_CandidateScreening_CreatedDate] DEFAULT (sysutcdatetime()),
                [CompletedDate] datetime2(3) NULL
            );
        END

        IF OBJECT_ID(N'emp.WorkforceOperation', N'U') IS NULL
        BEGIN
            CREATE TABLE [emp].[WorkforceOperation] (
                [Id] bigint IDENTITY(1,1) NOT NULL PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_emp_WorkforceOperation_PublicId] DEFAULT (newid()),
                [CompanyId] bigint NOT NULL,
                [EmployeeId] bigint NULL,
                [OperationType] nvarchar(40) NOT NULL,
                [OperationDate] date NOT NULL,
                [Status] nvarchar(20) NOT NULL,
                [Reason] nvarchar(500) NOT NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_emp_WorkforceOperation_CreatedDate] DEFAULT (sysutcdatetime())
            );
        END

        INSERT INTO [emp].[WorkforceOperation] ([CompanyId], [OperationType], [OperationDate], [Status], [Reason], [CreatedDate])
        SELECT c.[Id], N'AttendanceCorrection', CAST(SYSUTCDATETIME() AS date), N'Pending', N'Sample workforce operation from the October pull.', SYSUTCDATETIME()
        FROM [org].[Company] c
        WHERE c.[IsDeleted] = 0
          AND NOT EXISTS (SELECT 1 FROM [emp].[WorkforceOperation] w WHERE w.[CompanyId] = c.[Id]);

        INSERT INTO [att].[VendorPunchQueue] ([CompanyId], [EmployeeCode], [PunchTime], [PunchType], [Status], [CreatedDate])
        SELECT e.[CompanyId], MIN(e.[EmployeeCode]), SYSUTCDATETIME(), N'IN', N'Stored', SYSUTCDATETIME()
        FROM [emp].[Employee] e
        WHERE e.[IsDeleted] = 0
          AND NOT EXISTS (SELECT 1 FROM [att].[VendorPunchQueue] q WHERE q.[CompanyId] = e.[CompanyId])
        GROUP BY e.[CompanyId];
        """;

    const string AttendanceRequestPolicyPatch = """
        IF OBJECT_ID(N'att.AttendanceRequestPolicy', N'U') IS NULL
        BEGIN
            CREATE TABLE [att].[AttendanceRequestPolicy] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_AttendanceRequestPolicy] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_AttendanceRequestPolicy_PublicId] DEFAULT (newid()),
                [CompanyId] bigint NOT NULL,
                [RequestType] nvarchar(40) NOT NULL,
                [Code] nvarchar(40) NOT NULL,
                [Name] nvarchar(150) NOT NULL,
                [Description] nvarchar(1000) NULL,
                [EffectiveFrom] date NOT NULL,
                [EffectiveTo] date NULL,
                [IsDefault] bit NOT NULL CONSTRAINT [DF_att_AttendanceRequestPolicy_IsDefault] DEFAULT (0),
                [IsActive] bit NOT NULL CONSTRAINT [DF_att_AttendanceRequestPolicy_IsActive] DEFAULT (1),
                [RulesJson] nvarchar(max) NOT NULL CONSTRAINT [DF_att_AttendanceRequestPolicy_RulesJson] DEFAULT (N'{{}}'),
                [ReminderJson] nvarchar(max) NOT NULL CONSTRAINT [DF_att_AttendanceRequestPolicy_ReminderJson] DEFAULT (N'{{}}'),
                [ApprovalJson] nvarchar(max) NOT NULL CONSTRAINT [DF_att_AttendanceRequestPolicy_ApprovalJson] DEFAULT (N'{{}}'),
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_AttendanceRequestPolicy_CreatedDate] DEFAULT (sysutcdatetime()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [DeletedDate] datetime2(3) NULL,
                [DeletedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_AttendanceRequestPolicy_IsDeleted] DEFAULT (0),
                CONSTRAINT [UX_att_AttendanceRequestPolicy_PublicId] UNIQUE ([PublicId]),
                CONSTRAINT [UX_att_AttendanceRequestPolicy_Code] UNIQUE ([CompanyId], [RequestType], [Code])
            );
            CREATE INDEX [IX_att_AttendanceRequestPolicy_Company_Type] ON [att].[AttendanceRequestPolicy] ([CompanyId], [RequestType], [IsActive]);
        END

        IF OBJECT_ID(N'att.AttendanceRequestPolicyAssignment', N'U') IS NULL
        BEGIN
            CREATE TABLE [att].[AttendanceRequestPolicyAssignment] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_AttendanceRequestPolicyAssignment] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_AttendanceRequestPolicyAssignment_PublicId] DEFAULT (newid()),
                [CompanyId] bigint NOT NULL,
                [AttendanceRequestPolicyId] bigint NOT NULL,
                [TargetType] nvarchar(30) NOT NULL,
                [DepartmentId] bigint NULL,
                [DesignationId] bigint NULL,
                [EmployeeId] bigint NULL,
                [EmploymentType] nvarchar(50) NULL,
                [Priority] int NOT NULL CONSTRAINT [DF_att_AttendanceRequestPolicyAssignment_Priority] DEFAULT (40),
                [IsActive] bit NOT NULL CONSTRAINT [DF_att_AttendanceRequestPolicyAssignment_IsActive] DEFAULT (1),
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_AttendanceRequestPolicyAssignment_CreatedDate] DEFAULT (sysutcdatetime()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [DeletedDate] datetime2(3) NULL,
                [DeletedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_AttendanceRequestPolicyAssignment_IsDeleted] DEFAULT (0),
                CONSTRAINT [UX_att_AttendanceRequestPolicyAssignment_PublicId] UNIQUE ([PublicId]),
                CONSTRAINT [FK_att_AttendanceRequestPolicyAssignment_Policy]
                    FOREIGN KEY ([AttendanceRequestPolicyId]) REFERENCES [att].[AttendanceRequestPolicy]([Id])
            );
            CREATE INDEX [IX_att_AttendanceRequestPolicyAssignment_PolicyId]
                ON [att].[AttendanceRequestPolicyAssignment] ([AttendanceRequestPolicyId]);
        END

        IF OBJECT_ID(N'att.AttendanceRequestReminderLog', N'U') IS NULL
        BEGIN
            CREATE TABLE [att].[AttendanceRequestReminderLog] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_AttendanceRequestReminderLog] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_AttendanceRequestReminderLog_PublicId] DEFAULT (newid()),
                [CompanyId] bigint NOT NULL,
                [EmployeeId] bigint NOT NULL,
                [PolicyId] bigint NULL,
                [RequestType] nvarchar(40) NOT NULL,
                [SourceKey] nvarchar(100) NOT NULL,
                [ReminderKey] nvarchar(80) NOT NULL,
                [AttendanceDate] date NULL,
                [ApplicationDeadlineUtc] datetime2(3) NOT NULL,
                [ScheduledForUtc] datetime2(3) NOT NULL,
                [SentAtUtc] datetime2(3) NULL,
                [Channel] nvarchar(30) NOT NULL CONSTRAINT [DF_att_AttendanceRequestReminderLog_Channel] DEFAULT (N'InApp'),
                [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_att_AttendanceRequestReminderLog_Status] DEFAULT (N'Pending'),
                [RetryCount] int NOT NULL CONSTRAINT [DF_att_AttendanceRequestReminderLog_RetryCount] DEFAULT (0),
                [ErrorDetails] nvarchar(1000) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_AttendanceRequestReminderLog_CreatedDate] DEFAULT (sysutcdatetime()),
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_AttendanceRequestReminderLog_IsDeleted] DEFAULT (0),
                CONSTRAINT [UX_att_AttendanceRequestReminderLog_PublicId] UNIQUE ([PublicId]),
                CONSTRAINT [UX_att_AttendanceRequestReminderLog_Idempotent]
                    UNIQUE ([CompanyId], [EmployeeId], [RequestType], [SourceKey], [ReminderKey])
            );
        END
        """;

    const string BreakManagementPatch = """
        IF OBJECT_ID(N'att.ShiftBreakConfiguration', N'U') IS NULL
        BEGIN
            CREATE TABLE [att].[ShiftBreakConfiguration] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_ShiftBreakConfiguration] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_ShiftBreakConfiguration_PublicId] DEFAULT (newid()),
                [CompanyId] bigint NOT NULL,
                [ShiftId] bigint NOT NULL,
                [ConfigurationName] nvarchar(100) NOT NULL CONSTRAINT [DF_att_ShiftBreakConfiguration_ConfigurationName] DEFAULT (N'Default'),
                [BreakName] nvarchar(100) NOT NULL,
                [StartTime] time(0) NOT NULL,
                [EndTime] time(0) NOT NULL,
                [AllowedMinutes] int NOT NULL,
                [GraceMinutes] int NOT NULL CONSTRAINT [DF_att_ShiftBreakConfiguration_GraceMinutes] DEFAULT (0),
                [ApplicableDays] nvarchar(40) NULL,
                [EffectiveFrom] date NOT NULL,
                [EffectiveTo] date NULL,
                [IsActive] bit NOT NULL CONSTRAINT [DF_att_ShiftBreakConfiguration_IsActive] DEFAULT (1),
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_ShiftBreakConfiguration_CreatedDate] DEFAULT (sysutcdatetime()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [DeletedDate] datetime2(3) NULL,
                [DeletedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_ShiftBreakConfiguration_IsDeleted] DEFAULT (0),
                CONSTRAINT [UX_att_ShiftBreakConfiguration_PublicId] UNIQUE ([PublicId]),
                CONSTRAINT [FK_att_ShiftBreakConfiguration_Shift]
                    FOREIGN KEY ([ShiftId]) REFERENCES [att].[Shift]([Id])
            );
            CREATE INDEX [IX_att_ShiftBreakConfiguration_Company_Shift]
                ON [att].[ShiftBreakConfiguration] ([CompanyId], [ShiftId], [IsActive]);
        END

        IF OBJECT_ID(N'att.EmployeeBreakLog', N'U') IS NULL
        BEGIN
            CREATE TABLE [att].[EmployeeBreakLog] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_EmployeeBreakLog] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_EmployeeBreakLog_PublicId] DEFAULT (newid()),
                [CompanyId] bigint NOT NULL,
                [EmployeeId] bigint NOT NULL,
                [ShiftId] bigint NULL,
                [BreakConfigurationId] bigint NOT NULL,
                [AttendanceDate] date NOT NULL,
                [BreakSessionNumber] int NOT NULL CONSTRAINT [DF_att_EmployeeBreakLog_Session] DEFAULT (1),
                [ActualStartUtc] datetime2(3) NOT NULL,
                [ActualEndUtc] datetime2(3) NULL,
                [ActualDurationMinutes] int NULL,
                [IndividualExcessMinutes] int NULL,
                [Status] nvarchar(20) NOT NULL CONSTRAINT [DF_att_EmployeeBreakLog_Status] DEFAULT (N'Active'),
                [EmployeeRemarks] nvarchar(500) NULL,
                [HrRemarks] nvarchar(500) NULL,
                [IdempotencyKey] nvarchar(80) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_EmployeeBreakLog_CreatedDate] DEFAULT (sysutcdatetime()),
                [ModifiedDate] datetime2(3) NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_EmployeeBreakLog_IsDeleted] DEFAULT (0),
                CONSTRAINT [UX_att_EmployeeBreakLog_PublicId] UNIQUE ([PublicId]),
                CONSTRAINT [FK_att_EmployeeBreakLog_Config]
                    FOREIGN KEY ([BreakConfigurationId]) REFERENCES [att].[ShiftBreakConfiguration]([Id])
            );
            CREATE INDEX [IX_att_EmployeeBreakLog_Employee_Date]
                ON [att].[EmployeeBreakLog] ([CompanyId], [EmployeeId], [AttendanceDate]);
            CREATE UNIQUE INDEX [UX_att_EmployeeBreakLog_Idempotency]
                ON [att].[EmployeeBreakLog] ([CompanyId], [EmployeeId], [IdempotencyKey])
                WHERE [IdempotencyKey] IS NOT NULL;
        END

        IF OBJECT_ID(N'att.EmployeeBreakDailySummary', N'U') IS NULL
        BEGIN
            CREATE TABLE [att].[EmployeeBreakDailySummary] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_EmployeeBreakDailySummary] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_EmployeeBreakDailySummary_PublicId] DEFAULT (newid()),
                [CompanyId] bigint NOT NULL,
                [EmployeeId] bigint NOT NULL,
                [ShiftId] bigint NULL,
                [AttendanceDate] date NOT NULL,
                [TotalAllowedMinutes] int NOT NULL CONSTRAINT [DF_att_EmployeeBreakDailySummary_Allowed] DEFAULT (0),
                [TotalActualMinutes] int NOT NULL CONSTRAINT [DF_att_EmployeeBreakDailySummary_Actual] DEFAULT (0),
                [TotalExcessMinutes] int NOT NULL CONSTRAINT [DF_att_EmployeeBreakDailySummary_Excess] DEFAULT (0),
                [ExceededBreakCount] int NOT NULL CONSTRAINT [DF_att_EmployeeBreakDailySummary_Exceeded] DEFAULT (0),
                [IncompleteBreakCount] int NOT NULL CONSTRAINT [DF_att_EmployeeBreakDailySummary_Incomplete] DEFAULT (0),
                [MissingBreakCount] int NOT NULL CONSTRAINT [DF_att_EmployeeBreakDailySummary_Missing] DEFAULT (0),
                [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_att_EmployeeBreakDailySummary_Status] DEFAULT (N'NotRecorded'),
                [ReviewStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_att_EmployeeBreakDailySummary_Review] DEFAULT (N'Open'),
                [EmployeeExplanation] nvarchar(1000) NULL,
                [HrRemarks] nvarchar(1000) NULL,
                [CalculatedAt] datetime2(3) NOT NULL CONSTRAINT [DF_att_EmployeeBreakDailySummary_CalculatedAt] DEFAULT (sysutcdatetime()),
                [ReviewedAt] datetime2(3) NULL,
                [ReviewedBy] bigint NULL,
                CONSTRAINT [UX_att_EmployeeBreakDailySummary_PublicId] UNIQUE ([PublicId]),
                CONSTRAINT [UX_att_EmployeeBreakDailySummary_Employee_Date]
                    UNIQUE ([CompanyId], [EmployeeId], [AttendanceDate])
            );
            CREATE INDEX [IX_att_EmployeeBreakDailySummary_Date]
                ON [att].[EmployeeBreakDailySummary] ([CompanyId], [AttendanceDate], [Status]);
        END
        """;

    const string BreakManagementExtensionsPatch = """
        IF COL_LENGTH(N'att.ShiftBreakConfiguration', N'MaximumMinutes') IS NULL
            ALTER TABLE [att].[ShiftBreakConfiguration] ADD [MaximumMinutes] int NOT NULL
                CONSTRAINT [DF_att_ShiftBreakConfiguration_MaximumMinutes] DEFAULT (0);

        IF COL_LENGTH(N'att.ShiftBreakConfiguration', N'DailyGraceMinutes') IS NULL
            ALTER TABLE [att].[ShiftBreakConfiguration] ADD [DailyGraceMinutes] int NOT NULL
                CONSTRAINT [DF_att_ShiftBreakConfiguration_DailyGraceMinutes] DEFAULT (0);

        IF COL_LENGTH(N'att.ShiftBreakConfiguration', N'GraceMode') IS NULL
            ALTER TABLE [att].[ShiftBreakConfiguration] ADD [GraceMode] nvarchar(20) NOT NULL
                CONSTRAINT [DF_att_ShiftBreakConfiguration_GraceMode] DEFAULT (N'DailyTotal');

        IF COL_LENGTH(N'att.ShiftBreakConfiguration', N'ApplicableDepartmentIds') IS NULL
            ALTER TABLE [att].[ShiftBreakConfiguration] ADD [ApplicableDepartmentIds] nvarchar(2000) NULL;

        IF COL_LENGTH(N'att.EmployeeBreakDailySummary', N'TotalGraceMinutes') IS NULL
            ALTER TABLE [att].[EmployeeBreakDailySummary] ADD [TotalGraceMinutes] int NOT NULL
                CONSTRAINT [DF_att_EmployeeBreakDailySummary_TotalGrace] DEFAULT (0);

        IF COL_LENGTH(N'att.EmployeeBreakDailySummary', N'BeyondGraceMinutes') IS NULL
            ALTER TABLE [att].[EmployeeBreakDailySummary] ADD [BeyondGraceMinutes] int NOT NULL
                CONSTRAINT [DF_att_EmployeeBreakDailySummary_BeyondGrace] DEFAULT (0);
        """;

    // Filtered unique index requires QUOTED_IDENTIFIER ON; create non-filtered objects here.
    // Run Support/Database/Alter_20261113_AttendanceEventNotes.sql for the filtered index if missing.
    const string AttendanceEventNotePatch = """
        IF OBJECT_ID(N'att.AttendanceEventNote', N'U') IS NULL
        BEGIN
            CREATE TABLE [att].[AttendanceEventNote] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_att_AttendanceEventNote] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_att_AttendanceEventNote_PublicId] DEFAULT (newid()),
                [CompanyId] bigint NOT NULL,
                [EmployeeId] bigint NOT NULL,
                [AttendanceDate] date NOT NULL,
                [EventId] uniqueidentifier NOT NULL,
                [AttendanceLogId] bigint NULL,
                [Label] nvarchar(80) NOT NULL CONSTRAINT [DF_att_AttendanceEventNote_Label] DEFAULT (N'Note'),
                [NoteText] nvarchar(500) NOT NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_att_AttendanceEventNote_CreatedDate] DEFAULT (sysutcdatetime()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [DeletedDate] datetime2(3) NULL,
                [DeletedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_att_AttendanceEventNote_IsDeleted] DEFAULT (0),
                CONSTRAINT [UX_att_AttendanceEventNote_PublicId] UNIQUE ([PublicId]),
                CONSTRAINT [FK_att_AttendanceEventNote_AttendanceLog]
                    FOREIGN KEY ([AttendanceLogId]) REFERENCES [att].[AttendanceLog]([Id])
            );
        END

        IF OBJECT_ID(N'att.AttendanceEventNote', N'U') IS NOT NULL
           AND NOT EXISTS (
                SELECT 1 FROM sys.indexes
                WHERE name = N'IX_att_AttendanceEventNote_Employee_Date'
                  AND object_id = OBJECT_ID(N'att.AttendanceEventNote'))
            CREATE INDEX [IX_att_AttendanceEventNote_Employee_Date]
                ON [att].[AttendanceEventNote] ([CompanyId], [EmployeeId], [AttendanceDate]);
        """;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<HrmsDbContext>();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            if (!await db.Database.CanConnectAsync(timeout.Token))
            {
                logger.LogWarning("Attendance schema patch skipped: database is not reachable.");
                return;
            }

            await db.Database.ExecuteSqlRawAsync(AllowWebPunchPatch, timeout.Token);
            await db.Database.ExecuteSqlRawAsync(FeaturePackPatch, timeout.Token);
            await db.Database.ExecuteSqlRawAsync(AttendanceRequestPolicyPatch, timeout.Token);
            await db.Database.ExecuteSqlRawAsync(BreakManagementPatch, timeout.Token);
            await db.Database.ExecuteSqlRawAsync(BreakManagementExtensionsPatch, timeout.Token);
            await db.Database.ExecuteSqlRawAsync(AttendanceEventNotePatch, timeout.Token);
            logger.LogInformation("Attendance schema patch applied (AllowWebPunch, feature pack, request policies, break management, event notes).");

            if (environment.IsDevelopment())
            {
                await RepairApprovedWfhWebPunchFlagsAsync(db, timeout.Token);
                await EnableWebCheckInForLoginEmployeesAsync(db, timeout.Token);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Attendance schema patch failed. Run Support/Database/Alter_20261008_AllowWebPunch.sql manually.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>
    /// uatHRMS may contain WFH rows approved before web punch defaulted on; enable punch for approved WFH covering company today.
    /// </summary>
    static async Task RepairApprovedWfhWebPunchFlagsAsync(HrmsDbContext db, CancellationToken cancellationToken)
    {
        var companies = await db.Companies.AsNoTracking()
            .Where(row => !row.IsDeleted)
            .Select(row => new { row.Id, row.TimeZoneId })
            .ToListAsync(cancellationToken);
        var changed = 0;
        foreach (var company in companies)
        {
            var today = AttendanceLocalCalendar.TodayForCompany(company.TimeZoneId);
            var rows = await db.AttendanceRegularizations
                .Where(row => row.CompanyId == company.Id
                    && !row.IsDeleted
                    && !row.AllowWebPunch
                    && (row.Status == "Approved" || row.Status == "Verified")
                    && row.AttendanceDate <= today
                    && (row.EndDate ?? row.AttendanceDate) >= today)
                .ToListAsync(cancellationToken);
            foreach (var row in rows)
            {
                if (!AttendanceRequestValidation.IsWorkFromHome(row.RegularizationType))
                    continue;
                row.AllowWebPunch = true;
                row.ModifiedDate = DateTime.UtcNow;
                changed++;
            }
        }

        if (changed > 0)
            await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Old HRMS allowed office web punch when Employee.IsWebCheckIn is on.
    /// The new column defaulted to 0, so ESS logins could not check in until HR toggled it.
    /// </summary>
    static async Task EnableWebCheckInForLoginEmployeesAsync(HrmsDbContext db, CancellationToken cancellationToken)
    {
        await db.Database.ExecuteSqlRawAsync(
            """
            UPDATE e
            SET e.IsWebCheckIn = 1
            FROM [emp].[Employee] e
            WHERE e.IsDeleted = 0
              AND e.IsActive = 1
              AND e.IsWebCheckIn = 0
              AND (
                    EXISTS (
                        SELECT 1
                        FROM [sec].[User] u
                        WHERE u.IsDeleted = 0
                          AND (u.EmployeeId = e.Id
                            OR (u.Email IS NOT NULL AND e.WorkEmail IS NOT NULL AND LOWER(u.Email) = LOWER(e.WorkEmail)))
                    )
                 );
            """,
            cancellationToken);
    }
}
