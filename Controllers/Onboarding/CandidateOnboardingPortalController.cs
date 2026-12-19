using Hrms.Controllers.Base;
using Hrms.Models.Onboarding;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.CandidateOnboarding;

[AllowAnonymous]
[Route("api/v{version:apiVersion}/candidate-onboarding-portal/{token}")]
public sealed class CandidateOnboardingPortalController(ICandidateOnboardingPortalService portal) : ApiControllerBase
{
    [HttpGet("validate")]
    public async Task<IActionResult> Validate(string token, CancellationToken cancellationToken) =>
        OkData(await portal.ValidateTokenAsync(token, cancellationToken));

    [HttpGet("state")]
    public async Task<IActionResult> State(string token, CancellationToken cancellationToken) =>
        OkData(await portal.GetStateAsync(token, cancellationToken));

    [HttpPost("open")]
    public async Task<IActionResult> Open(string token, CancellationToken cancellationToken) =>
        OkData(await portal.OpenAsync(token, ClientIp(), UserAgent(), cancellationToken));

    [HttpPost("profile")]
    [HttpPut("profile")]
    public async Task<IActionResult> SaveProfile(string token, [FromBody] SaveCandOnboardProfileDto dto, CancellationToken cancellationToken) =>
        OkData(await portal.SaveProfileAsync(token, dto, cancellationToken), "Profile saved.");

    [HttpPost("documents")]
    [RequestSizeLimit(5_242_880)]
    public async Task<IActionResult> Upload(string token, [FromForm] string documentType, IFormFile file, CancellationToken cancellationToken) =>
        OkData(await portal.SaveDocumentAsync(token, documentType, file, cancellationToken), "Document uploaded.");

    [HttpGet("documents/file")]
    public async Task<IActionResult> DocumentFile(string token, [FromQuery] string documentType, [FromQuery] string? disposition, CancellationToken cancellationToken)
    {
        var file = await portal.GetDocumentFileAsync(token, documentType, cancellationToken);
        if (string.Equals(disposition, "inline", StringComparison.OrdinalIgnoreCase))
            return File(file.Bytes, file.ContentType);
        return File(file.Bytes, file.ContentType, file.FileName);
    }

    [HttpPost("policies/acknowledge")]
    public async Task<IActionResult> Acknowledge(string token, [FromBody] AcknowledgeCandOnboardPolicyDto dto, CancellationToken cancellationToken) =>
        OkData(await portal.AcknowledgePolicyAsync(token, dto, ClientIp(), UserAgent(), cancellationToken), "Policy acknowledged.");

    [HttpGet("quiz")]
    public async Task<IActionResult> Quiz(string token, CancellationToken cancellationToken) =>
        OkData(await portal.GetQuizAsync(token, cancellationToken));

    [HttpPost("quiz/submit")]
    public async Task<IActionResult> SubmitQuiz(string token, [FromBody] SubmitCandOnboardQuizAttemptDto dto, CancellationToken cancellationToken) =>
        OkData(await portal.SubmitQuizAsync(token, dto, cancellationToken));

    [HttpPost("video/progress")]
    public async Task<IActionResult> VideoProgress(string token, [FromBody] SaveCandOnboardVideoProgressDto dto, CancellationToken cancellationToken) =>
        OkData(await portal.SaveVideoProgressAsync(token, dto, cancellationToken));

    [HttpPost("submit")]
    public async Task<IActionResult> Submit(string token, [FromBody] CandOnboardFinalSubmitDto dto, CancellationToken cancellationToken) =>
        OkData(await portal.SubmitAsync(token, dto, ClientIp(), UserAgent(), cancellationToken), "Onboarding submitted.");

    string? ClientIp() => HttpContext.Connection.RemoteIpAddress?.ToString();
    string? UserAgent() => Request.Headers.UserAgent.ToString();
}
