SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET NOCOUNT ON;
GO

-- Module: Platform services (schema [plt])
-- Generated from tools/db/spec_*.py - do not edit by hand.

-- plt.FileStorage: Metadata of every stored file. Business tables reference it by FileStorageId (no URLs).
IF OBJECT_ID(N'plt.FileStorage', N'U') IS NULL
BEGIN
    CREATE TABLE [plt].[FileStorage] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_plt_FileStorage] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_plt_FileStorage_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [StorageMode] nvarchar(16) NOT NULL CONSTRAINT [CK_plt_FileStorage_StorageMode] CHECK ([StorageMode] IN (N'S3', N'Local')),
        [BucketName] nvarchar(255) NULL,
        [ObjectKey] nvarchar(1024) NOT NULL,
        [LocalRelativePath] nvarchar(1024) NULL,
        [FileName] nvarchar(260) NOT NULL,
        [ContentType] nvarchar(255) NULL,
        [FileSizeBytes] bigint NOT NULL CONSTRAINT [DF_plt_FileStorage_FileSizeBytes] DEFAULT (0),
        [Sha256] char(64) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_plt_FileStorage_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_plt_FileStorage_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_plt_FileStorage_PublicId' AND object_id = OBJECT_ID(N'plt.FileStorage'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_plt_FileStorage_PublicId] ON [plt].[FileStorage] ([PublicId]);
GO

-- plt.Setting: Key/value configuration per company.
IF OBJECT_ID(N'plt.Setting', N'U') IS NULL
BEGIN
    CREATE TABLE [plt].[Setting] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_plt_Setting] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_plt_Setting_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [SettingKey] nvarchar(150) NOT NULL,
        [SettingValue] nvarchar(max) NULL,
        [ValueType] nvarchar(20) NOT NULL CONSTRAINT [DF_plt_Setting_ValueType] DEFAULT (N'String') CONSTRAINT [CK_plt_Setting_ValueType] CHECK ([ValueType] IN (N'String', N'Int', N'Decimal', N'Bool', N'Json')),
        [Description] nvarchar(500) NULL,
        [IsEncrypted] bit NOT NULL CONSTRAINT [DF_plt_Setting_IsEncrypted] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_plt_Setting_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_plt_Setting_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_plt_Setting_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_plt_Setting_SettingKey' AND object_id = OBJECT_ID(N'plt.Setting'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_plt_Setting_SettingKey] ON [plt].[Setting] ([CompanyId], [SettingKey]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_plt_Setting_PublicId' AND object_id = OBJECT_ID(N'plt.Setting'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_plt_Setting_PublicId] ON [plt].[Setting] ([PublicId]);
GO

-- plt.LookupCategory: Drop-down groups (blood group, gender ...).
IF OBJECT_ID(N'plt.LookupCategory', N'U') IS NULL
BEGIN
    CREATE TABLE [plt].[LookupCategory] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_plt_LookupCategory] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_plt_LookupCategory_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Code] nvarchar(60) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [Description] nvarchar(500) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_plt_LookupCategory_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_plt_LookupCategory_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_plt_LookupCategory_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_plt_LookupCategory_Code' AND object_id = OBJECT_ID(N'plt.LookupCategory'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_plt_LookupCategory_Code] ON [plt].[LookupCategory] ([CompanyId], [Code]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_plt_LookupCategory_PublicId' AND object_id = OBJECT_ID(N'plt.LookupCategory'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_plt_LookupCategory_PublicId] ON [plt].[LookupCategory] ([PublicId]);
GO

-- plt.LookupValue: Drop-down values.
IF OBJECT_ID(N'plt.LookupValue', N'U') IS NULL
BEGIN
    CREATE TABLE [plt].[LookupValue] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_plt_LookupValue] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_plt_LookupValue_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [LookupCategoryId] bigint NOT NULL,
        [Code] nvarchar(60) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [DisplayOrder] int NOT NULL CONSTRAINT [DF_plt_LookupValue_DisplayOrder] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_plt_LookupValue_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_plt_LookupValue_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_plt_LookupValue_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_plt_LookupValue_LookupCategoryId_Code' AND object_id = OBJECT_ID(N'plt.LookupValue'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_plt_LookupValue_LookupCategoryId_Code] ON [plt].[LookupValue] ([CompanyId], [LookupCategoryId], [Code]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_plt_LookupValue_PublicId' AND object_id = OBJECT_ID(N'plt.LookupValue'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_plt_LookupValue_PublicId] ON [plt].[LookupValue] ([PublicId]);
