SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET NOCOUNT ON;
GO

-- Module: Offboarding & Exit (schema [ofb])
-- Generated from tools/db/spec_*.py - do not edit by hand.

-- ofb.OffboardingNoticePolicy: Notice period per separation type.
IF OBJECT_ID(N'ofb.OffboardingNoticePolicy', N'U') IS NULL
BEGIN
    CREATE TABLE [ofb].[OffboardingNoticePolicy] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ofb_OffboardingNoticePolicy] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ofb_OffboardingNoticePolicy_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [SeparationType] nvarchar(40) NOT NULL,
        [NoticeDays] int NOT NULL CONSTRAINT [DF_ofb_OffboardingNoticePolicy_NoticeDays] DEFAULT (30),
        [RequiresManagerReview] bit NOT NULL CONSTRAINT [DF_ofb_OffboardingNoticePolicy_RequiresManagerReview] DEFAULT (1),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ofb_OffboardingNoticePolicy_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ofb_OffboardingNoticePolicy_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_ofb_OffboardingNoticePolicy_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_OffboardingNoticePolicy_SeparationType' AND object_id = OBJECT_ID(N'ofb.OffboardingNoticePolicy'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_OffboardingNoticePolicy_SeparationType] ON [ofb].[OffboardingNoticePolicy] ([CompanyId], [SeparationType]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_OffboardingNoticePolicy_PublicId' AND object_id = OBJECT_ID(N'ofb.OffboardingNoticePolicy'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_OffboardingNoticePolicy_PublicId] ON [ofb].[OffboardingNoticePolicy] ([PublicId]);
GO

