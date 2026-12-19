/* Extend JobPosting for ATS Internal/External/Both + channel tracking. Idempotent. */
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'rec.JobPosting', N'PostingType') IS NULL
    ALTER TABLE [rec].[JobPosting] ADD [PostingType] nvarchar(20) NOT NULL CONSTRAINT [DF_rec_JobPosting_PostingType] DEFAULT (N'External');
GO
IF COL_LENGTH(N'rec.JobPosting', N'AudienceLabel') IS NULL
    ALTER TABLE [rec].[JobPosting] ADD [AudienceLabel] nvarchar(200) NULL;
GO
IF COL_LENGTH(N'rec.JobPosting', N'InternalConfigJson') IS NULL
    ALTER TABLE [rec].[JobPosting] ADD [InternalConfigJson] nvarchar(max) NULL;
GO
IF COL_LENGTH(N'rec.JobPosting', N'AllowInternalApplications') IS NULL
    ALTER TABLE [rec].[JobPosting] ADD [AllowInternalApplications] bit NOT NULL CONSTRAINT [DF_rec_JobPosting_AllowInternalApplications] DEFAULT (1);
GO
IF COL_LENGTH(N'rec.JobPosting', N'AllowEmployeeReferrals') IS NULL
    ALTER TABLE [rec].[JobPosting] ADD [AllowEmployeeReferrals] bit NOT NULL CONSTRAINT [DF_rec_JobPosting_AllowEmployeeReferrals] DEFAULT (1);
GO
IF COL_LENGTH(N'rec.JobPosting', N'NotifyInApp') IS NULL
    ALTER TABLE [rec].[JobPosting] ADD [NotifyInApp] bit NOT NULL CONSTRAINT [DF_rec_JobPosting_NotifyInApp] DEFAULT (1);
GO
IF COL_LENGTH(N'rec.JobPosting', N'NotifyEmail') IS NULL
    ALTER TABLE [rec].[JobPosting] ADD [NotifyEmail] bit NOT NULL CONSTRAINT [DF_rec_JobPosting_NotifyEmail] DEFAULT (0);
GO
IF COL_LENGTH(N'rec.JobPosting', N'NotificationTitle') IS NULL
    ALTER TABLE [rec].[JobPosting] ADD [NotificationTitle] nvarchar(200) NULL;
GO
IF COL_LENGTH(N'rec.JobPosting', N'NotificationMessage') IS NULL
    ALTER TABLE [rec].[JobPosting] ADD [NotificationMessage] nvarchar(max) NULL;
GO

IF OBJECT_ID(N'rec.JobPostingChannel', N'U') IS NULL
BEGIN
    CREATE TABLE [rec].[JobPostingChannel] (
        [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_rec_JobPostingChannel] PRIMARY KEY,
        [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_rec_JobPostingChannel_PublicId] DEFAULT (NEWSEQUENTIALID()),
        [CompanyId] bigint NOT NULL,
        [JobPostingId] bigint NOT NULL,
        [PlatformType] nvarchar(40) NOT NULL,
        [PlatformName] nvarchar(120) NOT NULL,
        [WebsiteUrl] nvarchar(500) NULL,
        [JobPostingUrl] nvarchar(500) NULL,
        [PostingStatus] nvarchar(40) NOT NULL CONSTRAINT [DF_rec_JobPostingChannel_PostingStatus] DEFAULT (N'Not Started'),
        [PublishedDate] date NULL,
        [ExpiryDate] date NULL,
        [Remarks] nvarchar(500) NULL,
        [SortOrder] int NOT NULL CONSTRAINT [DF_rec_JobPostingChannel_SortOrder] DEFAULT (0),
        [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_rec_JobPostingChannel_CreatedDate] DEFAULT (SYSUTCDATETIME()),
        [CreatedBy] bigint NULL,
        [ModifiedDate] datetime2(3) NULL,
        [ModifiedBy] bigint NULL,
        [DeletedDate] datetime2(3) NULL,
        [DeletedBy] bigint NULL,
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_rec_JobPostingChannel_IsDeleted] DEFAULT (0),
        [VersionNo] rowversion NOT NULL,
        CONSTRAINT [FK_rec_JobPostingChannel_JobPostingId] FOREIGN KEY ([JobPostingId]) REFERENCES [rec].[JobPosting] ([Id])
    );
    CREATE UNIQUE NONCLUSTERED INDEX [UX_rec_JobPostingChannel_PublicId]
        ON [rec].[JobPostingChannel]([PublicId]);
    CREATE NONCLUSTERED INDEX [IX_rec_JobPostingChannel_Posting]
        ON [rec].[JobPostingChannel]([CompanyId], [JobPostingId]) WHERE [IsDeleted] = 0;
END
GO
