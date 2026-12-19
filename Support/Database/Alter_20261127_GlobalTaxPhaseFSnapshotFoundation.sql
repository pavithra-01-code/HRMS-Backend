/* Phase F — Config↔Version linkage + published snapshot + calculation/ledger foundation (additive).
   Does NOT alter India TDS V1, ComputeTds, or activate Global Tax payroll.
   Manual UAT apply. Safe on existing tax.* data. */

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

/* --- ConfigRecord linkage --- */
IF COL_LENGTH(N'tax.ConfigRecord', N'RuleVersionPublicId') IS NULL
    ALTER TABLE [tax].[ConfigRecord] ADD [RuleVersionPublicId] uniqueidentifier NULL;
GO
IF COL_LENGTH(N'tax.ConfigRecord', N'ContentHash') IS NULL
    ALTER TABLE [tax].[ConfigRecord] ADD [ContentHash] nvarchar(128) NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_tax_ConfigRecord_RuleVersion' AND object_id = OBJECT_ID(N'tax.ConfigRecord'))
    CREATE NONCLUSTERED INDEX [IX_tax_ConfigRecord_RuleVersion]
        ON [tax].[ConfigRecord] ([RuleVersionPublicId], [CompanyId])
        WHERE [IsDeleted] = 0 AND [RuleVersionPublicId] IS NOT NULL;
GO

/* --- RuleVersion snapshot pointers --- */
IF COL_LENGTH(N'tax.RuleVersion', N'SnapshotPublicId') IS NULL
    ALTER TABLE [tax].[RuleVersion] ADD [SnapshotPublicId] uniqueidentifier NULL;
GO
IF COL_LENGTH(N'tax.RuleVersion', N'SnapshotHash') IS NULL
    ALTER TABLE [tax].[RuleVersion] ADD [SnapshotHash] nvarchar(128) NULL;
GO

/* --- Published configuration snapshot --- */
IF OBJECT_ID(N'tax.PublishedConfigurationSnapshot', N'U') IS NULL
BEGIN
    CREATE TABLE [tax].[PublishedConfigurationSnapshot]
    (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_tax_PublishedConfigurationSnapshot] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_tax_PubSnap_PublicId] DEFAULT NEWSEQUENTIALID(),
        [CompanyId] bigint NULL,
        [RuleVersionPublicId] uniqueidentifier NOT NULL,
        [CountryCode] nvarchar(3) NOT NULL,
        [TemplateCode] nvarchar(80) NOT NULL,
        [TaxYear] nvarchar(30) NULL,
        [EffectiveFrom] date NULL,
        [EffectiveTo] date NULL,
        [BundleJson] nvarchar(max) NOT NULL,
        [BundleHash] nvarchar(128) NOT NULL,
        [PublishedBy] bigint NULL,
        [PublishedDate] datetime2(3) NOT NULL,
        [IsImmutable] bit NOT NULL CONSTRAINT [DF_tax_PubSnap_Immutable] DEFAULT (1),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_tax_PubSnap_IsDeleted] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_tax_PubSnap_Created] DEFAULT SYSUTCDATETIME(),
        [VersionNo] rowversion NOT NULL
    );

    CREATE UNIQUE INDEX [UX_tax_PubSnap_PublicId] ON [tax].[PublishedConfigurationSnapshot] ([PublicId]);
    CREATE UNIQUE INDEX [UX_tax_PubSnap_RuleVersion]
        ON [tax].[PublishedConfigurationSnapshot] ([RuleVersionPublicId])
        WHERE [IsDeleted] = 0;
    CREATE NONCLUSTERED INDEX [IX_tax_PubSnap_CompanyCountry]
        ON [tax].[PublishedConfigurationSnapshot] ([CompanyId], [CountryCode], [TaxYear])
        WHERE [IsDeleted] = 0;
END
GO

