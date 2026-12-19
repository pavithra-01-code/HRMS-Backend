#nullable enable
using System.ComponentModel.DataAnnotations;

namespace Hrms.Models.Break;

public sealed record BreakConfigurationRowDto(
    Guid Id,
    string ConfigurationName,
    Guid ShiftId,
    string ShiftCode,
    string ShiftName,
    string BreakName,
    string StartTime,
    string EndTime,
    int AllowedMinutes,
    int GraceMinutes,
    int MaximumMinutes,
    int DailyGraceMinutes,
    string GraceMode,
    string? ApplicableDays,
    string? ApplicableDepartmentIds,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    bool IsActive,
    bool HasUsage);

public sealed record BreakConfigurationSummaryDto(
    Guid ShiftId,
    string ShiftName,
    IReadOnlyList<BreakConfigurationRowDto> Breaks,
    int TotalAllowedMinutes,
    int TotalDailyGraceMinutes,
    string GraceMode,
    string ApplicableTo);

public sealed class SaveBreakConfigurationDto
{
    [Required, StringLength(100)]
    public string ConfigurationName { get; set; } = "Default";

    [Required]
    public Guid ShiftId { get; set; }

    [Required, StringLength(100)]
    public string BreakName { get; set; } = "";

    [Required]
    public string StartTime { get; set; } = "";

    [Required]
    public string EndTime { get; set; } = "";

    [Range(1, 24 * 60)]
    public int AllowedMinutes { get; set; }

    [Range(0, 24 * 60)]
    public int GraceMinutes { get; set; }

    [Range(0, 24 * 60)]
    public int MaximumMinutes { get; set; }

    [Range(0, 24 * 60)]
    public int DailyGraceMinutes { get; set; }

    [StringLength(20)]
    public string GraceMode { get; set; } = "DailyTotal";

    [StringLength(40)]
    public string? ApplicableDays { get; set; }

    [StringLength(2000)]
    public string? ApplicableDepartmentIds { get; set; }

    public DateOnly EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    public bool IsActive { get; set; } = true;
}

public sealed class CopyBreakConfigurationDto
{
    [Required]
    public Guid SourceShiftId { get; set; }

    [Required]
    public Guid TargetShiftId { get; set; }

    public DateOnly? EffectiveFrom { get; set; }
}

public sealed class BreakStatusDto
{
    public bool IsActive { get; set; }
}

public sealed record EmployeeBreakSlotDto(
    Guid ConfigurationId,
    string BreakName,
    string ScheduledStart,
    string ScheduledEnd,
    int AllowedMinutes,
    int GraceMinutes,
    int MaximumMinutes,
    string Status,
    Guid? ActiveLogId,
    string? ActualStart,
    string? ActualEnd,
    int ActualMinutes,
    int ExcessMinutes,
    int BeyondGraceMinutes,
    int RemainingMinutes,
    int ElapsedMinutes);

public sealed record EmployeeBreakTodayDto(
    DateOnly AttendanceDate,
    Guid? ShiftId,
    string? ShiftName,
    string? ShiftWindow,
    bool HasActiveBreak,
    Guid? ActiveBreakLogId,
    string? ActiveBreakName,
    IReadOnlyList<EmployeeBreakSlotDto> Breaks,
    int TotalAllowedMinutes,
    int TotalActualMinutes,
    int TotalRemainingMinutes,
    int TotalExcessMinutes,
    int TotalGraceMinutes,
    int BeyondGraceMinutes,
    string OverallStatus,
    string? Explanation);

public sealed class StartBreakDto
{
    [Required]
    public Guid BreakConfigurationId { get; set; }

    [StringLength(500)]
    public string? Remarks { get; set; }

    [StringLength(80)]
    public string? IdempotencyKey { get; set; }
}

public sealed class EndBreakDto
{
    public Guid? BreakLogId { get; set; }

    [StringLength(500)]
    public string? Remarks { get; set; }

