/* Global Payroll Phases 7–9 — Statutory Rules, Payroll Policies, Salary Structures.
   Additive only under schema gp. Does NOT alter India V1 pay calculation tables. */

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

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
GO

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
GO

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
GO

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
GO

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
GO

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
GO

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
GO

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
GO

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
GO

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
GO
