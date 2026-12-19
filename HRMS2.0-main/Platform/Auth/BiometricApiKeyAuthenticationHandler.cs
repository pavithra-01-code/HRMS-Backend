using System.Security.Claims;
using System.Text.Encodings.Web;
using Hrms.DBContext;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Hrms.Platform.Auth;

public sealed class BiometricApiKeyAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    HrmsDbContext db) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "BiometricApiKey";
    public const string DeviceCodeHeader = "X-Biometric-Device-Code";
    public const string ApiKeyHeader = "X-Biometric-Api-Key";
    public const string LegacyApiKeyHeader = "X-Api-Key";
    public const string LegacyDeviceCodeHeader = "X-Device-Code";
    public const string DeviceContextItem = "BiometricDeviceContext";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var deviceCode = Header(DeviceCodeHeader) ?? Header(LegacyDeviceCodeHeader);
        var apiKey = Header(ApiKeyHeader) ?? Header(LegacyApiKeyHeader);
        if (string.IsNullOrWhiteSpace(deviceCode) || string.IsNullOrWhiteSpace(apiKey))
            return AuthenticateResult.Fail("Biometric device credentials are required.");

        var device = await db.BiometricDevices.AsNoTracking()
            .FirstOrDefaultAsync(
                row => row.DeviceCode == deviceCode.Trim()
                    && !row.IsDeleted
                    && row.IsActive
                    && row.Status == "Active",
                Context.RequestAborted);
        if (device is null || string.IsNullOrWhiteSpace(device.ApiKeyHash) || device.ApiKeyHash == "unset")
            return AuthenticateResult.Fail("Invalid biometric device credentials.");

        if (!BCrypt.Net.BCrypt.Verify(apiKey.Trim(), device.ApiKeyHash))
            return AuthenticateResult.Fail("Invalid biometric device credentials.");

        var clientIp = Context.Connection.RemoteIpAddress?.ToString();
        if (!IpAllowed(device.AllowedIpList, clientIp))
            return AuthenticateResult.Fail("Device IP is not allowed.");

        var context = new BiometricDeviceAuthContext(
            device.Id,
            device.PublicId,
            device.CompanyId,
            device.DeviceCode,
            device.TimeZoneId);
        Context.Items[DeviceContextItem] = context;

        var claims = new[]
        {
            new Claim("company_id", device.CompanyId.ToString()),
            new Claim("biometric_device_id", device.PublicId.ToString()),
            new Claim("biometric_device_code", device.DeviceCode)
        };
        var identity = new ClaimsIdentity(claims, SchemeName);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
    }

    string? Header(string name) =>
        Request.Headers.TryGetValue(name, out var values) ? values.FirstOrDefault() : null;

    static bool IpAllowed(string? allowList, string? clientIp)
    {
        if (string.IsNullOrWhiteSpace(allowList)) return true;
        if (string.IsNullOrWhiteSpace(clientIp)) return false;
        var allowed = allowList.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return allowed.Any(item => string.Equals(item, clientIp, StringComparison.OrdinalIgnoreCase)
            || (clientIp.StartsWith("::ffff:", StringComparison.OrdinalIgnoreCase)
                && string.Equals(item, clientIp["::ffff:".Length..], StringComparison.OrdinalIgnoreCase)));
    }
}

public sealed record BiometricDeviceAuthContext(
    long DeviceId,
    Guid DevicePublicId,
    long CompanyId,
    string DeviceCode,
    string? TimeZoneId);
