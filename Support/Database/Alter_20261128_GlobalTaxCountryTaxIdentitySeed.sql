/* TEST ONLY — Country & Tax Identity sample rows for Global Tax Setup UI.
   Not production legal content. Safe to re-run (skips when codes already exist). */
SET NOCOUNT ON;
GO

IF OBJECT_ID(N'tax.ConfigRecord', N'U') IS NULL
BEGIN
    RAISERROR(N'tax.ConfigRecord missing — run Alter_20261125_GlobalTaxConfigurationWorkspace.sql first.', 16, 1);
    RETURN;
END
GO

IF NOT EXISTS (SELECT 1 FROM tax.ConfigRecord WHERE ScreenKey = N'CountryTaxIdentity' AND Code = N'CTI_IND' AND IsDeleted = 0)
BEGIN
    INSERT INTO tax.ConfigRecord
        (PublicId, CompanyId, Module, ScreenKey, CountryCode, TaxSystemCode, TemplateCode, Name, Code, Status, VersionLabel, EffectiveFrom, EffectiveTo, PayloadJson, IsSystem, CreatedDate, IsDeleted)
    VALUES
    (NEWID(), NULL, N'Setup', N'CountryTaxIdentity', N'IND', N'SALARY_TDS', NULL,
     N'India — Salary TDS Identity', N'CTI_IND', N'Active', N'v2.1',
     '2026-04-01', '2027-03-31',
     N'{"taxAuthority":"Income Tax Department (CBDT)","currencyCode":"INR","currencyLabel":"INR (₹)","taxYear":"FY 2026-27","fiscalYearType":"AprMar","taxSystemLabel":"Salary TDS (Income Tax Withholding)","legislationReference":"Income-tax Act, 1961 (as amended by Finance Act, 2025)","description":"TEST ONLY — India salary TDS country identity for configuration UI.","jurisdictionNotes":"National","officialSource":"https://incometaxindia.gov.in"}',
     1, SYSUTCDATETIME(), 0),

    (NEWID(), NULL, N'Setup', N'CountryTaxIdentity', N'USA', N'FEDERAL_WH', NULL,
     N'United States — Federal Withholding Identity', N'CTI_USA', N'Active', N'v1.0',
     '2026-01-01', '2026-12-31',
     N'{"taxAuthority":"Internal Revenue Service (IRS)","currencyCode":"USD","currencyLabel":"USD ($)","taxYear":"CY 2026","fiscalYearType":"JanDec","taxSystemLabel":"Federal Withholding","legislationReference":"Internal Revenue Code (IRC) — TEST ONLY","description":"TEST ONLY — US federal withholding identity metadata.","jurisdictionNotes":"Federal","officialSource":"https://www.irs.gov"}',
     1, SYSUTCDATETIME(), 0),

    (NEWID(), NULL, N'Setup', N'CountryTaxIdentity', N'MUS', N'PAYE', NULL,
     N'Mauritius — PAYE Identity', N'CTI_MUS', N'Draft', N'v1.0',
     '2026-07-01', '2027-06-30',
     N'{"taxAuthority":"Mauritius Revenue Authority (MRA)","currencyCode":"MUR","currencyLabel":"MUR","taxYear":"FY 2026-27","fiscalYearType":"JulJun","taxSystemLabel":"PAYE","legislationReference":"Income Tax Act (Mauritius) — TEST ONLY","description":"TEST ONLY — Mauritius PAYE identity draft.","jurisdictionNotes":"National","officialSource":"https://www.mra.mu"}',
     1, SYSUTCDATETIME(), 0),

    (NEWID(), NULL, N'Setup', N'CountryTaxIdentity', N'ARE', N'NO_PIT', NULL,
     N'UAE — No Personal Income Tax Identity', N'CTI_ARE', N'Active', N'v1.0',
     '2026-01-01', NULL,
     N'{"taxAuthority":"Federal Tax Authority (FTA)","currencyCode":"AED","currencyLabel":"AED","taxYear":"CY 2026","fiscalYearType":"JanDec","taxSystemLabel":"No Personal Income Tax","legislationReference":"UAE Corporate Tax / labour statutory framework — TEST ONLY","description":"TEST ONLY — UAE zero PIT identity with statutory contribution metadata.","jurisdictionNotes":"Federal","officialSource":"https://tax.gov.ae"}',
     1, SYSUTCDATETIME(), 0),

    (NEWID(), NULL, N'Setup', N'CountryTaxIdentity', N'GBR', N'PAYE', NULL,
     N'United Kingdom — PAYE Identity', N'CTI_GBR', N'Active', N'v1.0',
     '2026-04-06', '2027-04-05',
     N'{"taxAuthority":"HM Revenue & Customs (HMRC)","currencyCode":"GBP","currencyLabel":"GBP (£)","taxYear":"FY 2026-27","fiscalYearType":"AprMar","taxSystemLabel":"PAYE (Income Tax)","legislationReference":"Income Tax (Earnings and Pensions) Act — TEST ONLY","description":"TEST ONLY — UK PAYE country identity for configuration UI.","jurisdictionNotes":"National","officialSource":"https://www.gov.uk/hmrc"}',
     1, SYSUTCDATETIME(), 0);
END
GO
