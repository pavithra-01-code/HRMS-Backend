using Hrms.Models.Team;

namespace Hrms.Services.Interface;

public interface IResignationApprovalService
{
    Task<TeamResignationLookupsDto> GetLookupsAsync(CancellationToken cancellationToken);
    Task<TeamResignationBoardDto> GetQueueAsync(TeamResignationApprovalFilterRequest request, CancellationToken cancellationToken);
    Task<TeamResignationApprovalRowDto> ManagerApproveAsync(Guid id, TeamDecisionRequest request, CancellationToken cancellationToken);
    Task<TeamResignationApprovalRowDto> ManagerRejectAsync(Guid id, TeamDecisionRequest request, CancellationToken cancellationToken);
    Task<TeamResignationApprovalRowDto> DeptHeadApproveAsync(Guid id, TeamDecisionRequest request, CancellationToken cancellationToken);
    Task<TeamResignationApprovalRowDto> DeptHeadRejectAsync(Guid id, TeamDecisionRequest request, CancellationToken cancellationToken);
    Task<TeamResignationApprovalRowDto> HrApproveAsync(Guid id, TeamDecisionRequest request, CancellationToken cancellationToken);
    Task<TeamResignationApprovalRowDto> HrRejectAsync(Guid id, TeamDecisionRequest request, CancellationToken cancellationToken);
    Task<TeamResignationApprovalRowDto> ReturnForCorrectionAsync(Guid id, string role, TeamDecisionRequest request, CancellationToken cancellationToken);
}
