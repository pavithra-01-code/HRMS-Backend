/* Global Payroll Phase 2 — Organization Management extensions.
   Additive only on gp.Organization + new gp.OrganizationActivity.
   Does NOT alter India V1 pay schema or calculation engines. */

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'gp.Organization', N'OrganizationType') IS NULL
    ALTER TABLE [gp].[Organization] ADD [OrganizationType] nvarchar(40) NULL;
GO
IF COL_LENGTH(N'gp.Organization', N'ParentOrganizationId') IS NULL
    ALTER TABLE [gp].[Organization] ADD [ParentOrganizationId] bigint NULL;
GO
IF COL_LENGTH(N'gp.Organization', N'PrimaryContact') IS NULL
    ALTER TABLE [gp].[Organization] ADD [PrimaryContact] nvarchar(150) NULL;
GO
IF COL_LENGTH(N'gp.Organization', N'ContactEmail') IS NULL
    ALTER TABLE [gp].[Organization] ADD [ContactEmail] nvarchar(200) NULL;
GO
IF COL_LENGTH(N'gp.Organization', N'ContactPhone') IS NULL
    ALTER TABLE [gp].[Organization] ADD [ContactPhone] nvarchar(40) NULL;
GO
IF COL_LENGTH(N'gp.Organization', N'Address') IS NULL
    ALTER TABLE [gp].[Organization] ADD [Address] nvarchar(500) NULL;
GO
IF COL_LENGTH(N'gp.Organization', N'DefaultCurrencyCode') IS NULL
    ALTER TABLE [gp].[Organization] ADD [DefaultCurrencyCode] nvarchar(3) NULL;
GO
IF COL_LENGTH(N'gp.Organization', N'DefaultTimeZoneId') IS NULL
    ALTER TABLE [gp].[Organization] ADD [DefaultTimeZoneId] nvarchar(64) NULL;
GO

IF OBJECT_ID(N'gp.Organization', N'U') IS NOT NULL
   AND NOT EXISTS (
       SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_gp_Organization_Parent')
BEGIN
    ALTER TABLE [gp].[Organization] WITH CHECK
        ADD CONSTRAINT [FK_gp_Organization_Parent]
        FOREIGN KEY ([ParentOrganizationId]) REFERENCES [gp].[Organization]([Id]);
END
GO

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
    CREATE INDEX [IX_gp_OrganizationActivity_Org]
        ON [gp].[OrganizationActivity]([OrganizationId], [CreatedDate] DESC);
END
GO
