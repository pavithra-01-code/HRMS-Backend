using Hrms.Controllers.Base;
using Hrms.Models.Payroll;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Payroll;

[Authorize]
[Route("api/v{version:apiVersion}/payroll-oversight")]
public sealed class PayrollOversightController(IPeoplePayrollService payroll) : ApiControllerBase
{
    [HttpGet("lookups")]
    public async Task<IActionResult> Lookups(CancellationToken cancellationToken) =>
        OkData(await payroll.GetOversightLookupsAsync(cancellationToken));

    [HttpGet("audit/filter")]
    public async Task<IActionResult> Audit([FromQuery] PayrollAuditFilterRequest request, CancellationToken cancellationToken) =>
        OkData(await payroll.SearchAuditAsync(request, cancellationToken));

    [HttpGet("reports/monthly")]
    public async Task<IActionResult> Monthly([FromQuery] int? year, [FromQuery] int? month, CancellationToken cancellationToken) =>
        OkData(await payroll.GetMonthlySummaryAsync(year, month, cancellationToken));

    [HttpGet("reports/pack")]
    public async Task<IActionResult> Pack([FromQuery] int? year, [FromQuery] int? month, [FromQuery] Guid? departmentId, [FromQuery] string? payGroup, CancellationToken cancellationToken) =>
        OkData(await payroll.GetReportPackAsync(year, month, departmentId, payGroup, cancellationToken));

    [HttpGet("reports/dump")]
    public async Task<IActionResult> Dump([FromQuery] PayrollDumpFilter filter, CancellationToken cancellationToken)
    {
        var file = await payroll.ExportFilteredDumpAsync(filter, cancellationToken);
        return File(file.Content, file.ContentType, file.FileName);
    }
}
