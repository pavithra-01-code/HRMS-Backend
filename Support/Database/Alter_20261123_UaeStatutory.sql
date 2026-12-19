-- Additive UAE Payroll Statutory Compliance (Stage 5).
-- Does NOT alter India/US/Mauritius tax tables, payroll lines, or payslips.
-- Does NOT run from application startup — review then apply on UAT only.
-- Sources: GPSSA Federal Law 57/2023; Law 7/1999; MoHRE Decree-Law 33/2021 Art.51;
--          Cabinet Resolution 96/2023; u.ae taxation (no personal income tax).

SET NOCOUNT ON;

IF OBJECT_ID(N'pay.UaeStatutoryRuleConfig', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[UaeStatutoryRuleConfig] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_UaeStatRule] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_UaeStatRule_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NULL,
        [ConfigCode] nvarchar(40) NOT NULL, -- GPSSA_LAW57 | LEGACY_LAW7 | GCC_RATES | EOSG | SAVINGS96
        [AuthorityCode] nvarchar(40) NOT NULL CONSTRAINT [DF_pay_UaeStatRule_Auth] DEFAULT (N'GPSSA'),
        [JurisdictionCode] nvarchar(40) NOT NULL CONSTRAINT [DF_pay_UaeStatRule_Jur] DEFAULT (N'AE-NAT'),
        [SourceUrl] nvarchar(500) NOT NULL,
        [LegalReference] nvarchar(300) NULL,
        [ApprovalStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_UaeStatRule_Status] DEFAULT (N'Draft'),
        [RequiresLegalReview] bit NOT NULL CONSTRAINT [DF_pay_UaeStatRule_Review] DEFAULT ((1)),
        [EffectiveFrom] date NOT NULL,
        [EffectiveTo] date NULL,
        [ParametersJson] nvarchar(max) NOT NULL,
        [Notes] nvarchar(2000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_UaeStatRule_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_UaeStatRule_Deleted] DEFAULT ((0))
    );
    CREATE INDEX [IX_pay_UaeStatRule_Code]
        ON [pay].[UaeStatutoryRuleConfig]([ConfigCode], [ApprovalStatus]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'pay.UaeEmployeeStatutoryProfile', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[UaeEmployeeStatutoryProfile] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_UaeEmpProfile] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_UaeEmpProfile_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [EmirateCode] nvarchar(40) NOT NULL,
        [JurisdictionCode] nvarchar(40) NOT NULL,
        [NationalityCode] nvarchar(3) NOT NULL, -- AE, SA, BH, KW, OM, QA, or other
        [EmployerSector] nvarchar(30) NOT NULL, -- Private | Government
        [AuthorityCode] nvarchar(40) NOT NULL, -- GPSSA | ABU_DHABI_PF | SHARJAH_SSF | HOME_GCC | AWAITING
        [PensionCohort] nvarchar(40) NOT NULL, -- Law57 | Legacy1999 | GccExtension | ExpatEosg | SavingsScheme | Unknown
        [FirstInsuredDate] date NULL,
        [PensionRegistrationRef] nvarchar(100) NULL,
        [RegistrationLast4] nvarchar(4) NULL,
        [GccHomeCountryCode] nvarchar(3) NULL,
        [GccRegistrationRef] nvarchar(100) NULL,
        [EndOfServiceRegime] nvarchar(40) NOT NULL, -- TraditionalGratuity | AlternativeSavings | PensionCovered | Awaiting
        [SavingsFundProvider] nvarchar(150) NULL,
        [SavingsEnrollmentDate] date NULL,
        [IsEmployerEnrolledInSavings] bit NOT NULL CONSTRAINT [DF_pay_UaeEmpProfile_SavEmp] DEFAULT ((0)),
        [IsEmployeeInSavingsScheme] bit NOT NULL CONSTRAINT [DF_pay_UaeEmpProfile_SavEe] DEFAULT ((0)),
        [EmploymentPattern] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_UaeEmpProfile_Pat] DEFAULT (N'FullTime'),
        [WorkingHoursFraction] decimal(9,4) NULL, -- for part-time/job-share (legal review)
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_UaeEmpProfile_Status] DEFAULT (N'Draft'),
        [EvidenceRef] nvarchar(200) NULL,
        [ApprovedBy] bigint NULL,
        [ApprovedAt] datetime2(3) NULL,
        [EffectiveFrom] date NOT NULL,
        [EffectiveTo] date NULL,
        [SnapshotJson] nvarchar(max) NULL,
        [CreatedBy] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_UaeEmpProfile_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_UaeEmpProfile_Deleted] DEFAULT ((0))
    );
    CREATE INDEX [IX_pay_UaeEmpProfile_Emp]
        ON [pay].[UaeEmployeeStatutoryProfile]([CompanyId], [EmployeeId], [EffectiveFrom]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'pay.UaeContributionSalaryComponent', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[UaeContributionSalaryComponent] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_UaeContribComp] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_UaeContrib_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [ComponentCode] nvarchar(50) NOT NULL,
        [IncludeInContributionSalary] bit NOT NULL CONSTRAINT [DF_pay_UaeContrib_Incl] DEFAULT ((1)),
        [SourceReference] nvarchar(200) NULL,
        [EffectiveFrom] date NOT NULL,
        [EffectiveTo] date NULL,
        [ApprovalStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_UaeContrib_Status] DEFAULT (N'Draft'),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_UaeContrib_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_UaeContrib_Deleted] DEFAULT ((0))
    );
