#nullable enable
using Hrms.Controllers.Base;
using Hrms.Models.Payroll.CompanyLoan;
using Hrms.Services.Implementation.Payroll.CompanyLoan;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Payroll;

/// <summary>
/// Enterprise Company Loans & Salary Advances lifecycle APIs.
/// Full lifecycle: Super Admin -> Employee -> HR Admin -> Finance -> Disbursement -> Payroll Recovery -> Ledger -> Reconciliation -> Reports.
/// Backward-compatible with existing workplace Loan routes.
/// </summary>
[Authorize]
[Route("api/v{version:apiVersion}/company-loans")]
[Route("api/company-loans")]
public sealed class CompanyLoanController(
    ICompanyLoanLifecycleService lifecycle,
    ILoanPayrollRecoveryService recovery) : ApiControllerBase
{
    // ==========================================
    // 0. CALCULATOR & CAPACITY UTILITIES
    // ==========================================

    [HttpPost("schedule/preview")]
    public IActionResult PreviewSchedule([FromBody] LoanSchedulePreviewRequest request)
    {
        if (request.Principal <= 0 || request.TenureMonths <= 0)
            return BadRequest(new { message = "Principal and tenure are required." });

        var firstDue = request.FirstDueDate == default
            ? DateOnly.FromDateTime(DateTime.UtcNow).AddMonths(1)
            : request.FirstDueDate;

        var lines = LoanScheduleCalculator.BuildByMethod(
            request.InterestMethod, request.Principal, request.TenureMonths, request.AnnualRatePercent, firstDue);
        var principalSum = lines.Sum(row => row.PrincipalDue);
        return OkData(new
        {
            componentCode = LoanScheduleCalculator.ComponentCode,
            note = "LOAN_EMI is a post-tax deduction. Approved-but-not-disbursed loans must not deduct. Preview does not mutate balances.",
            principalSum,
            lines
        });
    }

    [HttpPost("recovery/capacity")]
    public IActionResult RecoveryCapacity([FromBody] LoanRecoveryCapacityRequest request)
    {
        var recoverable = LoanScheduleCalculator.ComputeRecoverableAmount(
            request.ScheduledDue,
            request.OutstandingRecoverable,
            request.StatutoryCapacity,
            request.ConsentLimit,
            request.PolicyLimit,
            request.AvailableNetPay);
        return OkData(new
        {
            recoverable,
            idempotencyKeyExample = LoanScheduleCalculator.IdempotencyKey(
                request.LoanId, request.PayrollLineId, request.ScheduleId, "Recovery")
        });
    }

    // ==========================================
    // 1. SUPER ADMIN / POLICY MANAGEMENT
    // ==========================================

    [HttpGet("policies")]
    public async Task<IActionResult> ListPolicies(CancellationToken cancellationToken) =>
        OkData(await lifecycle.ListPoliciesAsync(cancellationToken));

    [HttpGet("policies/{id:guid}")]
    public async Task<IActionResult> GetPolicy(Guid id, CancellationToken cancellationToken) =>
        OkData(await lifecycle.GetPolicyAsync(id, cancellationToken));

    [HttpPost("policies")]
    public async Task<IActionResult> UpsertPolicy([FromBody] LoanPolicyWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await lifecycle.UpsertPolicyAsync(dto, cancellationToken));

    [HttpPost("policies/{id:guid}/duplicate")]
    public async Task<IActionResult> DuplicatePolicy(Guid id, [FromBody] PolicyDuplicateRequest request, CancellationToken cancellationToken) =>
        OkData(await lifecycle.DuplicatePolicyAsync(id, request, cancellationToken));

    [HttpPost("policies/{id:guid}/status")]
    public async Task<IActionResult> TogglePolicyStatus(Guid id, [FromBody] PolicyStatusToggleRequest request, CancellationToken cancellationToken) =>
        OkData(await lifecycle.TogglePolicyStatusAsync(id, request.IsActive, cancellationToken));

    [HttpPost("policies/versions/{versionId:guid}/submit")]
    public async Task<IActionResult> SubmitPolicyVersion(Guid versionId, CancellationToken cancellationToken) =>
        OkData(await lifecycle.SubmitPolicyVersionAsync(versionId, cancellationToken));

    [HttpPost("policies/versions/{versionId:guid}/approve")]
    public async Task<IActionResult> ApprovePolicyVersion(Guid versionId, CancellationToken cancellationToken) =>
        OkData(await lifecycle.ApprovePolicyVersionAsync(versionId, cancellationToken));

    [HttpPost("simulator")]
    public async Task<IActionResult> SimulatePolicy([FromBody] PolicySimulatorRequest request, CancellationToken cancellationToken) =>
        OkData(await lifecycle.SimulatePolicyAsync(request, cancellationToken));

    [HttpGet("policies/audit")]
    public async Task<IActionResult> GetPolicyAudit(CancellationToken cancellationToken) =>
        OkData(await lifecycle.GetPolicyAuditAsync(cancellationToken));

    [HttpGet("policies/summary-metrics")]
    public async Task<IActionResult> GetPolicySummaryMetrics(CancellationToken cancellationToken) =>
        OkData(await lifecycle.GetPolicySummaryMetricsAsync(cancellationToken));

    [HttpGet("activation")]
    public async Task<IActionResult> GetActivation(CancellationToken cancellationToken) =>
        OkData(await lifecycle.GetActivationAsync(cancellationToken));

    [HttpPost("activation")]
    public async Task<IActionResult> SetActivation([FromBody] CompanyLoanActivationWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await lifecycle.SetActivationAsync(dto.FeatureEnabled, dto.Notes, cancellationToken));

    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard(CancellationToken cancellationToken) =>
        OkData(await lifecycle.GetDashboardAsync(cancellationToken));

    // ==========================================
    // 2. EMPLOYEE SELF-SERVICE
    // ==========================================

    [HttpGet("employee/summary")]
    public async Task<IActionResult> GetEmployeeSummary(CancellationToken cancellationToken) =>
        OkData(await lifecycle.GetEmployeeSummaryAsync(cancellationToken));

    [HttpGet("employee/eligible-policies")]
    public async Task<IActionResult> GetEligiblePolicies(CancellationToken cancellationToken) =>
        OkData(await lifecycle.GetEligiblePoliciesAsync(cancellationToken));

    [HttpPost("employee/applications")]
    public async Task<IActionResult> SubmitApplication([FromBody] LoanApplicationCreateRequest request, CancellationToken cancellationToken) =>
        OkData(await lifecycle.SubmitApplicationAsync(request, isDraft: false, cancellationToken), "Loan application submitted successfully.");

    [HttpPost("employee/applications/draft")]
    public async Task<IActionResult> SaveApplicationDraft([FromBody] LoanApplicationCreateRequest request, CancellationToken cancellationToken) =>
        OkData(await lifecycle.SubmitApplicationAsync(request, isDraft: true, cancellationToken), "Loan application saved as draft.");

    [HttpGet("employee/applications")]
    public async Task<IActionResult> GetMyApplications(CancellationToken cancellationToken) =>
        OkData(await lifecycle.GetMyApplicationsAsync(cancellationToken));

    [HttpGet("employee/applications/{id:guid}")]
    public async Task<IActionResult> GetApplicationDetail(Guid id, CancellationToken cancellationToken) =>
        OkData(await lifecycle.GetApplicationDetailAsync(id, cancellationToken));

    [HttpGet("employee/active-loans")]
    public async Task<IActionResult> GetMyActiveLoans(CancellationToken cancellationToken) =>
        OkData(await lifecycle.GetMyActiveLoansAsync(cancellationToken));

    [HttpGet("{loanPublicId:guid}/statement")]
    public async Task<IActionResult> Statement(Guid loanPublicId, CancellationToken cancellationToken) =>
        OkData(await lifecycle.GetStatementAsync(loanPublicId, cancellationToken));

    [HttpPost("{loanPublicId:guid}/early-settlement")]
    public async Task<IActionResult> RequestEarlySettlement(Guid loanPublicId, [FromBody] EarlySettlementRequest? request, CancellationToken cancellationToken)
    {
        await lifecycle.RequestEarlySettlementAsync(loanPublicId, request?.Notes, cancellationToken);
        return OkData(true, "Early settlement request submitted.");
    }

    // ==========================================
    // 3. HR ADMIN REVIEW
    // ==========================================

    [HttpGet("hr/queue/summary")]
    public async Task<IActionResult> GetHrQueueSummary(CancellationToken cancellationToken) =>
        OkData(await lifecycle.GetHrQueueSummaryAsync(cancellationToken));

    [HttpGet("hr/queue")]
    public async Task<IActionResult> GetHrQueue(CancellationToken cancellationToken) =>
        OkData(await lifecycle.GetHrQueueAsync(cancellationToken));

    [HttpGet("hr/requests/{id:guid}/assessment")]
    public async Task<IActionResult> GetHrAssessment(Guid id, CancellationToken cancellationToken) =>
        OkData(await lifecycle.GetHrAssessmentAsync(id, cancellationToken));

    [HttpPost("hr/requests/{id:guid}/decision")]
    public async Task<IActionResult> DecideHrRequest(Guid id, [FromBody] HrDecisionRequest request, CancellationToken cancellationToken)
    {
        await lifecycle.DecideHrRequestAsync(id, request, cancellationToken);
        return OkData(true, $"Application {request.Action} successfully by HR.");
    }

    [HttpGet("hr/history")]
    public async Task<IActionResult> GetHrHistory(CancellationToken cancellationToken) =>
        OkData(await lifecycle.GetHrHistoryAsync(cancellationToken));

    // ==========================================
    // 4. FINANCE APPROVAL, DISBURSEMENT & LEDGER
    // ==========================================

    [HttpGet("finance/queue/summary")]
    public async Task<IActionResult> GetFinanceQueueSummary(CancellationToken cancellationToken) =>
        OkData(await lifecycle.GetFinanceQueueSummaryAsync(cancellationToken));

    [HttpGet("finance/queue")]
    public async Task<IActionResult> GetFinanceQueue(CancellationToken cancellationToken) =>
        OkData(await lifecycle.GetFinanceQueueAsync(cancellationToken));

    [HttpPost("finance/requests/{id:guid}/decision")]
    public async Task<IActionResult> DecideFinanceRequest(Guid id, [FromBody] FinanceDecisionRequest request, CancellationToken cancellationToken)
    {
        await lifecycle.DecideFinanceRequestAsync(id, request, cancellationToken);
        return OkData(true, $"Application {request.Action} successfully by Finance.");
    }

    [HttpGet("disbursements/queue")]
    public async Task<IActionResult> DisbursementQueue(CancellationToken cancellationToken) =>
        OkData(await lifecycle.ListDisbursementQueueAsync(cancellationToken));

    [HttpPost("disbursements")]
    public async Task<IActionResult> Disburse([FromBody] LoanDisbursementRequest request, CancellationToken cancellationToken) =>
        OkData(await lifecycle.DisburseAsync(request, cancellationToken));

    [HttpPost("disbursements/record")]
    public async Task<IActionResult> RecordFinanceDisbursement([FromBody] FinanceDisbursementRecordRequest request, CancellationToken cancellationToken) =>
        OkData(await lifecycle.RecordFinanceDisbursementAsync(request, cancellationToken));

    [HttpGet("ledger")]
    public async Task<IActionResult> GetFinanceLedger(CancellationToken cancellationToken) =>
        OkData(await lifecycle.GetFinanceLedgerAsync(cancellationToken));

    [HttpGet("reconciliation")]
    public async Task<IActionResult> GetReconciliation(CancellationToken cancellationToken) =>
        OkData(await lifecycle.GetReconciliationAsync(cancellationToken));

    [HttpPost("reconciliation/run")]
    public async Task<IActionResult> RunReconciliation(CancellationToken cancellationToken)
    {
        await lifecycle.RunReconciliationAsync(cancellationToken);
        return OkData(true, "Reconciliation process completed successfully.");
    }

    [HttpGet("reports/{reportType}")]
    public async Task<IActionResult> GetReportData(string reportType, CancellationToken cancellationToken) =>
        OkData(await lifecycle.GetReportDataAsync(reportType, cancellationToken));

    // ==========================================
    // 5. PAYROLL INTEGRATION & CLOSURE
    // ==========================================

    [HttpGet("payroll/recovery-preview")]
    public async Task<IActionResult> GetRecoveryPreview([FromQuery] long? payrollRunId, CancellationToken cancellationToken) =>
        OkData(await lifecycle.GetRecoveryPreviewAsync(payrollRunId, cancellationToken));

    [HttpGet("payroll/periods")]
    public async Task<IActionResult> GetRecoveryPeriods(CancellationToken cancellationToken) =>
        OkData(await lifecycle.GetRecoveryPeriodsAsync(cancellationToken));

    [HttpGet("payroll/recovery-summary")]
    public async Task<IActionResult> GetRecoverySummary([FromQuery] string? period, CancellationToken cancellationToken) =>
        OkData(await lifecycle.GetRecoveryWorkbenchSummaryAsync(period, cancellationToken));

    [HttpGet("payroll/recovery-items")]
    public async Task<IActionResult> GetRecoveryItems(
        [FromQuery] string? period,
        [FromQuery] string? tab,
        [FromQuery] string? loanType,
        [FromQuery] string? status,
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        var (items, totalCount) = await lifecycle.GetRecoveryWorkbenchItemsAsync(
            period, tab, loanType, status, search, cancellationToken);
        return OkData(new { items, totalCount });
    }

    [HttpPost("payroll/recovery/recalculate")]
    public async Task<IActionResult> RecalculateRecovery(
        [FromBody] ProcessLoanRecoveryRequest? body,
        CancellationToken cancellationToken)
    {
        var summary = await lifecycle.RecalculateRecoveryAsync(body?.Period, cancellationToken);
        return OkData(new { success = true, summary });
    }

    [HttpPost("payroll/recovery/process")]
    public async Task<IActionResult> ProcessRecovery(
        [FromBody] ProcessLoanRecoveryRequest? body,
        CancellationToken cancellationToken)
    {
        var result = await lifecycle.ProcessRecoveryAsync(body?.Period, cancellationToken);
        return OkData(result, result.Message);
    }

    [HttpGet("payroll/deduction-register")]
    public async Task<IActionResult> GetLoanDeductionRegister(CancellationToken cancellationToken) =>
        OkData(await lifecycle.GetLoanDeductionRegisterAsync(cancellationToken));

    [HttpPost("repayments/manual")]
    public async Task<IActionResult> ManualRepayment([FromBody] ManualRepaymentRequest request, CancellationToken cancellationToken) =>
        OkData(await lifecycle.RecordManualRepaymentAsync(request, cancellationToken));

    [HttpPost("{loanPublicId:guid}/close")]
    public async Task<IActionResult> Close(Guid loanPublicId, [FromBody] LoanCloseRequest? body, CancellationToken cancellationToken)
    {
        await lifecycle.CloseLoanAsync(loanPublicId, body?.Notes, cancellationToken);
        return OkData(true, "Loan closed successfully.");
    }

    [HttpPost("recovery/commit-run/{payrollRunId:long}")]
    public async Task<IActionResult> CommitRun(long payrollRunId, CancellationToken cancellationToken)
    {
        // Explicit admin/testing endpoint; LockRunAsync also calls commit when enabled.
        long companyId = 1L;
        try
        {
            companyId = HttpContext.RequestServices.GetRequiredService<Hrms.Services.Implementation.Payroll.CompanyLoan.ICurrentUserCompanyScope>().CompanyId;
        }
        catch
        {
        }
        await recovery.CommitRunRecoveriesAsync(companyId, payrollRunId, cancellationToken);
        return OkData(true, "Payroll run recovery committed successfully.");
    }
}

public sealed class LoanSchedulePreviewRequest
{
    public decimal Principal { get; set; }
    public int TenureMonths { get; set; }
    public DateOnly FirstDueDate { get; set; }
    public string? InterestMethod { get; set; }
    public decimal AnnualRatePercent { get; set; }
}

public sealed class LoanRecoveryCapacityRequest
{
    public long LoanId { get; set; }
    public long PayrollLineId { get; set; }
    public long? ScheduleId { get; set; }
    public decimal ScheduledDue { get; set; }
    public decimal OutstandingRecoverable { get; set; }
    public decimal? StatutoryCapacity { get; set; }
    public decimal? ConsentLimit { get; set; }
    public decimal? PolicyLimit { get; set; }
    public decimal AvailableNetPay { get; set; }
}

public sealed class CompanyLoanActivationWriteDto
{
    public bool FeatureEnabled { get; set; }
    public string? Notes { get; set; }
}

public sealed class LoanCloseRequest
{
    public string? Notes { get; set; }
}
