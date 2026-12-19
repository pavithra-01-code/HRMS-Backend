using Hrms.Controllers.Base;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Payroll;

[Authorize]
[Route("api/v{version:apiVersion}/payroll-dashboard")]
public sealed class PayrollDashboardController(IPeoplePayrollService payroll) : ApiControllerBase
{
    [HttpGet("access-context")]
    public async Task<IActionResult> Access(CancellationToken cancellationToken) =>
        OkData(await payroll.GetAccessContextAsync(cancellationToken));

    [HttpGet]
    public async Task<IActionResult> Dashboard(CancellationToken cancellationToken) =>
        OkData(await payroll.GetDashboardAsync(cancellationToken));

    [HttpPost("lock")]
    public async Task<IActionResult> Lock(CancellationToken cancellationToken)
    {
        await payroll.LockPayrollAsync(cancellationToken);
        return OkData(true, "Payroll locked.");
    }
}
