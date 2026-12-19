-- Additive US Federal Income Tax (FIT) + Form W-4 (Stage 3).
-- Does NOT alter India TDS V1/V2 tables, payroll lines, or payslips.
-- Does NOT run from application startup — review then apply on UAT only.
-- Tables sourced from IRS Publication 15-T (2026) https://www.irs.gov/pub/irs-pdf/p15t.pdf

SET NOCOUNT ON;

IF OBJECT_ID(N'pay.UsFitWithholdingTableSet', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[UsFitWithholdingTableSet] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_UsFitWithholdingTableSet] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_UsFitTableSet_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NULL,
        [GlobalTaxRuleSetVersionId] bigint NULL,
        [TaxYear] int NOT NULL,
        [PublicationCode] nvarchar(40) NOT NULL CONSTRAINT [DF_pay_UsFitTableSet_Pub] DEFAULT (N'Pub15-T'),
        [PublicationVersion] nvarchar(40) NOT NULL,
        [SourceUrl] nvarchar(500) NOT NULL,
        [RetrievedAt] datetime2(3) NOT NULL CONSTRAINT [DF_pay_UsFitTableSet_Retrieved] DEFAULT (SYSUTCDATETIME()),
        [ApprovalStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_UsFitTableSet_Status] DEFAULT (N'Draft'),
        [RequiresIrsReview] bit NOT NULL CONSTRAINT [DF_pay_UsFitTableSet_Review] DEFAULT ((1)),
        [StandardDeductionMfj] decimal(18,2) NOT NULL, -- Worksheet 1A line 1g MFJ when Step 2 unchecked
        [StandardDeductionOther] decimal(18,2) NOT NULL, -- Worksheet 1A line 1g otherwise
        [LegacyAllowanceAmount] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_UsFitTableSet_Allow] DEFAULT ((4300)),
        [OptionalFlatSupplementalRatePercent] decimal(9,4) NOT NULL CONSTRAINT [DF_pay_UsFitTableSet_OptFlat] DEFAULT ((22)),
        [MandatoryFlatSupplementalRatePercent] decimal(9,4) NOT NULL CONSTRAINT [DF_pay_UsFitTableSet_MandFlat] DEFAULT ((37)),
        [MandatoryFlatThresholdYtd] decimal(18,2) NULL,
        [TablesJson] nvarchar(max) NOT NULL, -- STANDARD + Step2Checked schedules by filing status
        [NraAdjustmentJson] nvarchar(max) NULL, -- Pub 15-T Table 1/2 NRA add-ons by frequency
        [Notes] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_UsFitTableSet_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_UsFitTableSet_Deleted] DEFAULT ((0))
    );
    CREATE INDEX [IX_pay_UsFitTableSet_Year]
        ON [pay].[UsFitWithholdingTableSet]([TaxYear], [ApprovalStatus]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'pay.EmployeeFormW4', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[EmployeeFormW4] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_EmployeeFormW4] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_EmployeeFormW4_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [TaxYear] int NOT NULL,
        [FormVersion] nvarchar(20) NOT NULL CONSTRAINT [DF_pay_EmployeeFormW4_Version] DEFAULT (N'2026'),
        [FilingStatus] nvarchar(40) NOT NULL, -- SingleOrMfs | MarriedFilingJointly | HeadOfHousehold
        [MultipleJobsStep2] bit NOT NULL CONSTRAINT [DF_pay_EmployeeFormW4_Step2] DEFAULT ((0)),
        [Step3CreditsAnnual] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeeFormW4_Step3] DEFAULT ((0)),
        [Step4aOtherIncomeAnnual] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeeFormW4_Step4a] DEFAULT ((0)),
        [Step4bDeductionsAnnual] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeeFormW4_Step4b] DEFAULT ((0)),
        [Step4cExtraWithholdingPerPeriod] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeeFormW4_Step4c] DEFAULT ((0)),
        [ClaimExemption] bit NOT NULL CONSTRAINT [DF_pay_EmployeeFormW4_Exempt] DEFAULT ((0)),
        [ExemptionTaxYear] int NULL, -- must not auto-carry to next year
        [IsNonresidentAlien] bit NOT NULL CONSTRAINT [DF_pay_EmployeeFormW4_Nra] DEFAULT ((0)),
        [LegacyAllowances] int NULL, -- 2019 or earlier only
        [SsnLast4] nvarchar(4) NULL, -- masked only; no full SSN storage
        [SsnReferenceToken] nvarchar(100) NULL, -- optional secure vault reference
        [SubmittedAt] datetime2(3) NULL,
        [EffectiveFrom] date NOT NULL,
        [EffectiveTo] date NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_EmployeeFormW4_Status] DEFAULT (N'Draft'),
        [EmployeeCertified] bit NOT NULL CONSTRAINT [DF_pay_EmployeeFormW4_Cert] DEFAULT ((0)),
        [PerjuryDeclarationAccepted] bit NOT NULL CONSTRAINT [DF_pay_EmployeeFormW4_Perjury] DEFAULT ((0)),
        [SignatureEvidenceRef] nvarchar(200) NULL,
        [SnapshotJson] nvarchar(max) NULL, -- immutable submitted snapshot
        [SupersedesPublicId] uniqueidentifier NULL,
        [AcceptedBy] bigint NULL,
        [AcceptedAt] datetime2(3) NULL,
        [CreatedBy] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_EmployeeFormW4_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_EmployeeFormW4_Deleted] DEFAULT ((0))
    );
    CREATE INDEX [IX_pay_EmployeeFormW4_Emp]
        ON [pay].[EmployeeFormW4]([CompanyId], [EmployeeId], [TaxYear], [EffectiveFrom]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'pay.UsFitEarningTreatment', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[UsFitEarningTreatment] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_UsFitEarningTreatment] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_UsFitEarn_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [ComponentCode] nvarchar(50) NOT NULL,
        [TreatmentCode] nvarchar(40) NOT NULL, -- FitTaxable | FitExcluded | Conditional | Fringe | Supplemental
        [TaxablePercent] decimal(9,4) NULL,
        [SourceReference] nvarchar(200) NULL,
        [EffectiveFrom] date NOT NULL,
        [EffectiveTo] date NULL,
        [ApprovalStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_UsFitEarn_Status] DEFAULT (N'Draft'),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_UsFitEarn_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_UsFitEarn_Deleted] DEFAULT ((0))
    );
    CREATE UNIQUE INDEX [UX_pay_UsFitEarn_Comp]
        ON [pay].[UsFitEarningTreatment]([CompanyId], [ComponentCode], [EffectiveFrom]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'pay.UsFitCalculationSnapshot', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[UsFitCalculationSnapshot] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_UsFitCalcSnapshot] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_UsFitSnap_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [TaxYear] int NOT NULL,
        [PayFrequency] nvarchar(20) NOT NULL,
        [PeriodStart] date NOT NULL,
        [PeriodEnd] date NOT NULL,
        [TableSetPublicId] uniqueidentifier NULL,
        [W4PublicId] uniqueidentifier NULL,
        [IsPreview] bit NOT NULL CONSTRAINT [DF_pay_UsFitSnap_Preview] DEFAULT ((1)),
        [PeriodWithholding] decimal(18,2) NOT NULL,
        [TraceJson] nvarchar(max) NULL,
        [ResultJson] nvarchar(max) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_UsFitSnap_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_UsFitSnap_Deleted] DEFAULT ((0))
    );
    CREATE INDEX [IX_pay_UsFitSnap_Emp]
        ON [pay].[UsFitCalculationSnapshot]([CompanyId], [EmployeeId], [TaxYear]) WHERE [IsDeleted] = 0;
