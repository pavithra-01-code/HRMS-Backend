SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET NOCOUNT ON;
GO

-- Module: Identity & Access (schema [sec])
-- Generated from tools/db/spec_*.py - do not edit by hand.

-- sec.User: Login account. One optional link to an employee. IsSystemAdmin = platform operator (bypasses tenant filter).
IF OBJECT_ID(N'sec.User', N'U') IS NULL
BEGIN
    CREATE TABLE [sec].[User] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_sec_User] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_sec_User_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Email] nvarchar(256) NOT NULL,
        [NormalizedEmail] nvarchar(256) NOT NULL,
        [PasswordHash] nvarchar(500) NULL,
        [FirstName] nvarchar(100) NOT NULL,
        [LastName] nvarchar(100) NOT NULL,
        [Phone] nvarchar(30) NULL,
        [TimeZoneId] nvarchar(64) NULL,
        [EmployeeId] bigint NULL,
        [IsSystemAdmin] bit NOT NULL CONSTRAINT [DF_sec_User_IsSystemAdmin] DEFAULT (0),
        [EmailConfirmed] bit NOT NULL CONSTRAINT [DF_sec_User_EmailConfirmed] DEFAULT (0),
        [MustChangePassword] bit NOT NULL CONSTRAINT [DF_sec_User_MustChangePassword] DEFAULT (0),
        [FailedAccessCount] int NOT NULL CONSTRAINT [DF_sec_User_FailedAccessCount] DEFAULT (0),
        [LockoutEndDate] datetime2(3) NULL,
        [LastLoginDate] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_sec_User_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_sec_User_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_sec_User_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_sec_User_EmployeeId' AND object_id = OBJECT_ID(N'sec.User'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_sec_User_EmployeeId] ON [sec].[User] ([CompanyId], [EmployeeId]) WHERE [IsDeleted] = 0 AND [EmployeeId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_sec_User_NormalizedEmail' AND object_id = OBJECT_ID(N'sec.User'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_sec_User_NormalizedEmail] ON [sec].[User] ([NormalizedEmail]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_sec_User_PublicId' AND object_id = OBJECT_ID(N'sec.User'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_sec_User_PublicId] ON [sec].[User] ([PublicId]);
GO

-- sec.Role: Role per company.
IF OBJECT_ID(N'sec.Role', N'U') IS NULL
BEGIN
    CREATE TABLE [sec].[Role] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_sec_Role] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_sec_Role_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [NormalizedName] nvarchar(100) NOT NULL,
        [Description] nvarchar(500) NULL,
        [IsSystem] bit NOT NULL CONSTRAINT [DF_sec_Role_IsSystem] DEFAULT (0),
        [DisplayOrder] int NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_sec_Role_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_sec_Role_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_sec_Role_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_sec_Role_NormalizedName' AND object_id = OBJECT_ID(N'sec.Role'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_sec_Role_NormalizedName] ON [sec].[Role] ([CompanyId], [NormalizedName]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_sec_Role_PublicId' AND object_id = OBJECT_ID(N'sec.Role'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_sec_Role_PublicId] ON [sec].[Role] ([PublicId]);
GO

-- sec.Permission: Global permission catalogue (Module.Action).
IF OBJECT_ID(N'sec.Permission', N'U') IS NULL
BEGIN
    CREATE TABLE [sec].[Permission] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_sec_Permission] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_sec_Permission_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [Code] nvarchar(150) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [Module] nvarchar(50) NULL,
        [Description] nvarchar(500) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_sec_Permission_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_sec_Permission_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_sec_Permission_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_sec_Permission_Code' AND object_id = OBJECT_ID(N'sec.Permission'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_sec_Permission_Code] ON [sec].[Permission] ([Code]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_sec_Permission_PublicId' AND object_id = OBJECT_ID(N'sec.Permission'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_sec_Permission_PublicId] ON [sec].[Permission] ([PublicId]);
GO

