SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET NOCOUNT ON;
GO

-- Module: Expense & Travel (schema [exp])
-- Generated from tools/db/spec_*.py - do not edit by hand.

-- exp.ExpenseCategory: Expense categories.
IF OBJECT_ID(N'exp.ExpenseCategory', N'U') IS NULL
BEGIN
    CREATE TABLE [exp].[ExpenseCategory] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_exp_ExpenseCategory] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_exp_ExpenseCategory_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Code] nvarchar(30) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [MonthlyLimit] decimal(18,2) NOT NULL CONSTRAINT [DF_exp_ExpenseCategory_MonthlyLimit] DEFAULT (0),
        [ReceiptThreshold] decimal(18,2) NOT NULL CONSTRAINT [DF_exp_ExpenseCategory_ReceiptThreshold] DEFAULT (500),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_exp_ExpenseCategory_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_exp_ExpenseCategory_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_exp_ExpenseCategory_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_exp_ExpenseCategory_Code' AND object_id = OBJECT_ID(N'exp.ExpenseCategory'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_exp_ExpenseCategory_Code] ON [exp].[ExpenseCategory] ([CompanyId], [Code]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_exp_ExpenseCategory_PublicId' AND object_id = OBJECT_ID(N'exp.ExpenseCategory'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_exp_ExpenseCategory_PublicId] ON [exp].[ExpenseCategory] ([PublicId]);
GO

