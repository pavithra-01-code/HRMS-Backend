/* Global Tax Configuration workspace â€” additive `tax` schema.
   Does NOT alter India TDS V1 tables or pay.GlobalTax* engines.
   Manual UAT apply only. */

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = N'tax')
    EXEC(N'CREATE SCHEMA [tax]');
GO

IF OBJECT_ID(N'tax.ConfigRecord', N'U') IS NULL
BEGIN
    CREATE TABLE [tax].[ConfigRecord] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_tax_ConfigRecord] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_tax_ConfigRecord_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NULL, -- NULL = AETRAM system / platform library
        [Module] nvarchar(40) NOT NULL, -- Configuration | Setup
        [ScreenKey] nvarchar(60) NOT NULL, -- CountryRules, TaxTemplates, ...
        [CountryCode] nvarchar(3) NULL,
        [TaxSystemCode] nvarchar(50) NULL,
        [TemplateCode] nvarchar(80) NULL,
        [Name] nvarchar(200) NOT NULL,
        [Code] nvarchar(80) NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_tax_ConfigRecord_Status] DEFAULT (N'Draft'),
        [VersionLabel] nvarchar(40) NULL,
        [EffectiveFrom] date NULL,
        [EffectiveTo] date NULL,
        [PayloadJson] nvarchar(max) NOT NULL CONSTRAINT [DF_tax_ConfigRecord_Payload] DEFAULT (N'{}'),
        [IsSystem] bit NOT NULL CONSTRAINT [DF_tax_ConfigRecord_IsSystem] DEFAULT ((0)),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_tax_ConfigRecord_Created] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_tax_ConfigRecord_Deleted] DEFAULT ((0)),
        [VersionNo] rowversion NOT NULL
    );
    CREATE INDEX [IX_tax_ConfigRecord_Screen]
        ON [tax].[ConfigRecord]([Module], [ScreenKey], [CompanyId], [IsDeleted]);
    CREATE INDEX [IX_tax_ConfigRecord_Country]
        ON [tax].[ConfigRecord]([CountryCode], [ScreenKey]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'tax.AuditEvent', N'U') IS NULL
BEGIN
    CREATE TABLE [tax].[AuditEvent] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_tax_AuditEvent] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_tax_AuditEvent_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NULL,
        [Module] nvarchar(40) NOT NULL,
        [ScreenKey] nvarchar(60) NOT NULL,
        [RecordPublicId] uniqueidentifier NULL,
        [Action] nvarchar(40) NOT NULL,
        [CountryCode] nvarchar(3) NULL,
        [TemplateCode] nvarchar(80) NULL,
        [PreviousJson] nvarchar(max) NULL,
        [NewJson] nvarchar(max) NULL,
        [ChangedBy] bigint NULL,
        [ChangedDate] datetime2(3) NOT NULL CONSTRAINT [DF_tax_AuditEvent_Changed] DEFAULT (SYSUTCDATETIME()),
        [ApprovalStatus] nvarchar(30) NULL,
        [Notes] nvarchar(1000) NULL
    );
    CREATE INDEX [IX_tax_AuditEvent_Screen]
        ON [tax].[AuditEvent]([ScreenKey], [ChangedDate]);
END
GO

IF OBJECT_ID(N'tax.RuleVersion', N'U') IS NULL
BEGIN
    CREATE TABLE [tax].[RuleVersion] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_tax_RuleVersion] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_tax_RuleVersion_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NULL,
        [CountryCode] nvarchar(3) NOT NULL,
        [TemplateCode] nvarchar(80) NOT NULL,
        [TaxYear] nvarchar(30) NULL,
        [VersionNumber] nvarchar(40) NOT NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_tax_RuleVersion_Status] DEFAULT (N'Draft'),
        [CreatedBy] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_tax_RuleVersion_Created] DEFAULT (SYSUTCDATETIME()),
        [ReviewedBy] bigint NULL,
        [ApprovedBy] bigint NULL,
        [PublishedDate] datetime2(3) NULL,
        [EffectiveFrom] date NULL,
        [EffectiveTo] date NULL,
        [ChangeSummary] nvarchar(max) NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_tax_RuleVersion_Deleted] DEFAULT ((0))
    );
    CREATE UNIQUE INDEX [UX_tax_RuleVersion]
        ON [tax].[RuleVersion]([CompanyId], [CountryCode], [TemplateCode], [VersionNumber]) WHERE [IsDeleted] = 0;
END
GO

/* TEST ONLY seed — illustrative UI labels, not production legal rates. */
IF NOT EXISTS (SELECT 1 FROM tax.ConfigRecord WHERE ScreenKey = N'CountryRules' AND Code = N'IND_SALARY_TDS' AND IsDeleted = 0)
BEGIN
    INSERT INTO tax.ConfigRecord (PublicId, CompanyId, Module, ScreenKey, CountryCode, TaxSystemCode, TemplateCode, Name, Code, Status, VersionLabel, EffectiveFrom, EffectiveTo, PayloadJson, IsSystem, CreatedDate, IsDeleted)
    VALUES
    (NEWID(), NULL, N'Configuration', N'CountryRules', N'IND', N'SALARY_TDS', NULL, N'India — Salary TDS', N'IND_SALARY_TDS', N'Active', N'v2.1', '2026-04-01', '2027-03-31', N'{"description":"TEST ONLY — not a legal rate pack","jurisdiction":"National","taxYearType":"FY"}', 1, SYSUTCDATETIME(), 0),
    (NEWID(), NULL, N'Configuration', N'CountryRules', N'USA', N'FEDERAL_WH', NULL, N'United States — Federal Withholding', N'USA_FED_WH', N'Active', N'v1.0', '2026-01-01', '2026-12-31', N'{"description":"TEST ONLY","jurisdiction":"Federal","taxYearType":"CY"}', 1, SYSUTCDATETIME(), 0),
    (NEWID(), NULL, N'Configuration', N'CountryRules', N'MUS', N'PAYE', NULL, N'Mauritius — PAYE', N'MUS_PAYE', N'Draft', N'v1.0', '2026-07-01', '2027-06-30', N'{"description":"TEST ONLY","jurisdiction":"National","taxYearType":"FY"}', 1, SYSUTCDATETIME(), 0),
    (NEWID(), NULL, N'Configuration', N'CountryRules', N'ARE', N'NO_PIT', NULL, N'UAE — No Personal Income Tax', N'ARE_NO_PIT', N'Active', N'v1.0', '2026-01-01', NULL, N'{"description":"TEST ONLY — zero PIT configuration","jurisdiction":"National","taxYearType":"CY"}', 1, SYSUTCDATETIME(), 0),
    (NEWID(), NULL, N'Configuration', N'TaxTemplates', N'IND', N'SALARY_TDS', N'IND_TDS_STD', N'India - Salary TDS (Standard)', N'IND_TDS_STD', N'Active', N'v2.1', '2026-04-01', '2027-03-31', N'{"templateType":"SystemTemplate","description":"TEST ONLY AETRAM system template"}', 1, SYSUTCDATETIME(), 0);
END
GO
