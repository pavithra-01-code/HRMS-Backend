using System.Security.Claims;
using System.Text.Encodings.Web;
using Hrms.Services.Implementation.Ems;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Hrms.Platform.Auth;

public sealed class EmsDeviceApiKeyAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IEmsDeviceCredentialService credentials) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "EmsDeviceApiKey";
    public const string DeviceIdClaim = "ems_device_id";
    public const string CompanyIdClaim = "ems_company_id";
    public const string EmployeeIdClaim = "ems_employee_id";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        try
        {
            var apiKey = ExtractBearer() ?? ExtractAccessTokenQuery();
            if (string.IsNullOrWhiteSpace(apiKey))
                return AuthenticateResult.Fail("Device API key required.");

            // Do not bind to RequestAborted: agent disconnect/reconnect cancels the EF lookup and
            // throws TaskCanceledException under the debugger, which freezes the whole API.
            var device = await credentials.FindAuthorizedDeviceByApiKeyAsync(apiKey, CancellationToken.None);
            if (device is null)
                return AuthenticateResult.Fail("Invalid device API key.");

            var claims = new List<Claim>
            {
                new(DeviceIdClaim, device.Id.ToString()),
                new(CompanyIdClaim, device.CompanyId.ToString()),
                new(EmployeeIdClaim, device.EmployeeId.ToString()),
            };
            if (!string.IsNullOrWhiteSpace(device.MacAddress))
                claims.Add(new Claim("mac", device.MacAddress));

            var identity = new ClaimsIdentity(claims, SchemeName);
            return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
        }
        catch (OperationCanceledException)
        {
            return AuthenticateResult.Fail("Device authentication was canceled.");
        }
    }

    string? ExtractBearer()
    {
        var header = Request.Headers.Authorization.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(header)) return null;
        const string prefix = "Bearer ";
        return header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? header[prefix.Length..].Trim()
            : null;
    }

    string? ExtractAccessTokenQuery() =>
        Request.Query.TryGetValue("access_token", out var values)
            ? values.FirstOrDefault()
            : null;
}
