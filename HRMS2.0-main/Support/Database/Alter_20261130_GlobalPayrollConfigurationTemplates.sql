/* Global Payroll Phase 4 — Configuration Templates.
   Additive only under schema gp. Does NOT alter India V1 pay calculation tables. */

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF OBJECT_ID(N'gp.ConfigurationTemplate', N'U') IS NULL
BEGIN
    CREATE TABLE [gp].[ConfigurationTemplate] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_ConfigTemplate] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_ConfigTemplate_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Code] nvarchar(50) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [Description] nvarchar(500) NULL,
        [OrganizationId] bigint NOT NULL,
        [LegalEntityId] bigint NULL,
        [CountryCode] nvarchar(2) NOT NULL,
        [CountryPackId] bigint NOT NULL,
        [CurrentVersionId] bigint NULL,
        [VersionLabel] nvarchar(40) NOT NULL CONSTRAINT [DF_gp_ConfigTemplate_Version] DEFAULT (N'v0.1'),
        [CurrencyCode] varchar(3) NOT NULL,
        [DefaultPayrollFrequency] nvarchar(30) NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_ConfigTemplate_Status] DEFAULT (N'Draft'),
        [AssignedEmployeeCount] int NOT NULL CONSTRAINT [DF_gp_ConfigTemplate_AssignedEmp] DEFAULT ((0)),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_ConfigTemplate_Created] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_ConfigTemplate_Deleted] DEFAULT ((0)),
        [IsActive] bit NOT NULL CONSTRAINT [DF_gp_ConfigTemplate_Active] DEFAULT ((1)),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [FK_gp_ConfigTemplate_Org] FOREIGN KEY ([OrganizationId]) REFERENCES [gp].[Organization]([Id]),
        CONSTRAINT [FK_gp_ConfigTemplate_LE] FOREIGN KEY ([LegalEntityId]) REFERENCES [gp].[LegalEntity]([Id]),
        CONSTRAINT [FK_gp_ConfigTemplate_Pack] FOREIGN KEY ([CountryPackId]) REFERENCES [gp].[CountryPack]([Id])
    );
    CREATE UNIQUE INDEX [UX_gp_ConfigTemplate_PublicId] ON [gp].[ConfigurationTemplate]([PublicId]);
    CREATE UNIQUE INDEX [UX_gp_ConfigTemplate_Code]
        ON [gp].[ConfigurationTemplate]([CompanyId], [Code]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'gp.ConfigurationTemplateVersion', N'U') IS NULL
BEGIN
    CREATE TABLE [gp].[ConfigurationTemplateVersion] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_ConfigTemplateVersion] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_ConfigTemplateVersion_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [TemplateId] bigint NOT NULL,
        [CountryPackVersionId] bigint NOT NULL,
        [VersionLabel] nvarchar(40) NOT NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_ConfigTemplateVersion_Status] DEFAULT (N'Draft'),
        [EffectiveFrom] date NULL,
        [EffectiveTo] date NULL,
        [IsImmutable] bit NOT NULL CONSTRAINT [DF_gp_ConfigTemplateVersion_Immutable] DEFAULT ((0)),
        [Notes] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_ConfigTemplateVersion_Created] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ValidatedDate] datetime2(3) NULL,
        [ValidatedBy] bigint NULL,
        [ApprovedDate] datetime2(3) NULL,
        [ApprovedBy] bigint NULL,
        [PublishedDate] datetime2(3) NULL,
        [PublishedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_ConfigTemplateVersion_Deleted] DEFAULT ((0)),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [FK_gp_ConfigTemplateVersion_Template]
            FOREIGN KEY ([TemplateId]) REFERENCES [gp].[ConfigurationTemplate]([Id]),
        CONSTRAINT [FK_gp_ConfigTemplateVersion_PackVersion]
            FOREIGN KEY ([CountryPackVersionId]) REFERENCES [gp].[CountryPackVersion]([Id])
    );
    CREATE UNIQUE INDEX [UX_gp_ConfigTemplateVersion_PublicId] ON [gp].[ConfigurationTemplateVersion]([PublicId]);
    CREATE UNIQUE INDEX [UX_gp_ConfigTemplateVersion_Label]
        ON [gp].[ConfigurationTemplateVersion]([TemplateId], [VersionLabel]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'gp.TemplateConfigurationSection', N'U') IS NULL
