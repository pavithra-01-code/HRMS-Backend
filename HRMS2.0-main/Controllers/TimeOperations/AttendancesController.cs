using Hrms.Controllers.Base;
using Hrms.Models.TimeOperations;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.TimeOperations;

[Authorize]
[Route("api/v{version:apiVersion}/attendances")]
public sealed class AttendancesController(ITimeOperationsService timeOperations) : ApiControllerBase
{
    [HttpGet("access-context")]
    public async Task<IActionResult> AccessContext(CancellationToken cancellationToken) =>
        OkData(await timeOperations.GetAccessContextAsync(cancellationToken));

    [HttpGet("lookups")]
    public async Task<IActionResult> Lookups(CancellationToken cancellationToken) =>
        OkData(await timeOperations.GetLookupsAsync(cancellationToken));

    [HttpGet("dashboard/kpis")]
    public async Task<IActionResult> DashboardKpis(CancellationToken cancellationToken) =>
        OkData(await timeOperations.GetDashboardKpisAsync(cancellationToken));

    [HttpGet("filter")]
    public async Task<IActionResult> Filter([FromQuery] AttendanceHistoryFilterRequest request, CancellationToken cancellationToken) =>
        OkData(await timeOperations.SearchAttendanceAsync(request, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        OkData(await timeOperations.GetAttendanceAsync(id, cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] SaveAttendanceDto dto, CancellationToken cancellationToken) =>
        OkData(await timeOperations.CreateAttendanceAsync(dto, cancellationToken), "Attendance saved.");

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] SaveAttendanceDto dto, CancellationToken cancellationToken) =>
        OkData(await timeOperations.UpdateAttendanceAsync(id, dto, cancellationToken), "Attendance saved.");

    [HttpPost("{id:guid}/check-in")]
    public async Task<IActionResult> CheckIn(Guid id, CancellationToken cancellationToken) =>
        OkData(await timeOperations.CheckInAsync(id, cancellationToken), "Checked in.");

    [HttpPost("{id:guid}/check-out")]
    public async Task<IActionResult> CheckOut(Guid id, CancellationToken cancellationToken) =>
        OkData(await timeOperations.CheckOutAsync(id, cancellationToken), "Checked out.");
}
