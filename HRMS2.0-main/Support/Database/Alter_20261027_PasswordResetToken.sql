SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
GO

-- Password reset tokens for forgot-password email flow.
IF OBJECT_ID(N'sec.PasswordResetToken', N'U') IS NULL
BEGIN
    CREATE TABLE [sec].[PasswordResetToken] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_sec_PasswordResetToken] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_sec_PasswordResetToken_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [UserId] bigint NOT NULL,
        [TokenHash] nvarchar(128) NOT NULL,
        [ExpiresAt] datetime2(3) NOT NULL,
        [ConsumedAt] datetime2(3) NULL,
        [RequestedByIp] nvarchar(64) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_sec_PasswordResetToken_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_sec_PasswordResetToken_TokenHash' AND object_id = OBJECT_ID(N'sec.PasswordResetToken'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_sec_PasswordResetToken_TokenHash] ON [sec].[PasswordResetToken] ([TokenHash]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_sec_PasswordResetToken_UserId' AND object_id = OBJECT_ID(N'sec.PasswordResetToken'))
    CREATE NONCLUSTERED INDEX [IX_sec_PasswordResetToken_UserId] ON [sec].[PasswordResetToken] ([CompanyId], [UserId]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_sec_PasswordResetToken_CompanyId')
    ALTER TABLE [sec].[PasswordResetToken] ADD CONSTRAINT [FK_sec_PasswordResetToken_CompanyId]
        FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_sec_PasswordResetToken_UserId')
    ALTER TABLE [sec].[PasswordResetToken] ADD CONSTRAINT [FK_sec_PasswordResetToken_UserId]
        FOREIGN KEY ([UserId]) REFERENCES [sec].[User] ([Id]);
GO
