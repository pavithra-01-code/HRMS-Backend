/* Stage 6 — additive Company Loan / Salary Advance enhancements.
   Manual UAT apply only. Does not alter India TDS / Global Tax engines or drop pay.Loan. */

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

/* Ensure foundation loan tables exist (idempotent with Alter_20261117). */
IF OBJECT_ID(N'pay.LoanPolicy', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[LoanPolicy] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_LoanPolicy] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_LoanPolicy_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [PolicyCode] nvarchar(50) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [IsActive] bit NOT NULL CONSTRAINT [DF_pay_LoanPolicy_Active] DEFAULT ((1)),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_LoanPolicy_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_LoanPolicy_Deleted] DEFAULT ((0))
    );
    CREATE UNIQUE INDEX [UX_pay_LoanPolicy_Code]
        ON [pay].[LoanPolicy]([CompanyId], [PolicyCode]) WHERE [IsDeleted] = 0;
END
GO

IF COL_LENGTH(N'pay.LoanPolicy', N'Description') IS NULL
    ALTER TABLE [pay].[LoanPolicy] ADD [Description] nvarchar(1000) NULL;
IF COL_LENGTH(N'pay.LoanPolicy', N'LoanType') IS NULL
    ALTER TABLE [pay].[LoanPolicy] ADD [LoanType] nvarchar(60) NOT NULL CONSTRAINT [DF_pay_LoanPolicy_LoanType] DEFAULT (N'CompanyLoan');
IF COL_LENGTH(N'pay.LoanPolicy', N'CountryCode') IS NULL
    ALTER TABLE [pay].[LoanPolicy] ADD [CountryCode] nvarchar(2) NULL;
IF COL_LENGTH(N'pay.LoanPolicy', N'EffectiveFrom') IS NULL
    ALTER TABLE [pay].[LoanPolicy] ADD [EffectiveFrom] date NULL;
IF COL_LENGTH(N'pay.LoanPolicy', N'EffectiveTo') IS NULL
    ALTER TABLE [pay].[LoanPolicy] ADD [EffectiveTo] date NULL;
IF COL_LENGTH(N'pay.LoanPolicy', N'ModifiedDate') IS NULL
    ALTER TABLE [pay].[LoanPolicy] ADD [ModifiedDate] datetime2(3) NULL;
IF COL_LENGTH(N'pay.LoanPolicy', N'ModifiedBy') IS NULL
    ALTER TABLE [pay].[LoanPolicy] ADD [ModifiedBy] bigint NULL;
GO

IF OBJECT_ID(N'pay.LoanPolicyVersion', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[LoanPolicyVersion] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_LoanPolicyVersion] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [LoanPolicyId] bigint NOT NULL,
        [VersionNo] int NOT NULL,
        [MinAmount] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_Min] DEFAULT ((0)),
        [MaxAmount] decimal(18,2) NULL,
        [InterestMethod] nvarchar(40) NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_Method] DEFAULT (N'InterestFreeEqualPrincipal'),
        [InterestRateAnnual] decimal(9,6) NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_Rate] DEFAULT ((0)),
        [MinTenureMonths] int NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_MinTen] DEFAULT ((1)),
        [MaxTenureMonths] int NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_MaxTen] DEFAULT ((60)),
        [RepaymentFrequency] nvarchar(20) NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_Freq] DEFAULT (N'Monthly'),
        [GracePeriodDays] int NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_Grace] DEFAULT ((0)),
        [PayrollPriority] int NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_Priority] DEFAULT ((100)),
        [NetPayFloorAmount] decimal(18,2) NULL,
        [NetPayFloorPercent] decimal(9,4) NULL,
        [AllowPartialRecovery] bit NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_Partial] DEFAULT ((1)),
        [ConfigJson] nvarchar(max) NULL,
        [EffectiveFrom] date NOT NULL,
        [EffectiveTo] date NULL,
        [ApprovalStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_Status] DEFAULT (N'Draft'),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_Deleted] DEFAULT ((0))
    );
END
GO

IF COL_LENGTH(N'pay.LoanPolicyVersion', N'EnablePayrollRecovery') IS NULL
    ALTER TABLE [pay].[LoanPolicyVersion] ADD [EnablePayrollRecovery] bit NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_EnablePayroll] DEFAULT ((0));
IF COL_LENGTH(N'pay.LoanPolicyVersion', N'AllowPartialDisbursement') IS NULL
    ALTER TABLE [pay].[LoanPolicyVersion] ADD [AllowPartialDisbursement] bit NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_PartialDisb] DEFAULT ((0));
