namespace Hrms.Models.Dashboard;

public sealed class AttendanceInsightsFilter
{
    public Guid? OrganizationId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid? LocationId { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string? Search { get; set; }
    public string? Status { get; set; }
    public Guid? EmployeeId { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public sealed record AttendanceInsightsPeriodDto(DateOnly StartDate, DateOnly EndDate);

public sealed record AttendanceInsightsSummaryDto(
    int OnLeaveEmployees,
    decimal OnLeaveDays,
    int WorkFromHomeEmployees,
    decimal WorkFromHomeDays,
    int PermissionTakenEmployees,
    int WithoutPermissionEmployees,
    int BreakExceededEmployees,
    int BreakExcessMinutes,
    int EmployeesTracked);

/// <summary>Lightweight home-dashboard payload (KPIs + charts) without paged insight tables.</summary>
public sealed record AttendanceInsightsDailyTrendPointDto(
    string Date,
    string Label,
    int Present,
    int Absent,
    int OnLeave,
    int EmployeesTracked,
    decimal PresentPercent,
    int Wfh,
    decimal WfhPercent,
    int BreakExceeded,
    decimal BreakExceededPercent);

public sealed record AttendanceInsightsLeaveWfhDistributionDto(
    int LeaveEmployees,
    decimal LeaveDays,
    int WfhEmployees,
    decimal WfhDays);

public sealed record AttendanceInsightsDashboardSummaryDto(
    AttendanceInsightsPeriodDto Period,
    AttendanceInsightsSummaryDto Summary,
    IReadOnlyList<AttendanceInsightsDailyTrendPointDto> DailyAttendanceTrend,
    AttendanceInsightsLeaveWfhDistributionDto LeaveWfhDistribution,
    /// <summary>EmployeeBreakLog summaries when present; otherwise session-gap estimate.</summary>
    string BreakSource);

public sealed record AttendanceInsightsPageDto<T>(
    IReadOnlyList<T> Items,
    int TotalCount,
    int Page,
    int PageSize);

public sealed record AttendanceInsightsBundleDto(
    AttendanceInsightsPeriodDto Period,
    AttendanceInsightsSummaryDto Summary,
    AttendanceInsightsPageDto<LeaveWfhInsightRowDto> LeaveWfh,
    AttendanceInsightsPageDto<PermissionInsightRowDto> Permissions,
    AttendanceInsightsPageDto<ExceptionInsightRowDto> Exceptions,
    AttendanceInsightsPageDto<CheckInInsightRowDto> CheckIns,
    CheckInInsightSummaryDto CheckInSummary,
    AttendanceInsightsPageDto<BreakInsightRowDto> Breaks,
    BreakInsightSummaryDto BreakSummary);

public sealed record LeaveWfhInsightRowDto(
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeCode,
    string Department,
    string Location,
    decimal LeaveDays,
    decimal WfhDays,
    DateOnly? LastLeaveOrWfhDate,
    string? LeaveType,
    string ApprovalStatus);

public sealed record PermissionInsightRowDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeCode,
    string Department,
    string PermissionType,
    DateOnly Date,
    int DurationMinutes,
    string ApprovalStatus,
    string? Approver);

public sealed record ExceptionInsightRowDto(
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeCode,
    string Department,
    string ExceptionType,
    DateOnly Date,
    string? CheckIn,
    string? CheckOut,
    string? RelatedRequest,
    string Status,
    string Classification);

public sealed record CheckInInsightRowDto(
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeCode,
    string Department,
    DateOnly LastAttendanceDate,
    string? FirstCheckIn,
    string? LastCheckOut,
    string WorkDuration,
    string AttendanceStatus);

public sealed record CheckInInsightSummaryDto(
    int WithBothPunches,
    int MissingCheckOut,
    int MissingCheckIn,
    string AverageWorkDuration,
    DateOnly? LatestAttendanceDate);

public sealed record BreakInsightRowDto(
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeCode,
    string Department,
    int MaximumBreakMinutes,
    int AllowedBreakMinutes,
    int ExcessMinutes,
    int Occurrences,
    DateOnly? LastExceededDate,
    string ReviewStatus);

public sealed record BreakInsightSummaryDto(
    int EmployeesExceeded,
    int TotalExcessMinutes,
    int TotalOccurrences,
    int AverageExcessMinutes);

public sealed record EmployeeAttendanceHistoryDto(
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeCode,
    string Department,
    string Location,
    string? Designation,
    string? ManagerName,
    EmployeeAttendanceHistorySummaryDto Summary,
    IReadOnlyList<EmployeeAttendanceDayDto> Days,
    IReadOnlyList<AttendanceDonutSliceDto> Donut);

public sealed record EmployeeAttendanceHistorySummaryDto(
    int PresentDays,
    decimal LeaveDays,
    decimal WfhDays,
    int PermissionOccurrences,
    int BreakExceededDays,
    string TotalWorkingHours);

public sealed record EmployeeAttendanceDayDto(
    DateOnly Date,
    string Day,
    string? FirstCheckIn,
    string? LastCheckOut,
    int BreakDurationMinutes,
    int AllowedBreakMinutes,
    int ExcessMinutes,
    string WorkDuration,
    string AttendanceType,
    string? Remarks);

public sealed record AttendanceDonutSliceDto(string Key, string Label, decimal Value);

public sealed record AttendanceInsightReviewDto(
    Guid EmployeeId,
    DateOnly Date,
    string Category,
    string Action,
    string? Remarks);
