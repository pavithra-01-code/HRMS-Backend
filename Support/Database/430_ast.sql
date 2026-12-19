SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET NOCOUNT ON;
GO

-- Module: Assets (schema [ast])
-- Generated from tools/db/spec_*.py - do not edit by hand.

-- ast.AssetCategory: Asset categories.
IF OBJECT_ID(N'ast.AssetCategory', N'U') IS NULL
BEGIN
    CREATE TABLE [ast].[AssetCategory] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ast_AssetCategory] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ast_AssetCategory_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [CategoryCode] nvarchar(50) NOT NULL,
        [CategoryName] nvarchar(150) NOT NULL,
        [Description] nvarchar(500) NULL,
        [ItemType] nvarchar(20) NOT NULL CONSTRAINT [DF_ast_AssetCategory_ItemType] DEFAULT (N'Asset') CONSTRAINT [CK_ast_AssetCategory_ItemType] CHECK ([ItemType] IN (N'Asset', N'Accessory')),
        [ResponsibleDepartmentId] bigint NULL,
        [ResponsibleRole] nvarchar(80) NULL,
        [AssignmentMethod] nvarchar(30) NOT NULL CONSTRAINT [DF_ast_AssetCategory_AssignmentMethod] DEFAULT (N'DepartmentQueue'),
        [CodePrefix] nvarchar(10) NULL,
        [DefaultAssetLifeMonths] int NULL,
        [RequiresSerialNumber] bit NOT NULL CONSTRAINT [DF_ast_AssetCategory_RequiresSerialNumber] DEFAULT (1),
        [IsLicensable] bit NOT NULL CONSTRAINT [DF_ast_AssetCategory_IsLicensable] DEFAULT (0),
        [RequiresAcknowledgement] bit NOT NULL CONSTRAINT [DF_ast_AssetCategory_RequiresAcknowledgement] DEFAULT (1),
        [RequiresReturnOnExit] bit NOT NULL CONSTRAINT [DF_ast_AssetCategory_RequiresReturnOnExit] DEFAULT (1),
        [MaxPerEmployee] int NULL,
        [DisplayOrder] int NOT NULL CONSTRAINT [DF_ast_AssetCategory_DisplayOrder] DEFAULT (100),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ast_AssetCategory_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ast_AssetCategory_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_ast_AssetCategory_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ast_AssetCategory_CategoryCode' AND object_id = OBJECT_ID(N'ast.AssetCategory'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ast_AssetCategory_CategoryCode] ON [ast].[AssetCategory] ([CompanyId], [CategoryCode]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_AssetCategory_ResponsibleDepartmentId' AND object_id = OBJECT_ID(N'ast.AssetCategory'))
    CREATE NONCLUSTERED INDEX [IX_ast_AssetCategory_ResponsibleDepartmentId] ON [ast].[AssetCategory] ([ResponsibleDepartmentId]) WHERE [ResponsibleDepartmentId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ast_AssetCategory_PublicId' AND object_id = OBJECT_ID(N'ast.AssetCategory'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ast_AssetCategory_PublicId] ON [ast].[AssetCategory] ([PublicId]);
GO

-- ast.Asset: Asset register (license and disposal moved out).
IF OBJECT_ID(N'ast.Asset', N'U') IS NULL
BEGIN
    CREATE TABLE [ast].[Asset] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ast_Asset] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ast_Asset_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [AssetCategoryId] bigint NOT NULL,
        [ItemType] nvarchar(20) NOT NULL CONSTRAINT [DF_ast_Asset_ItemType] DEFAULT (N'Asset') CONSTRAINT [CK_ast_Asset_ItemType] CHECK ([ItemType] IN (N'Asset', N'Accessory')),
        [AssetCode] nvarchar(50) NOT NULL,
        [AssetTag] nvarchar(60) NULL,
        [AssetName] nvarchar(200) NOT NULL,
        [SerialNumber] nvarchar(120) NULL,
        [Brand] nvarchar(120) NULL,
        [ModelNumber] nvarchar(120) NULL,
        [Specification] nvarchar(1000) NULL,
        [AssetLifeMonths] int NULL,
        [DepreciationMethod] nvarchar(30) NULL,
        [SalvageValue] decimal(18,2) NULL,
        [DepreciationStartDate] date NULL,
        [EndOfLifeDate] date NULL,
        [VendorName] nvarchar(150) NULL,
        [InvoiceNumber] nvarchar(80) NULL,
        [InvoiceFileId] bigint NULL,
        [PoNumber] nvarchar(80) NULL,
        [PurchaseDate] date NULL,
        [PurchaseCost] decimal(18,2) NULL,
        [CurrencyCode] char(3) NULL,
        [WarrantyStartDate] date NULL,
        [WarrantyExpiryDate] date NULL,
        [AssetStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_ast_Asset_AssetStatus] DEFAULT (N'Available') CONSTRAINT [CK_ast_Asset_AssetStatus] CHECK ([AssetStatus] IN (N'Available', N'Reserved', N'Allocated', N'Under Maintenance', N'Damaged', N'Lost', N'Disposed')),
        [AssetCondition] nvarchar(30) NOT NULL CONSTRAINT [DF_ast_Asset_AssetCondition] DEFAULT (N'New'),
        [BranchId] bigint NULL,
        [Remarks] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ast_Asset_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ast_Asset_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ast_Asset_AssetCode' AND object_id = OBJECT_ID(N'ast.Asset'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ast_Asset_AssetCode] ON [ast].[Asset] ([CompanyId], [AssetCode]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_Asset_AssetCategoryId_AssetStatus' AND object_id = OBJECT_ID(N'ast.Asset'))
    CREATE NONCLUSTERED INDEX [IX_ast_Asset_AssetCategoryId_AssetStatus] ON [ast].[Asset] ([CompanyId], [AssetCategoryId], [AssetStatus]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_Asset_SerialNumber' AND object_id = OBJECT_ID(N'ast.Asset'))
    CREATE NONCLUSTERED INDEX [IX_ast_Asset_SerialNumber] ON [ast].[Asset] ([CompanyId], [SerialNumber]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_Asset_InvoiceFileId' AND object_id = OBJECT_ID(N'ast.Asset'))
    CREATE NONCLUSTERED INDEX [IX_ast_Asset_InvoiceFileId] ON [ast].[Asset] ([InvoiceFileId]) WHERE [InvoiceFileId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_Asset_BranchId' AND object_id = OBJECT_ID(N'ast.Asset'))
    CREATE NONCLUSTERED INDEX [IX_ast_Asset_BranchId] ON [ast].[Asset] ([BranchId]) WHERE [BranchId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ast_Asset_PublicId' AND object_id = OBJECT_ID(N'ast.Asset'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ast_Asset_PublicId] ON [ast].[Asset] ([PublicId]);
GO

-- ast.AssetLicense: Software license details (1:1).
IF OBJECT_ID(N'ast.AssetLicense', N'U') IS NULL
BEGIN
    CREATE TABLE [ast].[AssetLicense] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ast_AssetLicense] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ast_AssetLicense_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [AssetId] bigint NOT NULL,
        [LicenseType] nvarchar(40) NULL,
        [LicenseKeyEncrypted] nvarchar(1000) NULL,
        [Seats] int NULL,
        [StartDate] date NULL,
        [ExpiryDate] date NULL,
        [Vendor] nvarchar(150) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ast_AssetLicense_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ast_AssetLicense_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ast_AssetLicense_AssetId' AND object_id = OBJECT_ID(N'ast.AssetLicense'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ast_AssetLicense_AssetId] ON [ast].[AssetLicense] ([CompanyId], [AssetId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ast_AssetLicense_PublicId' AND object_id = OBJECT_ID(N'ast.AssetLicense'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ast_AssetLicense_PublicId] ON [ast].[AssetLicense] ([PublicId]);
GO

-- ast.AssetDisposal: Disposal record (1:1).
IF OBJECT_ID(N'ast.AssetDisposal', N'U') IS NULL
BEGIN
    CREATE TABLE [ast].[AssetDisposal] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ast_AssetDisposal] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ast_AssetDisposal_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [AssetId] bigint NOT NULL,
        [DisposalDate] date NOT NULL,
        [DisposalMethod] nvarchar(50) NULL,
        [DisposalValue] decimal(18,2) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ast_AssetDisposal_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ast_AssetDisposal_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ast_AssetDisposal_AssetId' AND object_id = OBJECT_ID(N'ast.AssetDisposal'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ast_AssetDisposal_AssetId] ON [ast].[AssetDisposal] ([CompanyId], [AssetId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ast_AssetDisposal_PublicId' AND object_id = OBJECT_ID(N'ast.AssetDisposal'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ast_AssetDisposal_PublicId] ON [ast].[AssetDisposal] ([PublicId]);
GO

-- ast.AssetRequest: Asset request.
IF OBJECT_ID(N'ast.AssetRequest', N'U') IS NULL
BEGIN
    CREATE TABLE [ast].[AssetRequest] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ast_AssetRequest] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ast_AssetRequest_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [RequestNumber] nvarchar(30) NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [RequestSource] nvarchar(30) NOT NULL CONSTRAINT [DF_ast_AssetRequest_RequestSource] DEFAULT (N'Self') CONSTRAINT [CK_ast_AssetRequest_RequestSource] CHECK ([RequestSource] IN (N'Self', N'HR Onboarding', N'Manager')),
        [RequestedByUserId] bigint NULL,
        [RequestedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ast_AssetRequest_RequestedDate] DEFAULT (SYSUTCDATETIME()),
        [RequiredDate] date NULL,
        [ReportingManagerId] bigint NULL,
        [RequestStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_ast_AssetRequest_RequestStatus] DEFAULT (N'Draft') CONSTRAINT [CK_ast_AssetRequest_RequestStatus] CHECK ([RequestStatus] IN (N'Draft', N'Submitted', N'Pending Approval', N'Approved', N'Rejected', N'Partially Allocated', N'Fully Allocated', N'Cancelled')),
        [ApprovalRequestId] bigint NULL,
        [ApprovedByUserId] bigint NULL,
        [ApprovedDate] datetime2(3) NULL,
        [RejectionReason] nvarchar(1000) NULL,
        [Remarks] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ast_AssetRequest_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ast_AssetRequest_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ast_AssetRequest_RequestNumber' AND object_id = OBJECT_ID(N'ast.AssetRequest'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ast_AssetRequest_RequestNumber] ON [ast].[AssetRequest] ([CompanyId], [RequestNumber]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_AssetRequest_EmployeeId' AND object_id = OBJECT_ID(N'ast.AssetRequest'))
    CREATE NONCLUSTERED INDEX [IX_ast_AssetRequest_EmployeeId] ON [ast].[AssetRequest] ([CompanyId], [EmployeeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_AssetRequest_RequestStatus' AND object_id = OBJECT_ID(N'ast.AssetRequest'))
    CREATE NONCLUSTERED INDEX [IX_ast_AssetRequest_RequestStatus] ON [ast].[AssetRequest] ([CompanyId], [RequestStatus]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_AssetRequest_RequestedByUserId' AND object_id = OBJECT_ID(N'ast.AssetRequest'))
    CREATE NONCLUSTERED INDEX [IX_ast_AssetRequest_RequestedByUserId] ON [ast].[AssetRequest] ([RequestedByUserId]) WHERE [RequestedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_AssetRequest_ReportingManagerId' AND object_id = OBJECT_ID(N'ast.AssetRequest'))
    CREATE NONCLUSTERED INDEX [IX_ast_AssetRequest_ReportingManagerId] ON [ast].[AssetRequest] ([ReportingManagerId]) WHERE [ReportingManagerId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_AssetRequest_ApprovalRequestId' AND object_id = OBJECT_ID(N'ast.AssetRequest'))
    CREATE NONCLUSTERED INDEX [IX_ast_AssetRequest_ApprovalRequestId] ON [ast].[AssetRequest] ([ApprovalRequestId]) WHERE [ApprovalRequestId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_AssetRequest_ApprovedByUserId' AND object_id = OBJECT_ID(N'ast.AssetRequest'))
    CREATE NONCLUSTERED INDEX [IX_ast_AssetRequest_ApprovedByUserId] ON [ast].[AssetRequest] ([ApprovedByUserId]) WHERE [ApprovedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ast_AssetRequest_PublicId' AND object_id = OBJECT_ID(N'ast.AssetRequest'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ast_AssetRequest_PublicId] ON [ast].[AssetRequest] ([PublicId]);
GO

-- ast.AssetRequestItem: Requested categories and quantities.
IF OBJECT_ID(N'ast.AssetRequestItem', N'U') IS NULL
BEGIN
    CREATE TABLE [ast].[AssetRequestItem] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ast_AssetRequestItem] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ast_AssetRequestItem_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [AssetRequestId] bigint NOT NULL,
        [AssetCategoryId] bigint NOT NULL,
        [RequestedQuantity] int NOT NULL CONSTRAINT [DF_ast_AssetRequestItem_RequestedQuantity] DEFAULT (1),
        [ApprovedQuantity] int NOT NULL CONSTRAINT [DF_ast_AssetRequestItem_ApprovedQuantity] DEFAULT (0),
        [AllocatedQuantity] int NOT NULL CONSTRAINT [DF_ast_AssetRequestItem_AllocatedQuantity] DEFAULT (0),
        [FulfilmentStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_ast_AssetRequestItem_FulfilmentStatus] DEFAULT (N'Pending') CONSTRAINT [CK_ast_AssetRequestItem_FulfilmentStatus] CHECK ([FulfilmentStatus] IN (N'Pending', N'Awaiting Stock', N'Ready to Allocate', N'Partially Allocated', N'Allocated', N'Cancelled')),
        [ExpectedAvailabilityDate] date NULL,
        [LastFollowUpDate] datetime2(3) NULL,
        [FollowUpRemarks] nvarchar(1000) NULL,
        [Purpose] nvarchar(500) NULL,
        [Remarks] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ast_AssetRequestItem_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ast_AssetRequestItem_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_AssetRequestItem_AssetRequestId' AND object_id = OBJECT_ID(N'ast.AssetRequestItem'))
    CREATE NONCLUSTERED INDEX [IX_ast_AssetRequestItem_AssetRequestId] ON [ast].[AssetRequestItem] ([AssetRequestId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_AssetRequestItem_AssetCategoryId' AND object_id = OBJECT_ID(N'ast.AssetRequestItem'))
    CREATE NONCLUSTERED INDEX [IX_ast_AssetRequestItem_AssetCategoryId] ON [ast].[AssetRequestItem] ([AssetCategoryId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ast_AssetRequestItem_PublicId' AND object_id = OBJECT_ID(N'ast.AssetRequestItem'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ast_AssetRequestItem_PublicId] ON [ast].[AssetRequestItem] ([PublicId]);
GO

-- ast.AssetRequestHistory: Request audit trail.
IF OBJECT_ID(N'ast.AssetRequestHistory', N'U') IS NULL
BEGIN
    CREATE TABLE [ast].[AssetRequestHistory] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ast_AssetRequestHistory] PRIMARY KEY,
        [CompanyId] bigint NOT NULL,
        [AssetRequestId] bigint NOT NULL,
        [Action] nvarchar(100) NOT NULL,
        [PreviousStatus] nvarchar(30) NULL,
        [NewStatus] nvarchar(30) NULL,
        [ProcessedByUserId] bigint NULL,
        [Remarks] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ast_AssetRequestHistory_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_AssetRequestHistory_AssetRequestId_CreatedDate' AND object_id = OBJECT_ID(N'ast.AssetRequestHistory'))
    CREATE NONCLUSTERED INDEX [IX_ast_AssetRequestHistory_AssetRequestId_CreatedDate] ON [ast].[AssetRequestHistory] ([CompanyId], [AssetRequestId], [CreatedDate]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_AssetRequestHistory_ProcessedByUserId' AND object_id = OBJECT_ID(N'ast.AssetRequestHistory'))
    CREATE NONCLUSTERED INDEX [IX_ast_AssetRequestHistory_ProcessedByUserId] ON [ast].[AssetRequestHistory] ([ProcessedByUserId]) WHERE [ProcessedByUserId] IS NOT NULL;
GO

-- ast.AssetAllocation: Who holds which asset.
IF OBJECT_ID(N'ast.AssetAllocation', N'U') IS NULL
BEGIN
    CREATE TABLE [ast].[AssetAllocation] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ast_AssetAllocation] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ast_AssetAllocation_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [AssetId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [AssetRequestItemId] bigint NULL,
        [AllocatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ast_AssetAllocation_AllocatedDate] DEFAULT (SYSUTCDATETIME()),
        [ExpectedReturnDate] date NULL,
        [ActualReturnDate] datetime2(3) NULL,
        [ConditionAtAllocation] nvarchar(30) NOT NULL CONSTRAINT [DF_ast_AssetAllocation_ConditionAtAllocation] DEFAULT (N'Good'),
        [ConditionAtReturn] nvarchar(30) NULL,
        [AllocationStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_ast_AssetAllocation_AllocationStatus] DEFAULT (N'PendingAcknowledgement') CONSTRAINT [CK_ast_AssetAllocation_AllocationStatus] CHECK ([AllocationStatus] IN (N'PendingAcknowledgement', N'Allocated', N'ReturnRequested', N'ReturnApproved', N'Returned', N'Transferred', N'TransferredOut', N'Cancelled')),
        [IsCurrent] bit NOT NULL CONSTRAINT [DF_ast_AssetAllocation_IsCurrent] DEFAULT (1),
        [AllocatedByUserId] bigint NULL,
        [EmployeeAcknowledged] bit NOT NULL CONSTRAINT [DF_ast_AssetAllocation_EmployeeAcknowledged] DEFAULT (0),
        [AcknowledgedDate] datetime2(3) NULL,
        [AcknowledgementIp] nvarchar(60) NULL,
        [AcknowledgementText] nvarchar(2000) NULL,
        [ReturnRequestDate] datetime2(3) NULL,
        [ReturnRequestReason] nvarchar(1000) NULL,
        [ReturnApprovedByUserId] bigint NULL,
        [ReturnApprovedDate] datetime2(3) NULL,
        [ReturnRejectionReason] nvarchar(1000) NULL,
        [RecoveryCost] decimal(18,2) NULL,
        [Remarks] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ast_AssetAllocation_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ast_AssetAllocation_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_AssetAllocation_EmployeeId_IsCurrent' AND object_id = OBJECT_ID(N'ast.AssetAllocation'))
    CREATE NONCLUSTERED INDEX [IX_ast_AssetAllocation_EmployeeId_IsCurrent] ON [ast].[AssetAllocation] ([CompanyId], [EmployeeId], [IsCurrent]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_AssetAllocation_AssetId_IsCurrent' AND object_id = OBJECT_ID(N'ast.AssetAllocation'))
    CREATE NONCLUSTERED INDEX [IX_ast_AssetAllocation_AssetId_IsCurrent] ON [ast].[AssetAllocation] ([CompanyId], [AssetId], [IsCurrent]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_AssetAllocation_AssetRequestItemId' AND object_id = OBJECT_ID(N'ast.AssetAllocation'))
    CREATE NONCLUSTERED INDEX [IX_ast_AssetAllocation_AssetRequestItemId] ON [ast].[AssetAllocation] ([AssetRequestItemId]) WHERE [AssetRequestItemId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_AssetAllocation_AllocatedByUserId' AND object_id = OBJECT_ID(N'ast.AssetAllocation'))
    CREATE NONCLUSTERED INDEX [IX_ast_AssetAllocation_AllocatedByUserId] ON [ast].[AssetAllocation] ([AllocatedByUserId]) WHERE [AllocatedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_AssetAllocation_ReturnApprovedByUserId' AND object_id = OBJECT_ID(N'ast.AssetAllocation'))
    CREATE NONCLUSTERED INDEX [IX_ast_AssetAllocation_ReturnApprovedByUserId] ON [ast].[AssetAllocation] ([ReturnApprovedByUserId]) WHERE [ReturnApprovedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ast_AssetAllocation_PublicId' AND object_id = OBJECT_ID(N'ast.AssetAllocation'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ast_AssetAllocation_PublicId] ON [ast].[AssetAllocation] ([PublicId]);
GO

-- ast.AssetReturn: Return inspection.
IF OBJECT_ID(N'ast.AssetReturn', N'U') IS NULL
BEGIN
    CREATE TABLE [ast].[AssetReturn] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ast_AssetReturn] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ast_AssetReturn_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [AssetAllocationId] bigint NOT NULL,
        [ReturnDate] datetime2(3) NOT NULL CONSTRAINT [DF_ast_AssetReturn_ReturnDate] DEFAULT (SYSUTCDATETIME()),
        [ReceivedByUserId] bigint NULL,
        [ConditionAtReturn] nvarchar(30) NOT NULL,
        [ReturnStatus] nvarchar(30) NOT NULL,
        [DamageDescription] nvarchar(1000) NULL,
        [RecoveryCost] decimal(18,2) NULL,
        [SendForMaintenance] bit NOT NULL CONSTRAINT [DF_ast_AssetReturn_SendForMaintenance] DEFAULT (0),
        [Remarks] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ast_AssetReturn_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ast_AssetReturn_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_AssetReturn_AssetAllocationId' AND object_id = OBJECT_ID(N'ast.AssetReturn'))
    CREATE NONCLUSTERED INDEX [IX_ast_AssetReturn_AssetAllocationId] ON [ast].[AssetReturn] ([AssetAllocationId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_AssetReturn_ReceivedByUserId' AND object_id = OBJECT_ID(N'ast.AssetReturn'))
    CREATE NONCLUSTERED INDEX [IX_ast_AssetReturn_ReceivedByUserId] ON [ast].[AssetReturn] ([ReceivedByUserId]) WHERE [ReceivedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ast_AssetReturn_PublicId' AND object_id = OBJECT_ID(N'ast.AssetReturn'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ast_AssetReturn_PublicId] ON [ast].[AssetReturn] ([PublicId]);
GO

-- ast.AssetTransfer: Employee to employee transfer.
IF OBJECT_ID(N'ast.AssetTransfer', N'U') IS NULL
BEGIN
    CREATE TABLE [ast].[AssetTransfer] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ast_AssetTransfer] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ast_AssetTransfer_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [AssetId] bigint NOT NULL,
        [FromEmployeeId] bigint NULL,
        [ToEmployeeId] bigint NOT NULL,
        [TransferDate] date NOT NULL,
        [Reason] nvarchar(1000) NOT NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_ast_AssetTransfer_Status] DEFAULT (N'Completed'),
        [ApprovedByUserId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ast_AssetTransfer_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ast_AssetTransfer_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_AssetTransfer_AssetId' AND object_id = OBJECT_ID(N'ast.AssetTransfer'))
    CREATE NONCLUSTERED INDEX [IX_ast_AssetTransfer_AssetId] ON [ast].[AssetTransfer] ([AssetId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_AssetTransfer_FromEmployeeId' AND object_id = OBJECT_ID(N'ast.AssetTransfer'))
    CREATE NONCLUSTERED INDEX [IX_ast_AssetTransfer_FromEmployeeId] ON [ast].[AssetTransfer] ([FromEmployeeId]) WHERE [FromEmployeeId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_AssetTransfer_ToEmployeeId' AND object_id = OBJECT_ID(N'ast.AssetTransfer'))
    CREATE NONCLUSTERED INDEX [IX_ast_AssetTransfer_ToEmployeeId] ON [ast].[AssetTransfer] ([ToEmployeeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_AssetTransfer_ApprovedByUserId' AND object_id = OBJECT_ID(N'ast.AssetTransfer'))
    CREATE NONCLUSTERED INDEX [IX_ast_AssetTransfer_ApprovedByUserId] ON [ast].[AssetTransfer] ([ApprovedByUserId]) WHERE [ApprovedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ast_AssetTransfer_PublicId' AND object_id = OBJECT_ID(N'ast.AssetTransfer'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ast_AssetTransfer_PublicId] ON [ast].[AssetTransfer] ([PublicId]);
GO

-- ast.AssetHistory: Asset audit trail.
IF OBJECT_ID(N'ast.AssetHistory', N'U') IS NULL
BEGIN
    CREATE TABLE [ast].[AssetHistory] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ast_AssetHistory] PRIMARY KEY,
        [CompanyId] bigint NOT NULL,
        [AssetId] bigint NOT NULL,
        [ActionDate] datetime2(3) NOT NULL CONSTRAINT [DF_ast_AssetHistory_ActionDate] DEFAULT (SYSUTCDATETIME()),
        [Action] nvarchar(100) NOT NULL,
        [PreviousStatus] nvarchar(30) NULL,
        [NewStatus] nvarchar(30) NULL,
        [PreviousEmployeeId] bigint NULL,
        [NewEmployeeId] bigint NULL,
        [ProcessedByUserId] bigint NULL,
        [Condition] nvarchar(30) NULL,
        [Remarks] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ast_AssetHistory_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_AssetHistory_AssetId_ActionDate' AND object_id = OBJECT_ID(N'ast.AssetHistory'))
    CREATE NONCLUSTERED INDEX [IX_ast_AssetHistory_AssetId_ActionDate] ON [ast].[AssetHistory] ([CompanyId], [AssetId], [ActionDate]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_AssetHistory_PreviousEmployeeId' AND object_id = OBJECT_ID(N'ast.AssetHistory'))
    CREATE NONCLUSTERED INDEX [IX_ast_AssetHistory_PreviousEmployeeId] ON [ast].[AssetHistory] ([PreviousEmployeeId]) WHERE [PreviousEmployeeId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_AssetHistory_NewEmployeeId' AND object_id = OBJECT_ID(N'ast.AssetHistory'))
    CREATE NONCLUSTERED INDEX [IX_ast_AssetHistory_NewEmployeeId] ON [ast].[AssetHistory] ([NewEmployeeId]) WHERE [NewEmployeeId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_AssetHistory_ProcessedByUserId' AND object_id = OBJECT_ID(N'ast.AssetHistory'))
    CREATE NONCLUSTERED INDEX [IX_ast_AssetHistory_ProcessedByUserId] ON [ast].[AssetHistory] ([ProcessedByUserId]) WHERE [ProcessedByUserId] IS NOT NULL;
GO

-- ast.AssetMaintenanceRequest: Maintenance tickets.
IF OBJECT_ID(N'ast.AssetMaintenanceRequest', N'U') IS NULL
BEGIN
    CREATE TABLE [ast].[AssetMaintenanceRequest] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ast_AssetMaintenanceRequest] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ast_AssetMaintenanceRequest_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [AssetId] bigint NOT NULL,
        [ReportedByEmployeeId] bigint NULL,
        [ReportedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ast_AssetMaintenanceRequest_ReportedDate] DEFAULT (SYSUTCDATETIME()),
        [Description] nvarchar(1000) NOT NULL,
        [MaintenanceStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_ast_AssetMaintenanceRequest_MaintenanceStatus] DEFAULT (N'Open'),
        [Cost] decimal(18,2) NULL,
        [CompletedDate] datetime2(3) NULL,
        [Remarks] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ast_AssetMaintenanceRequest_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ast_AssetMaintenanceRequest_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_AssetMaintenanceRequest_AssetId' AND object_id = OBJECT_ID(N'ast.AssetMaintenanceRequest'))
    CREATE NONCLUSTERED INDEX [IX_ast_AssetMaintenanceRequest_AssetId] ON [ast].[AssetMaintenanceRequest] ([CompanyId], [AssetId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_AssetMaintenanceRequest_MaintenanceStatus' AND object_id = OBJECT_ID(N'ast.AssetMaintenanceRequest'))
    CREATE NONCLUSTERED INDEX [IX_ast_AssetMaintenanceRequest_MaintenanceStatus] ON [ast].[AssetMaintenanceRequest] ([CompanyId], [MaintenanceStatus]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ast_AssetMaintenanceRequest_ReportedByEmployeeId' AND object_id = OBJECT_ID(N'ast.AssetMaintenanceRequest'))
    CREATE NONCLUSTERED INDEX [IX_ast_AssetMaintenanceRequest_ReportedByEmployeeId] ON [ast].[AssetMaintenanceRequest] ([ReportedByEmployeeId]) WHERE [ReportedByEmployeeId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ast_AssetMaintenanceRequest_PublicId' AND object_id = OBJECT_ID(N'ast.AssetMaintenanceRequest'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ast_AssetMaintenanceRequest_PublicId] ON [ast].[AssetMaintenanceRequest] ([PublicId]);
GO

