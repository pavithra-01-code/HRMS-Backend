-- ATS module extension. Non-destructive. Reuses rec.Candidate, JobPosting, Interview, OfferLetter, CandidateDocument.
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'rec.AtsConfigItem', N'U') IS NULL
BEGIN
    CREATE TABLE [rec].[AtsConfigItem] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_rec_AtsConfigItem] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_rec_AtsConfigItem_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Category] nvarchar(40) NOT NULL,
        [Code] nvarchar(60) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [PayloadJson] nvarchar(max) NOT NULL CONSTRAINT [DF_rec_AtsConfigItem_Payload] DEFAULT (N'{}'),
        [IsActive] bit NOT NULL CONSTRAINT [DF_rec_AtsConfigItem_IsActive] DEFAULT (1),
        [SortOrder] int NOT NULL CONSTRAINT [DF_rec_AtsConfigItem_Sort] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_rec_AtsConfigItem_Created] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_rec_AtsConfigItem_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
    CREATE UNIQUE INDEX [UX_rec_AtsConfigItem_PublicId] ON [rec].[AtsConfigItem]([PublicId]);
    CREATE UNIQUE INDEX [UX_rec_AtsConfigItem_Code] ON [rec].[AtsConfigItem]([CompanyId], [Category], [Code]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'rec.JobRequisition', N'U') IS NULL
BEGIN
    CREATE TABLE [rec].[JobRequisition] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_rec_JobRequisition] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_rec_JobRequisition_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [JobCode] nvarchar(30) NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [HiringType] nvarchar(30) NOT NULL CONSTRAINT [DF_rec_JobRequisition_HiringType] DEFAULT (N'New'),
        [Openings] int NOT NULL CONSTRAINT [DF_rec_JobRequisition_Openings] DEFAULT (1),
        [Filled] int NOT NULL CONSTRAINT [DF_rec_JobRequisition_Filled] DEFAULT (0),
        [DepartmentId] bigint NULL,
        [DesignationId] bigint NULL,
        [HiringManagerEmployeeId] bigint NULL,
        [ReportingManagerEmployeeId] bigint NULL,
        [Skills] nvarchar(500) NULL,
        [Description] nvarchar(max) NULL,
        [PostJob] bit NOT NULL CONSTRAINT [DF_rec_JobRequisition_PostJob] DEFAULT (0),
        [PostingLinksJson] nvarchar(max) NULL,
        [JobPostingId] bigint NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_rec_JobRequisition_Status] DEFAULT (N'Draft'),
        [ApprovalStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_rec_JobRequisition_Approval] DEFAULT (N'Draft'),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_rec_JobRequisition_Created] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_rec_JobRequisition_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
    CREATE UNIQUE INDEX [UX_rec_JobRequisition_PublicId] ON [rec].[JobRequisition]([PublicId]);
    CREATE UNIQUE INDEX [UX_rec_JobRequisition_JobCode] ON [rec].[JobRequisition]([CompanyId], [JobCode]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'rec.JobApplication', N'U') IS NULL
BEGIN
    CREATE TABLE [rec].[JobApplication] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_rec_JobApplication] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_rec_JobApplication_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [CandidateId] bigint NOT NULL,
        [JobRequisitionId] bigint NOT NULL,
        [Stage] nvarchar(40) NOT NULL CONSTRAINT [DF_rec_JobApplication_Stage] DEFAULT (N'Applied'),
        [Source] nvarchar(60) NULL,
        [ReferringEmployeeCode] nvarchar(40) NULL,
        [Gender] nvarchar(20) NULL,
        [Location] nvarchar(120) NULL,
        [ExperienceYears] decimal(4,1) NULL,
        [ExperienceMonths] int NULL,
        [CurrentCtc] decimal(18,2) NULL,
        [ExpectedCtc] decimal(18,2) NULL,
        [Skills] nvarchar(500) NULL,
        [Remarks] nvarchar(2000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_rec_JobApplication_Created] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_rec_JobApplication_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
    CREATE UNIQUE INDEX [UX_rec_JobApplication_PublicId] ON [rec].[JobApplication]([PublicId]);
    CREATE UNIQUE INDEX [UX_rec_JobApplication_Pair] ON [rec].[JobApplication]([CompanyId], [CandidateId], [JobRequisitionId]) WHERE [IsDeleted] = 0;
    CREATE INDEX [IX_rec_JobApplication_Stage] ON [rec].[JobApplication]([CompanyId], [Stage]) WHERE [IsDeleted] = 0;
