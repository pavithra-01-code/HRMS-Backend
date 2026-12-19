-- Multi-layout payslip templates + historical stamp on pay.Payslip.
-- Idempotent. Also applied by PayrollSchemaPatchHostedService.
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH(N'pay.PayslipTemplate', N'LayoutStyle') IS NULL
    ALTER TABLE [pay].[PayslipTemplate] ADD [LayoutStyle] nvarchar(40) NOT NULL
        CONSTRAINT [DF_pay_PayslipTemplate_LayoutStyle] DEFAULT (N'Classic');
GO

IF COL_LENGTH(N'pay.PayslipTemplate', N'Description') IS NULL
    ALTER TABLE [pay].[PayslipTemplate] ADD [Description] nvarchar(500) NULL;
GO

IF COL_LENGTH(N'pay.Payslip', N'TemplateId') IS NULL
    ALTER TABLE [pay].[Payslip] ADD [TemplateId] bigint NULL;
GO

IF COL_LENGTH(N'pay.Payslip', N'TemplateCode') IS NULL
    ALTER TABLE [pay].[Payslip] ADD [TemplateCode] nvarchar(50) NULL;
GO

IF COL_LENGTH(N'pay.Payslip', N'LayoutStyle') IS NULL
    ALTER TABLE [pay].[Payslip] ADD [LayoutStyle] nvarchar(40) NULL;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_pay_Payslip_TemplateId')
   AND COL_LENGTH(N'pay.Payslip', N'TemplateId') IS NOT NULL
   AND OBJECT_ID(N'pay.PayslipTemplate', N'U') IS NOT NULL
BEGIN
    ALTER TABLE [pay].[Payslip] WITH NOCHECK
        ADD CONSTRAINT [FK_pay_Payslip_TemplateId]
        FOREIGN KEY ([TemplateId]) REFERENCES [pay].[PayslipTemplate]([Id]);
END
GO

-- Rename legacy default display name to Classic (code stays DEFAULT).
UPDATE [pay].[PayslipTemplate]
SET [Name] = N'Classic',
    [LayoutStyle] = N'Classic',
    [Description] = N'Original bordered office salary slip (default).'
WHERE [Code] = N'DEFAULT'
  AND ([Name] = N'Default payslip' OR [LayoutStyle] IS NULL OR [LayoutStyle] = N'');
GO
