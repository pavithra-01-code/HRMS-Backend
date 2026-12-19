#nullable enable
namespace Hrms.Models.Payroll.CompanyLoan;

public sealed record LoanPolicyDto(
    Guid PublicId,
    string PolicyCode,
    string Name,
    string? Description,
    string LoanType,
    string? CountryCode,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    bool IsActive,
    LoanPolicyVersionDto? CurrentVersion);

public sealed record LoanPolicyVersionDto(
    Guid PublicId,
    int VersionNo,
    decimal MinAmount,
    decimal? MaxAmount,
    string InterestMethod,
    decimal InterestRateAnnual,
    int MinTenureMonths,
    int MaxTenureMonths,
    string RepaymentFrequency,
    int GracePeriodDays,
    int PayrollPriority,
    decimal? NetPayFloorAmount,
    decimal? NetPayFloorPercent,
    bool AllowPartialRecovery,
    bool EnablePayrollRecovery,
    bool AllowPartialDisbursement,
    bool AllowEarlyRepayment,
    int? MaxActiveLoansPerEmployee,
    string? ConfigJson,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    string ApprovalStatus);

public sealed record LoanPolicyWriteDto(
    string PolicyCode,
    string Name,
    string? Description,
    string LoanType,
    string? CountryCode,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    bool IsActive,
    decimal MinAmount,
    decimal? MaxAmount,
    string InterestMethod,
    decimal InterestRateAnnual,
    int MinTenureMonths,
    int MaxTenureMonths,
    string RepaymentFrequency,
    int GracePeriodDays,
    int PayrollPriority,
    decimal? NetPayFloorAmount,
    decimal? NetPayFloorPercent,
    bool AllowPartialRecovery,
    bool EnablePayrollRecovery,
    bool AllowPartialDisbursement,
    bool AllowEarlyRepayment,
    int? MaxActiveLoansPerEmployee,
    string? ConfigJson,
    DateOnly VersionEffectiveFrom,
    DateOnly? VersionEffectiveTo);

public sealed record LoanDisbursementRequest(
    Guid LoanPublicId,
    decimal Amount,
    DateOnly DisbursedOn,
    string? PaymentMethod,
    string? PaymentReference,
    string? Reference,
    string? DocumentUrl,
    string? Notes,
    string IdempotencyKey,
    string? InterestMethod,
    decimal? InterestRateAnnual,
    int? TenureMonths,
    DateOnly? FirstDeductionDate,
    Guid? PolicyVersionPublicId);

public sealed record LoanDisbursementDto(
    Guid PublicId,
    Guid LoanPublicId,
    string EmployeeName,
    string LoanType,
    string LoanStatus,
    decimal RequestedPrincipal,
    decimal DisbursedAmount,
    DateOnly DisbursedOn,
    string? PaymentMethod,
    string? PaymentReference,
    string? Reference,
    decimal MonthlyInstallment,
    decimal OutstandingBalance);

public sealed record LoanScheduleRowDto(
    int InstallmentNumber,
    DateOnly DueDate,
    decimal PrincipalDue,
    decimal InterestDue,
    decimal TotalDue,
    decimal ClosingPrincipal,
    decimal PrincipalRecovered,
    decimal InterestRecovered,
    decimal DeferredAmount,
    string Status,
    string? RecoveryReason);

public sealed record LoanStatementDto(
    Guid LoanPublicId,
    string LoanType,
    string Status,
    decimal PrincipalAmount,
    decimal DisbursedAmount,
    decimal OutstandingBalance,
    decimal PrincipalRepaid,
    decimal InterestRepaid,
    IReadOnlyList<LoanScheduleRowDto> Schedule,
    IReadOnlyList<LoanLedgerEntryDto> Ledger,
    IReadOnlyList<LoanTxnDto> Transactions,
    LoanReconciliationDto Reconciliation);

public sealed record LoanLedgerEntryDto(
    Guid PublicId,
    string EntryType,
    decimal PrincipalDelta,
    decimal InterestDelta,
    decimal RunningPrincipal,
    DateTime CreatedDate);

public sealed record LoanTxnDto(
    Guid PublicId,
    string TransactionType,
    decimal PrincipalAmount,
    decimal InterestAmount,
    DateOnly? TransactionDate,
    string IdempotencyKey,
    long? PayrollRunId,
    string? Remarks);