END
GO

IF OBJECT_ID(N'pay.UaeStatutoryCalculationSnapshot', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[UaeStatutoryCalculationSnapshot] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_UaeStatSnap] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_UaeStatSnap_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [ProgramCode] nvarchar(50) NOT NULL,
        [PeriodStart] date NOT NULL,
        [PeriodEnd] date NOT NULL,
        [RuleConfigPublicId] uniqueidentifier NULL,
        [ProfilePublicId] uniqueidentifier NULL,
        [IsPreview] bit NOT NULL CONSTRAINT [DF_pay_UaeStatSnap_Preview] DEFAULT ((1)),
        [EmployeeAmount] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_UaeStatSnap_Ee] DEFAULT ((0)),
        [EmployerAmount] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_UaeStatSnap_Er] DEFAULT ((0)),
        [GovernmentSupport] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_UaeStatSnap_Gov] DEFAULT ((0)),
        [TraceJson] nvarchar(max) NULL,
        [ResultJson] nvarchar(max) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_UaeStatSnap_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_UaeStatSnap_Deleted] DEFAULT ((0))
    );
    CREATE INDEX [IX_pay_UaeStatSnap_Emp]
        ON [pay].[UaeStatutoryCalculationSnapshot]([CompanyId], [EmployeeId], [ProgramCode]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'pay.UaeGratuitySettlement', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[UaeGratuitySettlement] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_UaeGratSett] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_UaeGrat_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [ServiceFrom] date NOT NULL,
        [ServiceTo] date NOT NULL,
        [AmountPaid] decimal(18,2) NOT NULL,
        [BasicWageUsed] decimal(18,2) NOT NULL,
        [EvidenceRef] nvarchar(200) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_UaeGrat_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_UaeGrat_Deleted] DEFAULT ((0))
    );
END
GO