BEGIN
    CREATE TABLE [gp].[TemplateConfigurationSection] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_TemplateConfigSection] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_TemplateConfigSection_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [TemplateVersionId] bigint NOT NULL,
        [SectionKey] nvarchar(60) NOT NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_TemplateConfigSection_Status] DEFAULT (N'NotConfigured'),
        [Summary] nvarchar(300) NULL,
        [IsMandatory] bit NOT NULL CONSTRAINT [DF_gp_TemplateConfigSection_Mandatory] DEFAULT ((1)),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_TemplateConfigSection_Created] DEFAULT (SYSUTCDATETIME()),
        [ModifiedDate] datetime2(3) NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_TemplateConfigSection_Deleted] DEFAULT ((0)),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [FK_gp_TemplateConfigSection_Version]
            FOREIGN KEY ([TemplateVersionId]) REFERENCES [gp].[ConfigurationTemplateVersion]([Id])
    );
    CREATE UNIQUE INDEX [UX_gp_TemplateConfigSection_Key]
        ON [gp].[TemplateConfigurationSection]([TemplateVersionId], [SectionKey]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'gp.TemplateComponent', N'U') IS NULL
BEGIN
    CREATE TABLE [gp].[TemplateComponent] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_TemplateComponent] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_TemplateComponent_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [TemplateVersionId] bigint NOT NULL,
        [ComponentCode] nvarchar(50) NOT NULL,
        [ComponentName] nvarchar(150) NOT NULL,
        [Category] nvarchar(40) NOT NULL,
        [CalculationType] nvarchar(40) NULL,
        [CalculationBase] nvarchar(80) NULL,
        [FormulaReference] nvarchar(80) NULL,
        [Taxability] nvarchar(40) NULL,
        [Pensionability] nvarchar(40) NULL,
        [IsProrated] bit NOT NULL CONSTRAINT [DF_gp_TemplateComponent_Prorated] DEFAULT ((0)),
        [SortOrder] int NOT NULL CONSTRAINT [DF_gp_TemplateComponent_Sort] DEFAULT ((0)),
        [EffectiveFrom] date NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_TemplateComponent_Status] DEFAULT (N'Active'),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_TemplateComponent_Deleted] DEFAULT ((0)),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [FK_gp_TemplateComponent_Version]
            FOREIGN KEY ([TemplateVersionId]) REFERENCES [gp].[ConfigurationTemplateVersion]([Id])
    );
    CREATE INDEX [IX_gp_TemplateComponent_Version]
        ON [gp].[TemplateComponent]([TemplateVersionId], [SortOrder]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'gp.TemplateFormulaMapping', N'U') IS NULL
BEGIN
    CREATE TABLE [gp].[TemplateFormulaMapping] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_TemplateFormula] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_TemplateFormula_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [TemplateVersionId] bigint NOT NULL,
        [FormulaName] nvarchar(80) NOT NULL,
        [FormulaVersion] nvarchar(40) NOT NULL CONSTRAINT [DF_gp_TemplateFormula_Ver] DEFAULT (N'v1.0'),
        [FormulaType] nvarchar(40) NOT NULL CONSTRAINT [DF_gp_TemplateFormula_Type] DEFAULT (N'Fixed'),
        [MappedComponentCode] nvarchar(50) NULL,
        [Summary] nvarchar(200) NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_TemplateFormula_Status] DEFAULT (N'Active'),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_TemplateFormula_Deleted] DEFAULT ((0)),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [FK_gp_TemplateFormula_Version]
            FOREIGN KEY ([TemplateVersionId]) REFERENCES [gp].[ConfigurationTemplateVersion]([Id])
    );
END
GO

IF OBJECT_ID(N'gp.TemplateSalaryStructure', N'U') IS NULL
BEGIN
    CREATE TABLE [gp].[TemplateSalaryStructure] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_TemplateStructure] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_TemplateStructure_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [TemplateVersionId] bigint NOT NULL,
        [StructureCode] nvarchar(50) NOT NULL,
        [StructureName] nvarchar(150) NOT NULL,
        [EmployeeCategory] nvarchar(80) NULL,
        [SalaryBasis] nvarchar(40) NULL,
        [ComponentSummary] nvarchar(500) NULL,
        [EffectiveFrom] date NULL,
        [EffectiveTo] date NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_TemplateStructure_Status] DEFAULT (N'Active'),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_TemplateStructure_Deleted] DEFAULT ((0)),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [FK_gp_TemplateStructure_Version]
            FOREIGN KEY ([TemplateVersionId]) REFERENCES [gp].[ConfigurationTemplateVersion]([Id])
    );
