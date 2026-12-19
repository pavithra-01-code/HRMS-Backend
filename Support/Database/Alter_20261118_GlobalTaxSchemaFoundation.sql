-- Additive Global Tax schema foundation (safe to re-run).
-- Complements Alter_20261117_GlobalTaxAndCompanyLoan.sql.
-- Does NOT alter India TDS V1 tables or pay.Loan columns.
-- Does NOT run from application startup — review then apply on UAT only.

SET NOCOUNT ON;

/* ---------- Activation consistency for catalog ---------- */
IF OBJECT_ID(N'pay.GlobalTaxProgram', N'U') IS NOT NULL
BEGIN
    UPDATE [pay].[GlobalTaxProgram]
    SET [IsActive] = 0
    WHERE [ProgramCode] IN (N'IN_SALARY_TAX_V2', N'US_FIT_FEDERAL', N'MU_PAYE', N'AE_NO_PIT', N'AE_SOCIAL_INSURANCE')
      AND [IsDeleted] = 0;

    -- Legacy V1 marker remains documented; GlobalPayrollTaxEngine never uses it for calculation.
    UPDATE [pay].[GlobalTaxProgram]
    SET [IsActive] = 1, [IsImplemented] = 1
    WHERE [ProgramCode] = N'IN_TDS_V1' AND [IsDeleted] = 0;

    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxProgram] WHERE [CountryCode] = N'AE' AND [ProgramCode] = N'AE_SOCIAL_INSURANCE' AND [IsDeleted] = 0)
        INSERT INTO [pay].[GlobalTaxProgram]([CountryCode], [ProgramCode], [Name], [ProgramKind], [StrategyCode], [IsImplemented], [IsActive], [SourceUrl], [LegalReference])
        VALUES (N'AE', N'AE_SOCIAL_INSURANCE', N'UAE social insurance / pension (separate from PIT)', N'SocialInsurance', N'FIXED_PERIOD_AMOUNT', 0, 0,
                N'https://u.ae/en/information-and-services/jobs/working-in-uae-government-sector/pensions-and-social-security-for-uae-citizens',
                N'GPSSA / local authority cohort rules — inactive until approved');
END
GO

/* ---------- Mandatory configuration / versioning ---------- */