public sealed record LoanReconciliationDto(
    decimal DisbursedPrincipal,
    decimal PrincipalRepaid,
    decimal InterestRepaid,
    decimal ReversalsPrincipal,
    decimal OutstandingProjection,
    decimal ScheduleRemaining,
    bool IsBalanced,
    string? MismatchFlag);

public sealed record LoanRecoveryPreviewLine(
    Guid LoanPublicId,
    long LoanId,
    long ScheduleId,
    int InstallmentNumber,
    decimal ScheduledDue,
    decimal Recovered,
    decimal Deferred,
    string ReasonCode,
    int Priority);

public sealed record CompanyLoanActivationDto(bool FeatureEnabled, DateTime? AuthorizedAt, string? Notes);

public sealed record ManualRepaymentRequest(
    Guid LoanPublicId,
    decimal PrincipalAmount,
    decimal InterestAmount,
    DateOnly PaymentDate,
    string IdempotencyKey,
    string? PaymentReference,
    string? Remarks,
    bool ApplyToNextDueInstallment = true);

public sealed record LoanDashboardDto(
    int PendingApplications,
    int ApprovedAwaitingDisbursement,
    int ActiveLoans,
    int OverdueInstallments,
    decimal TotalOutstanding,
    decimal RecoveredThisMonth);

// Super Admin Policy Simulator & Audit DTOs
public sealed record PolicySimulatorRequest(
    Guid? PolicyPublicId,
    decimal Amount,
    int TenureMonths,
    string InterestMethod,
    decimal AnnualRatePercent,
    DateOnly? StartDate,
    decimal? Principal = null)
{
    public decimal EffectiveAmount => Amount > 0 ? Amount : (Principal ?? 0m);
}

public sealed record PolicySimulatorResult(
    decimal MonthlyEmi,
    decimal TotalPrincipal,
    decimal TotalInterest,
    decimal TotalRepayment,
    decimal EffectiveRatePercent,
    IReadOnlyList<LoanScheduleRowDto> Schedule,
    string PayrollImpactNote);

public sealed record PolicyAuditDto(
    Guid PublicId,
    string PolicyCode,
    string PolicyName,
    int VersionNo,
    string ChangeType,
    string ChangeSummary,
    string ChangedBy,
    DateTime ChangedDate,
    string ApprovalStatus);

public sealed record PolicySummaryMetricsDto(
    int TotalPolicies,
    int ActivePolicies,
    int TotalLoanRequests,
    int ActiveLoans,
    decimal TotalOutstandingBalance);

public sealed record PolicyDuplicateRequest(
    string NewPolicyCode,
    string NewName);

public sealed record PolicyStatusToggleRequest(
    bool IsActive);

public sealed record EarlySettlementRequest(
    string? Notes);

// Employee Module DTOs
public sealed record EmployeeLoanSummaryDto(
    int EligiblePoliciesCount,
    int MyApplicationsCount,
    int ActiveLoansCount,
    decimal TotalOutstandingBalance);

public sealed record EligiblePolicyDto(
    Guid PublicId,
    string PolicyCode,
    string Name,
    string LoanType,
    decimal MinAmount,
    decimal? MaxAmount,
    int MinTenureMonths,
    int MaxTenureMonths,
    string InterestMethod,
    decimal InterestRateAnnual,
    bool IsEligible,
    string? EligibilityReason,
    string? Description = null);

public sealed record LoanApplicationCreateRequest(
    Guid PolicyPublicId,
    decimal RequestedAmount,
    int RequestedTenureMonths,
    string Purpose,
    string? Reason,
    string? SupportingDocumentsJson,
    string? EmployeeDeclaration,
    bool Consent);

public sealed record LoanApplicationRowDto(
    Guid PublicId,
    string RequestNumber,
    string PolicyCode,
    string PolicyName,
    string LoanType,
    decimal RequestedAmount,
    int TenureMonths,
    decimal MonthlyInstallment,
    DateOnly AppliedDate,
    string Status,
    string? HRReviewComments,
    string? FinanceReviewComments);

public sealed record LoanApprovalHistoryItemDto(
    string Action,
    string ActorName,
    string? Notes,
    DateTime CreatedDate);

