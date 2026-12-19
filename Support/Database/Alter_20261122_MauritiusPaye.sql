-- Additive Mauritius PAYE + EDF + Fair Share (Stage 4).
-- Does NOT alter India TDS V1/V2, US FIT, payroll lines, or payslips.
-- Does NOT run from application startup — review then apply on UAT only.
-- Sources: https://www.mra.mu/index.php/employers/paye
--          https://www.mra.mu/download/EDFForm.pdf (IY ending 30 Jun 2027)
--          https://www.mra.mu/index.php/employers/paye/fair-share-contribution

SET NOCOUNT ON;

IF OBJECT_ID(N'pay.MauritiusPayeRuleConfig', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[MauritiusPayeRuleConfig] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_MuPayeRuleConfig] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_MuPayeCfg_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NULL,
        [GlobalTaxRuleSetVersionId] bigint NULL,
        [IncomeYearCode] nvarchar(20) NOT NULL, -- e.g. IY2026-27
        [IncomeYearStart] date NOT NULL,
        [IncomeYearEnd] date NOT NULL,
        [SourceUrl] nvarchar(500) NOT NULL,
        [EdfSourceUrl] nvarchar(500) NULL,
        [ApprovalStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_MuPayeCfg_Status] DEFAULT (N'Draft'),
        [RequiresMraReview] bit NOT NULL CONSTRAINT [DF_pay_MuPayeCfg_Review] DEFAULT ((1)),
        [MonthlyExemptionThreshold] decimal(18,2) NOT NULL, -- e.g. 38462
        [DirectorFlatRatePercent] decimal(9,4) NOT NULL CONSTRAINT [DF_pay_MuPayeCfg_Dir15] DEFAULT ((15)),
        [DirectorOptionalRatePercent] decimal(9,4) NOT NULL CONSTRAINT [DF_pay_MuPayeCfg_Dir20] DEFAULT ((20)),
        [MissingEdfFlatRatePercent] decimal(9,4) NOT NULL CONSTRAINT [DF_pay_MuPayeCfg_Miss15] DEFAULT ((15)),
        [MissingEdfOptionalRatePercent] decimal(9,4) NOT NULL CONSTRAINT [DF_pay_MuPayeCfg_Miss20] DEFAULT ((20)),
        [FairShareAnnualThreshold] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_MuPayeCfg_FsAnn] DEFAULT ((12000000)),
        [FairShareMonthlyEmolumentThreshold] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_MuPayeCfg_FsMon] DEFAULT ((923077)),
        [FairShareRatePercent] decimal(9,4) NOT NULL CONSTRAINT [DF_pay_MuPayeCfg_FsRate] DEFAULT ((15)),
        [FairShareEffectiveFrom] date NOT NULL,
        [FairShareEffectiveTo] date NOT NULL,
        [BracketsJson] nvarchar(max) NOT NULL,
        [DependentDeductionsJson] nvarchar(max) NOT NULL,
        [ReliefCapsJson] nvarchar(max) NULL,
        [Notes] nvarchar(2000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_MuPayeCfg_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_MuPayeCfg_Deleted] DEFAULT ((0))
    );
    CREATE INDEX [IX_pay_MuPayeCfg_Year]
        ON [pay].[MauritiusPayeRuleConfig]([IncomeYearCode], [ApprovalStatus]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'pay.EmployeeMauritiusEdf', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[EmployeeMauritiusEdf] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_EmployeeMuEdf] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_MuEdf_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [IncomeYearCode] nvarchar(20) NOT NULL,
        [IsResident] bit NOT NULL,
        [IsDesignatedEdfEmployer] bit NOT NULL CONSTRAINT [DF_pay_MuEdf_Designated] DEFAULT ((1)),
        [NidLast4] nvarchar(4) NULL,
        [NcidLast4] nvarchar(4) NULL,
        [TanReference] nvarchar(40) NULL,
        [IdentityReferenceToken] nvarchar(100) NULL,
        [DependentCount] int NOT NULL CONSTRAINT [DF_pay_MuEdf_Deps] DEFAULT ((0)),
        [DependentDeductionAmount] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_MuEdf_DepAmt] DEFAULT ((0)),
        [AdditionalRetiredOrDisabled] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_MuEdf_Ret] DEFAULT ((0)),
        [AdditionalTertiaryEducation] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_MuEdf_Tert] DEFAULT ((0)),
        [InterestReliefHousing] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_MuEdf_House] DEFAULT ((0)),
        [MedicalInsuranceRelief] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_MuEdf_Med] DEFAULT ((0)),
        [SolarEnergyInvestment] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_MuEdf_Solar] DEFAULT ((0)),
        [RainwaterHarvesting] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_MuEdf_Rain] DEFAULT ((0)),
        [FastChargerInvestment] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_MuEdf_Charger] DEFAULT ((0)),
        [CharitableDonation] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_MuEdf_Don] DEFAULT ((0)),
        [PersonalPensionContribution] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_MuEdf_Pens] DEFAULT ((0)),
        [PrivateSchoolFees] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_MuEdf_School] DEFAULT ((0)),
        [CarerDeduction] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_MuEdf_Carer] DEFAULT ((0)),
        [OtherReliefsTotal] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_MuEdf_Other] DEFAULT ((0)),
        [TotalReliefsClaimed] decimal(18,2) NOT NULL,
        [HasAnyClaim] bit NOT NULL CONSTRAINT [DF_pay_MuEdf_HasClaim] DEFAULT ((0)),
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_MuEdf_Status] DEFAULT (N'Draft'),
        [EmployeeCertified] bit NOT NULL CONSTRAINT [DF_pay_MuEdf_Cert] DEFAULT ((0)),
        [SubmittedAt] datetime2(3) NULL,
        [EffectiveFrom] date NOT NULL,
        [EffectiveTo] date NULL,
        [SnapshotJson] nvarchar(max) NULL,
        [SupersedesPublicId] uniqueidentifier NULL,
        [AcceptedBy] bigint NULL,
        [AcceptedAt] datetime2(3) NULL,
        [CreatedBy] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_MuEdf_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_MuEdf_Deleted] DEFAULT ((0))
    );
    CREATE INDEX [IX_pay_MuEdf_Emp]
        ON [pay].[EmployeeMauritiusEdf]([CompanyId], [EmployeeId], [IncomeYearCode], [EffectiveFrom]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'pay.MauritiusEmployeeResidency', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[MauritiusEmployeeResidency] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_MuResidency] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_MuRes_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [IsResident] bit NOT NULL,
        [EvidenceRef] nvarchar(200) NULL,
        [ReviewStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_MuRes_Status] DEFAULT (N'Draft'),
        [EffectiveFrom] date NOT NULL,
        [EffectiveTo] date NULL,
        [ReviewedBy] bigint NULL,
        [ReviewedAt] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_MuRes_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_MuRes_Deleted] DEFAULT ((0))
    );
    CREATE INDEX [IX_pay_MuRes_Emp]
        ON [pay].[MauritiusEmployeeResidency]([CompanyId], [EmployeeId], [EffectiveFrom]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'pay.MauritiusPayeEarningTreatment', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[MauritiusPayeEarningTreatment] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_MuEarn] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_MuEarn_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [ComponentCode] nvarchar(50) NOT NULL,
        [TreatmentCode] nvarchar(40) NOT NULL, -- TaxableEmolument | Exempt | TravellingExcluded | PrescribedBonus | Arrears | DirectorFee | Fringe
        [SourceReference] nvarchar(200) NULL,
        [EffectiveFrom] date NOT NULL,
        [EffectiveTo] date NULL,
        [ApprovalStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_MuEarn_Status] DEFAULT (N'Draft'),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_MuEarn_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_MuEarn_Deleted] DEFAULT ((0))
    );
    CREATE UNIQUE INDEX [UX_pay_MuEarn_Comp]
        ON [pay].[MauritiusPayeEarningTreatment]([CompanyId], [ComponentCode], [EffectiveFrom]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'pay.MauritiusPayeCalculationSnapshot', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[MauritiusPayeCalculationSnapshot] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_MuPayeSnap] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_MuPayeSnap_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [IncomeYearCode] nvarchar(20) NOT NULL,
        [PeriodStart] date NOT NULL,
        [PeriodEnd] date NOT NULL,
        [RuleConfigPublicId] uniqueidentifier NULL,
        [EdfPublicId] uniqueidentifier NULL,
        [IsPreview] bit NOT NULL CONSTRAINT [DF_pay_MuPayeSnap_Preview] DEFAULT ((1)),
        [PeriodPaye] decimal(18,2) NOT NULL,
        [PeriodFairShare] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_MuPayeSnap_Fs] DEFAULT ((0)),
        [TraceJson] nvarchar(max) NULL,
        [ResultJson] nvarchar(max) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_MuPayeSnap_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_MuPayeSnap_Deleted] DEFAULT ((0))
    );
    CREATE INDEX [IX_pay_MuPayeSnap_Emp]
        ON [pay].[MauritiusPayeCalculationSnapshot]([CompanyId], [EmployeeId], [IncomeYearCode]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'pay.MauritiusPayeReturnExport', N'U') IS NULL
