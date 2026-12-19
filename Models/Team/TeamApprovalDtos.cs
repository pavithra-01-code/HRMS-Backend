namespace Hrms.Models.Team;

public sealed class TeamAttendanceApprovalFilterRequest : Hrms.Models.Common.PagedRequest
{
    public string? Type { get; set; }
    public string? Status { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
}

public sealed record TeamAttendanceWindowDto(string CheckIn, string CheckOut);

public sealed record TeamAttendanceApprovalRowDto(
    Guid Id,
    DateOnly AttendanceDate,
    DateOnly? EndDate,
    string EmployeeName,
    string EmployeeCode,
    string Designation,
    string RegularizationType,
    string TypeLabel,
    string Status,
    string Reason,
    IReadOnlyList<TeamAttendanceWindowDto> Windows,
    bool CanApprove,
    bool CanVerify,
    bool AllowWebPunch);

public sealed class TeamDecisionRequest
{
    public string? Remarks { get; set; }

    /// <summary>When approving Work From Home, manager must opt in to allow web check-in/out.</summary>
    public bool? EnableWebPunch { get; set; }
}

public sealed record TeamBulkResultDto(int Count);

public sealed class TeamLeaveApprovalFilterRequest : Hrms.Models.Common.PagedRequest
{
    public string? Status { get; set; }
    public Guid? LeaveTypeId { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
}

public sealed record TeamLeaveTypeOptionDto(Guid Id, string Code, string Name);

public sealed record TeamLeaveApprovalLookupsDto(IReadOnlyList<TeamLeaveTypeOptionDto> LeaveTypes);

public sealed record TeamLeaveApprovalRowDto(
    Guid Id,
    string EmployeeName,
    string EmployeeCode,
    string Department,
    string LeaveTypeName,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal TotalDays,
    string? HandoverTo,
    string? HandoverStatus,
    string Status,
    DateOnly Submitted,
    string Reason,
    bool CanApprove);

public sealed record TeamLeaveApprovalBoardDto(
    int Approved,
    int Pending,
    int Rejected,
    int Total,
    IReadOnlyList<TeamLeaveApprovalRowDto> Items);

public sealed class TeamResignationApprovalFilterRequest : Hrms.Models.Common.PagedRequest
{
    public Guid? EmployeeId { get; set; }
    public string? Type { get; set; }
    /// <summary>pending | approved | rejected | all (default pending).</summary>
    public string? Status { get; set; }
}

public sealed record TeamEmployeeOptionDto(Guid Id, string Name, string Code);

public sealed record TeamResignationLookupsDto(
    IReadOnlyList<TeamEmployeeOptionDto> Employees,
    IReadOnlyList<string> Types);

public sealed record TeamResignationApprovalRowDto(
    Guid Id,
    string CaseNumber,
    string EmployeeName,
    string EmployeeCode,
    string SeparationType,
    DateOnly? LastWorkingDate,
    string Status,
    string NextAction,
    int OpenAssets,
    string? Reason,
    string? Details,
    bool CanManagerDecide,
    bool CanHrDecide,
    int? NoticePeriodDays,
    string? DepartmentName,
    string? DesignationName,
    DateTime RequestedOn,
    DateOnly? JoinDate,
    string? ExperienceLabel,
    string? ManagerRemarks,
    DateTime? ManagerReviewedDate,
    bool CanDeptHeadDecide = false,
    bool CanReturnForCorrection = false,
    Hrms.Models.Offboarding.ParallelApprovalSummaryDto? ParallelApprovals = null);

public sealed record TeamResignationBoardDto(
    int Pending,
    int Approved,
    int Rejected,
    int Total,
    IReadOnlyList<TeamResignationApprovalRowDto> Items);