public sealed record LoanApplicationDetailDto(
    Guid PublicId,
    string RequestNumber,
    string PolicyCode,
    string PolicyName,
    string LoanType,
    decimal RequestedAmount,
    int TenureMonths,
    decimal MonthlyInstallment,
    DateOnly AppliedDate,
    string Status,
    string Purpose,
    string? Reason,
    string? SupportingDocumentsJson,
    string? EmployeeDeclaration,
    string? HRReviewComments,
    string? FinanceReviewComments,
    decimal? HRApprovedAmount,
    int? HRApprovedTenureMonths,
    decimal? FinanceApprovedAmount,
    IReadOnlyList<LoanApprovalHistoryItemDto> Timeline);

public sealed record MyActiveLoanRowDto(
    Guid PublicId,
    string LoanId,
    string PolicyCode,
    string PolicyName,
    string LoanType,
    decimal DisbursedAmount,
    DateOnly? DisbursementDate,
    int TenureMonths,
    decimal MonthlyInstallment,
    decimal RepaidAmount,
    decimal OutstandingBalance,
    DateOnly? NextDueDate,
    string Status);

// HR Admin Module DTOs
public sealed record HrLoanQueueSummaryDto(
    int TotalRequests,
    int PendingHrReview,
    int ApprovedByHr,
    int RejectedByHr);

public sealed record HrLoanQueueItemDto(
    Guid PublicId,
    string RequestNumber,
    string EmployeeName,
    string EmployeeCode,
    string DepartmentName,
    string DesignationName,
    string PolicyName,
    string LoanType,
    decimal RequestedAmount,
    int TenureMonths,
    decimal MonthlyInstallment,
    DateOnly AppliedDate,
    string Status);

public sealed record EligibilityCheckResultDto(
    string RuleName,
    bool Passed,
    string Requirement,
    string ActualValue,
    string? Warning);

public sealed record HrLoanAssessmentDto(
    Guid PublicId,
    string RequestNumber,
    string EmployeeName,
    string EmployeeCode,
    string DepartmentName,
    string DesignationName,
    DateOnly? JoiningDate,
    string EmploymentType,
    decimal CurrentMonthlySalary,
    int ActiveLoansCount,
    decimal ActiveLoansBalance,
    string PolicyName,
    string LoanType,
    decimal RequestedAmount,
    int RequestedTenureMonths,
    decimal InterestRateAnnual,
    decimal EstimatedEmi,
    string Purpose,
    string? Reason,
    string? SupportingDocumentsJson,
    string? EmployeeDeclaration,
    DateOnly AppliedDate,
    string Status,
    IReadOnlyList<EligibilityCheckResultDto> EligibilityChecks);

public sealed record HrDecisionRequest(
    string Action,
    decimal? ApprovedAmount,
    int? ApprovedTenureMonths,
    string? Comments);

public sealed record HrDecisionHistoryItemDto(
    Guid PublicId,
    string RequestNumber,
    string EmployeeName,
    string PolicyName,
    decimal RequestedAmount,
    int TenureMonths,
    string HRDecision,
    DateTime DecisionDate,
    string? HRComments,
    string NextStage);

// Finance Module DTOs
public sealed record FinanceQueueSummaryDto(
    int PendingFinanceApproval,
    int FinanceApproved,
    int Rejected,
    int AwaitingDisbursement,
    decimal TotalApprovedAmount);

public sealed record FinanceQueueItemDto(
    Guid PublicId,
    string RequestNumber,
    string EmployeeName,
    string DepartmentName,
    string PolicyName,
    decimal HrApprovedAmount,
    int TenureMonths,
    decimal EstimatedEmi,
    DateTime? HrApprovalDate,
    string Status);

public sealed record FinanceDecisionRequest(
    string Action,
    decimal? ApprovedAmount,
    string? Comments);

public sealed record FinanceDisbursementRecordRequest(
    Guid LoanPublicId,
    decimal ActualDisbursedAmount,
    DateOnly DisbursedOn,
    string PaymentMethod,
    string? BankReference,
    string? PaymentReference,
    string? Notes,
    string? SupportingDocumentsJson,
    string IdempotencyKey);

