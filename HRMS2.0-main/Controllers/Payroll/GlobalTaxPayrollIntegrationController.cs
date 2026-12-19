#nullable enable
using Hrms.Controllers.Base;
using Hrms.Services.Implementation.Payroll.GlobalTax.Integration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Payroll;

/// <summary>
/// Phase I/J/K Global Tax payroll integration, parallel UAT, readiness and rollout.
/// Never modifies India TDS V1 or employee net pay in Preview/Parallel modes.
/// </summary>
[Authorize]
[Route("api/v{version:apiVersion}/payroll/global-tax/integration")]
public sealed class GlobalTaxPayrollIntegrationController(IPayrollTaxIntegrationService integration) : ApiControllerBase
{
    [HttpGet("readiness")]
    public async Task<IActionResult> Readiness([FromQuery] string countryCode, CancellationToken cancellationToken) =>
        OkData(await integration.EvaluateReadinessAsync(countryCode, cancellationToken));

    [HttpGet("monitoring")]
    public async Task<IActionResult> Monitoring(CancellationToken cancellationToken) =>
        OkData(await integration.GetMonitoringAsync(cancellationToken));

    [HttpGet("runs")]
    public async Task<IActionResult> ListRuns([FromQuery] int take = 50, CancellationToken cancellationToken = default) =>
        OkData(await integration.ListRunsAsync(take, cancellationToken));

    [HttpGet("runs/{publicId:guid}")]
    public async Task<IActionResult> GetRun(Guid publicId, CancellationToken cancellationToken)
    {
        var run = await integration.GetRunAsync(publicId, cancellationToken);
        return run is null ? Fail("Integration run was not found.", StatusCodes.Status404NotFound) : OkData(run);
    }

    [HttpGet("runs/{publicId:guid}/employees")]
    public async Task<IActionResult> RunEmployees(Guid publicId, CancellationToken cancellationToken) =>
        OkData(await integration.ListEmployeesAsync(publicId, cancellationToken));

    [HttpPost("runs")]
    public async Task<IActionResult> StartRun([FromBody] StartIntegrationRequest body, CancellationToken cancellationToken) =>
        OkData(await integration.StartIntegrationAsync(body, cancellationToken));

    [HttpGet("uat")]
    public async Task<IActionResult> ListUat([FromQuery] int take = 50, CancellationToken cancellationToken = default) =>
        OkData(await integration.ListUatSessionsAsync(take, cancellationToken));

    public sealed record CreateUatBody(Guid? PayrollRunPublicId, string CountryCode, string? TaxYear, string? Notes);

    [HttpPost("uat")]
    public async Task<IActionResult> CreateUat([FromBody] CreateUatBody body, CancellationToken cancellationToken) =>
        OkData(await integration.CreateUatSessionAsync(body.PayrollRunPublicId, body.CountryCode, body.TaxYear, body.Notes, cancellationToken));

    [HttpPost("uat/{publicId:guid}/start")]
    public async Task<IActionResult> StartUat(Guid publicId, CancellationToken cancellationToken) =>
        OkData(await integration.StartUatAsync(publicId, cancellationToken));

    public sealed record UatActionBody(string Action, string? Reason);

    [HttpPost("uat/{publicId:guid}/transition")]
    public async Task<IActionResult> TransitionUat(Guid publicId, [FromBody] UatActionBody body, CancellationToken cancellationToken) =>
        OkData(await integration.TransitionUatAsync(publicId, body.Action, body.Reason, cancellationToken));

    [HttpGet("activations")]
    public async Task<IActionResult> ListActivations(CancellationToken cancellationToken) =>
        OkData(await integration.ListActivationsAsync(cancellationToken));

    [HttpGet("activations/{countryCode}")]
    public async Task<IActionResult> GetActivation(string countryCode, CancellationToken cancellationToken) =>
        OkData(await integration.GetOrCreateActivationAsync(countryCode, cancellationToken));

    public sealed record RequestActivationBody(string CountryCode, string Mode, string Reason, DateOnly? EffectiveFrom);

    [HttpPost("activations/request")]
    public async Task<IActionResult> RequestActivation([FromBody] RequestActivationBody body, CancellationToken cancellationToken) =>
        OkData(await integration.RequestActivationAsync(body.CountryCode, body.Mode, body.Reason, body.EffectiveFrom, cancellationToken));

    public sealed record ActivationActionBody(string Action, string? Reason);

    [HttpPost("activations/{publicId:guid}/transition")]
    public async Task<IActionResult> TransitionActivation(Guid publicId, [FromBody] ActivationActionBody body, CancellationToken cancellationToken) =>
        OkData(await integration.TransitionActivationAsync(publicId, body.Action, body.Reason, cancellationToken));
}
