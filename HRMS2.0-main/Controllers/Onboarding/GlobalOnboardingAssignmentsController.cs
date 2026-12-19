#nullable enable
using Hrms.Controllers.Base;
using Hrms.Models.Onboarding;
using Hrms.Services.Implementation.GlobalOnboarding;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.GlobalOnboarding;

/// <summary>
/// Isolated Global Onboarding Candidate Pack Assignment APIs.
/// Completely decoupled from existing `/api/v1/candidate-onboardings` and `/api/v1/employee-onboardings`.
/// </summary>
[Authorize]
[Route("api/v{version:apiVersion}/global-onboarding/assignments")]
public sealed class GlobalOnboardingAssignmentsController(
    IGlobalOnboardingAssignmentService service) : ApiControllerBase
{
    [HttpGet("candidates")]
    public async Task<IActionResult> Candidates(
        [FromQuery] string? tab,
        [FromQuery] long? companyId,
        [FromQuery] string? countryCode,
        [FromQuery] string? legalEntity,
        [FromQuery] string? department,
        [FromQuery] string? jobRole,
        [FromQuery] string? employeeType,
        [FromQuery] string? location,
        [FromQuery] string? packName,
        [FromQuery] string? status,
        [FromQuery] string? search,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDir,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default) =>
        OkData(await service.ListCandidatesAsync(
            new GobAssignmentCandidateFilterDto(
                tab, companyId, countryCode, legalEntity, department, jobRole,
                employeeType, location, packName, status, search, sortBy, sortDir, page, pageSize),
            cancellationToken));

    [HttpGet("counts")]
    public async Task<IActionResult> Counts(CancellationToken cancellationToken) =>
        OkData(await service.GetCountsAsync(cancellationToken));

    [HttpGet("facets")]
    public async Task<IActionResult> Facets(CancellationToken cancellationToken) =>
        OkData(await service.GetFacetsAsync(cancellationToken));

    [HttpGet("candidates/{candidateId:long}/eligible-packs")]
    public async Task<IActionResult> EligiblePacks(long candidateId, CancellationToken cancellationToken) =>
        OkData(await service.GetEligiblePacksAsync(candidateId, cancellationToken));

    [HttpPost("preview")]
    public async Task<IActionResult> Preview(
        [FromBody] GobAssignmentPreviewRequestDto request,
        CancellationToken cancellationToken) =>
        OkData(await service.PreviewAssignmentAsync(request, cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Assign(
        [FromBody] AssignGobPackRequestDto request,
        CancellationToken cancellationToken) =>
        OkData(await service.AssignPackAsync(request, cancellationToken));

    [HttpPost("direct-invite")]
    public async Task<IActionResult> DirectInvite(
        [FromBody] DirectInviteGobRequestDto request,
        CancellationToken cancellationToken) =>
        OkData(await service.DirectInviteAsync(request, cancellationToken), "Candidate directly invited to onboarding pack.");

    [HttpPost("bulk/validate")]
    public async Task<IActionResult> BulkValidate(
        [FromBody] BulkValidateGobAssignmentRequestDto request,
        CancellationToken cancellationToken) =>
        OkData(await service.BulkValidateAsync(request, cancellationToken));

    [HttpPost("bulk")]
    public async Task<IActionResult> BulkAssign(
        [FromBody] BulkAssignGobPackRequestDto request,
        CancellationToken cancellationToken) =>
        OkData(await service.BulkAssignAsync(request, cancellationToken));

    [HttpGet("{assignmentId:guid}")]
    public async Task<IActionResult> GetDetail(Guid assignmentId, CancellationToken cancellationToken) =>
        OkData(await service.GetAssignmentDetailAsync(assignmentId, cancellationToken));

    [HttpPost("{assignmentId:guid}/reassign")]
    public async Task<IActionResult> Reassign(
        Guid assignmentId,
        [FromBody] ReassignGobPackRequestDto request,
        CancellationToken cancellationToken) =>
        OkData(await service.ReassignPackAsync(assignmentId, request, cancellationToken));

    [HttpPost("{assignmentId:guid}/cancel")]
    public async Task<IActionResult> Cancel(
        Guid assignmentId,
        [FromBody] CancelGobAssignmentRequestDto request,
        CancellationToken cancellationToken) =>
        OkData(await service.CancelAssignmentAsync(assignmentId, request, cancellationToken));

    [HttpPost("{assignmentId:guid}/hold")]
    public async Task<IActionResult> Hold(
        Guid assignmentId,
        [FromBody] HoldGobAssignmentRequestDto request,
        CancellationToken cancellationToken) =>
        OkData(await service.HoldAssignmentAsync(assignmentId, request, cancellationToken));

    [HttpPost("{assignmentId:guid}/resume")]
    public async Task<IActionResult> Resume(Guid assignmentId, CancellationToken cancellationToken) =>
        OkData(await service.ResumeAssignmentAsync(assignmentId, cancellationToken));

    [HttpPost("{assignmentId:guid}/invite")]
    public async Task<IActionResult> Invite(Guid assignmentId, CancellationToken cancellationToken) =>
        OkData(await service.SendInvitationAsync(assignmentId, isResend: false, cancellationToken));

    [HttpPost("{assignmentId:guid}/resend-invitation")]
    public async Task<IActionResult> ResendInvitation(Guid assignmentId, CancellationToken cancellationToken) =>
        OkData(await service.SendInvitationAsync(assignmentId, isResend: true, cancellationToken));

    [HttpPost("{assignmentId:guid}/extend-expiry")]
    public async Task<IActionResult> ExtendExpiry(
        Guid assignmentId,
        [FromBody] ExtendGobInvitationExpiryRequestDto request,
        CancellationToken cancellationToken) =>
        OkData(await service.ExtendInvitationExpiryAsync(assignmentId, request, cancellationToken));

    [HttpGet("{assignmentId:guid}/audit")]
    public async Task<IActionResult> Audit(Guid assignmentId, CancellationToken cancellationToken) =>
        OkData(await service.GetAssignmentAuditAsync(assignmentId, cancellationToken));

    [HttpGet("tracker")]
    public async Task<IActionResult> Tracker(
        [FromQuery] string? status,
        [FromQuery] string? countryCode,
        [FromQuery] string? search,
        CancellationToken cancellationToken = default) =>
        OkData(await service.GetTrackerAsync(status, countryCode, search, cancellationToken));
}
