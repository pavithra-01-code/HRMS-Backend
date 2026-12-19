SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET NOCOUNT ON;
GO

-- Module: Training (schema [trn])
-- Generated from tools/db/spec_*.py - do not edit by hand.

-- trn.TrainingProgram: Training programmes.
IF OBJECT_ID(N'trn.TrainingProgram', N'U') IS NULL
BEGIN
    CREATE TABLE [trn].[TrainingProgram] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_trn_TrainingProgram] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_trn_TrainingProgram_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [Code] nvarchar(30) NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Description] nvarchar(2000) NULL,
        [TrainingType] nvarchar(30) NOT NULL CONSTRAINT [DF_trn_TrainingProgram_TrainingType] DEFAULT (N'Internal'),
        [TrainingMode] nvarchar(30) NOT NULL CONSTRAINT [DF_trn_TrainingProgram_TrainingMode] DEFAULT (N'Classroom'),
        [StartDate] date NOT NULL,
        [EndDate] date NULL,
        [DurationHours] decimal(6,2) NULL,
        [VenueOrUrl] nvarchar(500) NULL,
        [MaxParticipants] int NULL,
        [TrainerEmployeeId] bigint NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_trn_TrainingProgram_Status] DEFAULT (N'Planned'),
        [IsMandatory] bit NOT NULL CONSTRAINT [DF_trn_TrainingProgram_IsMandatory] DEFAULT (0),
        [EnrollmentDeadline] date NULL,
        [RequiresTeamLeadApproval] bit NOT NULL CONSTRAINT [DF_trn_TrainingProgram_RequiresTeamLeadApproval] DEFAULT (0),
        [AttendanceThresholdPercent] decimal(5,2) NOT NULL CONSTRAINT [DF_trn_TrainingProgram_AttendanceThresholdPercent] DEFAULT (80),
        [PassScoreThreshold] decimal(5,2) NULL,
        [HasAssessment] bit NOT NULL CONSTRAINT [DF_trn_TrainingProgram_HasAssessment] DEFAULT (0),
        [TrainingCost] decimal(18,2) NULL,
        [PublishedDate] datetime2(3) NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_trn_TrainingProgram_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_trn_TrainingProgram_IsDeleted] DEFAULT (0),
        [IsActive] bit NOT NULL CONSTRAINT [DF_trn_TrainingProgram_IsActive] DEFAULT (1),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_trn_TrainingProgram_Code' AND object_id = OBJECT_ID(N'trn.TrainingProgram'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_trn_TrainingProgram_Code] ON [trn].[TrainingProgram] ([CompanyId], [Code]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_trn_TrainingProgram_TrainerEmployeeId' AND object_id = OBJECT_ID(N'trn.TrainingProgram'))
    CREATE NONCLUSTERED INDEX [IX_trn_TrainingProgram_TrainerEmployeeId] ON [trn].[TrainingProgram] ([TrainerEmployeeId]) WHERE [TrainerEmployeeId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_trn_TrainingProgram_PublicId' AND object_id = OBJECT_ID(N'trn.TrainingProgram'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_trn_TrainingProgram_PublicId] ON [trn].[TrainingProgram] ([PublicId]);
GO

-- trn.TrainingEnrollment: Employee enrollment in a programme (was CourseAssignment).
IF OBJECT_ID(N'trn.TrainingEnrollment', N'U') IS NULL
BEGIN
    CREATE TABLE [trn].[TrainingEnrollment] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_trn_TrainingEnrollment] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_trn_TrainingEnrollment_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [EmployeeId] bigint NOT NULL,
        [TrainingProgramId] bigint NOT NULL,
        [AssignedDate] date NOT NULL,
        [DueDate] date NULL,
        [CompletedDate] date NULL,
        [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_trn_TrainingEnrollment_Status] DEFAULT (N'Assigned'),
        [EnrollmentType] nvarchar(30) NOT NULL CONSTRAINT [DF_trn_TrainingEnrollment_EnrollmentType] DEFAULT (N'Assigned'),
        [Score] decimal(5,2) NULL,
        [AttendancePercent] decimal(5,2) NULL,
        [FeedbackRating] tinyint NULL,
        [FeedbackComment] nvarchar(1000) NULL,
        [IsWaitlisted] bit NOT NULL CONSTRAINT [DF_trn_TrainingEnrollment_IsWaitlisted] DEFAULT (0),
        [RejectionReason] nvarchar(500) NULL,
        [ApprovalRequestId] bigint NULL,
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_trn_TrainingEnrollment_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_trn_TrainingEnrollment_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_trn_TrainingEnrollment_EmployeeId_TrainingProgramId' AND object_id = OBJECT_ID(N'trn.TrainingEnrollment'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_trn_TrainingEnrollment_EmployeeId_TrainingProgramId] ON [trn].[TrainingEnrollment] ([CompanyId], [EmployeeId], [TrainingProgramId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_trn_TrainingEnrollment_TrainingProgramId' AND object_id = OBJECT_ID(N'trn.TrainingEnrollment'))
    CREATE NONCLUSTERED INDEX [IX_trn_TrainingEnrollment_TrainingProgramId] ON [trn].[TrainingEnrollment] ([TrainingProgramId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_trn_TrainingEnrollment_ApprovalRequestId' AND object_id = OBJECT_ID(N'trn.TrainingEnrollment'))
    CREATE NONCLUSTERED INDEX [IX_trn_TrainingEnrollment_ApprovalRequestId] ON [trn].[TrainingEnrollment] ([ApprovalRequestId]) WHERE [ApprovalRequestId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_trn_TrainingEnrollment_PublicId' AND object_id = OBJECT_ID(N'trn.TrainingEnrollment'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_trn_TrainingEnrollment_PublicId] ON [trn].[TrainingEnrollment] ([PublicId]);
GO

