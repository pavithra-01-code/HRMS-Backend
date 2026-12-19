using Hrms.Models.Common;

namespace Hrms.Models.TimeOperations;

public sealed record TimeOperationsAccessDto(bool CanCreate, bool CanPunch);

public sealed record TimeOperationsLookupItemDto(Guid Id, string Name, string? Extra = null);

public sealed record AttendanceLookupsDto(
    IReadOnlyList<TimeOperationsLookupItemDto> Employees,
    IReadOnlyList<TimeOperationsLookupItemDto> Departments,
    IReadOnlyList<TimeOperationsLookupItemDto> Shifts,
    IReadOnlyList<string> Statuses,
    IReadOnlyList<string> Sources);

public sealed record AttendanceKpiDto(
    int ActiveEmployees,
    int ClockedInToday,
    int PresentToday,
    int AbsentToday,
    int LateToday,
    int OnLeaveToday,
    int HalfDayToday,
    int UnmarkedToday);

public sealed class AttendanceHistoryFilterRequest : PagedRequest
{
    public string? Status { get; set; }
    public Guid? EmployeeId { get; set; }
    public Guid? DepartmentId { get; set; }
    public DateOnly? DateFrom { get; set; }
    public DateOnly? DateTo { get; set; }
}

public sealed record AttendanceHistoryDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeCode,
    string EmployeeName,
    string? DepartmentName,
    DateOnly AttendanceDate,
    Guid? ShiftId,
    string? ShiftName,
    DateTime? CheckInTime,
    DateTime? CheckOutTime,
    string Status,
    decimal? WorkHours,
    decimal? OvertimeHours,
    int LateMinutes,
    string Source,
    string? Remarks);

public sealed class SaveAttendanceDto
{
    public Guid EmployeeId { get; set; }
    public DateOnly AttendanceDate { get; set; }
    public Guid? ShiftId { get; set; }
    public DateTime? CheckInTime { get; set; }
    public DateTime? CheckOutTime { get; set; }
    public string Status { get; set; } = "Present";
    public decimal? WorkHours { get; set; }
    public decimal? OvertimeHours { get; set; }
    public int LateMinutes { get; set; }
    public string Source { get; set; } = "Manual";
    public string? Remarks { get; set; }
}

public sealed class LeaveBalanceFilterRequest : PagedRequest
{
    public Guid? EmployeeId { get; set; }
    public Guid? LeaveTypeId { get; set; }
    public int? Year { get; set; }
}

public sealed record LeaveBalanceListDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeCode,
    string EmployeeName,
    Guid LeaveTypeId,
    string LeaveTypeCode,
    string LeaveTypeName,
    int Year,
    decimal EntitledDays,
    decimal UsedDays,
    decimal CarriedForwardDays,
    decimal AvailableDays);

public sealed class SaveLeaveBalanceItemDto
{
    public Guid Id { get; set; }
    public decimal EntitledDays { get; set; }
    public decimal UsedDays { get; set; }
    public decimal CarriedForwardDays { get; set; }
}

public sealed class SaveEmployeeLeaveBalancesDto
{
    public Guid EmployeeId { get; set; }
    public int Year { get; set; }
    public IReadOnlyList<SaveLeaveBalanceItemDto> Items { get; set; } = [];
}