GO

-- plt.NumberSequence: Generic document numbering (claims, tickets, cases, HR letters). Replaces per-module sequence tables.
IF OBJECT_ID(N'plt.NumberSequence', N'U') IS NULL
BEGIN
    CREATE TABLE [plt].[NumberSequence] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_plt_NumberSequence] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_plt_NumberSequence_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [SequenceKey] nvarchar(60) NOT NULL,
        [PeriodYear] smallint NOT NULL CONSTRAINT [DF_plt_NumberSequence_PeriodYear] DEFAULT (0),
        [LastNumber] bigint NOT NULL CONSTRAINT [DF_plt_NumberSequence_LastNumber] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_plt_NumberSequence_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_plt_NumberSequence_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_plt_NumberSequence_SequenceKey_PeriodYear' AND object_id = OBJECT_ID(N'plt.NumberSequence'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_plt_NumberSequence_SequenceKey_PeriodYear] ON [plt].[NumberSequence] ([CompanyId], [SequenceKey], [PeriodYear]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_plt_NumberSequence_PublicId' AND object_id = OBJECT_ID(N'plt.NumberSequence'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_plt_NumberSequence_PublicId] ON [plt].[NumberSequence] ([PublicId]);
GO

-- plt.Integration: External integrations. Secrets are stored encrypted.
IF OBJECT_ID(N'plt.Integration', N'U') IS NULL
BEGIN
    CREATE TABLE [plt].[Integration] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_plt_Integration] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_plt_Integration_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [IntegrationType] nvarchar(60) NOT NULL,
        [Provider] nvarchar(100) NULL,
        [ConfigEncrypted] nvarchar(max) NULL,
        [LastSyncDate] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_plt_Integration_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_plt_Integration_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_plt_Integration_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_plt_Integration_Name' AND object_id = OBJECT_ID(N'plt.Integration'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_plt_Integration_Name] ON [plt].[Integration] ([CompanyId], [Name]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_plt_Integration_PublicId' AND object_id = OBJECT_ID(N'plt.Integration'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_plt_Integration_PublicId] ON [plt].[Integration] ([PublicId]);
GO

-- plt.Report: Report catalogue. Runs against whitelisted rpt views (replaces stored SQL text).
IF OBJECT_ID(N'plt.Report', N'U') IS NULL
BEGIN
    CREATE TABLE [plt].[Report] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_plt_Report] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_plt_Report_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Code] nvarchar(100) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [ReportType] nvarchar(30) NOT NULL,
        [ViewName] nvarchar(128) NULL,
        [DefinitionJson] nvarchar(max) NULL CONSTRAINT [CK_plt_Report_DefinitionJson_Json] CHECK ([DefinitionJson] IS NULL OR ISJSON([DefinitionJson]) = 1),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_plt_Report_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_plt_Report_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_plt_Report_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_plt_Report_Code' AND object_id = OBJECT_ID(N'plt.Report'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_plt_Report_Code] ON [plt].[Report] ([CompanyId], [Code]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_plt_Report_PublicId' AND object_id = OBJECT_ID(N'plt.Report'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_plt_Report_PublicId] ON [plt].[Report] ([PublicId]);
GO

-- plt.ActivityLog: User-facing activity feed.
IF OBJECT_ID(N'plt.ActivityLog', N'U') IS NULL
BEGIN
    CREATE TABLE [plt].[ActivityLog] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_plt_ActivityLog] PRIMARY KEY,
        [CompanyId] bigint NOT NULL,
        [UserId] bigint NULL,
        [Module] nvarchar(60) NULL,
        [Action] nvarchar(100) NOT NULL,
        [EntityName] nvarchar(100) NULL,
        [EntityPublicId] uniqueidentifier NULL,
        [Description] nvarchar(1000) NULL,
        [IpAddress] nvarchar(64) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_plt_ActivityLog_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_plt_ActivityLog_UserId_CreatedDate' AND object_id = OBJECT_ID(N'plt.ActivityLog'))
    CREATE NONCLUSTERED INDEX [IX_plt_ActivityLog_UserId_CreatedDate] ON [plt].[ActivityLog] ([CompanyId], [UserId], [CreatedDate]);
