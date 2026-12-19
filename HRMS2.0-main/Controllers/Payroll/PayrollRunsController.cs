using Hrms.Controllers.Base;
using Hrms.Models.Payroll;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Payroll;

[Authorize]
[Route("api/v{version:apiVersion}/payroll-runs")]
public sealed class PayrollRunsController(IPeoplePayrollService payroll) : ApiControllerBase
{
    [HttpGet("lookups")]
    public async Task<IActionResult> Lookups(CancellationToken cancellationToken) =>
        OkData(await payroll.GetLookupsAsync(cancellationToken));

    [HttpGet("dashboard/kpis")]
    public async Task<IActionResult> Kpis(CancellationToken cancellationToken) =>
        OkData(await payroll.GetRunKpisAsync(cancellationToken));

    [HttpGet("filter")]
    public async Task<IActionResult> Filter([FromQuery] PayrollRunFilterRequest request, CancellationToken cancellationToken) =>
        OkData(await payroll.SearchRunsAsync(request, cancellationToken));

    [HttpGet("desk")]
    public async Task<IActionResult> Desk(CancellationToken cancellationToken) =>
        OkData(await payroll.GetRunDeskAsync(cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        OkData(await payroll.GetRunAsync(id, cancellationToken));

    [HttpGet("{id:guid}/board")]
    public async Task<IActionResult> Board(Guid id, CancellationToken cancellationToken) =>
        OkData(await payroll.GetRunBoardAsync(id, cancellationToken));

    [HttpPut("{id:guid}/details")]
    public async Task<IActionResult> UpdateDetail(Guid id, [FromBody] SavePayrollDeskDetailDto dto, CancellationToken cancellationToken) =>
        OkData(await payroll.UpdateDeskDetailAsync(id, dto, cancellationToken), "Payroll details updated.");

    [HttpPost("{id:guid}/lines/{lineId:guid}/verification")]
    public async Task<IActionResult> VerifyLine(Guid id, Guid lineId, [FromBody] SavePayrollLineVerificationDto dto, CancellationToken cancellationToken) =>
        OkData(await payroll.SetLineVerificationAsync(id, lineId, dto, cancellationToken), "Verification saved.");

    [HttpPost("{id:guid}/lines/{lineId:guid}/attendance-review")]
    public async Task<IActionResult> AttendanceReview(Guid id, Guid lineId, [FromBody] SavePayrollAttendanceReviewDto dto, CancellationToken cancellationToken) =>
        OkData(await payroll.SetAttendanceReviewAsync(id, lineId, dto, cancellationToken), "Attendance review saved.");

    [HttpPost("{id:guid}/attendance-review/approve-all")]
    public async Task<IActionResult> ApproveAllAttendance(Guid id, CancellationToken cancellationToken) =>
        OkData(await payroll.ApproveAllAttendanceAsync(id, cancellationToken), "Attendance & LOP approved for eligible lines.");

    [HttpGet("{id:guid}/lines/{lineId:guid}/attendance")]
    public async Task<IActionResult> AttendanceDrilldown(Guid id, Guid lineId, CancellationToken cancellationToken) =>
        OkData(await payroll.GetAttendanceDrilldownAsync(id, lineId, cancellationToken));

    [HttpPost("{id:guid}/attendance/fetch")]
    public async Task<IActionResult> FetchAttendance(Guid id, CancellationToken cancellationToken) =>
        OkData(await payroll.FetchAttendanceAsync(id, cancellationToken), "Attendance fetched from Time & Attendance.");

    [HttpPost("{id:guid}/send-back")]
    public async Task<IActionResult> SendBack(Guid id, CancellationToken cancellationToken) =>
        OkData(await payroll.SendBackAsync(id, cancellationToken), "Payroll run sent back.");

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] SavePayrollRunDto dto, CancellationToken cancellationToken) =>
        OkData(await payroll.CreateRunAsync(dto, cancellationToken), "Payroll run saved.");

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] SavePayrollRunDto dto, CancellationToken cancellationToken) =>
        OkData(await payroll.UpdateRunAsync(id, dto, cancellationToken), "Payroll run saved.");

    [HttpPost("{id:guid}/process")]
    public async Task<IActionResult> Process(Guid id, CancellationToken cancellationToken) =>
        OkData(await payroll.ProcessRunAsync(id, cancellationToken), "Payroll processed.");

    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken) =>
        OkData(await payroll.CancelRunAsync(id, cancellationToken), "Payroll run cancelled.");

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await payroll.DeleteRunAsync(id, cancellationToken);
        return OkData(true, "Payroll run deleted.");
    }

    [HttpPost("{id:guid}/verify-hr")]
    public async Task<IActionResult> VerifyHr(Guid id, CancellationToken cancellationToken) =>
        OkData(await payroll.VerifyHrAsync(id, cancellationToken), "HR verified.");

    [HttpPost("{id:guid}/approve-finance")]
    public async Task<IActionResult> ApproveFinance(Guid id, CancellationToken cancellationToken) =>
        OkData(await payroll.ApproveFinanceAsync(id, cancellationToken), "Finance approved.");

    [HttpPost("{id:guid}/lock")]
    public async Task<IActionResult> Lock(Guid id, CancellationToken cancellationToken) =>
        OkData(await payroll.LockRunAsync(id, cancellationToken), "Payroll run locked.");

    [HttpPost("{id:guid}/release")]
    public async Task<IActionResult> Release(Guid id, CancellationToken cancellationToken) =>
        OkData(await payroll.ReleaseRunAsync(id, cancellationToken), "Payslips released.");

    [HttpGet("{id:guid}/dump")]
    public async Task<IActionResult> Dump(Guid id, CancellationToken cancellationToken)
    {
        var file = await payroll.ExportDumpAsync(id, cancellationToken);
        return File(file.Content, file.ContentType, file.FileName);
    }
}