IF COL_LENGTH(N'pay.LoanPolicyVersion', N'AllowEarlyRepayment') IS NULL
    ALTER TABLE [pay].[LoanPolicyVersion] ADD [AllowEarlyRepayment] bit NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_Early] DEFAULT ((1));
IF COL_LENGTH(N'pay.LoanPolicyVersion', N'MaxActiveLoansPerEmployee') IS NULL
    ALTER TABLE [pay].[LoanPolicyVersion] ADD [MaxActiveLoansPerEmployee] int NULL;
IF COL_LENGTH(N'pay.LoanPolicyVersion', N'CreatedBy') IS NULL
    ALTER TABLE [pay].[LoanPolicyVersion] ADD [CreatedBy] bigint NULL;
IF COL_LENGTH(N'pay.LoanPolicyVersion', N'ApprovedBy') IS NULL
    ALTER TABLE [pay].[LoanPolicyVersion] ADD [ApprovedBy] bigint NULL;
IF COL_LENGTH(N'pay.LoanPolicyVersion', N'ApprovedAt') IS NULL
    ALTER TABLE [pay].[LoanPolicyVersion] ADD [ApprovedAt] datetime2(3) NULL;
GO

IF OBJECT_ID(N'pay.LoanDisbursement', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[LoanDisbursement] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_LoanDisbursement] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_LoanDisbursement_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [LoanId] bigint NOT NULL,
        [DisbursedAmount] decimal(18,2) NOT NULL,
        [DisbursedOn] date NOT NULL,
        [ConfirmedByUserId] bigint NULL,
        [Reference] nvarchar(100) NULL,
        [Notes] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_LoanDisbursement_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_LoanDisbursement_Deleted] DEFAULT ((0))
    );
    CREATE UNIQUE INDEX [UX_pay_LoanDisbursement_Loan]
        ON [pay].[LoanDisbursement]([LoanId]) WHERE [IsDeleted] = 0;
END
GO

IF COL_LENGTH(N'pay.LoanDisbursement', N'PaymentMethod') IS NULL
    ALTER TABLE [pay].[LoanDisbursement] ADD [PaymentMethod] nvarchar(40) NULL;
IF COL_LENGTH(N'pay.LoanDisbursement', N'PaymentReference') IS NULL
    ALTER TABLE [pay].[LoanDisbursement] ADD [PaymentReference] nvarchar(100) NULL;
IF COL_LENGTH(N'pay.LoanDisbursement', N'DocumentUrl') IS NULL
    ALTER TABLE [pay].[LoanDisbursement] ADD [DocumentUrl] nvarchar(500) NULL;
IF COL_LENGTH(N'pay.LoanDisbursement', N'IdempotencyKey') IS NULL
    ALTER TABLE [pay].[LoanDisbursement] ADD [IdempotencyKey] nvarchar(120) NULL;
GO

IF COL_LENGTH(N'pay.LoanDisbursement', N'IdempotencyKey') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_LoanDisbursement_Idem' AND object_id = OBJECT_ID(N'pay.LoanDisbursement'))
    CREATE UNIQUE INDEX [UX_pay_LoanDisbursement_Idem]
        ON [pay].[LoanDisbursement]([CompanyId], [IdempotencyKey]) WHERE [IsDeleted] = 0 AND [IdempotencyKey] IS NOT NULL;
GO

IF OBJECT_ID(N'pay.LoanRepaymentPlan', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[LoanRepaymentPlan] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_LoanRepaymentPlan] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_LoanRepaymentPlan_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [LoanId] bigint NOT NULL,
        [LoanPolicyVersionId] bigint NULL,
        [Principal] decimal(18,2) NOT NULL,
        [InterestMethod] nvarchar(40) NOT NULL,
        [InterestRateAnnual] decimal(9,6) NOT NULL CONSTRAINT [DF_pay_LoanRepaymentPlan_Rate] DEFAULT ((0)),
        [TenureMonths] int NOT NULL,
        [FirstDeductionDate] date NOT NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_LoanRepaymentPlan_Status] DEFAULT (N'Active'),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_LoanRepaymentPlan_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_LoanRepaymentPlan_Deleted] DEFAULT ((0))
    );
    CREATE UNIQUE INDEX [UX_pay_LoanRepaymentPlan_Loan]
        ON [pay].[LoanRepaymentPlan]([LoanId]) WHERE [IsDeleted] = 0 AND [Status] = N'Active';
END
GO

