using Hrms.Controllers.Base;
using Hrms.Models.Team;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Team;

[Authorize]
[Route("api/v{version:apiVersion}/team/attendance-approvals")]
public sealed class AttendanceApprovalsController(IAttendanceApprovalService approvals) : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] TeamAttendanceApprovalFilterRequest request, CancellationToken cancellationToken) =>
        OkData(await approvals.GetQueueAsync(request, cancellationToken));

    [HttpPost("{id:guid}/approve")]
    public async Task<IActionResult> Approve(Guid id, [FromBody] TeamDecisionRequest? request, CancellationToken cancellationToken) =>
        OkData(await approvals.ApproveAsync(id, request ?? new TeamDecisionRequest(), cancellationToken), "Request approved.");

    [HttpPost("{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id, [FromBody] TeamDecisionRequest request, CancellationToken cancellationToken) =>
        OkData(await approvals.RejectAsync(id, request, cancellationToken), "Request rejected.");

    [HttpPost("{id:guid}/verify")]
    public async Task<IActionResult> Verify(Guid id, [FromBody] TeamDecisionRequest? request, CancellationToken cancellationToken) =>
        OkData(await approvals.VerifyAsync(id, request ?? new TeamDecisionRequest(), cancellationToken), "Request verified.");

    [HttpPost("approve-all")]
    public async Task<IActionResult> ApproveAll([FromQuery] TeamAttendanceApprovalFilterRequest request, CancellationToken cancellationToken) =>
        OkData(await approvals.ApproveAllAsync(request, cancellationToken), "Pending requests approved.");

    [HttpPost("reject-all")]
    public async Task<IActionResult> RejectAll([FromQuery] TeamAttendanceApprovalFilterRequest request, [FromBody] TeamDecisionRequest decision, CancellationToken cancellationToken) =>
        OkData(await approvals.RejectAllAsync(request, decision, cancellationToken), "Pending requests rejected.");
}
