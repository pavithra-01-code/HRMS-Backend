-- Additive Global Tax + Company Loan lifecycle (safe to re-run).
-- DOES NOT alter pay.PayrollStatutoryRule, TaxSlab, TaxDeclaration, EmployeeTds*, or pay.Loan columns.
-- Review before apply. Prefer Apply-Schema.ps1; do not auto-run from app startup.

SET NOCOUNT ON;

/* ========================= Global Tax ========================= */

IF OBJECT_ID(N'pay.GlobalTaxCountry', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[GlobalTaxCountry] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_GlobalTaxCountry] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_GlobalTaxCountry_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CountryCode] nvarchar(3) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [IsActive] bit NOT NULL CONSTRAINT [DF_pay_GlobalTaxCountry_Active] DEFAULT ((1)),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_GlobalTaxCountry_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_GlobalTaxCountry_Deleted] DEFAULT ((0))
    );
    CREATE UNIQUE INDEX [UX_pay_GlobalTaxCountry_Code] ON [pay].[GlobalTaxCountry]([CountryCode]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'pay.GlobalTaxProgram', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[GlobalTaxProgram] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_GlobalTaxProgram] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_GlobalTaxProgram_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CountryCode] nvarchar(3) NOT NULL,
        [ProgramCode] nvarchar(50) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [ProgramKind] nvarchar(40) NOT NULL, -- IncomeTaxWithholding | SocialInsurance | Pension | Levy | NoPersonalIncomeTax
        [StrategyCode] nvarchar(60) NOT NULL,
        [IsImplemented] bit NOT NULL CONSTRAINT [DF_pay_GlobalTaxProgram_Impl] DEFAULT ((0)),
        [IsActive] bit NOT NULL CONSTRAINT [DF_pay_GlobalTaxProgram_Active] DEFAULT ((0)),
        [SourceUrl] nvarchar(500) NULL,
        [LegalReference] nvarchar(500) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_GlobalTaxProgram_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_GlobalTaxProgram_Deleted] DEFAULT ((0))
    );
    CREATE UNIQUE INDEX [UX_pay_GlobalTaxProgram_Code]
        ON [pay].[GlobalTaxProgram]([CountryCode], [ProgramCode]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'pay.CompanyTaxRoute', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[CompanyTaxRoute] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_CompanyTaxRoute] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_CompanyTaxRoute_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [LegalEntityId] bigint NULL,
        [CountryCode] nvarchar(3) NOT NULL,
        [EngineVersion] nvarchar(40) NOT NULL, -- IndiaTdsV1 | GlobalTaxV2
        [LegalFrameworkVersion] nvarchar(80) NOT NULL,
        [TaxPeriodCode] nvarchar(40) NOT NULL,
        [RuleSetRevision] nvarchar(40) NOT NULL CONSTRAINT [DF_pay_CompanyTaxRoute_Rev] DEFAULT (N'legacy-v1'),
        [EffectiveFrom] date NOT NULL,
        [EffectiveTo] date NULL,
        [ActivationStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_CompanyTaxRoute_Status] DEFAULT (N'Active'),
        [RequiresSignOff] bit NOT NULL CONSTRAINT [DF_pay_CompanyTaxRoute_SignOff] DEFAULT ((1)),
        [SignedOffBy] bigint NULL,
        [SignedOffAt] datetime2(3) NULL,
        [SignOffNotes] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_CompanyTaxRoute_Created] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_CompanyTaxRoute_Deleted] DEFAULT ((0)),
        [VersionNo] rowversion NOT NULL
    );
    CREATE UNIQUE INDEX [UX_pay_CompanyTaxRoute_PublicId] ON [pay].[CompanyTaxRoute]([PublicId]);
    CREATE INDEX [IX_pay_CompanyTaxRoute_Company]
        ON [pay].[CompanyTaxRoute]([CompanyId], [EffectiveFrom]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'pay.CompanyTaxConfiguration', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[CompanyTaxConfiguration] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_CompanyTaxConfiguration] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_CompanyTaxConfig_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [CountryCode] nvarchar(3) NOT NULL,
        [ProgramCode] nvarchar(50) NOT NULL,
        [FeatureEnabled] bit NOT NULL CONSTRAINT [DF_pay_CompanyTaxConfig_Enabled] DEFAULT ((0)),
        [ConfigJson] nvarchar(max) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_CompanyTaxConfig_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_CompanyTaxConfig_Deleted] DEFAULT ((0))
    );
    CREATE UNIQUE INDEX [UX_pay_CompanyTaxConfig_CompanyProgram]
        ON [pay].[CompanyTaxConfiguration]([CompanyId], [CountryCode], [ProgramCode]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'pay.GlobalTaxSourceReference', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[GlobalTaxSourceReference] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_GlobalTaxSourceReference] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_GlobalTaxSource_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CountryCode] nvarchar(3) NOT NULL,
        [ProgramCode] nvarchar(50) NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [SourceUrl] nvarchar(500) NOT NULL,
        [AuthorityName] nvarchar(150) NULL,
        [PublicationDate] date NULL,
        [RetrievedAt] datetime2(3) NOT NULL CONSTRAINT [DF_pay_GlobalTaxSource_Retrieved] DEFAULT (SYSUTCDATETIME()),
        [LegalReference] nvarchar(500) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_GlobalTaxSource_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_GlobalTaxSource_Deleted] DEFAULT ((0))
    );
