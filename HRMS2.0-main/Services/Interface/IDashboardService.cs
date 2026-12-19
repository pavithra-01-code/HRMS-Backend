using Hrms.Models.Dashboard;

namespace Hrms.Services.Interface;

public interface IDashboardService
{
    Task<DashboardWorkspaceDto> GetWorkspaceAsync(Guid? organizationId, CancellationToken cancellationToken);
    Task<IReadOnlyList<DashboardOrganizationOptionDto>> GetOrganizationsAsync(CancellationToken cancellationToken);
    Task<DashboardHeadcountTrendDto> GetHeadcountTrendAsync(WorkforceTrendFilter filter, CancellationToken cancellationToken);
    Task<DashboardAttendanceChartDto> GetAttendanceChartAsync(int days, Guid? organizationId, CancellationToken cancellationToken);
    Task<DashboardLeaveTrendChartDto> GetLeaveTrendChartAsync(int months, Guid? organizationId, CancellationToken cancellationToken);
    Task<DashboardPayrollTrendChartDto> GetPayrollTrendChartAsync(int months, CancellationToken cancellationToken);
    Task<DashboardRecruitmentFunnelChartDto> GetRecruitmentFunnelChartAsync(CancellationToken cancellationToken);
    Task<DashboardCelebrationsDto> GetCelebrationsAsync(int daysAhead, Guid? organizationId, CancellationToken cancellationToken);
    Task<CelebrationWishResultDto> SendCelebrationWishAsync(SendCelebrationWishDto dto, CancellationToken cancellationToken);
    Task<IReadOnlyList<DashboardActivityItemDto>> GetRecentActivityAsync(int take, Guid? organizationId, CancellationToken cancellationToken);
}