END
GO

IF OBJECT_ID(N'rec.ApplicationStageHistory', N'U') IS NULL
BEGIN
    CREATE TABLE [rec].[ApplicationStageHistory] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_rec_ApplicationStageHistory] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_rec_ApplicationStageHistory_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [JobApplicationId] bigint NOT NULL,
        [FromStage] nvarchar(40) NULL,
        [ToStage] nvarchar(40) NOT NULL,
        [Reason] nvarchar(500) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_rec_ApplicationStageHistory_Created] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_rec_ApplicationStageHistory_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
    CREATE INDEX [IX_rec_ApplicationStageHistory_App] ON [rec].[ApplicationStageHistory]([JobApplicationId], [CreatedDate]);
END
GO

IF OBJECT_ID(N'rec.AtsAudit', N'U') IS NULL
BEGIN
    CREATE TABLE [rec].[AtsAudit] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_rec_AtsAudit] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_rec_AtsAudit_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Category] nvarchar(40) NOT NULL,
        [EntityPublicId] uniqueidentifier NULL,
        [Action] nvarchar(60) NOT NULL,
        [PreviousJson] nvarchar(max) NULL,
        [UpdatedJson] nvarchar(max) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_rec_AtsAudit_Created] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_rec_AtsAudit_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
    CREATE INDEX [IX_rec_AtsAudit_Company] ON [rec].[AtsAudit]([CompanyId], [CreatedDate]);
END
GO

IF COL_LENGTH(N'rec.Interview', N'MeetingLink') IS NULL ALTER TABLE [rec].[Interview] ADD [MeetingLink] nvarchar(500) NULL;
IF COL_LENGTH(N'rec.Interview', N'Instructions') IS NULL ALTER TABLE [rec].[Interview] ADD [Instructions] nvarchar(2000) NULL;
IF COL_LENGTH(N'rec.Interview', N'StageName') IS NULL ALTER TABLE [rec].[Interview] ADD [StageName] nvarchar(40) NULL;
IF COL_LENGTH(N'rec.Interview', N'PanelNames') IS NULL ALTER TABLE [rec].[Interview] ADD [PanelNames] nvarchar(300) NULL;
IF COL_LENGTH(N'rec.Interview', N'JobApplicationId') IS NULL ALTER TABLE [rec].[Interview] ADD [JobApplicationId] bigint NULL;
IF COL_LENGTH(N'rec.Interview', N'FeedbackDueAt') IS NULL ALTER TABLE [rec].[Interview] ADD [FeedbackDueAt] datetime2(3) NULL;
IF COL_LENGTH(N'rec.Interview', N'FeedbackSubmittedAt') IS NULL ALTER TABLE [rec].[Interview] ADD [FeedbackSubmittedAt] datetime2(3) NULL;
IF COL_LENGTH(N'rec.Interview', N'Strengths') IS NULL ALTER TABLE [rec].[Interview] ADD [Strengths] nvarchar(2000) NULL;
IF COL_LENGTH(N'rec.Interview', N'Weaknesses') IS NULL ALTER TABLE [rec].[Interview] ADD [Weaknesses] nvarchar(2000) NULL;
IF COL_LENGTH(N'rec.Interview', N'Recommendation') IS NULL ALTER TABLE [rec].[Interview] ADD [Recommendation] nvarchar(40) NULL;
GO

IF COL_LENGTH(N'rec.OfferLetter', N'JobApplicationId') IS NULL ALTER TABLE [rec].[OfferLetter] ADD [JobApplicationId] bigint NULL;
IF COL_LENGTH(N'rec.OfferLetter', N'CandidateResponse') IS NULL ALTER TABLE [rec].[OfferLetter] ADD [CandidateResponse] nvarchar(30) NULL;
IF COL_LENGTH(N'rec.OfferLetter', N'BreakupJson') IS NULL ALTER TABLE [rec].[OfferLetter] ADD [BreakupJson] nvarchar(max) NULL;
IF COL_LENGTH(N'rec.OfferLetter', N'RevisionNumber') IS NULL
    ALTER TABLE [rec].[OfferLetter] ADD [RevisionNumber] int NOT NULL CONSTRAINT [DF_rec_OfferLetter_Revision] DEFAULT (1);
GO
