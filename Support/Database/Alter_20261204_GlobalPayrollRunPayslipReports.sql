/* Global Payroll Phases 13–15 — Run Desk, Payslips, Reports & Audit.
   Additive only under schema gp. Does NOT alter India V1 pay calculation tables. */

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = N'gp')
    EXEC(N'CREATE SCHEMA [gp]');
GO

-- Phase 12 storage used by Phase 13–15 (calculation traces / run-line FK)
IF OBJECT_ID(N'gp.PayrollCalculationResult', N'U') IS NULL
BEGIN
    CREATE TABLE [gp].[PayrollCalculationResult] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_PayrollCalculationResult] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_PayrollCalculationResult_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [LegalEntityId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [EmployeePublicId] uniqueidentifier NOT NULL,
        [PeriodStart] date NOT NULL,
        [PeriodEnd] date NOT NULL,
        [Gross] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_PayrollCalculationResult_Gross] DEFAULT ((0)),
        [Taxable] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_PayrollCalculationResult_Taxable] DEFAULT ((0)),
        [TotalDeductions] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_PayrollCalculationResult_Ded] DEFAULT ((0)),
        [NetPay] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_PayrollCalculationResult_Net] DEFAULT ((0)),
        [EmployerCost] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_PayrollCalculationResult_EmpCost] DEFAULT ((0)),
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_PayrollCalculationResult_Status] DEFAULT (N'Completed'),
        [ProfileVersionRefsJson] nvarchar(max) NULL,
        [EngineVersion] nvarchar(40) NOT NULL CONSTRAINT [DF_gp_PayrollCalculationResult_Engine] DEFAULT (N'gp-calc-1.0.0'),
        [TraceJson] nvarchar(max) NULL,
        [ComponentBreakdownJson] nvarchar(max) NULL,
        [CountryCode] nvarchar(2) NULL,
        [CurrencyCode] varchar(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_PayrollCalculationResult_Created] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_PayrollCalculationResult_Deleted] DEFAULT ((0)),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [FK_gp_PayrollCalculationResult_LegalEntity]
            FOREIGN KEY ([LegalEntityId]) REFERENCES [gp].[LegalEntity]([Id])
    );
    CREATE UNIQUE INDEX [UX_gp_PayrollCalculationResult_PublicId]
        ON [gp].[PayrollCalculationResult]([PublicId]);
    CREATE INDEX [IX_gp_PayrollCalculationResult_Company]
        ON [gp].[PayrollCalculationResult]([CompanyId], [PeriodStart], [PeriodEnd]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'gp.PayrollRun', N'U') IS NULL
BEGIN
    CREATE TABLE [gp].[PayrollRun] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_PayrollRun] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_PayrollRun_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [LegalEntityId] bigint NOT NULL,
        [PayrollGroup] nvarchar(80) NULL,
        [PeriodStart] date NOT NULL,
        [PeriodEnd] date NOT NULL,
        [PayDate] date NULL,
        [Frequency] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_PayrollRun_Frequency] DEFAULT (N'Monthly'),
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_PayrollRun_Status] DEFAULT (N'Draft'),
        [CountryPackVersionId] bigint NULL,
        [TemplateVersionId] bigint NULL,
        [ProfileId] bigint NULL,
        [EngineVersion] nvarchar(40) NOT NULL CONSTRAINT [DF_gp_PayrollRun_Engine] DEFAULT (N'gp-run-1.0.0'),
        [EmployeeCount] int NOT NULL CONSTRAINT [DF_gp_PayrollRun_EmpCount] DEFAULT ((0)),
        [TotalGross] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_PayrollRun_Gross] DEFAULT ((0)),
        [TotalNet] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_PayrollRun_Net] DEFAULT ((0)),
        [TotalEmployerCost] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_PayrollRun_EmpCost] DEFAULT ((0)),
        [AttendanceSnapshotJson] nvarchar(max) NULL,
        [AllowControlledAdjustment] bit NOT NULL CONSTRAINT [DF_gp_PayrollRun_Adj] DEFAULT ((0)),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_PayrollRun_Created] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_PayrollRun_Deleted] DEFAULT ((0)),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [FK_gp_PayrollRun_LegalEntity]
            FOREIGN KEY ([LegalEntityId]) REFERENCES [gp].[LegalEntity]([Id]),
        CONSTRAINT [FK_gp_PayrollRun_Profile]
            FOREIGN KEY ([ProfileId]) REFERENCES [gp].[PayrollConfigurationProfile]([Id])
    );
    CREATE UNIQUE INDEX [UX_gp_PayrollRun_PublicId] ON [gp].[PayrollRun]([PublicId]);
    CREATE INDEX [IX_gp_PayrollRun_Company]
        ON [gp].[PayrollRun]([CompanyId], [LegalEntityId], [Status], [PeriodStart]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'gp.PayrollRunLine', N'U') IS NULL
