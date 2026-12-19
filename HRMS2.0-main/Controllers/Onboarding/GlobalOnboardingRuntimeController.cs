#nullable enable
using Hrms.Controllers.Base;
using Hrms.Models.Onboarding;
using Hrms.Services.Implementation.GlobalOnboarding;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.GlobalOnboarding;

/// <summary>
/// Isolated Global Onboarding HR Review, Final Checklist & Employee Conversion APIs.
/// </summary>
[Authorize]
[Route("api/v{version:apiVersion}/global-onboarding/runtime")]
public sealed class GlobalOnboardingRuntimeController(
    IGlobalOnboardingRuntimeService service) : ApiControllerBase
{
    [HttpGet("reference-catalog")]
    public async Task<IActionResult> ReferenceCatalog(CancellationToken cancellationToken) =>
        OkData(await service.GetReferenceCatalogAsync(cancellationToken));

    [HttpGet("assignments/{assignmentId:guid}/workspace")]
    public async Task<IActionResult> Workspace(Guid assignmentId, CancellationToken cancellationToken) =>
        OkData(await service.GetAssignmentWorkspaceAsync(assignmentId, cancellationToken));

    [HttpPost("assignments/{assignmentId:guid}/stages/{stageId:guid}/review")]
    public async Task<IActionResult> ReviewStage(
        Guid assignmentId,
        Guid stageId,
        [FromBody] HrReviewGobStageRequestDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.ReviewStageAsync(assignmentId, stageId, dto, cancellationToken), "Stage review updated.");

    [HttpPost("assignments/{assignmentId:guid}/stages/{stageId:guid}/documents/{docSubmissionId:guid}/review")]
    public async Task<IActionResult> ReviewDocument(
        Guid assignmentId,
        Guid stageId,
        Guid docSubmissionId,
        [FromBody] HrReviewGobDocumentRequestDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.ReviewDocumentAsync(assignmentId, stageId, docSubmissionId, dto, cancellationToken), "Document review updated.");

    [HttpGet("assignments/{assignmentId:guid}/stages/{stageId:guid}/documents/{docSubmissionId:guid}/download")]
    public async Task<IActionResult> DownloadDocument(
        Guid assignmentId,
        Guid stageId,
        Guid docSubmissionId,
        CancellationToken cancellationToken)
    {
        var (bytes, contentType, fileName) = await service.DownloadDocumentForHrAsync(assignmentId, stageId, docSubmissionId, cancellationToken);
        return File(bytes, contentType, fileName);
    }

    [HttpGet("assignments/{assignmentId:guid}/stages/{stageId:guid}/photo")]
    public async Task<IActionResult> DownloadPhoto(
        Guid assignmentId,
        Guid stageId,
        CancellationToken cancellationToken)
    {
        var (bytes, contentType, fileName) = await service.DownloadPhotoForHrAsync(assignmentId, stageId, cancellationToken);
        return File(bytes, contentType, fileName);
    }

    [HttpPost("assignments/{assignmentId:guid}/stages/{stageId:guid}/documents")]
    [RequestSizeLimit(15_728_640)]
    public async Task<IActionResult> UploadHrDocument(
        Guid assignmentId,
        Guid stageId,
        [FromForm] string documentCode,
        [FromForm] string? side,
        [FromForm] string? notes,
        IFormFile file,
        CancellationToken cancellationToken) =>
        OkData(await service.UploadHrDocumentAsync(assignmentId, stageId, documentCode, side ?? "Single", file, notes, cancellationToken), "Evidence document uploaded.");

    [HttpGet("screenings/config")]
    public IActionResult ScreeningConfig() =>
        OkData(service.GetScreeningConfig());

    [HttpPost("assignments/{assignmentId:guid}/stages/{stageId:guid}/screenings/{kind}")]
    public async Task<IActionResult> RunScreening(
        Guid assignmentId,
        Guid stageId,
        string kind,
        [FromBody] GobRunScreeningRequestDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.RunScreeningAsync(assignmentId, stageId, kind, dto, cancellationToken), "Screening executed.");

    [HttpPost("assignments/{assignmentId:guid}/stages/{stageId:guid}/screenings/{kind}/fetch")]
    public async Task<IActionResult> FetchScreening(
        Guid assignmentId,
        Guid stageId,
        string kind,
        [FromQuery] string caseId,
        CancellationToken cancellationToken) =>
        OkData(await service.FetchScreeningAsync(assignmentId, stageId, kind, caseId, cancellationToken), "Screening results fetched.");

    [HttpPost("assignments/{assignmentId:guid}/stages/{stageId:guid}/tasks/{taskId}")]
    public async Task<IActionResult> UpdateTask(
        Guid assignmentId,
        Guid stageId,
        string taskId,
        [FromBody] HrUpdateGobTaskRequestDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.UpdateInternalTaskAsync(assignmentId, stageId, taskId, dto, cancellationToken), "Task status updated.");

    [HttpPost("assignments/{assignmentId:guid}/stages/{stageId:guid}/verification")]
    public async Task<IActionResult> UpdateVerification(
        Guid assignmentId,
        Guid stageId,
        [FromBody] HrUpdateGobVerificationRequestDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.UpdateVerificationCheckAsync(assignmentId, stageId, dto, cancellationToken), "Verification check updated.");

    [HttpPost("assignments/{assignmentId:guid}/stages/{stageId:guid}/cibil/request-report")]
    public async Task<IActionResult> RequestCibilReport(
        Guid assignmentId,
        Guid stageId,
        [FromBody] HrRequestCibilReportDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.RequestCibilReportAsync(assignmentId, stageId, dto, cancellationToken), "CIBIL report request sent.");

    [HttpPost("assignments/{assignmentId:guid}/stages/{stageId:guid}/cibil/md-exception")]
    [RequestSizeLimit(15_728_640)]
    public async Task<IActionResult> SubmitCibilMdException(
        Guid assignmentId,
        Guid stageId,
        [FromForm] string checkId,
        [FromForm] string exceptionReason,
        [FromForm] string? approvalReference,
        [FromForm] string? recruiterRemarks,
        [FromForm] bool saveAsDraft,
        IFormFile? approvalFile,
        CancellationToken cancellationToken) =>
        OkData(await service.SubmitCibilMdExceptionAsync(
            assignmentId,
            stageId,
            new HrSubmitCibilMdExceptionDto(checkId, exceptionReason, approvalReference, recruiterRemarks, saveAsDraft),
            approvalFile,
            cancellationToken),
            saveAsDraft ? "CIBIL MD exception draft saved." : "CIBIL MD exception submitted.");

    [HttpPost("assignments/{assignmentId:guid}/stages/{stageId:guid}/cibil/md-exception/verify")]
    public async Task<IActionResult> VerifyCibilMdException(
        Guid assignmentId,
        Guid stageId,
        [FromBody] HrVerifyCibilMdExceptionDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.VerifyCibilMdExceptionAsync(assignmentId, stageId, dto, cancellationToken), "CIBIL MD exception verification recorded.");

    [HttpPost("assignments/{assignmentId:guid}/stages/{stageId:guid}/quiz-override")]
    public async Task<IActionResult> QuizOverride(
        Guid assignmentId,
        Guid stageId,
        [FromBody] HrQuizOverrideGobRequestDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.ApplyQuizOverrideAsync(assignmentId, stageId, dto, cancellationToken), "Quiz override applied.");

    [HttpGet("assignments/{assignmentId:guid}/hr-pack")]
    public async Task<IActionResult> DownloadHrPack(Guid assignmentId, CancellationToken cancellationToken)
    {
        var (bytes, contentType, fileName) = await service.GenerateHrReviewPackAsync(assignmentId, cancellationToken);
        return File(bytes, contentType, fileName);
    }

    [HttpGet("assignments/{assignmentId:guid}/final-checklist")]
    public async Task<IActionResult> FinalChecklist(Guid assignmentId, CancellationToken cancellationToken) =>
        OkData(await service.GetFinalChecklistAsync(assignmentId, cancellationToken));

    [HttpPost("assignments/{assignmentId:guid}/final-approve")]
    public async Task<IActionResult> FinalApprove(
        Guid assignmentId,
        [FromBody] HrFinalApproveGobRequestDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.FinalApproveAsync(assignmentId, dto, cancellationToken), "Final onboarding approval recorded.");

    [HttpPost("assignments/{assignmentId:guid}/convert-to-employee")]
    public async Task<IActionResult> ConvertToEmployee(
        Guid assignmentId,
        [FromBody] HrConvertGobCandidateRequestDto dto,
        CancellationToken cancellationToken) =>
        OkData(await service.ConvertToEmployeeAsync(assignmentId, dto, cancellationToken), "Candidate converted to HRMS Employee.");
}
