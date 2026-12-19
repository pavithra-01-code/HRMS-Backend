SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
GO

-- Rollback for Alter_20261210_GlobalIdentityAndEntitySession.sql
-- Does not restore dropped data. Safe if tables/columns were never created.

IF COL_LENGTH(N'sec.RefreshToken', N'CountryCode') IS NOT NULL
    ALTER TABLE [sec].[RefreshToken] DROP COLUMN [CountryCode];
IF COL_LENGTH(N'sec.RefreshToken', N'LegalEntityPublicId') IS NOT NULL
    ALTER TABLE [sec].[RefreshToken] DROP COLUMN [LegalEntityPublicId];
IF COL_LENGTH(N'sec.RefreshToken', N'LegalEntityId') IS NOT NULL
    ALTER TABLE [sec].[RefreshToken] DROP COLUMN [LegalEntityId];
IF COL_LENGTH(N'sec.RefreshToken', N'GlobalIdentityId') IS NOT NULL
    ALTER TABLE [sec].[RefreshToken] DROP COLUMN [GlobalIdentityId];
GO

IF COL_LENGTH(N'sec.UserSession', N'CountryCode') IS NOT NULL
    ALTER TABLE [sec].[UserSession] DROP COLUMN [CountryCode];
IF COL_LENGTH(N'sec.UserSession', N'LegalEntityPublicId') IS NOT NULL
    ALTER TABLE [sec].[UserSession] DROP COLUMN [LegalEntityPublicId];
IF COL_LENGTH(N'sec.UserSession', N'LegalEntityId') IS NOT NULL
    ALTER TABLE [sec].[UserSession] DROP COLUMN [LegalEntityId];
IF COL_LENGTH(N'sec.UserSession', N'GlobalIdentityId') IS NOT NULL
    ALTER TABLE [sec].[UserSession] DROP COLUMN [GlobalIdentityId];
GO

IF OBJECT_ID(N'sec.UserEntityAccess', N'U') IS NOT NULL
    DROP TABLE [sec].[UserEntityAccess];

IF OBJECT_ID(N'sec.GlobalIdentityEmployee', N'U') IS NOT NULL
    DROP TABLE [sec].[GlobalIdentityEmployee];
IF OBJECT_ID(N'sec.GlobalIdentityUser', N'U') IS NOT NULL
    DROP TABLE [sec].[GlobalIdentityUser];
IF OBJECT_ID(N'sec.GlobalIdentity', N'U') IS NOT NULL
    DROP TABLE [sec].[GlobalIdentity];
GO
