/* Rollback Phase B RuleVersion workflow columns only. Does not touch India TDS V1. */

SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH(N'tax.RuleVersion', N'ParentVersionPublicId') IS NOT NULL
    ALTER TABLE [tax].[RuleVersion] DROP COLUMN [ParentVersionPublicId];
GO
IF COL_LENGTH(N'tax.RuleVersion', N'RejectionReason') IS NOT NULL
    ALTER TABLE [tax].[RuleVersion] DROP COLUMN [RejectionReason];
GO
IF COL_LENGTH(N'tax.RuleVersion', N'RejectedDate') IS NOT NULL
    ALTER TABLE [tax].[RuleVersion] DROP COLUMN [RejectedDate];
GO
IF COL_LENGTH(N'tax.RuleVersion', N'RejectedBy') IS NOT NULL
    ALTER TABLE [tax].[RuleVersion] DROP COLUMN [RejectedBy];
GO
IF COL_LENGTH(N'tax.RuleVersion', N'PublishedBy') IS NOT NULL
    ALTER TABLE [tax].[RuleVersion] DROP COLUMN [PublishedBy];
GO
IF COL_LENGTH(N'tax.RuleVersion', N'ApprovedDate') IS NOT NULL
    ALTER TABLE [tax].[RuleVersion] DROP COLUMN [ApprovedDate];
GO
IF COL_LENGTH(N'tax.RuleVersion', N'ReviewedDate') IS NOT NULL
    ALTER TABLE [tax].[RuleVersion] DROP COLUMN [ReviewedDate];
GO
IF COL_LENGTH(N'tax.RuleVersion', N'SubmittedDate') IS NOT NULL
    ALTER TABLE [tax].[RuleVersion] DROP COLUMN [SubmittedDate];
GO
IF COL_LENGTH(N'tax.RuleVersion', N'SubmittedBy') IS NOT NULL
    ALTER TABLE [tax].[RuleVersion] DROP COLUMN [SubmittedBy];
GO
/* VersionNo rowversion cannot be dropped safely in all editions — leave if present. */
GO
