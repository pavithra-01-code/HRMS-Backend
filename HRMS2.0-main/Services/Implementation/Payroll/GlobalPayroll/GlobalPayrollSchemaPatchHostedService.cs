#nullable enable
using Hrms.DBContext;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

/// <summary>
/// Ensures additive `gp` schema objects exist for local/dev databases.
/// Does not modify India V1 `pay` calculation tables.
/// </summary>
public sealed class GlobalPayrollSchemaPatchHostedService(
    IServiceScopeFactory scopes,
    ILogger<GlobalPayrollSchemaPatchHostedService> logger) : IHostedService
{
    const string Patch = """
        IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = N'gp')
            EXEC(N'CREATE SCHEMA [gp]');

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

        IF OBJECT_ID(N'gp.CountryPack', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[CountryPack] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_CountryPack] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_CountryPack_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NULL,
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
        END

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
                    FOREIGN KEY ([OrganizationId]) REFERENCES [gp].[Organization]([Id])
            );
            CREATE UNIQUE INDEX [UX_gp_LegalEntity_PublicId] ON [gp].[LegalEntity]([PublicId]);
            CREATE UNIQUE INDEX [UX_gp_LegalEntity_Code]
                ON [gp].[LegalEntity]([CompanyId], [Code]) WHERE [IsDeleted] = 0;
        END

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

        IF COL_LENGTH(N'gp.Organization', N'OrganizationType') IS NULL
            ALTER TABLE [gp].[Organization] ADD [OrganizationType] nvarchar(40) NULL;
        IF COL_LENGTH(N'gp.Organization', N'ParentOrganizationId') IS NULL
            ALTER TABLE [gp].[Organization] ADD [ParentOrganizationId] bigint NULL;
        IF COL_LENGTH(N'gp.Organization', N'PrimaryContact') IS NULL
            ALTER TABLE [gp].[Organization] ADD [PrimaryContact] nvarchar(150) NULL;
        IF COL_LENGTH(N'gp.Organization', N'ContactEmail') IS NULL
            ALTER TABLE [gp].[Organization] ADD [ContactEmail] nvarchar(200) NULL;
        IF COL_LENGTH(N'gp.Organization', N'ContactPhone') IS NULL
            ALTER TABLE [gp].[Organization] ADD [ContactPhone] nvarchar(40) NULL;
        IF COL_LENGTH(N'gp.Organization', N'Address') IS NULL
            ALTER TABLE [gp].[Organization] ADD [Address] nvarchar(500) NULL;
        IF COL_LENGTH(N'gp.Organization', N'DefaultCurrencyCode') IS NULL
            ALTER TABLE [gp].[Organization] ADD [DefaultCurrencyCode] nvarchar(3) NULL;
        IF COL_LENGTH(N'gp.Organization', N'DefaultTimeZoneId') IS NULL
            ALTER TABLE [gp].[Organization] ADD [DefaultTimeZoneId] nvarchar(64) NULL;

        IF OBJECT_ID(N'gp.OrganizationActivity', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[OrganizationActivity] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_OrganizationActivity] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_OrganizationActivity_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [OrganizationId] bigint NOT NULL,
                [Action] nvarchar(40) NOT NULL,
                [Summary] nvarchar(500) NOT NULL,
                [ActorUserId] bigint NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_OrganizationActivity_Created] DEFAULT (SYSUTCDATETIME()),
                CONSTRAINT [FK_gp_OrganizationActivity_Organization]
                    FOREIGN KEY ([OrganizationId]) REFERENCES [gp].[Organization]([Id])
            );
            CREATE UNIQUE INDEX [UX_gp_OrganizationActivity_PublicId]
                ON [gp].[OrganizationActivity]([PublicId]);
            CREATE INDEX [IX_gp_OrganizationActivity_Org]
                ON [gp].[OrganizationActivity]([OrganizationId], [CreatedDate] DESC);
        END

        IF COL_LENGTH(N'gp.CountryPack', N'Region') IS NULL
            ALTER TABLE [gp].[CountryPack] ADD [Region] nvarchar(40) NULL;
        IF COL_LENGTH(N'gp.CountryPack', N'DefaultPayrollFrequency') IS NULL
            ALTER TABLE [gp].[CountryPack] ADD [DefaultPayrollFrequency] nvarchar(30) NULL;
        IF COL_LENGTH(N'gp.CountryPack', N'DefaultTimeZoneId') IS NULL
            ALTER TABLE [gp].[CountryPack] ADD [DefaultTimeZoneId] nvarchar(64) NULL;
        IF COL_LENGTH(N'gp.CountryPack', N'DefaultFinancialYear') IS NULL
            ALTER TABLE [gp].[CountryPack] ADD [DefaultFinancialYear] nvarchar(40) NULL;
        IF COL_LENGTH(N'gp.CountryPack', N'DefaultWeekStart') IS NULL
            ALTER TABLE [gp].[CountryPack] ADD [DefaultWeekStart] nvarchar(20) NULL;
        IF COL_LENGTH(N'gp.CountryPack', N'CurrencyPrecision') IS NULL
            ALTER TABLE [gp].[CountryPack] ADD [CurrencyPrecision] int NULL;
        IF COL_LENGTH(N'gp.CountryPack', N'CurrentVersionId') IS NULL
            ALTER TABLE [gp].[CountryPack] ADD [CurrentVersionId] bigint NULL;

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
            CREATE UNIQUE INDEX [UX_gp_CountryPackVersion_PublicId]
                ON [gp].[CountryPackVersion]([PublicId]);
            CREATE UNIQUE INDEX [UX_gp_CountryPackVersion_Label]
                ON [gp].[CountryPackVersion]([CountryPackId], [VersionLabel]) WHERE [IsDeleted] = 0;
        END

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
            CREATE UNIQUE INDEX [UX_gp_CountryPackAssignment_PublicId]
                ON [gp].[CountryPackAssignment]([PublicId]);
            CREATE INDEX [IX_gp_CountryPackAssignment_Entity]
                ON [gp].[CountryPackAssignment]([LegalEntityId], [Status]) WHERE [IsDeleted] = 0;
        END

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
        END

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

        IF OBJECT_ID(N'gp.PayrollComponent', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[PayrollComponent] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_PayrollComponent] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_PayrollComponent_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [Code] nvarchar(50) NOT NULL,
                [Name] nvarchar(200) NOT NULL,
                [Description] nvarchar(500) NULL,
                [Category] nvarchar(40) NOT NULL CONSTRAINT [DF_gp_PayrollComponent_Category] DEFAULT (N'Earnings'),
                [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_PayrollComponent_Status] DEFAULT (N'Draft'),
                [CurrentVersionId] bigint NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_PayrollComponent_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_PayrollComponent_Deleted] DEFAULT ((0)),
                [VersionNo] rowversion NOT NULL
            );
            CREATE UNIQUE INDEX [UX_gp_PayrollComponent_PublicId] ON [gp].[PayrollComponent]([PublicId]);
            CREATE UNIQUE INDEX [UX_gp_PayrollComponent_Code]
                ON [gp].[PayrollComponent]([CompanyId], [Code]) WHERE [IsDeleted] = 0;
            CREATE INDEX [IX_gp_PayrollComponent_Company]
                ON [gp].[PayrollComponent]([CompanyId], [Status], [Category]) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'gp.PayrollComponentVersion', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[PayrollComponentVersion] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_PayrollComponentVersion] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_PayrollComponentVersion_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [ComponentId] bigint NOT NULL,
                [VersionLabel] nvarchar(40) NOT NULL,
                [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_PayrollComponentVersion_Status] DEFAULT (N'Draft'),
                [IsImmutable] bit NOT NULL CONSTRAINT [DF_gp_PayrollComponentVersion_Immutable] DEFAULT ((0)),
                [CalculationType] nvarchar(40) NULL,
                [FormulaReference] nvarchar(80) NULL,
                [CalculationBase] nvarchar(80) NULL,
                [Taxability] nvarchar(40) NULL,
                [Pensionability] nvarchar(40) NULL,
                [SocialInsuranceClassification] nvarchar(80) NULL,
                [EmployerContributionClassification] nvarchar(80) NULL,
                [ProrationRule] nvarchar(40) NULL,
                [RoundingRule] nvarchar(40) NULL,
                [EffectiveFrom] date NULL,
                [EffectiveTo] date NULL,
                [CountryApplicabilityJson] nvarchar(max) NULL,
                [EligibilityJson] nvarchar(max) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_PayrollComponentVersion_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_PayrollComponentVersion_Deleted] DEFAULT ((0)),
                [VersionNo] rowversion NOT NULL,
                CONSTRAINT [FK_gp_PayrollComponentVersion_Component]
                    FOREIGN KEY ([ComponentId]) REFERENCES [gp].[PayrollComponent]([Id])
            );
            CREATE UNIQUE INDEX [UX_gp_PayrollComponentVersion_PublicId]
                ON [gp].[PayrollComponentVersion]([PublicId]);
            CREATE UNIQUE INDEX [UX_gp_PayrollComponentVersion_Label]
                ON [gp].[PayrollComponentVersion]([ComponentId], [VersionLabel]) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'gp.PayrollComponentVersion', N'U') IS NOT NULL
           AND COL_LENGTH(N'gp.PayrollComponentVersion', N'CurrencyCode') IS NULL
        BEGIN
            ALTER TABLE [gp].[PayrollComponentVersion] ADD [CurrencyCode] nvarchar(10) NULL;
        END

        IF EXISTS (
            SELECT 1 FROM sys.indexes
            WHERE name = N'UX_gp_PayrollComponent_Code'
              AND object_id = OBJECT_ID(N'gp.PayrollComponent')
        )
        BEGIN
            DROP INDEX [UX_gp_PayrollComponent_Code] ON [gp].[PayrollComponent];
        END

        IF OBJECT_ID(N'gp.PayrollComponent', N'U') IS NOT NULL
           AND NOT EXISTS (
            SELECT 1 FROM sys.indexes
            WHERE name = N'IX_gp_PayrollComponent_Code'
              AND object_id = OBJECT_ID(N'gp.PayrollComponent')
        )
        BEGIN
            CREATE INDEX [IX_gp_PayrollComponent_Code]
                ON [gp].[PayrollComponent]([CompanyId], [Code]) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'gp.PayrollComponentActivity', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[PayrollComponentActivity] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_PayrollComponentActivity] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_PayrollComponentActivity_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [ComponentId] bigint NOT NULL,
                [ComponentVersionId] bigint NULL,
                [Action] nvarchar(40) NOT NULL,
                [Summary] nvarchar(500) NOT NULL,
                [ActorUserId] bigint NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_PayrollComponentActivity_Created] DEFAULT (SYSUTCDATETIME()),
                CONSTRAINT [FK_gp_PayrollComponentActivity_Component]
                    FOREIGN KEY ([ComponentId]) REFERENCES [gp].[PayrollComponent]([Id])
            );
            CREATE INDEX [IX_gp_PayrollComponentActivity_Component]
                ON [gp].[PayrollComponentActivity]([ComponentId], [CreatedDate] DESC);
        END

        IF OBJECT_ID(N'gp.PayrollFormula', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[PayrollFormula] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_PayrollFormula] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_PayrollFormula_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [Code] nvarchar(50) NOT NULL,
                [Name] nvarchar(200) NOT NULL,
                [FormulaType] nvarchar(40) NOT NULL CONSTRAINT [DF_gp_PayrollFormula_Type] DEFAULT (N'Arithmetic'),
                [MappedComponentCode] nvarchar(50) NULL,
                [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_PayrollFormula_Status] DEFAULT (N'Draft'),
                [CurrentVersionId] bigint NULL,
                [CountryCode] nvarchar(2) NOT NULL,
                [CurrencyCode] nvarchar(3) NOT NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_PayrollFormula_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_PayrollFormula_Deleted] DEFAULT ((0)),
                [IsActive] bit NOT NULL CONSTRAINT [DF_gp_PayrollFormula_Active] DEFAULT ((1)),
                [VersionNo] rowversion NOT NULL
            );
            CREATE UNIQUE INDEX [UX_gp_PayrollFormula_PublicId] ON [gp].[PayrollFormula]([PublicId]);
            CREATE UNIQUE INDEX [UX_gp_PayrollFormula_Code]
                ON [gp].[PayrollFormula]([CompanyId], [Code]) WHERE [IsDeleted] = 0;
            CREATE INDEX [IX_gp_PayrollFormula_Company]
                ON [gp].[PayrollFormula]([CompanyId], [CountryCode], [Status]) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'gp.PayrollFormulaVersion', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[PayrollFormulaVersion] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_PayrollFormulaVersion] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_PayrollFormulaVersion_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [FormulaId] bigint NOT NULL,
                [VersionLabel] nvarchar(40) NOT NULL CONSTRAINT [DF_gp_PayrollFormulaVersion_Label] DEFAULT (N'v0.1'),
                [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_PayrollFormulaVersion_Status] DEFAULT (N'Draft'),
                [IsImmutable] bit NOT NULL CONSTRAINT [DF_gp_PayrollFormulaVersion_Imm] DEFAULT ((0)),
                [AstJson] nvarchar(max) NOT NULL CONSTRAINT [DF_gp_PayrollFormulaVersion_Ast] DEFAULT (N'{{}}'),
                [ExpressionPreview] nvarchar(1000) NULL,
                [ReturnType] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_PayrollFormulaVersion_Ret] DEFAULT (N'Decimal'),
                [Precision] int NOT NULL CONSTRAINT [DF_gp_PayrollFormulaVersion_Prec] DEFAULT ((2)),
                [Rounding] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_PayrollFormulaVersion_Rnd] DEFAULT (N'HalfUp'),
                [EffectiveFrom] date NULL,
                [EffectiveTo] date NULL,
                [Notes] nvarchar(1000) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_PayrollFormulaVersion_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [PublishedDate] datetime2(3) NULL,
                [PublishedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_PayrollFormulaVersion_Deleted] DEFAULT ((0)),
                [VersionNo] rowversion NOT NULL,
                CONSTRAINT [FK_gp_PayrollFormulaVersion_Formula]
                    FOREIGN KEY ([FormulaId]) REFERENCES [gp].[PayrollFormula]([Id])
            );
            CREATE UNIQUE INDEX [UX_gp_PayrollFormulaVersion_PublicId]
                ON [gp].[PayrollFormulaVersion]([PublicId]);
            CREATE INDEX [IX_gp_PayrollFormulaVersion_Formula]
                ON [gp].[PayrollFormulaVersion]([FormulaId], [CreatedDate] DESC) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'gp.PayrollFormulaTestCase', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[PayrollFormulaTestCase] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_PayrollFormulaTestCase] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_PayrollFormulaTestCase_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [FormulaVersionId] bigint NOT NULL,
                [Name] nvarchar(200) NOT NULL CONSTRAINT [DF_gp_PayrollFormulaTestCase_Name] DEFAULT (N'Default'),
                [InputsJson] nvarchar(max) NOT NULL CONSTRAINT [DF_gp_PayrollFormulaTestCase_In] DEFAULT (N'{{}}'),
                [ExpectedResult] decimal(18,6) NOT NULL CONSTRAINT [DF_gp_PayrollFormulaTestCase_Exp] DEFAULT ((0)),
                [LastActualResult] decimal(18,6) NULL,
                [LastPassed] bit NULL,
                [LastRunDate] datetime2(3) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_PayrollFormulaTestCase_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_PayrollFormulaTestCase_Deleted] DEFAULT ((0)),
                [VersionNo] rowversion NOT NULL,
                CONSTRAINT [FK_gp_PayrollFormulaTestCase_Version]
                    FOREIGN KEY ([FormulaVersionId]) REFERENCES [gp].[PayrollFormulaVersion]([Id])
            );
            CREATE UNIQUE INDEX [UX_gp_PayrollFormulaTestCase_PublicId]
                ON [gp].[PayrollFormulaTestCase]([PublicId]);
            CREATE INDEX [IX_gp_PayrollFormulaTestCase_Version]
                ON [gp].[PayrollFormulaTestCase]([FormulaVersionId]) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'gp.PayrollFormulaDependency', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[PayrollFormulaDependency] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_PayrollFormulaDependency] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_PayrollFormulaDependency_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [FromFormulaVersionId] bigint NOT NULL,
                [DependsOnFormulaCode] nvarchar(50) NULL,
                [DependsOnComponentCode] nvarchar(50) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_PayrollFormulaDependency_Created] DEFAULT (SYSUTCDATETIME()),
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_PayrollFormulaDependency_Deleted] DEFAULT ((0)),
                CONSTRAINT [FK_gp_PayrollFormulaDependency_Version]
                    FOREIGN KEY ([FromFormulaVersionId]) REFERENCES [gp].[PayrollFormulaVersion]([Id])
            );
            CREATE UNIQUE INDEX [UX_gp_PayrollFormulaDependency_PublicId]
                ON [gp].[PayrollFormulaDependency]([PublicId]);
            CREATE INDEX [IX_gp_PayrollFormulaDependency_Version]
                ON [gp].[PayrollFormulaDependency]([FromFormulaVersionId]) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'gp.PayrollFormulaActivity', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[PayrollFormulaActivity] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_PayrollFormulaActivity] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_PayrollFormulaActivity_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [FormulaId] bigint NOT NULL,
                [FormulaVersionId] bigint NULL,
                [Action] nvarchar(40) NOT NULL,
                [Summary] nvarchar(500) NOT NULL,
                [ActorUserId] bigint NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_PayrollFormulaActivity_Created] DEFAULT (SYSUTCDATETIME()),
                CONSTRAINT [FK_gp_PayrollFormulaActivity_Formula]
                    FOREIGN KEY ([FormulaId]) REFERENCES [gp].[PayrollFormula]([Id])
            );
            CREATE UNIQUE INDEX [UX_gp_PayrollFormulaActivity_PublicId]
                ON [gp].[PayrollFormulaActivity]([PublicId]);
            CREATE INDEX [IX_gp_PayrollFormulaActivity_Formula]
                ON [gp].[PayrollFormulaActivity]([FormulaId], [CreatedDate] DESC);
        END

        -- Phase 7: Statutory Rules
        IF OBJECT_ID(N'gp.StatutoryRule', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[StatutoryRule] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_StatutoryRule] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_StatutoryRule_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [Code] nvarchar(50) NOT NULL,
                [Name] nvarchar(200) NOT NULL,
                [Description] nvarchar(500) NULL,
                [CountryCode] nvarchar(2) NOT NULL CONSTRAINT [DF_gp_StatutoryRule_Country] DEFAULT (N'IN'),
                [RuleType] nvarchar(40) NOT NULL CONSTRAINT [DF_gp_StatutoryRule_RuleType] DEFAULT (N'Contribution'),
                [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_StatutoryRule_Status] DEFAULT (N'Draft'),
                [CurrentVersionId] bigint NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_StatutoryRule_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_StatutoryRule_Deleted] DEFAULT ((0)),
                [VersionNo] rowversion NOT NULL
            );
            CREATE UNIQUE INDEX [UX_gp_StatutoryRule_PublicId] ON [gp].[StatutoryRule]([PublicId]);
            CREATE UNIQUE INDEX [UX_gp_StatutoryRule_Code]
                ON [gp].[StatutoryRule]([CompanyId], [Code]) WHERE [IsDeleted] = 0;
            CREATE INDEX [IX_gp_StatutoryRule_Company]
                ON [gp].[StatutoryRule]([CompanyId], [CountryCode], [Status]) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'gp.StatutoryRuleVersion', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[StatutoryRuleVersion] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_StatutoryRuleVersion] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_StatutoryRuleVersion_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [RuleId] bigint NOT NULL,
                [VersionLabel] nvarchar(40) NOT NULL,
                [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_StatutoryRuleVersion_Status] DEFAULT (N'Draft'),
                [IsImmutable] bit NOT NULL CONSTRAINT [DF_gp_StatutoryRuleVersion_Immutable] DEFAULT ((0)),
                [RatesJson] nvarchar(max) NULL,
                [SlabsJson] nvarchar(max) NULL,
                [EmployeeRate] decimal(18,6) NULL,
                [EmployerRate] decimal(18,6) NULL,
                [WageCeiling] decimal(18,2) NULL,
                [ContributionCeiling] decimal(18,2) NULL,
                [EffectiveFrom] date NULL,
                [EffectiveTo] date NULL,
                [Notes] nvarchar(1000) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_StatutoryRuleVersion_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [PublishedDate] datetime2(3) NULL,
                [PublishedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_StatutoryRuleVersion_Deleted] DEFAULT ((0)),
                [VersionNo] rowversion NOT NULL,
                CONSTRAINT [FK_gp_StatutoryRuleVersion_Rule]
                    FOREIGN KEY ([RuleId]) REFERENCES [gp].[StatutoryRule]([Id])
            );
            CREATE UNIQUE INDEX [UX_gp_StatutoryRuleVersion_PublicId]
                ON [gp].[StatutoryRuleVersion]([PublicId]);
            CREATE UNIQUE INDEX [UX_gp_StatutoryRuleVersion_Label]
                ON [gp].[StatutoryRuleVersion]([RuleId], [VersionLabel]) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'gp.StatutoryRuleActivity', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[StatutoryRuleActivity] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_StatutoryRuleActivity] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_StatutoryRuleActivity_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [RuleId] bigint NOT NULL,
                [RuleVersionId] bigint NULL,
                [Action] nvarchar(40) NOT NULL,
                [Summary] nvarchar(500) NOT NULL,
                [ActorUserId] bigint NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_StatutoryRuleActivity_Created] DEFAULT (SYSUTCDATETIME()),
                CONSTRAINT [FK_gp_StatutoryRuleActivity_Rule]
                    FOREIGN KEY ([RuleId]) REFERENCES [gp].[StatutoryRule]([Id])
            );
            CREATE INDEX [IX_gp_StatutoryRuleActivity_Rule]
                ON [gp].[StatutoryRuleActivity]([RuleId], [CreatedDate] DESC);
        END

        -- Phase 8: Payroll Policies
        IF OBJECT_ID(N'gp.PayrollPolicy', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[PayrollPolicy] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_PayrollPolicy] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_PayrollPolicy_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [Code] nvarchar(50) NOT NULL,
                [Name] nvarchar(200) NOT NULL,
                [Description] nvarchar(500) NULL,
                [CountryCode] nvarchar(2) NOT NULL CONSTRAINT [DF_gp_PayrollPolicy_Country] DEFAULT (N'IN'),
                [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_PayrollPolicy_Status] DEFAULT (N'Draft'),
                [CurrentVersionId] bigint NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_PayrollPolicy_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_PayrollPolicy_Deleted] DEFAULT ((0)),
                [VersionNo] rowversion NOT NULL
            );
            CREATE UNIQUE INDEX [UX_gp_PayrollPolicy_PublicId] ON [gp].[PayrollPolicy]([PublicId]);
            CREATE UNIQUE INDEX [UX_gp_PayrollPolicy_Code]
                ON [gp].[PayrollPolicy]([CompanyId], [Code]) WHERE [IsDeleted] = 0;
            CREATE INDEX [IX_gp_PayrollPolicy_Company]
                ON [gp].[PayrollPolicy]([CompanyId], [CountryCode], [Status]) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'gp.PayrollPolicyVersion', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[PayrollPolicyVersion] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_PayrollPolicyVersion] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_PayrollPolicyVersion_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [PolicyId] bigint NOT NULL,
                [VersionLabel] nvarchar(40) NOT NULL,
                [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_PayrollPolicyVersion_Status] DEFAULT (N'Draft'),
                [IsImmutable] bit NOT NULL CONSTRAINT [DF_gp_PayrollPolicyVersion_Immutable] DEFAULT ((0)),
                [PolicyJson] nvarchar(max) NULL,
                [PayrollFrequency] nvarchar(30) NULL,
                [ProrationRule] nvarchar(40) NULL,
                [LopRule] nvarchar(40) NULL,
                [RoundingRule] nvarchar(40) NULL,
                [OvertimeRule] nvarchar(40) NULL,
                [HolidayPayRule] nvarchar(40) NULL,
                [ArrearsRule] nvarchar(40) NULL,
                [NegativeNetHandling] nvarchar(40) NULL,
                [DeductionPriority] nvarchar(200) NULL,
                [CutoffDay] int NULL,
                [ApprovalWorkflow] nvarchar(40) NULL,
                [EffectiveFrom] date NULL,
                [EffectiveTo] date NULL,
                [Notes] nvarchar(1000) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_PayrollPolicyVersion_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [PublishedDate] datetime2(3) NULL,
                [PublishedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_PayrollPolicyVersion_Deleted] DEFAULT ((0)),
                [VersionNo] rowversion NOT NULL,
                CONSTRAINT [FK_gp_PayrollPolicyVersion_Policy]
                    FOREIGN KEY ([PolicyId]) REFERENCES [gp].[PayrollPolicy]([Id])
            );
            CREATE UNIQUE INDEX [UX_gp_PayrollPolicyVersion_PublicId]
                ON [gp].[PayrollPolicyVersion]([PublicId]);
            CREATE UNIQUE INDEX [UX_gp_PayrollPolicyVersion_Label]
                ON [gp].[PayrollPolicyVersion]([PolicyId], [VersionLabel]) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'gp.PayrollPolicyActivity', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[PayrollPolicyActivity] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_PayrollPolicyActivity] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_PayrollPolicyActivity_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [PolicyId] bigint NOT NULL,
                [PolicyVersionId] bigint NULL,
                [Action] nvarchar(40) NOT NULL,
                [Summary] nvarchar(500) NOT NULL,
                [ActorUserId] bigint NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_PayrollPolicyActivity_Created] DEFAULT (SYSUTCDATETIME()),
                CONSTRAINT [FK_gp_PayrollPolicyActivity_Policy]
                    FOREIGN KEY ([PolicyId]) REFERENCES [gp].[PayrollPolicy]([Id])
            );
            CREATE INDEX [IX_gp_PayrollPolicyActivity_Policy]
                ON [gp].[PayrollPolicyActivity]([PolicyId], [CreatedDate] DESC);
        END

        -- Phase 9: Salary Structures
        IF OBJECT_ID(N'gp.SalaryStructure', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[SalaryStructure] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_SalaryStructure] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_SalaryStructure_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [Code] nvarchar(50) NOT NULL,
                [Name] nvarchar(200) NOT NULL,
                [Description] nvarchar(500) NULL,
                [CountryCode] nvarchar(2) NOT NULL CONSTRAINT [DF_gp_SalaryStructure_Country] DEFAULT (N'IN'),
                [EmployeeCategory] nvarchar(80) NULL,
                [SalaryBasis] nvarchar(40) NULL,
                [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_SalaryStructure_Status] DEFAULT (N'Draft'),
                [CurrentVersionId] bigint NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_SalaryStructure_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_SalaryStructure_Deleted] DEFAULT ((0)),
                [VersionNo] rowversion NOT NULL
            );
            CREATE UNIQUE INDEX [UX_gp_SalaryStructure_PublicId] ON [gp].[SalaryStructure]([PublicId]);
            CREATE UNIQUE INDEX [UX_gp_SalaryStructure_Code]
                ON [gp].[SalaryStructure]([CompanyId], [Code]) WHERE [IsDeleted] = 0;
            CREATE INDEX [IX_gp_SalaryStructure_Company]
                ON [gp].[SalaryStructure]([CompanyId], [CountryCode], [Status]) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'gp.SalaryStructureVersion', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[SalaryStructureVersion] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_SalaryStructureVersion] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_SalaryStructureVersion_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [StructureId] bigint NOT NULL,
                [VersionLabel] nvarchar(40) NOT NULL,
                [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_SalaryStructureVersion_Status] DEFAULT (N'Draft'),
                [IsImmutable] bit NOT NULL CONSTRAINT [DF_gp_SalaryStructureVersion_Immutable] DEFAULT ((0)),
                [EffectiveFrom] date NULL,
                [EffectiveTo] date NULL,
                [Notes] nvarchar(1000) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_SalaryStructureVersion_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [PublishedDate] datetime2(3) NULL,
                [PublishedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_SalaryStructureVersion_Deleted] DEFAULT ((0)),
                [VersionNo] rowversion NOT NULL,
                CONSTRAINT [FK_gp_SalaryStructureVersion_Structure]
                    FOREIGN KEY ([StructureId]) REFERENCES [gp].[SalaryStructure]([Id])
            );
            CREATE UNIQUE INDEX [UX_gp_SalaryStructureVersion_PublicId]
                ON [gp].[SalaryStructureVersion]([PublicId]);
            CREATE UNIQUE INDEX [UX_gp_SalaryStructureVersion_Label]
                ON [gp].[SalaryStructureVersion]([StructureId], [VersionLabel]) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'gp.SalaryStructureLine', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[SalaryStructureLine] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_SalaryStructureLine] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_SalaryStructureLine_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [StructureVersionId] bigint NOT NULL,
                [ComponentCode] nvarchar(50) NOT NULL,
                [ComponentName] nvarchar(150) NULL,
                [LineType] nvarchar(40) NOT NULL CONSTRAINT [DF_gp_SalaryStructureLine_Type] DEFAULT (N'Fixed'),
                [FormulaReference] nvarchar(80) NULL,
                [FixedAmount] decimal(18,6) NULL,
                [PercentOfBase] decimal(18,6) NULL,
                [PercentBase] nvarchar(80) NULL,
                [SortOrder] int NOT NULL CONSTRAINT [DF_gp_SalaryStructureLine_Sort] DEFAULT ((0)),
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_SalaryStructureLine_Deleted] DEFAULT ((0)),
                [VersionNo] rowversion NOT NULL,
                CONSTRAINT [FK_gp_SalaryStructureLine_Version]
                    FOREIGN KEY ([StructureVersionId]) REFERENCES [gp].[SalaryStructureVersion]([Id])
            );
            CREATE UNIQUE INDEX [UX_gp_SalaryStructureLine_PublicId]
                ON [gp].[SalaryStructureLine]([PublicId]);
            CREATE INDEX [IX_gp_SalaryStructureLine_Version]
                ON [gp].[SalaryStructureLine]([StructureVersionId], [SortOrder]) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'gp.SalaryStructureActivity', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[SalaryStructureActivity] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_SalaryStructureActivity] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_SalaryStructureActivity_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [StructureId] bigint NOT NULL,
                [StructureVersionId] bigint NULL,
                [Action] nvarchar(40) NOT NULL,
                [Summary] nvarchar(500) NOT NULL,
                [ActorUserId] bigint NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_SalaryStructureActivity_Created] DEFAULT (SYSUTCDATETIME()),
                CONSTRAINT [FK_gp_SalaryStructureActivity_Structure]
                    FOREIGN KEY ([StructureId]) REFERENCES [gp].[SalaryStructure]([Id])
            );
            CREATE INDEX [IX_gp_SalaryStructureActivity_Structure]
                ON [gp].[SalaryStructureActivity]([StructureId], [CreatedDate] DESC);
        END

        -- Phase 10: Employee Payroll Setup
        IF OBJECT_ID(N'gp.EmployeePayrollProfile', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[EmployeePayrollProfile] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_EmployeePayrollProfile] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_EmployeePayrollProfile_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [EmployeeId] bigint NOT NULL,
                [EmployeePublicId] uniqueidentifier NOT NULL,
                [EmployeeCode] nvarchar(30) NOT NULL,
                [OrganizationId] bigint NOT NULL,
                [LegalEntityId] bigint NOT NULL,
                [CountryCode] nvarchar(2) NOT NULL,
                [Jurisdiction] nvarchar(100) NULL,
                [CurrencyCode] varchar(3) NOT NULL,
                [PayrollGroup] nvarchar(80) NULL,
                [PayFrequency] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_EmployeePayrollProfile_Freq] DEFAULT (N'Monthly'),
                [SalaryStructureId] bigint NULL,
                [BaseSalary] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_EmployeePayrollProfile_Base] DEFAULT ((0)),
                [TaxProfileJson] nvarchar(max) NULL,
                [EmploymentType] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_EmployeePayrollProfile_EmpType] DEFAULT (N'Permanent'),
                [EffectiveFrom] date NULL,
                [EffectiveTo] date NULL,
                [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_EmployeePayrollProfile_Status] DEFAULT (N'Draft'),
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_EmployeePayrollProfile_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_EmployeePayrollProfile_Deleted] DEFAULT ((0)),
                [VersionNo] rowversion NOT NULL,
                CONSTRAINT [FK_gp_EmployeePayrollProfile_Organization]
                    FOREIGN KEY ([OrganizationId]) REFERENCES [gp].[Organization]([Id]),
                CONSTRAINT [FK_gp_EmployeePayrollProfile_LegalEntity]
                    FOREIGN KEY ([LegalEntityId]) REFERENCES [gp].[LegalEntity]([Id])
            );
            CREATE UNIQUE INDEX [UX_gp_EmployeePayrollProfile_PublicId]
                ON [gp].[EmployeePayrollProfile]([PublicId]);
            CREATE INDEX [IX_gp_EmployeePayrollProfile_Company_LE]
                ON [gp].[EmployeePayrollProfile]([CompanyId], [LegalEntityId], [Status]) WHERE [IsDeleted] = 0;
            CREATE INDEX [IX_gp_EmployeePayrollProfile_Employee]
                ON [gp].[EmployeePayrollProfile]([CompanyId], [EmployeeId], [EffectiveFrom]) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'gp.EmployeePayrollComponentOverride', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[EmployeePayrollComponentOverride] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_EmpPayrollCompOverride] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_EmpPayrollCompOverride_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [ProfileId] bigint NOT NULL,
                [ComponentCode] nvarchar(50) NOT NULL,
                [ComponentName] nvarchar(200) NULL,
                [OverrideType] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_EmpPayrollCompOverride_Type] DEFAULT (N'Amount'),
                [OverrideValue] decimal(18,6) NULL,
                [FormulaExpression] nvarchar(1000) NULL,
                [Notes] nvarchar(500) NULL,
                [EffectiveFrom] date NULL,
                [EffectiveTo] date NULL,
                [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_EmpPayrollCompOverride_Status] DEFAULT (N'Active'),
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_EmpPayrollCompOverride_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_EmpPayrollCompOverride_Deleted] DEFAULT ((0)),
                [VersionNo] rowversion NOT NULL,
                CONSTRAINT [FK_gp_EmpPayrollCompOverride_Profile]
                    FOREIGN KEY ([ProfileId]) REFERENCES [gp].[EmployeePayrollProfile]([Id])
            );
            CREATE UNIQUE INDEX [UX_gp_EmpPayrollCompOverride_PublicId]
                ON [gp].[EmployeePayrollComponentOverride]([PublicId]);
            CREATE INDEX [IX_gp_EmpPayrollCompOverride_Profile]
                ON [gp].[EmployeePayrollComponentOverride]([ProfileId], [ComponentCode]) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'gp.EmployeePayrollProfileActivity', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[EmployeePayrollProfileActivity] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_EmpPayrollProfileActivity] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_EmpPayrollProfileActivity_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [ProfileId] bigint NOT NULL,
                [Action] nvarchar(40) NOT NULL,
                [Summary] nvarchar(500) NOT NULL,
                [ActorUserId] bigint NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_EmpPayrollProfileActivity_Created] DEFAULT (SYSUTCDATETIME()),
                CONSTRAINT [FK_gp_EmpPayrollProfileActivity_Profile]
                    FOREIGN KEY ([ProfileId]) REFERENCES [gp].[EmployeePayrollProfile]([Id])
            );
            CREATE UNIQUE INDEX [UX_gp_EmpPayrollProfileActivity_PublicId]
                ON [gp].[EmployeePayrollProfileActivity]([PublicId]);
            CREATE INDEX [IX_gp_EmpPayrollProfileActivity_Profile]
                ON [gp].[EmployeePayrollProfileActivity]([ProfileId], [CreatedDate] DESC);
        END

        -- Country pack employee field schema (authorable per version)
        IF OBJECT_ID(N'gp.CountryPackVersion', N'U') IS NOT NULL
           AND COL_LENGTH(N'gp.CountryPackVersion', N'EmployeeFieldSchemaJson') IS NULL
            ALTER TABLE [gp].[CountryPackVersion] ADD [EmployeeFieldSchemaJson] nvarchar(max) NULL;

        -- Phase 10b: Employee Payroll Setup — profile binding, readiness, payment, import
        IF OBJECT_ID(N'gp.EmployeePayrollProfile', N'U') IS NOT NULL
        BEGIN
            IF COL_LENGTH(N'gp.EmployeePayrollProfile', N'ConfigurationProfileId') IS NULL
                ALTER TABLE [gp].[EmployeePayrollProfile] ADD [ConfigurationProfileId] bigint NULL;
            IF COL_LENGTH(N'gp.EmployeePayrollProfile', N'ConfigurationProfileVersionLabel') IS NULL
                ALTER TABLE [gp].[EmployeePayrollProfile] ADD [ConfigurationProfileVersionLabel] nvarchar(40) NULL;
            IF COL_LENGTH(N'gp.EmployeePayrollProfile', N'ProfileEffectiveFrom') IS NULL
                ALTER TABLE [gp].[EmployeePayrollProfile] ADD [ProfileEffectiveFrom] date NULL;
            IF COL_LENGTH(N'gp.EmployeePayrollProfile', N'ProfileEffectiveTo') IS NULL
                ALTER TABLE [gp].[EmployeePayrollProfile] ADD [ProfileEffectiveTo] date NULL;
            IF COL_LENGTH(N'gp.EmployeePayrollProfile', N'SalaryRevisionReason') IS NULL
                ALTER TABLE [gp].[EmployeePayrollProfile] ADD [SalaryRevisionReason] nvarchar(500) NULL;
            IF COL_LENGTH(N'gp.EmployeePayrollProfile', N'FieldValuesJson') IS NULL
                ALTER TABLE [gp].[EmployeePayrollProfile] ADD [FieldValuesJson] nvarchar(max) NULL;
            IF COL_LENGTH(N'gp.EmployeePayrollProfile', N'StatutoryAssignmentsJson') IS NULL
                ALTER TABLE [gp].[EmployeePayrollProfile] ADD [StatutoryAssignmentsJson] nvarchar(max) NULL;
            IF COL_LENGTH(N'gp.EmployeePayrollProfile', N'PaymentDetailsJson') IS NULL
                ALTER TABLE [gp].[EmployeePayrollProfile] ADD [PaymentDetailsJson] nvarchar(max) NULL;
            IF COL_LENGTH(N'gp.EmployeePayrollProfile', N'ReadinessStatus') IS NULL
                ALTER TABLE [gp].[EmployeePayrollProfile] ADD [ReadinessStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_EmpPayrollProfile_Readiness] DEFAULT (N'Incomplete');
            IF COL_LENGTH(N'gp.EmployeePayrollProfile', N'ReadinessDetailsJson') IS NULL
                ALTER TABLE [gp].[EmployeePayrollProfile] ADD [ReadinessDetailsJson] nvarchar(max) NULL;
            IF COL_LENGTH(N'gp.EmployeePayrollProfile', N'EmployeeCategory') IS NULL
                ALTER TABLE [gp].[EmployeePayrollProfile] ADD [EmployeeCategory] nvarchar(80) NULL;
            IF COL_LENGTH(N'gp.EmployeePayrollProfile', N'CategoryStructureOverrideReason') IS NULL
                ALTER TABLE [gp].[EmployeePayrollProfile] ADD [CategoryStructureOverrideReason] nvarchar(500) NULL;
        END

        IF OBJECT_ID(N'gp.SalaryStructure', N'U') IS NOT NULL
           AND COL_LENGTH(N'gp.SalaryStructure', N'EligibleEmployeeCategoriesJson') IS NULL
            ALTER TABLE [gp].[SalaryStructure] ADD [EligibleEmployeeCategoriesJson] nvarchar(max) NULL;

        IF OBJECT_ID(N'gp.EmployeePayrollImportBatch', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[EmployeePayrollImportBatch] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_EmpPayrollImportBatch] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_EmpPayrollImportBatch_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [OrganizationId] bigint NULL,
                [LegalEntityId] bigint NULL,
                [ConfigurationProfileId] bigint NULL,
                [CountryCode] nvarchar(2) NOT NULL CONSTRAINT [DF_gp_EmpPayrollImportBatch_Country] DEFAULT (N'IN'),
                [FileName] nvarchar(260) NOT NULL CONSTRAINT [DF_gp_EmpPayrollImportBatch_File] DEFAULT (N''),
                [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_EmpPayrollImportBatch_Status] DEFAULT (N'Preview'),
                [TotalRows] int NOT NULL CONSTRAINT [DF_gp_EmpPayrollImportBatch_Total] DEFAULT ((0)),
                [ValidRows] int NOT NULL CONSTRAINT [DF_gp_EmpPayrollImportBatch_Valid] DEFAULT ((0)),
                [ErrorRows] int NOT NULL CONSTRAINT [DF_gp_EmpPayrollImportBatch_Errors] DEFAULT ((0)),
                [ImportedRows] int NOT NULL CONSTRAINT [DF_gp_EmpPayrollImportBatch_Imported] DEFAULT ((0)),
                [ResultsJson] nvarchar(max) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_EmpPayrollImportBatch_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ConfirmedDate] datetime2(3) NULL,
                [ConfirmedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_EmpPayrollImportBatch_Deleted] DEFAULT ((0))
            );
            CREATE UNIQUE INDEX [UX_gp_EmpPayrollImportBatch_PublicId]
                ON [gp].[EmployeePayrollImportBatch]([PublicId]);
            CREATE INDEX [IX_gp_EmpPayrollImportBatch_Company]
                ON [gp].[EmployeePayrollImportBatch]([CompanyId], [CreatedDate] DESC) WHERE [IsDeleted] = 0;
        END

        -- Phase 13: Calculation Settings (profile-owned, versioned)
        IF OBJECT_ID(N'gp.PayrollConfigurationProfile', N'U') IS NOT NULL
           AND COL_LENGTH(N'gp.PayrollConfigurationProfile', N'CalculationSettingsVersionId') IS NULL
            ALTER TABLE [gp].[PayrollConfigurationProfile]
                ADD [CalculationSettingsVersionId] bigint NULL;

        IF OBJECT_ID(N'gp.CalculationSettings', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[CalculationSettings] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_CalculationSettings] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_CalculationSettings_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [OrganizationId] bigint NOT NULL,
                [LegalEntityId] bigint NOT NULL,
                [ConfigurationProfileId] bigint NOT NULL,
                [CountryCode] nvarchar(2) NOT NULL CONSTRAINT [DF_gp_CalculationSettings_Country] DEFAULT (N'IN'),
                [Jurisdiction] nvarchar(100) NULL,
                [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_CalculationSettings_Status] DEFAULT (N'Draft'),
                [CurrentVersionId] bigint NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_CalculationSettings_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_CalculationSettings_Deleted] DEFAULT ((0)),
                [VersionNo] rowversion NOT NULL,
                CONSTRAINT [FK_gp_CalculationSettings_Org]
                    FOREIGN KEY ([OrganizationId]) REFERENCES [gp].[Organization]([Id]),
                CONSTRAINT [FK_gp_CalculationSettings_LE]
                    FOREIGN KEY ([LegalEntityId]) REFERENCES [gp].[LegalEntity]([Id]),
                CONSTRAINT [FK_gp_CalculationSettings_Profile]
                    FOREIGN KEY ([ConfigurationProfileId]) REFERENCES [gp].[PayrollConfigurationProfile]([Id])
            );
            CREATE UNIQUE INDEX [UX_gp_CalculationSettings_PublicId]
                ON [gp].[CalculationSettings]([PublicId]);
            CREATE UNIQUE INDEX [UX_gp_CalculationSettings_Profile]
                ON [gp].[CalculationSettings]([CompanyId], [ConfigurationProfileId]) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'gp.CalculationSettingsVersion', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[CalculationSettingsVersion] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_CalculationSettingsVersion] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_CalcSettingsVersion_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [SettingsId] bigint NOT NULL,
                [VersionLabel] nvarchar(40) NOT NULL CONSTRAINT [DF_gp_CalcSettingsVersion_Label] DEFAULT (N'v0.1'),
                [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_CalcSettingsVersion_Status] DEFAULT (N'Draft'),
                [IsImmutable] bit NOT NULL CONSTRAINT [DF_gp_CalcSettingsVersion_Imm] DEFAULT ((0)),
                [EffectiveFrom] date NULL,
                [EffectiveTo] date NULL,
                [SettingsJson] nvarchar(max) NULL,
                [Notes] nvarchar(1000) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_CalcSettingsVersion_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [ValidatedDate] datetime2(3) NULL,
                [ValidatedBy] bigint NULL,
                [PublishedDate] datetime2(3) NULL,
                [PublishedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_CalcSettingsVersion_Deleted] DEFAULT ((0)),
                [VersionNo] rowversion NOT NULL,
                CONSTRAINT [FK_gp_CalcSettingsVersion_Settings]
                    FOREIGN KEY ([SettingsId]) REFERENCES [gp].[CalculationSettings]([Id])
            );
            CREATE UNIQUE INDEX [UX_gp_CalcSettingsVersion_PublicId]
                ON [gp].[CalculationSettingsVersion]([PublicId]);
            CREATE INDEX [IX_gp_CalcSettingsVersion_Settings]
                ON [gp].[CalculationSettingsVersion]([SettingsId], [CreatedDate] DESC) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'gp.CalculationSettingsActivity', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[CalculationSettingsActivity] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_CalculationSettingsActivity] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_CalcSettingsActivity_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [SettingsId] bigint NOT NULL,
                [VersionId] bigint NULL,
                [Action] nvarchar(40) NOT NULL,
                [Summary] nvarchar(500) NOT NULL,
                [ActorUserId] bigint NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_CalcSettingsActivity_Created] DEFAULT (SYSUTCDATETIME()),
                CONSTRAINT [FK_gp_CalcSettingsActivity_Settings]
                    FOREIGN KEY ([SettingsId]) REFERENCES [gp].[CalculationSettings]([Id])
            );
            CREATE UNIQUE INDEX [UX_gp_CalcSettingsActivity_PublicId]
                ON [gp].[CalculationSettingsActivity]([PublicId]);
            CREATE INDEX [IX_gp_CalcSettingsActivity_Settings]
                ON [gp].[CalculationSettingsActivity]([SettingsId], [CreatedDate] DESC);
        END

        -- Payslip Template Designer (versioned layout; profile-pinned)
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
                [VersionNo] rowversion NOT NULL,
                CONSTRAINT [FK_gp_PayslipTemplate_Org]
                    FOREIGN KEY ([OrganizationId]) REFERENCES [gp].[Organization]([Id]),
                CONSTRAINT [FK_gp_PayslipTemplate_LE]
                    FOREIGN KEY ([LegalEntityId]) REFERENCES [gp].[LegalEntity]([Id]),
                CONSTRAINT [FK_gp_PayslipTemplate_Profile]
                    FOREIGN KEY ([ConfigurationProfileId]) REFERENCES [gp].[PayrollConfigurationProfile]([Id])
            );
            CREATE UNIQUE INDEX [UX_gp_PayslipTemplate_PublicId]
                ON [gp].[PayslipTemplate]([PublicId]);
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
            CREATE INDEX [IX_gp_PayslipTemplateVersion_Template]
                ON [gp].[PayslipTemplateVersion]([TemplateId], [CreatedDate] DESC) WHERE [IsDeleted] = 0;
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
            CREATE UNIQUE INDEX [UX_gp_PayslipTemplateActivity_PublicId]
                ON [gp].[PayslipTemplateActivity]([PublicId]);
            CREATE INDEX [IX_gp_PayslipTemplateActivity_Template]
                ON [gp].[PayslipTemplateActivity]([TemplateId], [CreatedDate] DESC);
        END

        IF OBJECT_ID(N'gp.Payslip', N'U') IS NOT NULL
           AND COL_LENGTH(N'gp.Payslip', N'TemplateVersionId') IS NULL
            ALTER TABLE [gp].[Payslip]
                ADD [TemplateVersionId] bigint NULL;

        -- Phase 11: Time Masters Mapping (config only — does not alter attendance engines)
        IF OBJECT_ID(N'gp.TimeMastersMapping', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[TimeMastersMapping] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_TimeMastersMapping] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_TimeMastersMapping_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [LegalEntityId] bigint NOT NULL,
                [ProfileId] bigint NULL,
                [MappingJson] nvarchar(max) NOT NULL CONSTRAINT [DF_gp_TimeMastersMapping_Json] DEFAULT (N'{{}}'),
                [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_TimeMastersMapping_Status] DEFAULT (N'Draft'),
                [EffectiveFrom] date NULL,
                [EffectiveTo] date NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_TimeMastersMapping_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_TimeMastersMapping_Deleted] DEFAULT ((0)),
                [VersionNo] rowversion NOT NULL,
                CONSTRAINT [FK_gp_TimeMastersMapping_LegalEntity]
                    FOREIGN KEY ([LegalEntityId]) REFERENCES [gp].[LegalEntity]([Id]),
                CONSTRAINT [FK_gp_TimeMastersMapping_Profile]
                    FOREIGN KEY ([ProfileId]) REFERENCES [gp].[PayrollConfigurationProfile]([Id])
            );
            CREATE UNIQUE INDEX [UX_gp_TimeMastersMapping_PublicId]
                ON [gp].[TimeMastersMapping]([PublicId]);
            CREATE INDEX [IX_gp_TimeMastersMapping_Company_LE]
                ON [gp].[TimeMastersMapping]([CompanyId], [LegalEntityId], [Status]) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'gp.TimeMastersMappingActivity', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[TimeMastersMappingActivity] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_TimeMastersMappingActivity] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_TimeMastersMappingActivity_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [MappingId] bigint NOT NULL,
                [Action] nvarchar(40) NOT NULL,
                [Summary] nvarchar(500) NOT NULL,
                [ActorUserId] bigint NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_TimeMastersMappingActivity_Created] DEFAULT (SYSUTCDATETIME()),
                CONSTRAINT [FK_gp_TimeMastersMappingActivity_Mapping]
                    FOREIGN KEY ([MappingId]) REFERENCES [gp].[TimeMastersMapping]([Id])
            );
            CREATE UNIQUE INDEX [UX_gp_TimeMastersMappingActivity_PublicId]
                ON [gp].[TimeMastersMappingActivity]([PublicId]);
            CREATE INDEX [IX_gp_TimeMastersMappingActivity_Mapping]
                ON [gp].[TimeMastersMappingActivity]([MappingId], [CreatedDate] DESC);
        END

        IF OBJECT_ID(N'gp.PayrollCalculationResult', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[PayrollCalculationResult] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_PayrollCalculationResult] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_PayrollCalculationResult_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [LegalEntityId] bigint NOT NULL,
                [EmployeeId] bigint NOT NULL,
                [EmployeePublicId] uniqueidentifier NOT NULL,
                [PeriodStart] date NOT NULL,
                [PeriodEnd] date NOT NULL,
                [Gross] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_PayrollCalculationResult_Gross] DEFAULT ((0)),
                [Taxable] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_PayrollCalculationResult_Taxable] DEFAULT ((0)),
                [TotalDeductions] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_PayrollCalculationResult_Deductions] DEFAULT ((0)),
                [NetPay] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_PayrollCalculationResult_Net] DEFAULT ((0)),
                [EmployerCost] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_PayrollCalculationResult_Employer] DEFAULT ((0)),
                [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_PayrollCalculationResult_Status] DEFAULT (N'Completed'),
                [ProfileVersionRefsJson] nvarchar(max) NULL,
                [EngineVersion] nvarchar(40) NOT NULL CONSTRAINT [DF_gp_PayrollCalculationResult_Engine] DEFAULT (N'gp-calc-1.0.0'),
                [TraceJson] nvarchar(max) NULL,
                [ComponentBreakdownJson] nvarchar(max) NULL,
                [CountryCode] nvarchar(2) NULL,
                [CurrencyCode] varchar(3) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_PayrollCalculationResult_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_PayrollCalculationResult_Deleted] DEFAULT ((0)),
                [VersionNo] rowversion NOT NULL,
                CONSTRAINT [FK_gp_PayrollCalculationResult_LegalEntity]
                    FOREIGN KEY ([LegalEntityId]) REFERENCES [gp].[LegalEntity]([Id])
            );
            CREATE UNIQUE INDEX [UX_gp_PayrollCalculationResult_PublicId]
                ON [gp].[PayrollCalculationResult]([PublicId]);
            CREATE INDEX [IX_gp_PayrollCalculationResult_Company_LE_Period]
                ON [gp].[PayrollCalculationResult]([CompanyId], [LegalEntityId], [PeriodStart], [PeriodEnd])
                WHERE [IsDeleted] = 0;
            CREATE INDEX [IX_gp_PayrollCalculationResult_Employee]
                ON [gp].[PayrollCalculationResult]([CompanyId], [EmployeeId], [PeriodStart])
                WHERE [IsDeleted] = 0;
        END

        -- Phases 13–15: Run Desk, Payslips, Reports & Audit
        IF OBJECT_ID(N'gp.PayrollRun', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[PayrollRun] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_PayrollRun] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_PayrollRun_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [LegalEntityId] bigint NOT NULL,
                [PayrollGroup] nvarchar(80) NULL,
                [PeriodStart] date NOT NULL,
                [PeriodEnd] date NOT NULL,
                [PayDate] date NULL,
                [Frequency] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_PayrollRun_Frequency] DEFAULT (N'Monthly'),
                [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_PayrollRun_Status] DEFAULT (N'Draft'),
                [CountryPackVersionId] bigint NULL,
                [TemplateVersionId] bigint NULL,
                [ProfileId] bigint NULL,
                [EngineVersion] nvarchar(40) NOT NULL CONSTRAINT [DF_gp_PayrollRun_Engine] DEFAULT (N'gp-run-1.0.0'),
                [EmployeeCount] int NOT NULL CONSTRAINT [DF_gp_PayrollRun_EmpCount] DEFAULT ((0)),
                [TotalGross] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_PayrollRun_Gross] DEFAULT ((0)),
                [TotalNet] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_PayrollRun_Net] DEFAULT ((0)),
                [TotalEmployerCost] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_PayrollRun_EmpCost] DEFAULT ((0)),
                [AttendanceSnapshotJson] nvarchar(max) NULL,
                [AllowControlledAdjustment] bit NOT NULL CONSTRAINT [DF_gp_PayrollRun_Adj] DEFAULT ((0)),
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_PayrollRun_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_PayrollRun_Deleted] DEFAULT ((0)),
                [VersionNo] rowversion NOT NULL,
                CONSTRAINT [FK_gp_PayrollRun_LegalEntity]
                    FOREIGN KEY ([LegalEntityId]) REFERENCES [gp].[LegalEntity]([Id]),
                CONSTRAINT [FK_gp_PayrollRun_Profile]
                    FOREIGN KEY ([ProfileId]) REFERENCES [gp].[PayrollConfigurationProfile]([Id])
            );
            CREATE UNIQUE INDEX [UX_gp_PayrollRun_PublicId] ON [gp].[PayrollRun]([PublicId]);
            CREATE INDEX [IX_gp_PayrollRun_Company]
                ON [gp].[PayrollRun]([CompanyId], [LegalEntityId], [Status], [PeriodStart]) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'gp.PayrollRun', N'U') IS NOT NULL
           AND COL_LENGTH(N'gp.PayrollRun', N'Name') IS NULL
            ALTER TABLE [gp].[PayrollRun] ADD [Name] nvarchar(200) NULL;

        IF OBJECT_ID(N'gp.PayrollRunLine', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[PayrollRunLine] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_PayrollRunLine] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_PayrollRunLine_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [RunId] bigint NOT NULL,
                [EmployeeId] bigint NOT NULL,
                [EmployeePublicId] uniqueidentifier NOT NULL,
                [EmployeeCode] nvarchar(30) NULL,
                [EmployeeName] nvarchar(200) NULL,
                [Gross] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_PayrollRunLine_Gross] DEFAULT ((0)),
                [Deductions] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_PayrollRunLine_Ded] DEFAULT ((0)),
                [Net] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_PayrollRunLine_Net] DEFAULT ((0)),
                [EmployerCost] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_PayrollRunLine_EmpCost] DEFAULT ((0)),
                [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_PayrollRunLine_Status] DEFAULT (N'Pending'),
                [CalculationResultId] bigint NULL,
                [BreakdownJson] nvarchar(max) NULL,
                [ErrorsJson] nvarchar(max) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_PayrollRunLine_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_PayrollRunLine_Deleted] DEFAULT ((0)),
                [VersionNo] rowversion NOT NULL,
                CONSTRAINT [FK_gp_PayrollRunLine_Run]
                    FOREIGN KEY ([RunId]) REFERENCES [gp].[PayrollRun]([Id]),
                CONSTRAINT [FK_gp_PayrollRunLine_CalcResult]
                    FOREIGN KEY ([CalculationResultId]) REFERENCES [gp].[PayrollCalculationResult]([Id])
            );
            CREATE UNIQUE INDEX [UX_gp_PayrollRunLine_PublicId] ON [gp].[PayrollRunLine]([PublicId]);
            CREATE INDEX [IX_gp_PayrollRunLine_Run]
                ON [gp].[PayrollRunLine]([RunId], [EmployeeId]) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'gp.PayrollRunActivity', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[PayrollRunActivity] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_PayrollRunActivity] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_PayrollRunActivity_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [RunId] bigint NOT NULL,
                [Action] nvarchar(40) NOT NULL,
                [Summary] nvarchar(500) NOT NULL,
                [ActorUserId] bigint NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_PayrollRunActivity_Created] DEFAULT (SYSUTCDATETIME()),
                CONSTRAINT [FK_gp_PayrollRunActivity_Run]
                    FOREIGN KEY ([RunId]) REFERENCES [gp].[PayrollRun]([Id])
            );
            CREATE UNIQUE INDEX [UX_gp_PayrollRunActivity_PublicId]
                ON [gp].[PayrollRunActivity]([PublicId]);
            CREATE INDEX [IX_gp_PayrollRunActivity_Run]
                ON [gp].[PayrollRunActivity]([RunId], [CreatedDate] DESC);
        END

        IF OBJECT_ID(N'gp.Payslip', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[Payslip] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_Payslip] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_Payslip_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [RunId] bigint NOT NULL,
                [RunLineId] bigint NOT NULL,
                [EmployeeId] bigint NOT NULL,
                [EmployeePublicId] uniqueidentifier NOT NULL,
                [LegalEntityId] bigint NOT NULL,
                [PeriodStart] date NOT NULL,
                [PeriodEnd] date NOT NULL,
                [CurrencyCode] varchar(3) NOT NULL CONSTRAINT [DF_gp_Payslip_Currency] DEFAULT ('INR'),
                [NetPay] decimal(18,4) NOT NULL CONSTRAINT [DF_gp_Payslip_Net] DEFAULT ((0)),
                [ContentJson] nvarchar(max) NOT NULL CONSTRAINT [DF_gp_Payslip_Content] DEFAULT (N'{{}}'),
                [PdfPath] nvarchar(500) NULL,
                [Version] int NOT NULL CONSTRAINT [DF_gp_Payslip_Version] DEFAULT ((1)),
                [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_Payslip_Status] DEFAULT (N'Generated'),
                [ReleasedAt] datetime2(3) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_Payslip_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_Payslip_Deleted] DEFAULT ((0)),
                [VersionNo] rowversion NOT NULL
            );
            CREATE UNIQUE INDEX [UX_gp_Payslip_PublicId] ON [gp].[Payslip]([PublicId]);
            CREATE INDEX [IX_gp_Payslip_Company_Run]
                ON [gp].[Payslip]([CompanyId], [RunId], [Status]) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'gp.DemoPackageInstallation', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[DemoPackageInstallation] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_DemoPackageInstallation] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_DemoPackageInstallation_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [PackageCode] nvarchar(50) NOT NULL,
                [PackageVersion] nvarchar(40) NOT NULL,
                [CountryCode] nvarchar(2) NOT NULL,
                [OrganizationId] uniqueidentifier NULL,
                [LegalEntityId] uniqueidentifier NULL,
                [ProfileId] uniqueidentifier NULL,
                [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_DemoPackageInstallation_Status] DEFAULT (N'Installed'),
                [ModulesJson] nvarchar(max) NULL,
                [CreatedCount] int NOT NULL CONSTRAINT [DF_gp_DemoPackageInstallation_CreatedCount] DEFAULT ((0)),
                [SkippedCount] int NOT NULL CONSTRAINT [DF_gp_DemoPackageInstallation_SkippedCount] DEFAULT ((0)),
                [ConflictCount] int NOT NULL CONSTRAINT [DF_gp_DemoPackageInstallation_ConflictCount] DEFAULT ((0)),
                [ReportJson] nvarchar(max) NULL,
                [Notes] nvarchar(1000) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_DemoPackageInstallation_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_DemoPackageInstallation_Deleted] DEFAULT ((0)),
                [VersionNo] rowversion NOT NULL
            );
            CREATE UNIQUE INDEX [UX_gp_DemoPackageInstallation_PublicId]
                ON [gp].[DemoPackageInstallation]([PublicId]);
            CREATE INDEX [IX_gp_DemoPackageInstallation_Company]
                ON [gp].[DemoPackageInstallation]([CompanyId], [PackageCode], [CreatedDate] DESC) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'gp.PayrollFormula', N'U') IS NOT NULL
           AND COL_LENGTH(N'gp.PayrollFormula', N'IsActive') IS NULL
            ALTER TABLE [gp].[PayrollFormula]
                ADD [IsActive] bit NOT NULL
                    CONSTRAINT [DF_gp_PayrollFormula_Active_Alter] DEFAULT ((1));

        IF OBJECT_ID(N'gp.EmployeePtPeriodAccount', N'U') IS NULL
        BEGIN
            CREATE TABLE [gp].[EmployeePtPeriodAccount] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_EmployeePtPeriodAccount] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_EmployeePtPeriodAccount_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [EmployeeId] bigint NOT NULL,
                [AssessmentPeriodKey] nvarchar(20) NOT NULL,
                [PeriodStart] date NOT NULL,
                [PeriodEnd] date NOT NULL,
                [RuleCode] nvarchar(40) NULL,
                [CumulativePtWage] decimal(18,2) NOT NULL CONSTRAINT [DF_gp_EmployeePtPeriodAccount_CumWage] DEFAULT ((0)),
                [SelectedSlabAmount] decimal(18,2) NOT NULL CONSTRAINT [DF_gp_EmployeePtPeriodAccount_Slab] DEFAULT ((0)),
                [HalfYearlyLiability] decimal(18,2) NOT NULL CONSTRAINT [DF_gp_EmployeePtPeriodAccount_Liability] DEFAULT ((0)),
                [TotalDeducted] decimal(18,2) NOT NULL CONSTRAINT [DF_gp_EmployeePtPeriodAccount_Deducted] DEFAULT ((0)),
                [RemainingLiability] decimal(18,2) NOT NULL CONSTRAINT [DF_gp_EmployeePtPeriodAccount_Remaining] DEFAULT ((0)),
                [ProcessedMonthsJson] nvarchar(max) NULL,
                [LedgerJson] nvarchar(max) NULL,
                [LastPayrollPeriodStart] date NULL,
                [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_gp_EmployeePtPeriodAccount_Status] DEFAULT (N'Open'),
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_gp_EmployeePtPeriodAccount_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_gp_EmployeePtPeriodAccount_Deleted] DEFAULT ((0)),
                [VersionNo] rowversion NOT NULL
            );
            CREATE UNIQUE INDEX [UX_gp_EmployeePtPeriodAccount_PublicId]
                ON [gp].[EmployeePtPeriodAccount]([PublicId]);
            CREATE UNIQUE INDEX [UX_gp_EmployeePtPeriodAccount_EmpPeriod]
                ON [gp].[EmployeePtPeriodAccount]([CompanyId], [EmployeeId], [AssessmentPeriodKey]) WHERE [IsDeleted] = 0;
        END
        """;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<HrmsDbContext>();
            // Execute each IF OBJECT_ID block independently so one failure does not skip later tables.
            var batches = SplitSqlBatches(Patch);
            var applied = 0;
            var failed = 0;
            foreach (var batch in batches)
            {
                try
                {
                    await db.Database.ExecuteSqlRawAsync(batch, cancellationToken);
                    applied++;
                }
                catch (Exception batchEx)
                {
                    failed++;
                    logger.LogWarning(batchEx, "Global Payroll schema batch failed (continuing).");
                }
            }

            logger.LogInformation(
                "Global Payroll (`gp`) schema patch finished. Batches applied={Applied}, failed={Failed}.",
                applied,
                failed);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Global Payroll schema patch skipped or failed (non-fatal).");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    static IReadOnlyList<string> SplitSqlBatches(string sql)
    {
        var batches = new List<string>();
        var marker = "IF OBJECT_ID(";
        var schemaMarker = "IF NOT EXISTS (SELECT 1 FROM sys.schemas";
        var indices = new List<int>();
        for (var i = 0; i < sql.Length; i++)
        {
            if (sql.AsSpan(i).StartsWith(schemaMarker, StringComparison.OrdinalIgnoreCase)
                || sql.AsSpan(i).StartsWith(marker, StringComparison.OrdinalIgnoreCase))
                indices.Add(i);
        }

        if (indices.Count == 0)
        {
            batches.Add(sql);
            return batches;
        }

        for (var i = 0; i < indices.Count; i++)
        {
            var start = indices[i];
            var end = i + 1 < indices.Count ? indices[i + 1] : sql.Length;
            var batch = sql[start..end].Trim();
            if (batch.Length > 0)
                batches.Add(batch);
        }

        return batches;
    }
}