-- sec.RolePermission: Role to permission grant.
IF OBJECT_ID(N'sec.RolePermission', N'U') IS NULL
BEGIN
    CREATE TABLE [sec].[RolePermission] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_sec_RolePermission] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_sec_RolePermission_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [RoleId] bigint NOT NULL,
        [PermissionId] bigint NOT NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_sec_RolePermission_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_sec_RolePermission_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_sec_RolePermission_RoleId_PermissionId' AND object_id = OBJECT_ID(N'sec.RolePermission'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_sec_RolePermission_RoleId_PermissionId] ON [sec].[RolePermission] ([CompanyId], [RoleId], [PermissionId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_sec_RolePermission_PermissionId' AND object_id = OBJECT_ID(N'sec.RolePermission'))
    CREATE NONCLUSTERED INDEX [IX_sec_RolePermission_PermissionId] ON [sec].[RolePermission] ([PermissionId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_sec_RolePermission_PublicId' AND object_id = OBJECT_ID(N'sec.RolePermission'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_sec_RolePermission_PublicId] ON [sec].[RolePermission] ([PublicId]);
GO

-- sec.UserRole: User to role assignment.
IF OBJECT_ID(N'sec.UserRole', N'U') IS NULL
BEGIN
    CREATE TABLE [sec].[UserRole] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_sec_UserRole] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_sec_UserRole_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [UserId] bigint NOT NULL,
        [RoleId] bigint NOT NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_sec_UserRole_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_sec_UserRole_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_sec_UserRole_UserId_RoleId' AND object_id = OBJECT_ID(N'sec.UserRole'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_sec_UserRole_UserId_RoleId] ON [sec].[UserRole] ([CompanyId], [UserId], [RoleId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_sec_UserRole_RoleId' AND object_id = OBJECT_ID(N'sec.UserRole'))
    CREATE NONCLUSTERED INDEX [IX_sec_UserRole_RoleId] ON [sec].[UserRole] ([RoleId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_sec_UserRole_PublicId' AND object_id = OBJECT_ID(N'sec.UserRole'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_sec_UserRole_PublicId] ON [sec].[UserRole] ([PublicId]);
GO

-- sec.UserSession: Interactive session (audit of sign-ins).
IF OBJECT_ID(N'sec.UserSession', N'U') IS NULL
BEGIN
    CREATE TABLE [sec].[UserSession] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_sec_UserSession] PRIMARY KEY,
        [CompanyId] bigint NOT NULL,
        [UserId] bigint NOT NULL,
        [IpAddress] nvarchar(64) NULL,
        [UserAgent] nvarchar(512) NULL,
        [StartedAt] datetime2(3) NOT NULL CONSTRAINT [DF_sec_UserSession_StartedAt] DEFAULT (SYSUTCDATETIME()),
        [LastSeenAt] datetime2(3) NULL,
        [EndedAt] datetime2(3) NULL,
        [EndReason] nvarchar(50) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_sec_UserSession_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_sec_UserSession_UserId_StartedAt' AND object_id = OBJECT_ID(N'sec.UserSession'))
    CREATE NONCLUSTERED INDEX [IX_sec_UserSession_UserId_StartedAt] ON [sec].[UserSession] ([CompanyId], [UserId], [StartedAt]);
GO

-- sec.RefreshToken: Rotating refresh tokens (hash only).
IF OBJECT_ID(N'sec.RefreshToken', N'U') IS NULL
BEGIN
    CREATE TABLE [sec].[RefreshToken] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_sec_RefreshToken] PRIMARY KEY,
        [CompanyId] bigint NOT NULL,
        [UserId] bigint NOT NULL,
        [SessionId] bigint NULL,
        [TokenHash] nvarchar(128) NOT NULL,
        [ExpiresAt] datetime2(3) NOT NULL,
        [RevokedAt] datetime2(3) NULL,
        [ReplacedByTokenId] bigint NULL,
        [CreatedByIp] nvarchar(64) NULL,
        [UserAgent] nvarchar(512) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_sec_RefreshToken_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_sec_RefreshToken_TokenHash' AND object_id = OBJECT_ID(N'sec.RefreshToken'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_sec_RefreshToken_TokenHash] ON [sec].[RefreshToken] ([TokenHash]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_sec_RefreshToken_UserId' AND object_id = OBJECT_ID(N'sec.RefreshToken'))
    CREATE NONCLUSTERED INDEX [IX_sec_RefreshToken_UserId] ON [sec].[RefreshToken] ([UserId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_sec_RefreshToken_SessionId' AND object_id = OBJECT_ID(N'sec.RefreshToken'))
    CREATE NONCLUSTERED INDEX [IX_sec_RefreshToken_SessionId] ON [sec].[RefreshToken] ([SessionId]) WHERE [SessionId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_sec_RefreshToken_ReplacedByTokenId' AND object_id = OBJECT_ID(N'sec.RefreshToken'))
    CREATE NONCLUSTERED INDEX [IX_sec_RefreshToken_ReplacedByTokenId] ON [sec].[RefreshToken] ([ReplacedByTokenId]) WHERE [ReplacedByTokenId] IS NOT NULL;
GO

-- sec.UserMfa: TOTP multi-factor settings, one row per user.
IF OBJECT_ID(N'sec.UserMfa', N'U') IS NULL
BEGIN
    CREATE TABLE [sec].[UserMfa] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_sec_UserMfa] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_sec_UserMfa_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [UserId] bigint NOT NULL,
        [Method] nvarchar(20) NOT NULL CONSTRAINT [DF_sec_UserMfa_Method] DEFAULT (N'Totp') CONSTRAINT [CK_sec_UserMfa_Method] CHECK ([Method] IN (N'Totp')),
        [SecretEncrypted] nvarchar(500) NOT NULL,
        [IsEnabled] bit NOT NULL CONSTRAINT [DF_sec_UserMfa_IsEnabled] DEFAULT (0),
        [EnabledAt] datetime2(3) NULL,
        [RecoveryCodesHash] nvarchar(max) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_sec_UserMfa_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_sec_UserMfa_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_sec_UserMfa_UserId' AND object_id = OBJECT_ID(N'sec.UserMfa'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_sec_UserMfa_UserId] ON [sec].[UserMfa] ([CompanyId], [UserId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_sec_UserMfa_PublicId' AND object_id = OBJECT_ID(N'sec.UserMfa'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_sec_UserMfa_PublicId] ON [sec].[UserMfa] ([PublicId]);
GO

-- sec.PasswordHistory: Previous password hashes (reuse policy).
IF OBJECT_ID(N'sec.PasswordHistory', N'U') IS NULL
BEGIN
    CREATE TABLE [sec].[PasswordHistory] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_sec_PasswordHistory] PRIMARY KEY,
        [CompanyId] bigint NOT NULL,
        [UserId] bigint NOT NULL,
        [PasswordHash] nvarchar(500) NOT NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_sec_PasswordHistory_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_sec_PasswordHistory_UserId' AND object_id = OBJECT_ID(N'sec.PasswordHistory'))
    CREATE NONCLUSTERED INDEX [IX_sec_PasswordHistory_UserId] ON [sec].[PasswordHistory] ([CompanyId], [UserId]);
GO

-- sec.LoginHistory: Every login attempt, including unknown users.
IF OBJECT_ID(N'sec.LoginHistory', N'U') IS NULL
BEGIN
    CREATE TABLE [sec].[LoginHistory] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_sec_LoginHistory] PRIMARY KEY,
        [CompanyId] bigint NOT NULL,
        [UserId] bigint NULL,
        [Email] nvarchar(256) NULL,
        [IsSuccess] bit NOT NULL,
        [FailureReason] nvarchar(100) NULL,
        [IpAddress] nvarchar(64) NULL,
        [UserAgent] nvarchar(512) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_sec_LoginHistory_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_sec_LoginHistory_UserId_CreatedDate' AND object_id = OBJECT_ID(N'sec.LoginHistory'))
    CREATE NONCLUSTERED INDEX [IX_sec_LoginHistory_UserId_CreatedDate] ON [sec].[LoginHistory] ([CompanyId], [UserId], [CreatedDate]);
GO

