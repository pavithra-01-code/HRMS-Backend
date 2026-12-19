using Hrms.Controllers.Base;
using Hrms.Models.Common;
using Hrms.Platform.RateLimiting;
using Hrms.Services.Implementation.Identity;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Hrms.Controllers.Identity;

[Route("api/v{version:apiVersion}/auth")]
public sealed class AuthController(IAuthService auth, IHostEnvironment environment) : ApiControllerBase
{
    const string RefreshCookie = "hrms_refresh";

    public sealed record LoginRequest(string Email, string Password);

    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimitingExtensions.PolicyName)]
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        var result = await auth.LoginAsync(
            request.Email,
            request.Password,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString(),
            cancellationToken);
        if (result.RequiresEntitySelection)
        {
            return OkData(new
            {
                requiresEntitySelection = true,
                selectionToken = result.SelectionToken,
                availableEntities = result.AvailableEntities ?? result.User.AvailableEntities,
                user = result.User
            });
        }

        SetRefreshCookie(result.RefreshToken, result.AccessTokenExpiresUtc);
        return OkData(new
        {
            accessToken = result.AccessToken,
            expiresUtc = result.AccessTokenExpiresUtc,
            user = result.User
        });
    }

    public sealed record SelectEntityRequest(string SelectionToken, Guid CompanyId, Guid? LegalEntityId);

    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimitingExtensions.PolicyName)]
    [HttpPost("select-entity")]
    public async Task<IActionResult> SelectEntity([FromBody] SelectEntityRequest request, CancellationToken cancellationToken)
    {
        var result = await auth.SelectEntityAsync(
            request.SelectionToken,
            request.CompanyId,
            request.LegalEntityId,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString(),
            cancellationToken);
        SetRefreshCookie(result.RefreshToken, result.AccessTokenExpiresUtc);
        return OkData(new
        {
            accessToken = result.AccessToken,
            expiresUtc = result.AccessTokenExpiresUtc,
            user = result.User
        });
    }

    public sealed record SwitchEntityRequest(Guid CompanyId, Guid? LegalEntityId);

    [Authorize]
    [HttpGet("entities")]
    public async Task<IActionResult> Entities(CancellationToken cancellationToken) =>
        OkData(await auth.ListAuthorizedEntitiesAsync(cancellationToken));

    [Authorize]
    [EnableRateLimiting(AuthRateLimitingExtensions.PolicyName)]
    [HttpPost("switch-entity")]
    public async Task<IActionResult> SwitchEntity([FromBody] SwitchEntityRequest request, CancellationToken cancellationToken)
    {
        var result = await auth.SwitchEntityAsync(
            request.CompanyId,
            request.LegalEntityId,
            Request.Cookies[RefreshCookie],
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString(),
            cancellationToken);
        SetRefreshCookie(result.RefreshToken, result.AccessTokenExpiresUtc);
        return OkData(new
        {
            accessToken = result.AccessToken,
            expiresUtc = result.AccessTokenExpiresUtc,
            user = result.User
        });
    }

    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimitingExtensions.PolicyName)]
    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(CancellationToken cancellationToken)
    {
        var token = Request.Cookies[RefreshCookie];
        if (string.IsNullOrWhiteSpace(token))
            return Unauthorized(ApiResponse.Fail("Session expired. Sign in again."));

        try
        {
            var result = await auth.RefreshAsync(
                token,
                HttpContext.Connection.RemoteIpAddress?.ToString(),
                Request.Headers.UserAgent.ToString(),
                cancellationToken);
            SetRefreshCookie(result.RefreshToken, result.AccessTokenExpiresUtc);
            return OkData(new
            {
                accessToken = result.AccessToken,
                expiresUtc = result.AccessTokenExpiresUtc,
                user = result.User
            });
        }
        catch (AuthException ex)
        {
            Response.Cookies.Delete(RefreshCookie, CookieOptions());
            return Unauthorized(ApiResponse.Fail(ex.Message));
        }
    }

    [AllowAnonymous]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await auth.LogoutAsync(Request.Cookies[RefreshCookie], cancellationToken);
        Response.Cookies.Delete(RefreshCookie, CookieOptions());
        return Ok(ApiResponse.Ok("Signed out."));
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me(CancellationToken cancellationToken) =>
        OkData(await auth.GetMeAsync(cancellationToken));

    public sealed record ForgotPasswordRequest(string Email);
    public sealed record ResetPasswordRequest(string Token, string NewPassword, string ConfirmPassword);

    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimitingExtensions.PolicyName)]
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        await auth.RequestPasswordResetAsync(
            request.Email,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            cancellationToken);
        return Ok(ApiResponse.Ok("If an account exists for that email, a reset link has been sent."));
    }

    [AllowAnonymous]
    [EnableRateLimiting(AuthRateLimitingExtensions.PolicyName)]
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        await auth.ResetPasswordAsync(request.Token, request.NewPassword, request.ConfirmPassword, cancellationToken);
        return Ok(ApiResponse.Ok("Password updated. You can sign in with your new password."));
    }

    void SetRefreshCookie(string token, DateTime accessExpires)
    {
        var options = CookieOptions();
        options.Expires = DateTimeOffset.UtcNow.AddDays(7);
        _ = accessExpires;
        Response.Cookies.Append(RefreshCookie, token, options);
    }

    CookieOptions CookieOptions() => new()
    {
        HttpOnly = true,
        Secure = environment.IsProduction(),
        SameSite = SameSiteMode.Lax,
        Path = "/api",
        IsEssential = true
    };
}