END
GO

IF OBJECT_ID(N'gp.TemplatePolicyMapping', N'U') IS NULL
BEGIN
    CREATE TABLE [gp].[TemplatePolicyMapping] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_TemplatePolicy] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_TemplatePolicy_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [TemplateVersionId] bigint NOT NULL,
        [PolicyKey] nvarchar(60) NOT NULL,
        [PolicyName] nvarchar(150) NOT NULL,
        [PolicyValue] nvarchar(300) NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_TemplatePolicy_Status] DEFAULT (N'Active'),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_TemplatePolicy_Deleted] DEFAULT ((0)),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [FK_gp_TemplatePolicy_Version]
            FOREIGN KEY ([TemplateVersionId]) REFERENCES [gp].[ConfigurationTemplateVersion]([Id])
    );
END
GO

IF OBJECT_ID(N'gp.TemplateEligibilityRule', N'U') IS NULL
BEGIN
    CREATE TABLE [gp].[TemplateEligibilityRule] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_TemplateEligibility] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_TemplateEligibility_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [TemplateVersionId] bigint NOT NULL,
        [RuleKey] nvarchar(60) NOT NULL,
        [RuleType] nvarchar(40) NOT NULL,
        [RuleValue] nvarchar(200) NULL,
        [Summary] nvarchar(300) NULL,
        [EffectiveFrom] date NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_TemplateEligibility_Status] DEFAULT (N'Active'),
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_TemplateEligibility_Deleted] DEFAULT ((0)),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [FK_gp_TemplateEligibility_Version]
            FOREIGN KEY ([TemplateVersionId]) REFERENCES [gp].[ConfigurationTemplateVersion]([Id])
    );
END
GO

IF OBJECT_ID(N'gp.TemplateLegalEntityAssignment', N'U') IS NULL
BEGIN
    CREATE TABLE [gp].[TemplateLegalEntityAssignment] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_TemplateLEAssignment] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_TemplateLEAssignment_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [TemplateVersionId] bigint NOT NULL,
        [LegalEntityId] bigint NOT NULL,
        [PreviousTemplateVersionId] bigint NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_TemplateLEAssignment_Status] DEFAULT (N'Active'),
        [AssignedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_TemplateLEAssignment_Assigned] DEFAULT (SYSUTCDATETIME()),
        [AssignedBy] bigint NULL,
        [Notes] nvarchar(500) NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_TemplateLEAssignment_Deleted] DEFAULT ((0)),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [FK_gp_TemplateLEAssignment_Version]
            FOREIGN KEY ([TemplateVersionId]) REFERENCES [gp].[ConfigurationTemplateVersion]([Id]),
        CONSTRAINT [FK_gp_TemplateLEAssignment_LE]
            FOREIGN KEY ([LegalEntityId]) REFERENCES [gp].[LegalEntity]([Id])
    );
    CREATE UNIQUE INDEX [UX_gp_TemplateLEAssignment_PublicId] ON [gp].[TemplateLegalEntityAssignment]([PublicId]);
    CREATE INDEX [IX_gp_TemplateLEAssignment_Entity]
        ON [gp].[TemplateLegalEntityAssignment]([LegalEntityId], [Status]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'gp.TemplateActivity', N'U') IS NULL
BEGIN
    CREATE TABLE [gp].[TemplateActivity] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_TemplateActivity] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_TemplateActivity_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [TemplateId] bigint NOT NULL,
        [TemplateVersionId] bigint NULL,
        [Action] nvarchar(40) NOT NULL,
        [Summary] nvarchar(500) NOT NULL,
        [ActorUserId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_TemplateActivity_Created] DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [FK_gp_TemplateActivity_Template]
            FOREIGN KEY ([TemplateId]) REFERENCES [gp].[ConfigurationTemplate]([Id])
    );
    CREATE INDEX [IX_gp_TemplateActivity_Template]
        ON [gp].[TemplateActivity]([TemplateId], [CreatedDate] DESC);
END
GO
