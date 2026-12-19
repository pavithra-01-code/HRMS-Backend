/* Alter_20261202_GlobalPayrollFormulaBuilder.sql
   Additive Global Payroll Dynamic Formula Builder tables (`gp` schema).
   Independent of India V1 payroll (`pay` run/calc tables).
   Manual UAT apply; also auto-patched by GlobalPayrollSchemaPatchHostedService for local/dev. */

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = N'gp')
    EXEC(N'CREATE SCHEMA [gp]');
GO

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
GO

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
        [AstJson] nvarchar(max) NOT NULL CONSTRAINT [DF_gp_PayrollFormulaVersion_Ast] DEFAULT (N'{}'),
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
GO

IF COL_LENGTH(N'gp.PayrollFormula', N'CurrentVersionId') IS NOT NULL
   AND NOT EXISTS (
       SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_gp_PayrollFormula_CurrentVersion')
BEGIN
    ALTER TABLE [gp].[PayrollFormula] WITH CHECK
        ADD CONSTRAINT [FK_gp_PayrollFormula_CurrentVersion]
            FOREIGN KEY ([CurrentVersionId]) REFERENCES [gp].[PayrollFormulaVersion]([Id]);
END
GO

IF OBJECT_ID(N'gp.PayrollFormulaTestCase', N'U') IS NULL
BEGIN
    CREATE TABLE [gp].[PayrollFormulaTestCase] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_gp_PayrollFormulaTestCase] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_gp_PayrollFormulaTestCase_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [FormulaVersionId] bigint NOT NULL,
        [Name] nvarchar(200) NOT NULL CONSTRAINT [DF_gp_PayrollFormulaTestCase_Name] DEFAULT (N'Default'),
        [InputsJson] nvarchar(max) NOT NULL CONSTRAINT [DF_gp_PayrollFormulaTestCase_In] DEFAULT (N'{}'),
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
GO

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
GO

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
GO
