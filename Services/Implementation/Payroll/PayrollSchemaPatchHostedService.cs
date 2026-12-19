using Hrms.DBContext;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll;

/// <summary>Adds payslip-engine columns on older databases so process-run and PDF download match the EF model.</summary>
public sealed class PayrollSchemaPatchHostedService(
    IServiceScopeFactory scopes,
    ILogger<PayrollSchemaPatchHostedService> logger) : IHostedService
{
    const string Patch = """
        IF COL_LENGTH(N'pay.PayrollComponent', N'PercentageOf') IS NULL
            ALTER TABLE [pay].[PayrollComponent] ADD [PercentageOf] nvarchar(50) NULL;
        IF COL_LENGTH(N'pay.SalaryStructureComponent', N'OverridePercentageOf') IS NULL
            ALTER TABLE [pay].[SalaryStructureComponent] ADD [OverridePercentageOf] nvarchar(50) NULL;
        IF COL_LENGTH(N'pay.SalaryStructure', N'PayStyle') IS NULL
            ALTER TABLE [pay].[SalaryStructure] ADD [PayStyle] nvarchar(80) NULL;
        IF COL_LENGTH(N'pay.PayrollLine', N'WorkingDays') IS NULL
            ALTER TABLE [pay].[PayrollLine] ADD [WorkingDays] decimal(6,2) NULL;
        IF COL_LENGTH(N'pay.PayrollLine', N'DaysWorked') IS NULL
            ALTER TABLE [pay].[PayrollLine] ADD [DaysWorked] decimal(6,2) NULL;
        IF COL_LENGTH(N'pay.PayrollLine', N'LeaveDays') IS NULL
            ALTER TABLE [pay].[PayrollLine] ADD [LeaveDays] decimal(6,2) NULL;
        IF COL_LENGTH(N'pay.PayrollLine', N'LateDays') IS NULL
            ALTER TABLE [pay].[PayrollLine] ADD [LateDays] decimal(6,2) NULL;
        IF COL_LENGTH(N'pay.PayrollLine', N'PaidLeaveDays') IS NULL
            ALTER TABLE [pay].[PayrollLine] ADD [PaidLeaveDays] decimal(6,2) NULL;
        IF COL_LENGTH(N'pay.PayrollLine', N'NightShiftDays') IS NULL
            ALTER TABLE [pay].[PayrollLine] ADD [NightShiftDays] decimal(6,2) NULL;
        IF COL_LENGTH(N'pay.PayrollLine', N'MasterSalary') IS NULL
            ALTER TABLE [pay].[PayrollLine] ADD [MasterSalary] decimal(18,2) NULL;
        IF COL_LENGTH(N'pay.Payslip', N'RevisionNumber') IS NULL
            ALTER TABLE [pay].[Payslip] ADD [RevisionNumber] int NOT NULL CONSTRAINT [DF_pay_Payslip_RevisionNumber] DEFAULT (1);
        IF COL_LENGTH(N'pay.Payslip', N'PasswordType') IS NULL
            ALTER TABLE [pay].[Payslip] ADD [PasswordType] nvarchar(20) NOT NULL CONSTRAINT [DF_pay_Payslip_PasswordType] DEFAULT (N'Pan');
        IF OBJECT_ID(N'pay.PayslipTemplate', N'U') IS NULL
        BEGIN
            CREATE TABLE [pay].[PayslipTemplate] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_PayslipTemplate] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_PayslipTemplate_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [BranchId] bigint NULL,
                [Code] nvarchar(50) NOT NULL,
                [Name] nvarchar(150) NOT NULL,
                [PasswordType] nvarchar(20) NOT NULL CONSTRAINT [DF_pay_PayslipTemplate_PasswordType] DEFAULT (N'Pan'),
                [HeaderJson] nvarchar(max) NULL,
                [IsDefault] bit NOT NULL CONSTRAINT [DF_pay_PayslipTemplate_IsDefault] DEFAULT (0),
                [EffectiveFrom] date NOT NULL,
                [EffectiveTo] date NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_PayslipTemplate_CreatedDate] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [DeletedDate] datetime2(3) NULL,
                [DeletedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_PayslipTemplate_IsDeleted] DEFAULT (0),
                [IsActive] bit NOT NULL CONSTRAINT [DF_pay_PayslipTemplate_IsActive] DEFAULT (1),
                [VersionNo] rowversion NOT NULL
            );
            CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_PayslipTemplate_Code] ON [pay].[PayslipTemplate] ([CompanyId], [Code]) WHERE [IsDeleted] = 0;
            CREATE UNIQUE NONCLUSTERED INDEX [UX_pay_PayslipTemplate_PublicId] ON [pay].[PayslipTemplate] ([PublicId]);
        END
        IF COL_LENGTH(N'pay.PayrollComponent', N'IncludeInGross') IS NULL
            ALTER TABLE [pay].[PayrollComponent] ADD [IncludeInGross] bit NOT NULL CONSTRAINT [DF_pay_PayrollComponent_IncludeInGross] DEFAULT (1);
        IF COL_LENGTH(N'pay.PayrollComponent', N'Applicability') IS NULL
            ALTER TABLE [pay].[PayrollComponent] ADD [Applicability] nvarchar(20) NOT NULL CONSTRAINT [DF_pay_PayrollComponent_Applicability] DEFAULT (N'All');
        EXEC(N'UPDATE [pay].[PayrollComponent] SET [IncludeInGross] = 0 WHERE [ComponentType] NOT IN (N''Earning'', N''Reimbursement'') AND [IncludeInGross] = 1;');
        IF OBJECT_ID(N'pay.EmployeeGroup', N'U') IS NULL
        BEGIN
            CREATE TABLE [pay].[EmployeeGroup] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_EmployeeGroup] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_EmployeeGroup_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [Name] nvarchar(150) NOT NULL,
                [IsActive] bit NOT NULL CONSTRAINT [DF_pay_EmployeeGroup_IsActive] DEFAULT (1),
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_EmployeeGroup_CreatedDate] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_EmployeeGroup_IsDeleted] DEFAULT (0)
            );
            CREATE UNIQUE INDEX [UX_pay_EmployeeGroup_PublicId] ON [pay].[EmployeeGroup]([PublicId]);
            CREATE UNIQUE INDEX [UX_pay_EmployeeGroup_Name] ON [pay].[EmployeeGroup]([CompanyId], [Name]) WHERE [IsDeleted] = 0;
        END
        IF OBJECT_ID(N'pay.EmployeeGroupMember', N'U') IS NULL
        BEGIN
            CREATE TABLE [pay].[EmployeeGroupMember] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_EmployeeGroupMember] PRIMARY KEY,
                [CompanyId] bigint NOT NULL,
                [EmployeeGroupId] bigint NOT NULL,
                [EmployeeId] bigint NOT NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_EmployeeGroupMember_IsDeleted] DEFAULT (0),
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_EmployeeGroupMember_CreatedDate] DEFAULT (SYSUTCDATETIME())
            );
            CREATE UNIQUE INDEX [UX_pay_EmployeeGroupMember] ON [pay].[EmployeeGroupMember]([EmployeeGroupId], [EmployeeId]) WHERE [IsDeleted] = 0;
        END
        IF OBJECT_ID(N'pay.PayrollComponentTarget', N'U') IS NULL
        BEGIN
            CREATE TABLE [pay].[PayrollComponentTarget] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_PayrollComponentTarget] PRIMARY KEY,
                [CompanyId] bigint NOT NULL,
                [PayrollComponentId] bigint NOT NULL,
                [TargetType] nvarchar(30) NOT NULL,
                [TargetId] bigint NOT NULL,
                [TargetKey] nvarchar(60) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_PayrollComponentTarget_CreatedDate] DEFAULT (SYSUTCDATETIME())
            );
            CREATE UNIQUE INDEX [UX_pay_PayrollComponentTarget] ON [pay].[PayrollComponentTarget]([CompanyId], [PayrollComponentId], [TargetType], [TargetId], [TargetKey]);
        END
        IF COL_LENGTH(N'pay.PayrollComponentTarget', N'TargetKey') IS NULL
            ALTER TABLE [pay].[PayrollComponentTarget] ADD [TargetKey] nvarchar(60) NULL;
        IF EXISTS (
            SELECT 1 FROM sys.columns
            WHERE [object_id] = OBJECT_ID(N'pay.PayrollComponentTarget') AND [name] = N'TargetType' AND [max_length] < 60
        )
            ALTER TABLE [pay].[PayrollComponentTarget] ALTER COLUMN [TargetType] nvarchar(30) NOT NULL;
        IF EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'UX_pay_PayrollComponentTarget' AND [object_id] = OBJECT_ID(N'pay.PayrollComponentTarget'))
            DROP INDEX [UX_pay_PayrollComponentTarget] ON [pay].[PayrollComponentTarget];
        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'UX_pay_PayrollComponentTarget' AND [object_id] = OBJECT_ID(N'pay.PayrollComponentTarget'))
            CREATE UNIQUE INDEX [UX_pay_PayrollComponentTarget]
                ON [pay].[PayrollComponentTarget]([CompanyId], [PayrollComponentId], [TargetType], [TargetId], [TargetKey]);
        IF COL_LENGTH(N'pay.PayrollStatutoryRule', N'Applicability') IS NULL
            ALTER TABLE [pay].[PayrollStatutoryRule] ADD [Applicability] nvarchar(20) NOT NULL CONSTRAINT [DF_pay_PayrollStatutoryRule_Applicability] DEFAULT (N'All');
        IF OBJECT_ID(N'pay.PayrollStatutoryRuleTarget', N'U') IS NULL
        BEGIN
            CREATE TABLE [pay].[PayrollStatutoryRuleTarget] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_PayrollStatutoryRuleTarget] PRIMARY KEY,
                [CompanyId] bigint NOT NULL,
                [PayrollStatutoryRuleId] bigint NOT NULL,
                [TargetType] nvarchar(30) NOT NULL,
                [TargetId] bigint NOT NULL,
                [TargetKey] nvarchar(60) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_PayrollStatutoryRuleTarget_CreatedDate] DEFAULT (SYSUTCDATETIME())
            );
            CREATE UNIQUE INDEX [UX_pay_PayrollStatutoryRuleTarget]
                ON [pay].[PayrollStatutoryRuleTarget]([CompanyId], [PayrollStatutoryRuleId], [TargetType], [TargetId], [TargetKey]);
        END
        IF COL_LENGTH(N'pay.PayrollStatutoryRuleTarget', N'TargetKey') IS NULL
            ALTER TABLE [pay].[PayrollStatutoryRuleTarget] ADD [TargetKey] nvarchar(60) NULL;
        IF EXISTS (
            SELECT 1 FROM sys.columns
            WHERE [object_id] = OBJECT_ID(N'pay.PayrollStatutoryRuleTarget') AND [name] = N'TargetType' AND [max_length] < 60
        )
            ALTER TABLE [pay].[PayrollStatutoryRuleTarget] ALTER COLUMN [TargetType] nvarchar(30) NOT NULL;
        IF EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'UX_pay_PayrollStatutoryRuleTarget' AND [object_id] = OBJECT_ID(N'pay.PayrollStatutoryRuleTarget'))
            DROP INDEX [UX_pay_PayrollStatutoryRuleTarget] ON [pay].[PayrollStatutoryRuleTarget];
        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'UX_pay_PayrollStatutoryRuleTarget' AND [object_id] = OBJECT_ID(N'pay.PayrollStatutoryRuleTarget'))
            CREATE UNIQUE INDEX [UX_pay_PayrollStatutoryRuleTarget]
                ON [pay].[PayrollStatutoryRuleTarget]([CompanyId], [PayrollStatutoryRuleId], [TargetType], [TargetId], [TargetKey]);
        IF COL_LENGTH(N'pay.PayrollStatutoryRule', N'WageBaseType') IS NULL
            ALTER TABLE [pay].[PayrollStatutoryRule] ADD [WageBaseType] nvarchar(30) NULL;
        IF COL_LENGTH(N'pay.PayrollStatutoryRule', N'WageComponentCodes') IS NULL
            ALTER TABLE [pay].[PayrollStatutoryRule] ADD [WageComponentCodes] nvarchar(2000) NULL;
        IF COL_LENGTH(N'pay.PayrollStatutoryRule', N'ContributionType') IS NULL
            ALTER TABLE [pay].[PayrollStatutoryRule] ADD [ContributionType] nvarchar(20) NULL;
        IF COL_LENGTH(N'pay.PayrollStatutoryRule', N'EmployerFixedAmount') IS NULL
            ALTER TABLE [pay].[PayrollStatutoryRule] ADD [EmployerFixedAmount] decimal(18,2) NULL;
        IF COL_LENGTH(N'pay.PayrollStatutoryRule', N'TaxRegime') IS NULL
            ALTER TABLE [pay].[PayrollStatutoryRule] ADD [TaxRegime] nvarchar(30) NULL;
        IF COL_LENGTH(N'pay.PayrollStatutoryRule', N'FinancialYear') IS NULL
            ALTER TABLE [pay].[PayrollStatutoryRule] ADD [FinancialYear] nvarchar(20) NULL;
        IF COL_LENGTH(N'pay.PayrollStatutoryRule', N'ConditionsJson') IS NULL
            ALTER TABLE [pay].[PayrollStatutoryRule] ADD [ConditionsJson] nvarchar(max) NULL;
        IF COL_LENGTH(N'pay.PayrollComponent', N'IsPtEligible') IS NULL
            ALTER TABLE [pay].[PayrollComponent] ADD [IsPtEligible] bit NOT NULL CONSTRAINT [DF_pay_PayrollComponent_IsPtEligible] DEFAULT (0);
        IF COL_LENGTH(N'pay.PayrollComponent', N'IsLwfEligible') IS NULL
            ALTER TABLE [pay].[PayrollComponent] ADD [IsLwfEligible] bit NOT NULL CONSTRAINT [DF_pay_PayrollComponent_IsLwfEligible] DEFAULT (0);
        IF COL_LENGTH(N'pay.EmployeeSalaryComponent', N'IsManualOverride') IS NULL
            ALTER TABLE [pay].[EmployeeSalaryComponent] ADD [IsManualOverride] bit NULL;
        IF COL_LENGTH(N'pay.PayrollRun', N'PayGroup') IS NULL
            ALTER TABLE [pay].[PayrollRun] ADD [PayGroup] nvarchar(30) NULL;
        IF COL_LENGTH(N'pay.PayrollRun', N'EmployeeScope') IS NULL
            ALTER TABLE [pay].[PayrollRun] ADD [EmployeeScope] nvarchar(20) NULL;
        IF COL_LENGTH(N'pay.PayrollRun', N'ScopeDepartmentId') IS NULL
            ALTER TABLE [pay].[PayrollRun] ADD [ScopeDepartmentId] bigint NULL;
        IF COL_LENGTH(N'pay.PayrollRun', N'ScopeCategoryCodes') IS NULL
            ALTER TABLE [pay].[PayrollRun] ADD [ScopeCategoryCodes] nvarchar(200) NULL;
        IF COL_LENGTH(N'emp.Employee', N'EmployeeCategoryCode') IS NULL
            ALTER TABLE [emp].[Employee] ADD [EmployeeCategoryCode] nvarchar(50) NULL;
        IF COL_LENGTH(N'pay.EmployeePtPeriodAccount', N'DeferredAdvances') IS NULL
            ALTER TABLE [pay].[EmployeePtPeriodAccount] ADD [DeferredAdvances] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeePtPeriodAccount_Deferred] DEFAULT ((0));
        IF COL_LENGTH(N'pay.PayrollLine', N'VerificationStatus') IS NULL
            ALTER TABLE [pay].[PayrollLine] ADD [VerificationStatus] nvarchar(20) NULL;
        IF COL_LENGTH(N'pay.PayrollLine', N'VerificationRemarks') IS NULL
            ALTER TABLE [pay].[PayrollLine] ADD [VerificationRemarks] nvarchar(500) NULL;
        IF EXISTS (
            SELECT 1
            FROM sys.check_constraints
            WHERE [name] = N'CK_pay_PayrollRun_Status'
              AND [parent_object_id] = OBJECT_ID(N'pay.PayrollRun')
        )
            ALTER TABLE [pay].[PayrollRun] DROP CONSTRAINT [CK_pay_PayrollRun_Status];
        IF NOT EXISTS (
            SELECT 1
            FROM sys.check_constraints
            WHERE [name] = N'CK_pay_PayrollRun_Status'
              AND [parent_object_id] = OBJECT_ID(N'pay.PayrollRun')
        )
            ALTER TABLE [pay].[PayrollRun] WITH CHECK ADD CONSTRAINT [CK_pay_PayrollRun_Status]
                CHECK ([Status] IN (N'Draft', N'Processing', N'Processed', N'Approved', N'Locked', N'Released', N'Cancelled'));
        IF COL_LENGTH(N'pay.PayrollStatutoryRule', N'DeductionMonths') IS NULL
            ALTER TABLE [pay].[PayrollStatutoryRule] ADD [DeductionMonths] nvarchar(50) NULL;
        IF COL_LENGTH(N'pay.PayrollStatutoryRule', N'BandsCsv') IS NULL
            ALTER TABLE [pay].[PayrollStatutoryRule] ADD [BandsCsv] nvarchar(max) NULL;
        IF COL_LENGTH(N'pay.PayrollStatutoryRule', N'SourceReference') IS NULL
            ALTER TABLE [pay].[PayrollStatutoryRule] ADD [SourceReference] nvarchar(500) NULL;
        IF COL_LENGTH(N'pay.PayrollStatutoryRule', N'ConfigStatus') IS NULL
            ALTER TABLE [pay].[PayrollStatutoryRule] ADD [ConfigStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_PayrollStatutoryRule_ConfigStatus] DEFAULT (N'Approved');
        IF COL_LENGTH(N'pay.PayrollLine', N'CalculationTrace') IS NULL
            ALTER TABLE [pay].[PayrollLine] ADD [CalculationTrace] nvarchar(max) NULL;
        IF COL_LENGTH(N'pay.PayrollLine', N'RuleVersions') IS NULL
            ALTER TABLE [pay].[PayrollLine] ADD [RuleVersions] nvarchar(1000) NULL;
        IF COL_LENGTH(N'pay.PayrollLine', N'OtherApprovedPaidDays') IS NULL
            ALTER TABLE [pay].[PayrollLine] ADD [OtherApprovedPaidDays] decimal(6,2) NULL;
        IF COL_LENGTH(N'pay.PayrollLine', N'UnpaidDays') IS NULL
            ALTER TABLE [pay].[PayrollLine] ADD [UnpaidDays] decimal(6,2) NULL;
        IF COL_LENGTH(N'pay.PayrollLine', N'LopDeductionAmount') IS NULL
            ALTER TABLE [pay].[PayrollLine] ADD [LopDeductionAmount] decimal(18,2) NULL;
        IF COL_LENGTH(N'pay.PayrollLine', N'AttendanceReviewStatus') IS NULL
            ALTER TABLE [pay].[PayrollLine] ADD [AttendanceReviewStatus] nvarchar(30) NULL;
        IF COL_LENGTH(N'pay.PayrollLine', N'AttendanceReviewRemarks') IS NULL
            ALTER TABLE [pay].[PayrollLine] ADD [AttendanceReviewRemarks] nvarchar(500) NULL;
        IF COL_LENGTH(N'pay.PayrollPolicy', N'LopMode') IS NULL
            ALTER TABLE [pay].[PayrollPolicy] ADD [LopMode] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_PayrollPolicy_LopMode] DEFAULT (N'ProratedEarnings');
        IF COL_LENGTH(N'pay.PayrollPolicy', N'LopWageBase') IS NULL
            ALTER TABLE [pay].[PayrollPolicy] ADD [LopWageBase] nvarchar(20) NOT NULL CONSTRAINT [DF_pay_PayrollPolicy_LopWageBase] DEFAULT (N'Gross');
        IF COL_LENGTH(N'pay.PayrollPolicy', N'LopDenominatorDays') IS NULL
            ALTER TABLE [pay].[PayrollPolicy] ADD [LopDenominatorDays] decimal(6,2) NULL;
        IF COL_LENGTH(N'pay.PayrollRun', N'LegalEntityId') IS NULL
            ALTER TABLE [pay].[PayrollRun] ADD [LegalEntityId] bigint NULL;
        IF COL_LENGTH(N'pay.PayrollRun', N'CountryCode') IS NULL
            ALTER TABLE [pay].[PayrollRun] ADD [CountryCode] nvarchar(2) NULL;
        IF COL_LENGTH(N'pay.PayrollRun', N'CountryPackCode') IS NULL
            ALTER TABLE [pay].[PayrollRun] ADD [CountryPackCode] nvarchar(30) NULL;
        IF COL_LENGTH(N'pay.PayrollRun', N'ReportingFxRate') IS NULL
            ALTER TABLE [pay].[PayrollRun] ADD [ReportingFxRate] decimal(18,8) NULL;
        IF COL_LENGTH(N'pay.PayrollRun', N'ReportingCurrencyCode') IS NULL
            ALTER TABLE [pay].[PayrollRun] ADD [ReportingCurrencyCode] nvarchar(3) NULL;
        IF COL_LENGTH(N'org.Company', N'CountryCode') IS NULL
            ALTER TABLE [org].[Company] ADD [CountryCode] nvarchar(2) NULL;
        IF COL_LENGTH(N'org.Branch', N'CountryCode') IS NULL
            ALTER TABLE [org].[Branch] ADD [CountryCode] nvarchar(2) NULL;
        IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = N'ref')
            EXEC(N'CREATE SCHEMA [ref]');
        IF OBJECT_ID(N'ref.Country', N'U') IS NULL
        BEGIN
            CREATE TABLE [ref].[Country] (
                [Code] char(2) NOT NULL CONSTRAINT [PK_ref_Country] PRIMARY KEY,
                [Name] nvarchar(100) NOT NULL,
                [DefaultCurrencyCode] char(3) NULL,
                [DefaultLocale] nvarchar(20) NULL,
                [DefaultTimeZoneId] nvarchar(64) NULL,
                [IsActive] bit NOT NULL CONSTRAINT [DF_ref_Country_IsActive] DEFAULT (1)
            );
        END
        IF OBJECT_ID(N'ref.Currency', N'U') IS NULL
        BEGIN
            CREATE TABLE [ref].[Currency] (
                [Code] char(3) NOT NULL CONSTRAINT [PK_ref_Currency] PRIMARY KEY,
                [Name] nvarchar(100) NOT NULL,
                [DecimalPlaces] tinyint NOT NULL CONSTRAINT [DF_ref_Currency_DecimalPlaces] DEFAULT (2),
                [IsActive] bit NOT NULL CONSTRAINT [DF_ref_Currency_IsActive] DEFAULT (1)
            );
        END
        IF OBJECT_ID(N'pay.PayrollLegalEntity', N'U') IS NULL
        BEGIN
            CREATE TABLE [pay].[PayrollLegalEntity] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_PayrollLegalEntity] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_PayrollLegalEntity_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [Code] nvarchar(50) NOT NULL,
                [Name] nvarchar(200) NOT NULL,
                [CountryCode] nvarchar(2) NOT NULL,
                [CurrencyCode] nvarchar(3) NOT NULL,
                [Locale] nvarchar(20) NULL,
                [TimeZoneId] nvarchar(64) NULL,
                [RegistrationNumber] nvarchar(100) NULL,
                [TaxIdentifier] nvarchar(100) NULL,
                [IsDefault] bit NOT NULL CONSTRAINT [DF_pay_PayrollLegalEntity_IsDefault] DEFAULT (0),
                [EffectiveFrom] date NOT NULL,
                [EffectiveTo] date NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_PayrollLegalEntity_CreatedDate] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_PayrollLegalEntity_IsDeleted] DEFAULT (0),
                [IsActive] bit NOT NULL CONSTRAINT [DF_pay_PayrollLegalEntity_IsActive] DEFAULT (1),
                [VersionNo] rowversion NOT NULL
            );
            CREATE UNIQUE INDEX [UX_pay_PayrollLegalEntity_PublicId] ON [pay].[PayrollLegalEntity]([PublicId]);
            CREATE UNIQUE INDEX [UX_pay_PayrollLegalEntity_Code] ON [pay].[PayrollLegalEntity]([CompanyId], [Code]) WHERE [IsDeleted] = 0;
        END
        IF OBJECT_ID(N'pay.EmployeeEmploymentAssignment', N'U') IS NULL
        BEGIN
            CREATE TABLE [pay].[EmployeeEmploymentAssignment] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_EmployeeEmploymentAssignment] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_EmployeeEmploymentAssignment_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [EmployeeId] bigint NOT NULL,
                [LegalEntityId] bigint NOT NULL,
                [BranchId] bigint NULL,
                [WorkCountryCode] nvarchar(2) NOT NULL,
                [TaxResidenceCountryCode] nvarchar(2) NULL,
                [EffectiveFrom] date NOT NULL,
                [EffectiveTo] date NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_PayrollLegalEntity_AssignCreated] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_EmployeeEmploymentAssignment_IsDeleted] DEFAULT (0),
                [IsActive] bit NOT NULL CONSTRAINT [DF_pay_EmployeeEmploymentAssignment_IsActive] DEFAULT (1),
                [VersionNo] rowversion NOT NULL
            );
            CREATE UNIQUE INDEX [UX_pay_EmployeeEmploymentAssignment_PublicId] ON [pay].[EmployeeEmploymentAssignment]([PublicId]);
            CREATE INDEX [IX_pay_EmployeeEmploymentAssignment_Employee] ON [pay].[EmployeeEmploymentAssignment]([CompanyId], [EmployeeId], [EffectiveFrom]);
        END
        IF OBJECT_ID(N'pay.PayrollCountryPack', N'U') IS NULL
        BEGIN
            CREATE TABLE [pay].[PayrollCountryPack] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_PayrollCountryPack] PRIMARY KEY,
                [Code] nvarchar(30) NOT NULL,
                [CountryCode] nvarchar(2) NOT NULL,
                [Name] nvarchar(150) NOT NULL,
                [Version] nvarchar(20) NOT NULL,
                [ApprovalStatus] nvarchar(20) NOT NULL CONSTRAINT [DF_pay_PayrollCountryPack_ApprovalStatus] DEFAULT (N'Draft'),
                [IsActive] bit NOT NULL CONSTRAINT [DF_pay_PayrollCountryPack_IsActive] DEFAULT (1),
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_PayrollCountryPack_CreatedDate] DEFAULT (SYSUTCDATETIME())
            );
            CREATE UNIQUE INDEX [UX_pay_PayrollCountryPack_Code] ON [pay].[PayrollCountryPack]([Code]);
        END
        IF OBJECT_ID(N'pay.PayrollReportingFxRate', N'U') IS NULL
        BEGIN
            CREATE TABLE [pay].[PayrollReportingFxRate] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_PayrollReportingFxRate] PRIMARY KEY,
                [CompanyId] bigint NOT NULL,
                [FromCurrencyCode] nvarchar(3) NOT NULL,
                [ToCurrencyCode] nvarchar(3) NOT NULL,
                [Rate] decimal(18,8) NOT NULL,
                [RateDate] date NOT NULL,
                [Source] nvarchar(50) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_PayrollReportingFxRate_CreatedDate] DEFAULT (SYSUTCDATETIME())
            );
            CREATE INDEX [IX_pay_PayrollReportingFxRate] ON [pay].[PayrollReportingFxRate]([CompanyId], [FromCurrencyCode], [ToCurrencyCode], [RateDate]);
        END

        IF OBJECT_ID(N'ref.Currency', N'U') IS NOT NULL
        BEGIN
            IF NOT EXISTS (SELECT 1 FROM [ref].[Currency] WHERE [Code] = N'INR')
                INSERT INTO [ref].[Currency] ([Code], [Name], [DecimalPlaces], [IsActive]) VALUES (N'INR', N'Indian Rupee', 2, 1);
            IF NOT EXISTS (SELECT 1 FROM [ref].[Currency] WHERE [Code] = N'USD')
                INSERT INTO [ref].[Currency] ([Code], [Name], [DecimalPlaces], [IsActive]) VALUES (N'USD', N'US Dollar', 2, 1);
            IF NOT EXISTS (SELECT 1 FROM [ref].[Currency] WHERE [Code] = N'AED')
                INSERT INTO [ref].[Currency] ([Code], [Name], [DecimalPlaces], [IsActive]) VALUES (N'AED', N'UAE Dirham', 2, 1);
            IF NOT EXISTS (SELECT 1 FROM [ref].[Currency] WHERE [Code] = N'EUR')
                INSERT INTO [ref].[Currency] ([Code], [Name], [DecimalPlaces], [IsActive]) VALUES (N'EUR', N'Euro', 2, 1);
            IF NOT EXISTS (SELECT 1 FROM [ref].[Currency] WHERE [Code] = N'GBP')
                INSERT INTO [ref].[Currency] ([Code], [Name], [DecimalPlaces], [IsActive]) VALUES (N'GBP', N'Pound Sterling', 2, 1);
        END

        IF OBJECT_ID(N'ref.Country', N'U') IS NOT NULL
        BEGIN
            IF NOT EXISTS (SELECT 1 FROM [ref].[Country] WHERE [Code] = N'IN')
                INSERT INTO [ref].[Country] ([Code], [Name], [DefaultCurrencyCode], [DefaultLocale], [DefaultTimeZoneId], [IsActive])
                VALUES (N'IN', N'India', N'INR', N'en-IN', N'Asia/Kolkata', 1);
            IF NOT EXISTS (SELECT 1 FROM [ref].[Country] WHERE [Code] = N'AE')
                INSERT INTO [ref].[Country] ([Code], [Name], [DefaultCurrencyCode], [DefaultLocale], [DefaultTimeZoneId], [IsActive])
                VALUES (N'AE', N'United Arab Emirates', N'AED', N'en-AE', N'Asia/Dubai', 1);
            IF NOT EXISTS (SELECT 1 FROM [ref].[Country] WHERE [Code] = N'US')
                INSERT INTO [ref].[Country] ([Code], [Name], [DefaultCurrencyCode], [DefaultLocale], [DefaultTimeZoneId], [IsActive])
                VALUES (N'US', N'United States', N'USD', N'en-US', N'America/New_York', 1);
            IF NOT EXISTS (SELECT 1 FROM [ref].[Country] WHERE [Code] = N'GB')
                INSERT INTO [ref].[Country] ([Code], [Name], [DefaultCurrencyCode], [DefaultLocale], [DefaultTimeZoneId], [IsActive])
                VALUES (N'GB', N'United Kingdom', N'GBP', N'en-GB', N'Europe/London', 1);
        END

        IF COL_LENGTH(N'org.Company', N'CountryCode') IS NOT NULL
        BEGIN
            UPDATE [org].[Company] SET [CountryCode] = N'IN'
            WHERE [CountryCode] IS NULL AND (
                UPPER(LTRIM(RTRIM(ISNULL([Country], N'')))) IN (N'IN', N'IND', N'INDIA', N'INDIAN')
                OR [Country] LIKE N'%India%' OR [Country] LIKE N'%INDIAN%');
            UPDATE [org].[Company] SET [CountryCode] = N'AE'
            WHERE [CountryCode] IS NULL AND (
                UPPER(LTRIM(RTRIM(ISNULL([Country], N'')))) IN (N'AE', N'UAE', N'ARE')
                OR [Country] LIKE N'%Emirates%' OR [Country] LIKE N'%UAE%' OR [Country] LIKE N'%Dubai%');
            UPDATE [org].[Company] SET [CountryCode] = N'US'
            WHERE [CountryCode] IS NULL AND (
                UPPER(LTRIM(RTRIM(ISNULL([Country], N'')))) IN (N'US', N'USA')
                OR [Country] LIKE N'%United States%' OR [Country] LIKE N'%USA%');
            UPDATE [org].[Company] SET [CountryCode] = N'GB'
            WHERE [CountryCode] IS NULL AND (
                UPPER(LTRIM(RTRIM(ISNULL([Country], N'')))) IN (N'GB', N'UK', N'GBR')
                OR [Country] LIKE N'%United Kingdom%' OR [Country] LIKE N'%Britain%');
        END

        IF COL_LENGTH(N'org.Branch', N'CountryCode') IS NOT NULL
        BEGIN
            UPDATE [org].[Branch] SET [CountryCode] = N'IN'
            WHERE [CountryCode] IS NULL AND (
                UPPER(LTRIM(RTRIM(ISNULL([Country], N'')))) IN (N'IN', N'IND', N'INDIA', N'INDIAN')
                OR [Country] LIKE N'%India%' OR [Country] LIKE N'%INDIAN%');
            UPDATE [org].[Branch] SET [CountryCode] = N'AE'
            WHERE [CountryCode] IS NULL AND (
                UPPER(LTRIM(RTRIM(ISNULL([Country], N'')))) IN (N'AE', N'UAE', N'ARE')
                OR [Country] LIKE N'%Emirates%' OR [Country] LIKE N'%UAE%' OR [Country] LIKE N'%Dubai%');
            UPDATE [org].[Branch] SET [CountryCode] = N'US'
            WHERE [CountryCode] IS NULL AND (
                UPPER(LTRIM(RTRIM(ISNULL([Country], N'')))) IN (N'US', N'USA')
                OR [Country] LIKE N'%United States%' OR [Country] LIKE N'%USA%');
            UPDATE [org].[Branch] SET [CountryCode] = N'GB'
            WHERE [CountryCode] IS NULL AND (
                UPPER(LTRIM(RTRIM(ISNULL([Country], N'')))) IN (N'GB', N'UK', N'GBR')
                OR [Country] LIKE N'%United Kingdom%' OR [Country] LIKE N'%Britain%');
        END

        IF OBJECT_ID(N'pay.PayrollCountryPack', N'U') IS NOT NULL
        BEGIN
            IF NOT EXISTS (SELECT 1 FROM [pay].[PayrollCountryPack] WHERE [Code] = N'IN-INDIA')
                INSERT INTO [pay].[PayrollCountryPack] ([Code], [CountryCode], [Name], [Version], [ApprovalStatus], [IsActive], [CreatedDate])
                VALUES (N'IN-INDIA', N'IN', N'India Payroll Pack', N'1.0', N'Approved', 1, SYSUTCDATETIME());
            ELSE
                UPDATE [pay].[PayrollCountryPack]
                SET [ApprovalStatus] = N'Approved', [IsActive] = 1, [CountryCode] = N'IN', [Name] = N'India Payroll Pack'
                WHERE [Code] = N'IN-INDIA';
            IF NOT EXISTS (SELECT 1 FROM [pay].[PayrollCountryPack] WHERE [Code] = N'AE-UAE')
                INSERT INTO [pay].[PayrollCountryPack] ([Code], [CountryCode], [Name], [Version], [ApprovalStatus], [IsActive], [CreatedDate])
                VALUES (N'AE-UAE', N'AE', N'UAE Payroll Pack', N'0.1', N'Draft', 1, SYSUTCDATETIME());
        END

        IF COL_LENGTH(N'pay.PayrollRun', N'AttendanceFetchedAt') IS NULL
            ALTER TABLE [pay].[PayrollRun] ADD [AttendanceFetchedAt] datetime2(3) NULL;
        IF COL_LENGTH(N'pay.PayrollRun', N'AttendanceApprovedAt') IS NULL
            ALTER TABLE [pay].[PayrollRun] ADD [AttendanceApprovedAt] datetime2(3) NULL;
        IF COL_LENGTH(N'pay.PayrollLine', N'WeeklyOffDays') IS NULL
            ALTER TABLE [pay].[PayrollLine] ADD [WeeklyOffDays] decimal(6,2) NULL;
        IF COL_LENGTH(N'pay.PayrollLine', N'HolidayDays') IS NULL
            ALTER TABLE [pay].[PayrollLine] ADD [HolidayDays] decimal(6,2) NULL;
        IF OBJECT_ID(N'pay.PayrollAttendanceDay', N'U') IS NULL
        BEGIN
            CREATE TABLE [pay].[PayrollAttendanceDay] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_PayrollAttendanceDay] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_PayrollAttendanceDay_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [PayrollRunId] bigint NOT NULL,
                [PayrollLineId] bigint NOT NULL,
                [AttendanceDate] date NOT NULL,
                [Kind] nvarchar(40) NOT NULL,
                [Unit] decimal(6,2) NOT NULL CONSTRAINT [DF_pay_PayrollAttendanceDay_Unit] DEFAULT ((1)),
                [Source] nvarchar(40) NOT NULL,
                [Note] nvarchar(200) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_PayrollAttendanceDay_CreatedDate] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL
            );
            CREATE UNIQUE INDEX [UX_pay_PayrollAttendanceDay_LineDate]
                ON [pay].[PayrollAttendanceDay]([CompanyId], [PayrollLineId], [AttendanceDate]);
            CREATE INDEX [IX_pay_PayrollAttendanceDay_Run]
                ON [pay].[PayrollAttendanceDay]([CompanyId], [PayrollRunId]);
        END

        IF OBJECT_ID(N'pay.EmployeeTdsAnnualAccount', N'U') IS NULL
        BEGIN
            CREATE TABLE [pay].[EmployeeTdsAnnualAccount] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_EmployeeTdsAnnualAccount] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_EmployeeTdsAnnualAccount_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [EmployeeId] bigint NOT NULL,
                [FinancialYear] nvarchar(20) NOT NULL,
                [TaxRegime] nvarchar(20) NULL,
                [CalculationMode] nvarchar(20) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsAnnualAccount_Mode] DEFAULT (N'Yearly'),
                [EstimatedAnnualTaxableIncome] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsAnnualAccount_Est] DEFAULT ((0)),
                [YtdTaxableIncome] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsAnnualAccount_YtdTax] DEFAULT ((0)),
                [AnnualTaxLiability] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsAnnualAccount_Liability] DEFAULT ((0)),
                [YtdTdsDeducted] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsAnnualAccount_YtdTds] DEFAULT ((0)),
                [RemainingTax] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsAnnualAccount_Remain] DEFAULT ((0)),
                [RemainingSalaryPayments] int NOT NULL CONSTRAINT [DF_pay_EmployeeTdsAnnualAccount_Payments] DEFAULT ((0)),
                [TdsStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsAnnualAccount_Status] DEFAULT (N'Active'),
                [HoldReason] nvarchar(500) NULL,
                [HoldEffectiveFrom] date NULL,
                [HoldBy] bigint NULL,
                [ExpectedRejoinDate] date NULL,
                [ActualRejoinDate] date NULL,
                [ApplicableRulePublicId] uniqueidentifier NULL,
                [ApplicableRuleCode] nvarchar(50) NULL,
                [LastCalculatedAt] datetime2(3) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsAnnualAccount_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_EmployeeTdsAnnualAccount_Deleted] DEFAULT ((0)),
                [VersionNo] rowversion NOT NULL
            );
            CREATE UNIQUE INDEX [UX_pay_EmployeeTdsAnnualAccount_PublicId] ON [pay].[EmployeeTdsAnnualAccount]([PublicId]);
            CREATE UNIQUE INDEX [UX_pay_EmployeeTdsAnnualAccount_EmpFy]
                ON [pay].[EmployeeTdsAnnualAccount]([CompanyId], [EmployeeId], [FinancialYear]) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'pay.EmployeeTdsCalculationHistory', N'U') IS NULL
        BEGIN
            CREATE TABLE [pay].[EmployeeTdsCalculationHistory] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_EmployeeTdsCalculationHistory] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_EmployeeTdsHistory_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [EmployeeId] bigint NOT NULL,
                [PayrollRunId] bigint NULL,
                [PayrollLineId] bigint NULL,
                [FinancialYear] nvarchar(20) NOT NULL,
                [CalculationMode] nvarchar(20) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsHistory_Mode] DEFAULT (N'Yearly'),
                [MonthlyTaxableIncome] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsHistory_Monthly] DEFAULT ((0)),
                [EstimatedAnnualTaxableIncome] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsHistory_Est] DEFAULT ((0)),
                [AnnualTaxLiability] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsHistory_Liability] DEFAULT ((0)),
                [PreviousTdsDeducted] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsHistory_Prev] DEFAULT ((0)),
                [CurrentTds] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsHistory_Current] DEFAULT ((0)),
                [RemainingTax] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsHistory_Remain] DEFAULT ((0)),
                [RemainingSalaryPayments] int NOT NULL CONSTRAINT [DF_pay_EmployeeTdsHistory_Payments] DEFAULT ((0)),
                [CalculationVersion] nvarchar(40) NULL,
                [DetailJson] nvarchar(max) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_EmployeeTdsHistory_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_EmployeeTdsHistory_Deleted] DEFAULT ((0))
            );
            CREATE UNIQUE INDEX [UX_pay_EmployeeTdsCalculationHistory_PublicId] ON [pay].[EmployeeTdsCalculationHistory]([PublicId]);
            CREATE INDEX [IX_pay_EmployeeTdsHistory_EmpFy]
                ON [pay].[EmployeeTdsCalculationHistory]([CompanyId], [EmployeeId], [FinancialYear]);
            CREATE UNIQUE INDEX [UX_pay_EmployeeTdsHistory_RunEmp]
                ON [pay].[EmployeeTdsCalculationHistory]([CompanyId], [PayrollRunId], [EmployeeId])
                WHERE [PayrollRunId] IS NOT NULL AND [IsDeleted] = 0;
        END

        IF COL_LENGTH(N'emp.Employee', N'IsPtExempt') IS NULL
            ALTER TABLE [emp].[Employee] ADD [IsPtExempt] bit NOT NULL CONSTRAINT [DF_emp_Employee_IsPtExempt] DEFAULT ((0));
        IF COL_LENGTH(N'emp.Employee', N'PtExemptFrom') IS NULL
            ALTER TABLE [emp].[Employee] ADD [PtExemptFrom] date NULL;
        IF COL_LENGTH(N'emp.Employee', N'PtExemptTo') IS NULL
            ALTER TABLE [emp].[Employee] ADD [PtExemptTo] date NULL;
        IF COL_LENGTH(N'emp.Employee', N'PtExemptReason') IS NULL
            ALTER TABLE [emp].[Employee] ADD [PtExemptReason] nvarchar(500) NULL;
        IF COL_LENGTH(N'emp.Employee', N'PtExemptApprovedBy') IS NULL
            ALTER TABLE [emp].[Employee] ADD [PtExemptApprovedBy] bigint NULL;
        IF COL_LENGTH(N'emp.Employee', N'PtExemptApprovedAt') IS NULL
            ALTER TABLE [emp].[Employee] ADD [PtExemptApprovedAt] datetime2(3) NULL;

        IF OBJECT_ID(N'pay.EmployeePtPeriodAccount', N'U') IS NULL
        BEGIN
            CREATE TABLE [pay].[EmployeePtPeriodAccount] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_EmployeePtPeriodAccount] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_EmployeePtPeriodAccount_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [EmployeeId] bigint NOT NULL,
                [AssessmentPeriodKey] nvarchar(20) NOT NULL,
                [PeriodStart] date NOT NULL,
                [PeriodEnd] date NOT NULL,
                [CalculationMethod] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_EmployeePtPeriodAccount_Method] DEFAULT (N'HalfYearlyCumulative'),
                [CumulativeEarnedGross] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeePtPeriodAccount_Gross] DEFAULT ((0)),
                [HalfYearlyLiability] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeePtPeriodAccount_Liability] DEFAULT ((0)),
                [AdvancesDeducted] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeePtPeriodAccount_Advances] DEFAULT ((0)),
                [AdjustmentsDeducted] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeePtPeriodAccount_Adj] DEFAULT ((0)),
                [CreditRefunded] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeePtPeriodAccount_Credit] DEFAULT ((0)),
                [TotalRetained] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeePtPeriodAccount_Retained] DEFAULT ((0)),
                [ApplicableRulePublicId] uniqueidentifier NULL,
                [ApplicableRuleCode] nvarchar(50) NULL,
                [Status] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_EmployeePtPeriodAccount_Status] DEFAULT (N'Open'),
                [LastCalculatedAt] datetime2(3) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_EmployeePtPeriodAccount_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_EmployeePtPeriodAccount_Deleted] DEFAULT ((0)),
                [VersionNo] rowversion NOT NULL
            );
            CREATE UNIQUE INDEX [UX_pay_EmployeePtPeriodAccount_PublicId] ON [pay].[EmployeePtPeriodAccount]([PublicId]);
            CREATE UNIQUE INDEX [UX_pay_EmployeePtPeriodAccount_EmpPeriod]
                ON [pay].[EmployeePtPeriodAccount]([CompanyId], [EmployeeId], [AssessmentPeriodKey]) WHERE [IsDeleted] = 0;
        END

        IF OBJECT_ID(N'pay.EmployeePtCalculationHistory', N'U') IS NULL
        BEGIN
            CREATE TABLE [pay].[EmployeePtCalculationHistory] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_EmployeePtCalculationHistory] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_EmployeePtHistory_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [EmployeeId] bigint NOT NULL,
                [PayrollRunId] bigint NULL,
                [PayrollLineId] bigint NULL,
                [AssessmentPeriodKey] nvarchar(20) NOT NULL,
                [PeriodStart] date NOT NULL,
                [PeriodEnd] date NOT NULL,
                [PayrollPeriodStart] date NOT NULL,
                [MonthAction] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_EmployeePtHistory_Action] DEFAULT (N'Advance'),
                [CurrentEarnedGross] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeePtHistory_CurrentGross] DEFAULT ((0)),
                [CumulativeEarnedGross] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeePtHistory_CumGross] DEFAULT ((0)),
                [HalfYearlyLiability] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeePtHistory_Liability] DEFAULT ((0)),
                [PreviousDeductions] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeePtHistory_Prev] DEFAULT ((0)),
                [CurrentDeduction] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeePtHistory_Current] DEFAULT ((0)),
                [CreditRefund] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeePtHistory_Credit] DEFAULT ((0)),
                [MonthlyAdvance] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_EmployeePtHistory_Advance] DEFAULT ((0)),
                [CalculationVersion] nvarchar(40) NULL,
                [DetailJson] nvarchar(max) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_EmployeePtHistory_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_EmployeePtHistory_Deleted] DEFAULT ((0))
            );
            CREATE UNIQUE INDEX [UX_pay_EmployeePtCalculationHistory_PublicId] ON [pay].[EmployeePtCalculationHistory]([PublicId]);
            CREATE INDEX [IX_pay_EmployeePtHistory_EmpPeriod]
                ON [pay].[EmployeePtCalculationHistory]([CompanyId], [EmployeeId], [AssessmentPeriodKey]);
            CREATE UNIQUE INDEX [UX_pay_EmployeePtHistory_RunEmp]
                ON [pay].[EmployeePtCalculationHistory]([CompanyId], [PayrollRunId], [EmployeeId])
                WHERE [PayrollRunId] IS NOT NULL AND [IsDeleted] = 0;
        END
        """;

    const string LayoutPatch = """
        IF COL_LENGTH(N'pay.PayslipTemplate', N'LayoutStyle') IS NULL
            ALTER TABLE [pay].[PayslipTemplate] ADD [LayoutStyle] nvarchar(40) NOT NULL
                CONSTRAINT [DF_pay_PayslipTemplate_LayoutStyle] DEFAULT (N'Classic');
        IF COL_LENGTH(N'pay.PayslipTemplate', N'Description') IS NULL
            ALTER TABLE [pay].[PayslipTemplate] ADD [Description] nvarchar(500) NULL;
        IF COL_LENGTH(N'pay.Payslip', N'TemplateId') IS NULL
            ALTER TABLE [pay].[Payslip] ADD [TemplateId] bigint NULL;
        IF COL_LENGTH(N'pay.Payslip', N'TemplateCode') IS NULL
            ALTER TABLE [pay].[Payslip] ADD [TemplateCode] nvarchar(50) NULL;
        IF COL_LENGTH(N'pay.Payslip', N'LayoutStyle') IS NULL
            ALTER TABLE [pay].[Payslip] ADD [LayoutStyle] nvarchar(40) NULL;
        """;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<HrmsDbContext>();
            await db.Database.ExecuteSqlRawAsync(Patch, cancellationToken);
            await db.Database.ExecuteSqlRawAsync(LayoutPatch, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Payslip schema patch failed. Run Support/Database/Alter_20261023_PayslipEngine.sql manually.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
