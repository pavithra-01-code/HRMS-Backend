-- Additive India Salary Tax V2 (Stage 2).
-- Does NOT alter ComputeTds path tables: PayrollStatutoryRule, TaxSlab, TaxDeclaration,
-- EmployeeTdsAnnualAccount, EmployeeTdsCalculationHistory, or released payroll.
-- Does NOT run from application startup — review then apply on UAT only.

SET NOCOUNT ON;

/* ---------- Statutory parameters per RuleSet version (no hardcoded rates in code) ---------- */
IF OBJECT_ID(N'pay.IndiaTaxStatutoryParameter', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[IndiaTaxStatutoryParameter] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_IndiaTaxStatutoryParameter] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_IndiaTaxStatParam_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [GlobalTaxRuleSetVersionId] bigint NOT NULL,
        [TaxRegimeCode] nvarchar(20) NOT NULL, -- New | Old
        [LegalFrameworkCode] nvarchar(80) NOT NULL,
        [WithholdingSection] nvarchar(80) NULL,
        [StandardDeductionAmount] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_IndiaTaxStatParam_StdDed] DEFAULT ((0)),
        [RebateMaxIncome] decimal(18,2) NULL,
        [RebateMaxAmount] decimal(18,2) NULL,
        [RebateSectionRef] nvarchar(80) NULL,
        [CessPercent] decimal(9,4) NOT NULL CONSTRAINT [DF_pay_IndiaTaxStatParam_Cess] DEFAULT ((0)),
        [SurchargeJson] nvarchar(max) NULL, -- [{from,to,ratePercent}]
        [MarginalReliefJson] nvarchar(max) NULL, -- {threshold,capIncome,enabled}
        [IsDefaultRegime] bit NOT NULL CONSTRAINT [DF_pay_IndiaTaxStatParam_Default] DEFAULT ((0)),
        [SourceUrl] nvarchar(500) NULL,
        [LegalReference] nvarchar(500) NULL,
        [RequiresCaReview] bit NOT NULL CONSTRAINT [DF_pay_IndiaTaxStatParam_Ca] DEFAULT ((1)),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_IndiaTaxStatParam_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_IndiaTaxStatParam_Deleted] DEFAULT ((0)),
        CONSTRAINT [FK_pay_IndiaTaxStatParam_Version]
            FOREIGN KEY ([GlobalTaxRuleSetVersionId]) REFERENCES [pay].[GlobalTaxRuleSetVersion]([Id])
    );
    CREATE UNIQUE INDEX [UX_pay_IndiaTaxStatParam_VersionRegime]
        ON [pay].[IndiaTaxStatutoryParameter]([GlobalTaxRuleSetVersionId], [TaxRegimeCode]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'pay.IndiaTaxDeductionCategory', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[IndiaTaxDeductionCategory] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_IndiaTaxDeductionCategory] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_IndiaTaxDedCat_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [GlobalTaxRuleSetVersionId] bigint NOT NULL,
        [CategoryCode] nvarchar(40) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [StatutoryReference] nvarchar(120) NULL,
        [MaxAmount] decimal(18,2) NULL,
        [AppliesToNewRegime] bit NOT NULL CONSTRAINT [DF_pay_IndiaTaxDedCat_New] DEFAULT ((0)),
        [AppliesToOldRegime] bit NOT NULL CONSTRAINT [DF_pay_IndiaTaxDedCat_Old] DEFAULT ((1)),
        [CalculationMethod] nvarchar(40) NOT NULL CONSTRAINT [DF_pay_IndiaTaxDedCat_Method] DEFAULT (N'ApprovedAmountCap'),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_IndiaTaxDedCat_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_IndiaTaxDedCat_Deleted] DEFAULT ((0)),
        CONSTRAINT [FK_pay_IndiaTaxDedCat_Version]
            FOREIGN KEY ([GlobalTaxRuleSetVersionId]) REFERENCES [pay].[GlobalTaxRuleSetVersion]([Id])
    );
    CREATE UNIQUE INDEX [UX_pay_IndiaTaxDedCat_Code]
        ON [pay].[IndiaTaxDeductionCategory]([GlobalTaxRuleSetVersionId], [CategoryCode]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'pay.EmployeeTaxElectionV2', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[EmployeeTaxElectionV2] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_EmployeeTaxElectionV2] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_EmpTaxElectionV2_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [TaxPeriodCode] nvarchar(40) NOT NULL,
        [TaxRegimeCode] nvarchar(20) NOT NULL,
        [EffectiveFrom] date NOT NULL,
        [EffectiveTo] date NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_EmpTaxElectionV2_Status] DEFAULT (N'Active'),
        [Notes] nvarchar(1000) NULL,
        [CreatedBy] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_EmpTaxElectionV2_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_EmpTaxElectionV2_Deleted] DEFAULT ((0))
    );
    CREATE INDEX [IX_pay_EmpTaxElectionV2_Emp]
        ON [pay].[EmployeeTaxElectionV2]([CompanyId], [EmployeeId], [TaxPeriodCode]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'pay.EmployeeTaxDeclarationV2', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[EmployeeTaxDeclarationV2] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_EmployeeTaxDeclarationV2] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_EmpTaxDeclV2_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [TaxPeriodCode] nvarchar(40) NOT NULL,
        [TaxRegimeCode] nvarchar(20) NOT NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_EmpTaxDeclV2_Status] DEFAULT (N'Draft'),
        [SubmittedAt] datetime2(3) NULL,
        [ReviewedBy] bigint NULL,
        [ReviewedAt] datetime2(3) NULL,
        [ReviewNotes] nvarchar(1000) NULL,
        [CreatedBy] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_EmpTaxDeclV2_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_EmpTaxDeclV2_Deleted] DEFAULT ((0))
    );
    CREATE INDEX [IX_pay_EmpTaxDeclV2_Emp]
        ON [pay].[EmployeeTaxDeclarationV2]([CompanyId], [EmployeeId], [TaxPeriodCode]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'pay.EmployeeTaxDeclarationItemV2', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[EmployeeTaxDeclarationItemV2] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_EmployeeTaxDeclarationItemV2] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_EmpTaxDeclItemV2_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [DeclarationId] bigint NOT NULL,
        [CategoryCode] nvarchar(40) NOT NULL,
        [StatutoryReference] nvarchar(120) NULL,
        [DeclaredAmount] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmpTaxDeclItemV2_Decl] DEFAULT ((0)),
        [ApprovedAmount] decimal(18,2) NULL,
        [EvidenceRef] nvarchar(200) NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_EmpTaxDeclItemV2_Status] DEFAULT (N'Declared'),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_EmpTaxDeclItemV2_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_EmpTaxDeclItemV2_Deleted] DEFAULT ((0)),
        CONSTRAINT [FK_pay_EmpTaxDeclItemV2_Decl]
            FOREIGN KEY ([DeclarationId]) REFERENCES [pay].[EmployeeTaxDeclarationV2]([Id])
    );
