/* Alter_20261125_CompanyLoanFullLifecycle.sql
   Additive enhancements for Company Loans & Salary Advances full lifecycle.
   Preserves all existing tables and data. Idempotent.
*/

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

-- Additive lifecycle columns to pay.Loan
IF COL_LENGTH(N'pay.Loan', N'LoanPolicyId') IS NULL
    ALTER TABLE [pay].[Loan] ADD [LoanPolicyId] bigint NULL;

IF COL_LENGTH(N'pay.Loan', N'RequestNumber') IS NULL
    ALTER TABLE [pay].[Loan] ADD [RequestNumber] nvarchar(50) NULL;

IF COL_LENGTH(N'pay.Loan', N'Purpose') IS NULL
    ALTER TABLE [pay].[Loan] ADD [Purpose] nvarchar(255) NULL;

IF COL_LENGTH(N'pay.Loan', N'Reason') IS NULL
    ALTER TABLE [pay].[Loan] ADD [Reason] nvarchar(1000) NULL;

IF COL_LENGTH(N'pay.Loan', N'SupportingDocumentsJson') IS NULL
    ALTER TABLE [pay].[Loan] ADD [SupportingDocumentsJson] nvarchar(max) NULL;

IF COL_LENGTH(N'pay.Loan', N'EmployeeDeclaration') IS NULL
    ALTER TABLE [pay].[Loan] ADD [EmployeeDeclaration] nvarchar(500) NULL;

IF COL_LENGTH(N'pay.Loan', N'HRReviewComments') IS NULL
    ALTER TABLE [pay].[Loan] ADD [HRReviewComments] nvarchar(1000) NULL;

IF COL_LENGTH(N'pay.Loan', N'HRReviewedBy') IS NULL
    ALTER TABLE [pay].[Loan] ADD [HRReviewedBy] bigint NULL;

IF COL_LENGTH(N'pay.Loan', N'HRReviewedAt') IS NULL
    ALTER TABLE [pay].[Loan] ADD [HRReviewedAt] datetime2(3) NULL;

IF COL_LENGTH(N'pay.Loan', N'HRApprovedAmount') IS NULL
    ALTER TABLE [pay].[Loan] ADD [HRApprovedAmount] decimal(18,2) NULL;

IF COL_LENGTH(N'pay.Loan', N'HRApprovedTenureMonths') IS NULL
    ALTER TABLE [pay].[Loan] ADD [HRApprovedTenureMonths] int NULL;

IF COL_LENGTH(N'pay.Loan', N'FinanceReviewComments') IS NULL
    ALTER TABLE [pay].[Loan] ADD [FinanceReviewComments] nvarchar(1000) NULL;

IF COL_LENGTH(N'pay.Loan', N'FinanceReviewedBy') IS NULL
    ALTER TABLE [pay].[Loan] ADD [FinanceReviewedBy] bigint NULL;

IF COL_LENGTH(N'pay.Loan', N'FinanceReviewedAt') IS NULL
    ALTER TABLE [pay].[Loan] ADD [FinanceReviewedAt] datetime2(3) NULL;

IF COL_LENGTH(N'pay.Loan', N'FinanceApprovedAmount') IS NULL
    ALTER TABLE [pay].[Loan] ADD [FinanceApprovedAmount] decimal(18,2) NULL;

IF COL_LENGTH(N'pay.Loan', N'DisbursementDate') IS NULL
    ALTER TABLE [pay].[Loan] ADD [DisbursementDate] date NULL;

IF COL_LENGTH(N'pay.Loan', N'DisbursedAmount') IS NULL
    ALTER TABLE [pay].[Loan] ADD [DisbursedAmount] decimal(18,2) NULL;

IF COL_LENGTH(N'pay.Loan', N'ReconciliationStatus') IS NULL
    ALTER TABLE [pay].[Loan] ADD [ReconciliationStatus] nvarchar(40) NULL CONSTRAINT [DF_pay_Loan_ReconStatus] DEFAULT (N'Reconciled');

IF COL_LENGTH(N'pay.Loan', N'EarlySettlementStatus') IS NULL
    ALTER TABLE [pay].[Loan] ADD [EarlySettlementStatus] nvarchar(40) NULL;
GO

-- FK between pay.Loan and pay.LoanPolicy
IF OBJECT_ID(N'pay.Loan', N'U') IS NOT NULL
   AND OBJECT_ID(N'pay.LoanPolicy', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_Loan_LoanPolicyId')
BEGIN
    ALTER TABLE [pay].[Loan] WITH CHECK
    ADD CONSTRAINT [FK_pay_Loan_LoanPolicyId] FOREIGN KEY ([LoanPolicyId]) REFERENCES [pay].[LoanPolicy]([Id]);
END
GO

-- Index for RequestNumber and Status on pay.Loan
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_pay_Loan_RequestNumber' AND object_id = OBJECT_ID(N'pay.Loan'))
BEGIN
    CREATE INDEX [IX_pay_Loan_RequestNumber] ON [pay].[Loan]([CompanyId], [RequestNumber]) WHERE [IsDeleted] = 0 AND [RequestNumber] IS NOT NULL;
END
GO
