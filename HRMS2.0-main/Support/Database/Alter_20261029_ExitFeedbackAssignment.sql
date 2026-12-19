-- Phase 4C: assign a published ExitFeedbackFormVersion to an offboarding case via ofb.ExitInterview (1:0..1).
-- Requires Alter_20261029_ExitFeedbackForm.sql (Phase 4B tables).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH(N'ofb.ExitInterview', N'FeedbackFormId') IS NULL
    ALTER TABLE [ofb].[ExitInterview] ADD [FeedbackFormId] bigint NULL;
GO

IF COL_LENGTH(N'ofb.ExitInterview', N'FeedbackFormVersionId') IS NULL
    ALTER TABLE [ofb].[ExitInterview] ADD [FeedbackFormVersionId] bigint NULL;
GO

IF COL_LENGTH(N'ofb.ExitInterview', N'FeedbackAssignmentStatus') IS NULL
    ALTER TABLE [ofb].[ExitInterview] ADD [FeedbackAssignmentStatus] nvarchar(40) NULL;
GO

IF COL_LENGTH(N'ofb.ExitInterview', N'FeedbackAssignedAt') IS NULL
    ALTER TABLE [ofb].[ExitInterview] ADD [FeedbackAssignedAt] datetime2(3) NULL;
GO

IF COL_LENGTH(N'ofb.ExitInterview', N'FeedbackAssignedByUserId') IS NULL
    ALTER TABLE [ofb].[ExitInterview] ADD [FeedbackAssignedByUserId] bigint NULL;
GO

IF COL_LENGTH(N'ofb.ExitInterview', N'FeedbackNotifyStatus') IS NULL
    ALTER TABLE [ofb].[ExitInterview] ADD [FeedbackNotifyStatus] nvarchar(40) NULL;
GO

IF COL_LENGTH(N'ofb.ExitInterview', N'FeedbackNotifyAttemptedAt') IS NULL
    ALTER TABLE [ofb].[ExitInterview] ADD [FeedbackNotifyAttemptedAt] datetime2(3) NULL;
GO

IF COL_LENGTH(N'ofb.ExitInterview', N'FeedbackNotifyError') IS NULL
    ALTER TABLE [ofb].[ExitInterview] ADD [FeedbackNotifyError] nvarchar(500) NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_ExitInterview_FeedbackFormVersionId' AND object_id = OBJECT_ID(N'ofb.ExitInterview'))
    CREATE NONCLUSTERED INDEX [IX_ofb_ExitInterview_FeedbackFormVersionId]
        ON [ofb].[ExitInterview] ([FeedbackFormVersionId])
        WHERE [FeedbackFormVersionId] IS NOT NULL AND [IsDeleted] = 0;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ofb_ExitInterview_FeedbackAssignedByUserId' AND object_id = OBJECT_ID(N'ofb.ExitInterview'))
    CREATE NONCLUSTERED INDEX [IX_ofb_ExitInterview_FeedbackAssignedByUserId]
        ON [ofb].[ExitInterview] ([FeedbackAssignedByUserId])
        WHERE [FeedbackAssignedByUserId] IS NOT NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_ExitInterview_FeedbackFormId')
    ALTER TABLE [ofb].[ExitInterview] ADD CONSTRAINT [FK_ofb_ExitInterview_FeedbackFormId]
        FOREIGN KEY ([FeedbackFormId]) REFERENCES [ofb].[ExitFeedbackForm] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_ExitInterview_FeedbackFormVersionId')
    ALTER TABLE [ofb].[ExitInterview] ADD CONSTRAINT [FK_ofb_ExitInterview_FeedbackFormVersionId]
        FOREIGN KEY ([FeedbackFormVersionId]) REFERENCES [ofb].[ExitFeedbackFormVersion] ([Id]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ofb_ExitInterview_FeedbackAssignedByUserId')
    ALTER TABLE [ofb].[ExitInterview] ADD CONSTRAINT [FK_ofb_ExitInterview_FeedbackAssignedByUserId]
        FOREIGN KEY ([FeedbackAssignedByUserId]) REFERENCES [sec].[User] ([Id]);
GO
