-- Rollback ONLY additive Global Tax + Company Loan objects created by Alter_20261117_GlobalTaxAndCompanyLoan.sql.
-- Does NOT touch V1 TDS tables or pay.Loan.

SET NOCOUNT ON;

DROP TABLE IF EXISTS [pay].[LoanApprovalHistory];
DROP TABLE IF EXISTS [pay].[LoanPayrollAllocation];
DROP TABLE IF EXISTS [pay].[LoanBalanceLedger];
DROP TABLE IF EXISTS [pay].[LoanRepaymentTransaction];
DROP TABLE IF EXISTS [pay].[LoanRepaymentSchedule];
DROP TABLE IF EXISTS [pay].[LoanRepaymentPlan];
DROP TABLE IF EXISTS [pay].[LoanDisbursement];
DROP TABLE IF EXISTS [pay].[LoanPolicyVersion];
DROP TABLE IF EXISTS [pay].[LoanPolicy];

-- Prefer running Rollback_20261118_GlobalTaxSchemaFoundation.sql first if that script was applied.
DROP TABLE IF EXISTS [pay].[EmployeeTaxYtdLedger];
DROP TABLE IF EXISTS [pay].[GlobalTaxApprovalHistory];
DROP TABLE IF EXISTS [pay].[GlobalTaxSourceReference];
DROP TABLE IF EXISTS [pay].[CompanyTaxConfiguration];
DROP TABLE IF EXISTS [pay].[CompanyTaxRoute];
DROP TABLE IF EXISTS [pay].[GlobalTaxProgram];
DROP TABLE IF EXISTS [pay].[GlobalTaxCountry];
GO
