-- Additive Global Payroll patch: salary-structure eligible categories + employee category.
-- Safe / idempotent. Does NOT backfill incorrect categories onto existing profiles.
-- DEMO / existing published structures keep EligibleEmployeeCategoriesJson NULL until configured.

IF OBJECT_ID(N'gp.SalaryStructure', N'U') IS NOT NULL
   AND COL_LENGTH(N'gp.SalaryStructure', N'EligibleEmployeeCategoriesJson') IS NULL
BEGIN
    ALTER TABLE [gp].[SalaryStructure] ADD [EligibleEmployeeCategoriesJson] nvarchar(max) NULL;
END
GO

IF OBJECT_ID(N'gp.EmployeePayrollProfile', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'gp.EmployeePayrollProfile', N'EmployeeCategory') IS NULL
        ALTER TABLE [gp].[EmployeePayrollProfile] ADD [EmployeeCategory] nvarchar(80) NULL;

    IF COL_LENGTH(N'gp.EmployeePayrollProfile', N'CategoryStructureOverrideReason') IS NULL
        ALTER TABLE [gp].[EmployeePayrollProfile] ADD [CategoryStructureOverrideReason] nvarchar(500) NULL;
END
GO

-- Optional convenience: copy legacy single EmployeeCategory into JSON array when JSON is empty.
-- Does not invent categories for NULL legacy values.
IF OBJECT_ID(N'gp.SalaryStructure', N'U') IS NOT NULL
   AND COL_LENGTH(N'gp.SalaryStructure', N'EligibleEmployeeCategoriesJson') IS NOT NULL
BEGIN
    UPDATE s
    SET s.[EligibleEmployeeCategoriesJson] =
        N'["' + REPLACE(REPLACE(s.[EmployeeCategory], N'\', N'\\'), N'"', N'\"') + N'"]'
    FROM [gp].[SalaryStructure] s
    WHERE s.[IsDeleted] = 0
      AND s.[EmployeeCategory] IS NOT NULL
      AND LTRIM(RTRIM(s.[EmployeeCategory])) <> N''
      AND (s.[EligibleEmployeeCategoriesJson] IS NULL OR LTRIM(RTRIM(s.[EligibleEmployeeCategoriesJson])) IN (N'', N'[]', N'null'));
END
GO
