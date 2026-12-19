using Hrms.Models.Leave;

namespace Hrms.Services.Interface;

public interface IMyLeaveService
{
    Task<MyLeaveSummaryDto> GetSummaryAsync(int year, CancellationToken cancellationToken);
    Task<IReadOnlyList<LeaveRequestDto>> GetRequestsAsync(int year, CancellationToken cancellationToken);
    Task<LeaveLookupsDto> GetLookupsAsync(CancellationToken cancellationToken);
    Task<LeaveRequestDto> SaveAsync(SaveLeaveRequestDto dto, CancellationToken cancellationToken);
    Task<LeaveRequestDto> CancelAsync(Guid id, CancellationToken cancellationToken);
}
