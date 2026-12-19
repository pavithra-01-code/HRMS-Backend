/*
  PROPOSAL / REVIEW ONLY — Option A organization hierarchy (additive DDL).
  Target DB: Local uathrms only. Do NOT run without explicit approval.

  Creates:
    org.OrganizationGroup
    org.CountryRegion
  Alters:
    org.Company.OrganizationGroupId (nullable)
    gp.LegalEntity.CountryRegionId (nullable)

  Does NOT:
    - Drop gp.Organization / OrganizationId
    - Touch pay.PayrollLegalEntity
    - Delete or rename existing rows
    - Add CountryRegionId on org.Company (incompatible with one tenant + IN+AE)
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF SCHEMA_ID(N'org') IS NULL
    EXEC(N'CREATE SCHEMA [org]');
GO

/* ---------- org.OrganizationGroup ---------- */
IF OBJECT_ID(N'org.OrganizationGroup', N'U') IS NULL
BEGIN
    CREATE TABLE [org].[OrganizationGroup]
    (
        [Id]                bigint IDENTITY(1,1) NOT NULL
            CONSTRAINT [PK_org_OrganizationGroup] PRIMARY KEY,
        [PublicId]          uniqueidentifier NOT NULL
            CONSTRAINT [DF_org_OrganizationGroup_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [OrganizationCode]  nvarchar(50)  NOT NULL,
        [OrganizationName]  nvarchar(150) NOT NULL,
        [Description]       nvarchar(500) NULL,
        [IsActive]          bit NOT NULL
            CONSTRAINT [DF_org_OrganizationGroup_IsActive] DEFAULT (1),
        [IsDeleted]         bit NOT NULL
            CONSTRAINT [DF_org_OrganizationGroup_IsDeleted] DEFAULT (0),
        [CreatedDate]       datetime2(3) NOT NULL
            CONSTRAINT [DF_org_OrganizationGroup_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy]         bigint NULL,
        [ModifiedDate]      datetime2(3) NULL,
        [ModifiedBy]        bigint NULL,
        [DeletedDate]       datetime2(3) NULL,
        [DeletedBy]         bigint NULL,
        [VersionNo]         rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_org_OrganizationGroup_PublicId'
      AND object_id = OBJECT_ID(N'org.OrganizationGroup'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_org_OrganizationGroup_PublicId]
        ON [org].[OrganizationGroup]([PublicId]);
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_org_OrganizationGroup_Code'
      AND object_id = OBJECT_ID(N'org.OrganizationGroup'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_org_OrganizationGroup_Code]
        ON [org].[OrganizationGroup]([OrganizationCode])
        WHERE [IsDeleted] = 0;
GO

/* ---------- org.CountryRegion ---------- */
IF OBJECT_ID(N'org.CountryRegion', N'U') IS NULL
BEGIN
    CREATE TABLE [org].[CountryRegion]
    (
        [Id]                    bigint IDENTITY(1,1) NOT NULL
            CONSTRAINT [PK_org_CountryRegion] PRIMARY KEY,
        [PublicId]              uniqueidentifier NOT NULL
            CONSTRAINT [DF_org_CountryRegion_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [OrganizationGroupId]   bigint NOT NULL,
        [RegionCode]            nvarchar(50)  NOT NULL,
        [CountryName]           nvarchar(100) NOT NULL,
        [CountryCode]           char(2) NOT NULL,  -- FK → ref.Country.Code
        [IsActive]              bit NOT NULL
            CONSTRAINT [DF_org_CountryRegion_IsActive] DEFAULT (1),
        [IsDeleted]             bit NOT NULL
            CONSTRAINT [DF_org_CountryRegion_IsDeleted] DEFAULT (0),
        [CreatedDate]           datetime2(3) NOT NULL
            CONSTRAINT [DF_org_CountryRegion_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy]             bigint NULL,
        [ModifiedDate]          datetime2(3) NULL,
        [ModifiedBy]            bigint NULL,
        [DeletedDate]           datetime2(3) NULL,
        [DeletedBy]             bigint NULL,
        [VersionNo]             rowversion NOT NULL,
        CONSTRAINT [FK_org_CountryRegion_OrganizationGroup]
            FOREIGN KEY ([OrganizationGroupId])
            REFERENCES [org].[OrganizationGroup]([Id])
            ON DELETE NO ACTION
    );
END
GO

IF OBJECT_ID(N'ref.Country', N'U') IS NOT NULL
   AND NOT EXISTS (
        SELECT 1 FROM sys.foreign_keys
        WHERE name = N'FK_org_CountryRegion_Country')
BEGIN
    ALTER TABLE [org].[CountryRegion] WITH CHECK
        ADD CONSTRAINT [FK_org_CountryRegion_Country]
        FOREIGN KEY ([CountryCode]) REFERENCES [ref].[Country]([Code])
        ON DELETE NO ACTION;
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_org_CountryRegion_PublicId'
      AND object_id = OBJECT_ID(N'org.CountryRegion'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_org_CountryRegion_PublicId]
        ON [org].[CountryRegion]([PublicId]);
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_org_CountryRegion_Group_Country'
      AND object_id = OBJECT_ID(N'org.CountryRegion'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_org_CountryRegion_Group_Country]
        ON [org].[CountryRegion]([OrganizationGroupId], [CountryCode])
        WHERE [IsDeleted] = 0;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_org_CountryRegion_RegionCode'
      AND object_id = OBJECT_ID(N'org.CountryRegion'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_org_CountryRegion_RegionCode]
        ON [org].[CountryRegion]([RegionCode])
        WHERE [IsDeleted] = 0;
GO

/* ---------- org.Company.OrganizationGroupId ---------- */
IF COL_LENGTH(N'org.Company', N'OrganizationGroupId') IS NULL
BEGIN
    ALTER TABLE [org].[Company]
        ADD [OrganizationGroupId] bigint NULL;
END
GO

IF COL_LENGTH(N'org.Company', N'OrganizationGroupId') IS NOT NULL
   AND NOT EXISTS (
        SELECT 1 FROM sys.foreign_keys
        WHERE name = N'FK_org_Company_OrganizationGroup')
BEGIN
    ALTER TABLE [org].[Company] WITH CHECK
        ADD CONSTRAINT [FK_org_Company_OrganizationGroup]
        FOREIGN KEY ([OrganizationGroupId])
        REFERENCES [org].[OrganizationGroup]([Id])
        ON DELETE NO ACTION;
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_org_Company_OrganizationGroupId'
      AND object_id = OBJECT_ID(N'org.Company'))
    CREATE NONCLUSTERED INDEX [IX_org_Company_OrganizationGroupId]
        ON [org].[Company]([OrganizationGroupId])
        WHERE [OrganizationGroupId] IS NOT NULL;
GO

/* ---------- gp.LegalEntity.CountryRegionId ---------- */
IF COL_LENGTH(N'gp.LegalEntity', N'CountryRegionId') IS NULL
BEGIN
    ALTER TABLE [gp].[LegalEntity]
        ADD [CountryRegionId] bigint NULL;
END
GO

IF COL_LENGTH(N'gp.LegalEntity', N'CountryRegionId') IS NOT NULL
   AND OBJECT_ID(N'org.CountryRegion', N'U') IS NOT NULL
   AND NOT EXISTS (
        SELECT 1 FROM sys.foreign_keys
        WHERE name = N'FK_gp_LegalEntity_CountryRegion')
BEGIN
    ALTER TABLE [gp].[LegalEntity] WITH CHECK
        ADD CONSTRAINT [FK_gp_LegalEntity_CountryRegion]
        FOREIGN KEY ([CountryRegionId])
        REFERENCES [org].[CountryRegion]([Id])
        ON DELETE NO ACTION;
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_gp_LegalEntity_CountryRegionId'
      AND object_id = OBJECT_ID(N'gp.LegalEntity'))
    CREATE NONCLUSTERED INDEX [IX_gp_LegalEntity_CountryRegionId]
        ON [gp].[LegalEntity]([CountryRegionId])
        WHERE [CountryRegionId] IS NOT NULL;
GO

PRINT N'900_OrganizationHierarchy.sql — DDL applied (if executed). Review-only until approved.';
GO
