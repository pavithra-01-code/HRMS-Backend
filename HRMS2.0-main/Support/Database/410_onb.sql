SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET NOCOUNT ON;
GO

-- Module: Onboarding & Induction (schema [onb])
-- Generated from tools/db/spec_*.py - do not edit by hand.

-- onb.Onboarding: Onboarding case (task list lives in InductionChecklist).
IF OBJECT_ID(N'onb.Onboarding', N'U') IS NULL
BEGIN
    CREATE TABLE [onb].[Onboarding] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_onb_Onboarding] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_onb_Onboarding_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [OfferLetterId] bigint NULL,
        [StartDate] date NOT NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_onb_Onboarding_Status] DEFAULT (N'InProgress'),
        [CompletedDate] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_onb_Onboarding_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_onb_Onboarding_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_Onboarding_EmployeeId' AND object_id = OBJECT_ID(N'onb.Onboarding'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_Onboarding_EmployeeId] ON [onb].[Onboarding] ([CompanyId], [EmployeeId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_Onboarding_OfferLetterId' AND object_id = OBJECT_ID(N'onb.Onboarding'))
    CREATE NONCLUSTERED INDEX [IX_onb_Onboarding_OfferLetterId] ON [onb].[Onboarding] ([OfferLetterId]) WHERE [OfferLetterId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_Onboarding_PublicId' AND object_id = OBJECT_ID(N'onb.Onboarding'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_Onboarding_PublicId] ON [onb].[Onboarding] ([PublicId]);
GO

-- onb.OnboardingPerformanceReview: Probation / onboarding review.
IF OBJECT_ID(N'onb.OnboardingPerformanceReview', N'U') IS NULL
BEGIN
    CREATE TABLE [onb].[OnboardingPerformanceReview] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_onb_OnboardingPerformanceReview] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_onb_OnboardingPerformanceReview_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [OnboardingId] bigint NOT NULL,
        [ManagerEmployeeId] bigint NULL,
        [Status] nvarchar(60) NOT NULL CONSTRAINT [DF_onb_OnboardingPerformanceReview_Status] DEFAULT (N'Pending Manager Review'),
        [ManagerComments] nvarchar(max) NULL,
        [ManagerRating] decimal(5,2) NULL,
        [ManagerSubmittedByUserId] bigint NULL,
        [ManagerSubmittedAt] datetime2(3) NULL,
        [HrComments] nvarchar(max) NULL,
        [HrReviewedByUserId] bigint NULL,
        [HrReviewedAt] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_onb_OnboardingPerformanceReview_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_onb_OnboardingPerformanceReview_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_OnboardingPerformanceReview_OnboardingId' AND object_id = OBJECT_ID(N'onb.OnboardingPerformanceReview'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_OnboardingPerformanceReview_OnboardingId] ON [onb].[OnboardingPerformanceReview] ([CompanyId], [OnboardingId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_OnboardingPerformanceReview_ManagerEmployeeId' AND object_id = OBJECT_ID(N'onb.OnboardingPerformanceReview'))
    CREATE NONCLUSTERED INDEX [IX_onb_OnboardingPerformanceReview_ManagerEmployeeId] ON [onb].[OnboardingPerformanceReview] ([ManagerEmployeeId]) WHERE [ManagerEmployeeId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_OnboardingPerformanceReview_ManagerSubmittedByUserId' AND object_id = OBJECT_ID(N'onb.OnboardingPerformanceReview'))
    CREATE NONCLUSTERED INDEX [IX_onb_OnboardingPerformanceReview_ManagerSubmittedByUserId] ON [onb].[OnboardingPerformanceReview] ([ManagerSubmittedByUserId]) WHERE [ManagerSubmittedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_OnboardingPerformanceReview_HrReviewedByUserId' AND object_id = OBJECT_ID(N'onb.OnboardingPerformanceReview'))
    CREATE NONCLUSTERED INDEX [IX_onb_OnboardingPerformanceReview_HrReviewedByUserId] ON [onb].[OnboardingPerformanceReview] ([HrReviewedByUserId]) WHERE [HrReviewedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_OnboardingPerformanceReview_PublicId' AND object_id = OBJECT_ID(N'onb.OnboardingPerformanceReview'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_OnboardingPerformanceReview_PublicId] ON [onb].[OnboardingPerformanceReview] ([PublicId]);
GO

-- onb.InductionChecklistTemplate: Reusable induction checklist.
IF OBJECT_ID(N'onb.InductionChecklistTemplate', N'U') IS NULL
BEGIN
    CREATE TABLE [onb].[InductionChecklistTemplate] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_onb_InductionChecklistTemplate] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_onb_InductionChecklistTemplate_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [TemplateCode] nvarchar(50) NOT NULL,
        [TemplateName] nvarchar(200) NOT NULL,
        [Description] nvarchar(500) NULL,
        [EventType] nvarchar(30) NOT NULL CONSTRAINT [DF_onb_InductionChecklistTemplate_EventType] DEFAULT (N'NewJoiner'),
        [DepartmentId] bigint NULL,
        [DesignationId] bigint NULL,
        [EmploymentType] nvarchar(30) NULL,
        [EffectiveFrom] date NULL,
        [EffectiveTo] date NULL,
        [IsDefault] bit NOT NULL CONSTRAINT [DF_onb_InductionChecklistTemplate_IsDefault] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_onb_InductionChecklistTemplate_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_onb_InductionChecklistTemplate_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_onb_InductionChecklistTemplate_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_InductionChecklistTemplate_TemplateCode' AND object_id = OBJECT_ID(N'onb.InductionChecklistTemplate'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_InductionChecklistTemplate_TemplateCode] ON [onb].[InductionChecklistTemplate] ([CompanyId], [TemplateCode]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_InductionChecklistTemplate_DepartmentId' AND object_id = OBJECT_ID(N'onb.InductionChecklistTemplate'))
    CREATE NONCLUSTERED INDEX [IX_onb_InductionChecklistTemplate_DepartmentId] ON [onb].[InductionChecklistTemplate] ([DepartmentId]) WHERE [DepartmentId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_InductionChecklistTemplate_DesignationId' AND object_id = OBJECT_ID(N'onb.InductionChecklistTemplate'))
    CREATE NONCLUSTERED INDEX [IX_onb_InductionChecklistTemplate_DesignationId] ON [onb].[InductionChecklistTemplate] ([DesignationId]) WHERE [DesignationId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_InductionChecklistTemplate_PublicId' AND object_id = OBJECT_ID(N'onb.InductionChecklistTemplate'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_InductionChecklistTemplate_PublicId] ON [onb].[InductionChecklistTemplate] ([PublicId]);
GO

-- onb.InductionChecklistTemplateItem: Template tasks.
IF OBJECT_ID(N'onb.InductionChecklistTemplateItem', N'U') IS NULL
BEGIN
    CREATE TABLE [onb].[InductionChecklistTemplateItem] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_onb_InductionChecklistTemplateItem] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_onb_InductionChecklistTemplateItem_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [InductionChecklistTemplateId] bigint NOT NULL,
        [ItemCode] nvarchar(50) NOT NULL,
        [TaskName] nvarchar(200) NOT NULL,
        [Description] nvarchar(1000) NULL,
        [Stage] nvarchar(30) NOT NULL CONSTRAINT [DF_onb_InductionChecklistTemplateItem_Stage] DEFAULT (N'FirstDay'),
        [TaskType] nvarchar(30) NOT NULL CONSTRAINT [DF_onb_InductionChecklistTemplateItem_TaskType] DEFAULT (N'Activity'),
        [Category] nvarchar(30) NOT NULL CONSTRAINT [DF_onb_InductionChecklistTemplateItem_Category] DEFAULT (N'HR'),
        [AssignedRole] nvarchar(60) NOT NULL CONSTRAINT [DF_onb_InductionChecklistTemplateItem_AssignedRole] DEFAULT (N'HR'),
        [AssignedDepartmentId] bigint NULL,
        [AssignedToUserId] bigint NULL,
        [DueOffsetDays] int NULL,
        [DueDateBasis] nvarchar(40) NOT NULL CONSTRAINT [DF_onb_InductionChecklistTemplateItem_DueDateBasis] DEFAULT (N'EmployeeJoiningDate'),
        [SortOrder] int NOT NULL CONSTRAINT [DF_onb_InductionChecklistTemplateItem_SortOrder] DEFAULT (0),
        [IsMandatory] bit NOT NULL CONSTRAINT [DF_onb_InductionChecklistTemplateItem_IsMandatory] DEFAULT (1),
        [RequiresEvidence] bit NOT NULL CONSTRAINT [DF_onb_InductionChecklistTemplateItem_RequiresEvidence] DEFAULT (0),
        [RequiresVerification] bit NOT NULL CONSTRAINT [DF_onb_InductionChecklistTemplateItem_RequiresVerification] DEFAULT (0),
        [EvidenceType] nvarchar(30) NULL,
        [LinkedModule] nvarchar(60) NULL,
        [AutoCompleteRule] nvarchar(100) NULL,
        [DependencyItemCode] nvarchar(50) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_onb_InductionChecklistTemplateItem_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_onb_InductionChecklistTemplateItem_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_onb_InductionChecklistTemplateItem_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_InductionChecklistTemplateItem_InductionChecklistTemplateId_ItemCode' AND object_id = OBJECT_ID(N'onb.InductionChecklistTemplateItem'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_InductionChecklistTemplateItem_InductionChecklistTemplateId_ItemCode] ON [onb].[InductionChecklistTemplateItem] ([CompanyId], [InductionChecklistTemplateId], [ItemCode]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_InductionChecklistTemplateItem_AssignedDepartmentId' AND object_id = OBJECT_ID(N'onb.InductionChecklistTemplateItem'))
    CREATE NONCLUSTERED INDEX [IX_onb_InductionChecklistTemplateItem_AssignedDepartmentId] ON [onb].[InductionChecklistTemplateItem] ([AssignedDepartmentId]) WHERE [AssignedDepartmentId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_InductionChecklistTemplateItem_AssignedToUserId' AND object_id = OBJECT_ID(N'onb.InductionChecklistTemplateItem'))
    CREATE NONCLUSTERED INDEX [IX_onb_InductionChecklistTemplateItem_AssignedToUserId] ON [onb].[InductionChecklistTemplateItem] ([AssignedToUserId]) WHERE [AssignedToUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_InductionChecklistTemplateItem_PublicId' AND object_id = OBJECT_ID(N'onb.InductionChecklistTemplateItem'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_InductionChecklistTemplateItem_PublicId] ON [onb].[InductionChecklistTemplateItem] ([PublicId]);
GO

-- onb.InductionChecklist: Checklist instance for a joiner / event.
IF OBJECT_ID(N'onb.InductionChecklist', N'U') IS NULL
BEGIN
    CREATE TABLE [onb].[InductionChecklist] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_onb_InductionChecklist] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_onb_InductionChecklist_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [ChecklistNumber] nvarchar(40) NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [OnboardingId] bigint NULL,
        [OfferLetterId] bigint NULL,
        [InductionChecklistTemplateId] bigint NULL,
        [OwnerUserId] bigint NULL,
        [EventType] nvarchar(30) NOT NULL CONSTRAINT [DF_onb_InductionChecklist_EventType] DEFAULT (N'NewJoiner'),
        [StartDate] date NOT NULL,
        [DueDate] date NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_onb_InductionChecklist_Status] DEFAULT (N'InProgress'),
        [CompletedDate] datetime2(3) NULL,
        [CompletedByUserId] bigint NULL,
        [CancelledDate] datetime2(3) NULL,
        [CancelledByUserId] bigint NULL,
        [CancelReason] nvarchar(1000) NULL,
        [Remarks] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_onb_InductionChecklist_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_onb_InductionChecklist_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_InductionChecklist_ChecklistNumber' AND object_id = OBJECT_ID(N'onb.InductionChecklist'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_InductionChecklist_ChecklistNumber] ON [onb].[InductionChecklist] ([CompanyId], [ChecklistNumber]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_InductionChecklist_EmployeeId' AND object_id = OBJECT_ID(N'onb.InductionChecklist'))
    CREATE NONCLUSTERED INDEX [IX_onb_InductionChecklist_EmployeeId] ON [onb].[InductionChecklist] ([CompanyId], [EmployeeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_InductionChecklist_Status' AND object_id = OBJECT_ID(N'onb.InductionChecklist'))
    CREATE NONCLUSTERED INDEX [IX_onb_InductionChecklist_Status] ON [onb].[InductionChecklist] ([CompanyId], [Status]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_InductionChecklist_OnboardingId' AND object_id = OBJECT_ID(N'onb.InductionChecklist'))
    CREATE NONCLUSTERED INDEX [IX_onb_InductionChecklist_OnboardingId] ON [onb].[InductionChecklist] ([OnboardingId]) WHERE [OnboardingId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_InductionChecklist_OfferLetterId' AND object_id = OBJECT_ID(N'onb.InductionChecklist'))
    CREATE NONCLUSTERED INDEX [IX_onb_InductionChecklist_OfferLetterId] ON [onb].[InductionChecklist] ([OfferLetterId]) WHERE [OfferLetterId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_InductionChecklist_InductionChecklistTemplateId' AND object_id = OBJECT_ID(N'onb.InductionChecklist'))
    CREATE NONCLUSTERED INDEX [IX_onb_InductionChecklist_InductionChecklistTemplateId] ON [onb].[InductionChecklist] ([InductionChecklistTemplateId]) WHERE [InductionChecklistTemplateId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_InductionChecklist_OwnerUserId' AND object_id = OBJECT_ID(N'onb.InductionChecklist'))
    CREATE NONCLUSTERED INDEX [IX_onb_InductionChecklist_OwnerUserId] ON [onb].[InductionChecklist] ([OwnerUserId]) WHERE [OwnerUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_InductionChecklist_CompletedByUserId' AND object_id = OBJECT_ID(N'onb.InductionChecklist'))
    CREATE NONCLUSTERED INDEX [IX_onb_InductionChecklist_CompletedByUserId] ON [onb].[InductionChecklist] ([CompletedByUserId]) WHERE [CompletedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_InductionChecklist_CancelledByUserId' AND object_id = OBJECT_ID(N'onb.InductionChecklist'))
    CREATE NONCLUSTERED INDEX [IX_onb_InductionChecklist_CancelledByUserId] ON [onb].[InductionChecklist] ([CancelledByUserId]) WHERE [CancelledByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_InductionChecklist_PublicId' AND object_id = OBJECT_ID(N'onb.InductionChecklist'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_InductionChecklist_PublicId] ON [onb].[InductionChecklist] ([PublicId]);
GO

-- onb.InductionChecklistItem: Checklist tasks. Evidence file is a FileStorage FK.
IF OBJECT_ID(N'onb.InductionChecklistItem', N'U') IS NULL
BEGIN
    CREATE TABLE [onb].[InductionChecklistItem] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_onb_InductionChecklistItem] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_onb_InductionChecklistItem_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [InductionChecklistId] bigint NOT NULL,
        [TemplateItemId] bigint NULL,
        [ItemCode] nvarchar(50) NULL,
        [TaskName] nvarchar(200) NOT NULL,
        [Description] nvarchar(1000) NULL,
        [Stage] nvarchar(30) NOT NULL CONSTRAINT [DF_onb_InductionChecklistItem_Stage] DEFAULT (N'FirstDay'),
        [TaskType] nvarchar(30) NOT NULL CONSTRAINT [DF_onb_InductionChecklistItem_TaskType] DEFAULT (N'Activity'),
        [Category] nvarchar(30) NOT NULL CONSTRAINT [DF_onb_InductionChecklistItem_Category] DEFAULT (N'HR'),
        [AssignedRole] nvarchar(60) NOT NULL CONSTRAINT [DF_onb_InductionChecklistItem_AssignedRole] DEFAULT (N'HR'),
        [AssignedDepartmentId] bigint NULL,
        [AssignedToUserId] bigint NULL,
        [DueDate] date NULL,
        [SortOrder] int NOT NULL CONSTRAINT [DF_onb_InductionChecklistItem_SortOrder] DEFAULT (0),
        [Priority] nvarchar(20) NOT NULL CONSTRAINT [DF_onb_InductionChecklistItem_Priority] DEFAULT (N'Medium'),
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_onb_InductionChecklistItem_Status] DEFAULT (N'Pending'),
        [IsMandatory] bit NOT NULL CONSTRAINT [DF_onb_InductionChecklistItem_IsMandatory] DEFAULT (1),
        [RequiresEvidence] bit NOT NULL CONSTRAINT [DF_onb_InductionChecklistItem_RequiresEvidence] DEFAULT (0),
        [RequiresVerification] bit NOT NULL CONSTRAINT [DF_onb_InductionChecklistItem_RequiresVerification] DEFAULT (0),
        [VerificationStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_onb_InductionChecklistItem_VerificationStatus] DEFAULT (N'NotRequired'),
        [EvidenceType] nvarchar(30) NULL,
        [EvidenceFileId] bigint NULL,
        [CompletedDate] datetime2(3) NULL,
        [CompletedByUserId] bigint NULL,
        [LinkedModule] nvarchar(60) NULL,
        [LinkedEntityPublicId] uniqueidentifier NULL,
        [AutoCompleteRule] nvarchar(100) NULL,
        [DependencyItemCode] nvarchar(50) NULL,
        [DueDateBasis] nvarchar(40) NOT NULL CONSTRAINT [DF_onb_InductionChecklistItem_DueDateBasis] DEFAULT (N'EmployeeJoiningDate'),
        [Remarks] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_onb_InductionChecklistItem_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_onb_InductionChecklistItem_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_InductionChecklistItem_InductionChecklistId_SortOrder' AND object_id = OBJECT_ID(N'onb.InductionChecklistItem'))
    CREATE NONCLUSTERED INDEX [IX_onb_InductionChecklistItem_InductionChecklistId_SortOrder] ON [onb].[InductionChecklistItem] ([CompanyId], [InductionChecklistId], [SortOrder]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_InductionChecklistItem_AssignedToUserId_Status' AND object_id = OBJECT_ID(N'onb.InductionChecklistItem'))
    CREATE NONCLUSTERED INDEX [IX_onb_InductionChecklistItem_AssignedToUserId_Status] ON [onb].[InductionChecklistItem] ([CompanyId], [AssignedToUserId], [Status]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_InductionChecklistItem_TemplateItemId' AND object_id = OBJECT_ID(N'onb.InductionChecklistItem'))
    CREATE NONCLUSTERED INDEX [IX_onb_InductionChecklistItem_TemplateItemId] ON [onb].[InductionChecklistItem] ([TemplateItemId]) WHERE [TemplateItemId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_InductionChecklistItem_AssignedDepartmentId' AND object_id = OBJECT_ID(N'onb.InductionChecklistItem'))
    CREATE NONCLUSTERED INDEX [IX_onb_InductionChecklistItem_AssignedDepartmentId] ON [onb].[InductionChecklistItem] ([AssignedDepartmentId]) WHERE [AssignedDepartmentId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_InductionChecklistItem_EvidenceFileId' AND object_id = OBJECT_ID(N'onb.InductionChecklistItem'))
    CREATE NONCLUSTERED INDEX [IX_onb_InductionChecklistItem_EvidenceFileId] ON [onb].[InductionChecklistItem] ([EvidenceFileId]) WHERE [EvidenceFileId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_InductionChecklistItem_CompletedByUserId' AND object_id = OBJECT_ID(N'onb.InductionChecklistItem'))
    CREATE NONCLUSTERED INDEX [IX_onb_InductionChecklistItem_CompletedByUserId] ON [onb].[InductionChecklistItem] ([CompletedByUserId]) WHERE [CompletedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_InductionChecklistItem_PublicId' AND object_id = OBJECT_ID(N'onb.InductionChecklistItem'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_InductionChecklistItem_PublicId] ON [onb].[InductionChecklistItem] ([PublicId]);
GO

-- onb.InductionChecklistHistory: Checklist audit trail.
IF OBJECT_ID(N'onb.InductionChecklistHistory', N'U') IS NULL
BEGIN
    CREATE TABLE [onb].[InductionChecklistHistory] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_onb_InductionChecklistHistory] PRIMARY KEY,
        [CompanyId] bigint NOT NULL,
        [InductionChecklistId] bigint NOT NULL,
        [InductionChecklistItemId] bigint NULL,
        [Action] nvarchar(60) NOT NULL,
        [PreviousStatus] nvarchar(30) NULL,
        [NewStatus] nvarchar(30) NULL,
        [Remarks] nvarchar(1000) NULL,
        [ActionByUserId] bigint NULL,
        [ActorType] nvarchar(20) NOT NULL CONSTRAINT [DF_onb_InductionChecklistHistory_ActorType] DEFAULT (N'User'),
        [ActionDate] datetime2(3) NOT NULL CONSTRAINT [DF_onb_InductionChecklistHistory_ActionDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_onb_InductionChecklistHistory_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_InductionChecklistHistory_InductionChecklistId_ActionDate' AND object_id = OBJECT_ID(N'onb.InductionChecklistHistory'))
    CREATE NONCLUSTERED INDEX [IX_onb_InductionChecklistHistory_InductionChecklistId_ActionDate] ON [onb].[InductionChecklistHistory] ([CompanyId], [InductionChecklistId], [ActionDate]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_InductionChecklistHistory_InductionChecklistItemId' AND object_id = OBJECT_ID(N'onb.InductionChecklistHistory'))
    CREATE NONCLUSTERED INDEX [IX_onb_InductionChecklistHistory_InductionChecklistItemId] ON [onb].[InductionChecklistHistory] ([InductionChecklistItemId]) WHERE [InductionChecklistItemId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_InductionChecklistHistory_ActionByUserId' AND object_id = OBJECT_ID(N'onb.InductionChecklistHistory'))
    CREATE NONCLUSTERED INDEX [IX_onb_InductionChecklistHistory_ActionByUserId] ON [onb].[InductionChecklistHistory] ([ActionByUserId]) WHERE [ActionByUserId] IS NOT NULL;
GO

-- onb.CandidateOnboardingQuiz: Quiz definition (questions stored as versioned JSON content).
IF OBJECT_ID(N'onb.CandidateOnboardingQuiz', N'U') IS NULL
BEGIN
    CREATE TABLE [onb].[CandidateOnboardingQuiz] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_onb_CandidateOnboardingQuiz] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingQuiz_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Title] nvarchar(300) NOT NULL,
        [Instructions] nvarchar(2000) NULL,
        [PassingPercent] decimal(5,2) NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingQuiz_PassingPercent] DEFAULT (70),
        [MaxAttempts] int NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingQuiz_MaxAttempts] DEFAULT (3),
        [ShuffleQuestions] bit NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingQuiz_ShuffleQuestions] DEFAULT (1),
        [ShuffleOptions] bit NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingQuiz_ShuffleOptions] DEFAULT (1),
        [ShowScore] bit NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingQuiz_ShowScore] DEFAULT (1),
        [ShowAnswers] bit NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingQuiz_ShowAnswers] DEFAULT (0),
        [QuestionsJson] nvarchar(max) NOT NULL CONSTRAINT [CK_onb_CandidateOnboardingQuiz_QuestionsJson_Json] CHECK ([QuestionsJson] IS NULL OR ISJSON([QuestionsJson]) = 1),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingQuiz_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingQuiz_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingQuiz_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_CandidateOnboardingQuiz_PublicId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingQuiz'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_CandidateOnboardingQuiz_PublicId] ON [onb].[CandidateOnboardingQuiz] ([PublicId]);
GO

-- onb.CandidateOnboardingPolicy: Policies the candidate must accept.
IF OBJECT_ID(N'onb.CandidateOnboardingPolicy', N'U') IS NULL
BEGIN
    CREATE TABLE [onb].[CandidateOnboardingPolicy] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_onb_CandidateOnboardingPolicy] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingPolicy_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Title] nvarchar(300) NOT NULL,
        [Category] nvarchar(100) NULL,
        [ContentHtml] nvarchar(max) NOT NULL,
        [PolicyVersion] int NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingPolicy_PolicyVersion] DEFAULT (1),
        [EffectiveDate] date NULL,
        [IsMandatory] bit NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingPolicy_IsMandatory] DEFAULT (1),
        [DisplayOrder] int NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingPolicy_DisplayOrder] DEFAULT (1),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingPolicy_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingPolicy_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingPolicy_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_CandidateOnboardingPolicy_PublicId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingPolicy'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_CandidateOnboardingPolicy_PublicId] ON [onb].[CandidateOnboardingPolicy] ([PublicId]);
GO

-- onb.CandidateOnboardingVideo: Induction videos.
IF OBJECT_ID(N'onb.CandidateOnboardingVideo', N'U') IS NULL
BEGIN
    CREATE TABLE [onb].[CandidateOnboardingVideo] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_onb_CandidateOnboardingVideo] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingVideo_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Title] nvarchar(300) NOT NULL,
        [Description] nvarchar(2000) NULL,
        [YoutubeUrl] nvarchar(500) NOT NULL,
        [YoutubeVideoId] nvarchar(32) NOT NULL,
        [RequiredWatchPercent] int NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingVideo_RequiredWatchPercent] DEFAULT (80),
        [DisplayOrder] int NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingVideo_DisplayOrder] DEFAULT (1),
        [IsMandatory] bit NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingVideo_IsMandatory] DEFAULT (1),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingVideo_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingVideo_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingVideo_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_CandidateOnboardingVideo_PublicId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingVideo'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_CandidateOnboardingVideo_PublicId] ON [onb].[CandidateOnboardingVideo] ([PublicId]);
