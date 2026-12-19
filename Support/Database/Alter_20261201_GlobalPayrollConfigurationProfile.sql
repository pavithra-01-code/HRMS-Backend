/* Alter_20261201_GlobalPayrollConfigurationProfile.sql
   Additive Global Payroll Configuration Profile tables (`gp` schema).
   Independent of India V1 payroll (`pay` run/calc tables).
   Manual UAT apply; also auto-patched by GlobalPayrollSchemaPatchHostedService for local/dev. */

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = N'gp')
    EXEC(N'CREATE SCHEMA [gp]');
GO

IF OBJECT_ID(N'gp.PayrollConfigurationProfile', N'U') IS NULL
BEGIN
    CREATE TABLE [gp].[PayrollConfigurationProfile] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_PayrollConfigProfile] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_PayrollConfigProfile_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [OrganizationId] bigint NOT NULL,
        [LegalEntityId] bigint NOT NULL,
        [CountryPackId] bigint NOT NULL,
        [CountryPackVersionId] bigint NOT NULL,
        [ConfigurationTemplateId] bigint NOT NULL,
        [ConfigurationTemplateVersionId] bigint NOT NULL,
        [CurrencyCode] nvarchar(3) NOT NULL,
        [EffectiveFrom] date NULL,
        [EffectiveTo] date NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_PayrollConfigProfile_Status] DEFAULT (N'Draft'),
        [VersionLabel] nvarchar(40) NOT NULL CONSTRAINT [DF_gp_PayrollConfigProfile_Ver] DEFAULT (N'v0.1'),
        [ReadinessPercentage] int NOT NULL CONSTRAINT [DF_gp_PayrollConfigProfile_ReadyPct] DEFAULT ((0)),
        [ReadinessMessage] nvarchar(500) NULL,
        [ConfiguredModuleCount] int NOT NULL CONSTRAINT [DF_gp_PayrollConfigProfile_CfgMods] DEFAULT ((0)),
        [PendingModuleCount] int NOT NULL CONSTRAINT [DF_gp_PayrollConfigProfile_PendMods] DEFAULT ((0)),
        [MandatoryModuleCount] int NOT NULL CONSTRAINT [DF_gp_PayrollConfigProfile_MandMods] DEFAULT ((0)),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_PayrollConfigProfile_Created] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [ValidatedDate] datetime2(3) NULL,
        [ValidatedBy] bigint NULL,
        [PublishedDate] datetime2(3) NULL,
        [PublishedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_PayrollConfigProfile_Deleted] DEFAULT ((0)),
        [IsActive] bit NOT NULL CONSTRAINT [DF_gp_PayrollConfigProfile_Active] DEFAULT ((1)),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [FK_gp_PayrollConfigProfile_Organization]
            FOREIGN KEY ([OrganizationId]) REFERENCES [gp].[Organization]([Id]),
        CONSTRAINT [FK_gp_PayrollConfigProfile_LegalEntity]
            FOREIGN KEY ([LegalEntityId]) REFERENCES [gp].[LegalEntity]([Id]),
        CONSTRAINT [FK_gp_PayrollConfigProfile_CountryPack]
            FOREIGN KEY ([CountryPackId]) REFERENCES [gp].[CountryPack]([Id]),
        CONSTRAINT [FK_gp_PayrollConfigProfile_CountryPackVersion]
            FOREIGN KEY ([CountryPackVersionId]) REFERENCES [gp].[CountryPackVersion]([Id]),
        CONSTRAINT [FK_gp_PayrollConfigProfile_Template]
            FOREIGN KEY ([ConfigurationTemplateId]) REFERENCES [gp].[ConfigurationTemplate]([Id]),
        CONSTRAINT [FK_gp_PayrollConfigProfile_TemplateVersion]
            FOREIGN KEY ([ConfigurationTemplateVersionId]) REFERENCES [gp].[ConfigurationTemplateVersion]([Id])
    );
    CREATE UNIQUE INDEX [UX_gp_PayrollConfigProfile_PublicId]
        ON [gp].[PayrollConfigurationProfile]([PublicId]);
    CREATE INDEX [IX_gp_PayrollConfigProfile_Company]
        ON [gp].[PayrollConfigurationProfile]([CompanyId], [Status]) WHERE [IsDeleted] = 0;
    CREATE INDEX [IX_gp_PayrollConfigProfile_Resolve]
        ON [gp].[PayrollConfigurationProfile](
            [CompanyId], [OrganizationId], [LegalEntityId],
            [CountryPackId], [ConfigurationTemplateId]
        ) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'gp.PayrollConfigurationProfileActivity', N'U') IS NULL
BEGIN
    CREATE TABLE [gp].[PayrollConfigurationProfileActivity] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_PayrollConfigProfileActivity] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_PayrollConfigProfileActivity_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [ProfileId] bigint NOT NULL,
        [Action] nvarchar(40) NOT NULL,
        [Summary] nvarchar(500) NOT NULL,
        [ActorUserId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_PayrollConfigProfileActivity_Created] DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [FK_gp_PayrollConfigProfileActivity_Profile]
            FOREIGN KEY ([ProfileId]) REFERENCES [gp].[PayrollConfigurationProfile]([Id])
    );
    CREATE UNIQUE INDEX [UX_gp_PayrollConfigProfileActivity_PublicId]
        ON [gp].[PayrollConfigurationProfileActivity]([PublicId]);
    CREATE INDEX [IX_gp_PayrollConfigProfileActivity_Profile]
        ON [gp].[PayrollConfigurationProfileActivity]([ProfileId], [CreatedDate] DESC);
END
GO
