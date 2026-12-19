using Hrms.Controllers.Base;
using Hrms.Models.Team;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Team;

[Authorize]
[Route("api/v{version:apiVersion}/team/leave-approvals")]
public sealed class LeaveApprovalsController(ILeaveApprovalService approvals) : ApiControllerBase
{
    [HttpGet("lookups")]
    public async Task<IActionResult> Lookups(CancellationToken cancellationToken) =>
        OkData(await approvals.GetLookupsAsync(cancellationToken));

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] TeamLeaveApprovalFilterRequest request, CancellationToken cancellationToken) =>
        OkData(await approvals.GetBoardAsync(request, cancellationToken));

    [HttpPost("{id:guid}/approve")]
    public async Task<IActionResult> Approve(Guid id, [FromBody] TeamDecisionRequest? request, CancellationToken cancellationToken) =>
        OkData(await approvals.ApproveAsync(id, request ?? new TeamDecisionRequest(), cancellationToken), "Leave request approved.");

    [HttpPost("{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id, [FromBody] TeamDecisionRequest request, CancellationToken cancellationToken) =>
        OkData(await approvals.RejectAsync(id, request, cancellationToken), "Leave request rejected.");
}
