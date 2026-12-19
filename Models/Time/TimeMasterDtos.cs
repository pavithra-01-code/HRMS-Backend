using Hrms.Models.Common;

namespace Hrms.Models.Time;

public sealed record TimeLookupDto(Guid Id, string Name, string? Extra = null);

public sealed record TimeLookupsDto(
    IReadOnlyList<TimeLookupDto> Branches,
    IReadOnlyList<TimeLookupDto> Departments,
    IReadOnlyList<TimeLookupDto> Shifts,
    IReadOnlyList<TimeLookupDto> Employees,
    IReadOnlyList<TimeLookupDto> LeaveTypes,
    IReadOnlyList<string> EmploymentTypes,
    IReadOnlyList<string> DayTypes,
    IReadOnlyList<string> Categories,
    IReadOnlyList<string> AccrualFrequencies);

public sealed class TimeListFilter : PagedRequest
{
    public string? Status { get; set; }
    public int? Year { get; set; }
    public Guid? DepartmentId { get; set; }
    public string? IsOptional { get; set; }
}

public sealed record ShiftRowDto(
    Guid Id, string Code, string Name, string StartTime, string EndTime,
    int GraceMinutes, int BreakMinutes, bool IsNightShift, bool IsActive, bool HasCalendar);

public sealed record CalendarDayDto(int Weekday, string DayType, string? StartTime, string? EndTime);
public sealed record WeekRuleDto(int WeekNumber, int Weekday, string DayType, string? StartTime, string? EndTime);
public sealed record CalendarAssignmentDto(Guid Id, string AssignmentType, string TargetLabel);

public sealed record ShiftDetailDto(
    Guid Id, string Code, string Name, string StartTime, string EndTime,
    int GraceMinutes, int BreakMinutes, bool IsNightShift, bool IsActive,
    bool MaintainCalendar, CalendarDetailDto? Calendar);

public sealed record CalendarDetailDto(
    Guid Id, string Name, Guid? BranchId, bool IsActive, DateOnly EffectiveFrom, DateOnly EffectiveTo,
    string TimeZoneId, string? Location, string? Description,
    IReadOnlyList<CalendarDayDto> Days, IReadOnlyList<WeekRuleDto> WeekRules,
    IReadOnlyList<CalendarAssignmentDto> Assignments);

public sealed class SaveShiftDto
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string StartTime { get; set; } = "";
    public string EndTime { get; set; } = "";
    public int GraceMinutes { get; set; }
    public int BreakMinutes { get; set; }
    public bool IsNightShift { get; set; }
    public bool IsActive { get; set; } = true;
    public bool MaintainCalendar { get; set; } = true;
    public SaveCalendarDto? Calendar { get; set; }
}

public sealed class SaveCalendarDto
{
    public string? Name { get; set; }
    public Guid? BranchId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly EffectiveTo { get; set; }
    public string? TimeZoneId { get; set; }
    public string? Location { get; set; }
    public string? Description { get; set; }
    public List<CalendarDayDto> Days { get; set; } = [];
    public List<WeekRuleDto> WeekRules { get; set; } = [];
}

public sealed class SaveAssignmentDto
{
    public string AssignmentType { get; set; } = "";
    public Guid? TargetId { get; set; }
}

public sealed record HolidayRowDto(
    Guid Id, string Name, DateOnly HolidayDate, DateOnly HolidayEndDate, string ShiftName,
    string? Description, bool IsOptional, bool IsActive);

public sealed record HolidayDetailDto(
    Guid Id, string Name, DateOnly HolidayDate, DateOnly HolidayEndDate, bool IsOptional, bool IsActive,
    string? Description, bool AppliesToAllDepartments, IReadOnlyList<Guid> DepartmentIds,
    Guid? BranchId, Guid? ShiftId);