END
GO

IF OBJECT_ID(N'pay.GlobalTaxApprovalHistory', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[GlobalTaxApprovalHistory] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_GlobalTaxApprovalHistory] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_GlobalTaxApproval_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [SubjectType] nvarchar(40) NOT NULL,
        [SubjectPublicId] uniqueidentifier NOT NULL,
        [Action] nvarchar(40) NOT NULL,
        [ActorUserId] bigint NULL,
        [Notes] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_GlobalTaxApproval_Created] DEFAULT (SYSUTCDATETIME())
    );
END
GO

IF OBJECT_ID(N'pay.EmployeeTaxYtdLedger', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[EmployeeTaxYtdLedger] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_EmployeeTaxYtdLedger] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_EmployeeTaxYtdLedger_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [ProgramCode] nvarchar(50) NOT NULL,
        [TaxPeriodCode] nvarchar(40) NOT NULL,
        [PayrollRunId] bigint NULL,
        [PayrollLineId] bigint NULL,
        [EntryType] nvarchar(30) NOT NULL, -- Commit | Reversal
        [TaxableAmount] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeeTaxYtdLedger_Taxable] DEFAULT ((0)),
        [WithheldAmount] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeeTaxYtdLedger_Withheld] DEFAULT ((0)),
        [IsCommitted] bit NOT NULL CONSTRAINT [DF_pay_EmployeeTaxYtdLedger_Committed] DEFAULT ((0)),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_EmployeeTaxYtdLedger_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_EmployeeTaxYtdLedger_Deleted] DEFAULT ((0))
    );
    CREATE INDEX [IX_pay_EmployeeTaxYtdLedger_Emp]
        ON [pay].[EmployeeTaxYtdLedger]([CompanyId], [EmployeeId], [ProgramCode], [TaxPeriodCode])
        WHERE [IsDeleted] = 0;
END
GO

/* ========================= Company Loan (linked to pay.Loan) ========================= */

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
        [TransactionType] nvarchar(30) NOT NULL, -- Recovery | Reversal | Manual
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

IF OBJECT_ID(N'pay.LoanBalanceLedger', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[LoanBalanceLedger] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_LoanBalanceLedger] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_LoanBalanceLedger_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [LoanId] bigint NOT NULL,
        [EntryType] nvarchar(30) NOT NULL, -- Disbursement | Recovery | Reversal | Adjustment
        [PrincipalDelta] decimal(18,2) NOT NULL,
        [InterestDelta] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_LoanBalanceLedger_Interest] DEFAULT ((0)),
        [RunningPrincipal] decimal(18,2) NOT NULL,
        [RelatedTransactionId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_LoanBalanceLedger_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_LoanBalanceLedger_Deleted] DEFAULT ((0))
    );
END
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

/* Seed program catalog (inactive rates — activation is separate). */
IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxCountry] WHERE [CountryCode] = N'IN' AND [IsDeleted] = 0)
    INSERT INTO [pay].[GlobalTaxCountry]([CountryCode], [Name]) VALUES
    (N'IN', N'India'), (N'US', N'United States'), (N'MU', N'Mauritius'), (N'AE', N'United Arab Emirates');

IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxProgram] WHERE [CountryCode] = N'IN' AND [ProgramCode] = N'IN_TDS_V1' AND [IsDeleted] = 0)
    INSERT INTO [pay].[GlobalTaxProgram]([CountryCode], [ProgramCode], [Name], [ProgramKind], [StrategyCode], [IsImplemented], [IsActive], [SourceUrl], [LegalReference])
    VALUES
    (N'IN', N'IN_TDS_V1', N'India TDS (legacy V1 live path)', N'IncomeTaxWithholding', N'ANNUALIZED_PROJECTED', 1, 1,
     N'https://www.incometax.gov.in/iec/foportal/help/all-topics/e-filing-services/tds-compliance-faq', N'Existing live PayrollStatutoryRule TDS path'),
    (N'IN', N'IN_SALARY_TAX_V2', N'India salary withholding V2 (inactive until sign-off)', N'IncomeTaxWithholding', N'ANNUALIZED_PROJECTED', 0, 0,
     N'https://www.incometaxindia.gov.in/documents/d/guest/income_tax_act_2025_as_amended_by_fa_act_2026-pdf', N'Income-tax Act 2025 / TY transition — activate after CA sign-off'),
    (N'US', N'US_FIT_FEDERAL', N'US Federal income tax withholding', N'IncomeTaxWithholding', N'PERCENTAGE_METHOD_TABLE', 0, 0,
     N'https://www.irs.gov/publications/p15t', N'IRS Publication 15-T — tables not loaded until approved'),
    (N'MU', N'MU_PAYE', N'Mauritius PAYE', N'IncomeTaxWithholding', N'CUMULATIVE_YTD', 0, 0,
     N'https://www.mra.mu/index.php/employers/paye', N'MRA PAYE — rates inactive until verified'),
    (N'AE', N'AE_NO_PIT', N'UAE no personal income tax', N'NoPersonalIncomeTax', N'NO_INCOME_TAX_WITH_CONTRIBUTIONS', 1, 0,
     N'https://u.ae/en/information-and-services/finance-and-investment/taxation', N'UAE does not levy personal income tax on individuals'),
    (N'AE', N'AE_SOCIAL_INSURANCE', N'UAE social insurance / pension (separate from PIT)', N'SocialInsurance', N'FIXED_PERIOD_AMOUNT', 0, 0,
     N'https://u.ae/en/information-and-services/jobs/working-in-uae-government-sector/pensions-and-social-security-for-uae-citizens',
     N'GPSSA / local authority cohort rules — inactive until approved');
-- Note: all country adapters remain IsActive=0 except documented legacy marker IN_TDS_V1 (not used by GlobalPayrollTaxEngine).

IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxSourceReference] WHERE [ProgramCode] = N'US_FIT_FEDERAL' AND [IsDeleted] = 0)
    INSERT INTO [pay].[GlobalTaxSourceReference]([CountryCode], [ProgramCode], [Title], [SourceUrl], [AuthorityName], [LegalReference])
    VALUES
    (N'US', N'US_FIT_FEDERAL', N'IRS Publication 15-T (2026)', N'https://www.irs.gov/publications/p15t', N'IRS', N'Pub 15-T'),
    (N'US', N'US_FIT_FEDERAL', N'Form W-4', N'https://www.irs.gov/forms-pubs/about-form-w-4', N'IRS', N'Form W-4'),
    (N'MU', N'MU_PAYE', N'MRA PAYE Guide', N'https://www.mra.mu/download/PAYEGuide.pdf', N'MRA', N'PAYE Guide'),
    (N'AE', N'AE_NO_PIT', N'UAE Taxation overview', N'https://u.ae/en/information-and-services/finance-and-investment/taxation', N'UAE Government', N'No PIT'),
    (N'AE', N'AE_PENSION', N'GPSSA Law 57 of 2023 overview', N'https://gpssa.gov.ae/pages/en/media-center/news/gpssa-reviews-most-prominent-features-federal-law-no-57-2023', N'GPSSA', N'Federal Law 57/2023');
GO
