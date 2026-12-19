/* Global Payroll Phase 5 — Global Component Management.
   Additive only under schema gp. Does NOT alter India V1 pay calculation tables. */

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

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
GO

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
GO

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
GO
