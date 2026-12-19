/* Global Payroll Phase 12 — Calculation Engine result table.
   Additive only under schema gp. Does NOT alter India V1 pay calculation tables. */

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = N'gp')
    EXEC(N'CREATE SCHEMA [gp]');
GO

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
        [TotalDeductions] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_PayrollCalculationResult_Deductions] DEFAULT ((0)),
        [NetPay] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_PayrollCalculationResult_Net] DEFAULT ((0)),
        [EmployerCost] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_PayrollCalculationResult_Employer] DEFAULT ((0)),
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
    CREATE INDEX [IX_gp_PayrollCalculationResult_Company_LE_Period]
        ON [gp].[PayrollCalculationResult]([CompanyId], [LegalEntityId], [PeriodStart], [PeriodEnd])
        WHERE [IsDeleted] = 0;
    CREATE INDEX [IX_gp_PayrollCalculationResult_Employee]
        ON [gp].[PayrollCalculationResult]([CompanyId], [EmployeeId], [PeriodStart])
        WHERE [IsDeleted] = 0;
END
GO
