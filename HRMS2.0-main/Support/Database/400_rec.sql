SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET NOCOUNT ON;
GO

-- Module: Recruitment (schema [rec])
-- Generated from tools/db/spec_*.py - do not edit by hand.

-- rec.JobPosting: Job requisitions / postings.
IF OBJECT_ID(N'rec.JobPosting', N'U') IS NULL
BEGIN
    CREATE TABLE [rec].[JobPosting] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_rec_JobPosting] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_rec_JobPosting_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [JobCode] nvarchar(30) NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [DepartmentId] bigint NULL,
        [DesignationId] bigint NULL,
        [BranchId] bigint NULL,
        [EmploymentType] nvarchar(30) NOT NULL CONSTRAINT [DF_rec_JobPosting_EmploymentType] DEFAULT (N'FullTime'),
        [Openings] int NOT NULL CONSTRAINT [DF_rec_JobPosting_Openings] DEFAULT (1),
        [MinExperienceYears] decimal(4,1) NULL,
        [MaxExperienceYears] decimal(4,1) NULL,
        [SalaryMin] decimal(18,2) NULL,
        [SalaryMax] decimal(18,2) NULL,
        [Description] nvarchar(max) NULL,
        [Requirements] nvarchar(max) NULL,
        [PostedDate] date NULL,
        [ClosingDate] date NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_rec_JobPosting_Status] DEFAULT (N'Draft'),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_rec_JobPosting_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_rec_JobPosting_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [CK_rec_JobPosting_Salary] CHECK ([SalaryMax] IS NULL OR [SalaryMin] IS NULL OR [SalaryMax] >= [SalaryMin]),
        CONSTRAINT [CK_rec_JobPosting_Experience] CHECK ([MaxExperienceYears] IS NULL OR [MinExperienceYears] IS NULL OR [MaxExperienceYears] >= [MinExperienceYears])
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_rec_JobPosting_JobCode' AND object_id = OBJECT_ID(N'rec.JobPosting'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_rec_JobPosting_JobCode] ON [rec].[JobPosting] ([CompanyId], [JobCode]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_rec_JobPosting_Status' AND object_id = OBJECT_ID(N'rec.JobPosting'))
    CREATE NONCLUSTERED INDEX [IX_rec_JobPosting_Status] ON [rec].[JobPosting] ([CompanyId], [Status]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_rec_JobPosting_DepartmentId' AND object_id = OBJECT_ID(N'rec.JobPosting'))
    CREATE NONCLUSTERED INDEX [IX_rec_JobPosting_DepartmentId] ON [rec].[JobPosting] ([DepartmentId]) WHERE [DepartmentId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_rec_JobPosting_DesignationId' AND object_id = OBJECT_ID(N'rec.JobPosting'))
    CREATE NONCLUSTERED INDEX [IX_rec_JobPosting_DesignationId] ON [rec].[JobPosting] ([DesignationId]) WHERE [DesignationId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_rec_JobPosting_BranchId' AND object_id = OBJECT_ID(N'rec.JobPosting'))
    CREATE NONCLUSTERED INDEX [IX_rec_JobPosting_BranchId] ON [rec].[JobPosting] ([BranchId]) WHERE [BranchId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_rec_JobPosting_PublicId' AND object_id = OBJECT_ID(N'rec.JobPosting'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_rec_JobPosting_PublicId] ON [rec].[JobPosting] ([PublicId]);
GO

-- rec.Candidate: Applicants.
IF OBJECT_ID(N'rec.Candidate', N'U') IS NULL
BEGIN
    CREATE TABLE [rec].[Candidate] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_rec_Candidate] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_rec_Candidate_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [JobPostingId] bigint NULL,
        [FirstName] nvarchar(100) NOT NULL,
        [LastName] nvarchar(100) NOT NULL,
        [Email] nvarchar(256) NOT NULL,
        [Phone] nvarchar(30) NULL,
        [ResumeFileId] bigint NULL,
        [ExperienceYears] decimal(4,1) NULL,
        [CurrentEmployer] nvarchar(200) NULL,
        [ExpectedSalary] decimal(18,2) NULL,
        [Source] nvarchar(60) NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_rec_Candidate_Status] DEFAULT (N'Applied'),
        [Notes] nvarchar(2000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_rec_Candidate_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_rec_Candidate_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_rec_Candidate_JobPostingId_Email' AND object_id = OBJECT_ID(N'rec.Candidate'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_rec_Candidate_JobPostingId_Email] ON [rec].[Candidate] ([CompanyId], [JobPostingId], [Email]) WHERE [IsDeleted] = 0 AND [JobPostingId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_rec_Candidate_Status' AND object_id = OBJECT_ID(N'rec.Candidate'))
    CREATE NONCLUSTERED INDEX [IX_rec_Candidate_Status] ON [rec].[Candidate] ([CompanyId], [Status]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_rec_Candidate_Email' AND object_id = OBJECT_ID(N'rec.Candidate'))
    CREATE NONCLUSTERED INDEX [IX_rec_Candidate_Email] ON [rec].[Candidate] ([CompanyId], [Email]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_rec_Candidate_ResumeFileId' AND object_id = OBJECT_ID(N'rec.Candidate'))
    CREATE NONCLUSTERED INDEX [IX_rec_Candidate_ResumeFileId] ON [rec].[Candidate] ([ResumeFileId]) WHERE [ResumeFileId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_rec_Candidate_PublicId' AND object_id = OBJECT_ID(N'rec.Candidate'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_rec_Candidate_PublicId] ON [rec].[Candidate] ([PublicId]);
GO

-- rec.CandidateDocument: Documents requested / received from candidates.
IF OBJECT_ID(N'rec.CandidateDocument', N'U') IS NULL
BEGIN
    CREATE TABLE [rec].[CandidateDocument] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_rec_CandidateDocument] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_rec_CandidateDocument_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [CandidateId] bigint NOT NULL,
        [DocumentType] nvarchar(100) NOT NULL,
        [DocumentName] nvarchar(260) NULL,
        [FileStorageId] bigint NULL,
        [Status] nvarchar(40) NOT NULL CONSTRAINT [DF_rec_CandidateDocument_Status] DEFAULT (N'Requested'),
        [Notes] nvarchar(1000) NULL,
        [IsArchived] bit NOT NULL CONSTRAINT [DF_rec_CandidateDocument_IsArchived] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_rec_CandidateDocument_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_rec_CandidateDocument_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_rec_CandidateDocument_CandidateId' AND object_id = OBJECT_ID(N'rec.CandidateDocument'))
    CREATE NONCLUSTERED INDEX [IX_rec_CandidateDocument_CandidateId] ON [rec].[CandidateDocument] ([CandidateId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_rec_CandidateDocument_FileStorageId' AND object_id = OBJECT_ID(N'rec.CandidateDocument'))
    CREATE NONCLUSTERED INDEX [IX_rec_CandidateDocument_FileStorageId] ON [rec].[CandidateDocument] ([FileStorageId]) WHERE [FileStorageId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_rec_CandidateDocument_PublicId' AND object_id = OBJECT_ID(N'rec.CandidateDocument'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_rec_CandidateDocument_PublicId] ON [rec].[CandidateDocument] ([PublicId]);
GO

-- rec.CandidateResumeIndex: Parsed resume text for search.
IF OBJECT_ID(N'rec.CandidateResumeIndex', N'U') IS NULL
BEGIN
    CREATE TABLE [rec].[CandidateResumeIndex] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_rec_CandidateResumeIndex] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_rec_CandidateResumeIndex_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [CandidateId] bigint NOT NULL,
        [FileStorageId] bigint NOT NULL,
        [ParsedText] nvarchar(max) NULL,
        [SkillsExtracted] nvarchar(2000) NULL,
        [ParsedDate] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_rec_CandidateResumeIndex_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_rec_CandidateResumeIndex_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_rec_CandidateResumeIndex_CandidateId' AND object_id = OBJECT_ID(N'rec.CandidateResumeIndex'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_rec_CandidateResumeIndex_CandidateId] ON [rec].[CandidateResumeIndex] ([CompanyId], [CandidateId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_rec_CandidateResumeIndex_FileStorageId' AND object_id = OBJECT_ID(N'rec.CandidateResumeIndex'))
    CREATE NONCLUSTERED INDEX [IX_rec_CandidateResumeIndex_FileStorageId] ON [rec].[CandidateResumeIndex] ([FileStorageId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_rec_CandidateResumeIndex_PublicId' AND object_id = OBJECT_ID(N'rec.CandidateResumeIndex'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_rec_CandidateResumeIndex_PublicId] ON [rec].[CandidateResumeIndex] ([PublicId]);
GO

-- rec.Interview: Interview rounds.
IF OBJECT_ID(N'rec.Interview', N'U') IS NULL
BEGIN
    CREATE TABLE [rec].[Interview] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_rec_Interview] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_rec_Interview_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [CandidateId] bigint NOT NULL,
        [InterviewRound] int NOT NULL CONSTRAINT [DF_rec_Interview_InterviewRound] DEFAULT (1),
        [ScheduledDate] datetime2(3) NOT NULL,
        [InterviewerUserId] bigint NULL,
        [InterviewType] nvarchar(30) NULL,
        [Location] nvarchar(200) NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_rec_Interview_Status] DEFAULT (N'Scheduled'),
        [Rating] tinyint NULL,
        [Feedback] nvarchar(2000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_rec_Interview_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_rec_Interview_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [CK_rec_Interview_Rating] CHECK ([Rating] IS NULL OR [Rating] BETWEEN 1 AND 5)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_rec_Interview_CandidateId_InterviewRound' AND object_id = OBJECT_ID(N'rec.Interview'))
    CREATE NONCLUSTERED INDEX [IX_rec_Interview_CandidateId_InterviewRound] ON [rec].[Interview] ([CompanyId], [CandidateId], [InterviewRound]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_rec_Interview_ScheduledDate' AND object_id = OBJECT_ID(N'rec.Interview'))
    CREATE NONCLUSTERED INDEX [IX_rec_Interview_ScheduledDate] ON [rec].[Interview] ([CompanyId], [ScheduledDate]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_rec_Interview_InterviewerUserId' AND object_id = OBJECT_ID(N'rec.Interview'))
    CREATE NONCLUSTERED INDEX [IX_rec_Interview_InterviewerUserId] ON [rec].[Interview] ([InterviewerUserId]) WHERE [InterviewerUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_rec_Interview_PublicId' AND object_id = OBJECT_ID(N'rec.Interview'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_rec_Interview_PublicId] ON [rec].[Interview] ([PublicId]);
GO

-- rec.OfferLetter: Offer letters.
IF OBJECT_ID(N'rec.OfferLetter', N'U') IS NULL
BEGIN
    CREATE TABLE [rec].[OfferLetter] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_rec_OfferLetter] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_rec_OfferLetter_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [CandidateId] bigint NULL,
        [OfferNumber] nvarchar(50) NOT NULL,
        [OfferDate] date NOT NULL,
        [JoinDate] date NULL,
        [DesignationId] bigint NULL,
        [DepartmentId] bigint NULL,
        [OfferedSalary] decimal(18,2) NOT NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_rec_OfferLetter_Status] DEFAULT (N'Draft'),
        [ExpiryDate] date NULL,
        [DocumentFileId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_rec_OfferLetter_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_rec_OfferLetter_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_rec_OfferLetter_OfferNumber' AND object_id = OBJECT_ID(N'rec.OfferLetter'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_rec_OfferLetter_OfferNumber] ON [rec].[OfferLetter] ([CompanyId], [OfferNumber]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_rec_OfferLetter_CandidateId' AND object_id = OBJECT_ID(N'rec.OfferLetter'))
    CREATE NONCLUSTERED INDEX [IX_rec_OfferLetter_CandidateId] ON [rec].[OfferLetter] ([CandidateId]) WHERE [CandidateId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_rec_OfferLetter_DesignationId' AND object_id = OBJECT_ID(N'rec.OfferLetter'))
    CREATE NONCLUSTERED INDEX [IX_rec_OfferLetter_DesignationId] ON [rec].[OfferLetter] ([DesignationId]) WHERE [DesignationId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_rec_OfferLetter_DepartmentId' AND object_id = OBJECT_ID(N'rec.OfferLetter'))
    CREATE NONCLUSTERED INDEX [IX_rec_OfferLetter_DepartmentId] ON [rec].[OfferLetter] ([DepartmentId]) WHERE [DepartmentId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_rec_OfferLetter_DocumentFileId' AND object_id = OBJECT_ID(N'rec.OfferLetter'))
    CREATE NONCLUSTERED INDEX [IX_rec_OfferLetter_DocumentFileId] ON [rec].[OfferLetter] ([DocumentFileId]) WHERE [DocumentFileId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_rec_OfferLetter_PublicId' AND object_id = OBJECT_ID(N'rec.OfferLetter'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_rec_OfferLetter_PublicId] ON [rec].[OfferLetter] ([PublicId]);
GO

