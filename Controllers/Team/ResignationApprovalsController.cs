using Hrms.Controllers.Base;
using Hrms.Models.Team;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Team;

[Authorize]
[Route("api/v{version:apiVersion}/team/resignation-approvals")]
public sealed class ResignationApprovalsController(IResignationApprovalService approvals) : ApiControllerBase
{
    [HttpGet("lookups")]
    public async Task<IActionResult> Lookups(CancellationToken cancellationToken) =>
        OkData(await approvals.GetLookupsAsync(cancellationToken));

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] TeamResignationApprovalFilterRequest request, CancellationToken cancellationToken) =>
        OkData(await approvals.GetQueueAsync(request, cancellationToken));

    [HttpPost("{id:guid}/manager-approve")]
    public async Task<IActionResult> ManagerApprove(Guid id, [FromBody] TeamDecisionRequest? request, CancellationToken cancellationToken) =>
        OkData(await approvals.ManagerApproveAsync(id, request ?? new TeamDecisionRequest(), cancellationToken), "Resignation approved by manager.");

    [HttpPost("{id:guid}/manager-reject")]
    public async Task<IActionResult> ManagerReject(Guid id, [FromBody] TeamDecisionRequest request, CancellationToken cancellationToken) =>
        OkData(await approvals.ManagerRejectAsync(id, request, cancellationToken), "Resignation rejected.");

    [HttpPost("{id:guid}/dept-head-approve")]
    public async Task<IActionResult> DeptHeadApprove(Guid id, [FromBody] TeamDecisionRequest? request, CancellationToken cancellationToken) =>
        OkData(await approvals.DeptHeadApproveAsync(id, request ?? new TeamDecisionRequest(), cancellationToken), "Resignation approved by department head.");

    [HttpPost("{id:guid}/dept-head-reject")]
    public async Task<IActionResult> DeptHeadReject(Guid id, [FromBody] TeamDecisionRequest request, CancellationToken cancellationToken) =>
        OkData(await approvals.DeptHeadRejectAsync(id, request, cancellationToken), "Resignation rejected by department head.");

    [HttpPost("{id:guid}/hr-approve")]
    public async Task<IActionResult> HrApprove(Guid id, [FromBody] TeamDecisionRequest? request, CancellationToken cancellationToken) =>
        OkData(await approvals.HrApproveAsync(id, request ?? new TeamDecisionRequest(), cancellationToken), "Resignation approved by HR.");

    [HttpPost("{id:guid}/hr-reject")]
    public async Task<IActionResult> HrReject(Guid id, [FromBody] TeamDecisionRequest request, CancellationToken cancellationToken) =>
        OkData(await approvals.HrRejectAsync(id, request, cancellationToken), "Resignation rejected.");

    [HttpPost("{id:guid}/return-for-correction")]
    public async Task<IActionResult> ReturnForCorrection(
        Guid id,
        [FromQuery] string role,
        [FromBody] TeamDecisionRequest request,
        CancellationToken cancellationToken) =>
        OkData(await approvals.ReturnForCorrectionAsync(id, role, request, cancellationToken), "Returned for correction.");
}
