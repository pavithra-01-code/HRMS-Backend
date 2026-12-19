-- Rollback for Alter_20261119_GlobalTaxConfigurationManagement.sql
-- Does NOT touch India TDS V1 or earlier Global Tax / Loan tables from 20261117/18.

SET NOCOUNT ON;

IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_pay_GlobalTaxRuleSetVersion_ActivePeriod' AND object_id = OBJECT_ID(N'pay.GlobalTaxRuleSetVersion'))
    DROP INDEX [UX_pay_GlobalTaxRuleSetVersion_ActivePeriod] ON [pay].[GlobalTaxRuleSetVersion];
GO

IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_GlobalTaxRuleSetVersion_Jurisdiction')
    ALTER TABLE [pay].[GlobalTaxRuleSetVersion] DROP CONSTRAINT [FK_pay_GlobalTaxRuleSetVersion_Jurisdiction];
GO

-- Drop additive columns only if present (safe for environments that never applied 20261119).
IF OBJECT_ID(N'pay.GlobalTaxRuleSetVersion', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'pay.GlobalTaxRuleSetVersion', N'GlobalTaxJurisdictionId') IS NOT NULL
        ALTER TABLE [pay].[GlobalTaxRuleSetVersion] DROP COLUMN [GlobalTaxJurisdictionId];
    IF COL_LENGTH(N'pay.GlobalTaxRuleSetVersion', N'Notes') IS NOT NULL
        ALTER TABLE [pay].[GlobalTaxRuleSetVersion] DROP COLUMN [Notes];
    IF COL_LENGTH(N'pay.GlobalTaxRuleSetVersion', N'LegalReference') IS NOT NULL
        ALTER TABLE [pay].[GlobalTaxRuleSetVersion] DROP COLUMN [LegalReference];
    IF COL_LENGTH(N'pay.GlobalTaxRuleSetVersion', N'SourceUrl') IS NOT NULL
        ALTER TABLE [pay].[GlobalTaxRuleSetVersion] DROP COLUMN [SourceUrl];
    IF COL_LENGTH(N'pay.GlobalTaxRuleSetVersion', N'CurrencyCode') IS NOT NULL
    BEGIN
        DECLARE @df sysname;
        SELECT @df = dc.name
        FROM sys.default_constraints dc
        INNER JOIN sys.columns c ON c.default_object_id = dc.object_id AND c.object_id = dc.parent_object_id
        WHERE dc.parent_object_id = OBJECT_ID(N'pay.GlobalTaxRuleSetVersion') AND c.name = N'CurrencyCode';
        IF @df IS NOT NULL EXEC(N'ALTER TABLE [pay].[GlobalTaxRuleSetVersion] DROP CONSTRAINT [' + @df + N']');
        ALTER TABLE [pay].[GlobalTaxRuleSetVersion] DROP COLUMN [CurrencyCode];
    END
    IF COL_LENGTH(N'pay.GlobalTaxRuleSetVersion', N'ActivatedAt') IS NOT NULL
        ALTER TABLE [pay].[GlobalTaxRuleSetVersion] DROP COLUMN [ActivatedAt];
    IF COL_LENGTH(N'pay.GlobalTaxRuleSetVersion', N'ActivatedBy') IS NOT NULL
        ALTER TABLE [pay].[GlobalTaxRuleSetVersion] DROP COLUMN [ActivatedBy];
    IF COL_LENGTH(N'pay.GlobalTaxRuleSetVersion', N'RejectedAt') IS NOT NULL
        ALTER TABLE [pay].[GlobalTaxRuleSetVersion] DROP COLUMN [RejectedAt];
    IF COL_LENGTH(N'pay.GlobalTaxRuleSetVersion', N'RejectedBy') IS NOT NULL
        ALTER TABLE [pay].[GlobalTaxRuleSetVersion] DROP COLUMN [RejectedBy];
    IF COL_LENGTH(N'pay.GlobalTaxRuleSetVersion', N'SubmittedAt') IS NOT NULL
        ALTER TABLE [pay].[GlobalTaxRuleSetVersion] DROP COLUMN [SubmittedAt];
    IF COL_LENGTH(N'pay.GlobalTaxRuleSetVersion', N'SubmittedBy') IS NOT NULL
        ALTER TABLE [pay].[GlobalTaxRuleSetVersion] DROP COLUMN [SubmittedBy];
    IF COL_LENGTH(N'pay.GlobalTaxRuleSetVersion', N'CreatedBy') IS NOT NULL
        ALTER TABLE [pay].[GlobalTaxRuleSetVersion] DROP COLUMN [CreatedBy];
END
GO

IF OBJECT_ID(N'pay.GlobalTaxJurisdiction', N'U') IS NOT NULL
    DROP TABLE [pay].[GlobalTaxJurisdiction];
GO
