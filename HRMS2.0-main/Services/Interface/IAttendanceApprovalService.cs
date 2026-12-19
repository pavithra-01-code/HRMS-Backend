using Hrms.Models.Team;

namespace Hrms.Services.Interface;

public interface IAttendanceApprovalService
{
    Task<IReadOnlyList<TeamAttendanceApprovalRowDto>> GetQueueAsync(TeamAttendanceApprovalFilterRequest request, CancellationToken cancellationToken);
    Task<TeamAttendanceApprovalRowDto> ApproveAsync(Guid id, TeamDecisionRequest request, CancellationToken cancellationToken);
    Task<TeamAttendanceApprovalRowDto> RejectAsync(Guid id, TeamDecisionRequest request, CancellationToken cancellationToken);
    Task<TeamAttendanceApprovalRowDto> VerifyAsync(Guid id, TeamDecisionRequest request, CancellationToken cancellationToken);
    Task<TeamBulkResultDto> ApproveAllAsync(TeamAttendanceApprovalFilterRequest request, CancellationToken cancellationToken);
    Task<TeamBulkResultDto> RejectAllAsync(TeamAttendanceApprovalFilterRequest request, TeamDecisionRequest decision, CancellationToken cancellationToken);
}
