using Hrms.Controllers.Base;
using Hrms.Models.Offboarding;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Growth;

[Authorize]
[Route("api/v{version:apiVersion}/growth")]
public sealed class GrowthController(
    ICompanyPolicyService policies,
    IMyExitService exit,
    IExitFeedbackAssignmentService feedbackAssignments,
    IExitFeedbackResponseService feedbackResponses) : ApiControllerBase
{
    [HttpGet("policy")]
    public async Task<IActionResult> Policy(CancellationToken cancellationToken) =>
        OkData(await policies.GetHandbookAsync(cancellationToken));

    [HttpGet("my-exit")]
    public async Task<IActionResult> ExitContext(CancellationToken cancellationToken) =>
        OkData(await exit.GetContextAsync(cancellationToken));

    [HttpGet("my-exit/case")]
    public async Task<IActionResult> ExitCase(CancellationToken cancellationToken) =>
        OkData(await exit.GetCaseAsync(cancellationToken));

    [HttpPost("my-exit/draft")]
    public async Task<IActionResult> SaveExitDraft([FromBody] SubmitMyExitDto dto, CancellationToken cancellationToken) =>
        OkData(await exit.SaveDraftAsync(dto, cancellationToken), "Exit draft saved.");

    [HttpPost("my-exit")]
    public async Task<IActionResult> SubmitExit([FromBody] SubmitMyExitDto dto, CancellationToken cancellationToken) =>
        OkData(await exit.SubmitAsync(dto, cancellationToken), "Exit application submitted to your manager.");

    [HttpPost("my-exit/handover")]
    public async Task<IActionResult> SubmitHandover([FromBody] SubmitExitHandoverDto dto, CancellationToken cancellationToken) =>
        OkData(await exit.SubmitHandoverAsync(dto, cancellationToken), "Work handover plan submitted.");

    [HttpGet("my-exit/attachments")]
    public async Task<IActionResult> ListExitAttachments(CancellationToken cancellationToken) =>
        OkData(await exit.ListAttachmentsAsync(cancellationToken));

    [HttpPost("my-exit/attachments")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<IActionResult> UploadExitAttachment(IFormFile file, CancellationToken cancellationToken) =>
        OkData(await exit.UploadAttachmentAsync(file, cancellationToken), "Attachment uploaded.");

    [HttpDelete("my-exit/attachments/{documentId:guid}")]
    public async Task<IActionResult> DeleteExitAttachment(Guid documentId, CancellationToken cancellationToken)
    {
        await exit.DeleteAttachmentAsync(documentId, cancellationToken);
        return OkData(true, "Attachment removed.");
    }

    [HttpGet("my-exit/assets")]
    public async Task<IActionResult> ListExitAssets(CancellationToken cancellationToken) =>
        OkData(await exit.ListAssetsAsync(cancellationToken));

    [HttpPut("my-exit/assets/{allocationId:guid}")]
    public async Task<IActionResult> UpdateExitAsset(Guid allocationId, [FromBody] MyExitAssetUpdateDto dto, CancellationToken cancellationToken) =>
        OkData(await exit.UpdateAssetAsync(allocationId, dto, cancellationToken), "Asset handover updated.");

    [HttpPost("my-exit/assets/{allocationId:guid}/acknowledge")]
    public async Task<IActionResult> AcknowledgeExitAsset(Guid allocationId, [FromBody] MyExitAssetAcknowledgeDto? dto, CancellationToken cancellationToken) =>
        OkData(await exit.AcknowledgeAssetAsync(allocationId, dto ?? new MyExitAssetAcknowledgeDto(), cancellationToken), "Asset acknowledgement saved.");

    [HttpPost("my-exit/assets/{allocationId:guid}/report-issue")]
    public async Task<IActionResult> ReportExitAssetIssue(Guid allocationId, [FromBody] MyExitAssetAcknowledgeDto? dto, CancellationToken cancellationToken)
    {
        var body = dto ?? new MyExitAssetAcknowledgeDto();
        body.ReportIssue = true;
        body.ConfirmReceipt = true;
        return OkData(await exit.AcknowledgeAssetAsync(allocationId, body, cancellationToken), "Asset issue reported.");
    }

    [HttpPost("my-exit/assets/mark-all-return-requested")]
    public async Task<IActionResult> MarkAllAssetsReturnRequested(CancellationToken cancellationToken) =>
        OkData(await exit.MarkAllAssetsReturnRequestedAsync(cancellationToken), "All open assets marked for return.");

    [HttpPost("my-exit/asset-handover/submit")]
    public async Task<IActionResult> SubmitAssetHandover([FromBody] SubmitMyExitAssetHandoverDto? dto, CancellationToken cancellationToken) =>
        OkData(await exit.SubmitAssetHandoverAsync(dto ?? new SubmitMyExitAssetHandoverDto(), cancellationToken), "Asset handover submitted for verification.");

    [HttpGet("my-exit/assets/evidence")]
    public async Task<IActionResult> ListAssetEvidence(CancellationToken cancellationToken) =>
        OkData(await exit.ListAssetEvidenceAsync(cancellationToken));

    [HttpPost("my-exit/assets/evidence")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<IActionResult> UploadAssetEvidence(IFormFile file, CancellationToken cancellationToken) =>
        OkData(await exit.UploadAssetEvidenceAsync(file, cancellationToken), "Evidence uploaded.");

    [HttpGet("my-exit/feedback-assignments")]
    public async Task<IActionResult> MyFeedbackAssignments(CancellationToken cancellationToken) =>
        OkData(await feedbackAssignments.ListMyAssignmentsAsync(cancellationToken));

    [HttpGet("my-exit/feedback-assignments/{assignmentId:guid}")]
    public async Task<IActionResult> MyFeedbackAssignment(Guid assignmentId, CancellationToken cancellationToken) =>
        OkData(await feedbackResponses.GetMyWorkspaceAsync(assignmentId, cancellationToken));

    [HttpPut("my-exit/feedback-assignments/{assignmentId:guid}/draft")]
    public async Task<IActionResult> SaveMyFeedbackDraft(
        Guid assignmentId,
        [FromBody] SaveExitFeedbackDraftDto dto,
        CancellationToken cancellationToken) =>
        OkData(await feedbackResponses.SaveMyDraftAsync(assignmentId, dto, cancellationToken), "Draft saved.");

    [HttpPost("my-exit/feedback-assignments/{assignmentId:guid}/submit")]
    public async Task<IActionResult> SubmitMyFeedback(
        Guid assignmentId,
        [FromBody] SubmitExitFeedbackDto dto,
        CancellationToken cancellationToken) =>
        OkData(await feedbackResponses.SubmitMyResponsesAsync(assignmentId, dto, cancellationToken), "Feedback submitted.");

    [HttpGet("my-exit/settlement")]
    public async Task<IActionResult> MyExitSettlement(CancellationToken cancellationToken) =>
        OkData(await exit.GetSettlementSummaryAsync(cancellationToken));

    [HttpGet("my-exit/documents")]
    public async Task<IActionResult> MyExitDocuments(CancellationToken cancellationToken) =>
        OkData(await exit.ListMyExitLettersAsync(cancellationToken));

    [HttpGet("my-exit/documents/{documentId:guid}/download")]
    public async Task<IActionResult> DownloadMyExitDocument(Guid documentId, CancellationToken cancellationToken)
    {
        var file = await exit.DownloadMyExitLetterAsync(documentId, cancellationToken);
        return File(file.Content, file.ContentType, file.FileName);
    }
}
