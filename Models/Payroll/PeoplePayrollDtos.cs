using Hrms.Models.Common;

namespace Hrms.Models.Payroll;

public sealed record PayrollLookupItemDto(Guid Id, string Name, string? Extra = null);

public sealed record PeoplePayrollAccessDto(
    bool CanCreate,
    bool CanProcess,
    bool CanApprove,
    bool CanExport,
    bool CanViewAmounts);

public sealed record PayrollLookupsDto(
    IReadOnlyList<PayrollLookupItemDto> Employees,
    IReadOnlyList<PayrollLookupItemDto> Departments,
    IReadOnlyList<string> Statuses,
    IReadOnlyList<string> Currencies,
    IReadOnlyList<string> PayslipStatuses,
    string? MyDepartmentName = null,
    string? CompanyCurrency = null,
    IReadOnlyList<PayrollLookupItemDto>? EmployeeCategories = null);

public sealed record PayrollDashboardDto(
    int TotalEmployees,
    int EmployeesWithSalaryConfigured,
    int EmployeesWithoutSalaryConfigured,
    string CurrentMonthPayrollStatus,
    decimal? TotalGrossPay,
    decimal? TotalNetPay,
    int PendingPayrollApprovals,
    bool CanViewSensitiveAmounts,
    IReadOnlyList<PayrollActivityDto> RecentActivities);

public sealed record PayrollActivityDto(long Id, string ActionType, string ActionStatus, string? Reason, DateTime CreatedAt);

public sealed record PayrollRunKpiDto(
    int TotalRuns,
    int DraftRuns,
    int ProcessingRuns,
    int ProcessedRuns,
    int CancelledRuns,
    decimal TotalNetThisMonth,
    int DueWithinWeek);

public sealed class PayrollRunFilterRequest : PagedRequest
{
    public string? Status { get; set; }
    public Guid? DepartmentId { get; set; }
    public DateOnly? PeriodStartFrom { get; set; }
    public DateOnly? PeriodStartTo { get; set; }
    public DateOnly? PayDateFrom { get; set; }
    public DateOnly? PayDateTo { get; set; }
}

public sealed class SavePayrollRunDto
{
    public string? RunCode { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public DateOnly PayDate { get; set; }
    public string CurrencyCode { get; set; } = "INR";
    public string PayGroup { get; set; } = "Monthly";
    public string EmployeeScope { get; set; } = "All";
    public Guid? DepartmentId { get; set; }
    /// <summary>Optional EMPLOYEE_CATEGORY codes (e.g. JUNIOR). Backend filter is authoritative.</summary>
    public List<string> CategoryCodes { get; set; } = [];
}

public sealed record PayrollRunDeskRowDto(
    Guid Id,
    string RunCode,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    string Status,
    string PayGroup,
    string EmployeeScope,
    string? DepartmentName,
    int EmployeeCount,
    decimal TotalGross,
    decimal TotalDeductions,
    decimal TotalNet,
    string? CreatedByName,
    DateTime CreatedDate,
    bool NeedsAttention,
    DateTime? AttendanceFetchedAt = null,
    DateTime? AttendanceApprovedAt = null,
    string? CategoryCodes = null);

public sealed record PayrollRunBoardLineDto(
    Guid? LineId,
    Guid EmployeeId,
    string EmployeeCode,
    string EmployeeName,
    string? DepartmentName,
    decimal? GrossAmount,
    decimal? TotalDeductions,
    decimal? NetAmount,
    string ProcessStatus,
    string VerificationStatus,
    string? Remarks,
    decimal? WorkingDays = null,
    decimal? DaysWorked = null,
    decimal? PaidLeaveDays = null,
    decimal? OtherApprovedPaidDays = null,
    decimal? PayableDays = null,
    decimal? LopDays = null,
    decimal? LopDeductionAmount = null,
    string? AttendanceReviewStatus = null,
    string? AttendanceReviewRemarks = null,
    decimal? UnpaidDays = null,
    decimal? WeeklyOffDays = null,
    decimal? HolidayDays = null,
    string? CalculationTrace = null,
    decimal? TdsAmount = null);

public sealed record PayrollRunBoardDto(
    PayrollRunDeskRowDto Run,
    int ProcessedCount,
    int FailedCount,
    int NotProcessedCount,
    int VerifiedCount,
    int QueryCount,
    int PendingVerificationCount,
    IReadOnlyList<PayrollRunBoardLineDto> Lines,
    int AttendanceApprovedCount = 0,
    int AttendancePendingCount = 0,
    int AttendanceExceptionCount = 0);

public sealed class SavePayrollLineVerificationDto
{
    public string Status { get; set; } = "Verified";
    public string? Remarks { get; set; }
}

public sealed class SavePayrollAttendanceReviewDto
{
    public string Status { get; set; } = "Approved";
    public string? Remarks { get; set; }
}

public sealed record PayrollAttendanceDayDto(
    DateOnly Date,
    string Kind,
    decimal Unit,
    string Source,
    string? Note);

public sealed record PayrollAttendanceDrilldownDto(
    Guid LineId,
    Guid EmployeeId,
    string EmployeeCode,
    string EmployeeName,
    decimal? WorkingDays,
    decimal? DaysWorked,
    decimal? PaidLeaveDays,
    decimal? OtherApprovedPaidDays,
    decimal? PayableDays,
    decimal? LopDays,
    decimal? LopDeductionAmount,
    string? AttendanceReviewStatus,
    IReadOnlyList<PayrollAttendanceDayDto> Days);

public sealed class SavePayrollDeskDetailDto
{
    public Guid? LineId { get; set; }
    public Guid EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = "";
    public string EmployeeName { get; set; } = "";
    public Guid? DepartmentId { get; set; }
    public decimal? GrossAmount { get; set; }
    public decimal? TotalDeductions { get; set; }
    public decimal? NetAmount { get; set; }
    public string? Status { get; set; }
    public string? Remarks { get; set; }
}

public sealed record PayrollRunDto(
    Guid Id,
    string RunCode,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    DateOnly PayDate,
    string CurrencyCode,
    string Status,
    decimal TotalGross,
    decimal TotalDeductions,
    decimal TotalNet,
    int LineCount,
    DateTime CreatedDate,
    DateTime? ProcessedDate,
    DateTime? ApprovedDate,
    DateTime? ReleasedDate);

public sealed record PayrollLineDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeCode,
    string EmployeeName,
    string? DepartmentName,
    decimal GrossAmount,
    decimal TotalDeductions,
    decimal NetAmount,
    decimal? PayableDays,
    string Status);

