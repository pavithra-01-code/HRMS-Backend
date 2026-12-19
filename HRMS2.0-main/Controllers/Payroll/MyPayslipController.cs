using Hrms.Controllers.Base;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Payroll;

[Authorize]
[Route("api/v{version:apiVersion}/me/payslips")]
public sealed class MyPayslipController(IMyPayslipService payslips) : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int year, CancellationToken cancellationToken) =>
        OkData(await payslips.GetAsync(year == 0 ? DateTime.Today.Year : year, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Detail(Guid id, CancellationToken cancellationToken) =>
        OkData(await payslips.GetDetailAsync(id, cancellationToken));

    [HttpGet("{id:guid}/file")]
    public async Task<IActionResult> Download(Guid id, CancellationToken cancellationToken)
    {
        var file = await payslips.DownloadAsync(id, cancellationToken);
        return File(file.Content, file.ContentType, file.FileName);
    }
}
