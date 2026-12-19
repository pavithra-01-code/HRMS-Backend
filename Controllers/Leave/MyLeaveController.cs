using Hrms.Controllers.Base;
using Hrms.Models.Leave;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Leave;

[Authorize]
[Route("api/v{version:apiVersion}/me/leave")]
public sealed class MyLeaveController(IMyLeaveService leave) : ApiControllerBase
{
    [HttpGet("summary")]
    public async Task<IActionResult> Summary([FromQuery] int year, CancellationToken cancellationToken) =>
        OkData(await leave.GetSummaryAsync(year == 0 ? DateTime.Today.Year : year, cancellationToken));

    [HttpGet("requests")]
    public async Task<IActionResult> Requests([FromQuery] int year, CancellationToken cancellationToken) =>
        OkData(await leave.GetRequestsAsync(year == 0 ? DateTime.Today.Year : year, cancellationToken));

    [HttpGet("lookups")]
    public async Task<IActionResult> Lookups(CancellationToken cancellationToken) =>
        OkData(await leave.GetLookupsAsync(cancellationToken));

    [HttpPost("requests")]
    public async Task<IActionResult> Save([FromBody] SaveLeaveRequestDto dto, CancellationToken cancellationToken) =>
        OkData(await leave.SaveAsync(dto, cancellationToken), "Leave request submitted.");

    [HttpPost("requests/{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken) =>
        OkData(await leave.CancelAsync(id, cancellationToken), "Leave request cancelled.");
}
