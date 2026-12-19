-- Additive Job Requisition fields for ATS Job Requisitions UI.
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'rec.JobRequisition', N'BranchId') IS NULL
    ALTER TABLE [rec].[JobRequisition] ADD [BranchId] bigint NULL;
GO
IF COL_LENGTH(N'rec.JobRequisition', N'RecruiterEmployeeId') IS NULL
    ALTER TABLE [rec].[JobRequisition] ADD [RecruiterEmployeeId] bigint NULL;
GO
IF COL_LENGTH(N'rec.JobRequisition', N'ReplacingEmployeeId') IS NULL
    ALTER TABLE [rec].[JobRequisition] ADD [ReplacingEmployeeId] bigint NULL;
GO
IF COL_LENGTH(N'rec.JobRequisition', N'ReplacementReason') IS NULL
    ALTER TABLE [rec].[JobRequisition] ADD [ReplacementReason] nvarchar(500) NULL;
GO
IF COL_LENGTH(N'rec.JobRequisition', N'LastWorkingDate') IS NULL
    ALTER TABLE [rec].[JobRequisition] ADD [LastWorkingDate] date NULL;
GO
IF COL_LENGTH(N'rec.JobRequisition', N'EmploymentType') IS NULL
    ALTER TABLE [rec].[JobRequisition] ADD [EmploymentType] nvarchar(40) NULL;
GO
IF COL_LENGTH(N'rec.JobRequisition', N'WorkMode') IS NULL
    ALTER TABLE [rec].[JobRequisition] ADD [WorkMode] nvarchar(40) NULL;
GO
IF COL_LENGTH(N'rec.JobRequisition', N'Priority') IS NULL
    ALTER TABLE [rec].[JobRequisition] ADD [Priority] nvarchar(40) NULL;
GO
IF COL_LENGTH(N'rec.JobRequisition', N'MinExperienceYears') IS NULL
    ALTER TABLE [rec].[JobRequisition] ADD [MinExperienceYears] decimal(4,1) NULL;
GO
IF COL_LENGTH(N'rec.JobRequisition', N'MaxExperienceYears') IS NULL
    ALTER TABLE [rec].[JobRequisition] ADD [MaxExperienceYears] decimal(4,1) NULL;
GO
IF COL_LENGTH(N'rec.JobRequisition', N'TargetClosureDate') IS NULL
    ALTER TABLE [rec].[JobRequisition] ADD [TargetClosureDate] date NULL;
GO
IF COL_LENGTH(N'rec.JobRequisition', N'ApprovedDate') IS NULL
    ALTER TABLE [rec].[JobRequisition] ADD [ApprovedDate] datetime2(3) NULL;
GO
IF COL_LENGTH(N'rec.JobRequisition', N'ClosedDate') IS NULL
    ALTER TABLE [rec].[JobRequisition] ADD [ClosedDate] datetime2(3) NULL;
GO
IF COL_LENGTH(N'rec.JobRequisition', N'ClosedReason') IS NULL
    ALTER TABLE [rec].[JobRequisition] ADD [ClosedReason] nvarchar(500) NULL;
GO
IF COL_LENGTH(N'rec.JobRequisition', N'ApprovalRemarks') IS NULL
    ALTER TABLE [rec].[JobRequisition] ADD [ApprovalRemarks] nvarchar(2000) NULL;
GO
