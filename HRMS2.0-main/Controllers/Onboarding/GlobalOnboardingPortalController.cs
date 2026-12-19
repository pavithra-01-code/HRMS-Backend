#nullable enable
using Hrms.Controllers.Base;
using Hrms.Models.Onboarding;
using Hrms.Services.Implementation.GlobalOnboarding;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.GlobalOnboarding;

/// <summary>
/// Isolated Global Onboarding Candidate Portal APIs (token-authenticated).
/// Completely decoupled from existing `/api/v1/candidate-onboarding-portal`.
/// </summary>
[AllowAnonymous]
[Route("api/v{version:apiVersion}/global-onboarding/portal/{token}")]
public sealed class GlobalOnboardingPortalController(
    IGlobalOnboardingPortalService service) : ApiControllerBase
{
    [HttpGet("session")]
    public async Task<IActionResult> Session(string token, CancellationToken cancellationToken) =>
        OkData(await service.GetSessionAsync(token, cancellationToken));

    [HttpGet("stages/{stageId:guid}")]
    public async Task<IActionResult> StageDetail(string token, Guid stageId, CancellationToken cancellationToken) =>
        OkData(await service.GetStageDetailAsync(token, stageId, cancellationToken));

    [HttpPut("stages/{stageId:guid}/draft")]
    public async Task<IActionResult> SaveDraft(
        string token,
        Guid stageId,
        [FromBody] SaveGobPortalDraftRequestDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.SaveDraftAsync(token, stageId, dto, cancellationToken), "Draft saved.");

    [HttpPost("stages/{stageId:guid}/validate")]
    public async Task<IActionResult> ValidateStage(
        string token,
        Guid stageId,
        CancellationToken cancellationToken) =>
        OkData(await service.ValidateStageAsync(token, stageId, cancellationToken));

    [HttpPost("stages/{stageId:guid}/documents")]
    [RequestSizeLimit(55_000_000)]
    public async Task<IActionResult> UploadDocument(
        string token,
        Guid stageId,
        [FromForm] string documentCode,
        [FromForm] string? side,
        [FromForm] IFormFile file,
        [FromForm] string? documentNumber,
        [FromForm] DateOnly? issueDate,
        [FromForm] DateOnly? expiryDate,
        CancellationToken cancellationToken) =>
        OkData(await service.UploadDocumentAsync(token, stageId, documentCode, side ?? "Single", file, documentNumber, issueDate, expiryDate, cancellationToken), "Document uploaded.");

    [HttpGet("stages/{stageId:guid}/documents/{docSubmissionId:guid}/download")]
    public async Task<IActionResult> DownloadDocument(
        string token,
        Guid stageId,
        Guid docSubmissionId,
        CancellationToken cancellationToken)
    {
        var (bytes, contentType, fileName) = await service.DownloadDocumentAsync(token, stageId, docSubmissionId, cancellationToken);
        return File(bytes, contentType, fileName);
    }

    [HttpDelete("stages/{stageId:guid}/documents/{docSubmissionId:guid}")]
    public async Task<IActionResult> DeleteDocument(
        string token,
        Guid stageId,
        Guid docSubmissionId,
        CancellationToken cancellationToken)
    {
        await service.DeleteDocumentAsync(token, stageId, docSubmissionId, cancellationToken);
        return OkData(new { deleted = true }, "Document removed.");
    }

    [HttpPost("stages/{stageId:guid}/policies/read")]
    public async Task<IActionResult> RecordPolicyRead(
        string token,
        Guid stageId,
        [FromBody] RecordGobPolicyReadRequestDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.RecordPolicyReadAsync(token, stageId, dto, cancellationToken));

    [HttpPost("stages/{stageId:guid}/policies/acknowledge")]
    public async Task<IActionResult> AcknowledgePolicy(
        string token,
        Guid stageId,
        [FromBody] AcknowledgeGobPolicyRequestDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.AcknowledgePolicyAsync(token, stageId, dto, cancellationToken), "Policy acknowledged.");

    [HttpPost("stages/{stageId:guid}/videos/progress")]
    public async Task<IActionResult> RecordVideoProgress(
        string token,
        Guid stageId,
        [FromBody] RecordGobVideoProgressRequestDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.RecordVideoProgressAsync(token, stageId, dto, cancellationToken));

    [HttpPost("stages/{stageId:guid}/quiz/attempt")]
    public async Task<IActionResult> SubmitQuizAttempt(
        string token,
        Guid stageId,
        [FromBody] SubmitGobQuizAttemptRequestDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.SubmitQuizAttemptAsync(token, stageId, dto, cancellationToken));

    [HttpPost("stages/{stageId:guid}/photo")]
    [RequestSizeLimit(26_000_000)]
    public async Task<IActionResult> UploadPhoto(
        string token,
        Guid stageId,
        [FromForm] IFormFile file,
        CancellationToken cancellationToken) =>
        OkData(await service.UploadPhotoAsync(token, stageId, file, cancellationToken), "Photograph uploaded.");

    [HttpGet("stages/{stageId:guid}/photo/download")]
    public async Task<IActionResult> DownloadPhoto(
        string token,
        Guid stageId,
        CancellationToken cancellationToken)
    {
        var (bytes, contentType, fileName) = await service.DownloadPhotoAsync(token, stageId, cancellationToken);
        // Inline content (no filename arg) so browsers can render the image in <img> / blob preview.
        Response.Headers.ContentDisposition = $"inline; filename=\"{fileName.Replace("\"", "")}\"";
        return File(bytes, contentType);
    }

    [HttpPost("stages/{stageId:guid}/esign")]
    public async Task<IActionResult> SubmitESign(
        string token,
        Guid stageId,
        [FromBody] SubmitGobESignRequestDto dto,
        CancellationToken cancellationToken)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var ua = Request.Headers.UserAgent.ToString();
        return OkData(await service.SubmitESignAsync(token, stageId, dto, ip, ua, cancellationToken), "Signature recorded.");
    }

    [HttpPost("stages/{stageId:guid}/acknowledge")]
    public async Task<IActionResult> SubmitAcknowledgement(
        string token,
        Guid stageId,
        [FromBody] SubmitGobAcknowledgementRequestDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.SubmitAcknowledgementAsync(token, stageId, dto, cancellationToken), "Acknowledgement recorded.");

    [HttpPost("stages/{stageId:guid}/verification-consent")]
    public async Task<IActionResult> VerificationConsent(
        string token,
        Guid stageId,
        [FromBody] RecordGobVerificationConsentRequestDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.RecordVerificationConsentAsync(token, stageId, dto, cancellationToken));

    [HttpPost("stages/{stageId:guid}/tasks/{taskId}")]
    public async Task<IActionResult> CompleteTask(
        string token,
        Guid stageId,
        string taskId,
        [FromBody] CompleteGobCandidateTaskRequestDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.CompleteTaskAsync(token, stageId, taskId, dto, cancellationToken), "Task completed.");

    [HttpPost("stages/{stageId:guid}/custom-activity")]
    public async Task<IActionResult> CompleteCustomActivity(
        string token,
        Guid stageId,
        [FromBody] CompleteGobCustomActivityRequestDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.CompleteCustomActivityAsync(token, stageId, dto, cancellationToken));

    [HttpPost("stages/{stageId:guid}/submit")]
    public async Task<IActionResult> SubmitStage(
        string token,
        Guid stageId,
        [FromBody] SubmitGobPortalStageRequestDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.SubmitStageAsync(token, stageId, dto, cancellationToken), "Stage submitted.");

    [HttpPost("final-submit")]
    public async Task<IActionResult> FinalSubmit(
        string token,
        [FromBody] GobPortalFinalSubmitRequestDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.FinalSubmitAsync(token, dto, cancellationToken), "Onboarding journey submitted.");
}