IF OBJECT_ID(N'pay.GlobalTaxPeriod', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[GlobalTaxPeriod] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_GlobalTaxPeriod] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_GlobalTaxPeriod_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CountryCode] nvarchar(3) NOT NULL,
        [PeriodCode] nvarchar(40) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [StartDate] date NOT NULL,
        [EndDate] date NOT NULL,
        [IsActive] bit NOT NULL CONSTRAINT [DF_pay_GlobalTaxPeriod_Active] DEFAULT ((0)),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_GlobalTaxPeriod_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_GlobalTaxPeriod_Deleted] DEFAULT ((0)),
        CONSTRAINT [CK_pay_GlobalTaxPeriod_Dates] CHECK ([EndDate] >= [StartDate])
    );
    CREATE UNIQUE INDEX [UX_pay_GlobalTaxPeriod_Code]
        ON [pay].[GlobalTaxPeriod]([CountryCode], [PeriodCode]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'pay.GlobalTaxFrameworkVersion', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[GlobalTaxFrameworkVersion] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_GlobalTaxFrameworkVersion] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_GlobalTaxFrameworkVersion_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CountryCode] nvarchar(3) NOT NULL,
        [FrameworkCode] nvarchar(80) NOT NULL,
        [VersionCode] nvarchar(40) NOT NULL,
        [LegalReference] nvarchar(500) NULL,
        [EffectiveFrom] date NOT NULL,
        [EffectiveTo] date NULL,
        [ApprovalStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_GlobalTaxFrameworkVersion_Status] DEFAULT (N'Draft'),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_GlobalTaxFrameworkVersion_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_GlobalTaxFrameworkVersion_Deleted] DEFAULT ((0))
    );
    CREATE UNIQUE INDEX [UX_pay_GlobalTaxFrameworkVersion_Code]
        ON [pay].[GlobalTaxFrameworkVersion]([CountryCode], [FrameworkCode], [VersionCode]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'pay.GlobalTaxRuleSet', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[GlobalTaxRuleSet] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_GlobalTaxRuleSet] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_GlobalTaxRuleSet_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NULL,
        [CountryCode] nvarchar(3) NOT NULL,
        [ProgramCode] nvarchar(50) NOT NULL,
        [RuleSetCode] nvarchar(50) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_GlobalTaxRuleSet_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_GlobalTaxRuleSet_Deleted] DEFAULT ((0))
    );
    CREATE UNIQUE INDEX [UX_pay_GlobalTaxRuleSet_Code]
        ON [pay].[GlobalTaxRuleSet]([CompanyId], [CountryCode], [ProgramCode], [RuleSetCode]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'pay.GlobalTaxRuleSetVersion', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[GlobalTaxRuleSetVersion] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_GlobalTaxRuleSetVersion] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_GlobalTaxRuleSetVersion_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [GlobalTaxRuleSetId] bigint NOT NULL,
        [GlobalTaxFrameworkVersionId] bigint NULL,
        [GlobalTaxPeriodId] bigint NULL,
        [RevisionCode] nvarchar(40) NOT NULL,
        [ApprovalStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_GlobalTaxRuleSetVersion_Status] DEFAULT (N'Draft'),
        [IsImmutable] bit NOT NULL CONSTRAINT [DF_pay_GlobalTaxRuleSetVersion_Immutable] DEFAULT ((0)),
        [EffectiveFrom] date NOT NULL,
        [EffectiveTo] date NULL,
        [ApprovedBy] bigint NULL,
        [ApprovedAt] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_GlobalTaxRuleSetVersion_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_GlobalTaxRuleSetVersion_Deleted] DEFAULT ((0)),
        CONSTRAINT [FK_pay_GlobalTaxRuleSetVersion_RuleSet]
            FOREIGN KEY ([GlobalTaxRuleSetId]) REFERENCES [pay].[GlobalTaxRuleSet]([Id])
    );
    CREATE UNIQUE INDEX [UX_pay_GlobalTaxRuleSetVersion_Rev]
        ON [pay].[GlobalTaxRuleSetVersion]([GlobalTaxRuleSetId], [RevisionCode]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'pay.GlobalTaxBracket', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[GlobalTaxBracket] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_GlobalTaxBracket] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_GlobalTaxBracket_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [GlobalTaxRuleSetVersionId] bigint NOT NULL,
        [SortOrder] int NOT NULL,
        [FromInclusive] decimal(18,2) NOT NULL,
        [ToInclusive] decimal(18,2) NULL,
        [RatePercent] decimal(9,4) NOT NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_GlobalTaxBracket_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_GlobalTaxBracket_Deleted] DEFAULT ((0)),
        CONSTRAINT [FK_pay_GlobalTaxBracket_Version]
            FOREIGN KEY ([GlobalTaxRuleSetVersionId]) REFERENCES [pay].[GlobalTaxRuleSetVersion]([Id]),
        CONSTRAINT [CK_pay_GlobalTaxBracket_Rate] CHECK ([RatePercent] >= 0 AND [RatePercent] <= 100),
        CONSTRAINT [CK_pay_GlobalTaxBracket_Range] CHECK ([ToInclusive] IS NULL OR [ToInclusive] >= [FromInclusive])
    );
    CREATE UNIQUE INDEX [UX_pay_GlobalTaxBracket_Sort]
        ON [pay].[GlobalTaxBracket]([GlobalTaxRuleSetVersionId], [SortOrder]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'pay.GlobalTaxEarningTreatment', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[GlobalTaxEarningTreatment] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_GlobalTaxEarningTreatment] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_GlobalTaxEarningTreatment_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NULL,
        [CountryCode] nvarchar(3) NOT NULL,
        [ProgramCode] nvarchar(50) NOT NULL,
        [ComponentCode] nvarchar(50) NOT NULL,
        [TreatmentCode] nvarchar(40) NOT NULL CONSTRAINT [DF_pay_GlobalTaxEarningTreatment_Treat] DEFAULT (N'Taxable'),
        [TaxablePercent] decimal(9,4) NULL,
        [EffectiveFrom] date NOT NULL,
        [EffectiveTo] date NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_GlobalTaxEarningTreatment_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_GlobalTaxEarningTreatment_Deleted] DEFAULT ((0))
    );
    CREATE UNIQUE INDEX [UX_pay_GlobalTaxEarningTreatment_Comp]
        ON [pay].[GlobalTaxEarningTreatment]([CompanyId], [CountryCode], [ProgramCode], [ComponentCode], [EffectiveFrom])
        WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'pay.CompanyTaxRegistration', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[CompanyTaxRegistration] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_CompanyTaxRegistration] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_CompanyTaxRegistration_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [LegalEntityId] bigint NULL,
        [CountryCode] nvarchar(3) NOT NULL,
        [ProgramCode] nvarchar(50) NOT NULL,
        [RegistrationNumber] nvarchar(100) NOT NULL,
        [AuthorityName] nvarchar(150) NULL,
        [EffectiveFrom] date NOT NULL,
        [EffectiveTo] date NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_CompanyTaxRegistration_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_CompanyTaxRegistration_Deleted] DEFAULT ((0))
    );
    CREATE UNIQUE INDEX [UX_pay_CompanyTaxRegistration_Active]
        ON [pay].[CompanyTaxRegistration]([CompanyId], [CountryCode], [ProgramCode], [EffectiveFrom])
        WHERE [IsDeleted] = 0;