/* Catalog programs — additive, inactive */
IF OBJECT_ID(N'pay.GlobalTaxProgram', N'U') IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxProgram] WHERE [ProgramCode]=N'AE_GPSSA_PENSION' AND [IsDeleted]=0)
        INSERT INTO [pay].[GlobalTaxProgram]([CountryCode],[ProgramCode],[Name],[ProgramKind],[StrategyCode],[IsImplemented],[IsActive],[SourceUrl],[LegalReference])
        VALUES (N'AE', N'AE_GPSSA_PENSION', N'GPSSA Federal Law 57/2023 pension', N'SocialInsurance', N'FIXED_PERIOD_AMOUNT', 0, 0,
                N'https://www.gpssa.gov.ae/pages/en/laws-and-regulations', N'Inactive until RuleConfig + cohort approved');

    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxProgram] WHERE [ProgramCode]=N'AE_LEGACY_PENSION' AND [IsDeleted]=0)
        INSERT INTO [pay].[GlobalTaxProgram]([CountryCode],[ProgramCode],[Name],[ProgramKind],[StrategyCode],[IsImplemented],[IsActive],[SourceUrl],[LegalReference])
        VALUES (N'AE', N'AE_LEGACY_PENSION', N'GPSSA Legacy Law 7/1999 pension', N'SocialInsurance', N'FIXED_PERIOD_AMOUNT', 0, 0,
                N'https://www.gpssa.gov.ae/pages/en/media-center/news/gpssa-insureds-contribution-payment-may-be-extended-15th-day-each-month', N'Inactive — cohort before 31 Oct 2023');

    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxProgram] WHERE [ProgramCode]=N'AE_GCC_SOCIAL_INSURANCE' AND [IsDeleted]=0)
        INSERT INTO [pay].[GlobalTaxProgram]([CountryCode],[ProgramCode],[Name],[ProgramKind],[StrategyCode],[IsImplemented],[IsActive],[SourceUrl],[LegalReference])
        VALUES (N'AE', N'AE_GCC_SOCIAL_INSURANCE', N'GCC Insurance Protection Extension', N'SocialInsurance', N'FIXED_PERIOD_AMOUNT', 0, 0,
                N'https://www.gpssa.gov.ae/pages/en/services/gcc-overview', N'Home-country rates — RequiresLegalReview');

    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxProgram] WHERE [ProgramCode]=N'AE_END_OF_SERVICE_GRATUITY' AND [IsDeleted]=0)
        INSERT INTO [pay].[GlobalTaxProgram]([CountryCode],[ProgramCode],[Name],[ProgramKind],[StrategyCode],[IsImplemented],[IsActive],[SourceUrl],[LegalReference])
        VALUES (N'AE', N'AE_END_OF_SERVICE_GRATUITY', N'UAE expatriate end-of-service gratuity', N'EndOfService', N'FIXED_PERIOD_AMOUNT', 0, 0,
                N'https://u.ae/en/information-and-services/jobs/sector-of-employment/employment-in-the-private-sector/end-of-service-benefits-for-employees-in-the-private-sector', N'Decree-Law 33/2021 Art.51');

    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxProgram] WHERE [ProgramCode]=N'AE_END_OF_SERVICE_SAVINGS' AND [IsDeleted]=0)
        INSERT INTO [pay].[GlobalTaxProgram]([CountryCode],[ProgramCode],[Name],[ProgramKind],[StrategyCode],[IsImplemented],[IsActive],[SourceUrl],[LegalReference])
        VALUES (N'AE', N'AE_END_OF_SERVICE_SAVINGS', N'Alternative EOS savings (Cabinet 96/2023)', N'EndOfService', N'FIXED_PERIOD_AMOUNT', 0, 0,
                N'https://www.mohre.gov.ae/assets/download/c7ea6970/cabinet-resolution-no-96-of-2023-regarding-an-alternative-end-of-service-benefits-system-en.aspx', N'Optional employer enrollment');
END
GO

IF OBJECT_ID(N'pay.GlobalTaxJurisdiction', N'U') IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxJurisdiction] WHERE [CountryCode]=N'AE' AND [JurisdictionCode]=N'AE-DXB' AND [IsDeleted]=0)
        INSERT INTO [pay].[GlobalTaxJurisdiction]([CountryCode],[JurisdictionCode],[Name],[LevelCode],[IsSupported],[SupportNotes])
        VALUES (N'AE', N'AE-DXB', N'Dubai', N'Emirate', 0, N'AwaitingLegalValidation for authority routing');
    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxJurisdiction] WHERE [CountryCode]=N'AE' AND [JurisdictionCode]=N'AE-AUH' AND [IsDeleted]=0)
        INSERT INTO [pay].[GlobalTaxJurisdiction]([CountryCode],[JurisdictionCode],[Name],[LevelCode],[IsSupported],[SupportNotes])
        VALUES (N'AE', N'AE-AUH', N'Abu Dhabi', N'Emirate', 0, N'Abu Dhabi Pension Fund — do not fallback to GPSSA rates');
    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxJurisdiction] WHERE [CountryCode]=N'AE' AND [JurisdictionCode]=N'AE-SHJ' AND [IsDeleted]=0)
        INSERT INTO [pay].[GlobalTaxJurisdiction]([CountryCode],[JurisdictionCode],[Name],[LevelCode],[IsSupported],[SupportNotes])
        VALUES (N'AE', N'AE-SHJ', N'Sharjah', N'Emirate', 0, N'Sharjah Social Security Fund — AwaitingLegalValidation');
    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxJurisdiction] WHERE [CountryCode]=N'AE' AND [JurisdictionCode]=N'AE-DIFC' AND [IsDeleted]=0)
        INSERT INTO [pay].[GlobalTaxJurisdiction]([CountryCode],[JurisdictionCode],[Name],[LevelCode],[IsSupported],[SupportNotes])
        VALUES (N'AE', N'AE-DIFC', N'DIFC', N'FreeZone', 0, N'DIFC Employment Law / DEWS — inactive until configured');
    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxJurisdiction] WHERE [CountryCode]=N'AE' AND [JurisdictionCode]=N'AE-ADGM' AND [IsDeleted]=0)
        INSERT INTO [pay].[GlobalTaxJurisdiction]([CountryCode],[JurisdictionCode],[Name],[LevelCode],[IsSupported],[SupportNotes])
        VALUES (N'AE', N'AE-ADGM', N'ADGM', N'FreeZone', 0, N'ADGM Employment Regulations — inactive until configured');
