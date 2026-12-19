/* TEST ONLY — Applicability sample rows for Global Tax Setup UI.
   Not production legal content. Safe to re-run (skips when codes already exist). */
SET NOCOUNT ON;
GO

IF OBJECT_ID(N'tax.ConfigRecord', N'U') IS NULL
BEGIN
    RAISERROR(N'tax.ConfigRecord missing — run Alter_20261125_GlobalTaxConfigurationWorkspace.sql first.', 16, 1);
    RETURN;
END
GO

IF NOT EXISTS (SELECT 1 FROM tax.ConfigRecord WHERE ScreenKey = N'Applicability' AND Code = N'APP_STD_TDS' AND IsDeleted = 0)
BEGIN
    INSERT INTO tax.ConfigRecord
        (PublicId, CompanyId, Module, ScreenKey, CountryCode, TaxSystemCode, TemplateCode, Name, Code, Status, VersionLabel, EffectiveFrom, EffectiveTo, PayloadJson, IsSystem, CreatedDate, IsDeleted)
    VALUES
    (NEWID(), NULL, N'Setup', N'Applicability', N'IND', N'SALARY_TDS', N'IND_TDS_STD',
     N'Standard TDS Applicability', N'APP_STD_TDS', N'Active', N'v2.1',
     '2026-04-01', '2027-03-31',
     N'{"employeeCategory":"All Employees","employmentType":"Permanent","salaryStructure":"AETRAM-STD","taxResidency":"Resident","applicabilityScope":"CompanyWide","incomeCondition":"Annual Gross > ₹2,50,000","priority":1,"description":"TEST ONLY — default TDS applicability for permanent employees above threshold."}',
     1, SYSUTCDATETIME(), 0),

    (NEWID(), NULL, N'Setup', N'Applicability', N'IND', N'SALARY_TDS', N'IND_TDS_STD',
     N'Executive TDS Applicability', N'APP_EXE_TDS', N'Active', N'v2.1',
     '2026-04-01', '2027-03-31',
     N'{"employeeCategory":"Executives","employmentType":"Permanent","salaryStructure":"AETRAM-EXE","taxResidency":"Resident","applicabilityScope":"LegalEntity","incomeCondition":"Annual Gross > ₹10,00,000","priority":2,"description":"TEST ONLY — executive TDS applicability."}',
     1, SYSUTCDATETIME(), 0),

    (NEWID(), NULL, N'Setup', N'Applicability', N'IND', N'SALARY_TDS', N'IND_TDS_STD',
     N'Contractor TDS Applicability', N'APP_CON_TDS', N'Active', N'v2.1',
     '2026-04-01', '2027-03-31',
     N'{"employeeCategory":"Contractors","employmentType":"Contract","salaryStructure":"AETRAM-CON","taxResidency":"Any","applicabilityScope":"PayrollGroup","incomeCondition":"Annual Gross > ₹50,000","priority":3,"description":"TEST ONLY — contractor TDS applicability."}',
     1, SYSUTCDATETIME(), 0),

    (NEWID(), NULL, N'Setup', N'Applicability', N'IND', N'SALARY_TDS', N'IND_TDS_STD',
     N'Expatriate TDS Applicability', N'APP_EXP_TDS', N'Active', N'v2.1',
     '2026-04-01', '2027-03-31',
     N'{"employeeCategory":"Expatriates","employmentType":"Permanent","salaryStructure":"AETRAM-EXP","taxResidency":"NonResident","applicabilityScope":"LegalEntity","incomeCondition":"Annual Gross > ₹2,50,000","priority":4,"description":"TEST ONLY — expatriate / NRI TDS applicability."}',
     1, SYSUTCDATETIME(), 0),

    (NEWID(), NULL, N'Setup', N'Applicability', N'IND', N'SALARY_TDS', N'IND_TDS_STD',
     N'Part-time Applicability', N'APP_PT_TDS', N'Draft', N'v0.1',
     '2026-04-01', '2027-03-31',
     N'{"employeeCategory":"Part-time","employmentType":"PartTime","salaryStructure":"AETRAM-STD","taxResidency":"Resident","applicabilityScope":"CompanyWide","incomeCondition":"Annual Gross > ₹1,00,000","priority":5,"description":"TEST ONLY — draft part-time applicability rule."}',
     0, SYSUTCDATETIME(), 0);
END
GO
