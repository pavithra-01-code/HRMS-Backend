-- Exit feedback form builder (Phase 4B): form + versioned snapshots + questions + form audit.
-- Separate from Offboarding.ExitFormJson (resignation questionnaire) and ExitInterviewFeedback.ResponsesJson.
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'ofb.ExitFeedbackForm', N'U') IS NULL
BEGIN
    CREATE TABLE [ofb].[ExitFeedbackForm] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ofb_ExitFeedbackForm] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ofb_ExitFeedbackForm_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [Description] nvarchar(1000) NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_ofb_ExitFeedbackForm_Status] DEFAULT (N'Draft'),
        [LatestPublishedVersionId] bigint NULL,
        [ActiveDraftVersionId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ofb_ExitFeedbackForm_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ofb_ExitFeedbackForm_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF OBJECT_ID(N'ofb.ExitFeedbackFormVersion', N'U') IS NULL
BEGIN
    CREATE TABLE [ofb].[ExitFeedbackFormVersion] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ofb_ExitFeedbackFormVersion] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ofb_ExitFeedbackFormVersion_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [FormId] bigint NOT NULL,
        [VersionNumber] int NOT NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_ofb_ExitFeedbackFormVersion_Status] DEFAULT (N'Draft'),
        [Name] nvarchar(200) NOT NULL,
        [Description] nvarchar(1000) NULL,
        [PublishedDate] datetime2(3) NULL,
        [PublishedByUserId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ofb_ExitFeedbackFormVersion_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ofb_ExitFeedbackFormVersion_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF OBJECT_ID(N'ofb.ExitFeedbackFormQuestion', N'U') IS NULL
BEGIN
    CREATE TABLE [ofb].[ExitFeedbackFormQuestion] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ofb_ExitFeedbackFormQuestion] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_ofb_ExitFeedbackFormQuestion_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [VersionId] bigint NOT NULL,
        [QuestionKey] uniqueidentifier NOT NULL,
        [QuestionType] nvarchar(30) NOT NULL,
        [QuestionText] nvarchar(500) NOT NULL,
        [IsRequired] bit NOT NULL CONSTRAINT [DF_ofb_ExitFeedbackFormQuestion_IsRequired] DEFAULT (1),
        [DisplayOrder] int NOT NULL CONSTRAINT [DF_ofb_ExitFeedbackFormQuestion_DisplayOrder] DEFAULT (0),
        [OptionsJson] nvarchar(max) NULL,
        [RatingMin] int NULL,
        [RatingMax] int NULL,
        [RatingMinLabel] nvarchar(100) NULL,
        [RatingMaxLabel] nvarchar(100) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ofb_ExitFeedbackFormQuestion_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_ofb_ExitFeedbackFormQuestion_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF OBJECT_ID(N'ofb.ExitFeedbackFormHistory', N'U') IS NULL
