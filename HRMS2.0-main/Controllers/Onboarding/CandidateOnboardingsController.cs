using Hrms.Controllers.Base;
using Hrms.Models.Onboarding;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.CandidateOnboarding;

[Authorize]
[Route("api/v{version:apiVersion}/candidate-onboardings")]
public sealed class CandidateOnboardingsController(ICandidateOnboardingService onboardings) : ApiControllerBase
{
    [HttpGet("access-context")]
    public async Task<IActionResult> AccessContext(CancellationToken cancellationToken) =>
        OkData(await onboardings.GetAccessContextAsync(cancellationToken));

    [HttpGet("lookups")]
    public async Task<IActionResult> Lookups(CancellationToken cancellationToken) =>
        OkData(await onboardings.GetLookupsAsync(cancellationToken));

    [HttpGet("policies")]
    public async Task<IActionResult> Policies(CancellationToken cancellationToken) =>
        OkData(await onboardings.ListPoliciesAsync(cancellationToken));

    [HttpGet("policies/{id:guid}")]
    public async Task<IActionResult> Policy(Guid id, CancellationToken cancellationToken) =>
        OkData(await onboardings.GetPolicyAsync(id, cancellationToken));

    [HttpPost("policies")]
    public async Task<IActionResult> CreatePolicy([FromBody] CreateCandOnboardPolicyDto dto, CancellationToken cancellationToken) =>
        OkData(await onboardings.CreatePolicyAsync(dto, cancellationToken), "Policy saved.");

    [HttpPost("policies/batch")]
    public async Task<IActionResult> CreatePoliciesBatch([FromBody] CreateCandOnboardPolicyBatchDto dto, CancellationToken cancellationToken) =>
        OkData(await onboardings.CreatePoliciesBatchAsync(dto, cancellationToken), "Policy pack saved.");

    [HttpPut("policies/{id:guid}")]
    public async Task<IActionResult> UpdatePolicy(Guid id, [FromBody] UpdateCandOnboardPolicyDto dto, CancellationToken cancellationToken) =>
        OkData(await onboardings.UpdatePolicyAsync(id, dto, cancellationToken), "Policy saved.");

    [HttpDelete("policies/{id:guid}")]
    public async Task<IActionResult> DeletePolicy(Guid id, CancellationToken cancellationToken)
    {
        await onboardings.DeletePolicyAsync(id, cancellationToken);
        return OkData(new { id }, "Policy deleted.");
    }

    [HttpGet("quizzes")]
    public async Task<IActionResult> Quizzes(CancellationToken cancellationToken) =>
        OkData(await onboardings.ListQuizzesAsync(cancellationToken));

    [HttpGet("quizzes/{id:guid}")]
    public async Task<IActionResult> Quiz(Guid id, CancellationToken cancellationToken) =>
        OkData(await onboardings.GetQuizAsync(id, cancellationToken));

    [HttpPost("quizzes")]
    public async Task<IActionResult> CreateQuiz([FromBody] CreateCandOnboardQuizDto dto, CancellationToken cancellationToken) =>
        OkData(await onboardings.CreateQuizAsync(dto, cancellationToken), "Quiz saved.");

    [HttpPut("quizzes/{id:guid}")]
    public async Task<IActionResult> UpdateQuiz(Guid id, [FromBody] UpdateCandOnboardQuizDto dto, CancellationToken cancellationToken) =>
        OkData(await onboardings.UpdateQuizAsync(id, dto, cancellationToken), "Quiz saved.");

    [HttpDelete("quizzes/{id:guid}")]
    public async Task<IActionResult> DeleteQuiz(Guid id, CancellationToken cancellationToken)
    {
        await onboardings.DeleteQuizAsync(id, cancellationToken);
        return OkData(new { id }, "Quiz deleted.");
    }

    [HttpGet("templates")]
    public async Task<IActionResult> Templates(CancellationToken cancellationToken) =>
        OkData(await onboardings.ListTemplatesAsync(cancellationToken));

    [HttpPost("templates")]
    public async Task<IActionResult> CreateTemplate([FromBody] CreateCandOnboardTemplateDto dto, CancellationToken cancellationToken) =>
        OkData(await onboardings.CreateTemplateAsync(dto, cancellationToken), "Template saved.");

