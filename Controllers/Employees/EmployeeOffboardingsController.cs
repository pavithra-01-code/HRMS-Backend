using Hrms.Controllers.Base;
using Hrms.Models.Employees;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Employees;

[Authorize]
[Route("api/v{version:apiVersion}/employee-offboardings")]
public sealed class EmployeeOffboardingsController(IWorkforceOffboardingService offboardings) : ApiControllerBase
{
    [HttpGet("lookups")]
    public async Task<IActionResult> Lookups(CancellationToken cancellationToken) =>
        OkData(await offboardings.GetLookupsAsync(cancellationToken));

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] WorkforceLifecycleFilterRequest request, CancellationToken cancellationToken) =>
        OkData(await offboardings.GetBoardAsync(request, cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Initiate([FromBody] InitiateOffboardingDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.InitiateAsync(dto, cancellationToken), "Offboarding initiated.");
}
