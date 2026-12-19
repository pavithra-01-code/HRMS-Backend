-- Additive TDS annual account + monthly calculation history (safe to re-run).
IF OBJECT_ID(N'pay.EmployeeTdsAnnualAccount', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[EmployeeTdsAnnualAccount] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_EmployeeTdsAnnualAccount] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_EmployeeTdsAnnualAccount_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [FinancialYear] nvarchar(20) NOT NULL,
        [TaxRegime] nvarchar(20) NULL,
        [CalculationMode] nvarchar(20) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsAnnualAccount_Mode] DEFAULT (N'Yearly'),
        [EstimatedAnnualTaxableIncome] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsAnnualAccount_Est] DEFAULT ((0)),
        [YtdTaxableIncome] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsAnnualAccount_YtdTax] DEFAULT ((0)),
        [AnnualTaxLiability] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsAnnualAccount_Liability] DEFAULT ((0)),
        [YtdTdsDeducted] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsAnnualAccount_YtdTds] DEFAULT ((0)),
        [RemainingTax] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsAnnualAccount_Remain] DEFAULT ((0)),
        [RemainingSalaryPayments] int NOT NULL CONSTRAINT [DF_pay_EmployeeTdsAnnualAccount_Payments] DEFAULT ((0)),
        [TdsStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsAnnualAccount_Status] DEFAULT (N'Active'),
        [HoldReason] nvarchar(500) NULL,
        [HoldEffectiveFrom] date NULL,
        [HoldBy] bigint NULL,
        [ExpectedRejoinDate] date NULL,
        [ActualRejoinDate] date NULL,
        [ApplicableRulePublicId] uniqueidentifier NULL,
        [ApplicableRuleCode] nvarchar(50) NULL,
        [LastCalculatedAt] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsAnnualAccount_Created] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_EmployeeTdsAnnualAccount_Deleted] DEFAULT ((0)),
        [VersionNo] rowversion NOT NULL
    );
    CREATE UNIQUE INDEX [UX_pay_EmployeeTdsAnnualAccount_PublicId] ON [pay].[EmployeeTdsAnnualAccount]([PublicId]);
    CREATE UNIQUE INDEX [UX_pay_EmployeeTdsAnnualAccount_EmpFy]
        ON [pay].[EmployeeTdsAnnualAccount]([CompanyId], [EmployeeId], [FinancialYear])
        WHERE [IsDeleted] = 0;
END

IF OBJECT_ID(N'pay.EmployeeTdsCalculationHistory', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[EmployeeTdsCalculationHistory] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_EmployeeTdsCalculationHistory] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_EmployeeTdsHistory_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [PayrollRunId] bigint NULL,
        [PayrollLineId] bigint NULL,
        [FinancialYear] nvarchar(20) NOT NULL,
        [CalculationMode] nvarchar(20) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsHistory_Mode] DEFAULT (N'Yearly'),
        [MonthlyTaxableIncome] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsHistory_Monthly] DEFAULT ((0)),
        [EstimatedAnnualTaxableIncome] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsHistory_Est] DEFAULT ((0)),
        [AnnualTaxLiability] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsHistory_Liability] DEFAULT ((0)),
        [PreviousTdsDeducted] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsHistory_Prev] DEFAULT ((0)),
        [CurrentTds] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsHistory_Current] DEFAULT ((0)),
        [RemainingTax] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsHistory_Remain] DEFAULT ((0)),
        [RemainingSalaryPayments] int NOT NULL CONSTRAINT [DF_pay_EmployeeTdsHistory_Payments] DEFAULT ((0)),
        [CalculationVersion] nvarchar(40) NULL,
        [DetailJson] nvarchar(max) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsHistory_Created] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_EmployeeTdsHistory_Deleted] DEFAULT ((0))
    );
    CREATE UNIQUE INDEX [UX_pay_EmployeeTdsCalculationHistory_PublicId] ON [pay].[EmployeeTdsCalculationHistory]([PublicId]);
    CREATE INDEX [IX_pay_EmployeeTdsHistory_EmpFy]
        ON [pay].[EmployeeTdsCalculationHistory]([CompanyId], [EmployeeId], [FinancialYear]);
    CREATE UNIQUE INDEX [UX_pay_EmployeeTdsHistory_RunEmp]
        ON [pay].[EmployeeTdsCalculationHistory]([CompanyId], [PayrollRunId], [EmployeeId])
        WHERE [PayrollRunId] IS NOT NULL AND [IsDeleted] = 0;
END
