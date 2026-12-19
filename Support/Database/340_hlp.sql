SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET NOCOUNT ON;
GO

-- Module: Help Desk (schema [hlp])
-- Generated from tools/db/spec_*.py - do not edit by hand.

-- hlp.HelpDeskSlaPolicy: SLA targets.
IF OBJECT_ID(N'hlp.HelpDeskSlaPolicy', N'U') IS NULL
BEGIN
    CREATE TABLE [hlp].[HelpDeskSlaPolicy] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_hlp_HelpDeskSlaPolicy] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_hlp_HelpDeskSlaPolicy_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Category] nvarchar(60) NOT NULL,
        [Priority] nvarchar(20) NOT NULL CONSTRAINT [CK_hlp_HelpDeskSlaPolicy_Priority] CHECK ([Priority] IN (N'Low', N'Medium', N'High', N'Critical')),
        [FirstResponseMinutes] int NOT NULL,
        [ResolutionMinutes] int NOT NULL,
        [EscalationMinutes] int NULL,
        [IsDefault] bit NOT NULL CONSTRAINT [DF_hlp_HelpDeskSlaPolicy_IsDefault] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_hlp_HelpDeskSlaPolicy_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_hlp_HelpDeskSlaPolicy_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_hlp_HelpDeskSlaPolicy_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_hlp_HelpDeskSlaPolicy_Category_Priority' AND object_id = OBJECT_ID(N'hlp.HelpDeskSlaPolicy'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_hlp_HelpDeskSlaPolicy_Category_Priority] ON [hlp].[HelpDeskSlaPolicy] ([CompanyId], [Category], [Priority]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_hlp_HelpDeskSlaPolicy_PublicId' AND object_id = OBJECT_ID(N'hlp.HelpDeskSlaPolicy'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_hlp_HelpDeskSlaPolicy_PublicId] ON [hlp].[HelpDeskSlaPolicy] ([PublicId]);
GO