END
GO

IF OBJECT_ID(N'pay.EmployeePreviousEmployerTaxV2', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[EmployeePreviousEmployerTaxV2] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_EmployeePrevEmployerTaxV2] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_EmpPrevEmpTaxV2_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [TaxPeriodCode] nvarchar(40) NOT NULL,
        [EmployerName] nvarchar(200) NOT NULL,
        [TaxableSalary] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmpPrevEmpTaxV2_Taxable] DEFAULT ((0)),
        [TaxDeducted] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmpPrevEmpTaxV2_Tax] DEFAULT ((0)),
        [EvidenceRef] nvarchar(200) NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_EmpPrevEmpTaxV2_Status] DEFAULT (N'Submitted'),
        [ApprovedBy] bigint NULL,
        [ApprovedAt] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_EmpPrevEmpTaxV2_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_EmpPrevEmpTaxV2_Deleted] DEFAULT ((0))
    );
    CREATE UNIQUE INDEX [UX_pay_EmpPrevEmpTaxV2_Active]
        ON [pay].[EmployeePreviousEmployerTaxV2]([CompanyId], [EmployeeId], [TaxPeriodCode], [EmployerName])
        WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'pay.IndiaTaxCalculationSnapshotV2', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[IndiaTaxCalculationSnapshotV2] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_IndiaTaxCalcSnapshotV2] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_IndiaTaxSnapV2_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [TaxPeriodCode] nvarchar(40) NOT NULL,
        [PeriodStart] date NOT NULL,
        [PeriodEnd] date NOT NULL,
        [RuleSetVersionPublicId] uniqueidentifier NULL,
        [TaxRegimeCode] nvarchar(20) NOT NULL,
        [IsPreview] bit NOT NULL CONSTRAINT [DF_pay_IndiaTaxSnapV2_Preview] DEFAULT ((1)),
        [PeriodWithholding] decimal(18,2) NOT NULL,
        [AnnualLiability] decimal(18,2) NOT NULL,
        [TraceJson] nvarchar(max) NULL,
        [ResultJson] nvarchar(max) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_IndiaTaxSnapV2_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_IndiaTaxSnapV2_Deleted] DEFAULT ((0))
    );
    CREATE INDEX [IX_pay_IndiaTaxSnapV2_Emp]
        ON [pay].[IndiaTaxCalculationSnapshotV2]([CompanyId], [EmployeeId], [TaxPeriodCode]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'pay.IndiaTaxShadowComparison', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[IndiaTaxShadowComparison] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_IndiaTaxShadowComparison] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_IndiaTaxShadow_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [TaxPeriodCode] nvarchar(40) NOT NULL,
        [PeriodStart] date NOT NULL,
        [PeriodEnd] date NOT NULL,
        [V1PeriodWithholding] decimal(18,2) NOT NULL,
        [V2PeriodWithholding] decimal(18,2) NOT NULL,
        [DifferenceAmount] decimal(18,2) NOT NULL,
        [DifferencePercent] decimal(18,6) NULL,
        [Explanation] nvarchar(2000) NULL,
        [RuleSetVersionPublicId] uniqueidentifier NULL,
        [ValidationStatus] nvarchar(40) NOT NULL,
        [ComparisonJson] nvarchar(max) NULL,
        [CreatedBy] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_IndiaTaxShadow_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_IndiaTaxShadow_Deleted] DEFAULT ((0))
    );
    CREATE INDEX [IX_pay_IndiaTaxShadow_Emp]
        ON [pay].[IndiaTaxShadowComparison]([CompanyId], [EmployeeId], [TaxPeriodCode]) WHERE [IsDeleted] = 0;
