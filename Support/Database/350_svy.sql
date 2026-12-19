SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET NOCOUNT ON;
GO

-- Module: Surveys & Engagement (schema [svy])
-- Generated from tools/db/spec_*.py - do not edit by hand.

-- svy.Survey: Surveys.
IF OBJECT_ID(N'svy.Survey', N'U') IS NULL
BEGIN
    CREATE TABLE [svy].[Survey] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_svy_Survey] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_svy_Survey_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Description] nvarchar(2000) NULL,
        [SurveyType] nvarchar(60) NOT NULL CONSTRAINT [DF_svy_Survey_SurveyType] DEFAULT (N'Employee Satisfaction Survey'),
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_svy_Survey_Status] DEFAULT (N'Draft'),
        [IsAnonymous] bit NOT NULL CONSTRAINT [DF_svy_Survey_IsAnonymous] DEFAULT (1),
        [OpenDate] datetime2(3) NULL,
        [CloseDate] datetime2(3) NULL,
        [AudienceType] nvarchar(30) NOT NULL CONSTRAINT [DF_svy_Survey_AudienceType] DEFAULT (N'All') CONSTRAINT [CK_svy_Survey_AudienceType] CHECK ([AudienceType] IN (N'All', N'Department', N'Designation')),
        [TargetDepartmentId] bigint NULL,
        [TargetDesignationId] bigint NULL,
        [MinimumResponseThreshold] int NOT NULL CONSTRAINT [DF_svy_Survey_MinimumResponseThreshold] DEFAULT (30),
        [PublishedDate] datetime2(3) NULL,
        [ClosedDate] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_svy_Survey_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_svy_Survey_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_svy_Survey_TargetDepartmentId' AND object_id = OBJECT_ID(N'svy.Survey'))
    CREATE NONCLUSTERED INDEX [IX_svy_Survey_TargetDepartmentId] ON [svy].[Survey] ([TargetDepartmentId]) WHERE [TargetDepartmentId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_svy_Survey_TargetDesignationId' AND object_id = OBJECT_ID(N'svy.Survey'))
    CREATE NONCLUSTERED INDEX [IX_svy_Survey_TargetDesignationId] ON [svy].[Survey] ([TargetDesignationId]) WHERE [TargetDesignationId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_svy_Survey_PublicId' AND object_id = OBJECT_ID(N'svy.Survey'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_svy_Survey_PublicId] ON [svy].[Survey] ([PublicId]);
GO

-- svy.SurveyQuestion: Survey questions.
IF OBJECT_ID(N'svy.SurveyQuestion', N'U') IS NULL
BEGIN
    CREATE TABLE [svy].[SurveyQuestion] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_svy_SurveyQuestion] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_svy_SurveyQuestion_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [SurveyId] bigint NOT NULL,
        [QuestionText] nvarchar(1000) NOT NULL,
        [QuestionType] nvarchar(30) NOT NULL CONSTRAINT [DF_svy_SurveyQuestion_QuestionType] DEFAULT (N'RatingScale'),
        [OptionsJson] nvarchar(max) NULL CONSTRAINT [CK_svy_SurveyQuestion_OptionsJson_Json] CHECK ([OptionsJson] IS NULL OR ISJSON([OptionsJson]) = 1),
        [SortOrder] int NOT NULL CONSTRAINT [DF_svy_SurveyQuestion_SortOrder] DEFAULT (0),
        [IsRequired] bit NOT NULL CONSTRAINT [DF_svy_SurveyQuestion_IsRequired] DEFAULT (1),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_svy_SurveyQuestion_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_svy_SurveyQuestion_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_svy_SurveyQuestion_SurveyId_SortOrder' AND object_id = OBJECT_ID(N'svy.SurveyQuestion'))
    CREATE NONCLUSTERED INDEX [IX_svy_SurveyQuestion_SurveyId_SortOrder] ON [svy].[SurveyQuestion] ([CompanyId], [SurveyId], [SortOrder]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_svy_SurveyQuestion_PublicId' AND object_id = OBJECT_ID(N'svy.SurveyQuestion'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_svy_SurveyQuestion_PublicId] ON [svy].[SurveyQuestion] ([PublicId]);
GO

-- svy.SurveyResponse: One response per employee (EmployeeId NULL when anonymous).
IF OBJECT_ID(N'svy.SurveyResponse', N'U') IS NULL
BEGIN
    CREATE TABLE [svy].[SurveyResponse] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_svy_SurveyResponse] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_svy_SurveyResponse_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [SurveyId] bigint NOT NULL,
        [EmployeeId] bigint NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_svy_SurveyResponse_Status] DEFAULT (N'Draft'),
        [SubmittedDate] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_svy_SurveyResponse_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_svy_SurveyResponse_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_svy_SurveyResponse_SurveyId_EmployeeId' AND object_id = OBJECT_ID(N'svy.SurveyResponse'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_svy_SurveyResponse_SurveyId_EmployeeId] ON [svy].[SurveyResponse] ([CompanyId], [SurveyId], [EmployeeId]) WHERE [IsDeleted] = 0 AND [EmployeeId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_svy_SurveyResponse_EmployeeId' AND object_id = OBJECT_ID(N'svy.SurveyResponse'))
    CREATE NONCLUSTERED INDEX [IX_svy_SurveyResponse_EmployeeId] ON [svy].[SurveyResponse] ([EmployeeId]) WHERE [EmployeeId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_svy_SurveyResponse_PublicId' AND object_id = OBJECT_ID(N'svy.SurveyResponse'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_svy_SurveyResponse_PublicId] ON [svy].[SurveyResponse] ([PublicId]);
GO

-- svy.SurveyAnswer: Answers.
IF OBJECT_ID(N'svy.SurveyAnswer', N'U') IS NULL
BEGIN
    CREATE TABLE [svy].[SurveyAnswer] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_svy_SurveyAnswer] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_svy_SurveyAnswer_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [SurveyResponseId] bigint NOT NULL,
        [SurveyQuestionId] bigint NOT NULL,
        [AnswerText] nvarchar(4000) NULL,
        [NumericValue] decimal(9,2) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_svy_SurveyAnswer_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_svy_SurveyAnswer_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_svy_SurveyAnswer_SurveyResponseId_SurveyQuestionId' AND object_id = OBJECT_ID(N'svy.SurveyAnswer'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_svy_SurveyAnswer_SurveyResponseId_SurveyQuestionId] ON [svy].[SurveyAnswer] ([CompanyId], [SurveyResponseId], [SurveyQuestionId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_svy_SurveyAnswer_SurveyQuestionId' AND object_id = OBJECT_ID(N'svy.SurveyAnswer'))
    CREATE NONCLUSTERED INDEX [IX_svy_SurveyAnswer_SurveyQuestionId] ON [svy].[SurveyAnswer] ([SurveyQuestionId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_svy_SurveyAnswer_PublicId' AND object_id = OBJECT_ID(N'svy.SurveyAnswer'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_svy_SurveyAnswer_PublicId] ON [svy].[SurveyAnswer] ([PublicId]);
GO

-- svy.Announcement: Company announcements.
IF OBJECT_ID(N'svy.Announcement', N'U') IS NULL
BEGIN
    CREATE TABLE [svy].[Announcement] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_svy_Announcement] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_svy_Announcement_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Body] nvarchar(max) NOT NULL,
        [PublishFrom] datetime2(3) NULL,
        [PublishTo] datetime2(3) NULL,
        [IsPinned] bit NOT NULL CONSTRAINT [DF_svy_Announcement_IsPinned] DEFAULT (0),
        [AudienceType] nvarchar(30) NOT NULL CONSTRAINT [DF_svy_Announcement_AudienceType] DEFAULT (N'All') CONSTRAINT [CK_svy_Announcement_AudienceType] CHECK ([AudienceType] IN (N'All', N'Department', N'Branch')),
        [TargetDepartmentId] bigint NULL,
        [TargetBranchId] bigint NULL,
        [PublishedByUserId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_svy_Announcement_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_svy_Announcement_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_svy_Announcement_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_svy_Announcement_PublishFrom' AND object_id = OBJECT_ID(N'svy.Announcement'))
    CREATE NONCLUSTERED INDEX [IX_svy_Announcement_PublishFrom] ON [svy].[Announcement] ([CompanyId], [PublishFrom]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_svy_Announcement_TargetDepartmentId' AND object_id = OBJECT_ID(N'svy.Announcement'))
    CREATE NONCLUSTERED INDEX [IX_svy_Announcement_TargetDepartmentId] ON [svy].[Announcement] ([TargetDepartmentId]) WHERE [TargetDepartmentId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_svy_Announcement_TargetBranchId' AND object_id = OBJECT_ID(N'svy.Announcement'))
    CREATE NONCLUSTERED INDEX [IX_svy_Announcement_TargetBranchId] ON [svy].[Announcement] ([TargetBranchId]) WHERE [TargetBranchId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_svy_Announcement_PublishedByUserId' AND object_id = OBJECT_ID(N'svy.Announcement'))
    CREATE NONCLUSTERED INDEX [IX_svy_Announcement_PublishedByUserId] ON [svy].[Announcement] ([PublishedByUserId]) WHERE [PublishedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_svy_Announcement_PublicId' AND object_id = OBJECT_ID(N'svy.Announcement'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_svy_Announcement_PublicId] ON [svy].[Announcement] ([PublicId]);
GO