GO

-- plt.AuditLog: Field-level change audit written by the EF SaveChanges interceptor. Replaces EntityHistory.
IF OBJECT_ID(N'plt.AuditLog', N'U') IS NULL
BEGIN
    CREATE TABLE [plt].[AuditLog] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_plt_AuditLog] PRIMARY KEY,
        [CompanyId] bigint NOT NULL,
        [UserId] bigint NULL,
        [EntityName] nvarchar(100) NOT NULL,
        [EntityKey] nvarchar(64) NOT NULL,
        [Action] nvarchar(10) NOT NULL CONSTRAINT [CK_plt_AuditLog_Action] CHECK ([Action] IN (N'Insert', N'Update', N'Delete')),
        [OldValues] nvarchar(max) NULL CONSTRAINT [CK_plt_AuditLog_OldValues_Json] CHECK ([OldValues] IS NULL OR ISJSON([OldValues]) = 1),
        [NewValues] nvarchar(max) NULL CONSTRAINT [CK_plt_AuditLog_NewValues_Json] CHECK ([NewValues] IS NULL OR ISJSON([NewValues]) = 1),
        [CorrelationId] uniqueidentifier NULL,
        [IpAddress] nvarchar(64) NULL,
        [UserAgent] nvarchar(512) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_plt_AuditLog_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_plt_AuditLog_EntityName_EntityKey' AND object_id = OBJECT_ID(N'plt.AuditLog'))
    CREATE NONCLUSTERED INDEX [IX_plt_AuditLog_EntityName_EntityKey] ON [plt].[AuditLog] ([CompanyId], [EntityName], [EntityKey]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_plt_AuditLog_CreatedDate' AND object_id = OBJECT_ID(N'plt.AuditLog'))
    CREATE NONCLUSTERED INDEX [IX_plt_AuditLog_CreatedDate] ON [plt].[AuditLog] ([CompanyId], [CreatedDate]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_plt_AuditLog_UserId' AND object_id = OBJECT_ID(N'plt.AuditLog'))
    CREATE NONCLUSTERED INDEX [IX_plt_AuditLog_UserId] ON [plt].[AuditLog] ([UserId]) WHERE [UserId] IS NOT NULL;
GO

-- plt.ExceptionLog: Unhandled exceptions.
IF OBJECT_ID(N'plt.ExceptionLog', N'U') IS NULL
BEGIN
    CREATE TABLE [plt].[ExceptionLog] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_plt_ExceptionLog] PRIMARY KEY,
        [CompanyId] bigint NOT NULL,
        [CorrelationId] uniqueidentifier NULL,
        [Message] nvarchar(2000) NOT NULL,
        [StackTrace] nvarchar(max) NULL,
        [Source] nvarchar(200) NULL,
        [RequestPath] nvarchar(500) NULL,
        [HttpMethod] nvarchar(10) NULL,
        [StatusCode] int NULL,
        [UserId] bigint NULL,
        [IpAddress] nvarchar(64) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_plt_ExceptionLog_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_plt_ExceptionLog_CreatedDate' AND object_id = OBJECT_ID(N'plt.ExceptionLog'))
    CREATE NONCLUSTERED INDEX [IX_plt_ExceptionLog_CreatedDate] ON [plt].[ExceptionLog] ([CompanyId], [CreatedDate]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_plt_ExceptionLog_UserId' AND object_id = OBJECT_ID(N'plt.ExceptionLog'))
    CREATE NONCLUSTERED INDEX [IX_plt_ExceptionLog_UserId] ON [plt].[ExceptionLog] ([UserId]) WHERE [UserId] IS NOT NULL;
GO