END
GO

/* Source references — metadata only */
IF OBJECT_ID(N'pay.GlobalTaxSourceReference', N'U') IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxSourceReference] WHERE [CountryCode]=N'US' AND [ProgramCode]=N'US_FIT_FEDERAL' AND [Title] LIKE N'Publication 15-T (2026)%' AND [IsDeleted]=0)
        INSERT INTO [pay].[GlobalTaxSourceReference]([CountryCode],[ProgramCode],[Title],[SourceUrl],[AuthorityName],[PublicationDate],[LegalReference])
        VALUES (N'US', N'US_FIT_FEDERAL', N'Publication 15-T (2026) Federal Income Tax Withholding Methods',
                N'https://www.irs.gov/publications/p15t', N'IRS', '2026-01-01', N'Pub 15-T 2026; P.L. 119-21 updates; Worksheet 1A');

    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxSourceReference] WHERE [CountryCode]=N'US' AND [ProgramCode]=N'US_FIT_FEDERAL' AND [Title] LIKE N'Form W-4 (2026)%' AND [IsDeleted]=0)
        INSERT INTO [pay].[GlobalTaxSourceReference]([CountryCode],[ProgramCode],[Title],[SourceUrl],[AuthorityName],[LegalReference])
        VALUES (N'US', N'US_FIT_FEDERAL', N'Form W-4 (2026) Employee’s Withholding Certificate',
                N'https://www.irs.gov/forms-pubs/about-form-w-4', N'IRS', N'2026 W-4; exemption checkbox below Step 4(c)');

    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxSourceReference] WHERE [CountryCode]=N'US' AND [ProgramCode]=N'US_FIT_FEDERAL' AND [Title] LIKE N'Publication 15 (2026)%' AND [IsDeleted]=0)
        INSERT INTO [pay].[GlobalTaxSourceReference]([CountryCode],[ProgramCode],[Title],[SourceUrl],[AuthorityName],[LegalReference])
        VALUES (N'US', N'US_FIT_FEDERAL', N'Publication 15 (2026) Employer''s Tax Guide — supplemental wages',
                N'https://www.irs.gov/publications/p15', N'IRS', N'Pub 15 §7 supplemental; FIT only — FICA/FUTA separate');
END
GO
