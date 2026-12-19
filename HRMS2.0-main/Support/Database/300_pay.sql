SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET NOCOUNT ON;
GO

-- Module: Payroll (schema [pay])
-- Generated from tools/db/spec_*.py - do not edit by hand.

-- pay.PayrollPolicy: Payroll rules (frequency, cut-off, rounding).
IF OBJECT_ID(N'pay.PayrollPolicy', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[PayrollPolicy] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_PayrollPolicy] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_PayrollPolicy_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Code] nvarchar(50) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [CurrencyCode] char(3) NOT NULL CONSTRAINT [DF_pay_PayrollPolicy_CurrencyCode] DEFAULT (N'INR'),
        [PayFrequency] nvarchar(20) NOT NULL CONSTRAINT [DF_pay_PayrollPolicy_PayFrequency] DEFAULT (N'Monthly'),
        [PayrollDayMethod] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_PayrollPolicy_PayrollDayMethod] DEFAULT (N'WorkingDays'),
        [AttendanceCutoffDay] tinyint NULL,
        [PayDay] tinyint NULL,
        [RoundingMode] nvarchar(20) NOT NULL CONSTRAINT [DF_pay_PayrollPolicy_RoundingMode] DEFAULT (N'Nearest'),
        [RoundingPrecision] tinyint NOT NULL CONSTRAINT [DF_pay_PayrollPolicy_RoundingPrecision] DEFAULT (2),
        [TimeZoneId] nvarchar(64) NULL,
        [EffectiveFrom] date NOT NULL,
        [EffectiveTo] date NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_PayrollPolicy_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_PayrollPolicy_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_pay_PayrollPolicy_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_PayrollPolicy_Code' AND object_id = OBJECT_ID(N'pay.PayrollPolicy'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_PayrollPolicy_Code] ON [pay].[PayrollPolicy] ([CompanyId], [Code]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_PayrollPolicy_PublicId' AND object_id = OBJECT_ID(N'pay.PayrollPolicy'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_PayrollPolicy_PublicId] ON [pay].[PayrollPolicy] ([PublicId]);
GO

-- pay.PayrollComponent: Earning / deduction components. Absorbs legacy Allowance and Deduction tables.
IF OBJECT_ID(N'pay.PayrollComponent', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[PayrollComponent] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_PayrollComponent] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_PayrollComponent_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Code] nvarchar(50) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [ComponentType] nvarchar(20) NOT NULL CONSTRAINT [DF_pay_PayrollComponent_ComponentType] DEFAULT (N'Earning') CONSTRAINT [CK_pay_PayrollComponent_ComponentType] CHECK ([ComponentType] IN (N'Earning', N'Deduction', N'Employer', N'Reimbursement')),
        [FormulaType] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_PayrollComponent_FormulaType] DEFAULT (N'FixedAmount'),
        [FormulaExpression] nvarchar(1000) NULL,
        [DefaultAmount] decimal(18,2) NULL,
        [Percentage] decimal(9,4) NULL,
        [PercentageOf] nvarchar(50) NULL,
        [CapAmount] decimal(18,2) NULL,
        [IsTaxable] bit NOT NULL CONSTRAINT [DF_pay_PayrollComponent_IsTaxable] DEFAULT (0),
        [IsPfEligible] bit NOT NULL CONSTRAINT [DF_pay_PayrollComponent_IsPfEligible] DEFAULT (0),
        [IsEsiEligible] bit NOT NULL CONSTRAINT [DF_pay_PayrollComponent_IsEsiEligible] DEFAULT (0),
        [IsProratable] bit NOT NULL CONSTRAINT [DF_pay_PayrollComponent_IsProratable] DEFAULT (1),
        [DisplayOrder] int NOT NULL CONSTRAINT [DF_pay_PayrollComponent_DisplayOrder] DEFAULT (0),
        [EffectiveFrom] date NOT NULL,
        [EffectiveTo] date NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_PayrollComponent_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_PayrollComponent_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_pay_PayrollComponent_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_PayrollComponent_Code' AND object_id = OBJECT_ID(N'pay.PayrollComponent'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_PayrollComponent_Code] ON [pay].[PayrollComponent] ([CompanyId], [Code]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_PayrollComponent_PublicId' AND object_id = OBJECT_ID(N'pay.PayrollComponent'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_PayrollComponent_PublicId] ON [pay].[PayrollComponent] ([PublicId]);
GO

