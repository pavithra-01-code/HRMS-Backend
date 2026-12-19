using Hrms.Models.Common;
using Hrms.Models.TimeOperations;

namespace Hrms.Services.Interface;

public interface ITimeOperationsService
{
    Task<TimeOperationsAccessDto> GetAccessContextAsync(CancellationToken cancellationToken);
    Task<AttendanceLookupsDto> GetLookupsAsync(CancellationToken cancellationToken);
    Task<AttendanceKpiDto> GetDashboardKpisAsync(CancellationToken cancellationToken);
    Task<PagedResult<AttendanceHistoryDto>> SearchAttendanceAsync(AttendanceHistoryFilterRequest request, CancellationToken cancellationToken);
    Task<AttendanceHistoryDto> GetAttendanceAsync(Guid id, CancellationToken cancellationToken);
    Task<AttendanceHistoryDto> CreateAttendanceAsync(SaveAttendanceDto dto, CancellationToken cancellationToken);
    Task<AttendanceHistoryDto> UpdateAttendanceAsync(Guid id, SaveAttendanceDto dto, CancellationToken cancellationToken);
    Task<AttendanceHistoryDto> CheckInAsync(Guid id, CancellationToken cancellationToken);
    Task<AttendanceHistoryDto> CheckOutAsync(Guid id, CancellationToken cancellationToken);
    Task<PagedResult<LeaveBalanceListDto>> SearchLeaveBalancesAsync(LeaveBalanceFilterRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<LeaveBalanceListDto>> UpdateLeaveBalancesAsync(SaveEmployeeLeaveBalancesDto dto, CancellationToken cancellationToken);
}
