using Hrms.Controllers.Base;
using Hrms.Models.Ems;
using Hrms.Services.Implementation.Ems;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Ems;

/// <summary>Employee self-service EMS Agent APIs (authenticated employee only).</summary>
[Route("api/v{version:apiVersion}/ems-bridge/me/agent")]
public sealed class EmsMyAgentController(IEmsBridgeService bridge) : ApiControllerBase
{
    [HttpGet]
    public Task<IActionResult> Overview(CancellationToken cancellationToken) =>
        Run(() => bridge.GetMyAgentOverviewAsync(cancellationToken));

    [HttpGet("devices")]
    public Task<IActionResult> Devices(CancellationToken cancellationToken) =>
        Run(() => bridge.GetMyAgentDevicesAsync(cancellationToken));

    [HttpGet("status")]
    public Task<IActionResult> Status(CancellationToken cancellationToken) =>
        Run(() => bridge.GetMyAgentOverviewAsync(cancellationToken));

    [HttpGet("enrollment")]
    public Task<IActionResult> Enrollment(CancellationToken cancellationToken) =>
        Run(async () =>
        {
            var overview = await bridge.GetMyAgentOverviewAsync(cancellationToken);
            return overview.Enrollment;
        });

    [HttpPost("enrollment-ticket")]
    public Task<IActionResult> EnrollmentTicket(
        [FromBody] EmsBridgeEnrollmentTicketRequest? request,
        CancellationToken cancellationToken) =>
        Run(() => bridge.MintEnrollmentTicketAsync(
            new EmsBridgeEnrollmentTicketRequest(null, request?.TtlMinutes),
            cancellationToken));

    [HttpGet("download")]
    public async Task<IActionResult> Download(CancellationToken cancellationToken)
    {
        try
        {
            var file = await bridge.GetAgentDownloadAsync(cancellationToken);
            return PhysicalFile(file.FullPath, file.ContentType, file.FileName);
        }
        catch (EmsBridgeDisabledException ex)
        {
            return Fail(ex.Message, StatusCodes.Status503ServiceUnavailable);
        }
        catch (EmsBridgeAccessException ex)
        {
            return Fail(ex.Message, StatusCodes.Status403Forbidden);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
        catch (EmsMasterHttpException ex)
        {
            return Fail(ex.Message, ex.StatusCode >= 400 ? ex.StatusCode : StatusCodes.Status502BadGateway);
        }
    }

    async Task<IActionResult> Run<T>(Func<Task<T>> call)
    {
        try
        {
            return OkData(await call());
        }
        catch (EmsBridgeDisabledException ex)
        {
            return Fail(ex.Message, StatusCodes.Status503ServiceUnavailable);
        }
        catch (EmsBridgeAccessException ex)
        {
            return Fail(ex.Message, StatusCodes.Status403Forbidden);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
        catch (EmsMasterHttpException ex)
        {
            return Fail(ex.Message, ex.StatusCode >= 400 ? ex.StatusCode : StatusCodes.Status502BadGateway);
        }
    }
}
