using Hrms.DBContext;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.CompanyLoan;

/// <summary>
/// Ensures Company Loan policy tables exist on older UAT databases so publish → employee listing works.
/// </summary>
public sealed class CompanyLoanSchemaPatchHostedService(
    IServiceScopeFactory scopes,
    ILogger<CompanyLoanSchemaPatchHostedService> logger) : IHostedService
{
    const string Patch = """
        IF OBJECT_ID(N'pay.LoanPolicy', N'U') IS NULL
        BEGIN
            CREATE TABLE [pay].[LoanPolicy] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_LoanPolicy] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_LoanPolicy_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [PolicyCode] nvarchar(50) NOT NULL,
                [Name] nvarchar(150) NOT NULL,
                [Description] nvarchar(1000) NULL,
                [LoanType] nvarchar(60) NOT NULL CONSTRAINT [DF_pay_LoanPolicy_LoanType] DEFAULT (N'Personal Loan'),
                [CountryCode] nvarchar(2) NULL,
                [EffectiveFrom] date NULL,
                [EffectiveTo] date NULL,
                [IsActive] bit NOT NULL CONSTRAINT [DF_pay_LoanPolicy_Active] DEFAULT ((1)),
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_LoanPolicy_Created] DEFAULT (SYSUTCDATETIME()),
                [ModifiedDate] datetime2(3) NULL,
                [ModifiedBy] bigint NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_LoanPolicy_Deleted] DEFAULT ((0))
            );
            CREATE UNIQUE INDEX [UX_pay_LoanPolicy_Code]
                ON [pay].[LoanPolicy]([CompanyId], [PolicyCode]) WHERE [IsDeleted] = 0;
        END

        IF COL_LENGTH(N'pay.LoanPolicy', N'Description') IS NULL
            ALTER TABLE [pay].[LoanPolicy] ADD [Description] nvarchar(1000) NULL;
        IF COL_LENGTH(N'pay.LoanPolicy', N'LoanType') IS NULL
            ALTER TABLE [pay].[LoanPolicy] ADD [LoanType] nvarchar(60) NOT NULL CONSTRAINT [DF_pay_LoanPolicy_LoanType2] DEFAULT (N'Personal Loan');
        IF COL_LENGTH(N'pay.LoanPolicy', N'CountryCode') IS NULL
            ALTER TABLE [pay].[LoanPolicy] ADD [CountryCode] nvarchar(2) NULL;
        IF COL_LENGTH(N'pay.LoanPolicy', N'EffectiveFrom') IS NULL
            ALTER TABLE [pay].[LoanPolicy] ADD [EffectiveFrom] date NULL;
        IF COL_LENGTH(N'pay.LoanPolicy', N'EffectiveTo') IS NULL
            ALTER TABLE [pay].[LoanPolicy] ADD [EffectiveTo] date NULL;
        IF COL_LENGTH(N'pay.LoanPolicy', N'ModifiedDate') IS NULL
            ALTER TABLE [pay].[LoanPolicy] ADD [ModifiedDate] datetime2(3) NULL;
        IF COL_LENGTH(N'pay.LoanPolicy', N'ModifiedBy') IS NULL
            ALTER TABLE [pay].[LoanPolicy] ADD [ModifiedBy] bigint NULL;

        IF OBJECT_ID(N'pay.LoanPolicyVersion', N'U') IS NULL
        BEGIN
            CREATE TABLE [pay].[LoanPolicyVersion] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_LoanPolicyVersion] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [LoanPolicyId] bigint NOT NULL,
                [VersionNo] int NOT NULL,
                [MinAmount] decimal(18,2) NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_Min] DEFAULT ((0)),
                [MaxAmount] decimal(18,2) NULL,
                [InterestMethod] nvarchar(40) NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_Method] DEFAULT (N'InterestFreeEqualPrincipal'),
                [InterestRateAnnual] decimal(9,6) NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_Rate] DEFAULT ((0)),
                [MinTenureMonths] int NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_MinTen] DEFAULT ((1)),
                [MaxTenureMonths] int NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_MaxTen] DEFAULT ((60)),
                [RepaymentFrequency] nvarchar(20) NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_Freq] DEFAULT (N'Monthly'),
                [GracePeriodDays] int NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_Grace] DEFAULT ((0)),
                [PayrollPriority] int NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_Priority] DEFAULT ((100)),
                [NetPayFloorAmount] decimal(18,2) NULL,
                [NetPayFloorPercent] decimal(9,4) NULL,
                [AllowPartialRecovery] bit NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_Partial] DEFAULT ((1)),
                [EnablePayrollRecovery] bit NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_EnablePayroll] DEFAULT ((1)),
                [AllowPartialDisbursement] bit NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_PartialDisb] DEFAULT ((0)),
                [AllowEarlyRepayment] bit NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_Early] DEFAULT ((1)),
                [MaxActiveLoansPerEmployee] int NULL,
                [ConfigJson] nvarchar(max) NULL,
                [EffectiveFrom] date NOT NULL,
                [EffectiveTo] date NULL,
                [ApprovalStatus] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_Status] DEFAULT (N'Draft'),
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_Created] DEFAULT (SYSUTCDATETIME()),
                [CreatedBy] bigint NULL,
                [ApprovedBy] bigint NULL,
                [ApprovedAt] datetime2(3) NULL,
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_Deleted] DEFAULT ((0))
            );
        END

        IF COL_LENGTH(N'pay.LoanPolicyVersion', N'EnablePayrollRecovery') IS NULL
            ALTER TABLE [pay].[LoanPolicyVersion] ADD [EnablePayrollRecovery] bit NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_EnablePayroll2] DEFAULT ((1));
        IF COL_LENGTH(N'pay.LoanPolicyVersion', N'AllowPartialDisbursement') IS NULL
            ALTER TABLE [pay].[LoanPolicyVersion] ADD [AllowPartialDisbursement] bit NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_PartialDisb2] DEFAULT ((0));
        IF COL_LENGTH(N'pay.LoanPolicyVersion', N'AllowEarlyRepayment') IS NULL
            ALTER TABLE [pay].[LoanPolicyVersion] ADD [AllowEarlyRepayment] bit NOT NULL CONSTRAINT [DF_pay_LoanPolicyVersion_Early2] DEFAULT ((1));
        IF COL_LENGTH(N'pay.LoanPolicyVersion', N'MaxActiveLoansPerEmployee') IS NULL
            ALTER TABLE [pay].[LoanPolicyVersion] ADD [MaxActiveLoansPerEmployee] int NULL;
        IF COL_LENGTH(N'pay.LoanPolicyVersion', N'CreatedBy') IS NULL
            ALTER TABLE [pay].[LoanPolicyVersion] ADD [CreatedBy] bigint NULL;
        IF COL_LENGTH(N'pay.LoanPolicyVersion', N'ApprovedBy') IS NULL
            ALTER TABLE [pay].[LoanPolicyVersion] ADD [ApprovedBy] bigint NULL;
        IF COL_LENGTH(N'pay.LoanPolicyVersion', N'ApprovedAt') IS NULL
            ALTER TABLE [pay].[LoanPolicyVersion] ADD [ApprovedAt] datetime2(3) NULL;

        IF OBJECT_ID(N'pay.CompanyLoanFeatureActivation', N'U') IS NULL
        BEGIN
            CREATE TABLE [pay].[CompanyLoanFeatureActivation] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_CompanyLoanFeatureActivation] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_CompanyLoanFeature_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [FeatureEnabled] bit NOT NULL CONSTRAINT [DF_pay_CompanyLoanFeature_Enabled] DEFAULT ((0)),
                [AuthorizedByUserId] bigint NULL,
                [AuthorizedAt] datetime2(3) NULL,
                [Notes] nvarchar(500) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_CompanyLoanFeature_Created] DEFAULT (SYSUTCDATETIME()),
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_CompanyLoanFeature_Deleted] DEFAULT ((0))
            );
            CREATE UNIQUE INDEX [UX_pay_CompanyLoanFeature_Company]
                ON [pay].[CompanyLoanFeatureActivation]([CompanyId]) WHERE [IsDeleted] = 0;
        END

        /* pay.Loan lifecycle columns used by apply → Approvals → disbursement. */
        IF OBJECT_ID(N'pay.Loan', N'U') IS NOT NULL
        BEGIN
            IF COL_LENGTH(N'pay.Loan', N'LoanPolicyId') IS NULL
                ALTER TABLE [pay].[Loan] ADD [LoanPolicyId] bigint NULL;
            IF COL_LENGTH(N'pay.Loan', N'RequestNumber') IS NULL
                ALTER TABLE [pay].[Loan] ADD [RequestNumber] nvarchar(50) NULL;
            IF COL_LENGTH(N'pay.Loan', N'Purpose') IS NULL
                ALTER TABLE [pay].[Loan] ADD [Purpose] nvarchar(255) NULL;
            IF COL_LENGTH(N'pay.Loan', N'Reason') IS NULL
                ALTER TABLE [pay].[Loan] ADD [Reason] nvarchar(1000) NULL;
            IF COL_LENGTH(N'pay.Loan', N'SupportingDocumentsJson') IS NULL
                ALTER TABLE [pay].[Loan] ADD [SupportingDocumentsJson] nvarchar(max) NULL;
            IF COL_LENGTH(N'pay.Loan', N'EmployeeDeclaration') IS NULL
                ALTER TABLE [pay].[Loan] ADD [EmployeeDeclaration] nvarchar(500) NULL;
            IF COL_LENGTH(N'pay.Loan', N'HRReviewComments') IS NULL
                ALTER TABLE [pay].[Loan] ADD [HRReviewComments] nvarchar(1000) NULL;
            IF COL_LENGTH(N'pay.Loan', N'HRReviewedBy') IS NULL
                ALTER TABLE [pay].[Loan] ADD [HRReviewedBy] bigint NULL;
            IF COL_LENGTH(N'pay.Loan', N'HRReviewedAt') IS NULL
                ALTER TABLE [pay].[Loan] ADD [HRReviewedAt] datetime2(3) NULL;
            IF COL_LENGTH(N'pay.Loan', N'HRApprovedAmount') IS NULL
                ALTER TABLE [pay].[Loan] ADD [HRApprovedAmount] decimal(18,2) NULL;
            IF COL_LENGTH(N'pay.Loan', N'HRApprovedTenureMonths') IS NULL
                ALTER TABLE [pay].[Loan] ADD [HRApprovedTenureMonths] int NULL;
            IF COL_LENGTH(N'pay.Loan', N'FinanceReviewComments') IS NULL
                ALTER TABLE [pay].[Loan] ADD [FinanceReviewComments] nvarchar(1000) NULL;
            IF COL_LENGTH(N'pay.Loan', N'FinanceReviewedBy') IS NULL
                ALTER TABLE [pay].[Loan] ADD [FinanceReviewedBy] bigint NULL;
            IF COL_LENGTH(N'pay.Loan', N'FinanceReviewedAt') IS NULL
                ALTER TABLE [pay].[Loan] ADD [FinanceReviewedAt] datetime2(3) NULL;
            IF COL_LENGTH(N'pay.Loan', N'FinanceApprovedAmount') IS NULL
                ALTER TABLE [pay].[Loan] ADD [FinanceApprovedAmount] decimal(18,2) NULL;
            IF COL_LENGTH(N'pay.Loan', N'DisbursementDate') IS NULL
                ALTER TABLE [pay].[Loan] ADD [DisbursementDate] date NULL;
            IF COL_LENGTH(N'pay.Loan', N'DisbursedAmount') IS NULL
                ALTER TABLE [pay].[Loan] ADD [DisbursedAmount] decimal(18,2) NULL;
            IF COL_LENGTH(N'pay.Loan', N'ReconciliationStatus') IS NULL
                ALTER TABLE [pay].[Loan] ADD [ReconciliationStatus] nvarchar(40) NULL;
            IF COL_LENGTH(N'pay.Loan', N'EarlySettlementStatus') IS NULL
                ALTER TABLE [pay].[Loan] ADD [EarlySettlementStatus] nvarchar(40) NULL;
        END

        IF OBJECT_ID(N'pay.LoanApprovalHistory', N'U') IS NULL
        BEGIN
            CREATE TABLE [pay].[LoanApprovalHistory] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_LoanApprovalHistory] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_LoanApprovalHistory_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [LoanId] bigint NOT NULL,
                [Action] nvarchar(40) NOT NULL,
                [ActorUserId] bigint NULL,
                [Notes] nvarchar(1000) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_LoanApprovalHistory_Created] DEFAULT (SYSUTCDATETIME())
            );
        END

        IF OBJECT_ID(N'pay.LoanDisbursement', N'U') IS NULL
        BEGIN
            CREATE TABLE [pay].[LoanDisbursement] (
                [Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_pay_LoanDisbursement] PRIMARY KEY,
                [PublicId] uniqueidentifier NOT NULL CONSTRAINT [DF_pay_LoanDisbursement_PublicId] DEFAULT (NEWSEQUENTIALID()),
                [CompanyId] bigint NOT NULL,
                [LoanId] bigint NOT NULL,
                [DisbursedAmount] decimal(18,2) NOT NULL,
                [DisbursedOn] date NOT NULL,
                [ConfirmedByUserId] bigint NULL,
                [Reference] nvarchar(100) NULL,
                [PaymentMethod] nvarchar(40) NULL,
                [PaymentReference] nvarchar(100) NULL,
                [DocumentUrl] nvarchar(500) NULL,
                [IdempotencyKey] nvarchar(120) NULL,
                [Notes] nvarchar(1000) NULL,
                [CreatedDate] datetime2(3) NOT NULL CONSTRAINT [DF_pay_LoanDisbursement_Created] DEFAULT (SYSUTCDATETIME()),
                [IsDeleted] bit NOT NULL CONSTRAINT [DF_pay_LoanDisbursement_Deleted] DEFAULT ((0))
            );
        END

        IF OBJECT_ID(N'pay.LoanPayrollAllocation', N'U') IS NOT NULL
        BEGIN
            IF COL_LENGTH(N'pay.LoanPayrollAllocation', N'PayrollSource') IS NULL
                ALTER TABLE [pay].[LoanPayrollAllocation] ADD [PayrollSource] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_LoanPayrollAllocation_Source] DEFAULT (N'V1');
            IF COL_LENGTH(N'pay.LoanPayrollAllocation', N'GpPayrollRunId') IS NULL
                ALTER TABLE [pay].[LoanPayrollAllocation] ADD [GpPayrollRunId] bigint NULL;
            IF COL_LENGTH(N'pay.LoanPayrollAllocation', N'GpPayrollRunLineId') IS NULL
                ALTER TABLE [pay].[LoanPayrollAllocation] ADD [GpPayrollRunLineId] bigint NULL;
        END

        IF OBJECT_ID(N'pay.LoanRepaymentTransaction', N'U') IS NOT NULL
        BEGIN
            IF COL_LENGTH(N'pay.LoanRepaymentTransaction', N'PayrollSource') IS NULL
                ALTER TABLE [pay].[LoanRepaymentTransaction] ADD [PayrollSource] nvarchar(30) NOT NULL CONSTRAINT [DF_pay_LoanRepaymentTxn_Source] DEFAULT (N'V1');
            IF COL_LENGTH(N'pay.LoanRepaymentTransaction', N'GpPayrollRunId') IS NULL
                ALTER TABLE [pay].[LoanRepaymentTransaction] ADD [GpPayrollRunId] bigint NULL;
            IF COL_LENGTH(N'pay.LoanRepaymentTransaction', N'GpPayrollRunLineId') IS NULL
                ALTER TABLE [pay].[LoanRepaymentTransaction] ADD [GpPayrollRunLineId] bigint NULL;
        END
        """;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<HrmsDbContext>();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromMinutes(2));
            await db.Database.ExecuteSqlRawAsync(Patch, timeout.Token);
            logger.LogInformation("Company loan schema patch applied (LoanPolicy, Loan lifecycle, ApprovalHistory).");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Company loan schema patch failed. Run Support/Database/Alter_20261124_CompanyLoanStage6.sql manually.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
