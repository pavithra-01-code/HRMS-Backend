-- Additive, idempotent migration for UAE (Dubai) Global Payroll component catalogue support.
-- 1. Adds CurrencyCode to gp.PayrollComponentVersion.
-- 2. Replaces tenant-only UX_gp_PayrollComponent_Code with non-unique IX_gp_PayrollComponent_Code
--    so country-scoped components (e.g. IN vs AE) can share canonical codes like BASIC without modifying India records.

IF OBJECT_ID(N'gp.PayrollComponentVersion', N'U') IS NOT NULL
   AND COL_LENGTH(N'gp.PayrollComponentVersion', N'CurrencyCode') IS NULL
BEGIN
    ALTER TABLE [gp].[PayrollComponentVersion]
        ADD [CurrencyCode] nvarchar(10) NULL;
END;
GO

IF EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_gp_PayrollComponent_Code'
      AND object_id = OBJECT_ID(N'gp.PayrollComponent')
)
BEGIN
    DROP INDEX [UX_gp_PayrollComponent_Code] ON [gp].[PayrollComponent];
END;
GO

IF OBJECT_ID(N'gp.PayrollComponent', N'U') IS NOT NULL
   AND NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_gp_PayrollComponent_Code'
      AND object_id = OBJECT_ID(N'gp.PayrollComponent')
)
BEGIN
    CREATE INDEX [IX_gp_PayrollComponent_Code]
        ON [gp].[PayrollComponent]([CompanyId], [Code]) WHERE [IsDeleted] = 0;
END;
GO
