#nullable enable
namespace Hrms.Models.Payroll.GlobalPayrollHub;

/// <summary>Approved attendance snapshot inputs. Engine never recalculates attendance.</summary>
public sealed class GlobalPayrollAttendanceSnapshotDto
{
    public decimal? WorkingDays { get; set; }
    public decimal? PresentDays { get; set; }
    public decimal? PaidLeave { get; set; }
    public decimal? UnpaidLeave { get; set; }
    public decimal? PayableDays { get; set; }
    public decimal? LopDays { get; set; }
    public decimal? OvertimeHours { get; set; }
    public decimal? HolidayHours { get; set; }

    /// <summary>Optional extra variables already mapped to payroll names.</summary>
    public Dictionary<string, decimal>? ExtraVariables { get; set; }
}

public sealed class GlobalPayrollCalculationEmployeeRequestDto
{
    public Guid? EmployeePublicId { get; set; }
    public Guid? EmployeePayrollProfileId { get; set; }
    public GlobalPayrollAttendanceSnapshotDto? Attendance { get; set; }

    /// <summary>
    /// Optional in-memory components for preview/testing. When provided, salary-structure
    /// lines from persistence are skipped for this employee.
    /// </summary>
    public List<GlobalPayrollInlineComponentDto>? InlineComponents { get; set; }
}

public sealed class GlobalPayrollInlineComponentDto
{
    public string Code { get; set; } = "";
    public string? Name { get; set; }
    public string Category { get; set; } = "Earnings";
    public string Phase { get; set; } = "Earnings";
    public string CalculationType { get; set; } = "Fixed";
    public decimal? FixedAmount { get; set; }
    public decimal? PercentOfBase { get; set; }
    public string? FormulaAstJson { get; set; }
    public int Precision { get; set; } = 2;
    public string Rounding { get; set; } = "HalfUp";
    public string? Taxability { get; set; }
    public string? EligibilityJson { get; set; }
    public int SortOrder { get; set; }
    public List<string>? DependsOn { get; set; }
}

public sealed class GlobalPayrollCalculationRequestDto
{
    public Guid LegalEntityId { get; set; }
    public Guid? OrganizationId { get; set; }
    public Guid? ConfigurationProfileId { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public string? CountryCode { get; set; }
    public GlobalPayrollAttendanceSnapshotDto? DefaultAttendance { get; set; }
    public List<GlobalPayrollCalculationEmployeeRequestDto> Employees { get; set; } = [];
}

public sealed record GlobalPayrollCalculationComponentLineDto(
    string Code,
    string Name,
    string Category,
    string Phase,
    decimal Amount,
    string? FormulaPreview,
    string? Note);

public sealed record GlobalPayrollCalculationTraceStepDto(
    string Phase,
    string Message,
    DateTime AtUtc);

public sealed record GlobalPayrollPtSnapshotDto(
    string AssessmentPeriodKey,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    decimal MonthlyPtWage,
    decimal HalfYearlyAccumulatedWage,
    decimal SelectedSlabAmount,
    decimal HalfYearlyLiability,
    decimal MonthlyDeduction,
    decimal AlreadyDeducted,
    decimal RemainingLiability,
    string MonthAction,
    bool IsDuplicateMonth,
    string? Notes,
    string? LedgerJson,
    IReadOnlyList<string> ProcessedMonthKeys);

public sealed record GlobalPayrollCalculationResultDto(
    Guid? Id,
    Guid LegalEntityId,
    Guid EmployeePublicId,
    long EmployeeId,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    string CountryCode,
    string CurrencyCode,
    decimal Gross,
    decimal Taxable,
    decimal TotalDeductions,
    decimal NetPay,
    decimal EmployerCost,
    string Status,
    string EngineVersion,
    string? ProfileVersionsJson,
    IReadOnlyList<GlobalPayrollCalculationComponentLineDto> Components,
    IReadOnlyList<GlobalPayrollCalculationTraceStepDto> Trace,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Errors,
    bool Persisted,
    GlobalPayrollPtSnapshotDto? PtSnapshot = null);

public sealed record GlobalPayrollCalculationBatchResultDto(
    string EngineVersion,
    int EmployeeCount,
    int SuccessCount,
    int FailedCount,
    IReadOnlyList<GlobalPayrollCalculationResultDto> Results);
