using Hrms.Controllers.Base;
using Hrms.Models.Offboarding;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Offboarding;

[Authorize]
[Route("api/v{version:apiVersion}/offboardings/feedback-forms")]
public sealed class ExitFeedbackFormsController(
    IExitFeedbackFormService forms,
    IExitFeedbackAssignmentService assignments,
    IExitFeedbackResponseService responses) : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] ExitFeedbackFormFilterRequest request, CancellationToken cancellationToken) =>
        OkData(await forms.ListAsync(request, cancellationToken));

    [HttpGet("eligible-cases")]
    public async Task<IActionResult> EligibleCases(
        [FromQuery] ExitFeedbackEligibleCaseFilterRequest request,
        CancellationToken cancellationToken) =>
        OkData(await assignments.ListEligibleCasesAsync(request, cancellationToken));

    [HttpGet("assignments")]
    public async Task<IActionResult> Assignments(
        [FromQuery] ExitFeedbackAssignmentFilterRequest request,
        CancellationToken cancellationToken) =>
        OkData(await assignments.ListAssignmentsAsync(request, cancellationToken));

    [HttpPost("assignments")]
    public async Task<IActionResult> Assign(
        [FromBody] AssignExitFeedbackFormDto dto,
        CancellationToken cancellationToken) =>
        OkData(await assignments.AssignAsync(dto, cancellationToken), "Exit feedback form assigned.");

    [HttpGet("assignments/by-offboarding/{offboardingId:guid}")]
    public async Task<IActionResult> AssignmentByOffboarding(Guid offboardingId, CancellationToken cancellationToken) =>
        OkData(await assignments.GetByOffboardingAsync(offboardingId, cancellationToken));

    [HttpGet("assignments/{assignmentId:guid}/review")]
    public async Task<IActionResult> Review(Guid assignmentId, CancellationToken cancellationToken) =>
        OkData(await responses.GetHrReviewAsync(assignmentId, cancellationToken));

    [HttpPut("assignments/{assignmentId:guid}/review-notes")]
    public async Task<IActionResult> SaveReviewNotes(
        Guid assignmentId,
        [FromBody] SaveExitFeedbackHrNotesDto dto,
        CancellationToken cancellationToken) =>
        OkData(await responses.SaveHrNotesAsync(assignmentId, dto, cancellationToken), "HR notes saved.");

    [HttpPost("assignments/{assignmentId:guid}/review")]
    public async Task<IActionResult> MarkReviewed(
        Guid assignmentId,
        [FromBody] SaveExitFeedbackHrNotesDto dto,
        CancellationToken cancellationToken) =>
        OkData(await responses.MarkReviewedAsync(assignmentId, dto, cancellationToken), "Feedback marked as reviewed.");

    [HttpPost("assignments/{assignmentId:guid}/finalize")]
    public async Task<IActionResult> Finalize(
        Guid assignmentId,
        [FromBody] SaveExitFeedbackHrNotesDto dto,
        CancellationToken cancellationToken) =>
        OkData(await responses.FinalizeAsync(assignmentId, dto, cancellationToken), "Feedback finalized.");

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        OkData(await forms.GetAsync(id, cancellationToken));

    [HttpGet("{id:guid}/versions/{versionId:guid}")]
    public async Task<IActionResult> GetVersion(Guid id, Guid versionId, CancellationToken cancellationToken) =>
        OkData(await forms.GetVersionAsync(id, versionId, cancellationToken));

    [HttpGet("{id:guid}/preview")]
    public async Task<IActionResult> Preview(Guid id, CancellationToken cancellationToken) =>
        OkData(await forms.PreviewDraftAsync(id, cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] UpsertExitFeedbackFormDto dto, CancellationToken cancellationToken) =>
        OkData(await forms.CreateAsync(dto, cancellationToken), "Exit feedback form draft created.");

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateDraft(Guid id, [FromBody] UpsertExitFeedbackFormDto dto, CancellationToken cancellationToken) =>
        OkData(await forms.UpdateDraftAsync(id, dto, cancellationToken), "Exit feedback form draft saved.");

    [HttpPost("{id:guid}/publish")]
    public async Task<IActionResult> Publish(Guid id, CancellationToken cancellationToken) =>
        OkData(await forms.PublishAsync(id, cancellationToken), "Exit feedback form published.");

    [HttpPost("{id:guid}/new-draft")]
    public async Task<IActionResult> NewDraft(Guid id, CancellationToken cancellationToken) =>
        OkData(await forms.CreateDraftFromPublishedAsync(id, cancellationToken), "New draft created from published form.");
}
