SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET NOCOUNT ON;
GO

-- Module: Organization (schema [org])
-- Generated from tools/db/spec_*.py - do not edit by hand.

-- org.Company: Tenant root. Every tenant-scoped table carries CompanyId -> org.Company.Id.
IF OBJECT_ID(N'org.Company', N'U') IS NULL
BEGIN
    CREATE TABLE [org].[Company] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_org_Company] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_org_Company_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [Code] nvarchar(30) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [LegalName] nvarchar(250) NULL,
        [RegistrationNo] nvarchar(50) NULL,
        [TaxNo] nvarchar(50) NULL,
        [Email] nvarchar(256) NULL,
        [Phone] nvarchar(30) NULL,
        [Website] nvarchar(256) NULL,
        [AddressLine1] nvarchar(200) NULL,
        [AddressLine2] nvarchar(200) NULL,
        [City] nvarchar(100) NULL,
        [State] nvarchar(100) NULL,
        [PostalCode] nvarchar(20) NULL,
        [Country] nvarchar(100) NULL,
        [TimeZoneId] nvarchar(64) NOT NULL CONSTRAINT [DF_org_Company_TimeZoneId] DEFAULT (N'UTC'),
        [CurrencyCode] char(3) NOT NULL CONSTRAINT [DF_org_Company_CurrencyCode] DEFAULT (N'INR'),
        [FiscalYearStartMonth] tinyint NOT NULL CONSTRAINT [DF_org_Company_FiscalYearStartMonth] DEFAULT (4),
        [LogoFileId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_org_Company_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_org_Company_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_org_Company_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [CK_org_Company_FiscalMonth] CHECK ([FiscalYearStartMonth] BETWEEN 1 AND 12)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_org_Company_Code' AND object_id = OBJECT_ID(N'org.Company'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_org_Company_Code] ON [org].[Company] ([Code]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_org_Company_LogoFileId' AND object_id = OBJECT_ID(N'org.Company'))
    CREATE NONCLUSTERED INDEX [IX_org_Company_LogoFileId] ON [org].[Company] ([LogoFileId]) WHERE [LogoFileId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_org_Company_PublicId' AND object_id = OBJECT_ID(N'org.Company'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_org_Company_PublicId] ON [org].[Company] ([PublicId]);
GO

-- org.Branch: Office / branch. Latitude, longitude and radius drive attendance geo-fencing.
IF OBJECT_ID(N'org.Branch', N'U') IS NULL
BEGIN
    CREATE TABLE [org].[Branch] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_org_Branch] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_org_Branch_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Code] nvarchar(30) NULL,
        [Name] nvarchar(200) NOT NULL,
        [AddressLine1] nvarchar(200) NULL,
        [AddressLine2] nvarchar(200) NULL,
        [City] nvarchar(100) NULL,
        [State] nvarchar(100) NULL,
        [PostalCode] nvarchar(20) NULL,
        [Country] nvarchar(100) NULL,
        [Phone] nvarchar(30) NULL,
        [Email] nvarchar(256) NULL,
        [TimeZoneId] nvarchar(64) NULL,
        [Latitude] decimal(9,6) NULL,
        [Longitude] decimal(9,6) NULL,
        [GeoFenceRadiusMeters] int NULL,
        [IsHeadOffice] bit NOT NULL CONSTRAINT [DF_org_Branch_IsHeadOffice] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_org_Branch_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_org_Branch_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_org_Branch_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_org_Branch_Name' AND object_id = OBJECT_ID(N'org.Branch'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_org_Branch_Name] ON [org].[Branch] ([CompanyId], [Name]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_org_Branch_PublicId' AND object_id = OBJECT_ID(N'org.Branch'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_org_Branch_PublicId] ON [org].[Branch] ([PublicId]);
GO

-- org.Department: Department tree (self reference) with an optional head.
IF OBJECT_ID(N'org.Department', N'U') IS NULL
BEGIN
    CREATE TABLE [org].[Department] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_org_Department] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_org_Department_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Code] nvarchar(30) NULL,
        [Name] nvarchar(200) NOT NULL,
        [ParentDepartmentId] bigint NULL,
        [HeadEmployeeId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_org_Department_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_org_Department_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_org_Department_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_org_Department_Name' AND object_id = OBJECT_ID(N'org.Department'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_org_Department_Name] ON [org].[Department] ([CompanyId], [Name]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_org_Department_ParentDepartmentId' AND object_id = OBJECT_ID(N'org.Department'))
    CREATE NONCLUSTERED INDEX [IX_org_Department_ParentDepartmentId] ON [org].[Department] ([ParentDepartmentId]) WHERE [ParentDepartmentId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_org_Department_HeadEmployeeId' AND object_id = OBJECT_ID(N'org.Department'))
    CREATE NONCLUSTERED INDEX [IX_org_Department_HeadEmployeeId] ON [org].[Department] ([HeadEmployeeId]) WHERE [HeadEmployeeId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_org_Department_PublicId' AND object_id = OBJECT_ID(N'org.Department'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_org_Department_PublicId] ON [org].[Department] ([PublicId]);
GO

-- org.Designation: Job title / grade.
IF OBJECT_ID(N'org.Designation', N'U') IS NULL
BEGIN
    CREATE TABLE [org].[Designation] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_org_Designation] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_org_Designation_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Code] nvarchar(30) NULL,
        [Name] nvarchar(200) NOT NULL,
        [Level] int NULL,
        [IsLead] bit NOT NULL CONSTRAINT [DF_org_Designation_IsLead] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_org_Designation_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_org_Designation_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_org_Designation_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_org_Designation_Name' AND object_id = OBJECT_ID(N'org.Designation'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_org_Designation_Name] ON [org].[Designation] ([CompanyId], [Name]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_org_Designation_PublicId' AND object_id = OBJECT_ID(N'org.Designation'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_org_Designation_PublicId] ON [org].[Designation] ([PublicId]);
GO