BEGIN
    CREATE TABLE [pay].[MauritiusPayeReturnExport] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_MuPayeReturn] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_MuPayeRet_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [ReturnYear] int NOT NULL,
        [ReturnMonth] int NOT NULL,
        [IncomeYearCode] nvarchar(20) NOT NULL,
        [IsPreview] bit NOT NULL CONSTRAINT [DF_pay_MuPayeRet_Preview] DEFAULT ((1)),
        [RowCount] int NOT NULL,
        [CsvContent] nvarchar(max) NULL,
        [ValidationNotes] nvarchar(max) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_MuPayeRet_Created] DEFAULT (SYSUTCDATETIME()),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_MuPayeRet_Deleted] DEFAULT ((0))
    );
END
GO

IF OBJECT_ID(N'pay.GlobalTaxPeriod', N'U') IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxPeriod] WHERE [CountryCode]=N'MU' AND [PeriodCode]=N'IY2026-27' AND [IsDeleted]=0)
        INSERT INTO [pay].[GlobalTaxPeriod]([CountryCode],[PeriodCode],[Name],[StartDate],[EndDate],[IsActive])
        VALUES (N'MU', N'IY2026-27', N'Mauritius income year Jul 2026–Jun 2027', '2026-07-01', '2027-06-30', 0);
