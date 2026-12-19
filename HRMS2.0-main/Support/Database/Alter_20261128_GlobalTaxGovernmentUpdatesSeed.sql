/* TEST ONLY — Government Updates sample rows for Global Tax Configuration UI.
   Not production legal content. Safe to re-run (skips when codes already exist). */
SET NOCOUNT ON;
GO

IF OBJECT_ID(N'tax.ConfigRecord', N'U') IS NULL
BEGIN
    RAISERROR(N'tax.ConfigRecord missing — run Alter_20261125_GlobalTaxConfigurationWorkspace.sql first.', 16, 1);
    RETURN;
END
GO

IF NOT EXISTS (SELECT 1 FROM tax.ConfigRecord WHERE ScreenKey = N'GovernmentUpdates' AND Code = N'GU_IND_SLABS_2627' AND IsDeleted = 0)
BEGIN
    INSERT INTO tax.ConfigRecord
        (PublicId, CompanyId, Module, ScreenKey, CountryCode, TaxSystemCode, TemplateCode, Name, Code, Status, VersionLabel, EffectiveFrom, EffectiveTo, PayloadJson, IsSystem, CreatedDate, IsDeleted)
    VALUES
    (NEWID(), NULL, N'Configuration', N'GovernmentUpdates', N'IND', N'SALARY_TDS', NULL,
     N'Revised Income Tax Slabs – FY 2026–27', N'GU_IND_SLABS_2627', N'Published', N'v1.0',
     '2026-12-01', NULL,
     N'{"updateType":"TaxRateChange","notificationNumber":"Notification No. 32/2026","issuedDate":"2026-11-05","impactLevel":"High","description":"TEST ONLY — Finance Act amendments revising income-tax slabs for FY 2026-27. Not a legal rate pack.","proposedChange":"Replace slab schedule for new tax regime (TEST ONLY).","attachmentName":"Notification_32_2026.pdf","sourceUrl":""}',
     1, SYSUTCDATETIME(), 0),

    (NEWID(), NULL, N'Configuration', N'GovernmentUpdates', N'USA', N'FEDERAL_WH', NULL,
     N'US Federal Withholding Tables 2026 Update', N'GU_USA_WH_2026', N'Published', N'v1.0',
     '2026-12-15', NULL,
     N'{"updateType":"WithholdingTable","notificationNumber":"IRS Pub 15-T 2026","issuedDate":"2026-11-01","impactLevel":"High","description":"TEST ONLY — illustrative federal withholding table refresh for calendar year 2026.","proposedChange":"Refresh percentage method tables (TEST ONLY).","attachmentName":"IRS_15T_2026.pdf","sourceUrl":""}',
     1, SYSUTCDATETIME(), 0),

    (NEWID(), NULL, N'Configuration', N'GovernmentUpdates', N'MUS', N'PAYE', NULL,
     N'Mauritius PAYE Threshold Revision', N'GU_MUS_PAYE_THR', N'In Review', N'v1.0',
     '2027-01-01', NULL,
     N'{"updateType":"ThresholdChange","notificationNumber":"MRA GN 2026/04","issuedDate":"2026-10-28","impactLevel":"Medium","description":"TEST ONLY — PAYE exemption threshold revision under review.","proposedChange":"Raise annual PAYE threshold (TEST ONLY).","attachmentName":"MRA_GN_2026_04.pdf","sourceUrl":""}',
     1, SYSUTCDATETIME(), 0),

    (NEWID(), NULL, N'Configuration', N'GovernmentUpdates', N'ARE', N'NO_PIT', NULL,
     N'UAE Social Security Contribution Update', N'GU_ARE_SS_2026', N'Published', N'v1.0',
     '2026-11-25', NULL,
     N'{"updateType":"Compliance","notificationNumber":"GPSSA Circ. 2026-01","issuedDate":"2026-11-10","impactLevel":"High","description":"TEST ONLY — social security contribution parameter update for UAE entities.","proposedChange":"Update contribution caps / rates metadata (TEST ONLY).","attachmentName":"GPSSA_2026_01.pdf","sourceUrl":""}',
     1, SYSUTCDATETIME(), 0),

    (NEWID(), NULL, N'Configuration', N'GovernmentUpdates', N'IND', N'SALARY_TDS', NULL,
     N'Section 80C Deduction Limit Clarification', N'GU_IND_80C_DRAFT', N'Draft', N'v0.1',
     '2027-04-01', NULL,
     N'{"updateType":"ReliefChange","notificationNumber":"Draft CBDT Note 2026","issuedDate":"2026-11-12","impactLevel":"Low","description":"TEST ONLY — draft clarification on relief limits; not published.","proposedChange":"Clarify declaration documentation rules (TEST ONLY).","attachmentName":"","sourceUrl":""}',
     0, SYSUTCDATETIME(), 0);
END
GO
