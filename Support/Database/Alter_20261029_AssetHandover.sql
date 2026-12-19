-- Asset handover package for offboarding ops desk (draft / submit / approve).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'ofb.AssetHandover', N'U') IS NULL
BEGIN
    CREATE TABLE [ofb].[AssetHandover] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ofb_AssetHandover] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ofb_AssetHandover_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [OffboardingId] bigint NOT NULL,
        [HandoverDate] date NULL,
        [HandoverLocation] nvarchar(200) NULL,
        [ReceivedByUserId] bigint NULL,
        [Remarks] nvarchar(500) NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_ofb_AssetHandover_Status] DEFAULT (N'Draft'),
        [SubmittedDate] datetime2(3) NULL,
        [SubmittedByUserId] bigint NULL,
        [ApprovedDate] datetime2(3) NULL,
        [ApprovedByUserId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ofb_AssetHandover_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ofb_AssetHandover_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_AssetHandover_OffboardingId' AND object_id = OBJECT_ID(N'ofb.AssetHandover'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_AssetHandover_OffboardingId]
        ON [ofb].[AssetHandover] ([CompanyId], [OffboardingId]) WHERE [IsDeleted] = 0;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_AssetHandover_PublicId' AND object_id = OBJECT_ID(N'ofb.AssetHandover'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_AssetHandover_PublicId]
        ON [ofb].[AssetHandover] ([PublicId]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_AssetHandover_ReceivedByUserId' AND object_id = OBJECT_ID(N'ofb.AssetHandover'))
    CREATE NONCLUSTERED INDEX [IX_ofb_AssetHandover_ReceivedByUserId]
        ON [ofb].[AssetHandover] ([ReceivedByUserId]) WHERE [ReceivedByUserId] IS NOT NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_AssetHandover_CompanyId')
    ALTER TABLE [ofb].[AssetHandover] ADD CONSTRAINT [FK_ofb_AssetHandover_CompanyId]
        FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_AssetHandover_OffboardingId')
    ALTER TABLE [ofb].[AssetHandover] ADD CONSTRAINT [FK_ofb_AssetHandover_OffboardingId]
        FOREIGN KEY ([OffboardingId]) REFERENCES [ofb].[Offboarding] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_AssetHandover_ReceivedByUserId')
    ALTER TABLE [ofb].[AssetHandover] ADD CONSTRAINT [FK_ofb_AssetHandover_ReceivedByUserId]
        FOREIGN KEY ([ReceivedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_AssetHandover_SubmittedByUserId')
    ALTER TABLE [ofb].[AssetHandover] ADD CONSTRAINT [FK_ofb_AssetHandover_SubmittedByUserId]
        FOREIGN KEY ([SubmittedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_AssetHandover_ApprovedByUserId')
    ALTER TABLE [ofb].[AssetHandover] ADD CONSTRAINT [FK_ofb_AssetHandover_ApprovedByUserId]
        FOREIGN KEY ([ApprovedByUserId]) REFERENCES [sec].[User] ([Id]);
GO
