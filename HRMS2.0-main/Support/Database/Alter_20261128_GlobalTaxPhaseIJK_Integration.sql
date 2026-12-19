/* Phase I/J/K — Global Tax payroll integration, parallel UAT, rollout (additive).
   Does NOT alter India TDS V1 tables or ComputeTds path.
   Manual UAT apply. Production withholding remains blocked without explicit activation. */

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF OBJECT_ID(N'tax.PayrollTaxIntegrationRun', N'U') IS NULL
BEGIN
    CREATE TABLE [tax].[PayrollTaxIntegrationRun]
    (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_tax_PayrollTaxIntegrationRun] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_tax_PTIRun_PublicId] DEFAULT NEWSEQUENTIALID(),
        [CompanyId] bigint NOT NULL,
        [PayrollRunPublicId] uniqueidentifier NULL,
        [PayrollRunId] bigint NULL,
        [CountryCode] nvarchar(3) NOT NULL,
        [JurisdictionCode] nvarchar(40) NULL,
        [TaxYear] nvarchar(30) NULL,
        [PeriodStart] date NOT NULL,
        [PeriodEnd] date NOT NULL,
        [IntegrationMode] nvarchar(30) NOT NULL,
        [Status] nvarchar(40) NOT NULL,
        [TaxPackCode] nvarchar(80) NULL,
        [TaxPackVersion] nvarchar(40) NULL,
        [TaxPackLegalStatus] nvarchar(40) NOT NULL CONSTRAINT [DF_tax_PTIRun_Legal] DEFAULT N'Unvalidated',
        [RuleVersionPublicId] uniqueidentifier NULL,
        [ConfigSnapshotPublicId] uniqueidentifier NULL,
        [AffectsNetPay] bit NOT NULL CONSTRAINT [DF_tax_PTIRun_AffectsNet] DEFAULT (0),
        [EmployeeCount] int NOT NULL CONSTRAINT [DF_tax_PTIRun_EmpCnt] DEFAULT (0),
        [SuccessCount] int NOT NULL CONSTRAINT [DF_tax_PTIRun_Ok] DEFAULT (0),
        [FailureCount] int NOT NULL CONSTRAINT [DF_tax_PTIRun_Fail] DEFAULT (0),
        [ErrorCode] nvarchar(60) NULL,
        [ErrorMessage] nvarchar(2000) NULL,
        [StartedDate] datetime2(3) NULL,
        [CompletedDate] datetime2(3) NULL,
        [RequestedBy] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_tax_PTIRun_Created] DEFAULT SYSUTCDATETIME(),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_tax_PTIRun_Del] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
    CREATE UNIQUE INDEX [UX_tax_PTIRun_PublicId] ON [tax].[PayrollTaxIntegrationRun]([PublicId]);
    CREATE NONCLUSTERED INDEX [IX_tax_PTIRun_CompanyPayroll]
        ON [tax].[PayrollTaxIntegrationRun]([CompanyId], [PayrollRunId], [Status]) WHERE [IsDeleted]=0;
END
GO

IF OBJECT_ID(N'tax.PayrollTaxIntegrationEmployee', N'U') IS NULL
BEGIN
    CREATE TABLE [tax].[PayrollTaxIntegrationEmployee]
    (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_tax_PayrollTaxIntegrationEmployee] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_tax_PTIEmp_PublicId] DEFAULT NEWSEQUENTIALID(),
        [CompanyId] bigint NOT NULL,
        [IntegrationRunPublicId] uniqueidentifier NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [EmployeeCode] nvarchar(50) NULL,
        [EmployeeName] nvarchar(200) NULL,
        [CountryCode] nvarchar(3) NOT NULL,
        [ExistingTdsWithheld] decimal(18,2) NULL,
        [GlobalTaxableIncome] decimal(18,2) NULL,
        [GlobalTaxLiability] decimal(18,2) NULL,
        [GlobalTaxWithheld] decimal(18,2) NULL,
        [DifferenceAmount] decimal(18,2) NULL,
        [DifferenceClass] nvarchar(60) NULL,
        [CalculationPublicId] uniqueidentifier NULL,
        [CalcSnapshotPublicId] uniqueidentifier NULL,
        [RuleVersionPublicId] uniqueidentifier NULL,
        [ConfigSnapshotPublicId] uniqueidentifier NULL,
        [StrategyCode] nvarchar(80) NULL,
        [Status] nvarchar(40) NOT NULL,
        [ReconciliationStatus] nvarchar(40) NULL,
        [ErrorCode] nvarchar(60) NULL,
        [ErrorMessage] nvarchar(2000) NULL,
        [TraceSummary] nvarchar(max) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_tax_PTIEmp_Created] DEFAULT SYSUTCDATETIME(),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_tax_PTIEmp_Del] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
    CREATE UNIQUE INDEX [UX_tax_PTIEmp_PublicId] ON [tax].[PayrollTaxIntegrationEmployee]([PublicId]);
    CREATE UNIQUE INDEX [UX_tax_PTIEmp_RunEmp]
        ON [tax].[PayrollTaxIntegrationEmployee]([IntegrationRunPublicId], [EmployeeId]) WHERE [IsDeleted]=0;
    CREATE NONCLUSTERED INDEX [IX_tax_PTIEmp_Company]
        ON [tax].[PayrollTaxIntegrationEmployee]([CompanyId], [Status]) WHERE [IsDeleted]=0;
END
GO