-- ofb.Offboarding: Single exit case. Merges legacy Resignation, ExitProcess and Offboarding; handover and interview moved to child tables.
IF OBJECT_ID(N'ofb.Offboarding', N'U') IS NULL
BEGIN
    CREATE TABLE [ofb].[Offboarding] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ofb_Offboarding] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ofb_Offboarding_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [CaseNumber] nvarchar(40) NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [SeparationType] nvarchar(40) NOT NULL CONSTRAINT [DF_ofb_Offboarding_SeparationType] DEFAULT (N'Resignation'),
        [InitiationType] nvarchar(40) NULL,
        [Status] nvarchar(40) NOT NULL CONSTRAINT [DF_ofb_Offboarding_Status] DEFAULT (N'Draft'),
        [PreviousStatus] nvarchar(40) NULL,
        [ResignationDate] date NULL,
        [EffectiveDate] date NOT NULL,
        [NoticePeriodStartDate] date NULL,
        [NoticePeriodDays] int NULL,
        [ProposedLastWorkingDate] date NULL,
        [LastWorkingDate] date NULL,
        [Reason] nvarchar(1000) NULL,
        [OtherReason] nvarchar(500) NULL,
        [Details] nvarchar(2000) NULL,
        [PersonalEmail] nvarchar(256) NULL,
        [PersonalMobile] nvarchar(40) NULL,
        [PersonalEmailVerified] bit NOT NULL CONSTRAINT [DF_ofb_Offboarding_PersonalEmailVerified] DEFAULT (0),
        [PersonalEmailVerifiedAt] datetime2(3) NULL,
        [ExitFormJson] nvarchar(max) NULL CONSTRAINT [CK_ofb_Offboarding_ExitFormJson_Json] CHECK ([ExitFormJson] IS NULL OR ISJSON([ExitFormJson]) = 1),
        [ManagerReviewedByUserId] bigint NULL,
        [ManagerReviewedDate] datetime2(3) NULL,
        [ManagerRemarks] nvarchar(1000) NULL,
        [ClarificationRemarks] nvarchar(1000) NULL,
        [ApprovalRequestId] bigint NULL,
        [ApprovedByUserId] bigint NULL,
        [ApprovedDate] datetime2(3) NULL,
        [ApprovalRemarks] nvarchar(1000) NULL,
        [HoldReason] nvarchar(1000) NULL,
        [CancelReason] nvarchar(1000) NULL,
        [CancelledDate] datetime2(3) NULL,
        [ChecklistTriggeredAt] datetime2(3) NULL,
        [RehireEligible] bit NULL,
        [RelievingLetterGenerated] bit NOT NULL CONSTRAINT [DF_ofb_Offboarding_RelievingLetterGenerated] DEFAULT (0),
        [ExperienceLetterGenerated] bit NOT NULL CONSTRAINT [DF_ofb_Offboarding_ExperienceLetterGenerated] DEFAULT (0),
        [AccountDeactivated] bit NOT NULL CONSTRAINT [DF_ofb_Offboarding_AccountDeactivated] DEFAULT (0),
        [AccountDeactivatedDate] datetime2(3) NULL,
        [CompletedDate] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ofb_Offboarding_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ofb_Offboarding_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_Offboarding_CaseNumber' AND object_id = OBJECT_ID(N'ofb.Offboarding'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_Offboarding_CaseNumber] ON [ofb].[Offboarding] ([CompanyId], [CaseNumber]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_Offboarding_EmployeeId' AND object_id = OBJECT_ID(N'ofb.Offboarding'))
    CREATE NONCLUSTERED INDEX [IX_ofb_Offboarding_EmployeeId] ON [ofb].[Offboarding] ([CompanyId], [EmployeeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_Offboarding_Status' AND object_id = OBJECT_ID(N'ofb.Offboarding'))
    CREATE NONCLUSTERED INDEX [IX_ofb_Offboarding_Status] ON [ofb].[Offboarding] ([CompanyId], [Status]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_Offboarding_ManagerReviewedByUserId' AND object_id = OBJECT_ID(N'ofb.Offboarding'))
    CREATE NONCLUSTERED INDEX [IX_ofb_Offboarding_ManagerReviewedByUserId] ON [ofb].[Offboarding] ([ManagerReviewedByUserId]) WHERE [ManagerReviewedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_Offboarding_ApprovalRequestId' AND object_id = OBJECT_ID(N'ofb.Offboarding'))
    CREATE NONCLUSTERED INDEX [IX_ofb_Offboarding_ApprovalRequestId] ON [ofb].[Offboarding] ([ApprovalRequestId]) WHERE [ApprovalRequestId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_Offboarding_ApprovedByUserId' AND object_id = OBJECT_ID(N'ofb.Offboarding'))
    CREATE NONCLUSTERED INDEX [IX_ofb_Offboarding_ApprovedByUserId] ON [ofb].[Offboarding] ([ApprovedByUserId]) WHERE [ApprovedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_Offboarding_PublicId' AND object_id = OBJECT_ID(N'ofb.Offboarding'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_Offboarding_PublicId] ON [ofb].[Offboarding] ([PublicId]);
GO

-- ofb.OffboardingAccessToken: One-time link token for the resigning employee (was Resignation.Token* columns).
IF OBJECT_ID(N'ofb.OffboardingAccessToken', N'U') IS NULL
BEGIN
    CREATE TABLE [ofb].[OffboardingAccessToken] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ofb_OffboardingAccessToken] PRIMARY KEY,
        [CompanyId] bigint NOT NULL,
        [OffboardingId] bigint NOT NULL,
        [TokenHash] nvarchar(128) NOT NULL,
        [ExpiresAt] datetime2(3) NOT NULL,
        [UsedAt] datetime2(3) NULL,
        [RevokedAt] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ofb_OffboardingAccessToken_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_OffboardingAccessToken_TokenHash' AND object_id = OBJECT_ID(N'ofb.OffboardingAccessToken'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_OffboardingAccessToken_TokenHash] ON [ofb].[OffboardingAccessToken] ([TokenHash]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_OffboardingAccessToken_OffboardingId' AND object_id = OBJECT_ID(N'ofb.OffboardingAccessToken'))
    CREATE NONCLUSTERED INDEX [IX_ofb_OffboardingAccessToken_OffboardingId] ON [ofb].[OffboardingAccessToken] ([OffboardingId]);
GO

-- ofb.ClearanceTask: Clearance tasks. Merges ObClearanceTask and ExitClearanceTask.
IF OBJECT_ID(N'ofb.ClearanceTask', N'U') IS NULL
BEGIN
    CREATE TABLE [ofb].[ClearanceTask] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ofb_ClearanceTask] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ofb_ClearanceTask_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [OffboardingId] bigint NOT NULL,
        [TaskType] nvarchar(20) NOT NULL,
        [TaskCode] nvarchar(60) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [DepartmentCode] nvarchar(50) NULL,
        [AssignedToUserId] bigint NULL,
        [Status] nvarchar(40) NOT NULL CONSTRAINT [DF_ofb_ClearanceTask_Status] DEFAULT (N'PENDING'),
        [IsMandatory] bit NOT NULL CONSTRAINT [DF_ofb_ClearanceTask_IsMandatory] DEFAULT (1),
        [ConfirmationReference] nvarchar(200) NULL,
        [Remarks] nvarchar(2000) NULL,
        [CompletedAt] datetime2(3) NULL,
        [CompletedByUserId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ofb_ClearanceTask_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ofb_ClearanceTask_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_ClearanceTask_OffboardingId_TaskCode' AND object_id = OBJECT_ID(N'ofb.ClearanceTask'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_ClearanceTask_OffboardingId_TaskCode] ON [ofb].[ClearanceTask] ([CompanyId], [OffboardingId], [TaskCode]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_ClearanceTask_AssignedToUserId' AND object_id = OBJECT_ID(N'ofb.ClearanceTask'))
    CREATE NONCLUSTERED INDEX [IX_ofb_ClearanceTask_AssignedToUserId] ON [ofb].[ClearanceTask] ([AssignedToUserId]) WHERE [AssignedToUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_ClearanceTask_CompletedByUserId' AND object_id = OBJECT_ID(N'ofb.ClearanceTask'))
    CREATE NONCLUSTERED INDEX [IX_ofb_ClearanceTask_CompletedByUserId] ON [ofb].[ClearanceTask] ([CompletedByUserId]) WHERE [CompletedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_ClearanceTask_PublicId' AND object_id = OBJECT_ID(N'ofb.ClearanceTask'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_ClearanceTask_PublicId] ON [ofb].[ClearanceTask] ([PublicId]);
GO

-- ofb.FullAndFinalSettlement: F&F settlement.
IF OBJECT_ID(N'ofb.FullAndFinalSettlement', N'U') IS NULL
BEGIN
    CREATE TABLE [ofb].[FullAndFinalSettlement] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ofb_FullAndFinalSettlement] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ofb_FullAndFinalSettlement_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [OffboardingId] bigint NOT NULL,
        [SettlementDate] date NOT NULL,
        [GrossAmount] decimal(18,2) NOT NULL CONSTRAINT [DF_ofb_FullAndFinalSettlement_GrossAmount] DEFAULT (0),
        [DeductionAmount] decimal(18,2) NOT NULL CONSTRAINT [DF_ofb_FullAndFinalSettlement_DeductionAmount] DEFAULT (0),
        [NetAmount] decimal(18,2) NOT NULL CONSTRAINT [DF_ofb_FullAndFinalSettlement_NetAmount] DEFAULT (0),
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_ofb_FullAndFinalSettlement_Status] DEFAULT (N'Draft'),
        [ProcessedDate] datetime2(3) NULL,
        [ProcessedByUserId] bigint NULL,
        [PaymentReference] nvarchar(100) NULL,
        [Remarks] nvarchar(1000) NULL,
        [LinesJson] nvarchar(max) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ofb_FullAndFinalSettlement_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ofb_FullAndFinalSettlement_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_FullAndFinalSettlement_OffboardingId' AND object_id = OBJECT_ID(N'ofb.FullAndFinalSettlement'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_FullAndFinalSettlement_OffboardingId] ON [ofb].[FullAndFinalSettlement] ([CompanyId], [OffboardingId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_FullAndFinalSettlement_ProcessedByUserId' AND object_id = OBJECT_ID(N'ofb.FullAndFinalSettlement'))
    CREATE NONCLUSTERED INDEX [IX_ofb_FullAndFinalSettlement_ProcessedByUserId] ON [ofb].[FullAndFinalSettlement] ([ProcessedByUserId]) WHERE [ProcessedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_FullAndFinalSettlement_PublicId' AND object_id = OBJECT_ID(N'ofb.FullAndFinalSettlement'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_FullAndFinalSettlement_PublicId] ON [ofb].[FullAndFinalSettlement] ([PublicId]);
GO

-- ofb.OffboardingDocument: Relieving / experience letters. Merges ExitDocument.
IF OBJECT_ID(N'ofb.OffboardingDocument', N'U') IS NULL
BEGIN
    CREATE TABLE [ofb].[OffboardingDocument] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ofb_OffboardingDocument] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ofb_OffboardingDocument_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [OffboardingId] bigint NOT NULL,
        [DocumentType] nvarchar(60) NOT NULL,
        [FileStorageId] bigint NOT NULL,
        [DocumentStatus] nvarchar(40) NOT NULL CONSTRAINT [DF_ofb_OffboardingDocument_DocumentStatus] DEFAULT (N'Uploaded'),
        [EmailStatus] nvarchar(40) NOT NULL CONSTRAINT [DF_ofb_OffboardingDocument_EmailStatus] DEFAULT (N'PENDING'),
        [SentTo] nvarchar(256) NULL,
        [SentDate] datetime2(3) NULL,
        [PublishedDate] datetime2(3) NULL,
        [UploadedByUserId] bigint NULL,
        [UploadedDate] datetime2(3) NULL,
        [Remarks] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ofb_OffboardingDocument_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ofb_OffboardingDocument_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_OffboardingDocument_OffboardingId_DocumentType' AND object_id = OBJECT_ID(N'ofb.OffboardingDocument'))
    CREATE NONCLUSTERED INDEX [IX_ofb_OffboardingDocument_OffboardingId_DocumentType] ON [ofb].[OffboardingDocument] ([CompanyId], [OffboardingId], [DocumentType]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_OffboardingDocument_FileStorageId' AND object_id = OBJECT_ID(N'ofb.OffboardingDocument'))
    CREATE NONCLUSTERED INDEX [IX_ofb_OffboardingDocument_FileStorageId] ON [ofb].[OffboardingDocument] ([FileStorageId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_OffboardingDocument_UploadedByUserId' AND object_id = OBJECT_ID(N'ofb.OffboardingDocument'))
    CREATE NONCLUSTERED INDEX [IX_ofb_OffboardingDocument_UploadedByUserId] ON [ofb].[OffboardingDocument] ([UploadedByUserId]) WHERE [UploadedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_OffboardingDocument_PublicId' AND object_id = OBJECT_ID(N'ofb.OffboardingDocument'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_OffboardingDocument_PublicId] ON [ofb].[OffboardingDocument] ([PublicId]);
GO

-- ofb.OffboardingDocumentEmailLog: Document e-mail attempts. Merges ExitDocumentEmailLog.
IF OBJECT_ID(N'ofb.OffboardingDocumentEmailLog', N'U') IS NULL
BEGIN
    CREATE TABLE [ofb].[OffboardingDocumentEmailLog] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ofb_OffboardingDocumentEmailLog] PRIMARY KEY,
        [CompanyId] bigint NOT NULL,
        [OffboardingId] bigint NOT NULL,
        [OffboardingDocumentId] bigint NULL,
        [DocumentType] nvarchar(60) NOT NULL,
        [RecipientEmail] nvarchar(256) NOT NULL,
        [Subject] nvarchar(300) NOT NULL,
        [Status] nvarchar(40) NOT NULL CONSTRAINT [DF_ofb_OffboardingDocumentEmailLog_Status] DEFAULT (N'PENDING'),
        [ErrorMessage] nvarchar(2000) NULL,
        [SentByUserId] bigint NULL,
        [SentDate] datetime2(3) NULL,
        [IsResend] bit NOT NULL CONSTRAINT [DF_ofb_OffboardingDocumentEmailLog_IsResend] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ofb_OffboardingDocumentEmailLog_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_OffboardingDocumentEmailLog_OffboardingId' AND object_id = OBJECT_ID(N'ofb.OffboardingDocumentEmailLog'))
    CREATE NONCLUSTERED INDEX [IX_ofb_OffboardingDocumentEmailLog_OffboardingId] ON [ofb].[OffboardingDocumentEmailLog] ([CompanyId], [OffboardingId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_OffboardingDocumentEmailLog_OffboardingDocumentId' AND object_id = OBJECT_ID(N'ofb.OffboardingDocumentEmailLog'))
    CREATE NONCLUSTERED INDEX [IX_ofb_OffboardingDocumentEmailLog_OffboardingDocumentId] ON [ofb].[OffboardingDocumentEmailLog] ([OffboardingDocumentId]) WHERE [OffboardingDocumentId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_OffboardingDocumentEmailLog_SentByUserId' AND object_id = OBJECT_ID(N'ofb.OffboardingDocumentEmailLog'))
    CREATE NONCLUSTERED INDEX [IX_ofb_OffboardingDocumentEmailLog_SentByUserId] ON [ofb].[OffboardingDocumentEmailLog] ([SentByUserId]) WHERE [SentByUserId] IS NOT NULL;
GO

-- ofb.OffboardingException: Exceptions raised during exit.
IF OBJECT_ID(N'ofb.OffboardingException', N'U') IS NULL
BEGIN
    CREATE TABLE [ofb].[OffboardingException] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ofb_OffboardingException] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ofb_OffboardingException_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [OffboardingId] bigint NOT NULL,
        [ClearanceTaskId] bigint NULL,
        [TaskName] nvarchar(200) NULL,
        [Category] nvarchar(60) NOT NULL CONSTRAINT [DF_ofb_OffboardingException_Category] DEFAULT (N'HR'),
        [Severity] nvarchar(40) NOT NULL CONSTRAINT [DF_ofb_OffboardingException_Severity] DEFAULT (N'High'),
        [Reason] nvarchar(2000) NOT NULL,
        [OwnerUserId] bigint NULL,
        [OwnerRole] nvarchar(80) NULL,
        [DueDate] date NULL,
        [Status] nvarchar(40) NOT NULL CONSTRAINT [DF_ofb_OffboardingException_Status] DEFAULT (N'OPEN'),
        [Resolution] nvarchar(2000) NULL,
        [ResolvedByUserId] bigint NULL,
        [ResolvedDate] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ofb_OffboardingException_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ofb_OffboardingException_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_OffboardingException_OffboardingId' AND object_id = OBJECT_ID(N'ofb.OffboardingException'))
    CREATE NONCLUSTERED INDEX [IX_ofb_OffboardingException_OffboardingId] ON [ofb].[OffboardingException] ([CompanyId], [OffboardingId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_OffboardingException_Status' AND object_id = OBJECT_ID(N'ofb.OffboardingException'))
    CREATE NONCLUSTERED INDEX [IX_ofb_OffboardingException_Status] ON [ofb].[OffboardingException] ([CompanyId], [Status]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_OffboardingException_ClearanceTaskId' AND object_id = OBJECT_ID(N'ofb.OffboardingException'))
    CREATE NONCLUSTERED INDEX [IX_ofb_OffboardingException_ClearanceTaskId] ON [ofb].[OffboardingException] ([ClearanceTaskId]) WHERE [ClearanceTaskId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_OffboardingException_OwnerUserId' AND object_id = OBJECT_ID(N'ofb.OffboardingException'))
    CREATE NONCLUSTERED INDEX [IX_ofb_OffboardingException_OwnerUserId] ON [ofb].[OffboardingException] ([OwnerUserId]) WHERE [OwnerUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_OffboardingException_ResolvedByUserId' AND object_id = OBJECT_ID(N'ofb.OffboardingException'))
    CREATE NONCLUSTERED INDEX [IX_ofb_OffboardingException_ResolvedByUserId] ON [ofb].[OffboardingException] ([ResolvedByUserId]) WHERE [ResolvedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_OffboardingException_PublicId' AND object_id = OBJECT_ID(N'ofb.OffboardingException'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_OffboardingException_PublicId] ON [ofb].[OffboardingException] ([PublicId]);
GO

-- ofb.OffboardingHistory: Case audit trail.
IF OBJECT_ID(N'ofb.OffboardingHistory', N'U') IS NULL
BEGIN
    CREATE TABLE [ofb].[OffboardingHistory] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ofb_OffboardingHistory] PRIMARY KEY,
        [CompanyId] bigint NOT NULL,
        [OffboardingId] bigint NOT NULL,
        [Action] nvarchar(80) NOT NULL,
        [FromStatus] nvarchar(40) NULL,
        [ToStatus] nvarchar(40) NULL,
        [Remarks] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ofb_OffboardingHistory_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_OffboardingHistory_OffboardingId_CreatedDate' AND object_id = OBJECT_ID(N'ofb.OffboardingHistory'))
    CREATE NONCLUSTERED INDEX [IX_ofb_OffboardingHistory_OffboardingId_CreatedDate] ON [ofb].[OffboardingHistory] ([CompanyId], [OffboardingId], [CreatedDate]);
GO

-- ofb.ExitInterview: Exit-interview scheduling (feedback is split to ExitInterviewFeedback).
IF OBJECT_ID(N'ofb.ExitInterview', N'U') IS NULL
BEGIN
    CREATE TABLE [ofb].[ExitInterview] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ofb_ExitInterview] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ofb_ExitInterview_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [OffboardingId] bigint NOT NULL,
        [Status] nvarchar(40) NOT NULL CONSTRAINT [DF_ofb_ExitInterview_Status] DEFAULT (N'NOT_SCHEDULED'),
        [InterviewDate] date NULL,
        [InterviewTime] time(0) NULL,
        [DurationMinutes] int NULL,
        [Mode] nvarchar(40) NULL,
        [MeetingLinkOrLocation] nvarchar(500) NULL,
        [InterviewerEmployeeId] bigint NULL,
        [ScheduledByUserId] bigint NULL,
        [ScheduledAt] datetime2(3) NULL,
        [PreviousInterviewDate] date NULL,
        [PreviousInterviewTime] time(0) NULL,
        [PreviousInterviewerEmployeeId] bigint NULL,
        [RescheduleReason] nvarchar(1000) NULL,
        [CancelReason] nvarchar(1000) NULL,
        [NoShowReason] nvarchar(1000) NULL,
        [CancelledByUserId] bigint NULL,
        [CancelledAt] datetime2(3) NULL,
        [ReminderDueAt] datetime2(3) NULL,
        [ReminderSentAt] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ofb_ExitInterview_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ofb_ExitInterview_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_ExitInterview_OffboardingId' AND object_id = OBJECT_ID(N'ofb.ExitInterview'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_ExitInterview_OffboardingId] ON [ofb].[ExitInterview] ([CompanyId], [OffboardingId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_ExitInterview_InterviewerEmployeeId' AND object_id = OBJECT_ID(N'ofb.ExitInterview'))
    CREATE NONCLUSTERED INDEX [IX_ofb_ExitInterview_InterviewerEmployeeId] ON [ofb].[ExitInterview] ([InterviewerEmployeeId]) WHERE [InterviewerEmployeeId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_ExitInterview_ScheduledByUserId' AND object_id = OBJECT_ID(N'ofb.ExitInterview'))
    CREATE NONCLUSTERED INDEX [IX_ofb_ExitInterview_ScheduledByUserId] ON [ofb].[ExitInterview] ([ScheduledByUserId]) WHERE [ScheduledByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_ExitInterview_PreviousInterviewerEmployeeId' AND object_id = OBJECT_ID(N'ofb.ExitInterview'))
    CREATE NONCLUSTERED INDEX [IX_ofb_ExitInterview_PreviousInterviewerEmployeeId] ON [ofb].[ExitInterview] ([PreviousInterviewerEmployeeId]) WHERE [PreviousInterviewerEmployeeId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_ExitInterview_CancelledByUserId' AND object_id = OBJECT_ID(N'ofb.ExitInterview'))
    CREATE NONCLUSTERED INDEX [IX_ofb_ExitInterview_CancelledByUserId] ON [ofb].[ExitInterview] ([CancelledByUserId]) WHERE [CancelledByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_ExitInterview_PublicId' AND object_id = OBJECT_ID(N'ofb.ExitInterview'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_ExitInterview_PublicId] ON [ofb].[ExitInterview] ([PublicId]);
GO

-- ofb.ExitInterviewFeedback: Survey answers and HR notes.
IF OBJECT_ID(N'ofb.ExitInterviewFeedback', N'U') IS NULL
BEGIN
    CREATE TABLE [ofb].[ExitInterviewFeedback] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ofb_ExitInterviewFeedback] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ofb_ExitInterviewFeedback_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [ExitInterviewId] bigint NOT NULL,
        [WouldRecommend] bit NULL,
        [WouldWorkAgain] bit NULL,
        [MetExpectations] bit NULL,
        [MeaningfulAspect] nvarchar(500) NULL,
        [LeastSatisfying] nvarchar(500) NULL,
        [ImprovementSuggestions] nvarchar(2000) NULL,
        [OverallFeedback] nvarchar(2000) NULL,
        [InterviewerNotes] nvarchar(2000) NULL,
        [ResponsesJson] nvarchar(max) NULL CONSTRAINT [CK_ofb_ExitInterviewFeedback_ResponsesJson_Json] CHECK ([ResponsesJson] IS NULL OR ISJSON([ResponsesJson]) = 1),
        [SubmittedAt] datetime2(3) NULL,
        [SubmittedByUserId] bigint NULL,
        [InternalHrNotes] nvarchar(2000) NULL,
        [FinalizedAt] datetime2(3) NULL,
        [FinalizedByUserId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ofb_ExitInterviewFeedback_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ofb_ExitInterviewFeedback_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_ExitInterviewFeedback_ExitInterviewId' AND object_id = OBJECT_ID(N'ofb.ExitInterviewFeedback'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_ExitInterviewFeedback_ExitInterviewId] ON [ofb].[ExitInterviewFeedback] ([CompanyId], [ExitInterviewId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_ExitInterviewFeedback_SubmittedByUserId' AND object_id = OBJECT_ID(N'ofb.ExitInterviewFeedback'))
    CREATE NONCLUSTERED INDEX [IX_ofb_ExitInterviewFeedback_SubmittedByUserId] ON [ofb].[ExitInterviewFeedback] ([SubmittedByUserId]) WHERE [SubmittedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_ExitInterviewFeedback_FinalizedByUserId' AND object_id = OBJECT_ID(N'ofb.ExitInterviewFeedback'))
    CREATE NONCLUSTERED INDEX [IX_ofb_ExitInterviewFeedback_FinalizedByUserId] ON [ofb].[ExitInterviewFeedback] ([FinalizedByUserId]) WHERE [FinalizedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_ExitInterviewFeedback_PublicId' AND object_id = OBJECT_ID(N'ofb.ExitInterviewFeedback'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_ExitInterviewFeedback_PublicId] ON [ofb].[ExitInterviewFeedback] ([PublicId]);
GO

-- ofb.ExitInterviewHistory: Interview audit trail.
IF OBJECT_ID(N'ofb.ExitInterviewHistory', N'U') IS NULL
BEGIN
    CREATE TABLE [ofb].[ExitInterviewHistory] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ofb_ExitInterviewHistory] PRIMARY KEY,
        [CompanyId] bigint NOT NULL,
        [ExitInterviewId] bigint NOT NULL,
        [Action] nvarchar(80) NOT NULL,
        [FromStatus] nvarchar(40) NULL,
        [ToStatus] nvarchar(40) NULL,
        [Remarks] nvarchar(1000) NULL,
        [DetailsJson] nvarchar(max) NULL CONSTRAINT [CK_ofb_ExitInterviewHistory_DetailsJson_Json] CHECK ([DetailsJson] IS NULL OR ISJSON([DetailsJson]) = 1),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ofb_ExitInterviewHistory_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_ExitInterviewHistory_ExitInterviewId_CreatedDate' AND object_id = OBJECT_ID(N'ofb.ExitInterviewHistory'))
    CREATE NONCLUSTERED INDEX [IX_ofb_ExitInterviewHistory_ExitInterviewId_CreatedDate] ON [ofb].[ExitInterviewHistory] ([CompanyId], [ExitInterviewId], [CreatedDate]);
GO

-- ofb.WorkHandover: Handover header. Receives the ~25 Handover* columns that bloated Offboarding.
IF OBJECT_ID(N'ofb.WorkHandover', N'U') IS NULL
BEGIN
    CREATE TABLE [ofb].[WorkHandover] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ofb_WorkHandover] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ofb_WorkHandover_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [OffboardingId] bigint NOT NULL,
        [Status] nvarchar(40) NOT NULL CONSTRAINT [DF_ofb_WorkHandover_Status] DEFAULT (N'NOT_STARTED'),
        [HandoverStatus] nvarchar(40) NOT NULL CONSTRAINT [DF_ofb_WorkHandover_HandoverStatus] DEFAULT (N'NotStarted'),
        [InitiatedDate] datetime2(3) NULL,
        [ConfirmedDate] datetime2(3) NULL,
        [ConfirmedByUserId] bigint NULL,
        [ConfirmedRemarks] nvarchar(2000) NULL,
        [Remarks] nvarchar(2000) NULL,
        [RecipientEmployeeId] bigint NULL,
        [PlanNotes] nvarchar(2000) NULL,
        [PlanFileStorageId] bigint NULL,
        [PlanSubmittedDate] datetime2(3) NULL,
        [PlanSubmittedByUserId] bigint NULL,
        [ManagerReviewedDate] datetime2(3) NULL,
        [ManagerReviewedByUserId] bigint NULL,
        [ManagerRemarks] nvarchar(2000) NULL,
        [WorkTransferDate] datetime2(3) NULL,
        [WorkTransferByUserId] bigint NULL,
        [WorkTransferRemarks] nvarchar(2000) NULL,
        [ClientTransferStatus] nvarchar(40) NOT NULL CONSTRAINT [DF_ofb_WorkHandover_ClientTransferStatus] DEFAULT (N'Pending'),
        [ClientTransferRemarks] nvarchar(2000) NULL,
        [CriticalSystems] nvarchar(2000) NULL,
        [PendingApprovals] nvarchar(2000) NULL,
        [KeyContacts] nvarchar(2000) NULL,
        [DocsLocation] nvarchar(500) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ofb_WorkHandover_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ofb_WorkHandover_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_WorkHandover_OffboardingId' AND object_id = OBJECT_ID(N'ofb.WorkHandover'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_WorkHandover_OffboardingId] ON [ofb].[WorkHandover] ([CompanyId], [OffboardingId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_WorkHandover_ConfirmedByUserId' AND object_id = OBJECT_ID(N'ofb.WorkHandover'))
    CREATE NONCLUSTERED INDEX [IX_ofb_WorkHandover_ConfirmedByUserId] ON [ofb].[WorkHandover] ([ConfirmedByUserId]) WHERE [ConfirmedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_WorkHandover_RecipientEmployeeId' AND object_id = OBJECT_ID(N'ofb.WorkHandover'))
    CREATE NONCLUSTERED INDEX [IX_ofb_WorkHandover_RecipientEmployeeId] ON [ofb].[WorkHandover] ([RecipientEmployeeId]) WHERE [RecipientEmployeeId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_WorkHandover_PlanFileStorageId' AND object_id = OBJECT_ID(N'ofb.WorkHandover'))
    CREATE NONCLUSTERED INDEX [IX_ofb_WorkHandover_PlanFileStorageId] ON [ofb].[WorkHandover] ([PlanFileStorageId]) WHERE [PlanFileStorageId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_WorkHandover_PlanSubmittedByUserId' AND object_id = OBJECT_ID(N'ofb.WorkHandover'))
    CREATE NONCLUSTERED INDEX [IX_ofb_WorkHandover_PlanSubmittedByUserId] ON [ofb].[WorkHandover] ([PlanSubmittedByUserId]) WHERE [PlanSubmittedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_WorkHandover_ManagerReviewedByUserId' AND object_id = OBJECT_ID(N'ofb.WorkHandover'))
    CREATE NONCLUSTERED INDEX [IX_ofb_WorkHandover_ManagerReviewedByUserId] ON [ofb].[WorkHandover] ([ManagerReviewedByUserId]) WHERE [ManagerReviewedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_WorkHandover_WorkTransferByUserId' AND object_id = OBJECT_ID(N'ofb.WorkHandover'))
    CREATE NONCLUSTERED INDEX [IX_ofb_WorkHandover_WorkTransferByUserId] ON [ofb].[WorkHandover] ([WorkTransferByUserId]) WHERE [WorkTransferByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_WorkHandover_PublicId' AND object_id = OBJECT_ID(N'ofb.WorkHandover'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_WorkHandover_PublicId] ON [ofb].[WorkHandover] ([PublicId]);
GO

-- ofb.WorkHandoverItem: Handover line items (both employee keys are bigint FKs).
IF OBJECT_ID(N'ofb.WorkHandoverItem', N'U') IS NULL
BEGIN
    CREATE TABLE [ofb].[WorkHandoverItem] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ofb_WorkHandoverItem] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ofb_WorkHandoverItem_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [WorkHandoverId] bigint NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Description] nvarchar(2000) NULL,
        [WorkType] nvarchar(80) NOT NULL CONSTRAINT [DF_ofb_WorkHandoverItem_WorkType] DEFAULT (N'Responsibility'),
        [WorkReferencePublicId] uniqueidentifier NULL,
        [CurrentOwnerEmployeeId] bigint NOT NULL,
        [ReceivingEmployeeId] bigint NOT NULL,
        [Priority] nvarchar(20) NOT NULL CONSTRAINT [DF_ofb_WorkHandoverItem_Priority] DEFAULT (N'Medium'),
        [DueDate] date NULL,
        [IsMandatory] bit NOT NULL CONSTRAINT [DF_ofb_WorkHandoverItem_IsMandatory] DEFAULT (1),
        [Status] nvarchar(40) NOT NULL CONSTRAINT [DF_ofb_WorkHandoverItem_Status] DEFAULT (N'DRAFT'),
        [EmployeeNotes] nvarchar(max) NULL,
        [ReceiverRemarks] nvarchar(2000) NULL,
        [ManagerRemarks] nvarchar(2000) NULL,
        [SortOrder] int NOT NULL CONSTRAINT [DF_ofb_WorkHandoverItem_SortOrder] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ofb_WorkHandoverItem_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ofb_WorkHandoverItem_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_WorkHandoverItem_WorkHandoverId_SortOrder' AND object_id = OBJECT_ID(N'ofb.WorkHandoverItem'))
    CREATE NONCLUSTERED INDEX [IX_ofb_WorkHandoverItem_WorkHandoverId_SortOrder] ON [ofb].[WorkHandoverItem] ([CompanyId], [WorkHandoverId], [SortOrder]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_WorkHandoverItem_ReceivingEmployeeId' AND object_id = OBJECT_ID(N'ofb.WorkHandoverItem'))
    CREATE NONCLUSTERED INDEX [IX_ofb_WorkHandoverItem_ReceivingEmployeeId] ON [ofb].[WorkHandoverItem] ([CompanyId], [ReceivingEmployeeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_WorkHandoverItem_CurrentOwnerEmployeeId' AND object_id = OBJECT_ID(N'ofb.WorkHandoverItem'))
    CREATE NONCLUSTERED INDEX [IX_ofb_WorkHandoverItem_CurrentOwnerEmployeeId] ON [ofb].[WorkHandoverItem] ([CurrentOwnerEmployeeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_WorkHandoverItem_PublicId' AND object_id = OBJECT_ID(N'ofb.WorkHandoverItem'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_WorkHandoverItem_PublicId] ON [ofb].[WorkHandoverItem] ([PublicId]);
GO

-- ofb.WorkHandoverRequirement: Checklist inside a handover item.
IF OBJECT_ID(N'ofb.WorkHandoverRequirement', N'U') IS NULL
BEGIN
    CREATE TABLE [ofb].[WorkHandoverRequirement] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ofb_WorkHandoverRequirement] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ofb_WorkHandoverRequirement_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [WorkHandoverItemId] bigint NOT NULL,
        [Code] nvarchar(40) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [IsMandatory] bit NOT NULL CONSTRAINT [DF_ofb_WorkHandoverRequirement_IsMandatory] DEFAULT (1),
        [SortOrder] int NOT NULL CONSTRAINT [DF_ofb_WorkHandoverRequirement_SortOrder] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ofb_WorkHandoverRequirement_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ofb_WorkHandoverRequirement_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_WorkHandoverRequirement_WorkHandoverItemId_Code' AND object_id = OBJECT_ID(N'ofb.WorkHandoverRequirement'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_WorkHandoverRequirement_WorkHandoverItemId_Code] ON [ofb].[WorkHandoverRequirement] ([CompanyId], [WorkHandoverItemId], [Code]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_WorkHandoverRequirement_PublicId' AND object_id = OBJECT_ID(N'ofb.WorkHandoverRequirement'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_WorkHandoverRequirement_PublicId] ON [ofb].[WorkHandoverRequirement] ([PublicId]);
GO

-- ofb.WorkHandoverRequirementResponse: Answer to a requirement.
IF OBJECT_ID(N'ofb.WorkHandoverRequirementResponse', N'U') IS NULL
BEGIN
    CREATE TABLE [ofb].[WorkHandoverRequirementResponse] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ofb_WorkHandoverRequirementResponse] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ofb_WorkHandoverRequirementResponse_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [WorkHandoverRequirementId] bigint NOT NULL,
        [ResponseText] nvarchar(max) NULL,
        [IsCompleted] bit NOT NULL CONSTRAINT [DF_ofb_WorkHandoverRequirementResponse_IsCompleted] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ofb_WorkHandoverRequirementResponse_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ofb_WorkHandoverRequirementResponse_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_WorkHandoverRequirementResponse_WorkHandoverRequirementId' AND object_id = OBJECT_ID(N'ofb.WorkHandoverRequirementResponse'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_WorkHandoverRequirementResponse_WorkHandoverRequirementId] ON [ofb].[WorkHandoverRequirementResponse] ([CompanyId], [WorkHandoverRequirementId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_WorkHandoverRequirementResponse_PublicId' AND object_id = OBJECT_ID(N'ofb.WorkHandoverRequirementResponse'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_WorkHandoverRequirementResponse_PublicId] ON [ofb].[WorkHandoverRequirementResponse] ([PublicId]);
GO

-- ofb.HrDocumentTemplate: Letter templates.
IF OBJECT_ID(N'ofb.HrDocumentTemplate', N'U') IS NULL
BEGIN
    CREATE TABLE [ofb].[HrDocumentTemplate] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ofb_HrDocumentTemplate] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ofb_HrDocumentTemplate_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [DocumentType] nvarchar(60) NOT NULL,
        [Content] nvarchar(max) NOT NULL,
        [TemplateVersion] int NOT NULL CONSTRAINT [DF_ofb_HrDocumentTemplate_TemplateVersion] DEFAULT (1),
        [IsDefault] bit NOT NULL CONSTRAINT [DF_ofb_HrDocumentTemplate_IsDefault] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ofb_HrDocumentTemplate_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ofb_HrDocumentTemplate_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_ofb_HrDocumentTemplate_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_HrDocumentTemplate_DocumentType' AND object_id = OBJECT_ID(N'ofb.HrDocumentTemplate'))
    CREATE NONCLUSTERED INDEX [IX_ofb_HrDocumentTemplate_DocumentType] ON [ofb].[HrDocumentTemplate] ([CompanyId], [DocumentType]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_HrDocumentTemplate_PublicId' AND object_id = OBJECT_ID(N'ofb.HrDocumentTemplate'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_HrDocumentTemplate_PublicId] ON [ofb].[HrDocumentTemplate] ([PublicId]);
GO

-- ofb.HrDocumentSettings: Letter signatory settings, one row per company.
IF OBJECT_ID(N'ofb.HrDocumentSettings', N'U') IS NULL
BEGIN
    CREATE TABLE [ofb].[HrDocumentSettings] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ofb_HrDocumentSettings] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ofb_HrDocumentSettings_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [AuthorizedSignatoryName] nvarchar(200) NULL,
        [AuthorizedSignatoryDesignation] nvarchar(200) NULL,
        [CompanyEmail] nvarchar(256) NULL,
        [CompanyPhone] nvarchar(80) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ofb_HrDocumentSettings_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ofb_HrDocumentSettings_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_ofb_HrDocumentSettings_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_HrDocumentSettings_PublicId' AND object_id = OBJECT_ID(N'ofb.HrDocumentSettings'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_HrDocumentSettings_PublicId] ON [ofb].[HrDocumentSettings] ([PublicId]);
GO

