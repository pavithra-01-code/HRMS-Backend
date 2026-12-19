#nullable enable
using Hrms.Controllers.Base;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Payroll;

/// <summary>
/// Global Payroll Calculation Engine APIs (Phase 12).
/// Completely independent of India V1 SalaryCalculationEngine / PayrollCalculationCoordinator.
/// </summary>
[Authorize]
[Route("api/v{version:apiVersion}/global-payroll/calculations")]
public sealed class GlobalPayrollCalculationController(
    IGlobalPayrollCalculationCoordinator coordinator) : ApiControllerBase
{
    [HttpPost("preview")]
    public async Task<IActionResult> Preview(
        [FromBody] GlobalPayrollCalculationRequestDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(
                await coordinator.PreviewAsync(dto, cancellationToken),
                "Calculation preview completed.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Fail(ex.Message, StatusCodes.Status403Forbidden);
        }
    }

    [HttpPost("execute")]
    public async Task<IActionResult> Execute(
        [FromBody] GlobalPayrollCalculationRequestDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            return OkData(
                await coordinator.ExecuteAsync(dto, cancellationToken),
                "Calculation executed.");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message, StatusCodes.Status400BadRequest);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Fail(ex.Message, StatusCodes.Status403Forbidden);
        }
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            return OkData(await coordinator.GetAsync(id, cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Fail(ex.Message, StatusCodes.Status403Forbidden);
        }
    }

    [HttpGet("engine-version")]
    public IActionResult EngineVersion() =>
        OkData(new
        {
            engineVersion = GlobalPayrollCalculationEngineVersions.Current,
            moneyType = "System.Decimal",
            isolatedFromIndiaV1 = true,
        });
}
