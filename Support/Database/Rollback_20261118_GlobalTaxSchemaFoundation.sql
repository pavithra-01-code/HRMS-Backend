-- Rollback ONLY objects from Alter_20261118_GlobalTaxSchemaFoundation.sql.
-- Does not drop Alter_20261117 objects (use Rollback_20261117_GlobalTaxAndCompanyLoan.sql separately).
-- Does NOT touch India TDS V1 or pay.Loan data rows.

SET NOCOUNT ON;

IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_LoanRepaymentPlan_LoanId')
    ALTER TABLE [pay].[LoanRepaymentPlan] DROP CONSTRAINT [FK_pay_LoanRepaymentPlan_LoanId];
IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_LoanDisbursement_LoanId')
    ALTER TABLE [pay].[LoanDisbursement] DROP CONSTRAINT [FK_pay_LoanDisbursement_LoanId];
IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_CompanyTaxRegistration_CompanyId')
    ALTER TABLE [pay].[CompanyTaxRegistration] DROP CONSTRAINT [FK_pay_CompanyTaxRegistration_CompanyId];
IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_CompanyTaxConfiguration_CompanyId')
    ALTER TABLE [pay].[CompanyTaxConfiguration] DROP CONSTRAINT [FK_pay_CompanyTaxConfiguration_CompanyId];
IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_CompanyTaxRoute_CompanyId')
    ALTER TABLE [pay].[CompanyTaxRoute] DROP CONSTRAINT [FK_pay_CompanyTaxRoute_CompanyId];

DROP TABLE IF EXISTS [pay].[GlobalTaxBracket];
DROP TABLE IF EXISTS [pay].[GlobalTaxRuleSetVersion];
DROP TABLE IF EXISTS [pay].[GlobalTaxRuleSet];
DROP TABLE IF EXISTS [pay].[GlobalTaxEarningTreatment];
DROP TABLE IF EXISTS [pay].[CompanyTaxRegistration];
DROP TABLE IF EXISTS [pay].[GlobalTaxFrameworkVersion];
DROP TABLE IF EXISTS [pay].[GlobalTaxPeriod];

-- Seeded AE_SOCIAL_INSURANCE row (optional cleanup)
IF OBJECT_ID(N'pay.GlobalTaxProgram', N'U') IS NOT NULL
    DELETE FROM [pay].[GlobalTaxProgram] WHERE [ProgramCode] = N'AE_SOCIAL_INSURANCE';
GO
