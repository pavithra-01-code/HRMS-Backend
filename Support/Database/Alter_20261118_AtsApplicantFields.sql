-- Additive Job Application / candidate fields for Applicant Manager UI.
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'rec.JobApplication', N'CountryCode') IS NULL
    ALTER TABLE [rec].[JobApplication] ADD [CountryCode] nvarchar(8) NULL;
GO
IF COL_LENGTH(N'rec.JobApplication', N'CurrentDesignation') IS NULL
    ALTER TABLE [rec].[JobApplication] ADD [CurrentDesignation] nvarchar(120) NULL;
GO
IF COL_LENGTH(N'rec.JobApplication', N'CurrentCompany') IS NULL
    ALTER TABLE [rec].[JobApplication] ADD [CurrentCompany] nvarchar(200) NULL;
GO
IF COL_LENGTH(N'rec.JobApplication', N'RelevantExperienceYears') IS NULL
    ALTER TABLE [rec].[JobApplication] ADD [RelevantExperienceYears] decimal(4,1) NULL;
GO
IF COL_LENGTH(N'rec.JobApplication', N'NoticePeriodDays') IS NULL
    ALTER TABLE [rec].[JobApplication] ADD [NoticePeriodDays] int NULL;
GO
IF COL_LENGTH(N'rec.JobApplication', N'HighestQualification') IS NULL
    ALTER TABLE [rec].[JobApplication] ADD [HighestQualification] nvarchar(120) NULL;
GO
IF COL_LENGTH(N'rec.JobApplication', N'Specialization') IS NULL
    ALTER TABLE [rec].[JobApplication] ADD [Specialization] nvarchar(120) NULL;
GO
IF COL_LENGTH(N'rec.JobApplication', N'University') IS NULL
    ALTER TABLE [rec].[JobApplication] ADD [University] nvarchar(200) NULL;
GO
IF COL_LENGTH(N'rec.JobApplication', N'GraduationYear') IS NULL
    ALTER TABLE [rec].[JobApplication] ADD [GraduationYear] int NULL;
GO
IF COL_LENGTH(N'rec.JobApplication', N'SecondarySkills') IS NULL
    ALTER TABLE [rec].[JobApplication] ADD [SecondarySkills] nvarchar(500) NULL;
GO
IF COL_LENGTH(N'rec.JobApplication', N'TechnicalSkills') IS NULL
    ALTER TABLE [rec].[JobApplication] ADD [TechnicalSkills] nvarchar(500) NULL;
GO
IF COL_LENGTH(N'rec.JobApplication', N'Certifications') IS NULL
    ALTER TABLE [rec].[JobApplication] ADD [Certifications] nvarchar(500) NULL;
GO
IF COL_LENGTH(N'rec.JobApplication', N'PreviousEmployment') IS NULL
    ALTER TABLE [rec].[JobApplication] ADD [PreviousEmployment] nvarchar(2000) NULL;
GO
IF COL_LENGTH(N'rec.Candidate', N'MergedIntoCandidateId') IS NULL
    ALTER TABLE [rec].[Candidate] ADD [MergedIntoCandidateId] bigint NULL;
GO
