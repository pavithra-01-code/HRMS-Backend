/* Phase B — RuleVersion workflow actors / rejection (additive).
   Does NOT alter India TDS V1 or pay.GlobalTax* engines. Manual UAT apply. */

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'tax.RuleVersion', N'SubmittedBy') IS NULL
    ALTER TABLE [tax].[RuleVersion] ADD [SubmittedBy] bigint NULL;
GO
IF COL_LENGTH(N'tax.RuleVersion', N'SubmittedDate') IS NULL
    ALTER TABLE [tax].[RuleVersion] ADD [SubmittedDate] datetime2(3) NULL;
GO
IF COL_LENGTH(N'tax.RuleVersion', N'ReviewedDate') IS NULL
    ALTER TABLE [tax].[RuleVersion] ADD [ReviewedDate] datetime2(3) NULL;
GO
IF COL_LENGTH(N'tax.RuleVersion', N'ApprovedDate') IS NULL
    ALTER TABLE [tax].[RuleVersion] ADD [ApprovedDate] datetime2(3) NULL;
GO
IF COL_LENGTH(N'tax.RuleVersion', N'PublishedBy') IS NULL
    ALTER TABLE [tax].[RuleVersion] ADD [PublishedBy] bigint NULL;
GO
IF COL_LENGTH(N'tax.RuleVersion', N'RejectedBy') IS NULL
    ALTER TABLE [tax].[RuleVersion] ADD [RejectedBy] bigint NULL;
GO
IF COL_LENGTH(N'tax.RuleVersion', N'RejectedDate') IS NULL
    ALTER TABLE [tax].[RuleVersion] ADD [RejectedDate] datetime2(3) NULL;
GO
IF COL_LENGTH(N'tax.RuleVersion', N'RejectionReason') IS NULL
    ALTER TABLE [tax].[RuleVersion] ADD [RejectionReason] nvarchar(1000) NULL;
GO
IF COL_LENGTH(N'tax.RuleVersion', N'ParentVersionPublicId') IS NULL
    ALTER TABLE [tax].[RuleVersion] ADD [ParentVersionPublicId] uniqueidentifier NULL;
GO
IF COL_LENGTH(N'tax.RuleVersion', N'VersionNo') IS NULL
    ALTER TABLE [tax].[RuleVersion] ADD [VersionNo] rowversion NOT NULL;
GO
