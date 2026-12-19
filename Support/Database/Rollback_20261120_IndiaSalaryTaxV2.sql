-- Rollback for Alter_20261120_IndiaSalaryTaxV2.sql
-- Does NOT touch India TDS V1 tables or Global Tax Stage 0/1 objects.

SET NOCOUNT ON;

IF OBJECT_ID(N'pay.IndiaTaxShadowComparison', N'U') IS NOT NULL DROP TABLE [pay].[IndiaTaxShadowComparison];
IF OBJECT_ID(N'pay.IndiaTaxCalculationSnapshotV2', N'U') IS NOT NULL DROP TABLE [pay].[IndiaTaxCalculationSnapshotV2];
IF OBJECT_ID(N'pay.EmployeePreviousEmployerTaxV2', N'U') IS NOT NULL DROP TABLE [pay].[EmployeePreviousEmployerTaxV2];
IF OBJECT_ID(N'pay.EmployeeTaxDeclarationItemV2', N'U') IS NOT NULL DROP TABLE [pay].[EmployeeTaxDeclarationItemV2];
IF OBJECT_ID(N'pay.EmployeeTaxDeclarationV2', N'U') IS NOT NULL DROP TABLE [pay].[EmployeeTaxDeclarationV2];
IF OBJECT_ID(N'pay.EmployeeTaxElectionV2', N'U') IS NOT NULL DROP TABLE [pay].[EmployeeTaxElectionV2];
IF OBJECT_ID(N'pay.IndiaTaxDeductionCategory', N'U') IS NOT NULL DROP TABLE [pay].[IndiaTaxDeductionCategory];
IF OBJECT_ID(N'pay.IndiaTaxStatutoryParameter', N'U') IS NOT NULL DROP TABLE [pay].[IndiaTaxStatutoryParameter];
GO
