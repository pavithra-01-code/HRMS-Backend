SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
GO

IF COL_LENGTH(N'pay.PayrollComponent', N'PercentageOf') IS NULL
    ALTER TABLE [pay].[PayrollComponent] ADD [PercentageOf] nvarchar(50) NULL;
GO
IF COL_LENGTH(N'pay.SalaryStructureComponent', N'OverridePercentageOf') IS NULL
    ALTER TABLE [pay].[SalaryStructureComponent] ADD [OverridePercentageOf] nvarchar(50) NULL;
GO

IF COL_LENGTH(N'pay.PayrollLine', N'WorkingDays') IS NULL
    ALTER TABLE [pay].[PayrollLine] ADD [WorkingDays] decimal(6,2) NULL;
GO
IF COL_LENGTH(N'pay.PayrollLine', N'DaysWorked') IS NULL
    ALTER TABLE [pay].[PayrollLine] ADD [DaysWorked] decimal(6,2) NULL;
GO
IF COL_LENGTH(N'pay.PayrollLine', N'LeaveDays') IS NULL
    ALTER TABLE [pay].[PayrollLine] ADD [LeaveDays] decimal(6,2) NULL;
GO
IF COL_LENGTH(N'pay.PayrollLine', N'LateDays') IS NULL
    ALTER TABLE [pay].[PayrollLine] ADD [LateDays] decimal(6,2) NULL;
GO
IF COL_LENGTH(N'pay.PayrollLine', N'PaidLeaveDays') IS NULL
    ALTER TABLE [pay].[PayrollLine] ADD [PaidLeaveDays] decimal(6,2) NULL;
GO
IF COL_LENGTH(N'pay.PayrollLine', N'NightShiftDays') IS NULL
    ALTER TABLE [pay].[PayrollLine] ADD [NightShiftDays] decimal(6,2) NULL;
GO
IF COL_LENGTH(N'pay.PayrollLine', N'MasterSalary') IS NULL
    ALTER TABLE [pay].[PayrollLine] ADD [MasterSalary] decimal(18,2) NULL;
GO

IF COL_LENGTH(N'pay.Payslip', N'RevisionNumber') IS NULL
    ALTER TABLE [pay].[Payslip] ADD [RevisionNumber] int NOT NULL CONSTRAINT [DF_pay_Payslip_RevisionNumber] DEFAULT (1);
GO
IF COL_LENGTH(N'pay.Payslip', N'PasswordType') IS NULL
    ALTER TABLE [pay].[Payslip] ADD [PasswordType] nvarchar(20) NOT NULL CONSTRAINT [DF_pay_Payslip_PasswordType] DEFAULT (N'Pan');
GO

GO
CREATE OR ALTER VIEW [rpt].[vPayslipList]
AS
SELECT  p.[Id]                       AS [PayslipId],
        p.[CompanyId],
        l.[EmployeeId],
        e.[EmployeeCode],
        CONCAT(e.[FirstName], N' ', e.[LastName]) AS [EmployeeName],
        r.[Id]                       AS [PayrollRunId],
        r.[RunCode],
        r.[PayrollMonth],
        r.[PayrollYear],
        r.[CurrencyCode],
        l.[GrossAmount],
        l.[TotalDeductions],
        l.[NetAmount],
        p.[Status],
        p.[PublishedDate]
FROM    [pay].[Payslip]     p
JOIN    [pay].[PayrollLine] l ON l.[Id] = p.[PayrollLineId]
JOIN    [pay].[PayrollRun]  r ON r.[Id] = l.[PayrollRunId]
JOIN    [emp].[Employee]    e ON e.[Id] = l.[EmployeeId]
WHERE   p.[IsDeleted] = 0 AND r.[IsDeleted] = 0;
GO

UPDATE l
SET l.[IsDeleted] = 0, l.[DeletedDate] = NULL, l.[DeletedBy] = NULL
FROM [pay].[PayrollLine] l
WHERE l.[IsDeleted] = 1
  AND EXISTS (SELECT 1 FROM [pay].[Payslip] p WHERE p.[PayrollLineId] = l.[Id] AND p.[IsDeleted] = 0);
GO
UPDATE r
SET r.[IsDeleted] = 0, r.[DeletedDate] = NULL, r.[DeletedBy] = NULL
FROM [pay].[PayrollRun] r
WHERE r.[IsDeleted] = 1
  AND EXISTS (
      SELECT 1
      FROM [pay].[PayrollLine] l
      JOIN [pay].[Payslip] p ON p.[PayrollLineId] = l.[Id]
      WHERE l.[PayrollRunId] = r.[Id] AND p.[IsDeleted] = 0
  );
GO

IF OBJECT_ID(N'pay.PayslipTemplate', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[PayslipTemplate] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_PayslipTemplate] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_PayslipTemplate_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [BranchId] bigint NULL,
        [Code] nvarchar(50) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [PasswordType] nvarchar(20) NOT NULL CONSTRAINT [DF_pay_PayslipTemplate_PasswordType] DEFAULT (N'Pan'),
        [HeaderJson] nvarchar(max) NULL,
        [IsDefault] bit NOT NULL CONSTRAINT [DF_pay_PayslipTemplate_IsDefault] DEFAULT (0),
        [EffectiveFrom] date NOT NULL,
        [EffectiveTo] date NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_PayslipTemplate_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_PayslipTemplate_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_pay_PayslipTemplate_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_PayslipTemplate_Code] ON [pay].[PayslipTemplate] ([CompanyId], [Code]) WHERE [IsDeleted] = 0;
    CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_PayslipTemplate_PublicId] ON [pay].[PayslipTemplate] ([PublicId]);
END
GO