BEGIN
    CREATE TABLE [gp].[PayrollRunLine] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_PayrollRunLine] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_PayrollRunLine_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [RunId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [EmployeePublicId] uniqueidentifier NOT NULL,
        [EmployeeCode] nvarchar(30) NULL,
        [EmployeeName] nvarchar(200) NULL,
        [Gross] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_PayrollRunLine_Gross] DEFAULT ((0)),
        [Deductions] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_PayrollRunLine_Ded] DEFAULT ((0)),
        [Net] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_PayrollRunLine_Net] DEFAULT ((0)),
        [EmployerCost] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_PayrollRunLine_EmpCost] DEFAULT ((0)),
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_PayrollRunLine_Status] DEFAULT (N'Pending'),
        [CalculationResultId] bigint NULL,
        [BreakdownJson] nvarchar(max) NULL,
        [ErrorsJson] nvarchar(max) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_PayrollRunLine_Created] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_PayrollRunLine_Deleted] DEFAULT ((0)),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [FK_gp_PayrollRunLine_Run]
            FOREIGN KEY ([RunId]) REFERENCES [gp].[PayrollRun]([Id]),
        CONSTRAINT [FK_gp_PayrollRunLine_CalcResult]
            FOREIGN KEY ([CalculationResultId]) REFERENCES [gp].[PayrollCalculationResult]([Id])
    );
    CREATE UNIQUE INDEX [UX_gp_PayrollRunLine_PublicId] ON [gp].[PayrollRunLine]([PublicId]);
    CREATE INDEX [IX_gp_PayrollRunLine_Run]
        ON [gp].[PayrollRunLine]([RunId], [EmployeeId]) WHERE [IsDeleted] = 0;
    CREATE INDEX [IX_gp_PayrollRunLine_Company]
        ON [gp].[PayrollRunLine]([CompanyId], [EmployeeId]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'gp.PayrollRunActivity', N'U') IS NULL
BEGIN
    CREATE TABLE [gp].[PayrollRunActivity] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_PayrollRunActivity] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_PayrollRunActivity_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [RunId] bigint NOT NULL,
        [Action] nvarchar(40) NOT NULL,
        [Summary] nvarchar(500) NOT NULL,
        [ActorUserId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_PayrollRunActivity_Created] DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [FK_gp_PayrollRunActivity_Run]
            FOREIGN KEY ([RunId]) REFERENCES [gp].[PayrollRun]([Id])
    );
    CREATE UNIQUE INDEX [UX_gp_PayrollRunActivity_PublicId]
        ON [gp].[PayrollRunActivity]([PublicId]);
    CREATE INDEX [IX_gp_PayrollRunActivity_Run]
        ON [gp].[PayrollRunActivity]([RunId], [CreatedDate] DESC);
    CREATE INDEX [IX_gp_PayrollRunActivity_Company]
        ON [gp].[PayrollRunActivity]([CompanyId], [CreatedDate] DESC);
END
GO

IF OBJECT_ID(N'gp.Payslip', N'U') IS NULL
BEGIN
    CREATE TABLE [gp].[Payslip] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_Payslip] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_Payslip_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [RunId] bigint NOT NULL,
        [RunLineId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [EmployeePublicId] uniqueidentifier NOT NULL,
        [LegalEntityId] bigint NOT NULL,
        [PeriodStart] date NOT NULL,
        [PeriodEnd] date NOT NULL,
        [CurrencyCode] varchar(3) NOT NULL CONSTRAINT [DF_gp_Payslip_Currency] DEFAULT ('INR'),
        [NetPay] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_Payslip_Net] DEFAULT ((0)),
        [ContentJson] nvarchar(max) NOT NULL CONSTRAINT [DF_gp_Payslip_Content] DEFAULT (N'{}'),
        [PdfPath] nvarchar(500) NULL,
        [Version] int NOT NULL CONSTRAINT [DF_gp_Payslip_Version] DEFAULT ((1)),
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_Payslip_Status] DEFAULT (N'Generated'),
        [ReleasedAt] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_Payslip_Created] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_Payslip_Deleted] DEFAULT ((0)),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [FK_gp_Payslip_Run]
            FOREIGN KEY ([RunId]) REFERENCES [gp].[PayrollRun]([Id]),
        CONSTRAINT [FK_gp_Payslip_RunLine]
            FOREIGN KEY ([RunLineId]) REFERENCES [gp].[PayrollRunLine]([Id]),
        CONSTRAINT [FK_gp_Payslip_LegalEntity]
            FOREIGN KEY ([LegalEntityId]) REFERENCES [gp].[LegalEntity]([Id])
    );
    CREATE UNIQUE INDEX [UX_gp_Payslip_PublicId] ON [gp].[Payslip]([PublicId]);
    CREATE INDEX [IX_gp_Payslip_Company_Run]
        ON [gp].[Payslip]([CompanyId], [RunId], [Status]) WHERE [IsDeleted] = 0;
    CREATE INDEX [IX_gp_Payslip_Employee]
        ON [gp].[Payslip]([CompanyId], [EmployeeId], [PeriodStart]) WHERE [IsDeleted] = 0;
END
GO
