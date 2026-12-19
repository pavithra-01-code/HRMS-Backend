SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
GO

-- Multi-entity foundation: GlobalIdentity mapping + entity-bound session/refresh columns.
-- Safe to re-run. Does NOT drop UX_sec_User_NormalizedEmail. Does NOT auto-merge emails.
-- Rollback: Rollback_20261210_GlobalIdentityAndEntitySession.sql

IF OBJECT_ID(N'sec.GlobalIdentity', N'U') IS NULL
BEGIN
    CREATE TABLE [sec].[GlobalIdentity]
    (
        [Id]               bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_sec_GlobalIdentity] PRIMARY KEY,
        [PublicId]         uniqueidentifier NOT NULL CONSTRAINT [DF_sec_GlobalIdentity_PublicId] DEFAULT NEWSEQUENTIALID(),
        [Email]            nvarchar(256) NOT NULL,
        [NormalizedEmail]  nvarchar(256) NOT NULL,
        [PasswordHash]     nvarchar(500) NULL,
        [EmailVerified]    bit NOT NULL CONSTRAINT [DF_sec_GlobalIdentity_EmailVerified] DEFAULT (0),
        [IsActive]         bit NOT NULL CONSTRAINT [DF_sec_GlobalIdentity_IsActive] DEFAULT (1),
        [CreatedDate]      datetime2(3) NOT NULL CONSTRAINT [DF_sec_GlobalIdentity_CreatedDate] DEFAULT SYSUTCDATETIME(),
        [CreatedBy]        bigint NULL,
        [ModifiedDate]     datetime2(3) NULL,
        [ModifiedBy]       bigint NULL,
        [IsDeleted]        bit NOT NULL CONSTRAINT [DF_sec_GlobalIdentity_IsDeleted] DEFAULT (0)
    );
    CREATE UNIQUE INDEX [UX_sec_GlobalIdentity_PublicId] ON [sec].[GlobalIdentity]([PublicId]);
    CREATE UNIQUE INDEX [UX_sec_GlobalIdentity_NormalizedEmail]
        ON [sec].[GlobalIdentity]([NormalizedEmail]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'sec.GlobalIdentityUser', N'U') IS NULL
BEGIN
    CREATE TABLE [sec].[GlobalIdentityUser]
    (
        [Id]                bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_sec_GlobalIdentityUser] PRIMARY KEY,
        [PublicId]          uniqueidentifier NOT NULL CONSTRAINT [DF_sec_GlobalIdentityUser_PublicId] DEFAULT NEWSEQUENTIALID(),
        [GlobalIdentityId]  bigint NOT NULL,
        [UserId]            bigint NOT NULL,
        [CompanyId]         bigint NOT NULL,
        [LinkStatus]        nvarchar(20) NOT NULL CONSTRAINT [DF_sec_GlobalIdentityUser_LinkStatus] DEFAULT (N'Verified'),
        [LinkedAt]          datetime2(3) NOT NULL CONSTRAINT [DF_sec_GlobalIdentityUser_LinkedAt] DEFAULT SYSUTCDATETIME(),
        [LinkedBy]          bigint NULL,
        [LinkReason]        nvarchar(200) NULL,
        [IsDeleted]         bit NOT NULL CONSTRAINT [DF_sec_GlobalIdentityUser_IsDeleted] DEFAULT (0),
        CONSTRAINT [FK_sec_GlobalIdentityUser_Identity] FOREIGN KEY ([GlobalIdentityId]) REFERENCES [sec].[GlobalIdentity]([Id]),
        CONSTRAINT [FK_sec_GlobalIdentityUser_User] FOREIGN KEY ([UserId]) REFERENCES [sec].[User]([Id]),
        CONSTRAINT [FK_sec_GlobalIdentityUser_Company] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company]([Id])
    );
    CREATE UNIQUE INDEX [UX_sec_GlobalIdentityUser_Identity_User]
        ON [sec].[GlobalIdentityUser]([GlobalIdentityId], [UserId]) WHERE [IsDeleted] = 0;
    CREATE UNIQUE INDEX [UX_sec_GlobalIdentityUser_UserId]
        ON [sec].[GlobalIdentityUser]([UserId]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'sec.GlobalIdentityEmployee', N'U') IS NULL