END
GO

/* ---------- FKs to org.Company / pay.Loan (additive, idempotent) ---------- */
IF OBJECT_ID(N'pay.CompanyTaxRoute', N'U') IS NOT NULL
   AND OBJECT_ID(N'org.Company', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_CompanyTaxRoute_CompanyId')
    ALTER TABLE [pay].[CompanyTaxRoute] WITH CHECK
    ADD CONSTRAINT [FK_pay_CompanyTaxRoute_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company]([Id]);
GO

IF OBJECT_ID(N'pay.CompanyTaxConfiguration', N'U') IS NOT NULL
   AND OBJECT_ID(N'org.Company', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_CompanyTaxConfiguration_CompanyId')
    ALTER TABLE [pay].[CompanyTaxConfiguration] WITH CHECK
    ADD CONSTRAINT [FK_pay_CompanyTaxConfiguration_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company]([Id]);
GO

IF OBJECT_ID(N'pay.CompanyTaxRegistration', N'U') IS NOT NULL
   AND OBJECT_ID(N'org.Company', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_CompanyTaxRegistration_CompanyId')
    ALTER TABLE [pay].[CompanyTaxRegistration] WITH CHECK
    ADD CONSTRAINT [FK_pay_CompanyTaxRegistration_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company]([Id]);
GO

IF OBJECT_ID(N'pay.LoanDisbursement', N'U') IS NOT NULL
   AND OBJECT_ID(N'pay.Loan', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_LoanDisbursement_LoanId')
    ALTER TABLE [pay].[LoanDisbursement] WITH CHECK
    ADD CONSTRAINT [FK_pay_LoanDisbursement_LoanId] FOREIGN KEY ([LoanId]) REFERENCES [pay].[Loan]([Id]);
GO

IF OBJECT_ID(N'pay.LoanRepaymentPlan', N'U') IS NOT NULL
   AND OBJECT_ID(N'pay.Loan', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_LoanRepaymentPlan_LoanId')
    ALTER TABLE [pay].[LoanRepaymentPlan] WITH CHECK
    ADD CONSTRAINT [FK_pay_LoanRepaymentPlan_LoanId] FOREIGN KEY ([LoanId]) REFERENCES [pay].[Loan]([Id]);
GO

/* Sample India FY periods (inactive labels only — does not change V1 calculation). */
IF OBJECT_ID(N'pay.GlobalTaxPeriod', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxPeriod] WHERE [CountryCode] = N'IN' AND [PeriodCode] = N'2026-27' AND [IsDeleted] = 0)
    INSERT INTO [pay].[GlobalTaxPeriod]([CountryCode], [PeriodCode], [Name], [StartDate], [EndDate], [IsActive])
    VALUES
    (N'IN', N'2025-26', N'India FY 2025-26', '2025-04-01', '2026-03-31', 0),
    (N'IN', N'2026-27', N'India FY 2026-27', '2026-04-01', '2027-03-31', 0);
GO
