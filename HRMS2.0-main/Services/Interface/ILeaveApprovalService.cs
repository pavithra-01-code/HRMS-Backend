using Hrms.Models.Team;

namespace Hrms.Services.Interface;

public interface ILeaveApprovalService
{
    Task<TeamLeaveApprovalLookupsDto> GetLookupsAsync(CancellationToken cancellationToken);
    Task<TeamLeaveApprovalBoardDto> GetBoardAsync(TeamLeaveApprovalFilterRequest request, CancellationToken cancellationToken);
    Task<TeamLeaveApprovalRowDto> ApproveAsync(Guid id, TeamDecisionRequest request, CancellationToken cancellationToken);
    Task<TeamLeaveApprovalRowDto> RejectAsync(Guid id, TeamDecisionRequest request, CancellationToken cancellationToken);
}
