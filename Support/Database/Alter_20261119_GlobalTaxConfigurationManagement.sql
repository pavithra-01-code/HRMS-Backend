-- Additive Global Tax Configuration Management (Stage 1).
-- Complements Alter_20261117 / Alter_20261118.
-- Does NOT alter India TDS V1 tables, TaxSlab, TaxDeclaration, EmployeeTds*, or pay.Loan.
-- Does NOT run from application startup — review then apply on UAT only.

SET NOCOUNT ON;

/* ---------- Jurisdiction catalog ---------- */
IF OBJECT_ID(N'pay.GlobalTaxJurisdiction', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[GlobalTaxJurisdiction] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_GlobalTaxJurisdiction] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_GlobalTaxJurisdiction_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CountryCode] nvarchar(3) NOT NULL,
        [JurisdictionCode] nvarchar(40) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [LevelCode] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_GlobalTaxJurisdiction_Level] DEFAULT (N'National'), -- National | State | Local
        [IsSupported] bit NOT NULL CONSTRAINT [DF_pay_GlobalTaxJurisdiction_Supported] DEFAULT ((0)),
        [SupportNotes] nvarchar(500) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_GlobalTaxJurisdiction_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_GlobalTaxJurisdiction_Deleted] DEFAULT ((0))
    );
    CREATE UNIQUE INDEX [UX_pay_GlobalTaxJurisdiction_Code]
        ON [pay].[GlobalTaxJurisdiction]([CountryCode], [JurisdictionCode]) WHERE [IsDeleted] = 0;
END
GO

/* ---------- RuleSetVersion workflow columns (additive, idempotent) ---------- */
IF OBJECT_ID(N'pay.GlobalTaxRuleSetVersion', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'pay.GlobalTaxRuleSetVersion', N'CreatedBy') IS NULL
        ALTER TABLE [pay].[GlobalTaxRuleSetVersion] ADD [CreatedBy] bigint NULL;
    IF COL_LENGTH(N'pay.GlobalTaxRuleSetVersion', N'SubmittedBy') IS NULL
        ALTER TABLE [pay].[GlobalTaxRuleSetVersion] ADD [SubmittedBy] bigint NULL;
    IF COL_LENGTH(N'pay.GlobalTaxRuleSetVersion', N'SubmittedAt') IS NULL
        ALTER TABLE [pay].[GlobalTaxRuleSetVersion] ADD [SubmittedAt] datetime2(3) NULL;
    IF COL_LENGTH(N'pay.GlobalTaxRuleSetVersion', N'RejectedBy') IS NULL
        ALTER TABLE [pay].[GlobalTaxRuleSetVersion] ADD [RejectedBy] bigint NULL;
    IF COL_LENGTH(N'pay.GlobalTaxRuleSetVersion', N'RejectedAt') IS NULL
        ALTER TABLE [pay].[GlobalTaxRuleSetVersion] ADD [RejectedAt] datetime2(3) NULL;
    IF COL_LENGTH(N'pay.GlobalTaxRuleSetVersion', N'ActivatedBy') IS NULL
        ALTER TABLE [pay].[GlobalTaxRuleSetVersion] ADD [ActivatedBy] bigint NULL;
    IF COL_LENGTH(N'pay.GlobalTaxRuleSetVersion', N'ActivatedAt') IS NULL
        ALTER TABLE [pay].[GlobalTaxRuleSetVersion] ADD [ActivatedAt] datetime2(3) NULL;
    IF COL_LENGTH(N'pay.GlobalTaxRuleSetVersion', N'CurrencyCode') IS NULL
        ALTER TABLE [pay].[GlobalTaxRuleSetVersion] ADD [CurrencyCode] nvarchar(3) NOT NULL
            CONSTRAINT [DF_pay_GlobalTaxRuleSetVersion_Currency] DEFAULT (N'INR');
    IF COL_LENGTH(N'pay.GlobalTaxRuleSetVersion', N'SourceUrl') IS NULL
        ALTER TABLE [pay].[GlobalTaxRuleSetVersion] ADD [SourceUrl] nvarchar(500) NULL;
    IF COL_LENGTH(N'pay.GlobalTaxRuleSetVersion', N'LegalReference') IS NULL
        ALTER TABLE [pay].[GlobalTaxRuleSetVersion] ADD [LegalReference] nvarchar(500) NULL;
    IF COL_LENGTH(N'pay.GlobalTaxRuleSetVersion', N'Notes') IS NULL
        ALTER TABLE [pay].[GlobalTaxRuleSetVersion] ADD [Notes] nvarchar(1000) NULL;
    IF COL_LENGTH(N'pay.GlobalTaxRuleSetVersion', N'GlobalTaxJurisdictionId') IS NULL
        ALTER TABLE [pay].[GlobalTaxRuleSetVersion] ADD [GlobalTaxJurisdictionId] bigint NULL;
END
GO