END
GO

IF OBJECT_ID(N'pay.GlobalTaxSourceReference', N'U') IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxSourceReference] WHERE [CountryCode]=N'MU' AND [ProgramCode]=N'MU_PAYE' AND [Title] LIKE N'MRA PAYE (employers)%' AND [IsDeleted]=0)
        INSERT INTO [pay].[GlobalTaxSourceReference]([CountryCode],[ProgramCode],[Title],[SourceUrl],[AuthorityName],[LegalReference])
        VALUES (N'MU', N'MU_PAYE', N'MRA PAYE (employers)', N'https://www.mra.mu/index.php/employers/paye', N'MRA', N'Cumulative PAYE; bands; 1/13; Fair Share monthly withholding');

    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxSourceReference] WHERE [CountryCode]=N'MU' AND [ProgramCode]=N'MU_PAYE' AND [Title] LIKE N'EDF Form IY ending 30 Jun 2027%' AND [IsDeleted]=0)
        INSERT INTO [pay].[GlobalTaxSourceReference]([CountryCode],[ProgramCode],[Title],[SourceUrl],[AuthorityName],[LegalReference])
        VALUES (N'MU', N'MU_PAYE', N'EDF Form IY ending 30 Jun 2027', N'https://www.mra.mu/download/EDFForm.pdf', N'MRA', N'Dependent deductions; IY 2026/27 rate notes');

    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxSourceReference] WHERE [CountryCode]=N'MU' AND [ProgramCode]=N'MU_PAYE' AND [Title] LIKE N'Fair Share Contribution%' AND [IsDeleted]=0)
        INSERT INTO [pay].[GlobalTaxSourceReference]([CountryCode],[ProgramCode],[Title],[SourceUrl],[AuthorityName],[LegalReference])
        VALUES (N'MU', N'MU_PAYE', N'Fair Share Contribution', N'https://www.mra.mu/index.php/employers/paye/fair-share-contribution', N'MRA', N'15% above Rs 12m; Jul 2025–Jun 2028');

    IF NOT EXISTS (SELECT 1 FROM [pay].[GlobalTaxSourceReference] WHERE [CountryCode]=N'MU' AND [ProgramCode]=N'MU_PAYE' AND [Title] LIKE N'MRA PAYE Guide%' AND [IsDeleted]=0)
        INSERT INTO [pay].[GlobalTaxSourceReference]([CountryCode],[ProgramCode],[Title],[SourceUrl],[AuthorityName],[LegalReference])
        VALUES (N'MU', N'MU_PAYE', N'MRA PAYE Guide PDF', N'https://www.mra.mu/download/PAYEGuide.pdf', N'MRA', N'Missing EDF flat 15%; bonus; director fees; rounding');
END
GO