/* --- Calculation shell (no country formulas; write path Phase G) --- */
IF OBJECT_ID(N'tax.TaxCalculation', N'U') IS NULL
BEGIN
    CREATE TABLE [tax].[TaxCalculation]
    (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_tax_TaxCalculation] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_tax_TaxCalc_PublicId] DEFAULT NEWSEQUENTIALID(),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NULL,
        [EmployeePublicId] uniqueidentifier NULL,
        [CountryCode] nvarchar(3) NOT NULL,
        [JurisdictionCode] nvarchar(40) NULL,
        [TaxYear] nvarchar(30) NULL,
        [PeriodStart] date NOT NULL,
        [PeriodEnd] date NOT NULL,
        [RuleVersionPublicId] uniqueidentifier NULL,
        [SnapshotPublicId] uniqueidentifier NULL,
        [AssignmentPublicId] uniqueidentifier NULL,
        [StrategyCode] nvarchar(80) NULL,
        [Status] nvarchar(30) NOT NULL,
        [IdempotencyKey] nvarchar(120) NOT NULL,
        [Mode] nvarchar(30) NOT NULL CONSTRAINT [DF_tax_TaxCalc_Mode] DEFAULT N'Preview',
        [TaxableBase] decimal(18,2) NULL,
        [TaxLiability] decimal(18,2) NULL,
        [TaxWithheld] decimal(18,2) NULL,
        [CurrencyCode] nvarchar(3) NULL,
        [ErrorCode] nvarchar(60) NULL,
        [ErrorMessage] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_tax_TaxCalc_Created] DEFAULT SYSUTCDATETIME(),
        [CreatedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_tax_TaxCalc_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );

    CREATE UNIQUE INDEX [UX_tax_TaxCalc_PublicId] ON [tax].[TaxCalculation] ([PublicId]);
    CREATE UNIQUE INDEX [UX_tax_TaxCalc_Idempotency]
        ON [tax].[TaxCalculation] ([CompanyId], [IdempotencyKey])
        WHERE [IsDeleted] = 0;
    CREATE NONCLUSTERED INDEX [IX_tax_TaxCalc_EmployeePeriod]
        ON [tax].[TaxCalculation] ([CompanyId], [EmployeeId], [PeriodStart], [PeriodEnd])
        WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'tax.TaxCalculationSnapshot', N'U') IS NULL
BEGIN
    CREATE TABLE [tax].[TaxCalculationSnapshot]
    (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_tax_TaxCalculationSnapshot] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_tax_TaxCalcSnap_PublicId] DEFAULT NEWSEQUENTIALID(),
        [CompanyId] bigint NOT NULL,
        [TaxCalculationPublicId] uniqueidentifier NOT NULL,
        [RuleVersionPublicId] uniqueidentifier NULL,
        [ConfigSnapshotPublicId] uniqueidentifier NULL,
        [StrategyCode] nvarchar(80) NULL,
        [InputJson] nvarchar(max) NOT NULL,
        [ResultJson] nvarchar(max) NOT NULL,
        [TraceJson] nvarchar(max) NULL,
        [ContentHash] nvarchar(128) NOT NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_tax_TaxCalcSnap_Created] DEFAULT SYSUTCDATETIME(),
        [IsImmutable] bit NOT NULL CONSTRAINT [DF_tax_TaxCalcSnap_Immutable] DEFAULT (1),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_tax_TaxCalcSnap_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );

    CREATE UNIQUE INDEX [UX_tax_TaxCalcSnap_PublicId] ON [tax].[TaxCalculationSnapshot] ([PublicId]);
    CREATE UNIQUE INDEX [UX_tax_TaxCalcSnap_Calc]
        ON [tax].[TaxCalculationSnapshot] ([TaxCalculationPublicId])
        WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'tax.TaxLedgerEntry', N'U') IS NULL
BEGIN
    CREATE TABLE [tax].[TaxLedgerEntry]
    (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_tax_TaxLedgerEntry] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_tax_TaxLedger_PublicId] DEFAULT NEWSEQUENTIALID(),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NULL,
        [CountryCode] nvarchar(3) NOT NULL,
        [JurisdictionCode] nvarchar(40) NULL,
        [TaxYear] nvarchar(30) NULL,
        [PeriodStart] date NOT NULL,
        [PeriodEnd] date NOT NULL,
        [EntryType] nvarchar(30) NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [CurrencyCode] nvarchar(3) NOT NULL,
        [TaxCalculationPublicId] uniqueidentifier NULL,
        [ReversalOfPublicId] uniqueidentifier NULL,
        [IdempotencyKey] nvarchar(120) NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        [Notes] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_tax_TaxLedger_Created] DEFAULT SYSUTCDATETIME(),
        [CreatedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_tax_TaxLedger_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );

    CREATE UNIQUE INDEX [UX_tax_TaxLedger_PublicId] ON [tax].[TaxLedgerEntry] ([PublicId]);
    CREATE UNIQUE INDEX [UX_tax_TaxLedger_Idempotency]
        ON [tax].[TaxLedgerEntry] ([CompanyId], [IdempotencyKey])
        WHERE [IsDeleted] = 0;
    CREATE NONCLUSTERED INDEX [IX_tax_TaxLedger_EmployeeYear]
        ON [tax].[TaxLedgerEntry] ([CompanyId], [EmployeeId], [TaxYear], [CountryCode])
        WHERE [IsDeleted] = 0;
END
GO
