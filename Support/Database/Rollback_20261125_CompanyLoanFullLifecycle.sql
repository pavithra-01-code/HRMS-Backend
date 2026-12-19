/* Rollback_20261125_CompanyLoanFullLifecycle.sql
   Rolls back Alter_20261125_CompanyLoanFullLifecycle.sql.
*/

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_Loan_LoanPolicyId')
    ALTER TABLE [pay].[Loan] DROP CONSTRAINT [FK_pay_Loan_LoanPolicyId];
GO

IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_pay_Loan_RequestNumber' AND object_id = OBJECT_ID(N'pay.Loan'))
    DROP INDEX [IX_pay_Loan_RequestNumber] ON [pay].[Loan];
GO

IF COL_LENGTH(N'pay.Loan', N'ReconciliationStatus') IS NOT NULL
BEGIN
    DECLARE @defName sysname;
    SELECT @defName = d.name
    FROM sys.default_constraints d
    JOIN sys.columns c ON c.default_object_id = d.object_id
    WHERE d.parent_object_id = OBJECT_ID(N'pay.Loan') AND c.name = N'ReconciliationStatus';
    IF @defName IS NOT NULL
        EXEC(N'ALTER TABLE [pay].[Loan] DROP CONSTRAINT ' + @defName);
    ALTER TABLE [pay].[Loan] DROP COLUMN [ReconciliationStatus];
END
GO

IF COL_LENGTH(N'pay.Loan', N'LoanPolicyId') IS NOT NULL
    ALTER TABLE [pay].[Loan] DROP COLUMN [LoanPolicyId];
IF COL_LENGTH(N'pay.Loan', N'RequestNumber') IS NOT NULL
    ALTER TABLE [pay].[Loan] DROP COLUMN [RequestNumber];
IF COL_LENGTH(N'pay.Loan', N'Purpose') IS NOT NULL
    ALTER TABLE [pay].[Loan] DROP COLUMN [Purpose];
IF COL_LENGTH(N'pay.Loan', N'Reason') IS NOT NULL
    ALTER TABLE [pay].[Loan] DROP COLUMN [Reason];
IF COL_LENGTH(N'pay.Loan', N'SupportingDocumentsJson') IS NOT NULL
    ALTER TABLE [pay].[Loan] DROP COLUMN [SupportingDocumentsJson];
IF COL_LENGTH(N'pay.Loan', N'EmployeeDeclaration') IS NOT NULL
    ALTER TABLE [pay].[Loan] DROP COLUMN [EmployeeDeclaration];
IF COL_LENGTH(N'pay.Loan', N'HRReviewComments') IS NOT NULL
    ALTER TABLE [pay].[Loan] DROP COLUMN [HRReviewComments];
IF COL_LENGTH(N'pay.Loan', N'HRReviewedBy') IS NOT NULL
    ALTER TABLE [pay].[Loan] DROP COLUMN [HRReviewedBy];
IF COL_LENGTH(N'pay.Loan', N'HRReviewedAt') IS NOT NULL
    ALTER TABLE [pay].[Loan] DROP COLUMN [HRReviewedAt];
IF COL_LENGTH(N'pay.Loan', N'HRApprovedAmount') IS NOT NULL
    ALTER TABLE [pay].[Loan] DROP COLUMN [HRApprovedAmount];
IF COL_LENGTH(N'pay.Loan', N'HRApprovedTenureMonths') IS NOT NULL
    ALTER TABLE [pay].[Loan] DROP COLUMN [HRApprovedTenureMonths];
IF COL_LENGTH(N'pay.Loan', N'FinanceReviewComments') IS NOT NULL
    ALTER TABLE [pay].[Loan] DROP COLUMN [FinanceReviewComments];
IF COL_LENGTH(N'pay.Loan', N'FinanceReviewedBy') IS NOT NULL
    ALTER TABLE [pay].[Loan] DROP COLUMN [FinanceReviewedBy];
IF COL_LENGTH(N'pay.Loan', N'FinanceReviewedAt') IS NOT NULL
    ALTER TABLE [pay].[Loan] DROP COLUMN [FinanceReviewedAt];
IF COL_LENGTH(N'pay.Loan', N'FinanceApprovedAmount') IS NOT NULL
    ALTER TABLE [pay].[Loan] DROP COLUMN [FinanceApprovedAmount];
IF COL_LENGTH(N'pay.Loan', N'DisbursementDate') IS NOT NULL
    ALTER TABLE [pay].[Loan] DROP COLUMN [DisbursementDate];
IF COL_LENGTH(N'pay.Loan', N'DisbursedAmount') IS NOT NULL
    ALTER TABLE [pay].[Loan] DROP COLUMN [DisbursedAmount];
IF COL_LENGTH(N'pay.Loan', N'EarlySettlementStatus') IS NOT NULL
    ALTER TABLE [pay].[Loan] DROP COLUMN [EarlySettlementStatus];
GO