-- hlp.HelpDeskTicket: Help desk tickets.
IF OBJECT_ID(N'hlp.HelpDeskTicket', N'U') IS NULL
BEGIN
    CREATE TABLE [hlp].[HelpDeskTicket] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_hlp_HelpDeskTicket] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_hlp_HelpDeskTicket_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [TicketNumber] nvarchar(40) NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [Category] nvarchar(60) NOT NULL,
        [Subject] nvarchar(300) NOT NULL,
        [Description] nvarchar(max) NOT NULL,
        [Priority] nvarchar(20) NOT NULL CONSTRAINT [DF_hlp_HelpDeskTicket_Priority] DEFAULT (N'Medium') CONSTRAINT [CK_hlp_HelpDeskTicket_Priority] CHECK ([Priority] IN (N'Low', N'Medium', N'High', N'Critical')),
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_hlp_HelpDeskTicket_Status] DEFAULT (N'Open'),
        [AssignedToUserId] bigint NULL,
        [AssignedTeam] nvarchar(100) NULL,
        [FirstResponseDueDate] datetime2(3) NULL,
        [ResolutionDueDate] datetime2(3) NULL,
        [FirstResponseDate] datetime2(3) NULL,
        [ResolvedDate] datetime2(3) NULL,
        [ClosedDate] datetime2(3) NULL,
        [ReopenedDate] datetime2(3) NULL,
        [EscalatedDate] datetime2(3) NULL,
        [IsEscalated] AS (CAST(CASE WHEN [EscalatedDate] IS NULL THEN 0 ELSE 1 END AS bit)) PERSISTED,
        [IsSlaBreached] bit NOT NULL CONSTRAINT [DF_hlp_HelpDeskTicket_IsSlaBreached] DEFAULT (0),
        [EmployeeConfirmed] bit NOT NULL CONSTRAINT [DF_hlp_HelpDeskTicket_EmployeeConfirmed] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_hlp_HelpDeskTicket_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_hlp_HelpDeskTicket_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_hlp_HelpDeskTicket_TicketNumber' AND object_id = OBJECT_ID(N'hlp.HelpDeskTicket'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_hlp_HelpDeskTicket_TicketNumber] ON [hlp].[HelpDeskTicket] ([CompanyId], [TicketNumber]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_hlp_HelpDeskTicket_Status_Priority' AND object_id = OBJECT_ID(N'hlp.HelpDeskTicket'))
    CREATE NONCLUSTERED INDEX [IX_hlp_HelpDeskTicket_Status_Priority] ON [hlp].[HelpDeskTicket] ([CompanyId], [Status], [Priority]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_hlp_HelpDeskTicket_EmployeeId' AND object_id = OBJECT_ID(N'hlp.HelpDeskTicket'))
    CREATE NONCLUSTERED INDEX [IX_hlp_HelpDeskTicket_EmployeeId] ON [hlp].[HelpDeskTicket] ([CompanyId], [EmployeeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_hlp_HelpDeskTicket_AssignedToUserId_Status' AND object_id = OBJECT_ID(N'hlp.HelpDeskTicket'))
    CREATE NONCLUSTERED INDEX [IX_hlp_HelpDeskTicket_AssignedToUserId_Status] ON [hlp].[HelpDeskTicket] ([CompanyId], [AssignedToUserId], [Status]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_hlp_HelpDeskTicket_PublicId' AND object_id = OBJECT_ID(N'hlp.HelpDeskTicket'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_hlp_HelpDeskTicket_PublicId] ON [hlp].[HelpDeskTicket] ([PublicId]);
GO

-- hlp.HelpDeskTicketComment: Ticket conversation.
IF OBJECT_ID(N'hlp.HelpDeskTicketComment', N'U') IS NULL
BEGIN
    CREATE TABLE [hlp].[HelpDeskTicketComment] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_hlp_HelpDeskTicketComment] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_hlp_HelpDeskTicketComment_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [HelpDeskTicketId] bigint NOT NULL,
        [AuthorEmployeeId] bigint NULL,
        [AuthorUserId] bigint NULL,
        [CommentText] nvarchar(4000) NOT NULL,
        [IsInternal] bit NOT NULL CONSTRAINT [DF_hlp_HelpDeskTicketComment_IsInternal] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_hlp_HelpDeskTicketComment_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_hlp_HelpDeskTicketComment_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_hlp_HelpDeskTicketComment_HelpDeskTicketId' AND object_id = OBJECT_ID(N'hlp.HelpDeskTicketComment'))
    CREATE NONCLUSTERED INDEX [IX_hlp_HelpDeskTicketComment_HelpDeskTicketId] ON [hlp].[HelpDeskTicketComment] ([HelpDeskTicketId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_hlp_HelpDeskTicketComment_AuthorEmployeeId' AND object_id = OBJECT_ID(N'hlp.HelpDeskTicketComment'))
    CREATE NONCLUSTERED INDEX [IX_hlp_HelpDeskTicketComment_AuthorEmployeeId] ON [hlp].[HelpDeskTicketComment] ([AuthorEmployeeId]) WHERE [AuthorEmployeeId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_hlp_HelpDeskTicketComment_AuthorUserId' AND object_id = OBJECT_ID(N'hlp.HelpDeskTicketComment'))
    CREATE NONCLUSTERED INDEX [IX_hlp_HelpDeskTicketComment_AuthorUserId] ON [hlp].[HelpDeskTicketComment] ([AuthorUserId]) WHERE [AuthorUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_hlp_HelpDeskTicketComment_PublicId' AND object_id = OBJECT_ID(N'hlp.HelpDeskTicketComment'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_hlp_HelpDeskTicketComment_PublicId] ON [hlp].[HelpDeskTicketComment] ([PublicId]);
GO

-- hlp.KnowledgeBaseArticle: Knowledge base.
IF OBJECT_ID(N'hlp.KnowledgeBaseArticle', N'U') IS NULL
BEGIN
    CREATE TABLE [hlp].[KnowledgeBaseArticle] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_hlp_KnowledgeBaseArticle] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_hlp_KnowledgeBaseArticle_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Title] nvarchar(300) NOT NULL,
        [Category] nvarchar(100) NOT NULL,
        [Content] nvarchar(max) NOT NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_hlp_KnowledgeBaseArticle_Status] DEFAULT (N'Draft'),
        [ViewCount] int NOT NULL CONSTRAINT [DF_hlp_KnowledgeBaseArticle_ViewCount] DEFAULT (0),
        [HelpfulCount] int NOT NULL CONSTRAINT [DF_hlp_KnowledgeBaseArticle_HelpfulCount] DEFAULT (0),
        [NotHelpfulCount] int NOT NULL CONSTRAINT [DF_hlp_KnowledgeBaseArticle_NotHelpfulCount] DEFAULT (0),
        [PublishedDate] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_hlp_KnowledgeBaseArticle_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_hlp_KnowledgeBaseArticle_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_hlp_KnowledgeBaseArticle_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_hlp_KnowledgeBaseArticle_Category_Status' AND object_id = OBJECT_ID(N'hlp.KnowledgeBaseArticle'))
    CREATE NONCLUSTERED INDEX [IX_hlp_KnowledgeBaseArticle_Category_Status] ON [hlp].[KnowledgeBaseArticle] ([CompanyId], [Category], [Status]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_hlp_KnowledgeBaseArticle_PublicId' AND object_id = OBJECT_ID(N'hlp.KnowledgeBaseArticle'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_hlp_KnowledgeBaseArticle_PublicId] ON [hlp].[KnowledgeBaseArticle] ([PublicId]);
GO

