using Hrms.Controllers.Base;
using Hrms.Models.Recruitment;
using Hrms.Platform.RateLimiting;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Hrms.Controllers.Recruitment;

[AllowAnonymous]
[Route("api/v{version:apiVersion}/referral-applications")]
public sealed class ReferralApplicationsController(IReferralApplicationService applications) : ApiControllerBase
{
    [HttpGet("{token}")]
    public async Task<IActionResult> Start(string token, CancellationToken cancellationToken) =>
        OkData(await applications.StartAsync(token, cancellationToken));

    [EnableRateLimiting(AuthRateLimitingExtensions.PolicyName)]
    [HttpPost("{token}/account")]
    public async Task<IActionResult> Account(string token, [FromBody] ReferralAccountRequest request, CancellationToken cancellationToken) =>
        OkData(await applications.CreateAccountAsync(token, request, cancellationToken), "Account created.");

    [EnableRateLimiting(AuthRateLimitingExtensions.PolicyName)]
    [HttpPost("{token}/sign-in")]
    public async Task<IActionResult> SignIn(string token, [FromBody] ReferralSignInRequest request, CancellationToken cancellationToken) =>
        OkData(await applications.SignInAsync(token, request, cancellationToken), "Signed in.");

    [HttpGet("{token}/application")]
    public async Task<IActionResult> Application(string token, CancellationToken cancellationToken) =>
        OkData(await applications.WorkspaceAsync(token, Session(), cancellationToken));

    [HttpPut("{token}/application")]
    public async Task<IActionResult> Save(string token, [FromBody] ReferralDraftSave save, CancellationToken cancellationToken) =>
        OkData(await applications.SaveAsync(token, Session(), save, cancellationToken), "Application saved.");

    [HttpPost("{token}/resume")]
    [RequestSizeLimit(6_000_000)]
    public async Task<IActionResult> Resume(string token, IFormFile file, CancellationToken cancellationToken) =>
        OkData(await applications.SaveResumeAsync(token, Session(), file, cancellationToken), "Resume uploaded.");

    [HttpPost("{token}/resume/extract")]
    public async Task<IActionResult> RetryResumeExtraction(string token, CancellationToken cancellationToken) =>
        OkData(await applications.RetryResumeExtractionAsync(token, Session(), cancellationToken), "Resume extraction completed.");

    [HttpDelete("{token}/resume")]
    public async Task<IActionResult> RemoveResume(string token, CancellationToken cancellationToken) =>
        OkData(await applications.RemoveResumeAsync(token, Session(), cancellationToken), "Resume removed.");

    [EnableRateLimiting(AuthRateLimitingExtensions.PolicyName)]
    [HttpPost("{token}/submit")]
    public async Task<IActionResult> Submit(string token, [FromBody] ReferralApplicationForm? form, CancellationToken cancellationToken) =>
        OkData(await applications.SubmitAsync(
            token,
            Session(),
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            form,
            cancellationToken), "Application submitted.");

    string? Session() => Request.Headers["X-Referral-Session"].FirstOrDefault();
}
