-- Asset handover checklist lines (linked allocation and/or manual property).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'ofb.AssetHandoverItem', N'U') IS NULL
BEGIN
    CREATE TABLE [ofb].[AssetHandoverItem] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ofb_AssetHandoverItem] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ofb_AssetHandoverItem_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [AssetHandoverId] bigint NOT NULL,
        [AssetAllocationId] bigint NULL,
        [IsManual] bit NOT NULL CONSTRAINT [DF_ofb_AssetHandoverItem_IsManual] DEFAULT (0),
        [AssetName] nvarchar(200) NOT NULL,
        [AssetCategory] nvarchar(100) NULL,
        [AssetCode] nvarchar(80) NULL,
        [SerialNumber] nvarchar(100) NULL,
        [AssignedDate] datetime2(3) NULL,
        [ExpectedCondition] nvarchar(50) NULL,
        [IsMandatory] bit NOT NULL CONSTRAINT [DF_ofb_AssetHandoverItem_IsMandatory] DEFAULT (1),
        [Remarks] nvarchar(250) NULL,
        [ReturnStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_ofb_AssetHandoverItem_ReturnStatus] DEFAULT (N'Pending'),
        [ConditionAtReturn] nvarchar(50) NULL,
        [ActualReturnDate] datetime2(3) NULL,
        [VerifiedByUserId] bigint NULL,
        [VerifiedDate] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ofb_AssetHandoverItem_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ofb_AssetHandoverItem_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_AssetHandoverItem_PublicId' AND object_id = OBJECT_ID(N'ofb.AssetHandoverItem'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_AssetHandoverItem_PublicId]
        ON [ofb].[AssetHandoverItem] ([PublicId]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_AssetHandoverItem_Handover' AND object_id = OBJECT_ID(N'ofb.AssetHandoverItem'))
    CREATE NONCLUSTERED INDEX [IX_ofb_AssetHandoverItem_Handover]
        ON [ofb].[AssetHandoverItem] ([AssetHandoverId]) WHERE [IsDeleted] = 0;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_AssetHandoverItem_Allocation' AND object_id = OBJECT_ID(N'ofb.AssetHandoverItem'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_AssetHandoverItem_Allocation]
        ON [ofb].[AssetHandoverItem] ([AssetHandoverId], [AssetAllocationId])
        WHERE [IsDeleted] = 0 AND [AssetAllocationId] IS NOT NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_AssetHandoverItem_CompanyId')
    ALTER TABLE [ofb].[AssetHandoverItem] ADD CONSTRAINT [FK_ofb_AssetHandoverItem_CompanyId]
        FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_AssetHandoverItem_AssetHandoverId')
    ALTER TABLE [ofb].[AssetHandoverItem] ADD CONSTRAINT [FK_ofb_AssetHandoverItem_AssetHandoverId]
        FOREIGN KEY ([AssetHandoverId]) REFERENCES [ofb].[AssetHandover] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_AssetHandoverItem_AssetAllocationId')
    ALTER TABLE [ofb].[AssetHandoverItem] ADD CONSTRAINT [FK_ofb_AssetHandoverItem_AssetAllocationId]
        FOREIGN KEY ([AssetAllocationId]) REFERENCES [ast].[AssetAllocation] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_AssetHandoverItem_VerifiedByUserId')
    ALTER TABLE [ofb].[AssetHandoverItem] ADD CONSTRAINT [FK_ofb_AssetHandoverItem_VerifiedByUserId]
        FOREIGN KEY ([VerifiedByUserId]) REFERENCES [sec].[User] ([Id]);
GO
