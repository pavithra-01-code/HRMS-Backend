using Hrms.Controllers.Base;
using Hrms.Models.Ems;
using Hrms.Services.Implementation.Ems;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Ems;

public sealed class EmsController(IEmsTrackingService ems) : ApiControllerBase
{
    [HttpGet("menu")]
    public Task<IActionResult> Menu(CancellationToken cancellationToken) =>
        Run(() => ems.GetMenuAsync(cancellationToken));

    [HttpGet("board")]
    public Task<IActionResult> Board(
        [FromQuery] string scope,
        [FromQuery] DateOnly date,
        [FromQuery] int offsetMinutes,
        CancellationToken cancellationToken) =>
        Run(() => ems.GetBoardAsync(scope, date, offsetMinutes, cancellationToken));

    [HttpGet("timeline")]
    public Task<IActionResult> Timeline(
        [FromQuery] string scope,
        [FromQuery] DateOnly date,
        [FromQuery] int offsetMinutes,
        [FromQuery] Guid employeeId,
        CancellationToken cancellationToken) =>
        Run(() => ems.GetTimelineAsync(scope, date, offsetMinutes, employeeId, cancellationToken));

    [HttpGet("screenshots")]
    public Task<IActionResult> Screenshots(
        [FromQuery] string scope,
        [FromQuery] DateOnly date,
        [FromQuery] int offsetMinutes,
        [FromQuery] Guid? employeeId,
        CancellationToken cancellationToken) =>
        Run(() => ems.GetScreenshotsAsync(scope, date, offsetMinutes, employeeId, cancellationToken));

    [HttpGet("screenshots/{id:guid}")]
    public Task<IActionResult> OpenScreenshot(Guid id, CancellationToken cancellationToken) =>
        Run(() => ems.OpenScreenshotAsync(id, cancellationToken));

    [HttpGet("screenshots/{id:guid}/image")]
    public async Task<IActionResult> ScreenshotImage(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var file = await ems.OpenScreenshotFileAsync(id, cancellationToken);
            if (file is null)
                return NotFound();
            return PhysicalFile(file.FullPath, file.ContentType);
        }
        catch (EmsAccessException ex)
        {
            return Fail(ex.Message, StatusCodes.Status403Forbidden);
        }
    }

    [HttpGet("devices")]
    public Task<IActionResult> Devices(CancellationToken cancellationToken) =>
        Run(() => ems.GetDevicesAsync(cancellationToken));

    [HttpPatch("devices/{id:guid}")]
    public Task<IActionResult> UpdateDevice(Guid id, [FromBody] EmsDeviceUpdateDto request, CancellationToken cancellationToken) =>
        Run(() => ems.UpdateDeviceAsync(id, request, cancellationToken));

    [HttpGet("settings")]
    public Task<IActionResult> Settings(CancellationToken cancellationToken) =>
        Run(() => ems.GetSettingsAsync(cancellationToken));

    [HttpPut("settings")]
    public Task<IActionResult> SaveSettings([FromBody] EmsSettingsDto request, CancellationToken cancellationToken) =>
        Run(() => ems.SaveSettingsAsync(request, cancellationToken));

    [HttpPost("settings/rotate-key")]
    public Task<IActionResult> RotateKey(CancellationToken cancellationToken) =>
        Run(() => ems.RotateEnrollmentKeyAsync(cancellationToken));

    [AllowAnonymous]
    [HttpGet("agent/config")]
    public Task<IActionResult> AgentConfig(CancellationToken cancellationToken) =>
        Ingest(() => ems.GetAgentConfigAsync(EnrollmentKey(), cancellationToken));

    [AllowAnonymous]
    [HttpPost("ingest/heartbeat")]
    public Task<IActionResult> Heartbeat([FromBody] EmsHeartbeatRequest request, CancellationToken cancellationToken) =>
        Ingest(() => ems.IngestHeartbeatAsync(EnrollmentKey(), request, cancellationToken));

    [AllowAnonymous]
    [HttpPost("ingest/activity")]
    public Task<IActionResult> Activity([FromBody] EmsActivityIngestRequest request, CancellationToken cancellationToken) =>
        Ingest(() => ems.IngestActivityAsync(EnrollmentKey(), request, cancellationToken));

    [AllowAnonymous]
    [HttpPost("ingest/screenshot")]
    public Task<IActionResult> Screenshot([FromBody] EmsScreenshotIngestRequest request, CancellationToken cancellationToken) =>
        Ingest(() => ems.IngestScreenshotAsync(EnrollmentKey(), request, cancellationToken));

    string EnrollmentKey() =>
        Request.Headers.TryGetValue("X-Ems-Enrollment-Key", out var value) ? value.ToString() : "";

    async Task<IActionResult> Run<T>(Func<Task<T>> call)
    {
        try
        {
            return OkData(await call());
        }
        catch (EmsAccessException ex)
        {
            return Fail(ex.Message, StatusCodes.Status403Forbidden);
        }
    }

    async Task<IActionResult> Ingest<T>(Func<Task<T>> call)
    {
        try
        {
            return OkData(await call());
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message);
        }
    }
}
