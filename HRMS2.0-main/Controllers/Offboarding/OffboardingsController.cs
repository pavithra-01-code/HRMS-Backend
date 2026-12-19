using Hrms.Controllers.Base;
using Hrms.Models.Offboarding;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Offboarding;

[Authorize]
[Route("api/v{version:apiVersion}/offboardings")]
public sealed class OffboardingsController(
    IPeopleOffboardingService offboardings,
    IFinalSettlementService finalSettlements) : ApiControllerBase
{
    [HttpGet("access-context")]
    public async Task<IActionResult> AccessContext(CancellationToken cancellationToken) =>
        OkData(await offboardings.GetAccessContextAsync(cancellationToken));

    [HttpGet("lookups")]
    public async Task<IActionResult> Lookups(CancellationToken cancellationToken) =>
        OkData(await offboardings.GetLookupsAsync(cancellationToken));

    [HttpGet("dashboard/kpis")]
    public async Task<IActionResult> DashboardKpis(CancellationToken cancellationToken) =>
        OkData(await offboardings.GetDashboardKpisAsync(cancellationToken));

    [HttpGet("filter")]
    public async Task<IActionResult> Filter([FromQuery] PeopleOffboardingFilterRequest request, CancellationToken cancellationToken) =>
        OkData(await offboardings.SearchAsync(request, cancellationToken));

    [HttpGet("policies")]
    public async Task<IActionResult> Policies(CancellationToken cancellationToken) =>
        OkData(await offboardings.ListPoliciesAsync(cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        OkData(await offboardings.GetByIdAsync(id, cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreatePeopleOffboardingDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.CreateAsync(dto, cancellationToken), "Offboarding case saved.");

    [HttpPost("sync-resignations")]
    public async Task<IActionResult> SyncResignations(CancellationToken cancellationToken) =>
        OkData(await offboardings.SyncFromResignationsAsync(cancellationToken));

    [HttpPost("{id:guid}/submit")]
    public async Task<IActionResult> Submit(Guid id, [FromBody] PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.SubmitAsync(id, dto, cancellationToken), "Updated.");

    [HttpPost("{id:guid}/manager-acknowledge")]
    public async Task<IActionResult> ManagerAcknowledge(Guid id, [FromBody] PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.ManagerAcknowledgeAsync(id, dto, cancellationToken), "Updated.");

    [HttpPost("{id:guid}/manager-reject")]
    public async Task<IActionResult> ManagerReject(Guid id, [FromBody] PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.ManagerRejectAsync(id, dto, cancellationToken), "Updated.");

    [HttpPost("{id:guid}/request-clarification")]
    public async Task<IActionResult> RequestClarification(Guid id, [FromBody] PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.RequestClarificationAsync(id, dto, cancellationToken), "Updated.");

    [HttpPost("{id:guid}/approve")]
    public async Task<IActionResult> Approve(Guid id, [FromBody] PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.ApproveAsync(id, dto, cancellationToken), "Updated.");

    [HttpPost("{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id, [FromBody] PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.RejectAsync(id, dto, cancellationToken), "Updated.");

    [HttpPost("{id:guid}/hold")]
    public async Task<IActionResult> Hold(Guid id, [FromBody] PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.HoldAsync(id, dto, cancellationToken), "Updated.");

    [HttpPost("{id:guid}/resume")]
    public async Task<IActionResult> Resume(Guid id, [FromBody] PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.ResumeAsync(id, dto, cancellationToken), "Updated.");

    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.CancelAsync(id, dto, cancellationToken), "Updated.");

    [HttpPost("{id:guid}/confirm-dates")]
    public async Task<IActionResult> ConfirmDates(Guid id, [FromBody] ConfirmPeopleOffboardingDatesDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.ConfirmDatesAsync(id, dto, cancellationToken), "Dates saved.");

    [HttpPost("{id:guid}/start-exit-process")]
    public async Task<IActionResult> StartExit(Guid id, CancellationToken cancellationToken) =>
        OkData(await offboardings.StartExitProcessAsync(id, cancellationToken), "Exit process started.");

    [HttpPost("{id:guid}/handover/submit-plan")]
    public async Task<IActionResult> SubmitHandover(Guid id, [FromBody] SubmitPeopleHandoverPlanDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.SubmitHandoverPlanAsync(id, dto, cancellationToken), "Handover plan submitted.");

    [HttpPost("{id:guid}/handover/manager-review")]
    public async Task<IActionResult> ReviewHandover(Guid id, [FromBody] PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.ReviewHandoverAsync(id, dto, cancellationToken), "Updated.");

    [HttpPost("{id:guid}/handover/work-transfer")]
    public async Task<IActionResult> WorkTransfer(Guid id, [FromBody] PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.WorkTransferHandoverAsync(id, dto, cancellationToken), "Updated.");

    [HttpPost("{id:guid}/handover/client-transfer")]
    public async Task<IActionResult> ClientTransfer(Guid id, [FromBody] PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.ClientTransferHandoverAsync(id, dto, cancellationToken), "Updated.");

    [HttpPost("{id:guid}/handover/confirm")]
    public async Task<IActionResult> ConfirmHandover(Guid id, [FromBody] PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.ConfirmHandoverAsync(id, dto, cancellationToken), "Updated.");

    [HttpPost("{id:guid}/exit-interview")]
    public async Task<IActionResult> ExitInterview(Guid id, [FromBody] PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.CompleteExitInterviewAsync(id, dto, cancellationToken), "Exit interview recorded.");

    [HttpPost("{id:guid}/start-settlement")]
    public async Task<IActionResult> StartSettlement(Guid id, [FromBody] PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.StartSettlementAsync(id, dto, cancellationToken), "Updated.");

    [HttpPost("{id:guid}/documents/settlement")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<IActionResult> UploadSettlement(Guid id, IFormFile file, CancellationToken cancellationToken) =>
        OkData(await offboardings.UploadSettlementAsync(id, file, cancellationToken), "Document uploaded.");

    [HttpPost("{id:guid}/documents/generate")]
    public async Task<IActionResult> Generate(Guid id, [FromBody] GeneratePeopleExitDocumentDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.GenerateDocumentAsync(id, dto, cancellationToken), "Document generated.");

    [HttpPost("{id:guid}/documents/generate-all")]
    public async Task<IActionResult> GenerateAll(Guid id, CancellationToken cancellationToken) =>
        OkData(await offboardings.GenerateAllDocumentsAsync(id, cancellationToken), "Exit documents generated.");

    [HttpGet("{id:guid}/documents/{documentId:guid}/preview")]
    public async Task<IActionResult> Preview(Guid id, Guid documentId, CancellationToken cancellationToken) =>
        OkData(await offboardings.PreviewDocumentAsync(id, documentId, cancellationToken));

    [HttpPost("{id:guid}/documents/{documentId:guid}/submit-approval")]
    public async Task<IActionResult> SubmitDocumentApproval(
        Guid id,
        Guid documentId,
        [FromBody] PeopleOffboardingRemarksDto? dto,
        CancellationToken cancellationToken) =>
        OkData(
            await offboardings.SubmitDocumentForApprovalAsync(id, documentId, dto ?? new PeopleOffboardingRemarksDto(), cancellationToken),
            "Submitted for approval.");

    [HttpPost("{id:guid}/documents/{documentId:guid}/approve")]
    public async Task<IActionResult> ApproveDocument(
        Guid id,
        Guid documentId,
        [FromBody] PeopleOffboardingRemarksDto? dto,
        CancellationToken cancellationToken) =>
        OkData(
            await offboardings.ApproveDocumentAsync(id, documentId, dto ?? new PeopleOffboardingRemarksDto(), cancellationToken),
            "Letter approved.");

    [HttpPost("{id:guid}/documents/{documentId:guid}/publish")]
    public async Task<IActionResult> Publish(Guid id, Guid documentId, CancellationToken cancellationToken) =>
        OkData(await offboardings.PublishDocumentAsync(id, documentId, cancellationToken), "Published.");

    [HttpPost("{id:guid}/verify-personal-email")]
    public async Task<IActionResult> VerifyEmail(Guid id, CancellationToken cancellationToken) =>
        OkData(await offboardings.VerifyPersonalEmailAsync(id, cancellationToken), "Personal email verified.");

    [HttpPost("{id:guid}/send-exit-documents")]
    public async Task<IActionResult> Send(Guid id, [FromBody] SendPeopleExitDocumentsDto? dto, CancellationToken cancellationToken)
    {
        var result = await offboardings.SendExitDocumentsAsync(id, dto ?? new SendPeopleExitDocumentsDto(), cancellationToken);
        return OkData(result, result.Summary);
    }

    [HttpGet("{id:guid}/deactivation-readiness")]
    public async Task<IActionResult> DeactivationReadiness(Guid id, CancellationToken cancellationToken) =>
        OkData(await offboardings.GetDeactivationReadinessAsync(id, cancellationToken));

    [HttpPost("{id:guid}/deactivate-account")]
    public async Task<IActionResult> Deactivate(Guid id, [FromBody] PeopleOffboardingRemarksDto? dto, CancellationToken cancellationToken) =>
        OkData(
            await offboardings.DeactivateAccountAsync(id, dto ?? new PeopleOffboardingRemarksDto(), cancellationToken),
            "Employee account deactivated. Historical records are retained.");

    [HttpPost("{id:guid}/complete")]
    public async Task<IActionResult> Complete(Guid id, [FromBody] PeopleOffboardingRemarksDto? dto, CancellationToken cancellationToken) =>
        OkData(
            await offboardings.CompleteAsync(id, dto ?? new PeopleOffboardingRemarksDto(), cancellationToken),
            "Offboarding case completed.");

    [HttpPost("{id:guid}/reopen")]
    public async Task<IActionResult> Reopen(Guid id, [FromBody] PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.ReopenAsync(id, dto, cancellationToken), "Updated.");

    [HttpPost("{id:guid}/exceptions")]
    public async Task<IActionResult> CreateException(Guid id, [FromBody] CreatePeopleOffboardingExceptionDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.CreateExceptionAsync(id, dto, cancellationToken), "Exception recorded.");

    [HttpPost("exceptions/{exceptionId:guid}/resolve")]
    public async Task<IActionResult> ResolveException(Guid exceptionId, [FromBody] ResolvePeopleOffboardingExceptionDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.ResolveExceptionAsync(exceptionId, dto, cancellationToken), "Exception resolved.");

    [HttpGet("{id:guid}/assets")]
    public async Task<IActionResult> ExitAssets(Guid id, CancellationToken cancellationToken) =>
        OkData(await offboardings.ListExitAssetsAsync(id, cancellationToken));

    [HttpGet("{id:guid}/assets/available")]
    public async Task<IActionResult> AvailableExitAssets(Guid id, CancellationToken cancellationToken) =>
        OkData(await offboardings.ListAvailableExitAssetsAsync(id, cancellationToken));

    [HttpGet("{id:guid}/assets/assignable")]
    public async Task<IActionResult> AssignableExitAssets(Guid id, CancellationToken cancellationToken) =>
        OkData(await offboardings.ListAssignableExitAssetsAsync(id, cancellationToken));

    [HttpPost("{id:guid}/assets/add")]
    public async Task<IActionResult> AddExitAsset(Guid id, [FromBody] PeopleExitAssetAddDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.AddExitAssetAsync(id, dto, cancellationToken), "Asset added to checklist.");

    [HttpPost("{id:guid}/asset-handover/checklist-items")]
    public async Task<IActionResult> AddChecklistAsset(Guid id, [FromBody] PeopleExitAssetChecklistAddDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.AddChecklistAssetAsync(id, dto, cancellationToken), "Asset added to checklist.");

    [HttpPost("{id:guid}/assets/mark-returned")]
    public async Task<IActionResult> MarkExitAssetsReturned(Guid id, [FromBody] PeopleExitAssetMarkReturnedDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.MarkExitAssetsReturnedAsync(id, dto, cancellationToken), "Selected assets marked returned.");

    [HttpPost("{id:guid}/asset-handover/checklist-items/{itemId:guid}/verify")]
    public async Task<IActionResult> VerifyChecklistItem(
        Guid id,
        Guid itemId,
        [FromBody] PeopleExitAssetReceiveDto? dto,
        CancellationToken cancellationToken) =>
        OkData(
            await offboardings.VerifyChecklistItemAsync(id, itemId, dto ?? new PeopleExitAssetReceiveDto(), cancellationToken),
            "Checklist asset verified as returned.");

    [HttpPut("{id:guid}/asset-handover/checklist-items/{itemId:guid}")]
    public async Task<IActionResult> UpdateChecklistItem(
        Guid id,
        Guid itemId,
        [FromBody] PeopleAssetHandoverItemUpdateDto dto,
        CancellationToken cancellationToken) =>
        OkData(await offboardings.UpdateChecklistItemAsync(id, itemId, dto, cancellationToken), "Checklist asset draft saved.");

    [HttpPost("{id:guid}/assets/{allocationId:guid}/return-receive")]
    public async Task<IActionResult> ReceiveExitAsset(
        Guid id,
        Guid allocationId,
        [FromBody] PeopleExitAssetReceiveDto dto,
        CancellationToken cancellationToken) =>
        OkData(await offboardings.ReceiveExitAssetAsync(id, allocationId, dto, cancellationToken), "Asset return recorded.");

    [HttpPut("{id:guid}/assets/{allocationId:guid}")]
    public async Task<IActionResult> UpdateExitAsset(
        Guid id,
        Guid allocationId,
        [FromBody] PeopleExitAssetUpdateDto dto,
        CancellationToken cancellationToken) =>
        OkData(await offboardings.UpdateExitAssetAsync(id, allocationId, dto, cancellationToken), "Asset updated.");

    [HttpPost("{id:guid}/assets/return-receive-all")]
    public async Task<IActionResult> ReceiveAllExitAssets(
        Guid id,
        [FromBody] PeopleExitAssetReceiveDto? dto,
        CancellationToken cancellationToken) =>
        OkData(await offboardings.ReceiveAllExitAssetsAsync(id, dto ?? new PeopleExitAssetReceiveDto(), cancellationToken), "All open assets marked returned.");

    [HttpGet("{id:guid}/assets/evidence")]
    public async Task<IActionResult> ListAssetEvidence(Guid id, CancellationToken cancellationToken) =>
        OkData(await offboardings.ListAssetEvidenceAsync(id, cancellationToken));

    [HttpPost("{id:guid}/assets/evidence")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<IActionResult> UploadAssetEvidence(Guid id, IFormFile file, CancellationToken cancellationToken) =>
        OkData(await offboardings.UploadAssetEvidenceAsync(id, file, cancellationToken), "Evidence uploaded.");

    [HttpGet("asset-handover/board")]
    public async Task<IActionResult> AssetHandoverBoard([FromQuery] PeopleAssetHandoverBoardRequest request, CancellationToken cancellationToken) =>
        OkData(await offboardings.GetAssetHandoverBoardAsync(request, cancellationToken));

    [HttpGet("{id:guid}/asset-handover")]
    public async Task<IActionResult> GetAssetHandover(Guid id, CancellationToken cancellationToken) =>
        OkData(await offboardings.GetAssetHandoverAsync(id, cancellationToken));

    [HttpPut("{id:guid}/asset-handover")]
    public async Task<IActionResult> SaveAssetHandover(Guid id, [FromBody] UpsertPeopleAssetHandoverDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.SaveAssetHandoverAsync(id, dto, cancellationToken), "Asset handover saved.");

    [HttpPost("{id:guid}/asset-handover/submit")]
    public async Task<IActionResult> SubmitAssetHandover(Guid id, [FromBody] PeopleOffboardingRemarksDto? dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.SubmitAssetHandoverAsync(id, dto ?? new PeopleOffboardingRemarksDto(), cancellationToken), "Asset handover submitted for approval.");

    [HttpPost("{id:guid}/asset-handover/approve")]
    public async Task<IActionResult> ApproveAssetHandover(Guid id, [FromBody] PeopleOffboardingRemarksDto? dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.ApproveAssetHandoverAsync(id, dto ?? new PeopleOffboardingRemarksDto(), cancellationToken), "Asset handover approved.");

    [HttpPost("{id:guid}/asset-handover/reject")]
    public async Task<IActionResult> RejectAssetHandover(Guid id, [FromBody] PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.RejectAssetHandoverAsync(id, dto, cancellationToken), "Asset handover rejected.");

    [HttpGet("{id:guid}/settlement")]
    public async Task<IActionResult> GetSettlement(Guid id, CancellationToken cancellationToken) =>
        OkData(await offboardings.GetSettlementAsync(id, cancellationToken));

    [HttpPost("{id:guid}/settlement/calculate")]
    public async Task<IActionResult> CalculateSettlement(Guid id, CancellationToken cancellationToken) =>
        OkData(await finalSettlements.CalculateFromPayrollAsync(id, cancellationToken), "Settlement calculated from payroll.");

    [HttpPut("{id:guid}/settlement")]
    public async Task<IActionResult> UpsertSettlement(Guid id, [FromBody] UpsertPeopleSettlementDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.UpsertSettlementAsync(id, dto, cancellationToken), "Settlement saved.");

    [HttpPost("{id:guid}/settlement/submit")]
    public async Task<IActionResult> SubmitSettlement(Guid id, [FromBody] PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.SubmitSettlementAsync(id, dto, cancellationToken), "Settlement submitted for approval.");

    [HttpPost("{id:guid}/settlement/approve")]
    public async Task<IActionResult> ApproveSettlement(Guid id, [FromBody] PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.ApproveSettlementAsync(id, dto, cancellationToken), "Settlement approved.");

    [HttpPost("{id:guid}/settlement/reject")]
    public async Task<IActionResult> RejectSettlement(Guid id, [FromBody] PeopleOffboardingRemarksDto dto, CancellationToken cancellationToken) =>
        OkData(await offboardings.RejectSettlementAsync(id, dto, cancellationToken), "Settlement rejected.");

    /// <summary>Records Finance payment details in HRMS (does not execute a bank transfer).</summary>
    [HttpPost("{id:guid}/settlement/mark-paid")]
    [Consumes("application/json")]
    public async Task<IActionResult> MarkSettlementPaid(
        Guid id,
        [FromBody] MarkSettlementPaidDto dto,
        CancellationToken cancellationToken) =>
        OkData(
            await offboardings.MarkSettlementPaidAsync(id, dto, evidence: null, cancellationToken),
            "Settlement payment recorded.");

    /// <summary>Same as mark-paid with optional PDF/JPG/PNG payment evidence.</summary>
    [HttpPost("{id:guid}/settlement/mark-paid")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<IActionResult> MarkSettlementPaidWithEvidence(
        Guid id,
        [FromForm] MarkSettlementPaidDto dto,
        IFormFile? evidence,
        CancellationToken cancellationToken) =>
        OkData(
            await offboardings.MarkSettlementPaidAsync(id, dto, evidence, cancellationToken),
            "Settlement payment recorded.");

    [HttpPost("{id:guid}/settlement/complete")]
    public async Task<IActionResult> CompleteSettlement(Guid id, [FromBody] PeopleOffboardingRemarksDto? dto, CancellationToken cancellationToken) =>
        OkData(
            await offboardings.CompleteSettlementAsync(id, dto ?? new PeopleOffboardingRemarksDto(), cancellationToken),
            "Settlement marked completed.");
}
