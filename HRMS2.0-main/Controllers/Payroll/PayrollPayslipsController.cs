using Hrms.Controllers.Base;
using Hrms.Models.Payroll;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Payroll;

[Authorize]
[Route("api/v{version:apiVersion}/payroll-payslips")]
public sealed class PayrollPayslipsController(IPeoplePayrollService payroll) : ApiControllerBase
{
    [HttpGet("filter")]
    public async Task<IActionResult> Filter([FromQuery] PayslipAdminFilterRequest request, CancellationToken cancellationToken) =>
        OkData(await payroll.SearchPayslipsAsync(request, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Detail(Guid id, CancellationToken cancellationToken) =>
        OkData(await payroll.GetPayslipDetailAsync(id, cancellationToken));

    [HttpGet("{id:guid}/file")]
    public async Task<IActionResult> Download(Guid id, CancellationToken cancellationToken)
    {
        var file = await payroll.DownloadPayslipAsync(id, cancellationToken);
        return File(file.Content, file.ContentType, file.FileName);
    }
}
