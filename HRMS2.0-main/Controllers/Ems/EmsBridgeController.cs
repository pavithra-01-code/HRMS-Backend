using Hrms.Controllers.Base;
using Hrms.Models.Ems;
using Hrms.Services.Implementation.Ems;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Ems;

[Route("api/v{version:apiVersion}/ems-bridge")]
public sealed class EmsBridgeController(IEmsBridgeService bridge) : ApiControllerBase
{
    [HttpGet("dashboard")]
    public Task<IActionResult> Dashboard([FromQuery] DateOnly? date, CancellationToken cancellationToken) =>
        Run(() => bridge.GetDashboardAsync(date ?? DateOnly.FromDateTime(DateTime.UtcNow), cancellationToken));

    [HttpGet("employees")]
    public Task<IActionResult> Employees(
        [FromQuery] DateOnly? date,
        [FromQuery] string? department,
        [FromQuery] string? search,
        CancellationToken cancellationToken) =>
        Run(() => bridge.GetEmployeesAsync(date ?? DateOnly.FromDateTime(DateTime.UtcNow), department, search, cancellationToken));

    [HttpGet("employees/{publicId:guid}/activity")]
    public Task<IActionResult> Activity(Guid publicId, [FromQuery] DateOnly? date, CancellationToken cancellationToken) =>
        Run(() => bridge.GetEmployeeActivityAsync(publicId, date ?? DateOnly.FromDateTime(DateTime.UtcNow), cancellationToken));

    [HttpGet("employees/{publicId:guid}/applications")]
    public Task<IActionResult> Applications(Guid publicId, [FromQuery] DateOnly? date, CancellationToken cancellationToken) =>
        Run(() => bridge.GetEmployeeApplicationsAsync(publicId, date ?? DateOnly.FromDateTime(DateTime.UtcNow), cancellationToken));

    [HttpGet("employees/{publicId:guid}/websites")]
    public Task<IActionResult> Websites(Guid publicId, [FromQuery] DateOnly? date, CancellationToken cancellationToken) =>
        Run(() => bridge.GetEmployeeWebsitesAsync(publicId, date ?? DateOnly.FromDateTime(DateTime.UtcNow), cancellationToken));

    [HttpGet("usage")]
    public Task<IActionResult> Usage(
        [FromQuery] DateOnly? startDate,
        [FromQuery] DateOnly? endDate,
        [FromQuery] string? department,
        [FromQuery] string? search,
        [FromQuery] string? category,
        [FromQuery] string? device,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var from = startDate ?? today;
        var to = endDate ?? from;
        return Run(() => bridge.GetUsageAsync(from, to, department, search, category, device, cancellationToken));
    }

    [HttpGet("analytics")]
    public Task<IActionResult> Analytics(
        [FromQuery] string tab = "productivity",
        [FromQuery] DateOnly? startDate = null,
        [FromQuery] DateOnly? endDate = null,
        [FromQuery] string? department = null,
        [FromQuery] Guid? employeePublicId = null,
        [FromQuery] string? device = null,
        [FromQuery] string? search = null,
        CancellationToken cancellationToken = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var from = startDate ?? today;
        var to = endDate ?? from;
        return Run(() => bridge.GetAnalyticsAsync(
            tab,
            from,
            to,
            department,
            employeePublicId,
            device,
            search,
            cancellationToken));
    }

    [HttpGet("employees/{publicId:guid}/screenshots")]
    public Task<IActionResult> Screenshots(
        Guid publicId,
        [FromQuery] DateOnly? date,
        [FromQuery] int? hour,
        [FromQuery] bool allDay = false,
        CancellationToken cancellationToken = default) =>
        Run(() => bridge.GetEmployeeScreenshotsAsync(
            publicId,
            date ?? DateOnly.FromDateTime(DateTime.UtcNow),
            hour,
            allDay || hour is null,
            cancellationToken));