IF OBJECT_ID(N'pay.LoanRepaymentSchedule', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[LoanRepaymentSchedule] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_LoanRepaymentSchedule] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_LoanRepaymentSchedule_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [LoanRepaymentPlanId] bigint NOT NULL,
        [InstallmentNumber] int NOT NULL,
        [DueDate] date NOT NULL,
        [PrincipalDue] decimal(18,2) NOT NULL,
        [InterestDue] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_LoanRepaymentSchedule_Interest] DEFAULT ((0)),
        [TotalDue] decimal(18,2) NOT NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_LoanRepaymentSchedule_Status] DEFAULT (N'Scheduled'),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_LoanRepaymentSchedule_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_LoanRepaymentSchedule_Deleted] DEFAULT ((0))
    );
    CREATE UNIQUE INDEX [UX_pay_LoanRepaymentSchedule_PlanInst]
        ON [pay].[LoanRepaymentSchedule]([LoanRepaymentPlanId], [InstallmentNumber]) WHERE [IsDeleted] = 0;
END
GO

IF COL_LENGTH(N'pay.LoanRepaymentSchedule', N'ClosingPrincipal') IS NULL
    ALTER TABLE [pay].[LoanRepaymentSchedule] ADD [ClosingPrincipal] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_LoanRepaymentSchedule_Closing] DEFAULT ((0));
IF COL_LENGTH(N'pay.LoanRepaymentSchedule', N'PrincipalRecovered') IS NULL
    ALTER TABLE [pay].[LoanRepaymentSchedule] ADD [PrincipalRecovered] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_LoanRepaymentSchedule_PrinRec] DEFAULT ((0));
IF COL_LENGTH(N'pay.LoanRepaymentSchedule', N'InterestRecovered') IS NULL
    ALTER TABLE [pay].[LoanRepaymentSchedule] ADD [InterestRecovered] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_LoanRepaymentSchedule_IntRec] DEFAULT ((0));
IF COL_LENGTH(N'pay.LoanRepaymentSchedule', N'DeferredAmount') IS NULL
    ALTER TABLE [pay].[LoanRepaymentSchedule] ADD [DeferredAmount] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_LoanRepaymentSchedule_Deferred] DEFAULT ((0));
IF COL_LENGTH(N'pay.LoanRepaymentSchedule', N'RecoveryReason') IS NULL
    ALTER TABLE [pay].[LoanRepaymentSchedule] ADD [RecoveryReason] nvarchar(200) NULL;
GO

IF OBJECT_ID(N'pay.LoanRepaymentTransaction', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[LoanRepaymentTransaction] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_LoanRepaymentTransaction] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_LoanRepaymentTxn_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [LoanId] bigint NOT NULL,
        [LoanRepaymentScheduleId] bigint NULL,
        [PayrollRunId] bigint NULL,
        [PayrollLineId] bigint NULL,
        [TransactionType] nvarchar(30) NOT NULL,
        [PrincipalAmount] decimal(18,2) NOT NULL,
        [InterestAmount] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_LoanRepaymentTxn_Interest] DEFAULT ((0)),
        [IdempotencyKey] nvarchar(120) NOT NULL,
        [PostedAt] datetime2(3) NOT NULL CONSTRAINT [DF_pay_LoanRepaymentTxn_Posted] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_LoanRepaymentTxn_Deleted] DEFAULT ((0))
    );
    CREATE UNIQUE INDEX [UX_pay_LoanRepaymentTxn_Idem]
        ON [pay].[LoanRepaymentTransaction]([CompanyId], [IdempotencyKey]) WHERE [IsDeleted] = 0;
END
GO

IF COL_LENGTH(N'pay.LoanRepaymentTransaction', N'TransactionDate') IS NULL
    ALTER TABLE [pay].[LoanRepaymentTransaction] ADD [TransactionDate] date NULL;
IF COL_LENGTH(N'pay.LoanRepaymentTransaction', N'CreatedBy') IS NULL
    ALTER TABLE [pay].[LoanRepaymentTransaction] ADD [CreatedBy] bigint NULL;
IF COL_LENGTH(N'pay.LoanRepaymentTransaction', N'ApprovedBy') IS NULL
    ALTER TABLE [pay].[LoanRepaymentTransaction] ADD [ApprovedBy] bigint NULL;
IF COL_LENGTH(N'pay.LoanRepaymentTransaction', N'ReversalOfTransactionId') IS NULL
    ALTER TABLE [pay].[LoanRepaymentTransaction] ADD [ReversalOfTransactionId] bigint NULL;
IF COL_LENGTH(N'pay.LoanRepaymentTransaction', N'Remarks') IS NULL
    ALTER TABLE [pay].[LoanRepaymentTransaction] ADD [Remarks] nvarchar(1000) NULL;
