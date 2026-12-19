using Hrms.Controllers.Base;
using Hrms.Models.Employees;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Employees;

[Authorize]
[Route("api/v{version:apiVersion}/employee-onboardings")]
public sealed class EmployeeOnboardingsController(IWorkforceOnboardingService onboardings) : ApiControllerBase
{
    [HttpGet("lookups")]
    public async Task<IActionResult> Lookups(CancellationToken cancellationToken) =>
        OkData(await onboardings.GetLookupsAsync(cancellationToken));

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] WorkforceLifecycleFilterRequest request, CancellationToken cancellationToken) =>
        OkData(await onboardings.GetBoardAsync(request, cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Initiate([FromBody] InitiateOnboardingDto dto, CancellationToken cancellationToken) =>
        OkData(await onboardings.InitiateAsync(dto, cancellationToken), "Onboarding initiated.");

    [HttpPost("{id:guid}/complete")]
    public async Task<IActionResult> Complete(Guid id, CancellationToken cancellationToken) =>
        OkData(await onboardings.CompleteAsync(id, cancellationToken), "Onboarding completed.");

    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken) =>
        OkData(await onboardings.CancelAsync(id, cancellationToken), "Onboarding cancelled.");
}
