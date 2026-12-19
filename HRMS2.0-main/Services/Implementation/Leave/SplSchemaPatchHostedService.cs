#nullable enable
using Hrms.DBContext;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Leave;

/// <summary>
/// Idempotent startup schema patch for Special Permission Leave (SPL) tables and RBAC permissions.
/// Additive only under [lve] and [sec]; never alters existing leave tables or balances.
/// </summary>
public sealed class SplSchemaPatchHostedService(
    IServiceScopeFactory scopes,
    ILogger<SplSchemaPatchHostedService> logger) : IHostedService
{
    static readonly string[] Statements =
    [
        """
        IF OBJECT_ID(N'lve.SplPolicy', N'U') IS NULL
        BEGIN
            CREATE TABLE [lve].[SplPolicy] (
                [Id] bigint IDENTITY(1,1) NOT NULL PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL,
                [CompanyId] bigint NOT NULL,
                [BranchId] bigint NULL,
                [LeaveTypeId] bigint NULL,
                [IsEnabled] bit NOT NULL CONSTRAINT [DF_lve_SplPolicy_IsEnabled] DEFAULT 1,
                [LeaveName] nvarchar(120) NOT NULL CONSTRAINT [DF_lve_SplPolicy_Name] DEFAULT N'Special Permission Leave',
                [LeaveCode] nvarchar(30) NOT NULL CONSTRAINT [DF_lve_SplPolicy_Code] DEFAULT N'SPL',
                [Description] nvarchar(1000) NULL,
                [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_lve_SplPolicy_Status] DEFAULT N'Active',
                [EffectiveFrom] date NOT NULL,
                [EffectiveTo] date NULL,
                [LeaveYear] smallint NOT NULL,
                [ApplicableCategoriesCsv] nvarchar(500) NULL,
                [EnableSalaryStructureEligibility] bit NOT NULL CONSTRAINT [DF_lve_SplPolicy_SalElig] DEFAULT 1,
                [EnableManualLeaderEligibility] bit NOT NULL CONSTRAINT [DF_lve_SplPolicy_ManElig] DEFAULT 1,
                [EnableAutoEligibilityValidation] bit NOT NULL CONSTRAINT [DF_lve_SplPolicy_AutoElig] DEFAULT 1,
                [AllowHrEligibilityOverride] bit NOT NULL CONSTRAINT [DF_lve_SplPolicy_HrOvr] DEFAULT 1,
                [EntitlementMethod] nvarchar(30) NOT NULL CONSTRAINT [DF_lve_SplPolicy_EntMethod] DEFAULT N'Individual',
                [FixedEntitlementDays] decimal(10,2) NULL,
                [RenewalFrequency] nvarchar(30) NOT NULL CONSTRAINT [DF_lve_SplPolicy_RenewFreq] DEFAULT N'Annual',
                [AnnualRenewalEnabled] bit NOT NULL CONSTRAINT [DF_lve_SplPolicy_AnnRenew] DEFAULT 1,
                [EntitlementEffectiveDate] date NULL,
                [EntitlementExpiryDate] date NULL,
                [CarryForwardEnabled] bit NOT NULL CONSTRAINT [DF_lve_SplPolicy_CF] DEFAULT 0,
                [MaxCarryForwardDays] decimal(10,2) NULL,
                [ExpiryHandling] nvarchar(40) NOT NULL CONSTRAINT [DF_lve_SplPolicy_Expiry] DEFAULT N'Lapse',
                [MaxEntitlementDays] decimal(10,2) NULL,
                [AllowAdditionalGrants] bit NOT NULL CONSTRAINT [DF_lve_SplPolicy_AddGrant] DEFAULT 1,
                [AllowNegativeBalance] bit NOT NULL CONSTRAINT [DF_lve_SplPolicy_NegBal] DEFAULT 0,
                [TransfersEnabled] bit NOT NULL CONSTRAINT [DF_lve_SplPolicy_XferOn] DEFAULT 1,
                [AllowTransferToAnyActiveEmployee] bit NOT NULL CONSTRAINT [DF_lve_SplPolicy_AnyEmp] DEFAULT 1,
                [AllowedRecipientDepartmentIdsCsv] nvarchar(1000) NULL,
                [AllowedRecipientCategoriesCsv] nvarchar(500) NULL,
                [AllowMultipleTransfers] bit NOT NULL CONSTRAINT [DF_lve_SplPolicy_MultiXfer] DEFAULT 1,
                [MaxDaysPerTransfer] decimal(10,2) NULL,
                [MaxCumulativeDaysPerRecipient] decimal(10,2) NULL,
                [AllowPartialDayTransfer] bit NOT NULL CONSTRAINT [DF_lve_SplPolicy_PartDay] DEFAULT 1,
                [MinTransferableUnit] decimal(10,2) NOT NULL CONSTRAINT [DF_lve_SplPolicy_MinUnit] DEFAULT 0.50,
                [RequireTransferReason] bit NOT NULL CONSTRAINT [DF_lve_SplPolicy_ReqReason] DEFAULT 1,
                [RequireTransferRemarks] bit NOT NULL CONSTRAINT [DF_lve_SplPolicy_ReqRem] DEFAULT 0,
                [RequireTransferApproval] bit NOT NULL CONSTRAINT [DF_lve_SplPolicy_ReqApp] DEFAULT 0,
                [AllowTransferCancellation] bit NOT NULL CONSTRAINT [DF_lve_SplPolicy_Cancel] DEFAULT 1,
                [AllowTransferReversal] bit NOT NULL CONSTRAINT [DF_lve_SplPolicy_Rev] DEFAULT 1,
                [AllowSelfTransfer] bit NOT NULL CONSTRAINT [DF_lve_SplPolicy_Self] DEFAULT 0,
                [AllowRecipientRedistribution] bit NOT NULL CONSTRAINT [DF_lve_SplPolicy_Redist] DEFAULT 0,
                [TransferApprovalMode] nvarchar(40) NOT NULL CONSTRAINT [DF_lve_SplPolicy_XferAppMode] DEFAULT N'NoApproval',
                [LeaveApplicationApprovalMode] nvarchar(40) NOT NULL CONSTRAINT [DF_lve_SplPolicy_LeaveAppMode] DEFAULT N'ExistingWorkflow',
                [ConfigurationVersion] int NOT NULL CONSTRAINT [DF_lve_SplPolicy_Ver] DEFAULT 1,
                [CreatedDate] datetime2(3) NOT NULL,
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_lve_SplPolicy_Del] DEFAULT 0
            );
            CREATE UNIQUE INDEX [UX_lve_SplPolicy_PublicId] ON [lve].[SplPolicy]([PublicId]);
            CREATE UNIQUE INDEX [UX_lve_SplPolicy_Company_Year] ON [lve].[SplPolicy]([CompanyId], [LeaveYear]) WHERE [IsDeleted] = 0;
        END
        """,
        """
        IF OBJECT_ID(N'lve.SplPolicySalaryStructure', N'U') IS NULL
        BEGIN
            CREATE TABLE [lve].[SplPolicySalaryStructure] (
                [Id] bigint IDENTITY(1,1) NOT NULL PRIMARY KEY,
                [CompanyId] bigint NOT NULL,
                [PolicyId] bigint NOT NULL,
                [SalaryStructureId] bigint NOT NULL,
                [CreatedDate] datetime2(3) NOT NULL,
                [CreatedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_lve_SplPolSal_Del] DEFAULT 0
            );
            CREATE INDEX [IX_lve_SplPolicySalaryStructure_Policy] ON [lve].[SplPolicySalaryStructure]([CompanyId], [PolicyId]);
        END
        """,
        """
        IF OBJECT_ID(N'lve.SplLeadershipEligibility', N'U') IS NULL
        BEGIN
            CREATE TABLE [lve].[SplLeadershipEligibility] (
                [Id] bigint IDENTITY(1,1) NOT NULL PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL,
                [CompanyId] bigint NOT NULL,
                [PolicyId] bigint NOT NULL,
                [EmployeeId] bigint NOT NULL,
                [SourceType] nvarchar(30) NOT NULL CONSTRAINT [DF_lve_SplElig_Src] DEFAULT N'Manual',
                [IndividualEntitlementDays] decimal(10,2) NULL,
                [IsHrOverride] bit NOT NULL CONSTRAINT [DF_lve_SplElig_Ovr] DEFAULT 0,
                [OverrideReason] nvarchar(500) NULL,
                [EffectiveFrom] date NOT NULL,
                [EffectiveTo] date NULL,
                [IsActive] bit NOT NULL CONSTRAINT [DF_lve_SplElig_Act] DEFAULT 1,
                [CreatedDate] datetime2(3) NOT NULL,
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_lve_SplElig_Del] DEFAULT 0
            );
            CREATE UNIQUE INDEX [UX_lve_SplLeadershipEligibility_PublicId] ON [lve].[SplLeadershipEligibility]([PublicId]);
            CREATE INDEX [IX_lve_SplLeadershipEligibility_Lookup] ON [lve].[SplLeadershipEligibility]([CompanyId], [PolicyId], [EmployeeId]);
        END
        """,
        """
        IF OBJECT_ID(N'lve.SplLeaderEntitlement', N'U') IS NULL
        BEGIN
            CREATE TABLE [lve].[SplLeaderEntitlement] (
                [Id] bigint IDENTITY(1,1) NOT NULL PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL,
                [CompanyId] bigint NOT NULL,
                [PolicyId] bigint NOT NULL,
                [EmployeeId] bigint NOT NULL,
                [LeaveYear] smallint NOT NULL,
                [GrantType] nvarchar(30) NOT NULL CONSTRAINT [DF_lve_SplEnt_Type] DEFAULT N'Manual',
                [GrantedDays] decimal(10,2) NOT NULL,
                [CarriedForwardDays] decimal(10,2) NOT NULL CONSTRAINT [DF_lve_SplEnt_CF] DEFAULT 0,
                [EffectiveDate] date NOT NULL,
                [ExpiryDate] date NULL,
                [Remarks] nvarchar(500) NULL,
                [CreatedDate] datetime2(3) NOT NULL,
                [CreatedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_lve_SplEnt_Del] DEFAULT 0
            );
            CREATE UNIQUE INDEX [UX_lve_SplLeaderEntitlement_PublicId] ON [lve].[SplLeaderEntitlement]([PublicId]);
            CREATE INDEX [IX_lve_SplLeaderEntitlement_EmpYear] ON [lve].[SplLeaderEntitlement]([CompanyId], [EmployeeId], [LeaveYear]);
        END
        """,
        """
        IF OBJECT_ID(N'lve.SplBalance', N'U') IS NULL
        BEGIN
            CREATE TABLE [lve].[SplBalance] (
                [Id] bigint IDENTITY(1,1) NOT NULL PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL,
                [CompanyId] bigint NOT NULL,
                [PolicyId] bigint NOT NULL,
                [EmployeeId] bigint NOT NULL,
                [LeaveYear] smallint NOT NULL,
                [EntitledDays] decimal(10,2) NOT NULL CONSTRAINT [DF_lve_SplBal_Ent] DEFAULT 0,
                [ReceivedDays] decimal(10,2) NOT NULL CONSTRAINT [DF_lve_SplBal_Rec] DEFAULT 0,
                [TransferredOutDays] decimal(10,2) NOT NULL CONSTRAINT [DF_lve_SplBal_Out] DEFAULT 0,
                [ReservedDays] decimal(10,2) NOT NULL CONSTRAINT [DF_lve_SplBal_Res] DEFAULT 0,
                [ConsumedDays] decimal(10,2) NOT NULL CONSTRAINT [DF_lve_SplBal_Con] DEFAULT 0,
                [ExpiredDays] decimal(10,2) NOT NULL CONSTRAINT [DF_lve_SplBal_Exp] DEFAULT 0,
                [AvailableDays] decimal(10,2) NOT NULL CONSTRAINT [DF_lve_SplBal_Avl] DEFAULT 0,
                [CreatedDate] datetime2(3) NOT NULL,
                [ModifiedDate] datetime2(3) NULL,
                [VersionNo] rowversion NOT NULL
            );
            CREATE UNIQUE INDEX [UX_lve_SplBalance_PublicId] ON [lve].[SplBalance]([PublicId]);
            CREATE UNIQUE INDEX [UX_lve_SplBalance_EmpYear] ON [lve].[SplBalance]([CompanyId], [PolicyId], [EmployeeId], [LeaveYear]);
        END
        """,
        """
        IF OBJECT_ID(N'lve.SplTransfer', N'U') IS NULL
        BEGIN
            CREATE TABLE [lve].[SplTransfer] (
                [Id] bigint IDENTITY(1,1) NOT NULL PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL,
                [CompanyId] bigint NOT NULL,
                [PolicyId] bigint NOT NULL,
                [LeaveYear] smallint NOT NULL,
                [SourceEmployeeId] bigint NOT NULL,
                [RecipientEmployeeId] bigint NOT NULL,
                [OriginalOwnerEmployeeId] bigint NOT NULL,
                [Days] decimal(10,2) NOT NULL,
                [ConsumedDays] decimal(10,2) NOT NULL CONSTRAINT [DF_lve_SplXfer_Con] DEFAULT 0,
                [ReservedDays] decimal(10,2) NOT NULL CONSTRAINT [DF_lve_SplXfer_Res] DEFAULT 0,
                [ReversedDays] decimal(10,2) NOT NULL CONSTRAINT [DF_lve_SplXfer_Rev] DEFAULT 0,
                [ExpiredDays] decimal(10,2) NOT NULL CONSTRAINT [DF_lve_SplXfer_Exp] DEFAULT 0,
                [TransferDate] datetime2(3) NOT NULL,
                [EffectiveDate] date NOT NULL,
                [ExpiryDate] date NULL,
                [Reason] nvarchar(500) NOT NULL,
                [Remarks] nvarchar(1000) NULL,
                [TransferStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_lve_SplXfer_Status] DEFAULT N'Completed',
                [ApprovalStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_lve_SplXfer_App] DEFAULT N'NotRequired',
                [ApprovedByUserId] bigint NULL,
                [ApprovedDate] datetime2(3) NULL,
                [RejectionReason] nvarchar(500) NULL,
                [IdempotencyKey] nvarchar(120) NULL,
                [CreatedDate] datetime2(3) NOT NULL,
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_lve_SplXfer_Del] DEFAULT 0
            );
            CREATE UNIQUE INDEX [UX_lve_SplTransfer_PublicId] ON [lve].[SplTransfer]([PublicId]);
            CREATE UNIQUE INDEX [UX_lve_SplTransfer_Idempotency] ON [lve].[SplTransfer]([CompanyId], [IdempotencyKey]) WHERE [IdempotencyKey] IS NOT NULL;
            CREATE INDEX [IX_lve_SplTransfer_Source] ON [lve].[SplTransfer]([CompanyId], [SourceEmployeeId], [LeaveYear]);
            CREATE INDEX [IX_lve_SplTransfer_Recipient] ON [lve].[SplTransfer]([CompanyId], [RecipientEmployeeId], [LeaveYear]);
        END
        """,
        """
        IF OBJECT_ID(N'lve.SplTransaction', N'U') IS NULL
        BEGIN
            CREATE TABLE [lve].[SplTransaction] (
                [Id] bigint IDENTITY(1,1) NOT NULL PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL,
                [CompanyId] bigint NOT NULL,
                [PolicyId] bigint NOT NULL,
                [LeaveYear] smallint NOT NULL,
                [EmployeeId] bigint NOT NULL,
                [TransactionType] nvarchar(40) NOT NULL,
                [CreditDays] decimal(10,2) NOT NULL CONSTRAINT [DF_lve_SplTx_Cr] DEFAULT 0,
                [DebitDays] decimal(10,2) NOT NULL CONSTRAINT [DF_lve_SplTx_Dr] DEFAULT 0,
                [ReferenceTransferId] bigint NULL,
                [ReferenceLeaveRequestId] bigint NULL,
                [OriginalEntitlementOwnerId] bigint NULL,
                [Description] nvarchar(500) NOT NULL,
                [TransactionDate] datetime2(3) NOT NULL,
                [CreatedBy] bigint NULL
            );
            CREATE UNIQUE INDEX [UX_lve_SplTransaction_PublicId] ON [lve].[SplTransaction]([PublicId]);
            CREATE INDEX [IX_lve_SplTransaction_EmpYear] ON [lve].[SplTransaction]([CompanyId], [EmployeeId], [LeaveYear]);
            CREATE INDEX [IX_lve_SplTransaction_LeaveReq] ON [lve].[SplTransaction]([CompanyId], [ReferenceLeaveRequestId]) WHERE [ReferenceLeaveRequestId] IS NOT NULL;
        END
        """,
        """
        IF OBJECT_ID(N'lve.SplAuditLog', N'U') IS NULL
        BEGIN
            CREATE TABLE [lve].[SplAuditLog] (
                [Id] bigint IDENTITY(1,1) NOT NULL PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL,
                [CompanyId] bigint NOT NULL,
                [Action] nvarchar(60) NOT NULL,
                [EntityType] nvarchar(60) NOT NULL,
                [EntityPublicId] uniqueidentifier NULL,
                [OldValuesJson] nvarchar(max) NULL,
                [NewValuesJson] nvarchar(max) NULL,
                [Remarks] nvarchar(1000) NULL,
                [PerformedByUserId] bigint NULL,
                [PerformedByName] nvarchar(150) NULL,
                [PerformedAt] datetime2(3) NOT NULL
            );
            CREATE INDEX [IX_lve_SplAuditLog_Company_Date] ON [lve].[SplAuditLog]([CompanyId], [PerformedAt] DESC);
        END
        """,
        """
        ;WITH p(Code, Name, Description) AS (
            SELECT v.Code, v.Name, v.Description
            FROM (VALUES
                (N'Spl.ViewConfig', N'View SPL Configuration', N'View Special Permission Leave policy configuration'),
                (N'Spl.ManagePolicy', N'Manage SPL Policy', N'Create and update Special Permission Leave policy rules'),
                (N'Spl.ManageEligibility', N'Manage Leadership Eligibility', N'Add, remove, or override SPL leadership eligibility'),
                (N'Spl.GrantEntitlement', N'Grant Leadership Entitlement', N'Grant or adjust SPL entitlements for leaders'),
                (N'Spl.Transfer', N'Transfer SPL', N'Transfer available SPL days to eligible active employees'),
                (N'Spl.ViewOwnHistory', N'View Own SPL History', N'View own SPL balance and transfer/transaction history'),
                (N'Spl.ViewOrgHistory', N'View Organization-wide SPL History', N'View organization-wide SPL balances and transfers'),
                (N'Spl.ReverseTransfer', N'Reverse SPL Transfers', N'Reverse unused eligible SPL transfer days'),
                (N'Spl.ApproveTransfer', N'Approve SPL Transfers', N'Approve or reject pending SPL transfers'),
                (N'Spl.ViewReports', N'View SPL Reports', N'View and export organization-wide SPL reports')
            ) v(Code, Name, Description)
        )
        INSERT INTO [sec].[Permission] ([Code], [Name], [Module], [Description])
        SELECT p.Code, p.Name, N'Leave', p.Description
        FROM p
        WHERE NOT EXISTS (SELECT 1 FROM [sec].[Permission] x WHERE x.[Code] = p.Code);

        INSERT INTO [sec].[RolePermission] ([CompanyId], [RoleId], [PermissionId])
        SELECT r.[CompanyId], r.[Id], p.[Id]
        FROM [sec].[Role] r
        CROSS JOIN [sec].[Permission] p
        WHERE r.[NormalizedName] IN (N'SUPER ADMIN', N'HR ADMIN')
          AND r.[IsDeleted] = 0
          AND p.[Code] LIKE N'Spl.%'
          AND NOT EXISTS (
              SELECT 1 FROM [sec].[RolePermission] rp
              WHERE rp.[RoleId] = r.[Id] AND rp.[PermissionId] = p.[Id] AND rp.[IsDeleted] = 0
          );
        """
    ];

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<HrmsDbContext>();
            foreach (var sql in Statements)
                await db.Database.ExecuteSqlRawAsync(sql, cancellationToken);
            logger.LogInformation("Special Permission Leave (SPL) schema patch applied.");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "SPL schema patch failed; run Support/Database/Alter_20261124_SpecialPermissionLeave.sql manually.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