END
GO

/* Source references (metadata only — does not activate rates) */
IF OBJECT_ID(N'pay.GlobalTaxSourceReference', N'U') IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxSourceReference] WHERE [CountryCode]=N'IN' AND [ProgramCode]=N'IN_SALARY_TAX_V2' AND [Title] LIKE N'Income-tax Act, 2025%' AND [IsDeleted]=0)
        INSERT INTO [pay].[GlobalTaxSourceReference]([CountryCode],[ProgramCode],[Title],[SourceUrl],[AuthorityName],[PublicationDate],[LegalReference])
        VALUES (N'IN', N'IN_SALARY_TAX_V2', N'Income-tax Act, 2025 (as amended by Finance Act 2026)',
                N'https://www.incometaxindia.gov.in/documents/d/guest/income_tax_act_2025_as_amended_by_fa_act_2026-pdf',
                N'Income Tax Department', '2026-04-01', N'ITA 2025; in force 1 April 2026');

    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxSourceReference] WHERE [CountryCode]=N'IN' AND [ProgramCode]=N'IN_SALARY_TAX_V2' AND [Title] LIKE N'Section 392%' AND [IsDeleted]=0)
        INSERT INTO [pay].[GlobalTaxSourceReference]([CountryCode],[ProgramCode],[Title],[SourceUrl],[AuthorityName],[LegalReference])
        VALUES (N'IN', N'IN_SALARY_TAX_V2', N'Section 392 — Salary withholding (Income-tax Act, 2025)',
                N'https://www.incometaxindia.gov.in/w/section-392-6',
                N'Income Tax Department', N's.392(1) average rate on estimated salary income for the tax year');

    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxSourceReference] WHERE [CountryCode]=N'IN' AND [ProgramCode]=N'IN_SALARY_TAX_V2' AND [Title] LIKE N'TDS transition FAQ%' AND [IsDeleted]=0)
        INSERT INTO [pay].[GlobalTaxSourceReference]([CountryCode],[ProgramCode],[Title],[SourceUrl],[AuthorityName],[LegalReference])
        VALUES (N'IN', N'IN_SALARY_TAX_V2', N'TDS transition FAQ — Act applicable by payment/credit date',
                N'https://www.incometaxindia.gov.in/documents/d/guest/faqs-on-interplay-and-transition-pdf',
                N'Income Tax Department', N'Paid/credited on or before 31 Mar 2026 → Act 1961; on/after 1 Apr 2026 → Act 2025');
END
GO
