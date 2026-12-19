using System.Text.Json;
using Hrms.Controllers.Base;
using Hrms.Platform.Auth;
using Hrms.Services.Implementation.Biometric;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Biometric;

[Route("api/v{version:apiVersion}/biometric")]
public sealed class BiometricController(IBiometricIngestService ingest) : ApiControllerBase
{
    /// <summary>Device-authenticated single punch.</summary>
    [HttpPost("punch")]
    [Authorize(AuthenticationSchemes = BiometricApiKeyAuthenticationHandler.SchemeName)]
    public async Task<IActionResult> Punch([FromBody] JsonElement body, CancellationToken cancellationToken)
    {
        var device = RequireDevice();
        BiometricPunchRequest dto;
        try
        {
            dto = BiometricPunchPayloadParser.ParseSingle(body, device.DeviceCode);
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message);
        }

        return OkData(await ingest.IngestAsync(dto, device, device.CompanyId, "Device Biometric", cancellationToken));
    }

    /// <summary>Device-authenticated bulk punches.</summary>
    [HttpPost("punches")]
    [Authorize(AuthenticationSchemes = BiometricApiKeyAuthenticationHandler.SchemeName)]
    public async Task<IActionResult> BulkPunch([FromBody] JsonElement body, CancellationToken cancellationToken)
    {
        var device = RequireDevice();
        List<BiometricPunchRequest> punches;
        try
        {
            punches = BiometricPunchPayloadParser.ParseBulk(body, device.DeviceCode);
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message);
        }

        if (punches.Count == 0) return Fail("At least one punch is required.");
        return OkData(await ingest.IngestBulkAsync(punches, device, device.CompanyId, "Device Biometric", cancellationToken));
    }

    /// <summary>
    /// Vendor / middleware direct ingest — no JWT or API key.
    /// Example: [{"empId":"ATM_BS084","checkOut":"2026-07-31 00:15:44"}]
    /// </summary>
    [HttpPost("vendor/punches")]
    [AllowAnonymous]
    public async Task<IActionResult> VendorDirectPunches([FromBody] JsonElement body, CancellationToken cancellationToken)
    {
        var companyId = await ingest.ResolveVendorCompanyIdAsync(cancellationToken);
        if (companyId is null)
            return Fail("Company is not configured for vendor biometric ingest. Set Biometric:VendorCompanyId in appsettings.");

        List<BiometricPunchRequest> punches;
        try
        {
            punches = BiometricPunchPayloadParser.ParseVendorDirectBulk(body, "VENDOR");
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message);
        }
        catch (JsonException ex)
        {
            return Fail($"Invalid JSON payload: {ex.Message}");
        }

        if (punches.Count == 0) return Fail("At least one punch is required.");
        return OkData(await ingest.IngestBulkAsync(punches, null, companyId.Value, "Vendor Biometric", cancellationToken));
    }

    BiometricDeviceAuthContext RequireDevice()
    {
        if (HttpContext.Items.TryGetValue(BiometricApiKeyAuthenticationHandler.DeviceContextItem, out var value)
            && value is BiometricDeviceAuthContext device)
            return device;
        throw new UnauthorizedAccessException("Biometric device context is missing.");
    }
}