GO

-- onb.CandidateOnboardingTemplate: Portal journey. Policies, videos and documents are link tables (no GUID arrays).
IF OBJECT_ID(N'onb.CandidateOnboardingTemplate', N'U') IS NULL
BEGIN
    CREATE TABLE [onb].[CandidateOnboardingTemplate] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_onb_CandidateOnboardingTemplate] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingTemplate_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [Description] nvarchar(1000) NULL,
        [IsDefault] bit NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingTemplate_IsDefault] DEFAULT (0),
        [StepsJson] nvarchar(max) NOT NULL CONSTRAINT [CK_onb_CandidateOnboardingTemplate_StepsJson_Json] CHECK ([StepsJson] IS NULL OR ISJSON([StepsJson]) = 1),
        [CandidateOnboardingQuizId] bigint NULL,
        [PassingPercent] decimal(5,2) NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingTemplate_PassingPercent] DEFAULT (70),
        [MaxQuizAttempts] int NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingTemplate_MaxQuizAttempts] DEFAULT (3),
        [RequiredVideoWatchPercent] int NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingTemplate_RequiredVideoWatchPercent] DEFAULT (80),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingTemplate_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingTemplate_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingTemplate_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_CandidateOnboardingTemplate_Name' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingTemplate'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_CandidateOnboardingTemplate_Name] ON [onb].[CandidateOnboardingTemplate] ([CompanyId], [Name]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_CandidateOnboardingTemplate_CandidateOnboardingQuizId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingTemplate'))
    CREATE NONCLUSTERED INDEX [IX_onb_CandidateOnboardingTemplate_CandidateOnboardingQuizId] ON [onb].[CandidateOnboardingTemplate] ([CandidateOnboardingQuizId]) WHERE [CandidateOnboardingQuizId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_CandidateOnboardingTemplate_PublicId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingTemplate'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_CandidateOnboardingTemplate_PublicId] ON [onb].[CandidateOnboardingTemplate] ([PublicId]);
GO

-- onb.CandidateOnboardingTemplatePolicy: Replaces PolicyGuidsJson.
IF OBJECT_ID(N'onb.CandidateOnboardingTemplatePolicy', N'U') IS NULL
BEGIN
    CREATE TABLE [onb].[CandidateOnboardingTemplatePolicy] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_onb_CandidateOnboardingTemplatePolicy] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingTemplatePolicy_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [CandidateOnboardingTemplateId] bigint NOT NULL,
        [CandidateOnboardingPolicyId] bigint NOT NULL,
        [SortOrder] int NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingTemplatePolicy_SortOrder] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingTemplatePolicy_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingTemplatePolicy_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_CandidateOnboardingTemplatePolicy_CandidateOnboardingTemplateId_CandidateOnboardingPolicyId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingTemplatePolicy'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_CandidateOnboardingTemplatePolicy_CandidateOnboardingTemplateId_CandidateOnboardingPolicyId] ON [onb].[CandidateOnboardingTemplatePolicy] ([CompanyId], [CandidateOnboardingTemplateId], [CandidateOnboardingPolicyId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_CandidateOnboardingTemplatePolicy_CandidateOnboardingPolicyId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingTemplatePolicy'))
    CREATE NONCLUSTERED INDEX [IX_onb_CandidateOnboardingTemplatePolicy_CandidateOnboardingPolicyId] ON [onb].[CandidateOnboardingTemplatePolicy] ([CandidateOnboardingPolicyId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_CandidateOnboardingTemplatePolicy_PublicId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingTemplatePolicy'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_CandidateOnboardingTemplatePolicy_PublicId] ON [onb].[CandidateOnboardingTemplatePolicy] ([PublicId]);
GO

-- onb.CandidateOnboardingTemplateVideo: Replaces VideoGuidsJson.
IF OBJECT_ID(N'onb.CandidateOnboardingTemplateVideo', N'U') IS NULL
BEGIN
    CREATE TABLE [onb].[CandidateOnboardingTemplateVideo] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_onb_CandidateOnboardingTemplateVideo] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingTemplateVideo_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [CandidateOnboardingTemplateId] bigint NOT NULL,
        [CandidateOnboardingVideoId] bigint NOT NULL,
        [SortOrder] int NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingTemplateVideo_SortOrder] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingTemplateVideo_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingTemplateVideo_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_CandidateOnboardingTemplateVideo_CandidateOnboardingTemplateId_CandidateOnboardingVideoId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingTemplateVideo'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_CandidateOnboardingTemplateVideo_CandidateOnboardingTemplateId_CandidateOnboardingVideoId] ON [onb].[CandidateOnboardingTemplateVideo] ([CompanyId], [CandidateOnboardingTemplateId], [CandidateOnboardingVideoId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_CandidateOnboardingTemplateVideo_CandidateOnboardingVideoId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingTemplateVideo'))
    CREATE NONCLUSTERED INDEX [IX_onb_CandidateOnboardingTemplateVideo_CandidateOnboardingVideoId] ON [onb].[CandidateOnboardingTemplateVideo] ([CandidateOnboardingVideoId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_CandidateOnboardingTemplateVideo_PublicId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingTemplateVideo'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_CandidateOnboardingTemplateVideo_PublicId] ON [onb].[CandidateOnboardingTemplateVideo] ([PublicId]);
GO

-- onb.CandidateOnboardingTemplateDocument: Replaces RequiredDocumentTypesJson.
IF OBJECT_ID(N'onb.CandidateOnboardingTemplateDocument', N'U') IS NULL
BEGIN
    CREATE TABLE [onb].[CandidateOnboardingTemplateDocument] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_onb_CandidateOnboardingTemplateDocument] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingTemplateDocument_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [CandidateOnboardingTemplateId] bigint NOT NULL,
        [DocumentType] nvarchar(100) NOT NULL,
        [IsMandatory] bit NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingTemplateDocument_IsMandatory] DEFAULT (1),
        [SortOrder] int NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingTemplateDocument_SortOrder] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingTemplateDocument_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingTemplateDocument_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_CandidateOnboardingTemplateDocument_CandidateOnboardingTemplateId_DocumentType' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingTemplateDocument'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_CandidateOnboardingTemplateDocument_CandidateOnboardingTemplateId_DocumentType] ON [onb].[CandidateOnboardingTemplateDocument] ([CompanyId], [CandidateOnboardingTemplateId], [DocumentType]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_CandidateOnboardingTemplateDocument_PublicId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingTemplateDocument'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_CandidateOnboardingTemplateDocument_PublicId] ON [onb].[CandidateOnboardingTemplateDocument] ([PublicId]);
GO

-- onb.CandidateOnboardingInvitation: Invitation sent to a joiner. Token lookup is global (anonymous).
IF OBJECT_ID(N'onb.CandidateOnboardingInvitation', N'U') IS NULL
BEGIN
    CREATE TABLE [onb].[CandidateOnboardingInvitation] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_onb_CandidateOnboardingInvitation] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingInvitation_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [CandidateOnboardingTemplateId] bigint NOT NULL,
        [CandidateId] bigint NULL,
        [FirstName] nvarchar(128) NOT NULL,
        [LastName] nvarchar(128) NOT NULL,
        [PersonalEmail] nvarchar(256) NOT NULL,
        [Status] nvarchar(40) NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingInvitation_Status] DEFAULT (N'Draft'),
        [ExpiresAt] datetime2(3) NOT NULL,
        [Remarks] nvarchar(1000) NULL,
        [ProfileJson] nvarchar(max) NULL CONSTRAINT [CK_onb_CandidateOnboardingInvitation_ProfileJson_Json] CHECK ([ProfileJson] IS NULL OR ISJSON([ProfileJson]) = 1),
        [ProgressJson] nvarchar(max) NULL CONSTRAINT [CK_onb_CandidateOnboardingInvitation_ProgressJson_Json] CHECK ([ProgressJson] IS NULL OR ISJSON([ProgressJson]) = 1),
        [TokenHash] nvarchar(128) NULL,
        [TokenHint] nvarchar(16) NULL,
        [CorrectionTokenHash] nvarchar(128) NULL,
        [CorrectionExpiresAt] datetime2(3) NULL,
        [OpenedAt] datetime2(3) NULL,
        [SubmittedAt] datetime2(3) NULL,
        [ApprovedAt] datetime2(3) NULL,
        [RejectedAt] datetime2(3) NULL,
        [ConvertedEmployeeId] bigint NULL,
        [ConvertedAt] datetime2(3) NULL,
        [LastActivityAt] datetime2(3) NULL,
        [SubmittedIp] nvarchar(64) NULL,
        [SubmittedUserAgent] nvarchar(512) NULL,
        [ReviewerRemarks] nvarchar(2000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingInvitation_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingInvitation_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_CandidateOnboardingInvitation_TokenHash' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingInvitation'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_CandidateOnboardingInvitation_TokenHash] ON [onb].[CandidateOnboardingInvitation] ([TokenHash]) WHERE [IsDeleted] = 0 AND [TokenHash] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_CandidateOnboardingInvitation_Status' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingInvitation'))
    CREATE NONCLUSTERED INDEX [IX_onb_CandidateOnboardingInvitation_Status] ON [onb].[CandidateOnboardingInvitation] ([CompanyId], [Status]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_CandidateOnboardingInvitation_PersonalEmail' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingInvitation'))
    CREATE NONCLUSTERED INDEX [IX_onb_CandidateOnboardingInvitation_PersonalEmail] ON [onb].[CandidateOnboardingInvitation] ([CompanyId], [PersonalEmail]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_CandidateOnboardingInvitation_CandidateOnboardingTemplateId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingInvitation'))
    CREATE NONCLUSTERED INDEX [IX_onb_CandidateOnboardingInvitation_CandidateOnboardingTemplateId] ON [onb].[CandidateOnboardingInvitation] ([CandidateOnboardingTemplateId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_CandidateOnboardingInvitation_CandidateId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingInvitation'))
    CREATE NONCLUSTERED INDEX [IX_onb_CandidateOnboardingInvitation_CandidateId] ON [onb].[CandidateOnboardingInvitation] ([CandidateId]) WHERE [CandidateId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_CandidateOnboardingInvitation_ConvertedEmployeeId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingInvitation'))
    CREATE NONCLUSTERED INDEX [IX_onb_CandidateOnboardingInvitation_ConvertedEmployeeId] ON [onb].[CandidateOnboardingInvitation] ([ConvertedEmployeeId]) WHERE [ConvertedEmployeeId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_CandidateOnboardingInvitation_PublicId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingInvitation'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_CandidateOnboardingInvitation_PublicId] ON [onb].[CandidateOnboardingInvitation] ([PublicId]);
GO

-- onb.CandidateOnboardingDocument: Uploaded joining documents.
IF OBJECT_ID(N'onb.CandidateOnboardingDocument', N'U') IS NULL
BEGIN
    CREATE TABLE [onb].[CandidateOnboardingDocument] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_onb_CandidateOnboardingDocument] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingDocument_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [CandidateOnboardingInvitationId] bigint NOT NULL,
        [DocumentType] nvarchar(100) NOT NULL,
        [FileStorageId] bigint NOT NULL,
        [Status] nvarchar(40) NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingDocument_Status] DEFAULT (N'Pending'),
        [Remarks] nvarchar(1000) NULL,
        [VerifiedByUserId] bigint NULL,
        [VerifiedAt] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingDocument_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingDocument_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_CandidateOnboardingDocument_CandidateOnboardingInvitationId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingDocument'))
    CREATE NONCLUSTERED INDEX [IX_onb_CandidateOnboardingDocument_CandidateOnboardingInvitationId] ON [onb].[CandidateOnboardingDocument] ([CandidateOnboardingInvitationId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_CandidateOnboardingDocument_FileStorageId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingDocument'))
    CREATE NONCLUSTERED INDEX [IX_onb_CandidateOnboardingDocument_FileStorageId] ON [onb].[CandidateOnboardingDocument] ([FileStorageId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_CandidateOnboardingDocument_VerifiedByUserId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingDocument'))
    CREATE NONCLUSTERED INDEX [IX_onb_CandidateOnboardingDocument_VerifiedByUserId] ON [onb].[CandidateOnboardingDocument] ([VerifiedByUserId]) WHERE [VerifiedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_CandidateOnboardingDocument_PublicId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingDocument'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_CandidateOnboardingDocument_PublicId] ON [onb].[CandidateOnboardingDocument] ([PublicId]);
GO

-- onb.CandidateOnboardingPolicyAck: Policy acceptance evidence.
IF OBJECT_ID(N'onb.CandidateOnboardingPolicyAck', N'U') IS NULL
BEGIN
    CREATE TABLE [onb].[CandidateOnboardingPolicyAck] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_onb_CandidateOnboardingPolicyAck] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingPolicyAck_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [CandidateOnboardingInvitationId] bigint NOT NULL,
        [CandidateOnboardingPolicyId] bigint NOT NULL,
        [PolicyVersion] int NOT NULL,
        [AcceptedName] nvarchar(256) NOT NULL,
        [AcceptedAt] datetime2(3) NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingPolicyAck_AcceptedAt] DEFAULT (SYSUTCDATETIME()),
        [IpAddress] nvarchar(64) NULL,
        [UserAgent] nvarchar(512) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingPolicyAck_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingPolicyAck_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_CandidateOnboardingPolicyAck_CandidateOnboardingInvitationId_CandidateOnboardingPolicyId_PolicyVersion' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingPolicyAck'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_CandidateOnboardingPolicyAck_CandidateOnboardingInvitationId_CandidateOnboardingPolicyId_PolicyVersion] ON [onb].[CandidateOnboardingPolicyAck] ([CompanyId], [CandidateOnboardingInvitationId], [CandidateOnboardingPolicyId], [PolicyVersion]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_CandidateOnboardingPolicyAck_CandidateOnboardingPolicyId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingPolicyAck'))
    CREATE NONCLUSTERED INDEX [IX_onb_CandidateOnboardingPolicyAck_CandidateOnboardingPolicyId] ON [onb].[CandidateOnboardingPolicyAck] ([CandidateOnboardingPolicyId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_CandidateOnboardingPolicyAck_PublicId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingPolicyAck'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_CandidateOnboardingPolicyAck_PublicId] ON [onb].[CandidateOnboardingPolicyAck] ([PublicId]);
GO

-- onb.CandidateOnboardingQuizAttempt: Quiz attempts.
IF OBJECT_ID(N'onb.CandidateOnboardingQuizAttempt', N'U') IS NULL
BEGIN
    CREATE TABLE [onb].[CandidateOnboardingQuizAttempt] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_onb_CandidateOnboardingQuizAttempt] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingQuizAttempt_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [CandidateOnboardingInvitationId] bigint NOT NULL,
        [CandidateOnboardingQuizId] bigint NOT NULL,
        [AttemptNumber] int NOT NULL,
        [AnswersJson] nvarchar(max) NOT NULL CONSTRAINT [CK_onb_CandidateOnboardingQuizAttempt_AnswersJson_Json] CHECK ([AnswersJson] IS NULL OR ISJSON([AnswersJson]) = 1),
        [Score] decimal(9,2) NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingQuizAttempt_Score] DEFAULT (0),
        [ScorePercent] decimal(5,2) NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingQuizAttempt_ScorePercent] DEFAULT (0),
        [Passed] bit NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingQuizAttempt_Passed] DEFAULT (0),
        [StartedAt] datetime2(3) NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingQuizAttempt_StartedAt] DEFAULT (SYSUTCDATETIME()),
        [CompletedAt] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingQuizAttempt_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingQuizAttempt_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_CandidateOnboardingQuizAttempt_CandidateOnboardingInvitationId_CandidateOnboardingQuizId_AttemptNumber' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingQuizAttempt'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_CandidateOnboardingQuizAttempt_CandidateOnboardingInvitationId_CandidateOnboardingQuizId_AttemptNumber] ON [onb].[CandidateOnboardingQuizAttempt] ([CompanyId], [CandidateOnboardingInvitationId], [CandidateOnboardingQuizId], [AttemptNumber]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_CandidateOnboardingQuizAttempt_CandidateOnboardingQuizId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingQuizAttempt'))
    CREATE NONCLUSTERED INDEX [IX_onb_CandidateOnboardingQuizAttempt_CandidateOnboardingQuizId] ON [onb].[CandidateOnboardingQuizAttempt] ([CandidateOnboardingQuizId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_CandidateOnboardingQuizAttempt_PublicId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingQuizAttempt'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_CandidateOnboardingQuizAttempt_PublicId] ON [onb].[CandidateOnboardingQuizAttempt] ([PublicId]);
GO

-- onb.CandidateOnboardingQuizOverride: HR overrides of quiz limits.
IF OBJECT_ID(N'onb.CandidateOnboardingQuizOverride', N'U') IS NULL
BEGIN
    CREATE TABLE [onb].[CandidateOnboardingQuizOverride] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_onb_CandidateOnboardingQuizOverride] PRIMARY KEY,
        [CompanyId] bigint NOT NULL,
        [CandidateOnboardingInvitationId] bigint NOT NULL,
        [CandidateOnboardingQuizId] bigint NOT NULL,
        [Action] nvarchar(40) NOT NULL,
        [ExtraAttempts] int NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingQuizOverride_ExtraAttempts] DEFAULT (0),
        [Remarks] nvarchar(1000) NULL,
        [CreatedByEmail] nvarchar(256) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingQuizOverride_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_CandidateOnboardingQuizOverride_CandidateOnboardingInvitationId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingQuizOverride'))
    CREATE NONCLUSTERED INDEX [IX_onb_CandidateOnboardingQuizOverride_CandidateOnboardingInvitationId] ON [onb].[CandidateOnboardingQuizOverride] ([CandidateOnboardingInvitationId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_CandidateOnboardingQuizOverride_CandidateOnboardingQuizId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingQuizOverride'))
    CREATE NONCLUSTERED INDEX [IX_onb_CandidateOnboardingQuizOverride_CandidateOnboardingQuizId] ON [onb].[CandidateOnboardingQuizOverride] ([CandidateOnboardingQuizId]);
GO

-- onb.CandidateOnboardingVideoProgress: Video watch progress.
IF OBJECT_ID(N'onb.CandidateOnboardingVideoProgress', N'U') IS NULL
BEGIN
    CREATE TABLE [onb].[CandidateOnboardingVideoProgress] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_onb_CandidateOnboardingVideoProgress] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingVideoProgress_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [CandidateOnboardingInvitationId] bigint NOT NULL,
        [CandidateOnboardingVideoId] bigint NOT NULL,
        [StartedAt] datetime2(3) NULL,
        [LastPositionSeconds] int NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingVideoProgress_LastPositionSeconds] DEFAULT (0),
        [HighestPositionSeconds] int NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingVideoProgress_HighestPositionSeconds] DEFAULT (0),
        [DurationSeconds] int NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingVideoProgress_DurationSeconds] DEFAULT (0),
        [WatchedPercent] decimal(5,2) NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingVideoProgress_WatchedPercent] DEFAULT (0),
        [IsCompleted] bit NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingVideoProgress_IsCompleted] DEFAULT (0),
        [CompletedAt] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingVideoProgress_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingVideoProgress_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_CandidateOnboardingVideoProgress_CandidateOnboardingInvitationId_CandidateOnboardingVideoId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingVideoProgress'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_CandidateOnboardingVideoProgress_CandidateOnboardingInvitationId_CandidateOnboardingVideoId] ON [onb].[CandidateOnboardingVideoProgress] ([CompanyId], [CandidateOnboardingInvitationId], [CandidateOnboardingVideoId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_CandidateOnboardingVideoProgress_CandidateOnboardingVideoId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingVideoProgress'))
    CREATE NONCLUSTERED INDEX [IX_onb_CandidateOnboardingVideoProgress_CandidateOnboardingVideoId] ON [onb].[CandidateOnboardingVideoProgress] ([CandidateOnboardingVideoId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onb_CandidateOnboardingVideoProgress_PublicId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingVideoProgress'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_onb_CandidateOnboardingVideoProgress_PublicId] ON [onb].[CandidateOnboardingVideoProgress] ([PublicId]);
GO

-- onb.CandidateOnboardingAudit: Portal audit trail.
IF OBJECT_ID(N'onb.CandidateOnboardingAudit', N'U') IS NULL
BEGIN
    CREATE TABLE [onb].[CandidateOnboardingAudit] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_onb_CandidateOnboardingAudit] PRIMARY KEY,
        [CompanyId] bigint NOT NULL,
        [CandidateOnboardingInvitationId] bigint NOT NULL,
        [Action] nvarchar(100) NOT NULL,
        [ActorType] nvarchar(20) NOT NULL,
        [ActorUserId] bigint NULL,
        [ActorEmail] nvarchar(256) NULL,
        [OldStatus] nvarchar(40) NULL,
        [NewStatus] nvarchar(40) NULL,
        [Remarks] nvarchar(2000) NULL,
        [IpAddress] nvarchar(64) NULL,
        [UserAgent] nvarchar(512) NULL,
        [DetailsJson] nvarchar(max) NULL CONSTRAINT [CK_onb_CandidateOnboardingAudit_DetailsJson_Json] CHECK ([DetailsJson] IS NULL OR ISJSON([DetailsJson]) = 1),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_onb_CandidateOnboardingAudit_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_CandidateOnboardingAudit_CandidateOnboardingInvitationId_CreatedDate' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingAudit'))
    CREATE NONCLUSTERED INDEX [IX_onb_CandidateOnboardingAudit_CandidateOnboardingInvitationId_CreatedDate] ON [onb].[CandidateOnboardingAudit] ([CompanyId], [CandidateOnboardingInvitationId], [CreatedDate]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onb_CandidateOnboardingAudit_ActorUserId' AND object_id = OBJECT_ID(N'onb.CandidateOnboardingAudit'))
    CREATE NONCLUSTERED INDEX [IX_onb_CandidateOnboardingAudit_ActorUserId] ON [onb].[CandidateOnboardingAudit] ([ActorUserId]) WHERE [ActorUserId] IS NOT NULL;
GO