public sealed record PayrollRunDetailDto(PayrollRunDto Run, IReadOnlyList<PayrollLineDto> Lines);

public sealed class PayslipAdminFilterRequest : PagedRequest
{
    public Guid? EmployeeId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid? PayrollRunId { get; set; }
    public int? Month { get; set; }
    public int? Year { get; set; }
    public string? Status { get; set; }
}

public sealed record PayslipAdminDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeCode,
    string? DepartmentName,
    string PayrollRunCode,
    int Month,
    int Year,
    string CurrencyCode,
    decimal GrossEarnings,
    decimal TotalDeductions,
    decimal NetPay,
    string Status,
    DateTime? PublishedDate,
    DateTime CreatedDate,
    DateTime? DownloadedDate);

public sealed record PayrollFileDto(byte[] Content, string FileName, string ContentType);

public sealed class PayrollAuditFilterRequest : PagedRequest
{
    public string? ActionType { get; set; }
    public string? ActionStatus { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public string? RunCode { get; set; }
}

public sealed record PayrollAuditRowDto(
    long Id,
    DateTime CreatedAt,
    string? UserName,
    string ActionType,
    string ActionStatus,
    string? Reason,
    string? IpAddress,
    string? RoleName);

public sealed record PayrollReportSliceDto(string Name, decimal Amount);

public sealed record PayrollReportPersonDto(
    string EmployeeCode,
    string EmployeeName,
    string? DepartmentName,
    decimal Gross,
    decimal Deductions,
    decimal Net,
    string? BankName,
    string? AccountLast4,
    string? IfscCode);

public sealed record PayrollReportDepartmentDto(
    string DepartmentName,
    int Employees,
    decimal Gross,
    decimal Deductions,
    decimal Net);

public sealed record PayrollReportPackDto(
    int EmployeeCount,
    decimal TotalGross,
    decimal TotalDeductions,
    decimal TotalNet,
    IReadOnlyList<PayrollReportSliceDto> Components,
    IReadOnlyList<PayrollMonthSummaryDto> Trend,
    IReadOnlyList<PayrollReportPersonDto> Employees,
    IReadOnlyList<PayrollReportDepartmentDto> Departments,
    IReadOnlyList<PayrollReportSliceDto> Statutory);

public sealed record PayrollMonthSummaryDto(
    int Year,
    int Month,
    string PeriodLabel,
    int RunCount,
    decimal TotalGross,
    decimal TotalDeductions,
    decimal TotalNet,
    string Status);

public sealed class PayrollDumpFilter
{
    public Guid? PayrollRunId { get; set; }
    public int? Year { get; set; }
    public int? Month { get; set; }
    public string? Status { get; set; }
    public string? SearchTerm { get; set; }
}

public sealed record PayrollOversightLookupsDto(
    IReadOnlyList<PayrollLookupItemDto> Runs,
    IReadOnlyList<string> RunStatuses,
    IReadOnlyList<string> AuditActions,
    IReadOnlyList<string> AuditStatuses);
