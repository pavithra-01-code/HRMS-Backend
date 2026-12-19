SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET NOCOUNT ON;
GO

-- Module: Performance (schema [prf])
-- Generated from tools/db/spec_*.py - do not edit by hand.

-- prf.ReviewCycle: Appraisal cycles.
IF OBJECT_ID(N'prf.ReviewCycle', N'U') IS NULL
BEGIN
    CREATE TABLE [prf].[ReviewCycle] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_prf_ReviewCycle] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_prf_ReviewCycle_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [StartDate] date NOT NULL,
        [EndDate] date NOT NULL,
        [AssessmentWindowDays] int NOT NULL CONSTRAINT [DF_prf_ReviewCycle_AssessmentWindowDays] DEFAULT (14),
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_prf_ReviewCycle_Status] DEFAULT (N'Open'),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_prf_ReviewCycle_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_prf_ReviewCycle_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_prf_ReviewCycle_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [CK_prf_ReviewCycle_Dates] CHECK ([EndDate] >= [StartDate])
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_prf_ReviewCycle_PublicId' AND object_id = OBJECT_ID(N'prf.ReviewCycle'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_prf_ReviewCycle_PublicId] ON [prf].[ReviewCycle] ([PublicId]);
GO

-- prf.Appraisal: Appraisal header. Individual ratings are rows in prf.AppraisalRating.
IF OBJECT_ID(N'prf.Appraisal', N'U') IS NULL
BEGIN
    CREATE TABLE [prf].[Appraisal] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_prf_Appraisal] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_prf_Appraisal_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [ReviewCycleId] bigint NULL,
        [ReviewPeriodStart] date NOT NULL,
        [ReviewPeriodEnd] date NOT NULL,
        [ReviewerUserId] bigint NULL,
        [SelfAssessment] nvarchar(4000) NULL,
        [ManagerFeedback] nvarchar(4000) NULL,
        [OverallRating] decimal(4,2) NULL,
        [FinalRating] decimal(4,2) NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_prf_Appraisal_Status] DEFAULT (N'Draft'),
        [ApprovalRequestId] bigint NULL,
        [CompletedDate] datetime2(3) NULL,
        [PublishedDate] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_prf_Appraisal_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_prf_Appraisal_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_prf_Appraisal_EmployeeId_ReviewCycleId' AND object_id = OBJECT_ID(N'prf.Appraisal'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_prf_Appraisal_EmployeeId_ReviewCycleId] ON [prf].[Appraisal] ([CompanyId], [EmployeeId], [ReviewCycleId]) WHERE [IsDeleted] = 0 AND [ReviewCycleId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_prf_Appraisal_ReviewCycleId' AND object_id = OBJECT_ID(N'prf.Appraisal'))
    CREATE NONCLUSTERED INDEX [IX_prf_Appraisal_ReviewCycleId] ON [prf].[Appraisal] ([ReviewCycleId]) WHERE [ReviewCycleId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_prf_Appraisal_ReviewerUserId' AND object_id = OBJECT_ID(N'prf.Appraisal'))
    CREATE NONCLUSTERED INDEX [IX_prf_Appraisal_ReviewerUserId] ON [prf].[Appraisal] ([ReviewerUserId]) WHERE [ReviewerUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_prf_Appraisal_ApprovalRequestId' AND object_id = OBJECT_ID(N'prf.Appraisal'))
    CREATE NONCLUSTERED INDEX [IX_prf_Appraisal_ApprovalRequestId] ON [prf].[Appraisal] ([ApprovalRequestId]) WHERE [ApprovalRequestId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_prf_Appraisal_PublicId' AND object_id = OBJECT_ID(N'prf.Appraisal'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_prf_Appraisal_PublicId] ON [prf].[Appraisal] ([PublicId]);
GO

-- prf.AppraisalRating: Replaces Self/TeamLead/DeptHead rating + comment columns.
IF OBJECT_ID(N'prf.AppraisalRating', N'U') IS NULL
BEGIN
    CREATE TABLE [prf].[AppraisalRating] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_prf_AppraisalRating] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_prf_AppraisalRating_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [AppraisalId] bigint NOT NULL,
        [RaterRole] nvarchar(20) NOT NULL CONSTRAINT [CK_prf_AppraisalRating_RaterRole] CHECK ([RaterRole] IN (N'Self', N'TeamLead', N'DeptHead', N'Manager', N'HR')),
        [Rating] decimal(4,2) NULL,
        [Comments] nvarchar(2000) NULL,
        [RatedByUserId] bigint NULL,
        [RatedDate] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_prf_AppraisalRating_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_prf_AppraisalRating_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [CK_prf_AppraisalRating_Rating] CHECK ([Rating] IS NULL OR [Rating] BETWEEN 0 AND 10)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_prf_AppraisalRating_AppraisalId_RaterRole' AND object_id = OBJECT_ID(N'prf.AppraisalRating'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_prf_AppraisalRating_AppraisalId_RaterRole] ON [prf].[AppraisalRating] ([CompanyId], [AppraisalId], [RaterRole]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_prf_AppraisalRating_RatedByUserId' AND object_id = OBJECT_ID(N'prf.AppraisalRating'))
    CREATE NONCLUSTERED INDEX [IX_prf_AppraisalRating_RatedByUserId] ON [prf].[AppraisalRating] ([RatedByUserId]) WHERE [RatedByUserId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_prf_AppraisalRating_PublicId' AND object_id = OBJECT_ID(N'prf.AppraisalRating'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_prf_AppraisalRating_PublicId] ON [prf].[AppraisalRating] ([PublicId]);
GO

-- prf.Goal: Goals / OKRs.
IF OBJECT_ID(N'prf.Goal', N'U') IS NULL
BEGIN
    CREATE TABLE [prf].[Goal] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_prf_Goal] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_prf_Goal_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [AppraisalId] bigint NULL,
        [Title] nvarchar(200) NOT NULL,
        [Description] nvarchar(2000) NULL,
        [TargetDate] date NOT NULL,
        [Weight] decimal(5,2) NOT NULL CONSTRAINT [DF_prf_Goal_Weight] DEFAULT (0),
        [ProgressPercent] decimal(5,2) NOT NULL CONSTRAINT [DF_prf_Goal_ProgressPercent] DEFAULT (0),
        [SelfRating] decimal(4,2) NULL,
        [TeamLeadRating] decimal(4,2) NULL,
        [DeptHeadRating] decimal(4,2) NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_prf_Goal_Status] DEFAULT (N'NotStarted'),
        [IsLocked] bit NOT NULL CONSTRAINT [DF_prf_Goal_IsLocked] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_prf_Goal_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_prf_Goal_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [CK_prf_Goal_Progress] CHECK ([ProgressPercent] BETWEEN 0 AND 100)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_prf_Goal_EmployeeId' AND object_id = OBJECT_ID(N'prf.Goal'))
    CREATE NONCLUSTERED INDEX [IX_prf_Goal_EmployeeId] ON [prf].[Goal] ([CompanyId], [EmployeeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_prf_Goal_AppraisalId' AND object_id = OBJECT_ID(N'prf.Goal'))
    CREATE NONCLUSTERED INDEX [IX_prf_Goal_AppraisalId] ON [prf].[Goal] ([AppraisalId]) WHERE [AppraisalId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_prf_Goal_PublicId' AND object_id = OBJECT_ID(N'prf.Goal'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_prf_Goal_PublicId] ON [prf].[Goal] ([PublicId]);
GO

-- prf.Kpi: KPI catalogue.
IF OBJECT_ID(N'prf.Kpi', N'U') IS NULL
BEGIN
    CREATE TABLE [prf].[Kpi] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_prf_Kpi] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_prf_Kpi_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Code] nvarchar(30) NULL,
        [Name] nvarchar(200) NOT NULL,
        [Description] nvarchar(1000) NULL,
        [MeasurementUnit] nvarchar(30) NULL,
        [TargetValue] decimal(18,4) NULL,
        [DepartmentId] bigint NULL,
        [DesignationId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_prf_Kpi_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_prf_Kpi_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_prf_Kpi_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_prf_Kpi_Name' AND object_id = OBJECT_ID(N'prf.Kpi'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_prf_Kpi_Name] ON [prf].[Kpi] ([CompanyId], [Name]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_prf_Kpi_DepartmentId' AND object_id = OBJECT_ID(N'prf.Kpi'))
    CREATE NONCLUSTERED INDEX [IX_prf_Kpi_DepartmentId] ON [prf].[Kpi] ([DepartmentId]) WHERE [DepartmentId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_prf_Kpi_DesignationId' AND object_id = OBJECT_ID(N'prf.Kpi'))
    CREATE NONCLUSTERED INDEX [IX_prf_Kpi_DesignationId] ON [prf].[Kpi] ([DesignationId]) WHERE [DesignationId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_prf_Kpi_PublicId' AND object_id = OBJECT_ID(N'prf.Kpi'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_prf_Kpi_PublicId] ON [prf].[Kpi] ([PublicId]);
GO

-- prf.ContinuousFeedback: Peer feedback.
IF OBJECT_ID(N'prf.ContinuousFeedback', N'U') IS NULL
BEGIN
    CREATE TABLE [prf].[ContinuousFeedback] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_prf_ContinuousFeedback] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_prf_ContinuousFeedback_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [SenderEmployeeId] bigint NULL,
        [ReceiverEmployeeId] bigint NOT NULL,
        [Category] nvarchar(60) NOT NULL,
        [Message] nvarchar(2000) NOT NULL,
        [IsAnonymous] bit NOT NULL CONSTRAINT [DF_prf_ContinuousFeedback_IsAnonymous] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_prf_ContinuousFeedback_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_prf_ContinuousFeedback_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_prf_ContinuousFeedback_ReceiverEmployeeId' AND object_id = OBJECT_ID(N'prf.ContinuousFeedback'))
    CREATE NONCLUSTERED INDEX [IX_prf_ContinuousFeedback_ReceiverEmployeeId] ON [prf].[ContinuousFeedback] ([CompanyId], [ReceiverEmployeeId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_prf_ContinuousFeedback_SenderEmployeeId' AND object_id = OBJECT_ID(N'prf.ContinuousFeedback'))
    CREATE NONCLUSTERED INDEX [IX_prf_ContinuousFeedback_SenderEmployeeId] ON [prf].[ContinuousFeedback] ([SenderEmployeeId]) WHERE [SenderEmployeeId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_prf_ContinuousFeedback_PublicId' AND object_id = OBJECT_ID(N'prf.ContinuousFeedback'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_prf_ContinuousFeedback_PublicId] ON [prf].[ContinuousFeedback] ([PublicId]);
GO

