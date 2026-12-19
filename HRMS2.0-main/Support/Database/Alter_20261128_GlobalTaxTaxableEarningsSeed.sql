/* TEST ONLY — Taxable Earnings sample rows for Global Tax Setup UI.
   Not production legal content. Safe to re-run (skips when codes already exist). */
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF OBJECT_ID(N'tax.ConfigRecord', N'U') IS NULL
BEGIN
    RAISERROR(N'tax.ConfigRecord missing — run Alter_20261125_GlobalTaxConfigurationWorkspace.sql first.', 16, 1);
    RETURN;
END
GO

IF NOT EXISTS (SELECT 1 FROM tax.ConfigRecord WHERE ScreenKey = N'TaxableEarnings' AND Code = N'BASIC' AND IsDeleted = 0)
BEGIN
    INSERT INTO tax.ConfigRecord
        (PublicId, CompanyId, Module, ScreenKey, CountryCode, TaxSystemCode, TemplateCode, Name, Code, Status, VersionLabel, EffectiveFrom, EffectiveTo, PayloadJson, IsSystem, CreatedDate, IsDeleted)
    VALUES
    (NEWID(), NULL, N'Setup', N'TaxableEarnings', N'IND', N'SALARY_TDS', N'IND_TDS_STD',
     N'BASIC', N'BASIC', N'Active', N'v2.1',
     '2026-04-01', '2027-03-31',
     N'{"componentType":"Earning","taxCategory":"Basic Salary","taxTreatment":"FullyTaxable","calculationRule":"100% of Amount","exemptionType":"None","exemptionLimit":"","eligibilityNotes":"","applyGovernmentRule":"false","advancedNotes":"TEST ONLY — basic salary fully taxable."}',
     1, SYSUTCDATETIME(), 0),

    (NEWID(), NULL, N'Setup', N'TaxableEarnings', N'IND', N'SALARY_TDS', N'IND_TDS_STD',
     N'HRA', N'HRA', N'Active', N'v2.1',
     '2026-04-01', '2027-03-31',
     N'{"componentType":"Earning","taxCategory":"House Rent Allowance","taxTreatment":"PartiallyTaxable","calculationRule":"As per HRA Rule","exemptionType":"RuleBased","exemptionLimit":"","eligibilityNotes":"Metro / Non-Metro HRA rule","applyGovernmentRule":"true","advancedNotes":"TEST ONLY — HRA partially taxable."}',
     1, SYSUTCDATETIME(), 0),

    (NEWID(), NULL, N'Setup', N'TaxableEarnings', N'IND', N'SALARY_TDS', N'IND_TDS_STD',
     N'LTA', N'LTA', N'Active', N'v2.1',
     '2026-04-01', '2027-03-31',
     N'{"componentType":"Earning","taxCategory":"Leave Travel Allowance","taxTreatment":"ExemptUpToThreshold","calculationRule":"Exempt up to declared limit","exemptionType":"FixedLimit","exemptionLimit":"₹ 5,340 / Year","eligibilityNotes":"","applyGovernmentRule":"true","advancedNotes":"TEST ONLY — LTA exempt with limit."}',
     1, SYSUTCDATETIME(), 0),

    (NEWID(), NULL, N'Setup', N'TaxableEarnings', N'IND', N'SALARY_TDS', N'IND_TDS_STD',
     N'SPECIAL', N'SPECIAL', N'Active', N'v2.1',
     '2026-04-01', '2027-03-31',
     N'{"componentType":"Earning","taxCategory":"Special Allowance","taxTreatment":"FullyTaxable","calculationRule":"100% of Amount","exemptionType":"None","exemptionLimit":"","eligibilityNotes":"","applyGovernmentRule":"false","advancedNotes":"TEST ONLY — special allowance fully taxable."}',
     1, SYSUTCDATETIME(), 0),

    (NEWID(), NULL, N'Setup', N'TaxableEarnings', N'IND', N'SALARY_TDS', N'IND_TDS_STD',
     N'BONUS', N'BONUS', N'Active', N'v2.1',
     '2026-04-01', '2027-03-31',
     N'{"componentType":"Earning","taxCategory":"Bonus","taxTreatment":"FullyTaxable","calculationRule":"100% of Amount","exemptionType":"None","exemptionLimit":"","eligibilityNotes":"","applyGovernmentRule":"false","advancedNotes":"TEST ONLY — bonus fully taxable."}',
     1, SYSUTCDATETIME(), 0),

    (NEWID(), NULL, N'Setup', N'TaxableEarnings', N'IND', N'SALARY_TDS', N'IND_TDS_STD',
     N'PF (Employee)', N'PF_EE', N'Active', N'v2.1',
     '2026-04-01', '2027-03-31',
     N'{"componentType":"Deduction","taxCategory":"Provident Fund","taxTreatment":"Deductible","calculationRule":"Statutory (Employee 12%)","exemptionType":"None","exemptionLimit":"","eligibilityNotes":"","applyGovernmentRule":"true","advancedNotes":"TEST ONLY — employee PF deductible."}',
     1, SYSUTCDATETIME(), 0),

    (NEWID(), NULL, N'Setup', N'TaxableEarnings', N'IND', N'SALARY_TDS', N'IND_TDS_STD',
     N'ESI', N'ESI', N'Active', N'v2.1',
     '2026-04-01', '2027-03-31',
     N'{"componentType":"Deduction","taxCategory":"Employee State Insurance","taxTreatment":"Deductible","calculationRule":"Statutory ESI employee share","exemptionType":"None","exemptionLimit":"","eligibilityNotes":"","applyGovernmentRule":"true","advancedNotes":"TEST ONLY — ESI deductible."}',
     1, SYSUTCDATETIME(), 0),

    (NEWID(), NULL, N'Setup', N'TaxableEarnings', N'IND', N'SALARY_TDS', N'IND_TDS_STD',
     N'PT', N'PT', N'Active', N'v2.1',
     '2026-04-01', '2027-03-31',
     N'{"componentType":"Deduction","taxCategory":"Professional Tax","taxTreatment":"Deductible","calculationRule":"State PT slab","exemptionType":"None","exemptionLimit":"","eligibilityNotes":"","applyGovernmentRule":"true","advancedNotes":"TEST ONLY — professional tax deductible."}',
     1, SYSUTCDATETIME(), 0);
END
GO