-- pay.SalaryStructure: Salary template. Typed scope FKs replace ScopeReferenceGuid.
IF OBJECT_ID(N'pay.SalaryStructure', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[SalaryStructure] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_SalaryStructure] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_SalaryStructure_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Code] nvarchar(50) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [CurrencyCode] char(3) NOT NULL CONSTRAINT [DF_pay_SalaryStructure_CurrencyCode] DEFAULT (N'INR'),
        [ScopeType] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_SalaryStructure_ScopeType] DEFAULT (N'Company') CONSTRAINT [CK_pay_SalaryStructure_ScopeType] CHECK ([ScopeType] IN (N'Company', N'Branch', N'Department', N'Designation')),
        [BranchId] bigint NULL,
        [DepartmentId] bigint NULL,
        [DesignationId] bigint NULL,
        [EffectiveFrom] date NOT NULL,
        [EffectiveTo] date NULL,
        [GrossSalary] decimal(18,2) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_SalaryStructure_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_SalaryStructure_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_pay_SalaryStructure_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [CK_pay_SalaryStructure_Scope] CHECK (([ScopeType] = N'Company') OR ([ScopeType] = N'Branch' AND [BranchId] IS NOT NULL) OR ([ScopeType] = N'Department' AND [DepartmentId] IS NOT NULL) OR ([ScopeType] = N'Designation' AND [DesignationId] IS NOT NULL))
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_SalaryStructure_Code' AND object_id = OBJECT_ID(N'pay.SalaryStructure'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_SalaryStructure_Code] ON [pay].[SalaryStructure] ([CompanyId], [Code]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_pay_SalaryStructure_BranchId' AND object_id = OBJECT_ID(N'pay.SalaryStructure'))
    CREATE NONCLUSTERED INDEX [IX_pay_SalaryStructure_BranchId] ON [pay].[SalaryStructure] ([BranchId]) WHERE [BranchId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_pay_SalaryStructure_DepartmentId' AND object_id = OBJECT_ID(N'pay.SalaryStructure'))
    CREATE NONCLUSTERED INDEX [IX_pay_SalaryStructure_DepartmentId] ON [pay].[SalaryStructure] ([DepartmentId]) WHERE [DepartmentId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_pay_SalaryStructure_DesignationId' AND object_id = OBJECT_ID(N'pay.SalaryStructure'))
    CREATE NONCLUSTERED INDEX [IX_pay_SalaryStructure_DesignationId] ON [pay].[SalaryStructure] ([DesignationId]) WHERE [DesignationId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_SalaryStructure_PublicId' AND object_id = OBJECT_ID(N'pay.SalaryStructure'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_SalaryStructure_PublicId] ON [pay].[SalaryStructure] ([PublicId]);
GO

-- pay.SalaryStructureComponent: Components of a structure (both keys are real bigint FKs now).
IF OBJECT_ID(N'pay.SalaryStructureComponent', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[SalaryStructureComponent] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_SalaryStructureComponent] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_SalaryStructureComponent_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [SalaryStructureId] bigint NOT NULL,
        [PayrollComponentId] bigint NOT NULL,
        [OverrideFormulaType] nvarchar(30) NULL,
        [OverrideAmount] decimal(18,2) NULL,
        [OverridePercentage] decimal(9,4) NULL,
        [OverridePercentageOf] nvarchar(50) NULL,
        [DisplayOrder] int NOT NULL CONSTRAINT [DF_pay_SalaryStructureComponent_DisplayOrder] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_SalaryStructureComponent_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_SalaryStructureComponent_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_pay_SalaryStructureComponent_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_SalaryStructureComponent_SalaryStructureId_PayrollComponentId' AND object_id = OBJECT_ID(N'pay.SalaryStructureComponent'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_SalaryStructureComponent_SalaryStructureId_PayrollComponentId] ON [pay].[SalaryStructureComponent] ([CompanyId], [SalaryStructureId], [PayrollComponentId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_pay_SalaryStructureComponent_PayrollComponentId' AND object_id = OBJECT_ID(N'pay.SalaryStructureComponent'))
    CREATE NONCLUSTERED INDEX [IX_pay_SalaryStructureComponent_PayrollComponentId] ON [pay].[SalaryStructureComponent] ([PayrollComponentId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_SalaryStructureComponent_PublicId' AND object_id = OBJECT_ID(N'pay.SalaryStructureComponent'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_SalaryStructureComponent_PublicId] ON [pay].[SalaryStructureComponent] ([PublicId]);
GO

-- pay.EmployeePayrollProfile: Payroll readiness of an employee.
IF OBJECT_ID(N'pay.EmployeePayrollProfile', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[EmployeePayrollProfile] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_EmployeePayrollProfile] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_EmployeePayrollProfile_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [PayrollPolicyId] bigint NULL,
        [CurrencyCode] char(3) NOT NULL CONSTRAINT [DF_pay_EmployeePayrollProfile_CurrencyCode] DEFAULT (N'INR'),
        [ReadinessStatus] nvarchar(40) NOT NULL CONSTRAINT [DF_pay_EmployeePayrollProfile_ReadinessStatus] DEFAULT (N'PendingSalaryAssignment'),
        [MissingRequirements] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_EmployeePayrollProfile_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_EmployeePayrollProfile_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_EmployeePayrollProfile_EmployeeId' AND object_id = OBJECT_ID(N'pay.EmployeePayrollProfile'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_EmployeePayrollProfile_EmployeeId] ON [pay].[EmployeePayrollProfile] ([CompanyId], [EmployeeId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_pay_EmployeePayrollProfile_PayrollPolicyId' AND object_id = OBJECT_ID(N'pay.EmployeePayrollProfile'))
    CREATE NONCLUSTERED INDEX [IX_pay_EmployeePayrollProfile_PayrollPolicyId] ON [pay].[EmployeePayrollProfile] ([PayrollPolicyId]) WHERE [PayrollPolicyId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_EmployeePayrollProfile_PublicId' AND object_id = OBJECT_ID(N'pay.EmployeePayrollProfile'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_EmployeePayrollProfile_PublicId] ON [pay].[EmployeePayrollProfile] ([PublicId]);
GO

-- pay.EmployeeSalary: One salary revision per employee (merges EmployeeSalaryMapping and PayrollSalaryDetail). Amounts encrypted.
IF OBJECT_ID(N'pay.EmployeeSalary', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[EmployeeSalary] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_EmployeeSalary] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_EmployeeSalary_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [SalaryStructureId] bigint NULL,
        [CurrencyCode] char(3) NOT NULL CONSTRAINT [DF_pay_EmployeeSalary_CurrencyCode] DEFAULT (N'INR'),
        [EffectiveFrom] date NOT NULL,
        [EffectiveTo] date NULL,
        [SalaryStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_EmployeeSalary_SalaryStatus] DEFAULT (N'Active') CONSTRAINT [CK_pay_EmployeeSalary_SalaryStatus] CHECK ([SalaryStatus] IN (N'Draft', N'Active', N'Superseded')),
        [EncryptedGrossSalary] nvarchar(500) NULL,
        [EncryptedTotalDeduction] nvarchar(500) NULL,
        [EncryptedNetSalary] nvarchar(500) NULL,
        [EncryptedAnnualCtc] nvarchar(500) NULL,
        [RevisionNotes] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_EmployeeSalary_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_EmployeeSalary_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [CK_pay_EmployeeSalary_Dates] CHECK ([EffectiveTo] IS NULL OR [EffectiveTo] >= [EffectiveFrom])
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_pay_EmployeeSalary_EmployeeId_EffectiveFrom' AND object_id = OBJECT_ID(N'pay.EmployeeSalary'))
    CREATE NONCLUSTERED INDEX [IX_pay_EmployeeSalary_EmployeeId_EffectiveFrom] ON [pay].[EmployeeSalary] ([CompanyId], [EmployeeId], [EffectiveFrom]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_pay_EmployeeSalary_SalaryStructureId' AND object_id = OBJECT_ID(N'pay.EmployeeSalary'))
    CREATE NONCLUSTERED INDEX [IX_pay_EmployeeSalary_SalaryStructureId] ON [pay].[EmployeeSalary] ([SalaryStructureId]) WHERE [SalaryStructureId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_EmployeeSalary_PublicId' AND object_id = OBJECT_ID(N'pay.EmployeeSalary'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_EmployeeSalary_PublicId] ON [pay].[EmployeeSalary] ([PublicId]);
GO

-- pay.EmployeeSalaryComponent: Replaces the 11 fixed Encrypted* columns: one row per component of a revision.
IF OBJECT_ID(N'pay.EmployeeSalaryComponent', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[EmployeeSalaryComponent] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_EmployeeSalaryComponent] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_EmployeeSalaryComponent_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeSalaryId] bigint NOT NULL,
        [PayrollComponentId] bigint NOT NULL,
        [EncryptedAmount] nvarchar(500) NOT NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_EmployeeSalaryComponent_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_EmployeeSalaryComponent_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_EmployeeSalaryComponent_EmployeeSalaryId_PayrollComponentId' AND object_id = OBJECT_ID(N'pay.EmployeeSalaryComponent'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_EmployeeSalaryComponent_EmployeeSalaryId_PayrollComponentId] ON [pay].[EmployeeSalaryComponent] ([CompanyId], [EmployeeSalaryId], [PayrollComponentId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_pay_EmployeeSalaryComponent_PayrollComponentId' AND object_id = OBJECT_ID(N'pay.EmployeeSalaryComponent'))
    CREATE NONCLUSTERED INDEX [IX_pay_EmployeeSalaryComponent_PayrollComponentId] ON [pay].[EmployeeSalaryComponent] ([PayrollComponentId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_EmployeeSalaryComponent_PublicId' AND object_id = OBJECT_ID(N'pay.EmployeeSalaryComponent'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_EmployeeSalaryComponent_PublicId] ON [pay].[EmployeeSalaryComponent] ([PublicId]);
GO

-- pay.PayrollRun: Payroll batch header.
IF OBJECT_ID(N'pay.PayrollRun', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[PayrollRun] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_PayrollRun] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_PayrollRun_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [RunCode] nvarchar(50) NOT NULL,
        [PeriodStart] date NOT NULL,
        [PeriodEnd] date NOT NULL,
        [PayDate] date NOT NULL,
        [CurrencyCode] char(3) NOT NULL CONSTRAINT [DF_pay_PayrollRun_CurrencyCode] DEFAULT (N'INR'),
        [PayrollPolicyId] bigint NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_PayrollRun_Status] DEFAULT (N'Draft') CONSTRAINT [CK_pay_PayrollRun_Status] CHECK ([Status] IN (N'Draft', N'Processing', N'Processed', N'Approved', N'Locked', N'Released', N'Cancelled')),
        [PayrollMonth] AS (MONTH([PeriodEnd])) PERSISTED,
        [PayrollYear] AS (YEAR([PeriodEnd])) PERSISTED,
        [TotalGross] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_PayrollRun_TotalGross] DEFAULT (0),
        [TotalDeductions] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_PayrollRun_TotalDeductions] DEFAULT (0),
        [TotalNet] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_PayrollRun_TotalNet] DEFAULT (0),
        [ProcessedDate] datetime2(3) NULL,
        [ProcessedByUserId] bigint NULL,
        [ApprovedDate] datetime2(3) NULL,
        [ApprovedByUserId] bigint NULL,
        [ReleasedDate] datetime2(3) NULL,
        [ReleasedByUserId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_PayrollRun_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_PayrollRun_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [CK_pay_PayrollRun_Period] CHECK ([PeriodEnd] >= [PeriodStart])
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_PayrollRun_RunCode' AND object_id = OBJECT_ID(N'pay.PayrollRun'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_PayrollRun_RunCode] ON [pay].[PayrollRun] ([CompanyId], [RunCode]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_pay_PayrollRun_PeriodEnd' AND object_id = OBJECT_ID(N'pay.PayrollRun'))
    CREATE NONCLUSTERED INDEX [IX_pay_PayrollRun_PeriodEnd] ON [pay].[PayrollRun] ([CompanyId], [PeriodEnd]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_pay_PayrollRun_PayrollPolicyId' AND object_id = OBJECT_ID(N'pay.PayrollRun'))
    CREATE NONCLUSTERED INDEX [IX_pay_PayrollRun_PayrollPolicyId] ON [pay].[PayrollRun] ([PayrollPolicyId]) WHERE [PayrollPolicyId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_pay_PayrollRun_ProcessedByUserId' AND object_id = OBJECT_ID(N'pay.PayrollRun'))
    CREATE NONCLUSTERED INDEX [IX_pay_PayrollRun_ProcessedByUserId] ON [pay].[PayrollRun] ([ProcessedByUserId]) WHERE [ProcessedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_pay_PayrollRun_ApprovedByUserId' AND object_id = OBJECT_ID(N'pay.PayrollRun'))
    CREATE NONCLUSTERED INDEX [IX_pay_PayrollRun_ApprovedByUserId] ON [pay].[PayrollRun] ([ApprovedByUserId]) WHERE [ApprovedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_pay_PayrollRun_ReleasedByUserId' AND object_id = OBJECT_ID(N'pay.PayrollRun'))
    CREATE NONCLUSTERED INDEX [IX_pay_PayrollRun_ReleasedByUserId] ON [pay].[PayrollRun] ([ReleasedByUserId]) WHERE [ReleasedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_PayrollRun_PublicId' AND object_id = OBJECT_ID(N'pay.PayrollRun'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_PayrollRun_PublicId] ON [pay].[PayrollRun] ([PublicId]);
GO

-- pay.PayrollLine: One row per employee per run.
IF OBJECT_ID(N'pay.PayrollLine', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[PayrollLine] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_PayrollLine] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_PayrollLine_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [PayrollRunId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [PayableDays] decimal(6,2) NULL,
        [LopDays] decimal(6,2) NULL,
        [WorkingDays] decimal(6,2) NULL,
        [DaysWorked] decimal(6,2) NULL,
        [LeaveDays] decimal(6,2) NULL,
        [LateDays] decimal(6,2) NULL,
        [PaidLeaveDays] decimal(6,2) NULL,
        [NightShiftDays] decimal(6,2) NULL,
        [MasterSalary] decimal(18,2) NULL,
        [GrossAmount] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_PayrollLine_GrossAmount] DEFAULT (0),
        [TotalDeductions] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_PayrollLine_TotalDeductions] DEFAULT (0),
        [NetAmount] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_PayrollLine_NetAmount] DEFAULT (0),
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_PayrollLine_Status] DEFAULT (N'Draft'),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_PayrollLine_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_PayrollLine_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_PayrollLine_PayrollRunId_EmployeeId' AND object_id = OBJECT_ID(N'pay.PayrollLine'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_PayrollLine_PayrollRunId_EmployeeId] ON [pay].[PayrollLine] ([CompanyId], [PayrollRunId], [EmployeeId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_pay_PayrollLine_EmployeeId' AND object_id = OBJECT_ID(N'pay.PayrollLine'))
    CREATE NONCLUSTERED INDEX [IX_pay_PayrollLine_EmployeeId] ON [pay].[PayrollLine] ([CompanyId], [EmployeeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_PayrollLine_PublicId' AND object_id = OBJECT_ID(N'pay.PayrollLine'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_PayrollLine_PublicId] ON [pay].[PayrollLine] ([PublicId]);
GO

-- pay.PayrollLineComponent: Component breakdown of a payroll line.
IF OBJECT_ID(N'pay.PayrollLineComponent', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[PayrollLineComponent] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_PayrollLineComponent] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_PayrollLineComponent_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [PayrollLineId] bigint NOT NULL,
        [PayrollComponentId] bigint NOT NULL,
        [ComponentType] nvarchar(20) NOT NULL CONSTRAINT [CK_pay_PayrollLineComponent_ComponentType] CHECK ([ComponentType] IN (N'Earning', N'Deduction', N'Employer', N'Reimbursement')),
        [Amount] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_PayrollLineComponent_Amount] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_PayrollLineComponent_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_PayrollLineComponent_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_PayrollLineComponent_PayrollLineId_PayrollComponentId' AND object_id = OBJECT_ID(N'pay.PayrollLineComponent'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_PayrollLineComponent_PayrollLineId_PayrollComponentId] ON [pay].[PayrollLineComponent] ([CompanyId], [PayrollLineId], [PayrollComponentId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_pay_PayrollLineComponent_PayrollComponentId' AND object_id = OBJECT_ID(N'pay.PayrollLineComponent'))
    CREATE NONCLUSTERED INDEX [IX_pay_PayrollLineComponent_PayrollComponentId] ON [pay].[PayrollLineComponent] ([PayrollComponentId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_PayrollLineComponent_PublicId' AND object_id = OBJECT_ID(N'pay.PayrollLineComponent'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_PayrollLineComponent_PublicId] ON [pay].[PayrollLineComponent] ([PublicId]);
GO

-- pay.Payslip: Published document of a payroll line (amounts read from the line).
IF OBJECT_ID(N'pay.Payslip', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[Payslip] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_Payslip] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_Payslip_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [PayrollLineId] bigint NOT NULL,
        [PayslipNumber] nvarchar(50) NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_Payslip_Status] DEFAULT (N'Draft') CONSTRAINT [CK_pay_Payslip_Status] CHECK ([Status] IN (N'Draft', N'Published')),
        [PublishedDate] datetime2(3) NULL,
        [FileStorageId] bigint NULL,
        [FirstViewedDate] datetime2(3) NULL,
        [RevisionNumber] int NOT NULL CONSTRAINT [DF_pay_Payslip_RevisionNumber] DEFAULT (1),
        [PasswordType] nvarchar(20) NOT NULL CONSTRAINT [DF_pay_Payslip_PasswordType] DEFAULT (N'Pan'),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_Payslip_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_Payslip_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_Payslip_PayrollLineId' AND object_id = OBJECT_ID(N'pay.Payslip'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_Payslip_PayrollLineId] ON [pay].[Payslip] ([CompanyId], [PayrollLineId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_pay_Payslip_FileStorageId' AND object_id = OBJECT_ID(N'pay.Payslip'))
    CREATE NONCLUSTERED INDEX [IX_pay_Payslip_FileStorageId] ON [pay].[Payslip] ([FileStorageId]) WHERE [FileStorageId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_Payslip_PublicId' AND object_id = OBJECT_ID(N'pay.Payslip'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_Payslip_PublicId] ON [pay].[Payslip] ([PublicId]);
GO

-- pay.PayrollAdjustment: Arrears / corrections applied to a later run.
IF OBJECT_ID(N'pay.PayrollAdjustment', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[PayrollAdjustment] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_PayrollAdjustment] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_PayrollAdjustment_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [SourcePayrollRunId] bigint NULL,
        [ApplyPayrollRunId] bigint NULL,
        [AdjustmentType] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_PayrollAdjustment_AdjustmentType] DEFAULT (N'Arrears'),
        [Amount] decimal(18,2) NOT NULL,
        [CurrencyCode] char(3) NOT NULL CONSTRAINT [DF_pay_PayrollAdjustment_CurrencyCode] DEFAULT (N'INR'),
        [Reason] nvarchar(500) NOT NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_PayrollAdjustment_Status] DEFAULT (N'Pending'),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_PayrollAdjustment_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_PayrollAdjustment_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_pay_PayrollAdjustment_EmployeeId' AND object_id = OBJECT_ID(N'pay.PayrollAdjustment'))
    CREATE NONCLUSTERED INDEX [IX_pay_PayrollAdjustment_EmployeeId] ON [pay].[PayrollAdjustment] ([CompanyId], [EmployeeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_pay_PayrollAdjustment_SourcePayrollRunId' AND object_id = OBJECT_ID(N'pay.PayrollAdjustment'))
    CREATE NONCLUSTERED INDEX [IX_pay_PayrollAdjustment_SourcePayrollRunId] ON [pay].[PayrollAdjustment] ([SourcePayrollRunId]) WHERE [SourcePayrollRunId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_pay_PayrollAdjustment_ApplyPayrollRunId' AND object_id = OBJECT_ID(N'pay.PayrollAdjustment'))
    CREATE NONCLUSTERED INDEX [IX_pay_PayrollAdjustment_ApplyPayrollRunId] ON [pay].[PayrollAdjustment] ([ApplyPayrollRunId]) WHERE [ApplyPayrollRunId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_PayrollAdjustment_PublicId' AND object_id = OBJECT_ID(N'pay.PayrollAdjustment'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_PayrollAdjustment_PublicId] ON [pay].[PayrollAdjustment] ([PublicId]);
GO

-- pay.Bonus: Bonuses.
IF OBJECT_ID(N'pay.Bonus', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[Bonus] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_Bonus] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_Bonus_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [BonusType] nvarchar(60) NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [BonusDate] date NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_Bonus_Status] DEFAULT (N'Pending'),
        [ApplyPayrollRunId] bigint NULL,
        [Remarks] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_Bonus_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_Bonus_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_pay_Bonus_EmployeeId' AND object_id = OBJECT_ID(N'pay.Bonus'))
    CREATE NONCLUSTERED INDEX [IX_pay_Bonus_EmployeeId] ON [pay].[Bonus] ([CompanyId], [EmployeeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_pay_Bonus_ApplyPayrollRunId' AND object_id = OBJECT_ID(N'pay.Bonus'))
    CREATE NONCLUSTERED INDEX [IX_pay_Bonus_ApplyPayrollRunId] ON [pay].[Bonus] ([ApplyPayrollRunId]) WHERE [ApplyPayrollRunId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_Bonus_PublicId' AND object_id = OBJECT_ID(N'pay.Bonus'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_Bonus_PublicId] ON [pay].[Bonus] ([PublicId]);
GO

-- pay.Loan: Employee loans.
IF OBJECT_ID(N'pay.Loan', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[Loan] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_Loan] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_Loan_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [LoanType] nvarchar(60) NOT NULL,
        [PrincipalAmount] decimal(18,2) NOT NULL,
        [InterestRate] decimal(7,4) NOT NULL CONSTRAINT [DF_pay_Loan_InterestRate] DEFAULT (0),
        [TenureMonths] int NOT NULL,
        [MonthlyInstallment] decimal(18,2) NOT NULL,
        [StartDate] date NOT NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_Loan_Status] DEFAULT (N'Active'),
        [OutstandingBalance] decimal(18,2) NOT NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_Loan_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_Loan_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_pay_Loan_EmployeeId_Status' AND object_id = OBJECT_ID(N'pay.Loan'))
    CREATE NONCLUSTERED INDEX [IX_pay_Loan_EmployeeId_Status] ON [pay].[Loan] ([CompanyId], [EmployeeId], [Status]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_Loan_PublicId' AND object_id = OBJECT_ID(N'pay.Loan'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_Loan_PublicId] ON [pay].[Loan] ([PublicId]);
GO

-- pay.TaxDeclaration: Investment declarations.
IF OBJECT_ID(N'pay.TaxDeclaration', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[TaxDeclaration] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_TaxDeclaration] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_TaxDeclaration_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [FinancialYear] nvarchar(9) NOT NULL,
        [RegimeType] nvarchar(10) NOT NULL CONSTRAINT [DF_pay_TaxDeclaration_RegimeType] DEFAULT (N'Old') CONSTRAINT [CK_pay_TaxDeclaration_RegimeType] CHECK ([RegimeType] IN (N'Old', N'New')),
        [DeclaredAmount] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_TaxDeclaration_DeclaredAmount] DEFAULT (0),
        [ApprovedAmount] decimal(18,2) NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_TaxDeclaration_Status] DEFAULT (N'Draft'),
        [SubmittedDate] datetime2(3) NULL,
        [ApprovedDate] datetime2(3) NULL,
        [ApprovedByUserId] bigint NULL,
        [ProofSubmitted] bit NOT NULL CONSTRAINT [DF_pay_TaxDeclaration_ProofSubmitted] DEFAULT (0),
        [Remarks] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_TaxDeclaration_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_TaxDeclaration_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_TaxDeclaration_EmployeeId_FinancialYear' AND object_id = OBJECT_ID(N'pay.TaxDeclaration'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_TaxDeclaration_EmployeeId_FinancialYear] ON [pay].[TaxDeclaration] ([CompanyId], [EmployeeId], [FinancialYear]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_pay_TaxDeclaration_ApprovedByUserId' AND object_id = OBJECT_ID(N'pay.TaxDeclaration'))
    CREATE NONCLUSTERED INDEX [IX_pay_TaxDeclaration_ApprovedByUserId] ON [pay].[TaxDeclaration] ([ApprovedByUserId]) WHERE [ApprovedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_TaxDeclaration_PublicId' AND object_id = OBJECT_ID(N'pay.TaxDeclaration'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_TaxDeclaration_PublicId] ON [pay].[TaxDeclaration] ([PublicId]);
GO

-- pay.TaxSlab: Income-tax slabs.
IF OBJECT_ID(N'pay.TaxSlab', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[TaxSlab] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_TaxSlab] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_TaxSlab_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [FinancialYear] nvarchar(9) NOT NULL,
        [RegimeType] nvarchar(10) NOT NULL CONSTRAINT [DF_pay_TaxSlab_RegimeType] DEFAULT (N'Old') CONSTRAINT [CK_pay_TaxSlab_RegimeType] CHECK ([RegimeType] IN (N'Old', N'New')),
        [SlabFrom] decimal(18,2) NOT NULL,
        [SlabTo] decimal(18,2) NULL,
        [TaxRate] decimal(5,2) NOT NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_TaxSlab_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_TaxSlab_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_pay_TaxSlab_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [CK_pay_TaxSlab_Range] CHECK ([SlabTo] IS NULL OR [SlabTo] > [SlabFrom])
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_TaxSlab_FinancialYear_RegimeType_SlabFrom' AND object_id = OBJECT_ID(N'pay.TaxSlab'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_TaxSlab_FinancialYear_RegimeType_SlabFrom] ON [pay].[TaxSlab] ([CompanyId], [FinancialYear], [RegimeType], [SlabFrom]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_TaxSlab_PublicId' AND object_id = OBJECT_ID(N'pay.TaxSlab'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_TaxSlab_PublicId] ON [pay].[TaxSlab] ([PublicId]);
GO

-- pay.PayrollStatutoryRule: Statutory deduction rules (PF, ESI, PT ...).
IF OBJECT_ID(N'pay.PayrollStatutoryRule', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[PayrollStatutoryRule] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_PayrollStatutoryRule] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_PayrollStatutoryRule_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [RuleCode] nvarchar(50) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [RuleType] nvarchar(30) NOT NULL CONSTRAINT [CK_pay_PayrollStatutoryRule_RuleType] CHECK ([RuleType] IN (N'PF', N'ESI', N'PT', N'LWF', N'TDS', N'Gratuity', N'Other')),
        [State] nvarchar(100) NULL,
        [MinSalary] decimal(18,2) NULL,
        [MaxSalary] decimal(18,2) NULL,
        [EmployeeRate] decimal(7,4) NULL,
        [EmployerRate] decimal(7,4) NULL,
        [FixedAmount] decimal(18,2) NULL,
        [EffectiveFrom] date NOT NULL,
        [EffectiveTo] date NULL,
        [Notes] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_PayrollStatutoryRule_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_PayrollStatutoryRule_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_pay_PayrollStatutoryRule_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_PayrollStatutoryRule_RuleCode_EffectiveFrom' AND object_id = OBJECT_ID(N'pay.PayrollStatutoryRule'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_PayrollStatutoryRule_RuleCode_EffectiveFrom] ON [pay].[PayrollStatutoryRule] ([CompanyId], [RuleCode], [EffectiveFrom]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_PayrollStatutoryRule_PublicId' AND object_id = OBJECT_ID(N'pay.PayrollStatutoryRule'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_PayrollStatutoryRule_PublicId] ON [pay].[PayrollStatutoryRule] ([PublicId]);
GO

-- pay.PayrollSecuritySetting: Second-factor password guarding payroll screens (one active row per company).
IF OBJECT_ID(N'pay.PayrollSecuritySetting', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[PayrollSecuritySetting] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_PayrollSecuritySetting] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_PayrollSecuritySetting_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EncryptedPayrollPassword] nvarchar(1000) NOT NULL,
        [PasswordSalt] nvarchar(500) NOT NULL,
        [PasswordNonce] nvarchar(500) NOT NULL,
        [PasswordTag] nvarchar(500) NOT NULL,
        [SecurityKeyHash] nvarchar(500) NOT NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_PayrollSecuritySetting_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_PayrollSecuritySetting_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_pay_PayrollSecuritySetting_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_PayrollSecuritySetting_PublicId' AND object_id = OBJECT_ID(N'pay.PayrollSecuritySetting'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_PayrollSecuritySetting_PublicId] ON [pay].[PayrollSecuritySetting] ([PublicId]);
GO

-- pay.PayrollSecureSession: Unlocked payroll sessions.
IF OBJECT_ID(N'pay.PayrollSecureSession', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[PayrollSecureSession] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_PayrollSecureSession] PRIMARY KEY,
        [CompanyId] bigint NOT NULL,
        [UserId] bigint NOT NULL,
        [SessionTokenHash] nvarchar(128) NOT NULL,
        [ExpiresAt] datetime2(3) NOT NULL,
        [InvalidatedAt] datetime2(3) NULL,
        [InvalidationReason] nvarchar(200) NULL,
        [IpAddress] nvarchar(64) NULL,
        [UserAgent] nvarchar(512) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_PayrollSecureSession_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_pay_PayrollSecureSession_UserId_ExpiresAt' AND object_id = OBJECT_ID(N'pay.PayrollSecureSession'))
    CREATE NONCLUSTERED INDEX [IX_pay_PayrollSecureSession_UserId_ExpiresAt] ON [pay].[PayrollSecureSession] ([CompanyId], [UserId], [ExpiresAt]);
GO

-- pay.PayrollAuditLog: Access audit for payroll data.
IF OBJECT_ID(N'pay.PayrollAuditLog', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[PayrollAuditLog] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_PayrollAuditLog] PRIMARY KEY,
        [CompanyId] bigint NOT NULL,
        [UserId] bigint NULL,
        [EmployeeId] bigint NULL,
        [ActionType] nvarchar(60) NOT NULL,
        [ActionStatus] nvarchar(30) NOT NULL,
        [Reason] nvarchar(500) NULL,
        [IpAddress] nvarchar(64) NULL,
        [UserAgent] nvarchar(512) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_PayrollAuditLog_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_pay_PayrollAuditLog_CreatedDate' AND object_id = OBJECT_ID(N'pay.PayrollAuditLog'))
    CREATE NONCLUSTERED INDEX [IX_pay_PayrollAuditLog_CreatedDate] ON [pay].[PayrollAuditLog] ([CompanyId], [CreatedDate]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_pay_PayrollAuditLog_EmployeeId' AND object_id = OBJECT_ID(N'pay.PayrollAuditLog'))
    CREATE NONCLUSTERED INDEX [IX_pay_PayrollAuditLog_EmployeeId] ON [pay].[PayrollAuditLog] ([CompanyId], [EmployeeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_pay_PayrollAuditLog_UserId' AND object_id = OBJECT_ID(N'pay.PayrollAuditLog'))
    CREATE NONCLUSTERED INDEX [IX_pay_PayrollAuditLog_UserId] ON [pay].[PayrollAuditLog] ([UserId]) WHERE [UserId] IS NOT NULL;
GO