-- exp.ExpenseCategoryDesignation: Eligible designations (replaces comma separated column).
IF OBJECT_ID(N'exp.ExpenseCategoryDesignation', N'U') IS NULL
BEGIN
    CREATE TABLE [exp].[ExpenseCategoryDesignation] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_exp_ExpenseCategoryDesignation] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_exp_ExpenseCategoryDesignation_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [ExpenseCategoryId] bigint NOT NULL,
        [DesignationId] bigint NOT NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_exp_ExpenseCategoryDesignation_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_exp_ExpenseCategoryDesignation_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_exp_ExpenseCategoryDesignation_ExpenseCategoryId_DesignationId' AND object_id = OBJECT_ID(N'exp.ExpenseCategoryDesignation'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_exp_ExpenseCategoryDesignation_ExpenseCategoryId_DesignationId] ON [exp].[ExpenseCategoryDesignation] ([CompanyId], [ExpenseCategoryId], [DesignationId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_exp_ExpenseCategoryDesignation_DesignationId' AND object_id = OBJECT_ID(N'exp.ExpenseCategoryDesignation'))
    CREATE NONCLUSTERED INDEX [IX_exp_ExpenseCategoryDesignation_DesignationId] ON [exp].[ExpenseCategoryDesignation] ([DesignationId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_exp_ExpenseCategoryDesignation_PublicId' AND object_id = OBJECT_ID(N'exp.ExpenseCategoryDesignation'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_exp_ExpenseCategoryDesignation_PublicId] ON [exp].[ExpenseCategoryDesignation] ([PublicId]);
GO

-- exp.ExpenseClaim: Expense claims.
IF OBJECT_ID(N'exp.ExpenseClaim', N'U') IS NULL
BEGIN
    CREATE TABLE [exp].[ExpenseClaim] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_exp_ExpenseClaim] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_exp_ExpenseClaim_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [ClaimNumber] nvarchar(40) NOT NULL,
        [ExpenseDate] date NOT NULL,
        [ExpenseCategoryId] bigint NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [CurrencyCode] char(3) NOT NULL CONSTRAINT [DF_exp_ExpenseClaim_CurrencyCode] DEFAULT (N'INR'),
        [Description] nvarchar(1000) NULL,
        [ReceiptFileId] bigint NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_exp_ExpenseClaim_Status] DEFAULT (N'Pending'),
        [ApprovedAmount] decimal(18,2) NULL,
        [ApprovalRequestId] bigint NULL,
        [ApprovedByUserId] bigint NULL,
        [ApprovedDate] datetime2(3) NULL,
        [RejectionReason] nvarchar(1000) NULL,
        [ReimbursedDate] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_exp_ExpenseClaim_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_exp_ExpenseClaim_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_exp_ExpenseClaim_ClaimNumber' AND object_id = OBJECT_ID(N'exp.ExpenseClaim'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_exp_ExpenseClaim_ClaimNumber] ON [exp].[ExpenseClaim] ([CompanyId], [ClaimNumber]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_exp_ExpenseClaim_EmployeeId_ExpenseDate' AND object_id = OBJECT_ID(N'exp.ExpenseClaim'))
    CREATE NONCLUSTERED INDEX [IX_exp_ExpenseClaim_EmployeeId_ExpenseDate] ON [exp].[ExpenseClaim] ([CompanyId], [EmployeeId], [ExpenseDate]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_exp_ExpenseClaim_Status' AND object_id = OBJECT_ID(N'exp.ExpenseClaim'))
    CREATE NONCLUSTERED INDEX [IX_exp_ExpenseClaim_Status] ON [exp].[ExpenseClaim] ([CompanyId], [Status]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_exp_ExpenseClaim_ExpenseCategoryId' AND object_id = OBJECT_ID(N'exp.ExpenseClaim'))
    CREATE NONCLUSTERED INDEX [IX_exp_ExpenseClaim_ExpenseCategoryId] ON [exp].[ExpenseClaim] ([ExpenseCategoryId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_exp_ExpenseClaim_ReceiptFileId' AND object_id = OBJECT_ID(N'exp.ExpenseClaim'))
    CREATE NONCLUSTERED INDEX [IX_exp_ExpenseClaim_ReceiptFileId] ON [exp].[ExpenseClaim] ([ReceiptFileId]) WHERE [ReceiptFileId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_exp_ExpenseClaim_ApprovalRequestId' AND object_id = OBJECT_ID(N'exp.ExpenseClaim'))
    CREATE NONCLUSTERED INDEX [IX_exp_ExpenseClaim_ApprovalRequestId] ON [exp].[ExpenseClaim] ([ApprovalRequestId]) WHERE [ApprovalRequestId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_exp_ExpenseClaim_ApprovedByUserId' AND object_id = OBJECT_ID(N'exp.ExpenseClaim'))
    CREATE NONCLUSTERED INDEX [IX_exp_ExpenseClaim_ApprovedByUserId] ON [exp].[ExpenseClaim] ([ApprovedByUserId]) WHERE [ApprovedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_exp_ExpenseClaim_PublicId' AND object_id = OBJECT_ID(N'exp.ExpenseClaim'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_exp_ExpenseClaim_PublicId] ON [exp].[ExpenseClaim] ([PublicId]);
GO

-- exp.TravelRequest: Travel requests.
IF OBJECT_ID(N'exp.TravelRequest', N'U') IS NULL
BEGIN
    CREATE TABLE [exp].[TravelRequest] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_exp_TravelRequest] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_exp_TravelRequest_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [Destination] nvarchar(200) NOT NULL,
        [Purpose] nvarchar(1000) NOT NULL,
        [TravelMode] nvarchar(30) NOT NULL,
        [StartDate] date NOT NULL,
        [EndDate] date NOT NULL,
        [EstimatedCost] decimal(18,2) NULL,
        [ApprovedAmount] decimal(18,2) NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_exp_TravelRequest_Status] DEFAULT (N'Pending'),
        [ApprovalRequestId] bigint NULL,
        [ApprovedByUserId] bigint NULL,
        [ApprovedDate] datetime2(3) NULL,
        [RejectionReason] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_exp_TravelRequest_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_exp_TravelRequest_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [CK_exp_TravelRequest_Dates] CHECK ([EndDate] >= [StartDate])
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_exp_TravelRequest_EmployeeId_StartDate' AND object_id = OBJECT_ID(N'exp.TravelRequest'))
    CREATE NONCLUSTERED INDEX [IX_exp_TravelRequest_EmployeeId_StartDate] ON [exp].[TravelRequest] ([CompanyId], [EmployeeId], [StartDate]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_exp_TravelRequest_ApprovalRequestId' AND object_id = OBJECT_ID(N'exp.TravelRequest'))
    CREATE NONCLUSTERED INDEX [IX_exp_TravelRequest_ApprovalRequestId] ON [exp].[TravelRequest] ([ApprovalRequestId]) WHERE [ApprovalRequestId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_exp_TravelRequest_ApprovedByUserId' AND object_id = OBJECT_ID(N'exp.TravelRequest'))
    CREATE NONCLUSTERED INDEX [IX_exp_TravelRequest_ApprovedByUserId] ON [exp].[TravelRequest] ([ApprovedByUserId]) WHERE [ApprovedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_exp_TravelRequest_PublicId' AND object_id = OBJECT_ID(N'exp.TravelRequest'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_exp_TravelRequest_PublicId] ON [exp].[TravelRequest] ([PublicId]);
GO

