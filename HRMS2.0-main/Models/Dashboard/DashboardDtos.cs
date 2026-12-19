namespace Hrms.Models.Dashboard;

public sealed record DashboardKpiDto(
    int TotalEmployees,
    int ActiveEmployees,
    int OnLeaveToday,
    int OpenPositions,
    decimal MonthlyPayroll,
    int PendingLeaveRequests,
    int AttendanceToday,
    int AbsentToday,
    int TrainingInProgress);

public sealed record DashboardAccessContextDto(
    bool CanViewCompanyKpis,
    bool CanViewPayrollStatus,
    bool CanViewAttendanceSummary,
    bool CanViewLeaveBalance,
    bool CanViewPendingApprovals,
    bool CanViewTeamHeadcount,
    bool CanViewRecruitmentPipeline,
    bool IsSystemAdmin,
    bool CanFilterByOrganization);

public sealed record DashboardPendingActionDto(
    Guid EntityId,
    string Module,
    string ActionType,
    string Description,
    DateTime RequestedDate,
    string RequestedBy);

public sealed record DashboardActivityItemDto(
    long Id,
    string ActorName,
    string Module,
    string Action,
    string Description,
    DateTime CreatedDate);

public sealed record DashboardPendingSummaryDto(
    int TotalPending,
    int PendingLeaveRequests,
    int PendingExpenseClaims,
    int PendingAppraisals,
    int PendingOnboardings,
    int PendingResignations,
    IReadOnlyList<DashboardPendingActionDto> RecentActions);

public sealed record HeadcountTrendPointDto(string Label, int Active, int Joined, int Exited);

public sealed record WorkforceTrendPeriodDto(DateOnly StartDate, DateOnly EndDate);

public sealed record WorkforceTrendSummaryDto(
    int StartingHeadcount,
    int TotalJoined,
    int TotalExited,
    int ClosingHeadcount,
    int NetChange,
    decimal PercentageChange);

public sealed record WorkforceTrendMonthDto(
    string Month,
    string Label,
    DateOnly MonthStart,
    DateOnly MonthEnd,
    int OpeningHeadcount,
    int Joined,
    int Exited,
    int ClosingHeadcount,
    int NetChange,
    decimal PercentageChange);

public sealed record WorkforceTrendInsightsDto(
    string GrowthSummary,
    string? HighestJoiningMonth,
    int HighestJoiningCount,
    string? HighestExitMonth,
    int HighestExitCount,
    decimal AverageMonthlyGrowth);

public sealed record DashboardHeadcountTrendDto(
    IReadOnlyList<HeadcountTrendPointDto> Points,
    WorkforceTrendPeriodDto Period,
    WorkforceTrendSummaryDto Summary,
    IReadOnlyList<WorkforceTrendMonthDto> MonthlyData,
    WorkforceTrendInsightsDto Insights);

public sealed class WorkforceTrendFilter
{
    public int Months { get; set; } = 6;
    public Guid? OrganizationId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid? LocationId { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
}

public sealed record DashboardOrganizationOptionDto(Guid Id, string Name, string? Code);

public sealed record DashboardPersonalSnapshotDto(
    string TodayStatus,
    int MonthPresent,
    decimal LeaveBalance,
    int PendingExpenses,
    int AssignedTrainings,
    int OpenTickets,
    string PresentHours);

public sealed record DashboardKpiCardDto(string Key, string Label, bool Alert);

public sealed record AttendanceDayPointDto(string Label, int Present, int Absent, int OnLeave);

public sealed record DashboardAttendanceChartDto(IReadOnlyList<AttendanceDayPointDto> Points);

public sealed record LeaveMonthPointDto(string Label, int Approved, int Pending, int Rejected);

public sealed record DashboardLeaveTrendChartDto(IReadOnlyList<LeaveMonthPointDto> Points);

public sealed record PayrollMonthPointDto(string Label, decimal TotalNet, int RunCount);

public sealed record DashboardPayrollTrendChartDto(IReadOnlyList<PayrollMonthPointDto> Points);

public sealed record DashboardRecruitmentFunnelChartDto(int Applied, int Screened, int Interviewed, int Offered, int Joined);

public sealed record DashboardModuleSnapshotDto(string Key, int ActiveCount, int PendingCount, int CompletedCount, int TotalCount);

public sealed record DashboardWorkspaceDto(
    DashboardAccessContextDto Access,
    DashboardKpiDto Kpis,
    DashboardPersonalSnapshotDto Personal,
    DashboardPendingSummaryDto Pending,
    IReadOnlyList<DashboardKpiCardDto> KpiCards,
    string RoleLabel,
    string ScopeLabel,
    string Subtitle,
    DateTime RefreshedAt,
    IReadOnlyList<DashboardModuleSnapshotDto> Modules);

public sealed record CelebrationItemDto(
    string EventId,
    Guid EmployeeId,
    string EmployeeName,
    string FirstName,
    string? PhotoUrl,
    string EmployeeCode,
    string? Designation,
    string? Department,
    string Kind,
    DateOnly EventDate,
    int Years,
    bool IsToday,
    bool Wished,
    bool IsSelf,
    string DefaultGreeting);

public sealed record DashboardCelebrationsDto(
    IReadOnlyList<CelebrationItemDto> Today,
    IReadOnlyList<CelebrationItemDto> Upcoming,
    int TodayCount,
    int UpcomingCount);

public sealed record SendCelebrationWishDto(
    string EventId,
    Guid EmployeeId,
    string Kind,
    DateOnly EventDate,
    string? Message);

public sealed record CelebrationWishResultDto(string EventId, Guid EmployeeId, bool Wished);