    [HttpGet("screenshots/{screenshotId:guid}/image")]
    public async Task<IActionResult> ScreenshotImage(
        Guid screenshotId,
        [FromQuery] Guid employeePublicId,
        CancellationToken cancellationToken)
    {
        try
        {
            if (employeePublicId == Guid.Empty)
                return Fail("employeePublicId is required.", StatusCodes.Status400BadRequest);
            var file = await bridge.GetScreenshotImageAsync(screenshotId, employeePublicId, cancellationToken);
            return File(file.Bytes, file.ContentType);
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

    [HttpGet("devices")]
    public Task<IActionResult> Devices(CancellationToken cancellationToken) =>
        Run(() => bridge.GetDevicesAsync(cancellationToken));

    [HttpGet("devices/{id:int}")]
    public Task<IActionResult> Device(int id, CancellationToken cancellationToken) =>
        Run(async () =>
        {
            var device = await bridge.GetDeviceAsync(id, cancellationToken);
            return device is null
                ? throw new KeyNotFoundException("Device was not found.")
                : device;
        });

    [HttpPost("devices/{id:int}/revoke")]
    public Task<IActionResult> RevokeDevice(int id, CancellationToken cancellationToken) =>
        RunVoid(() => bridge.RevokeDeviceAsync(id, cancellationToken));

    [HttpGet("reports/{reportName}")]
    public async Task<IActionResult> Report(string reportName, CancellationToken cancellationToken)
    {
        try
        {
            var query = Request.Query.ToDictionary(
                pair => pair.Key,
                pair => pair.Value.Count == 0 ? null : pair.Value.ToString(),
                StringComparer.OrdinalIgnoreCase);
            var payload = await bridge.GetReportAsync(reportName, query, cancellationToken);
            if (payload.ContentType.Contains("spreadsheet", StringComparison.OrdinalIgnoreCase)
                || payload.ContentType.Contains("excel", StringComparison.OrdinalIgnoreCase)
                || string.Equals(Request.Query["format"], "excel", StringComparison.OrdinalIgnoreCase))
            {
                return File(payload.Body, payload.ContentType, payload.FileName ?? $"{reportName}.xlsx");
            }

            return File(payload.Body, payload.ContentType);
        }
        catch (EmsBridgeDisabledException ex)
        {
            return Fail(ex.Message, StatusCodes.Status503ServiceUnavailable);
        }
        catch (EmsBridgeAccessException ex)
        {
            return Fail(ex.Message, StatusCodes.Status403Forbidden);
        }
        catch (EmsMasterHttpException ex)
        {
            return Fail(ex.Message, ex.StatusCode >= 400 ? ex.StatusCode : StatusCodes.Status502BadGateway);
        }
    }

    [HttpGet("settings/health")]
    public Task<IActionResult> SettingsHealth(CancellationToken cancellationToken) =>
        Run(() => bridge.GetSettingsHealthAsync(cancellationToken));

    [HttpPost("settings/test-connection")]
    public Task<IActionResult> TestConnection(CancellationToken cancellationToken) =>
        Run(() => bridge.TestConnectionAsync(cancellationToken));

    [HttpPost("enrollment-tickets")]
    public Task<IActionResult> EnrollmentTickets(
        [FromBody] EmsBridgeEnrollmentTicketRequest? request,
        CancellationToken cancellationToken) =>
        Run(() => bridge.MintEnrollmentTicketAsync(request ?? new EmsBridgeEnrollmentTicketRequest(null, null), cancellationToken));

    [HttpGet("enrollment-status")]
    public Task<IActionResult> EnrollmentStatus(CancellationToken cancellationToken) =>
        Run(() => bridge.GetEnrollmentStatusAsync(null, cancellationToken));

    [HttpGet("enrollment-status/{employeePublicId:guid}")]
    public Task<IActionResult> EnrollmentStatusForEmployee(Guid employeePublicId, CancellationToken cancellationToken) =>
        Run(() => bridge.GetEnrollmentStatusAsync(employeePublicId, cancellationToken));

    [HttpGet("agent/download")]
    public async Task<IActionResult> AgentDownload(CancellationToken cancellationToken)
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

    async Task<IActionResult> RunVoid(Func<Task> call)
    {
        try
        {
            await call();
            return OkData(new { success = true });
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