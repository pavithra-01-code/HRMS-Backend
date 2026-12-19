/* Global Payroll Phase 3 — Country Pack versioning, configuration templates, assignments.
   Additive only under schema gp. Does NOT alter India V1 pay calculation tables. */

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'gp.CountryPack', N'Region') IS NULL
    ALTER TABLE [gp].[CountryPack] ADD [Region] nvarchar(40) NULL;
GO
IF COL_LENGTH(N'gp.CountryPack', N'DefaultPayrollFrequency') IS NULL
    ALTER TABLE [gp].[CountryPack] ADD [DefaultPayrollFrequency] nvarchar(30) NULL;
GO
IF COL_LENGTH(N'gp.CountryPack', N'DefaultTimeZoneId') IS NULL
    ALTER TABLE [gp].[CountryPack] ADD [DefaultTimeZoneId] nvarchar(64) NULL;
GO
IF COL_LENGTH(N'gp.CountryPack', N'DefaultFinancialYear') IS NULL
    ALTER TABLE [gp].[CountryPack] ADD [DefaultFinancialYear] nvarchar(40) NULL;
GO
IF COL_LENGTH(N'gp.CountryPack', N'DefaultWeekStart') IS NULL
    ALTER TABLE [gp].[CountryPack] ADD [DefaultWeekStart] nvarchar(20) NULL;
GO
IF COL_LENGTH(N'gp.CountryPack', N'CurrencyPrecision') IS NULL
    ALTER TABLE [gp].[CountryPack] ADD [CurrencyPrecision] int NULL;
GO
IF COL_LENGTH(N'gp.CountryPack', N'CurrentVersionId') IS NULL
    ALTER TABLE [gp].[CountryPack] ADD [CurrentVersionId] bigint NULL;
GO

IF OBJECT_ID(N'gp.CountryPackVersion', N'U') IS NULL
BEGIN
    CREATE TABLE [gp].[CountryPackVersion] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_CountryPackVersion] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_CountryPackVersion_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NULL,
        [CountryPackId] bigint NOT NULL,
        [VersionLabel] nvarchar(40) NOT NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_CountryPackVersion_Status] DEFAULT (N'Draft'),
        [EffectiveFrom] date NULL,
        [EffectiveTo] date NULL,
        [IsImmutable] bit NOT NULL CONSTRAINT [DF_gp_CountryPackVersion_Immutable] DEFAULT ((0)),
        [Notes] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_CountryPackVersion_Created] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ApprovedDate] datetime2(3) NULL,
        [ApprovedBy] bigint NULL,
        [PublishedDate] datetime2(3) NULL,
        [PublishedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_CountryPackVersion_Deleted] DEFAULT ((0)),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [FK_gp_CountryPackVersion_Pack]
            FOREIGN KEY ([CountryPackId]) REFERENCES [gp].[CountryPack]([Id])
    );
    CREATE UNIQUE INDEX [UX_gp_CountryPackVersion_PublicId] ON [gp].[CountryPackVersion]([PublicId]);
    CREATE UNIQUE INDEX [UX_gp_CountryPackVersion_Label]
        ON [gp].[CountryPackVersion]([CountryPackId], [VersionLabel]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'gp.CountryPackConfigurationSection', N'U') IS NULL
BEGIN
    CREATE TABLE [gp].[CountryPackConfigurationSection] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_CountryPackConfigSection] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_CountryPackConfigSection_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NULL,
        [CountryPackVersionId] bigint NOT NULL,
        [SectionKey] nvarchar(60) NOT NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_CountryPackConfigSection_Status] DEFAULT (N'NotConfigured'),
        [Summary] nvarchar(300) NULL,
        [IsMandatory] bit NOT NULL CONSTRAINT [DF_gp_CountryPackConfigSection_Mandatory] DEFAULT ((1)),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_CountryPackConfigSection_Created] DEFAULT (SYSUTCDATETIME()),
        [ModifiedDate] datetime2(3) NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_CountryPackConfigSection_Deleted] DEFAULT ((0)),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [FK_gp_CountryPackConfigSection_Version]
            FOREIGN KEY ([CountryPackVersionId]) REFERENCES [gp].[CountryPackVersion]([Id])
    );
    CREATE UNIQUE INDEX [UX_gp_CountryPackConfigSection_Key]
        ON [gp].[CountryPackConfigurationSection]([CountryPackVersionId], [SectionKey]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'gp.CountryPackAssignment', N'U') IS NULL
BEGIN
    CREATE TABLE [gp].[CountryPackAssignment] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_CountryPackAssignment] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_CountryPackAssignment_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [CountryPackVersionId] bigint NOT NULL,
        [LegalEntityId] bigint NOT NULL,
        [PreviousCountryPackVersionId] bigint NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_CountryPackAssignment_Status] DEFAULT (N'Active'),
        [AssignedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_CountryPackAssignment_Assigned] DEFAULT (SYSUTCDATETIME()),
        [AssignedBy] bigint NULL,
        [Notes] nvarchar(500) NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_CountryPackAssignment_Deleted] DEFAULT ((0)),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [FK_gp_CountryPackAssignment_Version]
            FOREIGN KEY ([CountryPackVersionId]) REFERENCES [gp].[CountryPackVersion]([Id]),
        CONSTRAINT [FK_gp_CountryPackAssignment_LegalEntity]
            FOREIGN KEY ([LegalEntityId]) REFERENCES [gp].[LegalEntity]([Id])
    );
    CREATE UNIQUE INDEX [UX_gp_CountryPackAssignment_PublicId] ON [gp].[CountryPackAssignment]([PublicId]);
    CREATE INDEX [IX_gp_CountryPackAssignment_Entity]
        ON [gp].[CountryPackAssignment]([LegalEntityId], [Status]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'gp.CountryPackActivity', N'U') IS NULL
BEGIN
    CREATE TABLE [gp].[CountryPackActivity] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_CountryPackActivity] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_CountryPackActivity_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NULL,
        [CountryPackId] bigint NOT NULL,
        [CountryPackVersionId] bigint NULL,
        [Action] nvarchar(40) NOT NULL,
        [Summary] nvarchar(500) NOT NULL,
        [ActorUserId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_CountryPackActivity_Created] DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [FK_gp_CountryPackActivity_Pack]
            FOREIGN KEY ([CountryPackId]) REFERENCES [gp].[CountryPack]([Id])
    );
    CREATE INDEX [IX_gp_CountryPackActivity_Pack]
        ON [gp].[CountryPackActivity]([CountryPackId], [CreatedDate] DESC);
END
GO
