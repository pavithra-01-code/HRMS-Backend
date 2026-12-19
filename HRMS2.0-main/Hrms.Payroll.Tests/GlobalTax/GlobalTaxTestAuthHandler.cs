#nullable enable
using System.Security.Claims;
using System.Text.Encodings.Web;
using Hrms.Services.Implementation;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hrms.Payroll.Tests.GlobalTax;

/// <summary>Phase F HTTP harness — test authentication only (never used in production).</summary>
public sealed class GlobalTaxTestAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "GlobalTaxTest";
    public const string HeaderName = "X-GlobalTax-Test-Auth";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(HeaderName, out var raw) || string.IsNullOrWhiteSpace(raw))
            return Task.FromResult(AuthenticateResult.Fail("Missing test auth header."));

        // Format: userId:companyId:admin|user[:role]
        var parts = raw.ToString().Split(':', StringSplitOptions.TrimEntries);
        if (parts.Length < 3)
            return Task.FromResult(AuthenticateResult.Fail("Invalid test auth header."));

        var userId = parts[0];
        var companyId = parts[1];
        var isAdmin = parts[2].Equals("admin", StringComparison.OrdinalIgnoreCase);
        var role = parts.Length > 3 ? parts[3] : (isAdmin ? "System Admin" : "Employee");

        var claims = new List<Claim>
        {
            new(AuthClaimTypes.UserId, userId),
            new(AuthClaimTypes.CompanyId, companyId),
            new(AuthClaimTypes.IsSystemAdmin, isAdmin ? "1" : "0"),
            new(ClaimTypes.Role, role),
            new("role", role),
            new(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub, Guid.NewGuid().ToString("D"))
        };

        var identity = new ClaimsIdentity(claims, SchemeName);
        var principal = new ClaimsPrincipal(identity);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
    }
}
