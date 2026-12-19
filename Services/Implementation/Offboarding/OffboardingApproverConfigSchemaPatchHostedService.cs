using Hrms.DBContext;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Offboarding;

public sealed class OffboardingApproverConfigSchemaPatchHostedService(
    IServiceScopeFactory scopes,
    ILogger<OffboardingApproverConfigSchemaPatchHostedService> logger) : IHostedService
{
    static readonly string[] Statements =
    [
        """
        IF OBJECT_ID(N'ofb.OffboardingApproverSettings', N'U') IS NULL
        BEGIN
            CREATE TABLE [ofb].[OffboardingApproverSettings] (
                [Id] bigint IDENTITY(1,1) NOT NULL PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL,
                [CompanyId] bigint NOT NULL,
                [ParallelApprovalEnabled] bit NOT NULL CONSTRAINT [DF_ofb_ApproverSettings_Parallel] DEFAULT 1,
                [ApprovalMode] nvarchar(40) NOT NULL CONSTRAINT [DF_ofb_ApproverSettings_Mode] DEFAULT N'Parallel',
                [DepartmentHeadAssignmentMethod] nvarchar(40) NOT NULL CONSTRAINT [DF_ofb_ApproverSettings_DhMethod] DEFAULT N'DepartmentWise',
                [ReportingManagerMandatory] bit NOT NULL CONSTRAINT [DF_ofb_ApproverSettings_Rm] DEFAULT 1,
                [DepartmentHeadMandatory] bit NOT NULL CONSTRAINT [DF_ofb_ApproverSettings_Dh] DEFAULT 1,
                [HrApprovalMandatory] bit NOT NULL CONSTRAINT [DF_ofb_ApproverSettings_Hr] DEFAULT 1,
                [OverallApprovalRule] nvarchar(40) NOT NULL CONSTRAINT [DF_ofb_ApproverSettings_Overall] DEFAULT N'AllMustApprove',
                [RejectionRule] nvarchar(40) NOT NULL CONSTRAINT [DF_ofb_ApproverSettings_Reject] DEFAULT N'AnyRejectionRejects',
                [ReturnRule] nvarchar(40) NOT NULL CONSTRAINT [DF_ofb_ApproverSettings_Return] DEFAULT N'ReturnForCorrection',
                [DuplicateApproverPolicy] nvarchar(60) NOT NULL CONSTRAINT [DF_ofb_ApproverSettings_Dup] DEFAULT N'RequireDistinctViaReassignment',
                [EnableApprovalReminders] bit NOT NULL CONSTRAINT [DF_ofb_ApproverSettings_Remind] DEFAULT 0,
                [FirstReminderAfterHours] int NOT NULL CONSTRAINT [DF_ofb_ApproverSettings_FirstRemind] DEFAULT 24,
                [RepeatReminderIntervalHours] int NOT NULL CONSTRAINT [DF_ofb_ApproverSettings_RepeatRemind] DEFAULT 48,
                [MaximumReminderCount] int NOT NULL CONSTRAINT [DF_ofb_ApproverSettings_MaxRemind] DEFAULT 3,
                [EscalateToBackup] bit NOT NULL CONSTRAINT [DF_ofb_ApproverSettings_EscBackup] DEFAULT 1,
                [EscalateToHrOrSuperAdmin] bit NOT NULL CONSTRAINT [DF_ofb_ApproverSettings_EscHr] DEFAULT 1,
                [NotifyInApp] bit NOT NULL CONSTRAINT [DF_ofb_ApproverSettings_InApp] DEFAULT 1,
                [NotifyEmail] bit NOT NULL CONSTRAINT [DF_ofb_ApproverSettings_Email] DEFAULT 1,
                [ConfigurationVersion] int NOT NULL CONSTRAINT [DF_ofb_ApproverSettings_Version] DEFAULT 1,
                [CreatedDate] datetime2(3) NOT NULL,
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_ofb_ApproverSettings_Deleted] DEFAULT 0
            );
            CREATE UNIQUE INDEX [UX_ofb_OffboardingApproverSettings_CompanyId]
                ON [ofb].[OffboardingApproverSettings]([CompanyId]) WHERE [IsDeleted] = 0;
        END
        """,
        """
        IF OBJECT_ID(N'ofb.OffboardingDeptHeadMapping', N'U') IS NULL
        BEGIN
            CREATE TABLE [ofb].[OffboardingDeptHeadMapping] (
                [Id] bigint IDENTITY(1,1) NOT NULL PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL,
                [CompanyId] bigint NOT NULL,
                [DepartmentId] bigint NOT NULL,
                [PrimaryApproverEmployeeId] bigint NOT NULL,
                [BackupApproverEmployeeId] bigint NULL,
                [EffectiveFrom] date NOT NULL,
                [EffectiveTo] date NULL,
                [Status] nvarchar(20) NOT NULL CONSTRAINT [DF_ofb_DeptHeadMap_Status] DEFAULT N'Active',
                [Remarks] nvarchar(1000) NULL,
                [CreatedDate] datetime2(3) NOT NULL,
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_ofb_DeptHeadMap_Deleted] DEFAULT 0
            );
            CREATE UNIQUE INDEX [UX_ofb_OffboardingDeptHeadMapping_PublicId]
                ON [ofb].[OffboardingDeptHeadMapping]([PublicId]);
            CREATE INDEX [IX_ofb_OffboardingDeptHeadMapping_Dept_Status]
                ON [ofb].[OffboardingDeptHeadMapping]([CompanyId], [DepartmentId], [Status]);
        END
        """,
        """
        IF OBJECT_ID(N'ofb.OffboardingHrApproverMapping', N'U') IS NULL
        BEGIN
            CREATE TABLE [ofb].[OffboardingHrApproverMapping] (
                [Id] bigint IDENTITY(1,1) NOT NULL PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL,
                [CompanyId] bigint NOT NULL,
                [CoverageType] nvarchar(40) NOT NULL CONSTRAINT [DF_ofb_HrMap_Coverage] DEFAULT N'AllDepartments',
                [DepartmentId] bigint NULL,
                [EntityCompanyId] bigint NULL,
                [PrimaryApproverEmployeeId] bigint NOT NULL,
                [BackupApproverEmployeeId] bigint NULL,
                [EffectiveFrom] date NOT NULL,
                [EffectiveTo] date NULL,
                [Status] nvarchar(20) NOT NULL CONSTRAINT [DF_ofb_HrMap_Status] DEFAULT N'Active',
                [Remarks] nvarchar(1000) NULL,
                [CreatedDate] datetime2(3) NOT NULL,
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_ofb_HrMap_Deleted] DEFAULT 0
            );
            CREATE UNIQUE INDEX [UX_ofb_OffboardingHrApproverMapping_PublicId]
                ON [ofb].[OffboardingHrApproverMapping]([PublicId]);
            CREATE INDEX [IX_ofb_OffboardingHrApproverMapping_Coverage_Status]
                ON [ofb].[OffboardingHrApproverMapping]([CompanyId], [CoverageType], [Status]);
        END
        """
    ];

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<HrmsDbContext>();
            foreach (var sql in Statements)
                await db.Database.ExecuteSqlRawAsync(sql, cancellationToken);
            logger.LogInformation("Offboarding approver config schema patch applied.");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Offboarding approver config schema patch failed.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
