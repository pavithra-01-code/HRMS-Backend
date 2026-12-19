using System.Security.Claims;
using Hrms.Options;
using Hrms.Platform.Auth;
using Hrms.Services.Implementation.Ems;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Hrms.Controllers.Ems;

/// <summary>
/// Native Windows-agent surface. Paths and JSON shapes match EMS Master so Ems.Client keeps working.
/// Responses are raw JSON (not ApiResponse wrappers).
/// </summary>
[ApiController]
[Route("api/v1/agent")]
public sealed class EmsAgentController(
    IEmsAgentIngestService ingest,
    Hrms.DBContext.HrmsDbContext db,
    IOptions<EmsAgentOptions> options,
    IConfiguration configuration) : ControllerBase
{
    readonly EmsAgentOptions _options = options.Value;

    [AllowAnonymous]
    [HttpPost("enroll/check-remap")]
    public async Task<IActionResult> CheckRemap([FromBody] CheckRemapBody body, CancellationToken cancellationToken)
    {
        if (!_options.IsNativeEnabled)
            return StatusCode(503, new { message = "Native EMS agent ingest is disabled. Set EmsAgent:IngestMode to Native or Dual." });

        var (deny, ticket) = await RequireEnrollmentAsync(cancellationToken);
        if (deny is not null) return deny;

        try
        {
            var result = await ingest.CheckRemapAsync(body.EmpCode ?? "", body.PrimaryMac ?? "", ticket, cancellationToken);
            return Ok(result);
        }
        catch (EmsAgentIngestException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [AllowAnonymous]
    [HttpPost("enroll")]
    public async Task<IActionResult> Enroll([FromBody] EnrollBody body, CancellationToken cancellationToken)
    {
        if (!_options.IsNativeEnabled)
            return StatusCode(503, new { message = "Native EMS agent ingest is disabled. Set EmsAgent:IngestMode to Native or Dual." });

        var (deny, ticket) = await RequireEnrollmentAsync(cancellationToken);
        if (deny is not null) return deny;

        try
        {
            var result = await ingest.EnrollAsync(
                new EmsAgentEnrollRequest(
                    body.FullName ?? "",
                    body.EmpCode ?? "",
                    body.Location ?? "",
                    body.BlurScreenshots,
                    body.MachineName ?? "",
                    body.OsVersion ?? "",
                    body.AgentVersion ?? "",
                    body.LocalIpAddress,
                    body.MacAddresses ?? [],
                    body.ConfirmRemap),
                ticket,
                ClientIp(),
                cancellationToken);
            return Ok(result);
        }
        catch (EmsAgentIngestException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    /// <summary>Legacy silent register. Ticket-bound only — never creates HRMS employees.</summary>
    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterBody body, CancellationToken cancellationToken)
    {
        if (!_options.IsNativeEnabled)
            return StatusCode(503, new { message = "Native EMS agent ingest is disabled." });

        var (deny, ticket) = await RequireEnrollmentAsync(cancellationToken);
        if (deny is not null) return deny;
        if (ticket is null)
            return Unauthorized(new { message = "Enrollment ticket is required for register on HRMS." });

        try
        {
            var result = await ingest.EnrollAsync(
                new EmsAgentEnrollRequest(
                    ticket.FullName,
                    ticket.EmployeeCode,
                    ticket.Location ?? "",
                    BlurScreenshots: true,
                    body.MachineName ?? "",
                    body.OsVersion ?? "",
                    body.AgentVersion ?? "",
                    body.LocalIpAddress,
                    MacAddresses: string.IsNullOrWhiteSpace(body.MacAddress)
                        ? []
                        : [body.MacAddress],
                    ConfirmRemap: true),
                ticket,
                ClientIp(),
                cancellationToken);
            return Ok(result);
        }
        catch (EmsAgentIngestException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [Authorize(AuthenticationSchemes = EmsDeviceApiKeyAuthenticationHandler.SchemeName)]
    [HttpPost("heartbeat")]
    public async Task<IActionResult> Heartbeat([FromBody] HeartbeatBody? body, CancellationToken cancellationToken)
    {
        if (!_options.IsNativeEnabled)
            return StatusCode(503, new { message = "Native EMS agent ingest is disabled." });

        var deviceId = GetDeviceId();
        if (deviceId is null) return Forbid();

        try
        {
            var result = await ingest.HeartbeatAsync(
                deviceId.Value,
                body?.LocalIpAddress,
                body?.AgentVersion,
                body?.SessionState,
                ClientIp(),
                CancellationToken.None);
            return result is null ? NotFound(new { message = "Device not found." }) : Ok(result);
        }
        catch (OperationCanceledException)
        {
            return StatusCode(StatusCodes.Status499ClientClosedRequest, new { ok = false, cancelled = true });
        }
    }

    [Authorize(AuthenticationSchemes = EmsDeviceApiKeyAuthenticationHandler.SchemeName)]
    [HttpPost("activity")]
    public async Task<IActionResult> Activity([FromBody] EmsAgentActivityRequest dto, CancellationToken cancellationToken)
    {
        if (!_options.IsNativeEnabled)
            return StatusCode(503, new { message = "Native EMS agent ingest is disabled." });

        var deviceId = GetDeviceId();
        if (deviceId is null) return Forbid();

        try
        {
            // Ignore RequestAborted: agents drop connections often; ClientRecordId makes retries safe.
            return Ok(await ingest.PushActivityAsync(deviceId.Value, dto, ClientIp(), CancellationToken.None));
        }
        catch (EmsAgentIngestException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
        catch (OperationCanceledException)
        {
            return StatusCode(StatusCodes.Status499ClientClosedRequest, new { received = false, cancelled = true });
        }
    }

    [Authorize(AuthenticationSchemes = EmsDeviceApiKeyAuthenticationHandler.SchemeName)]
    [HttpPost("activity/batch")]
    public async Task<IActionResult> ActivityBatch([FromBody] List<EmsAgentActivityRequest> items, CancellationToken cancellationToken)
    {
        if (!_options.IsNativeEnabled)
            return StatusCode(503, new { message = "Native EMS agent ingest is disabled." });

        var deviceId = GetDeviceId();
        if (deviceId is null) return Forbid();

        try
        {
            return Ok(await ingest.PushActivityBatchAsync(deviceId.Value, items ?? [], ClientIp(), CancellationToken.None));
        }
        catch (EmsAgentIngestException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
        catch (TimeoutException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = "Database timed out while ingesting activity." });
        }
        catch (OperationCanceledException)
        {
            return StatusCode(StatusCodes.Status499ClientClosedRequest, new { receivedCount = 0, cancelled = true });
        }
    }

    [Authorize(AuthenticationSchemes = EmsDeviceApiKeyAuthenticationHandler.SchemeName)]
    [HttpPost("screenshot/json")]
    [RequestSizeLimit(4_000_000)]
    public async Task<IActionResult> ScreenshotJson([FromBody] ScreenshotJsonBody body, CancellationToken cancellationToken)
    {
        if (!_options.IsNativeEnabled)
            return StatusCode(503, new { message = "Native EMS agent ingest is disabled." });

        var deviceId = GetDeviceId();
        if (deviceId is null) return Forbid();

        try
        {
            return Ok(await ingest.SaveScreenshotJsonAsync(
                deviceId.Value,
                new EmsAgentScreenshotJsonRequest(
                    body.DeviceId,
                    body.CapturedAtUtc,
                    body.ResolutionWidth,
                    body.ResolutionHeight,
                    body.IsOfflineBuffered,
                    body.ClientRecordId,
                    body.BlurApplied,
                    body.ImageBase64 ?? ""),
                CancellationToken.None));
        }
        catch (EmsAgentIngestException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (OperationCanceledException)
        {
            return StatusCode(StatusCodes.Status499ClientClosedRequest, new { saved = false, cancelled = true });
        }
    }

    async Task<(IActionResult? Deny, Entities.EmsEnrollmentTicket? Ticket)> RequireEnrollmentAsync(CancellationToken cancellationToken)
    {
        var hasTicket = Request.Headers.TryGetValue(EmsEnrollmentTicketHelper.TicketHeaderName, out var ticketValues)
            && !string.IsNullOrWhiteSpace(ticketValues);
        var hasLegacy = Request.Headers.TryGetValue(EmsEnrollmentTicketHelper.LegacyTokenHeaderName, out var legacyValues)
            && !string.IsNullOrWhiteSpace(legacyValues);

        if (hasTicket)
        {
            var ticket = await EmsEnrollmentTicketHelper.FindValidTicketAsync(db, ticketValues.ToString().Trim(), cancellationToken);
            if (ticket is null)
                return (Unauthorized(new { message = $"Missing or invalid {EmsEnrollmentTicketHelper.TicketHeaderName}." }), null);
            return (null, ticket);
        }

        if (hasLegacy)
        {
            if (!_options.AllowLegacyEnrollmentToken)
                return (Unauthorized(new { message = $"Legacy enrollment token is disabled. Use {EmsEnrollmentTicketHelper.TicketHeaderName}." }), null);

            var expected = _options.LegacyEnrollmentToken
                ?? configuration["Security:EnrollmentToken"];
            if (string.IsNullOrWhiteSpace(expected)
                || !string.Equals(legacyValues.ToString().Trim(), expected.Trim(), StringComparison.Ordinal))
                return (Unauthorized(new { message = $"Missing or invalid {EmsEnrollmentTicketHelper.LegacyTokenHeaderName}." }), null);

            return (null, null);
        }

        return (Unauthorized(new { message = $"Enrollment requires {EmsEnrollmentTicketHelper.TicketHeaderName}." }), null);
    }

    long? GetDeviceId()
    {
        var raw = User.FindFirstValue(EmsDeviceApiKeyAuthenticationHandler.DeviceIdClaim);
        return long.TryParse(raw, out var id) ? id : null;
    }

    string ClientIp() =>
        HttpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";

    public sealed class CheckRemapBody
    {
        public string? EmpCode { get; set; }
        public string? PrimaryMac { get; set; }
    }

    public sealed class EnrollBody
    {
        public string? FullName { get; set; }
        public string? EmpCode { get; set; }
        public string? Location { get; set; }
        public bool BlurScreenshots { get; set; } = true;
        public string? MachineName { get; set; }
        public string? OsVersion { get; set; }
        public string? AgentVersion { get; set; }
        public string? LocalIpAddress { get; set; }
        public List<string>? MacAddresses { get; set; }
        public bool ConfirmRemap { get; set; }
    }

    public sealed class RegisterBody
    {
        public string? MacAddress { get; set; }
        public string? LocalIpAddress { get; set; }
        public string? MachineName { get; set; }
        public string? OsVersion { get; set; }
        public string? AgentVersion { get; set; }
    }

    public sealed class HeartbeatBody
    {
        public string? LocalIpAddress { get; set; }
        public string? AgentVersion { get; set; }
        public string? SessionState { get; set; }
    }

    public sealed class ScreenshotJsonBody
    {
        public int DeviceId { get; set; }
        public DateTime CapturedAtUtc { get; set; }
        public short ResolutionWidth { get; set; }
        public short ResolutionHeight { get; set; }
        public bool IsOfflineBuffered { get; set; }
        public string? ClientRecordId { get; set; }
        public bool BlurApplied { get; set; }
        public string? ImageBase64 { get; set; }
    }
}
