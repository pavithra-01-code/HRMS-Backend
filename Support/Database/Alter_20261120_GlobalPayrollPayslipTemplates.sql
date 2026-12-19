-- Global Payroll — Payslip Template Designer (gp.* only)
-- Idempotent UAT/support script. Prefer schema patch hosted service for local/dev.

IF OBJECT_ID(N'gp.PayrollConfigurationProfile', N'U') IS NOT NULL
   AND COL_LENGTH(N'gp.PayrollConfigurationProfile', N'PayslipTemplateVersionId') IS NULL
    ALTER TABLE [gp].[PayrollConfigurationProfile]
        ADD [PayslipTemplateVersionId] bigint NULL;

IF OBJECT_ID(N'gp.PayslipTemplate', N'U') IS NULL
BEGIN
    CREATE TABLE [gp].[PayslipTemplate] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_PayslipTemplate] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_PayslipTemplate_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [OrganizationId] bigint NULL,
        [LegalEntityId] bigint NULL,
        [ConfigurationProfileId] bigint NULL,
        [Code] nvarchar(40) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [CountryCode] nvarchar(2) NOT NULL CONSTRAINT [DF_gp_PayslipTemplate_Country] DEFAULT (N'IN'),
        [CurrencyCode] varchar(3) NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_PayslipTemplate_Status] DEFAULT (N'Draft'),
        [CurrentVersionId] bigint NULL,
        [IsActive] bit NOT NULL CONSTRAINT [DF_gp_PayslipTemplate_Active] DEFAULT ((1)),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_PayslipTemplate_Created] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_PayslipTemplate_Deleted] DEFAULT ((0)),
        [VersionNo] rowversion NOT NULL
    );
    CREATE UNIQUE INDEX [UX_gp_PayslipTemplate_PublicId] ON [gp].[PayslipTemplate]([PublicId]);
    CREATE UNIQUE INDEX [UX_gp_PayslipTemplate_Code]
        ON [gp].[PayslipTemplate]([CompanyId], [Code]) WHERE [IsDeleted] = 0;
END

IF OBJECT_ID(N'gp.PayslipTemplateVersion', N'U') IS NULL
BEGIN
    CREATE TABLE [gp].[PayslipTemplateVersion] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_PayslipTemplateVersion] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_PayslipTemplateVersion_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [TemplateId] bigint NOT NULL,
        [VersionLabel] nvarchar(40) NOT NULL CONSTRAINT [DF_gp_PayslipTemplateVersion_Label] DEFAULT (N'v0.1'),
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_PayslipTemplateVersion_Status] DEFAULT (N'Draft'),
        [IsImmutable] bit NOT NULL CONSTRAINT [DF_gp_PayslipTemplateVersion_Imm] DEFAULT ((0)),
        [EffectiveFrom] date NULL,
        [EffectiveTo] date NULL,
        [LayoutJson] nvarchar(max) NULL,
        [Notes] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_PayslipTemplateVersion_Created] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [ValidatedDate] datetime2(3) NULL,
        [ValidatedBy] bigint NULL,
        [PublishedDate] datetime2(3) NULL,
        [PublishedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_PayslipTemplateVersion_Deleted] DEFAULT ((0)),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [FK_gp_PayslipTemplateVersion_Template]
            FOREIGN KEY ([TemplateId]) REFERENCES [gp].[PayslipTemplate]([Id])
    );
    CREATE UNIQUE INDEX [UX_gp_PayslipTemplateVersion_PublicId]
        ON [gp].[PayslipTemplateVersion]([PublicId]);
END

IF OBJECT_ID(N'gp.PayslipTemplateActivity', N'U') IS NULL
BEGIN
    CREATE TABLE [gp].[PayslipTemplateActivity] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_PayslipTemplateActivity] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_PayslipTemplateActivity_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [TemplateId] bigint NOT NULL,
        [VersionId] bigint NULL,
        [Action] nvarchar(40) NOT NULL,
        [Summary] nvarchar(500) NOT NULL,
        [ActorUserId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_PayslipTemplateActivity_Created] DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [FK_gp_PayslipTemplateActivity_Template]
            FOREIGN KEY ([TemplateId]) REFERENCES [gp].[PayslipTemplate]([Id])
    );
END

IF OBJECT_ID(N'gp.Payslip', N'U') IS NOT NULL
   AND COL_LENGTH(N'gp.Payslip', N'TemplateVersionId') IS NULL
    ALTER TABLE [gp].[Payslip]
        ADD [TemplateVersionId] bigint NULL;