BEGIN
    CREATE TABLE [ofb].[ExitFeedbackFormHistory] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ofb_ExitFeedbackFormHistory] PRIMARY KEY,
        [CompanyId] bigint NOT NULL,
        [FormId] bigint NOT NULL,
        [VersionId] bigint NULL,
        [Action] nvarchar(80) NOT NULL,
        [FromStatus] nvarchar(30) NULL,
        [ToStatus] nvarchar(30) NULL,
        [Remarks] nvarchar(1000) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_ofb_ExitFeedbackFormHistory_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_ExitFeedbackForm_PublicId' AND object_id = OBJECT_ID(N'ofb.ExitFeedbackForm'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_ExitFeedbackForm_PublicId] ON [ofb].[ExitFeedbackForm] ([PublicId]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_ExitFeedbackForm_Company' AND object_id = OBJECT_ID(N'ofb.ExitFeedbackForm'))
    CREATE NONCLUSTERED INDEX [IX_ofb_ExitFeedbackForm_Company] ON [ofb].[ExitFeedbackForm] ([CompanyId], [Status]) WHERE [IsDeleted] = 0;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_ExitFeedbackFormVersion_PublicId' AND object_id = OBJECT_ID(N'ofb.ExitFeedbackFormVersion'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_ExitFeedbackFormVersion_PublicId] ON [ofb].[ExitFeedbackFormVersion] ([PublicId]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_ExitFeedbackFormVersion_Form_Version' AND object_id = OBJECT_ID(N'ofb.ExitFeedbackFormVersion'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_ExitFeedbackFormVersion_Form_Version]
        ON [ofb].[ExitFeedbackFormVersion] ([FormId], [VersionNumber]) WHERE [IsDeleted] = 0;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_ExitFeedbackFormVersion_OneDraft' AND object_id = OBJECT_ID(N'ofb.ExitFeedbackFormVersion'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_ExitFeedbackFormVersion_OneDraft]
        ON [ofb].[ExitFeedbackFormVersion] ([FormId]) WHERE [IsDeleted] = 0 AND [Status] = N'Draft';
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_ExitFeedbackFormQuestion_PublicId' AND object_id = OBJECT_ID(N'ofb.ExitFeedbackFormQuestion'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_ExitFeedbackFormQuestion_PublicId] ON [ofb].[ExitFeedbackFormQuestion] ([PublicId]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ofb_ExitFeedbackFormQuestion_Version_Key' AND object_id = OBJECT_ID(N'ofb.ExitFeedbackFormQuestion'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_ofb_ExitFeedbackFormQuestion_Version_Key]
        ON [ofb].[ExitFeedbackFormQuestion] ([VersionId], [QuestionKey]) WHERE [IsDeleted] = 0;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_ExitFeedbackFormQuestion_Version' AND object_id = OBJECT_ID(N'ofb.ExitFeedbackFormQuestion'))
    CREATE NONCLUSTERED INDEX [IX_ofb_ExitFeedbackFormQuestion_Version]
        ON [ofb].[ExitFeedbackFormQuestion] ([VersionId], [DisplayOrder]) WHERE [IsDeleted] = 0;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_ExitFeedbackFormHistory_Form' AND object_id = OBJECT_ID(N'ofb.ExitFeedbackFormHistory'))
    CREATE NONCLUSTERED INDEX [IX_ofb_ExitFeedbackFormHistory_Form] ON [ofb].[ExitFeedbackFormHistory] ([FormId], [CreatedDate]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_ExitFeedbackForm_CompanyId')
    ALTER TABLE [ofb].[ExitFeedbackForm] ADD CONSTRAINT [FK_ofb_ExitFeedbackForm_CompanyId]
        FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_ExitFeedbackFormVersion_CompanyId')
    ALTER TABLE [ofb].[ExitFeedbackFormVersion] ADD CONSTRAINT [FK_ofb_ExitFeedbackFormVersion_CompanyId]
        FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_ExitFeedbackFormVersion_FormId')
    ALTER TABLE [ofb].[ExitFeedbackFormVersion] ADD CONSTRAINT [FK_ofb_ExitFeedbackFormVersion_FormId]
        FOREIGN KEY ([FormId]) REFERENCES [ofb].[ExitFeedbackForm] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_ExitFeedbackFormVersion_PublishedByUserId')
    ALTER TABLE [ofb].[ExitFeedbackFormVersion] ADD CONSTRAINT [FK_ofb_ExitFeedbackFormVersion_PublishedByUserId]
        FOREIGN KEY ([PublishedByUserId]) REFERENCES [sec].[User] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_ExitFeedbackFormQuestion_CompanyId')
    ALTER TABLE [ofb].[ExitFeedbackFormQuestion] ADD CONSTRAINT [FK_ofb_ExitFeedbackFormQuestion_CompanyId]
        FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_ExitFeedbackFormQuestion_VersionId')
    ALTER TABLE [ofb].[ExitFeedbackFormQuestion] ADD CONSTRAINT [FK_ofb_ExitFeedbackFormQuestion_VersionId]
        FOREIGN KEY ([VersionId]) REFERENCES [ofb].[ExitFeedbackFormVersion] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_ExitFeedbackFormHistory_CompanyId')
    ALTER TABLE [ofb].[ExitFeedbackFormHistory] ADD CONSTRAINT [FK_ofb_ExitFeedbackFormHistory_CompanyId]
        FOREIGN KEY ([CompanyId]) REFERENCES [org].[Company] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_ExitFeedbackFormHistory_FormId')
    ALTER TABLE [ofb].[ExitFeedbackFormHistory] ADD CONSTRAINT [FK_ofb_ExitFeedbackFormHistory_FormId]
        FOREIGN KEY ([FormId]) REFERENCES [ofb].[ExitFeedbackForm] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_ExitFeedbackForm_LatestPublishedVersionId')
    ALTER TABLE [ofb].[ExitFeedbackForm] ADD CONSTRAINT [FK_ofb_ExitFeedbackForm_LatestPublishedVersionId]
        FOREIGN KEY ([LatestPublishedVersionId]) REFERENCES [ofb].[ExitFeedbackFormVersion] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_ExitFeedbackForm_ActiveDraftVersionId')
    ALTER TABLE [ofb].[ExitFeedbackForm] ADD CONSTRAINT [FK_ofb_ExitFeedbackForm_ActiveDraftVersionId]
        FOREIGN KEY ([ActiveDraftVersionId]) REFERENCES [ofb].[ExitFeedbackFormVersion] ([Id]);
GO