IF OBJECT_ID(N'tax.PayrollTaxActivation', N'U') IS NULL
BEGIN
    CREATE TABLE [tax].[PayrollTaxActivation]
    (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_tax_PayrollTaxActivation] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_tax_PTAct_PublicId] DEFAULT NEWSEQUENTIALID(),
        [CompanyId] bigint NOT NULL,
        [CountryCode] nvarchar(3) NOT NULL,
        [JurisdictionCode] nvarchar(40) NULL,
        [TaxPackCode] nvarchar(80) NULL,
        [TaxPackVersion] nvarchar(40) NULL,
        [TaxPackLegalStatus] nvarchar(40) NOT NULL CONSTRAINT [DF_tax_PTAct_Legal] DEFAULT N'Unvalidated',
        [ActivationMode] nvarchar(30) NOT NULL,
        [LifecycleStatus] nvarchar(40) NOT NULL,
        [FeatureWithholdingEnabled] bit NOT NULL CONSTRAINT [DF_tax_PTAct_WH] DEFAULT (0),
        [EffectiveFrom] date NULL,
        [EffectiveTo] date NULL,
        [ReadinessJson] nvarchar(max) NULL,
        [ReadinessPassed] bit NOT NULL CONSTRAINT [DF_tax_PTAct_Ready] DEFAULT (0),
        [RequestedBy] bigint NULL,
        [RequestedDate] datetime2(3) NULL,
        [ApprovedBy] bigint NULL,
        [ApprovedDate] datetime2(3) NULL,
        [RejectedBy] bigint NULL,
        [RejectedDate] datetime2(3) NULL,
        [RejectionReason] nvarchar(1000) NULL,
        [ActivatedBy] bigint NULL,
        [ActivatedDate] datetime2(3) NULL,
        [SuspendedBy] bigint NULL,
        [SuspendedDate] datetime2(3) NULL,
        [DeactivatedBy] bigint NULL,
        [DeactivatedDate] datetime2(3) NULL,
        [RollbackBy] bigint NULL,
        [RollbackDate] datetime2(3) NULL,
        [Reason] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_tax_PTAct_Created] DEFAULT SYSUTCDATETIME(),
        [ModifiedDate] datetime2(3) NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_tax_PTAct_Del] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
    CREATE UNIQUE INDEX [UX_tax_PTAct_PublicId] ON [tax].[PayrollTaxActivation]([PublicId]);
    CREATE UNIQUE INDEX [UX_tax_PTAct_CompanyCountry]
        ON [tax].[PayrollTaxActivation]([CompanyId], [CountryCode]) WHERE [IsDeleted]=0;
END
GO

IF OBJECT_ID(N'tax.PayrollTaxUatSession', N'U') IS NULL
BEGIN
    CREATE TABLE [tax].[PayrollTaxUatSession]
    (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_tax_PayrollTaxUatSession] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_tax_PTUat_PublicId] DEFAULT NEWSEQUENTIALID(),
        [CompanyId] bigint NOT NULL,
        [CountryCode] nvarchar(3) NOT NULL,
        [TaxYear] nvarchar(30) NULL,
        [PayrollRunPublicId] uniqueidentifier NULL,
        [PayrollRunId] bigint NULL,
        [IntegrationRunPublicId] uniqueidentifier NULL,
        [Status] nvarchar(40) NOT NULL,
        [TaxPackVersion] nvarchar(40) NULL,
        [ConfigSnapshotPublicId] uniqueidentifier NULL,
        [Notes] nvarchar(2000) NULL,
        [CreatedBy] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_tax_PTUat_Created] DEFAULT SYSUTCDATETIME(),
        [ApprovedBy] bigint NULL,
        [ApprovedDate] datetime2(3) NULL,
        [RejectedBy] bigint NULL,
        [RejectedDate] datetime2(3) NULL,
        [RejectionReason] nvarchar(1000) NULL,
        [CompletedDate] datetime2(3) NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_tax_PTUat_Del] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
    CREATE UNIQUE INDEX [UX_tax_PTUat_PublicId] ON [tax].[PayrollTaxUatSession]([PublicId]);
    CREATE NONCLUSTERED INDEX [IX_tax_PTUat_Company]
        ON [tax].[PayrollTaxUatSession]([CompanyId], [Status]) WHERE [IsDeleted]=0;
END
GO

IF OBJECT_ID(N'tax.PayrollTaxIntegrationAudit', N'U') IS NULL
BEGIN
    CREATE TABLE [tax].[PayrollTaxIntegrationAudit]
    (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_tax_PayrollTaxIntegrationAudit] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_tax_PTAud_PublicId] DEFAULT NEWSEQUENTIALID(),
        [CompanyId] bigint NULL,
        [EntityType] nvarchar(60) NOT NULL,
        [EntityPublicId] uniqueidentifier NULL,
        [Action] nvarchar(60) NOT NULL,
        [PreviousJson] nvarchar(max) NULL,
        [NewJson] nvarchar(max) NULL,
        [Notes] nvarchar(2000) NULL,
        [ChangedBy] bigint NULL,
        [ChangedDate] datetime2(3) NOT NULL CONSTRAINT [DF_tax_PTAud_Changed] DEFAULT SYSUTCDATETIME()
    );
    CREATE NONCLUSTERED INDEX [IX_tax_PTAud_Entity]
        ON [tax].[PayrollTaxIntegrationAudit]([EntityType], [EntityPublicId], [ChangedDate] DESC);
END
GO