IF OBJECT_ID(N'pay.GlobalTaxRuleSetVersion', N'U') IS NOT NULL
   AND OBJECT_ID(N'pay.GlobalTaxJurisdiction', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_GlobalTaxRuleSetVersion_Jurisdiction')
    ALTER TABLE [pay].[GlobalTaxRuleSetVersion] WITH CHECK
    ADD CONSTRAINT [FK_pay_GlobalTaxRuleSetVersion_Jurisdiction]
        FOREIGN KEY ([GlobalTaxJurisdictionId]) REFERENCES [pay].[GlobalTaxJurisdiction]([Id]);
GO

/* One Active version per company-scoped ruleset + period (filtered unique). */
IF OBJECT_ID(N'pay.GlobalTaxRuleSetVersion', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_GlobalTaxRuleSetVersion_ActivePeriod' AND object_id = OBJECT_ID(N'pay.GlobalTaxRuleSetVersion'))
BEGIN
    CREATE UNIQUE INDEX [UX_pay_GlobalTaxRuleSetVersion_ActivePeriod]
        ON [pay].[GlobalTaxRuleSetVersion]([GlobalTaxRuleSetId], [GlobalTaxPeriodId])
        WHERE [IsDeleted] = 0 AND [ApprovalStatus] = N'Active' AND [GlobalTaxPeriodId] IS NOT NULL;
END
GO

/* ---------- Seed countries / jurisdictions (inactive / incomplete marked clearly) ---------- */
IF OBJECT_ID(N'pay.GlobalTaxCountry', N'U') IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxCountry] WHERE [CountryCode] = N'IN' AND [IsDeleted] = 0)
        INSERT INTO [pay].[GlobalTaxCountry]([CountryCode], [Name], [IsActive]) VALUES (N'IN', N'India', 1);
    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxCountry] WHERE [CountryCode] = N'US' AND [IsDeleted] = 0)
        INSERT INTO [pay].[GlobalTaxCountry]([CountryCode], [Name], [IsActive]) VALUES (N'US', N'United States', 1);
    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxCountry] WHERE [CountryCode] = N'MU' AND [IsDeleted] = 0)
        INSERT INTO [pay].[GlobalTaxCountry]([CountryCode], [Name], [IsActive]) VALUES (N'MU', N'Mauritius', 1);
    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxCountry] WHERE [CountryCode] = N'AE' AND [IsDeleted] = 0)
        INSERT INTO [pay].[GlobalTaxCountry]([CountryCode], [Name], [IsActive]) VALUES (N'AE', N'United Arab Emirates', 1);
END
GO

IF OBJECT_ID(N'pay.GlobalTaxJurisdiction', N'U') IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxJurisdiction] WHERE [CountryCode] = N'IN' AND [JurisdictionCode] = N'IN-NAT' AND [IsDeleted] = 0)
        INSERT INTO [pay].[GlobalTaxJurisdiction]([CountryCode], [JurisdictionCode], [Name], [LevelCode], [IsSupported], [SupportNotes])
        VALUES (N'IN', N'IN-NAT', N'India national', N'National', 0, N'India V2 incomplete — live payroll remains IndiaTdsV1');
    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxJurisdiction] WHERE [CountryCode] = N'US' AND [JurisdictionCode] = N'US-FED' AND [IsDeleted] = 0)
        INSERT INTO [pay].[GlobalTaxJurisdiction]([CountryCode], [JurisdictionCode], [Name], [LevelCode], [IsSupported], [SupportNotes])
        VALUES (N'US', N'US-FED', N'United States federal', N'National', 0, N'Federal FIT adapter inactive — rates not loaded');
    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxJurisdiction] WHERE [CountryCode] = N'MU' AND [JurisdictionCode] = N'MU-NAT' AND [IsDeleted] = 0)
        INSERT INTO [pay].[GlobalTaxJurisdiction]([CountryCode], [JurisdictionCode], [Name], [LevelCode], [IsSupported], [SupportNotes])
        VALUES (N'MU', N'MU-NAT', N'Mauritius national', N'National', 0, N'PAYE adapter inactive — verify MRA tables before activation');
    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxJurisdiction] WHERE [CountryCode] = N'AE' AND [JurisdictionCode] = N'AE-NAT' AND [IsDeleted] = 0)
        INSERT INTO [pay].[GlobalTaxJurisdiction]([CountryCode], [JurisdictionCode], [Name], [LevelCode], [IsSupported], [SupportNotes])
        VALUES (N'AE', N'AE-NAT', N'UAE national', N'National', 0, N'No personal income tax — pension/social programs separate and incomplete');
END
GO

/* Sample non-India periods (inactive labels only). */
IF OBJECT_ID(N'pay.GlobalTaxPeriod', N'U') IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxPeriod] WHERE [CountryCode] = N'US' AND [PeriodCode] = N'CY2026' AND [IsDeleted] = 0)
        INSERT INTO [pay].[GlobalTaxPeriod]([CountryCode], [PeriodCode], [Name], [StartDate], [EndDate], [IsActive])
        VALUES (N'US', N'CY2026', N'US calendar year 2026', '2026-01-01', '2026-12-31', 0);
    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxPeriod] WHERE [CountryCode] = N'MU' AND [PeriodCode] = N'IY2025-26' AND [IsDeleted] = 0)
        INSERT INTO [pay].[GlobalTaxPeriod]([CountryCode], [PeriodCode], [Name], [StartDate], [EndDate], [IsActive])
        VALUES (N'MU', N'IY2025-26', N'Mauritius income year Jul 2025–Jun 2026', '2025-07-01', '2026-06-30', 0);
    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxPeriod] WHERE [CountryCode] = N'AE' AND [PeriodCode] = N'CY2026' AND [IsDeleted] = 0)
        INSERT INTO [pay].[GlobalTaxPeriod]([CountryCode], [PeriodCode], [Name], [StartDate], [EndDate], [IsActive])
        VALUES (N'AE', N'CY2026', N'UAE calendar year 2026 (no PIT)', '2026-01-01', '2026-12-31', 0);
END
GO