    [StringLength(80)]
    public string? IdempotencyKey { get; set; }
}

public sealed record EmployeeBreakHistoryRowDto(
    DateOnly Date,
    int TotalAllowedMinutes,
    int TotalActualMinutes,
    int ExcessMinutes,
    int BeyondGraceMinutes,
    string Status);

public sealed record BreakMonitorKpiDto(
    int EmployeesTracked,
    int WithinBreakLimits,
    int WithinGrace,
    int ExceededBreakLimits,
    int IncompleteBreakRecords,
    int TotalExcessMinutes,
    int TotalBeyondGraceMinutes,
    int EmployeesRequiringReview);

public sealed record BreakMonitorRowDto(
    Guid SummaryId,
    Guid EmployeeId,
    string EmployeeCode,
    string EmployeeName,
    string Department,
    string? ShiftName,
    DateOnly AttendanceDate,
    string MorningBreak,
    string LunchBreak,
    string EveningBreak,
    int TotalAllowedMinutes,
    int TotalActualMinutes,
    int ExcessMinutes,
    int GraceMinutes,
    int BeyondGraceMinutes,
    int ExceededBreakCount,
    string Status,
    string ReviewStatus);

public sealed record BreakMonitorPageDto(
    BreakMonitorKpiDto Kpis,
    IReadOnlyList<BreakMonitorRowDto> Items,
    int TotalCount,
    int Page,
    int PageSize);

public sealed record BreakDetailSessionDto(
    string BreakName,
    string Scheduled,
    string? ActualStart,
    string? ActualEnd,
    int DurationMinutes,
    int AllowedMinutes,
    int ExcessMinutes,
    int BeyondGraceMinutes,
    string Status,
    int SessionNumber);

public sealed record BreakDetailDto(
    Guid SummaryId,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeCode,
    string Department,
    string? Designation,
    string? ShiftName,
    DateOnly AttendanceDate,
    IReadOnlyList<BreakDetailSessionDto> Timeline,
    int TotalAllowedMinutes,
    int TotalActualMinutes,
    int TotalExcessMinutes,
    int TotalGraceMinutes,
    int BeyondGraceMinutes,
    string? EmployeeExplanation,
    string? HrRemarks,
    string Status,
    string ReviewStatus,
    IReadOnlyList<string> AuditHistory);

public sealed class BreakReviewDto
{
    [StringLength(1000)]
    public string? HrRemarks { get; set; }

    [StringLength(1000)]
    public string? EmployeeExplanation { get; set; }
}

/// <summary>Input for pure break duration math (no DB).</summary>
public sealed record BreakSessionCalcInput(
    Guid ConfigurationId,
    string BreakName,
    int AllowedMinutes,
    int GraceMinutes,
    IReadOnlyList<BreakSessionSpan> Sessions);

public sealed record BreakSessionSpan(DateTime StartUtc, DateTime? EndUtc);

public sealed record BreakDailyCalcOptions(
    string GraceMode = "DailyTotal",
    int DailyGraceMinutes = 0);

public sealed record BreakIndividualResult(
    Guid ConfigurationId,
    string BreakName,
    int AllowedMinutes,
    int GraceMinutes,
    int ActualMinutes,
    /// <summary>Raw excess max(0, actual − allowed).</summary>
    int IndividualExcessMinutes,
    /// <summary>Excess after per-break grace.</summary>
    int BeyondGraceMinutes,
    int SessionCount,
    int IncompleteCount);

public sealed record BreakDailyResult(
    IReadOnlyList<BreakIndividualResult> Breaks,
    int TotalAllowedMinutes,
    int TotalActualMinutes,
    /// <summary>Raw daily excess max(0, actual − allowed).</summary>
    int DailyExcessMinutes,
    int TotalGraceMinutes,
    /// <summary>Excess after daily/per-break grace.</summary>
    int BeyondGraceMinutes,
    int ExceededBreakCount,
    int IncompleteBreakCount,
    int MissingBreakCount,
    string Status);
