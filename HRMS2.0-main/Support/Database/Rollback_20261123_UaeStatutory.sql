-- Rollback for Alter_20261123_UaeStatutory.sql (tables only; catalog rows optional)
SET NOCOUNT ON;
IF OBJECT_ID(N'pay.UaeGratuitySettlement', N'U') IS NOT NULL DROP TABLE [pay].[UaeGratuitySettlement];
IF OBJECT_ID(N'pay.UaeStatutoryCalculationSnapshot', N'U') IS NOT NULL DROP TABLE [pay].[UaeStatutoryCalculationSnapshot];
IF OBJECT_ID(N'pay.UaeContributionSalaryComponent', N'U') IS NOT NULL DROP TABLE [pay].[UaeContributionSalaryComponent];
IF OBJECT_ID(N'pay.UaeEmployeeStatutoryProfile', N'U') IS NOT NULL DROP TABLE [pay].[UaeEmployeeStatutoryProfile];
IF OBJECT_ID(N'pay.UaeStatutoryRuleConfig', N'U') IS NOT NULL DROP TABLE [pay].[UaeStatutoryRuleConfig];
GO
