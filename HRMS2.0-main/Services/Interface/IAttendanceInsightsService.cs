using Hrms.Models.Dashboard;

namespace Hrms.Services.Interface;

public interface IAttendanceInsightsService
{
    Task<AttendanceInsightsBundleDto> GetBundleAsync(AttendanceInsightsFilter filter, CancellationToken cancellationToken);
    Task<AttendanceInsightsDashboardSummaryDto> GetDashboardSummaryAsync(AttendanceInsightsFilter filter, CancellationToken cancellationToken);
    Task<EmployeeAttendanceHistoryDto> GetEmployeeHistoryAsync(Guid employeeId, AttendanceInsightsFilter filter, CancellationToken cancellationToken);
    Task MarkReviewedAsync(AttendanceInsightReviewDto dto, CancellationToken cancellationToken);
}
