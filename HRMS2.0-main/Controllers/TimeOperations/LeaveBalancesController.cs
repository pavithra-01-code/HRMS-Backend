using Hrms.Controllers.Base;
using Hrms.Models.TimeOperations;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.TimeOperations;

[Authorize]
[Route("api/v{version:apiVersion}/leave-balances")]
public sealed class LeaveBalancesController(ITimeOperationsService timeOperations) : ApiControllerBase
{
    [HttpGet("lookups")]
    public async Task<IActionResult> Lookups(CancellationToken cancellationToken) =>
        OkData(await timeOperations.GetLookupsAsync(cancellationToken));

    [HttpGet("filter")]
    public async Task<IActionResult> Filter([FromQuery] LeaveBalanceFilterRequest request, CancellationToken cancellationToken) =>
        OkData(await timeOperations.SearchLeaveBalancesAsync(request, cancellationToken));

    [HttpPut]
    public async Task<IActionResult> Update([FromBody] SaveEmployeeLeaveBalancesDto dto, CancellationToken cancellationToken) =>
        OkData(await timeOperations.UpdateLeaveBalancesAsync(dto, cancellationToken), "Leave balances saved.");
}
