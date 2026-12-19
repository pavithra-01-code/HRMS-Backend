-- Rollback for Alter_20261121_UsFederalFit.sql
SET NOCOUNT ON;
IF OBJECT_ID(N'pay.UsFitCalculationSnapshot', N'U') IS NOT NULL DROP TABLE [pay].[UsFitCalculationSnapshot];
IF OBJECT_ID(N'pay.UsFitEarningTreatment', N'U') IS NOT NULL DROP TABLE [pay].[UsFitEarningTreatment];
IF OBJECT_ID(N'pay.EmployeeFormW4', N'U') IS NOT NULL DROP TABLE [pay].[EmployeeFormW4];
IF OBJECT_ID(N'pay.UsFitWithholdingTableSet', N'U') IS NOT NULL DROP TABLE [pay].[UsFitWithholdingTableSet];
GO