    [HttpPut("templates/{id:guid}")]
    public async Task<IActionResult> UpdateTemplate(Guid id, [FromBody] UpdateCandOnboardTemplateDto dto, CancellationToken cancellationToken) =>
        OkData(await onboardings.UpdateTemplateAsync(id, dto, cancellationToken), "Template saved.");

    [HttpDelete("templates/{id:guid}")]
    public async Task<IActionResult> DeleteTemplate(Guid id, CancellationToken cancellationToken)
    {
        await onboardings.DeleteTemplateAsync(id, cancellationToken);
        return OkData(new { id }, "Template deleted.");
    }

    [HttpGet("videos/{id:guid}")]
    public async Task<IActionResult> Video(Guid id, CancellationToken cancellationToken) =>
        OkData(await onboardings.GetVideoAsync(id, cancellationToken));

    [HttpGet("filter")]
    public async Task<IActionResult> Filter([FromQuery] CandOnboardInvitationFilterRequest request, CancellationToken cancellationToken) =>
        OkData(await onboardings.ListInvitationsAsync(request, cancellationToken));

    [HttpGet("eligible-accepted-offers")]
    public async Task<IActionResult> EligibleAcceptedOffers(CancellationToken cancellationToken) =>
        OkData(await onboardings.ListEligibleAcceptedOffersAsync(cancellationToken));

    [HttpPost("from-offer")]
    public async Task<IActionResult> CreateFromOffer([FromBody] CreateInvitationFromOfferDto dto, CancellationToken cancellationToken) =>
        OkData(await onboardings.CreateInvitationFromOfferAsync(dto, cancellationToken), "Invitation created from accepted offer.");

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        OkData(await onboardings.GetInvitationAsync(id, cancellationToken));

    [HttpGet("{id:guid}/hr-pack")]
    public async Task<IActionResult> HrPack(Guid id, CancellationToken cancellationToken)
    {
        var file = await onboardings.GenerateHrPackAsync(id, cancellationToken);
        return File(file.Bytes, file.ContentType, file.FileName);
    }

    [HttpGet("{id:guid}/documents/{documentId:guid}")]
    public async Task<IActionResult> Document(Guid id, Guid documentId, [FromQuery] string? disposition, CancellationToken cancellationToken)
    {
        var file = await onboardings.GetInvitationDocumentAsync(id, documentId, cancellationToken);
        if (string.Equals(disposition, "inline", StringComparison.OrdinalIgnoreCase))
            return File(file.Bytes, file.ContentType);
        return File(file.Bytes, file.ContentType, file.FileName);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateCandOnboardInvitationDto dto, CancellationToken cancellationToken) =>
        OkData(await onboardings.CreateInvitationAsync(dto, cancellationToken), "Invitation created.");

    [HttpPost("{id:guid}/send")]
    public async Task<IActionResult> Send(Guid id, CancellationToken cancellationToken) =>
        OkData(await onboardings.SendInvitationAsync(id, cancellationToken), "Invitation sent.");

    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] CandOnboardRemarksDto dto, CancellationToken cancellationToken) =>
        OkData(await onboardings.CancelInvitationAsync(id, dto, cancellationToken), "Invitation cancelled.");

    [HttpPost("{id:guid}/approve")]
    public async Task<IActionResult> Approve(Guid id, [FromBody] CandOnboardRemarksDto dto, CancellationToken cancellationToken) =>
        OkData(await onboardings.ApproveAsync(id, dto, cancellationToken), "Updated.");

    [HttpPost("{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id, [FromBody] CandOnboardRemarksDto dto, CancellationToken cancellationToken) =>
        OkData(await onboardings.RejectAsync(id, dto, cancellationToken), "Updated.");

    [HttpPost("{id:guid}/request-correction")]
    public async Task<IActionResult> RequestCorrection(Guid id, [FromBody] CandOnboardRemarksDto dto, CancellationToken cancellationToken) =>
        OkData(await onboardings.RequestCorrectionAsync(id, dto, cancellationToken), "Updated.");

    [HttpPost("{id:guid}/convert")]
    public async Task<IActionResult> Convert(Guid id, [FromBody] ConvertCandidateDto dto, CancellationToken cancellationToken) =>
        OkData(await onboardings.ConvertToEmployeeAsync(id, dto, cancellationToken), "Employee created successfully.");

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await onboardings.DeleteInvitationAsync(id, cancellationToken);
        return OkData(new { id }, "Invitation permanently deleted.");
    }
}
