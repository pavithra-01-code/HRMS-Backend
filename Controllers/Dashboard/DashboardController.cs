using Hrms.Controllers.Base;
using Hrms.Models.Break;
using Hrms.Models.Dashboard;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Dashboard;

[Authorize]
public sealed class DashboardController(
    IDashboardService dashboard,
    IAttendanceInsightsService attendanceInsights,
    IBreakManagementService breaks) : ApiControllerBase
{
    [HttpGet("workspace")]
    public async Task<IActionResult> Workspace([FromQuery] Guid? organizationId, CancellationToken cancellationToken) =>
        OkData(await dashboard.GetWorkspaceAsync(organizationId, cancellationToken));

    [HttpGet("organizations")]
    public async Task<IActionResult> Organizations(CancellationToken cancellationToken) =>
        OkData(await dashboard.GetOrganizationsAsync(cancellationToken));

    [HttpGet("headcount-trend")]
    public async Task<IActionResult> HeadcountTrend(
        [FromQuery] int months = 6,
        [FromQuery] Guid? organizationId = null,
        [FromQuery] Guid? departmentId = null,
        [FromQuery] Guid? locationId = null,
        [FromQuery] DateOnly? startDate = null,
        [FromQuery] DateOnly? endDate = null,
        CancellationToken cancellationToken = default) =>
        OkData(await dashboard.GetHeadcountTrendAsync(
            new WorkforceTrendFilter
            {
                Months = months,
                OrganizationId = organizationId,
                DepartmentId = departmentId,
                LocationId = locationId,
                StartDate = startDate,
                EndDate = endDate,
            },
            cancellationToken));

    [HttpGet("charts/attendance")]
    public async Task<IActionResult> AttendanceChart([FromQuery] int days = 7, [FromQuery] Guid? organizationId = null, CancellationToken cancellationToken = default) =>
        OkData(await dashboard.GetAttendanceChartAsync(days, organizationId, cancellationToken));

    [HttpGet("charts/leave-trend")]
    public async Task<IActionResult> LeaveTrend([FromQuery] int months = 6, [FromQuery] Guid? organizationId = null, CancellationToken cancellationToken = default) =>
        OkData(await dashboard.GetLeaveTrendChartAsync(months, organizationId, cancellationToken));

    [HttpGet("charts/payroll-trend")]
    public async Task<IActionResult> PayrollTrend([FromQuery] int months = 6, CancellationToken cancellationToken = default) =>
        OkData(await dashboard.GetPayrollTrendChartAsync(months, cancellationToken));

    [HttpGet("charts/recruitment-funnel")]
    public async Task<IActionResult> RecruitmentFunnel(CancellationToken cancellationToken) =>
        OkData(await dashboard.GetRecruitmentFunnelChartAsync(cancellationToken));

    [HttpGet("celebrations")]
    public async Task<IActionResult> Celebrations(
        [FromQuery] int days = 45,
        [FromQuery] Guid? organizationId = null,
        CancellationToken cancellationToken = default) =>
        OkData(await dashboard.GetCelebrationsAsync(days, organizationId, cancellationToken));

    [HttpPost("celebrations/wish")]
    public async Task<IActionResult> SendCelebrationWish([FromBody] SendCelebrationWishDto dto, CancellationToken cancellationToken) =>
        OkData(await dashboard.SendCelebrationWishAsync(dto, cancellationToken), "Wishes sent");

    [HttpGet("recent-activity")]
    public async Task<IActionResult> RecentActivity(
        [FromQuery] int take = 8,
        [FromQuery] Guid? organizationId = null,
        CancellationToken cancellationToken = default) =>
        OkData(await dashboard.GetRecentActivityAsync(take, organizationId, cancellationToken));

    [HttpGet("attendance-insights")]
    public async Task<IActionResult> AttendanceInsights(
        [FromQuery] Guid? organizationId = null,
        [FromQuery] Guid? departmentId = null,
        [FromQuery] Guid? locationId = null,
        [FromQuery] DateOnly? startDate = null,
        [FromQuery] DateOnly? endDate = null,
        [FromQuery] string? search = null,
        [FromQuery] string? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        OkData(await attendanceInsights.GetBundleAsync(
            new AttendanceInsightsFilter
            {
                OrganizationId = organizationId,
                DepartmentId = departmentId,
                LocationId = locationId,
                StartDate = startDate,
                EndDate = endDate,
                Search = search,
                Status = status,
                Page = page,
                PageSize = pageSize,
            },
            cancellationToken));

    [HttpGet("attendance-insights/summary")]
    public async Task<IActionResult> AttendanceInsightsSummary(
        [FromQuery] Guid? organizationId = null,
        [FromQuery] Guid? departmentId = null,
        [FromQuery] Guid? locationId = null,
        [FromQuery] DateOnly? startDate = null,
        [FromQuery] DateOnly? endDate = null,
        CancellationToken cancellationToken = default) =>
        OkData(await attendanceInsights.GetDashboardSummaryAsync(
            new AttendanceInsightsFilter
            {
                OrganizationId = organizationId,
                DepartmentId = departmentId,
                LocationId = locationId,
                StartDate = startDate,
                EndDate = endDate,
            },
            cancellationToken));

    [HttpGet("attendance-insights/employees/{employeeId:guid}/history")]
    public async Task<IActionResult> AttendanceInsightEmployeeHistory(
        Guid employeeId,
        [FromQuery] Guid? organizationId = null,
        [FromQuery] Guid? departmentId = null,
        [FromQuery] Guid? locationId = null,
        [FromQuery] DateOnly? startDate = null,
        [FromQuery] DateOnly? endDate = null,
        CancellationToken cancellationToken = default) =>
        OkData(await attendanceInsights.GetEmployeeHistoryAsync(
            employeeId,
            new AttendanceInsightsFilter
            {
                OrganizationId = organizationId,
                DepartmentId = departmentId,
                LocationId = locationId,
                StartDate = startDate,
                EndDate = endDate,
                EmployeeId = employeeId,
            },
            cancellationToken));

    [HttpPost("attendance-insights/review")]
    public async Task<IActionResult> AttendanceInsightReview(
        [FromBody] AttendanceInsightReviewDto dto,
        CancellationToken cancellationToken) =>
        OkData(await MarkReviewAsync(dto, cancellationToken), "Review recorded");

    [HttpGet("attendance-insights/breaks")]
    public async Task<IActionResult> AttendanceInsightBreaks(
        [FromQuery] DateOnly? startDate = null,
        [FromQuery] DateOnly? endDate = null,
        [FromQuery] Guid? departmentId = null,
        [FromQuery] Guid? locationId = null,
        [FromQuery] Guid? shiftId = null,
        [FromQuery] Guid? employeeId = null,
        [FromQuery] string? breakName = null,
        [FromQuery] string? status = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var end = endDate ?? DateOnly.FromDateTime(DateTime.Today);
        var start = startDate ?? end.AddDays(-30);
        return OkData(await breaks.MonitorAsync(
            start, end, departmentId, locationId, shiftId, employeeId, breakName, status, search, page, pageSize, cancellationToken));
    }

    [HttpGet("attendance-insights/breaks/{summaryId:guid}")]
    public async Task<IActionResult> AttendanceInsightBreakDetail(Guid summaryId, CancellationToken cancellationToken) =>
        OkData(await breaks.GetMonitorDetailAsync(summaryId, cancellationToken));

    [HttpPost("attendance-insights/breaks/{summaryId:guid}/review")]
    public async Task<IActionResult> AttendanceInsightBreakReview(
        Guid summaryId,
        [FromBody] BreakReviewDto dto,
        CancellationToken cancellationToken) =>
        OkData(await breaks.ReviewAsync(summaryId, dto, cancellationToken), "Break review recorded.");

    async Task<object> MarkReviewAsync(AttendanceInsightReviewDto dto, CancellationToken cancellationToken)
    {
        await attendanceInsights.MarkReviewedAsync(dto, cancellationToken);
        return new { ok = true };
    }
}