public sealed class SaveHolidayDto
{
    public string Name { get; set; } = "";
    public DateOnly HolidayDate { get; set; }
    public DateOnly? HolidayEndDate { get; set; }
    public bool IsOptional { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Description { get; set; }
    public bool AppliesToAllDepartments { get; set; } = true;
    public List<Guid> DepartmentIds { get; set; } = [];
    public Guid? BranchId { get; set; }
    public Guid? ShiftId { get; set; }
}

public sealed record HolidayImportErrorDto(int RowNumber, string Message);
public sealed record HolidayImportResultDto(int SuccessCount, int FailedCount, IReadOnlyList<HolidayImportErrorDto> Errors);

public sealed record LeaveTypeRowDto(
    Guid Id, string Code, string Name, decimal MaxDaysPerYear, bool IsPaid, bool IsCarryForward,
    bool RequiresApproval, bool IsActive, string? Category);

public sealed record LeaveTypeDetailDto(
    Guid Id, string Code, string Name, decimal MaxDaysPerYear, string? Category, string? Description,
    bool IsPaid, bool IsCarryForward, bool RequiresApproval, bool IsEncashable, bool IsActive,
    bool RequiresMedicalCertificate, bool MedicalCertAdjacentToHoliday, bool MedicalCertSandwich,
    decimal? MedicalCertMinDays, bool IsDescriptionMandatory = true, int? AdvanceNoticeValue = null,
    string? AdvanceNoticeUnit = null, int? LateSubmissionGraceDays = null);

public sealed class SaveLeaveTypeDto
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public decimal MaxDaysPerYear { get; set; }
    public string? Category { get; set; }
    public string? Description { get; set; }
    public bool IsPaid { get; set; } = true;
    public bool IsCarryForward { get; set; }
    public bool RequiresApproval { get; set; } = true;
    public bool IsEncashable { get; set; }
    public bool IsActive { get; set; } = true;
    public bool RequiresMedicalCertificate { get; set; }
    public bool MedicalCertAdjacentToHoliday { get; set; }
    public bool MedicalCertSandwich { get; set; }
    public decimal? MedicalCertMinDays { get; set; }
    public bool IsDescriptionMandatory { get; set; } = true;
    public int? AdvanceNoticeValue { get; set; }
    public string? AdvanceNoticeUnit { get; set; }
    public int? LateSubmissionGraceDays { get; set; }
}

public sealed record LeaveSummaryDto(int ActiveTypes, int Pending, int ApprovedThisMonth, int RejectedThisMonth, int OnLeaveToday);

public sealed record PolicyRowDto(
    Guid Id, string Code, string Name, int Year, int ItemCount, int AssignmentCount, bool IsDefault, bool IsActive);

public sealed record PolicyItemDto(Guid LeaveTypeId, string LeaveTypeCode, string LeaveTypeName, decimal EntitledDays, string AccrualFrequency, bool IsCarryForward);
public sealed record PolicyAssignmentDto(Guid Id, string TargetType, string TargetLabel, int Priority);

public sealed record PolicyApprovalDto(bool Required, bool ManagerApproval, bool HrApproval);

public sealed record PolicyDetailDto(
    Guid Id, string Code, string Name, int Year, string? Description, bool IsDefault, bool IsActive,
    PolicyApprovalDto Approval,
    IReadOnlyList<PolicyItemDto> Items, IReadOnlyList<PolicyAssignmentDto> Assignments);

public sealed class SavePolicyItemDto
{
    public Guid LeaveTypeId { get; set; }
    public decimal EntitledDays { get; set; }
    public string AccrualFrequency { get; set; } = "Yearly";
    public bool IsCarryForward { get; set; }
}

public sealed class SavePolicyDto
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public int Year { get; set; }
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
    public PolicyApprovalDto? Approval { get; set; }
    public List<SavePolicyItemDto> Items { get; set; } = [];
}

public sealed class SavePolicyAssignmentDto
{
    public string TargetType { get; set; } = "";
    public string TargetKey { get; set; } = "";
}

public sealed record SyncBalancesResultDto(int Updated, string Message);

public sealed record TimeFileDto(byte[] Content, string FileName, string ContentType);
