#nullable enable
using System.Text.Json;

namespace Hrms.Models.Payroll.GlobalPayrollHub;

public sealed record GlobalPayrollRunListItemDto(
    Guid Id,
    Guid LegalEntityId,
    string LegalEntityName,
    string? PayrollGroup,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    DateOnly? PayDate,
    string Frequency,
    string Status,
    int EmployeeCount,
    decimal TotalGross,
    decimal TotalNet,
    decimal TotalEmployerCost,
    string EngineVersion,
    DateTime CreatedDate,
    DateTime? ModifiedDate,
    string? CountryCode = null,
    string? CurrencyCode = null,
    string? Name = null);

public sealed record GlobalPayrollRunLineDto(
    Guid Id,
    Guid EmployeePublicId,
    long EmployeeId,
    string? EmployeeCode,
    string? EmployeeName,
    decimal Gross,
    decimal Deductions,
    decimal Net,
    decimal EmployerCost,
    string Status,
    Guid? CalculationResultId,
    string? BreakdownJson,
    string? ErrorsJson);

public sealed record GlobalPayrollRunActivityDto(
    Guid Id,
    string Action,
    string Summary,
    DateTime CreatedDate,
    long? ActorUserId);

public sealed record GlobalPayrollRunDetailDto(
    Guid Id,
    Guid LegalEntityId,
    string LegalEntityName,
    string? PayrollGroup,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    DateOnly? PayDate,
    string Frequency,
    string Status,
    Guid? CountryPackVersionId,
    Guid? TemplateVersionId,
    Guid? ProfileId,
    string EngineVersion,
    int EmployeeCount,
    decimal TotalGross,
    decimal TotalNet,
    decimal TotalEmployerCost,
    string? AttendanceSnapshotJson,
    bool AllowControlledAdjustment,
    DateTime CreatedDate,
    DateTime? ModifiedDate,
    IReadOnlyList<GlobalPayrollRunLineDto> Lines,
    IReadOnlyList<GlobalPayrollRunActivityDto> Activities,
    string? Name = null,
    string? CountryCode = null,
    string? CurrencyCode = null);

public sealed class CreateGlobalPayrollRunDto
{
    public Guid LegalEntityId { get; set; }

    /// <summary>Optional display name for the run (stored in gp.PayrollRun.Name).</summary>
    public string? Name { get; set; }

    /// <summary>Alias for <see cref="Name"/> (accepted from clients using RunName).</summary>
    public string? RunName { get; set; }

    /// <summary>Optional description — recorded on the Created activity entry.</summary>
    public string? Description { get; set; }

    public string? PayrollGroup { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public DateOnly? PayDate { get; set; }
    public string Frequency { get; set; } = "Monthly";
    public Guid? ProfileId { get; set; }
    public Guid? CountryPackVersionId { get; set; }
    public Guid? TemplateVersionId { get; set; }

    /// <summary>
    /// Optional employee filter (employee public ids). Stored as <c>SelectedEmployeePublicIds</c>
    /// in the run attendance snapshot; Fetch Attendance / Calculate are restricted to these employees.
    /// </summary>
    public List<Guid>? EmployeePublicIds { get; set; }
}

public sealed class GlobalPayrollRunLifecycleDto
{
    /// <summary>When true, allow mutations after Locked/Released (controlled adjustment).</summary>
    public bool AllowControlledAdjustment { get; set; }
}

public sealed class UpdateGlobalPayrollRunDto
{
    public string? Name { get; set; }
    public string? PayrollGroup { get; set; }
    public DateOnly? PeriodStart { get; set; }
    public DateOnly? PeriodEnd { get; set; }
    public DateOnly? PayDate { get; set; }
    public string? Frequency { get; set; }
}

public sealed class UpdateGlobalPayrollRunLineDto
{
    public decimal? Gross { get; set; }
    public decimal? Deductions { get; set; }
    public decimal? Net { get; set; }
    public string? Status { get; set; }
    public string? Remarks { get; set; }
}

public sealed class RefreshAttendanceDto
{
    public string? RevisionReason { get; set; }
}

public sealed record GlobalPayrollRunRecentActivityDto(
    Guid RunId,
    string Action,
    string Summary,
    DateTime CreatedDate,
    string? LegalEntityName,
    long? ActorUserId = null,
    string? RunName = null);

public sealed record GlobalPayrollRunSummaryDto(
    int Total,
    int Draft,
    int Processing,
    int Processed,
    int PendingApprovals,
    int Approved,
    int Locked,
    int Released,
    IReadOnlyList<GlobalPayrollRunRecentActivityDto> RecentActivities);

public sealed record GlobalPayrollEligibleEmployeeDto(
    Guid EmployeePublicId,
    string EmployeeCode,
    string? EmployeeName,
    string? Department,
    Guid ProfilePublicId,
    Guid? ConfigurationProfilePublicId,
    string? ConfigurationProfileLabel,
    string? SalaryStructureName,
    string CurrencyCode,
    string? PayrollGroup,
    string PayFrequency,
    decimal BaseSalary,
    string ProfileStatus,
    /// <summary>Ready | Incomplete | Blocked</summary>
    string ReadinessStatus,
    bool IsBlocked,
    string? BlockedReason,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    DateOnly? ProfileEffectiveFrom,
    DateOnly? ProfileEffectiveTo);

public sealed record GlobalPayrollRunExceptionDto(
    Guid? EmployeePublicId,
    string? EmployeeCode,
    /// <summary>Attendance | Calculation | Assignment</summary>
    string Category,
    /// <summary>Error | Warning</summary>
    string Severity,
    string Code,
    string Description,
    /// <summary>Open</summary>
    string Status,
    Guid? LineId = null);

public sealed record GlobalPayrollRunLineDetailDto(
    GlobalPayrollRunLineDto Line,
    /// <summary>Parsed BreakdownJson when valid JSON; otherwise null.</summary>
    JsonElement? Breakdown,
    IReadOnlyList<string> Errors,
    /// <summary>Public id of gp.PayrollCalculationResult — FE loads trace via calculation endpoints.</summary>
    Guid? CalculationResultId,
    Guid RunId,
    string RunStatus);

public sealed record GlobalPayrollPrePayrollChecklistItemDto(
    string Key,
    string Label,
    /// <summary>pass | warning | fail</summary>
    string Status,
    bool Blocking,
    string Detail,
    string? NavigateTo = null);

public sealed record GlobalPayrollPrePayrollChecklistDto(
    Guid RunId,
    bool ReadyToProcess,
    int BlockingFailures,
    int Warnings,
    IReadOnlyList<GlobalPayrollPrePayrollChecklistItemDto> Checks);