BEGIN
    CREATE TABLE [sec].[GlobalIdentityEmployee]
    (
        [Id]                bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_sec_GlobalIdentityEmployee] PRIMARY KEY,
        [PublicId]          uniqueidentifier NOT NULL CONSTRAINT [DF_sec_GlobalIdentityEmployee_PublicId] DEFAULT NEWSEQUENTIALID(),
        [GlobalIdentityId]  bigint NOT NULL,
        [EmployeeId]        bigint NOT NULL,
        [CompanyId]         bigint NOT NULL,
        [LegalEntityId]     bigint NULL,
        [CountryCode]       nvarchar(2) NULL,
        [LinkStatus]        nvarchar(20) NOT NULL CONSTRAINT [DF_sec_GlobalIdentityEmployee_LinkStatus] DEFAULT (N'Verified'),
        [LinkedAt]          datetime2(3) NOT NULL CONSTRAINT [DF_sec_GlobalIdentityEmployee_LinkedAt] DEFAULT SYSUTCDATETIME(),
        [LinkedBy]          bigint NULL,
        [IsDeleted]         bit NOT NULL CONSTRAINT [DF_sec_GlobalIdentityEmployee_IsDeleted] DEFAULT (0),
        CONSTRAINT [FK_sec_GlobalIdentityEmployee_Identity] FOREIGN KEY ([GlobalIdentityId]) REFERENCES [sec].[GlobalIdentity]([Id]),
        CONSTRAINT [FK_sec_GlobalIdentityEmployee_Employee] FOREIGN KEY ([EmployeeId]) REFERENCES [emp].[Employee]([Id]),
        CONSTRAINT [FK_sec_GlobalIdentityEmployee_Company] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company]([Id])
    );
    CREATE UNIQUE INDEX [UX_sec_GlobalIdentityEmployee_Identity_Emp]
        ON [sec].[GlobalIdentityEmployee]([GlobalIdentityId], [EmployeeId]) WHERE [IsDeleted] = 0;
    CREATE INDEX [IX_sec_GlobalIdentityEmployee_EmployeeId]
        ON [sec].[GlobalIdentityEmployee]([EmployeeId]) WHERE [IsDeleted] = 0;
END
GO

-- Entity context on session / refresh (nullable for legacy rows).
IF COL_LENGTH(N'sec.UserSession', N'GlobalIdentityId') IS NULL
    ALTER TABLE [sec].[UserSession] ADD [GlobalIdentityId] bigint NULL;
IF COL_LENGTH(N'sec.UserSession', N'LegalEntityId') IS NULL
    ALTER TABLE [sec].[UserSession] ADD [LegalEntityId] bigint NULL;
IF COL_LENGTH(N'sec.UserSession', N'LegalEntityPublicId') IS NULL
    ALTER TABLE [sec].[UserSession] ADD [LegalEntityPublicId] uniqueidentifier NULL;
IF COL_LENGTH(N'sec.UserSession', N'CountryCode') IS NULL
    ALTER TABLE [sec].[UserSession] ADD [CountryCode] nvarchar(2) NULL;
GO

IF COL_LENGTH(N'sec.RefreshToken', N'GlobalIdentityId') IS NULL
    ALTER TABLE [sec].[RefreshToken] ADD [GlobalIdentityId] bigint NULL;
IF COL_LENGTH(N'sec.RefreshToken', N'LegalEntityId') IS NULL
    ALTER TABLE [sec].[RefreshToken] ADD [LegalEntityId] bigint NULL;
IF COL_LENGTH(N'sec.RefreshToken', N'LegalEntityPublicId') IS NULL
    ALTER TABLE [sec].[RefreshToken] ADD [LegalEntityPublicId] uniqueidentifier NULL;
IF COL_LENGTH(N'sec.RefreshToken', N'CountryCode') IS NULL
    ALTER TABLE [sec].[RefreshToken] ADD [CountryCode] nvarchar(2) NULL;
GO