END
GO

IF OBJECT_ID(N'pay.GlobalTaxSourceReference', N'U') IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxSourceReference] WHERE [CountryCode]=N'AE' AND [ProgramCode]=N'AE_GPSSA_PENSION' AND [Title] LIKE N'Federal Law 57/2023%' AND [IsDeleted]=0)
        INSERT INTO [pay].[GlobalTaxSourceReference]([CountryCode],[ProgramCode],[Title],[SourceUrl],[AuthorityName],[LegalReference])
        VALUES (N'AE', N'AE_GPSSA_PENSION', N'Federal Law 57/2023 Pension and Social Security', N'https://www.gpssa.gov.ae/pages/en/laws-and-regulations', N'GPSSA', N'11%/15%; gov 2.5% private <20k; caps 3k–70k private / 100k gov');

    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxSourceReference] WHERE [CountryCode]=N'AE' AND [ProgramCode]=N'AE_END_OF_SERVICE_GRATUITY' AND [Title] LIKE N'Decree-Law 33/2021 Art.51%' AND [IsDeleted]=0)
        INSERT INTO [pay].[GlobalTaxSourceReference]([CountryCode],[ProgramCode],[Title],[SourceUrl],[AuthorityName],[LegalReference])
        VALUES (N'AE', N'AE_END_OF_SERVICE_GRATUITY', N'Decree-Law 33/2021 Art.51 EOS benefits', N'https://mohre.gov.ae/assets/download/8cd7cf08/Federal%20Decree-Law%20No.%2033%20of%202021%20Regarding%20the%20Regulation%20of%20Employment%20Relationship%20and%20its%20amendments.pdf.aspx', N'MoHRE', N'21/30 days basic; unpaid excluded; cap 2 years wage');

    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxSourceReference] WHERE [CountryCode]=N'AE' AND [ProgramCode]=N'AE_END_OF_SERVICE_SAVINGS' AND [Title] LIKE N'Cabinet Resolution 96/2023%' AND [IsDeleted]=0)
        INSERT INTO [pay].[GlobalTaxSourceReference]([CountryCode],[ProgramCode],[Title],[SourceUrl],[AuthorityName],[LegalReference])
        VALUES (N'AE', N'AE_END_OF_SERVICE_SAVINGS', N'Cabinet Resolution 96/2023 alternative EOS', N'https://www.mohre.gov.ae/assets/download/c7ea6970/cabinet-resolution-no-96-of-2023-regarding-an-alternative-end-of-service-benefits-system-en.aspx', N'MoHRE/Cabinet', N'5.83%/8.33%; voluntary ≤25%; transfer within 15 days');

    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxSourceReference] WHERE [CountryCode]=N'AE' AND [ProgramCode]=N'AE_NO_PIT' AND [Title] LIKE N'UAE Taxation%' AND [IsDeleted]=0)
        INSERT INTO [pay].[GlobalTaxSourceReference]([CountryCode],[ProgramCode],[Title],[SourceUrl],[AuthorityName],[LegalReference])
        VALUES (N'AE', N'AE_NO_PIT', N'UAE Taxation overview — no personal income tax', N'https://u.ae/en/information-and-services/finance-and-investment/taxation', N'UAE Government', N'No employee PIT under general framework');
END
GO
