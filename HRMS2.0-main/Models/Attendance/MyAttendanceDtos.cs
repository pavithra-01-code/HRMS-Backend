using System.ComponentModel.DataAnnotations;

namespace Hrms.Models.Attendance;

public sealed record DailyPunchDto(
    string CheckIn,
    string? CheckOut,
    string Source,
    string? CheckInLocationLabel = null,
    string? CheckOutLocationLabel = null,
    decimal? CheckInLatitude = null,
    decimal? CheckInLongitude = null,
    decimal? CheckOutLatitude = null,
    decimal? CheckOutLongitude = null,
    Guid? LogId = null);

public sealed record DailyDayDto(
    DateOnly Date,
    string DayName,
    string DateLabel,
    string TableDate,
    bool IsToday,
    string Status,
    string? LeaveTypeName,
    string? HolidayName,
    string? CheckIn,
    string? CheckOut,
    int WorkedMinutes,
    int PaidBreakMinutes,
    int BreakTakenMinutes,
    int UnpaidBreakMinutes,
    int PermissionMinutes,
    int LateMinutes,
    int EarlyMinutes,
    string ShiftName,
    string ShiftStart,
    string ShiftEnd,
    string ExpectedLogOff,
    IReadOnlyList<DailyPunchDto> Punches,
    bool IsWfhWebDay = false);

public sealed record DailyBoardDto(
    string ShiftName,
    string ShiftStart,
    string ShiftEnd,
    string Timer,
    string BreakTaken,
    string ExpectedLogOff,
    bool CanViewTeam,
    IReadOnlyList<DailyDayDto> Days,
    bool CanWebPunch = false,
    bool CanCheckIn = false,
    bool CanCheckOut = false,
    bool IsCheckedIn = false,
    string? ServerTimeUtc = null,
    string? ActiveCheckInUtc = null,
    int TimerClosedMinutes = 0,
    string? WebPunchMessage = null,
    string? PunchDate = null);

public sealed record DailyPunchActionDto(
    string? Note,
    decimal? Latitude,
    decimal? Longitude,
    string? LocationLabel);

public sealed record TeamAttendanceRowDto(
    string EmployeeName,
    string EmployeeCode,
    string Designation,
    string Status,
    string? ClockIn,
    string? ClockOut,
    string Hours,
    string Overtime,
    string? ShiftName = null);

public sealed record TeamAttendanceDto(
    DateOnly Date,
    int ClockedIn,
    int Total,
    IReadOnlyList<TeamAttendanceRowDto> Rows);

public sealed record AttendanceWindowDto(string CheckIn, string CheckOut);

public sealed record AttendanceReasonOptionDto(Guid Id, string Name);

public sealed record AttendanceRequestDto(
    Guid Id,
    DateOnly AttendanceDate,
    DateOnly? EndDate,
    string RegularizationType,
    string Status,
    string Reason,
    IReadOnlyList<AttendanceWindowDto> Windows);

public sealed record SubmitAttendanceRequestDto(
    DateOnly AttendanceDate,
    DateOnly? EndDate,
    string RegularizationType,
    string? Reason,
    Guid? AttendanceReasonId,
    IReadOnlyList<AttendanceWindowDto>? Windows);

public sealed record AttendanceEventNoteDto(
    Guid Id,
    Guid EventId,
    DateOnly AttendanceDate,
    string Label,
    string NoteText,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public sealed class SaveAttendanceEventNoteDto
{
    public DateOnly AttendanceDate { get; set; }

    public Guid EventId { get; set; }

    [StringLength(80)]
    public string? Label { get; set; }

    [Required]
    [StringLength(500, MinimumLength = 1)]
    public string NoteText { get; set; } = "";
}

public sealed record UnscheduledBreakGapDto(
    Guid EventId,
    string GapStart,
    string GapEnd,
    int DurationMinutes,
    int ScheduledOverlapMinutes,
    int UnscheduledMinutes,
    AttendanceEventNoteDto? Note);

public sealed record AttendanceAuditEntryDto(
    DateTime At,
    string Action,
    string Summary);

public sealed record AttendanceDayDetailDto(
    DateOnly Date,
    string ShiftName,
    string ShiftStart,
    string ShiftEnd,
    string? FirstCheckIn,
    string? LastCheckOut,
    int TotalWorkedMinutes,
    int OtherBreakMinutes,
    int PaidBreakMinutes,
    int BreakTakenMinutes,
    IReadOnlyList<DailyPunchDto> Sessions,
    IReadOnlyList<UnscheduledBreakGapDto> OtherBreaks,
    IReadOnlyList<AttendanceAuditEntryDto> AuditHistory,
    string GuidanceMessage);