-- Opt-in 1:1 backfill: one GlobalIdentity per active User; no cross-company email merge.
;WITH Missing AS (
    SELECT u.[Id] AS UserId, u.[CompanyId], u.[Email], u.[NormalizedEmail], u.[PasswordHash], u.[EmailConfirmed]
    FROM [sec].[User] u
    WHERE u.[IsDeleted] = 0
      AND NOT EXISTS (
          SELECT 1 FROM [sec].[GlobalIdentityUser] giu
          WHERE giu.[UserId] = u.[Id] AND giu.[IsDeleted] = 0)
)
-- NEWID() required in INSERT..SELECT (NEWSEQUENTIALID() is DEFAULT-only).
INSERT INTO [sec].[GlobalIdentity] ([PublicId], [Email], [NormalizedEmail], [PasswordHash], [EmailVerified], [IsActive], [CreatedDate], [IsDeleted])
SELECT NEWID(), m.[Email], m.[NormalizedEmail], m.[PasswordHash], m.[EmailConfirmed], 1, SYSUTCDATETIME(), 0
FROM Missing m
WHERE NOT EXISTS (
    SELECT 1 FROM [sec].[GlobalIdentity] g
    WHERE g.[NormalizedEmail] = m.[NormalizedEmail] AND g.[IsDeleted] = 0);
GO

INSERT INTO [sec].[GlobalIdentityUser] ([PublicId], [GlobalIdentityId], [UserId], [CompanyId], [LinkStatus], [LinkedAt], [LinkReason], [IsDeleted])
SELECT NEWID(), g.[Id], u.[Id], u.[CompanyId], N'Verified', SYSUTCDATETIME(), N'1:1 legacy backfill', 0
FROM [sec].[User] u
JOIN [sec].[GlobalIdentity] g ON g.[NormalizedEmail] = u.[NormalizedEmail] AND g.[IsDeleted] = 0
WHERE u.[IsDeleted] = 0
  AND NOT EXISTS (
      SELECT 1 FROM [sec].[GlobalIdentityUser] giu
      WHERE giu.[UserId] = u.[Id] AND giu.[IsDeleted] = 0);
GO

-- Link User.EmployeeId rows when present (company-scoped; LegalEntityId left null until reconciled).
INSERT INTO [sec].[GlobalIdentityEmployee] ([PublicId], [GlobalIdentityId], [EmployeeId], [CompanyId], [LinkStatus], [LinkedAt], [IsDeleted])
SELECT NEWID(), giu.[GlobalIdentityId], u.[EmployeeId], u.[CompanyId], N'Verified', SYSUTCDATETIME(), 0
FROM [sec].[User] u
JOIN [sec].[GlobalIdentityUser] giu ON giu.[UserId] = u.[Id] AND giu.[IsDeleted] = 0 AND giu.[LinkStatus] = N'Verified'
WHERE u.[IsDeleted] = 0
  AND u.[EmployeeId] IS NOT NULL
  AND NOT EXISTS (
      SELECT 1 FROM [sec].[GlobalIdentityEmployee] gie
      WHERE gie.[GlobalIdentityId] = giu.[GlobalIdentityId]
        AND gie.[EmployeeId] = u.[EmployeeId]
        AND gie.[IsDeleted] = 0);
GO

