/* Rollback Stage 6 additive objects only. Does not drop Alter_20261117 loan foundation tables. */

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF OBJECT_ID(N'pay.LoanRestructureHistory', N'U') IS NOT NULL DROP TABLE [pay].[LoanRestructureHistory];
IF OBJECT_ID(N'pay.CompanyLoanFeatureActivation', N'U') IS NOT NULL DROP TABLE [pay].[CompanyLoanFeatureActivation];
GO

/* Column drops are best-effort; skip if dependent indexes block. */
IF COL_LENGTH(N'pay.LoanPayrollAllocation', N'ReasonCode') IS NOT NULL
    ALTER TABLE [pay].[LoanPayrollAllocation] DROP COLUMN [ReasonCode];
IF COL_LENGTH(N'pay.LoanPayrollAllocation', N'DeferredAmount') IS NOT NULL
    ALTER TABLE [pay].[LoanPayrollAllocation] DROP COLUMN [DeferredAmount];
IF COL_LENGTH(N'pay.LoanPayrollAllocation', N'ScheduledDue') IS NOT NULL
    ALTER TABLE [pay].[LoanPayrollAllocation] DROP COLUMN [ScheduledDue];
GO

IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_LoanDisbursement_Idem' AND object_id = OBJECT_ID(N'pay.LoanDisbursement'))
    DROP INDEX [UX_pay_LoanDisbursement_Idem] ON [pay].[LoanDisbursement];
GO
