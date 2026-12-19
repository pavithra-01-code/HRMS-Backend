/* Rollback additive tax workspace only. Does not touch India TDS V1 or pay.GlobalTax*. */
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO
IF OBJECT_ID(N'tax.RuleVersion', N'U') IS NOT NULL DROP TABLE [tax].[RuleVersion];
IF OBJECT_ID(N'tax.AuditEvent', N'U') IS NOT NULL DROP TABLE [tax].[AuditEvent];
IF OBJECT_ID(N'tax.ConfigRecord', N'U') IS NOT NULL DROP TABLE [tax].[ConfigRecord];
GO
