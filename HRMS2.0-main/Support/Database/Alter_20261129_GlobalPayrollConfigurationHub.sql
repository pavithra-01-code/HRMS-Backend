/* Global Payroll Configuration Hub — additive `gp` schema.
   Independent of India V1 payroll (`pay` run/calc tables) and Global Tax (`tax`).
   Does NOT alter SalaryCalculationEngine paths or pay.PayrollRun / PayrollLine.
   Manual UAT apply; also auto-patched by GlobalPayrollSchemaPatchHostedService for local/dev. */

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = N'gp')
    EXEC(N'CREATE SCHEMA [gp]');
GO

IF OBJECT_ID(N'gp.Organization', N'U') IS NULL
BEGIN
    CREATE TABLE [gp].[Organization] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_Organization] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_Organization_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Code] nvarchar(50) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [Description] nvarchar(500) NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_Organization_Status] DEFAULT (N'Active'),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_Organization_Created] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_Organization_Deleted] DEFAULT ((0)),
        [IsActive] bit NOT NULL CONSTRAINT [DF_gp_Organization_Active] DEFAULT ((1)),
        [VersionNo] rowversion NOT NULL
    );
    CREATE UNIQUE INDEX [UX_gp_Organization_PublicId] ON [gp].[Organization]([PublicId]);
    CREATE UNIQUE INDEX [UX_gp_Organization_Code]
        ON [gp].[Organization]([CompanyId], [Code]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'gp.CountryPack', N'U') IS NULL
BEGIN
    CREATE TABLE [gp].[CountryPack] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_CountryPack] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_CountryPack_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NULL, -- NULL = platform library
        [Code] nvarchar(50) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [CountryCode] nvarchar(2) NOT NULL,
        [VersionLabel] nvarchar(40) NOT NULL,
        [CurrencyCode] nvarchar(3) NOT NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_CountryPack_Status] DEFAULT (N'Published'),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_CountryPack_Created] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_CountryPack_Deleted] DEFAULT ((0)),
        [IsActive] bit NOT NULL CONSTRAINT [DF_gp_CountryPack_Active] DEFAULT ((1)),
        [VersionNo] rowversion NOT NULL
    );
    CREATE UNIQUE INDEX [UX_gp_CountryPack_PublicId] ON [gp].[CountryPack]([PublicId]);
    CREATE UNIQUE INDEX [UX_gp_CountryPack_Code]
        ON [gp].[CountryPack]([CompanyId], [Code], [VersionLabel]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'gp.LegalEntity', N'U') IS NULL
BEGIN
    CREATE TABLE [gp].[LegalEntity] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_LegalEntity] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_LegalEntity_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [OrganizationId] bigint NOT NULL,
        [Code] nvarchar(50) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [CountryCode] nvarchar(2) NOT NULL,
        [StateProvince] nvarchar(100) NULL,
        [RegistrationNumber] nvarchar(100) NULL,
        [CurrencyCode] nvarchar(3) NOT NULL,
        [TimeZoneId] nvarchar(64) NULL,
        [FinancialYear] nvarchar(40) NULL,
        [PayrollFrequency] nvarchar(30) NULL,
        [Address] nvarchar(500) NULL,
        [CountryPackId] bigint NULL,
        [ConfigurationStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_LegalEntity_ConfigStatus] DEFAULT (N'NotConfigured'),
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_LegalEntity_Status] DEFAULT (N'Active'),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_LegalEntity_Created] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_LegalEntity_Deleted] DEFAULT ((0)),
        [IsActive] bit NOT NULL CONSTRAINT [DF_gp_LegalEntity_Active] DEFAULT ((1)),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [FK_gp_LegalEntity_Organization]
            FOREIGN KEY ([OrganizationId]) REFERENCES [gp].[Organization]([Id]),
        CONSTRAINT [FK_gp_LegalEntity_CountryPack]
            FOREIGN KEY ([CountryPackId]) REFERENCES [gp].[CountryPack]([Id])
    );
    CREATE UNIQUE INDEX [UX_gp_LegalEntity_PublicId] ON [gp].[LegalEntity]([PublicId]);
    CREATE UNIQUE INDEX [UX_gp_LegalEntity_Code]
        ON [gp].[LegalEntity]([CompanyId], [Code]) WHERE [IsDeleted] = 0;
    CREATE INDEX [IX_gp_LegalEntity_Org]
        ON [gp].[LegalEntity]([CompanyId], [OrganizationId], [IsDeleted]);
END
GO

IF OBJECT_ID(N'gp.EntityConfigurationSection', N'U') IS NULL
BEGIN
    CREATE TABLE [gp].[EntityConfigurationSection] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_EntityConfigurationSection] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_EntityConfigSection_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [LegalEntityId] bigint NOT NULL,
        [SectionKey] nvarchar(60) NOT NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_EntityConfigSection_Status] DEFAULT (N'NotConfigured'),
        [Summary] nvarchar(300) NULL,
        [IsMandatory] bit NOT NULL CONSTRAINT [DF_gp_EntityConfigSection_Mandatory] DEFAULT ((1)),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_EntityConfigSection_Created] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_EntityConfigSection_Deleted] DEFAULT ((0)),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [FK_gp_EntityConfigSection_LegalEntity]
            FOREIGN KEY ([LegalEntityId]) REFERENCES [gp].[LegalEntity]([Id])
    );
    CREATE UNIQUE INDEX [UX_gp_EntityConfigSection_PublicId]
        ON [gp].[EntityConfigurationSection]([PublicId]);
    CREATE UNIQUE INDEX [UX_gp_EntityConfigSection_Key]
        ON [gp].[EntityConfigurationSection]([LegalEntityId], [SectionKey]) WHERE [IsDeleted] = 0;
END
GO

/* Platform country pack library (CompanyId NULL). */
IF NOT EXISTS (SELECT 1 FROM [gp].[CountryPack] WHERE [Code] = N'IND_CORE' AND [IsDeleted] = 0 AND [CompanyId] IS NULL)
BEGIN
    INSERT INTO [gp].[CountryPack]
        ([PublicId], [CompanyId], [Code], [Name], [CountryCode], [VersionLabel], [CurrencyCode], [Status], [CreatedDate], [IsDeleted], [IsActive])
    VALUES
        (NEWID(), NULL, N'IND_CORE', N'India Core Payroll Pack', N'IN', N'2026.1', N'INR', N'Published', SYSUTCDATETIME(), 0, 1),
        (NEWID(), NULL, N'USA_FIT', N'United States FIT Pack', N'US', N'2026.1', N'USD', N'Published', SYSUTCDATETIME(), 0, 1),
        (NEWID(), NULL, N'UAE_STAT', N'UAE Statutory Pack', N'AE', N'2026.1', N'AED', N'Published', SYSUTCDATETIME(), 0, 1),
        (NEWID(), NULL, N'UK_PAYE', N'United Kingdom PAYE Pack', N'GB', N'2026.1', N'GBP', N'Published', SYSUTCDATETIME(), 0, 1);
END
GO
