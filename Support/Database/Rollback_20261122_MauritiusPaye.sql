-- Rollback for Alter_20261122_MauritiusPaye.sql
SET NOCOUNT ON;
IF OBJECT_ID(N'pay.MauritiusPayeReturnExport', N'U') IS NOT NULL DROP TABLE [pay].[MauritiusPayeReturnExport];
IF OBJECT_ID(N'pay.MauritiusPayeCalculationSnapshot', N'U') IS NOT NULL DROP TABLE [pay].[MauritiusPayeCalculationSnapshot];
IF OBJECT_ID(N'pay.MauritiusPayeEarningTreatment', N'U') IS NOT NULL DROP TABLE [pay].[MauritiusPayeEarningTreatment];
IF OBJECT_ID(N'pay.MauritiusEmployeeResidency', N'U') IS NOT NULL DROP TABLE [pay].[MauritiusEmployeeResidency];
IF OBJECT_ID(N'pay.EmployeeMauritiusEdf', N'U') IS NOT NULL DROP TABLE [pay].[EmployeeMauritiusEdf];
IF OBJECT_ID(N'pay.MauritiusPayeRuleConfig', N'U') IS NOT NULL DROP TABLE [pay].[MauritiusPayeRuleConfig];
GO