public sealed record FinanceLoanLedgerItemDto(
    Guid PublicId,
    string TransactionId,
    Guid LoanPublicId,
    string RequestNumber,
    string EmployeeName,
    DateTime TransactionDate,
    string TransactionType,
    decimal Amount,
    decimal Principal,
    decimal Interest,
    string? Reference,
    string Source,
    string Status);

public sealed record LoanReconciliationItemDto(
    Guid PublicId,
    string LoanId,
    string RequestNumber,
    string EmployeeName,
    decimal ExpectedRecovery,
    decimal ActualRecovery,
    decimal DeferredAmount,
    decimal OutstandingBalance,
    decimal LedgerBalance,
    string? PayrollReference,
    string ReconciliationStatus);

public sealed record LoanReportDataRowDto(
    string ReportType,
    Dictionary<string, object?> Fields);

// Payroll Recovery Preview DTOs
public sealed record PayrollRecoveryEmployeeLoanDetailDto(
    Guid LoanPublicId,
    string LoanType,
    decimal OutstandingBalance,
    decimal ScheduledEmi,
    decimal PermittedRecovery,
    decimal ActualRecovery,
    decimal DeferredRecovery,
    DateOnly? NextDueDate);

public sealed record PayrollRecoveryEmployeeLineDto(
    long EmployeeId,
    string EmployeeName,
    string EmployeeCode,
    string DepartmentName,
    int ActiveLoansCount,
    decimal ScheduledEmi,
    decimal PermittedRecovery,
    decimal ActualRecovery,
    decimal DeferredRecovery,
    decimal ProjectedNetPayAfterRecovery,
    string Status,
    IReadOnlyList<PayrollRecoveryEmployeeLoanDetailDto> LoanDetails);

public sealed record PayrollRecoveryPreviewSummaryDto(
    int EmployeesWithLoans,
    decimal TotalScheduledRecovery,
    decimal TotalPermittedRecovery,
    decimal TotalActualRecovery,
    decimal TotalDeferredRecovery,
    IReadOnlyList<PayrollRecoveryEmployeeLineDto> Lines);

public sealed record PayrollPeriodOptionDto(
    string Id,
    string Name,
    bool IsCurrent,
    string StartDate,
    string EndDate,
    string Status);

public sealed record PayrollRecoveryWorkbenchSummaryDto(
    string PayrollPeriod,
    int EmployeesWithRecovery,
    decimal TotalRecovery,
    decimal TotalOutstanding,
    int PreviewCount,
    int ExceptionsCount,
    int DeferredCount,
    int CompletedCount);

public sealed record PayrollRecoveryWorkbenchItemDto(
    string Id,
    long EmployeeId,
    string EmployeeName,
    string EmployeeCode,
    string DepartmentName,
    string DesignationName,
    string LoanId,
    Guid LoanPublicId,
    string PolicyName,
    string LoanType,
    decimal DisbursedAmount,
    int TenureMonths,
    decimal InterestRateAnnual,
    string InterestMethod,
    decimal MonthlyEmi,
    decimal OutstandingBalance,
    string RecoveryStatus,
    string NextRecoveryPeriod,
    decimal PrincipalComponent,
    decimal InterestComponent,
    decimal GrossSalary,
    decimal StatutoryDeductions,
    decimal Tds,
    decimal ExistingDeductions,
    decimal NetPayBeforeRecovery,
    decimal PermittedRecovery,
    decimal ActualRecovery,
    decimal DeferredRecovery,
    decimal ProjectedNetPayAfterRecovery,
    string? ExceptionReason,
    object ValidationChecks,
    IReadOnlyList<object> Schedule,
    IReadOnlyList<object> AuditTrail);

public sealed record ProcessLoanRecoveryRequest(string? Period);

public sealed record ProcessLoanRecoveryResultDto(
    bool Success,
    string Message,
    int EmployeesMapped,
    int ProfilesUpdated,
    int SkippedNoProfile,
    decimal TotalEmiMapped,
    string PayrollPeriod);

public sealed record LoanDeductionRegisterItemDto(
    string PayrollPeriod,
    string EmployeeCode,
    string EmployeeName,
    string PolicyName,
    string LoanId,
    decimal ScheduledEmi,
    decimal ActualRecovery,
    decimal DeferredRecovery,
    decimal OutstandingBalance,
    long PayrollRunId,
    string Status);