IF COL_LENGTH(N'pay.LoanRepaymentTransaction', N'PaymentReference') IS NULL
    ALTER TABLE [pay].[LoanRepaymentTransaction] ADD [PaymentReference] nvarchar(100) NULL;
GO

IF OBJECT_ID(N'pay.LoanBalanceLedger', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[LoanBalanceLedger] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_LoanBalanceLedger] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_LoanBalanceLedger_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [LoanId] bigint NOT NULL,
        [EntryType] nvarchar(30) NOT NULL,
        [PrincipalDelta] decimal(18,2) NOT NULL,
        [InterestDelta] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_LoanBalanceLedger_Interest] DEFAULT ((0)),
        [RunningPrincipal] decimal(18,2) NOT NULL,
        [RelatedTransactionId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_LoanBalanceLedger_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_LoanBalanceLedger_Deleted] DEFAULT ((0))
    );
END
GO

IF COL_LENGTH(N'pay.LoanBalanceLedger', N'CreatedBy') IS NULL
    ALTER TABLE [pay].[LoanBalanceLedger] ADD [CreatedBy] bigint NULL;
GO

IF OBJECT_ID(N'pay.LoanPayrollAllocation', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[LoanPayrollAllocation] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_LoanPayrollAllocation] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_LoanPayrollAlloc_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [LoanId] bigint NOT NULL,
        [LoanRepaymentScheduleId] bigint NULL,
        [PayrollRunId] bigint NOT NULL,
        [PayrollLineId] bigint NOT NULL,
        [AllocatedAmount] decimal(18,2) NOT NULL,
        [IsPreview] bit NOT NULL CONSTRAINT [DF_pay_LoanPayrollAlloc_Preview] DEFAULT ((1)),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_LoanPayrollAlloc_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_LoanPayrollAlloc_Deleted] DEFAULT ((0))
    );
    CREATE UNIQUE INDEX [UX_pay_LoanPayrollAlloc_Commit]
        ON [pay].[LoanPayrollAllocation]([CompanyId], [LoanId], [PayrollLineId], [LoanRepaymentScheduleId])
        WHERE [IsDeleted] = 0 AND [IsPreview] = 0;
END
GO

IF COL_LENGTH(N'pay.LoanPayrollAllocation', N'ScheduledDue') IS NULL
    ALTER TABLE [pay].[LoanPayrollAllocation] ADD [ScheduledDue] decimal(18,2) NULL;
IF COL_LENGTH(N'pay.LoanPayrollAllocation', N'DeferredAmount') IS NULL
    ALTER TABLE [pay].[LoanPayrollAllocation] ADD [DeferredAmount] decimal(18,2) NULL;
IF COL_LENGTH(N'pay.LoanPayrollAllocation', N'ReasonCode') IS NULL
    ALTER TABLE [pay].[LoanPayrollAllocation] ADD [ReasonCode] nvarchar(60) NULL;
GO

IF OBJECT_ID(N'pay.LoanApprovalHistory', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[LoanApprovalHistory] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_LoanApprovalHistory] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_LoanApprovalHistory_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [LoanId] bigint NOT NULL,
        [Action] nvarchar(40) NOT NULL,
        [ActorUserId] bigint NULL,
        [Notes] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_LoanApprovalHistory_Created] DEFAULT (SYSUTCDATETIME())
    );
END
GO

/* Per-company activation for payroll recovery (default off). */
IF OBJECT_ID(N'pay.CompanyLoanFeatureActivation', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[CompanyLoanFeatureActivation] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_CompanyLoanFeatureActivation] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_CompanyLoanFeature_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [FeatureEnabled] bit NOT NULL CONSTRAINT [DF_pay_CompanyLoanFeature_Enabled] DEFAULT ((0)),
        [AuthorizedByUserId] bigint NULL,
        [AuthorizedAt] datetime2(3) NULL,
        [Notes] nvarchar(500) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_CompanyLoanFeature_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_CompanyLoanFeature_Deleted] DEFAULT ((0))
    );
    CREATE UNIQUE INDEX [UX_pay_CompanyLoanFeature_Company]
        ON [pay].[CompanyLoanFeatureActivation]([CompanyId]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'pay.LoanRestructureHistory', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[LoanRestructureHistory] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_LoanRestructureHistory] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_LoanRestructure_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [LoanId] bigint NOT NULL,
        [PriorPlanId] bigint NULL,
        [NewPlanId] bigint NULL,
        [Reason] nvarchar(1000) NULL,
        [ActorUserId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_LoanRestructure_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_LoanRestructure_Deleted] DEFAULT ((0))
    );
END
GO