-- Explicit user ↔ legal-entity membership (never authorize by CompanyId alone).
IF OBJECT_ID(N'sec.UserEntityAccess', N'U') IS NULL
BEGIN
    CREATE TABLE [sec].[UserEntityAccess]
    (
        [Id]                bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_sec_UserEntityAccess] PRIMARY KEY,
        [PublicId]          uniqueidentifier NOT NULL CONSTRAINT [DF_sec_UserEntityAccess_PublicId] DEFAULT NEWSEQUENTIALID(),
        [GlobalIdentityId]  bigint NOT NULL,
        [UserId]            bigint NOT NULL,
        [CompanyId]         bigint NOT NULL,
        [LegalEntityId]     bigint NOT NULL,
        [IsActive]          bit NOT NULL CONSTRAINT [DF_sec_UserEntityAccess_IsActive] DEFAULT (1),
        [LinkStatus]        nvarchar(20) NOT NULL CONSTRAINT [DF_sec_UserEntityAccess_LinkStatus] DEFAULT (N'Verified'),
        [GrantedAt]         datetime2(3) NOT NULL CONSTRAINT [DF_sec_UserEntityAccess_GrantedAt] DEFAULT SYSUTCDATETIME(),
        [GrantedBy]         bigint NULL,
        [RevokedAt]         datetime2(3) NULL,
        [GrantReason]       nvarchar(200) NULL,
        [IsDeleted]         bit NOT NULL CONSTRAINT [DF_sec_UserEntityAccess_IsDeleted] DEFAULT (0),
        CONSTRAINT [FK_sec_UserEntityAccess_Identity] FOREIGN KEY ([GlobalIdentityId]) REFERENCES [sec].[GlobalIdentity]([Id]),
        CONSTRAINT [FK_sec_UserEntityAccess_User] FOREIGN KEY ([UserId]) REFERENCES [sec].[User]([Id]),
        CONSTRAINT [FK_sec_UserEntityAccess_Company] FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company]([Id])
    );
    CREATE UNIQUE INDEX [UX_sec_UserEntityAccess_User_LE]
        ON [sec].[UserEntityAccess]([UserId], [LegalEntityId]) WHERE [IsDeleted] = 0;
    CREATE INDEX [IX_sec_UserEntityAccess_Identity_LE]
        ON [sec].[UserEntityAccess]([GlobalIdentityId], [LegalEntityId]) WHERE [IsDeleted] = 0;
END
GO

-- Safe single-entity backfill: when a company has exactly one Active gp.LegalEntity, grant all users that LE.
;WITH SingleLe AS (
    SELECT le.[CompanyId], MIN(le.[Id]) AS LegalEntityId
    FROM [gp].[LegalEntity] le
    WHERE le.[IsDeleted] = 0 AND le.[Status] = N'Active'
    GROUP BY le.[CompanyId]
    HAVING COUNT(*) = 1
)
INSERT INTO [sec].[UserEntityAccess]
    ([PublicId], [GlobalIdentityId], [UserId], [CompanyId], [LegalEntityId], [IsActive], [LinkStatus], [GrantedAt], [GrantReason], [IsDeleted])
SELECT NEWID(), giu.[GlobalIdentityId], u.[Id], u.[CompanyId], s.[LegalEntityId], 1, N'Verified', SYSUTCDATETIME(),
       N'Single-entity company backfill', 0
FROM [sec].[User] u
JOIN [sec].[GlobalIdentityUser] giu ON giu.[UserId] = u.[Id] AND giu.[IsDeleted] = 0 AND giu.[LinkStatus] = N'Verified'
JOIN SingleLe s ON s.[CompanyId] = u.[CompanyId]
WHERE u.[IsDeleted] = 0
  AND NOT EXISTS (
      SELECT 1 FROM [sec].[UserEntityAccess] a
      WHERE a.[UserId] = u.[Id] AND a.[LegalEntityId] = s.[LegalEntityId] AND a.[IsDeleted] = 0);
GO

-- Also grant from GlobalIdentityEmployee.LegalEntityId when set.
INSERT INTO [sec].[UserEntityAccess]
    ([PublicId], [GlobalIdentityId], [UserId], [CompanyId], [LegalEntityId], [IsActive], [LinkStatus], [GrantedAt], [GrantReason], [IsDeleted])
SELECT NEWID(), giu.[GlobalIdentityId], giu.[UserId], giu.[CompanyId], gie.[LegalEntityId], 1, N'Verified', SYSUTCDATETIME(),
       N'From GlobalIdentityEmployee mapping', 0
FROM [sec].[GlobalIdentityEmployee] gie
JOIN [sec].[GlobalIdentityUser] giu
  ON giu.[GlobalIdentityId] = gie.[GlobalIdentityId]
 AND giu.[CompanyId] = gie.[CompanyId]
 AND giu.[IsDeleted] = 0
 AND giu.[LinkStatus] = N'Verified'
WHERE gie.[IsDeleted] = 0
  AND gie.[LinkStatus] = N'Verified'
  AND gie.[LegalEntityId] IS NOT NULL
  AND NOT EXISTS (
      SELECT 1 FROM [sec].[UserEntityAccess] a
      WHERE a.[UserId] = giu.[UserId] AND a.[LegalEntityId] = gie.[LegalEntityId] AND a.[IsDeleted] = 0);
GO
