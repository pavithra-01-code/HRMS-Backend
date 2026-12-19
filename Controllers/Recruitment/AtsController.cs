using Hrms.Models.Recruitment;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Recruitment;

[Route("api/v{version:apiVersion}/ats")]
public sealed class AtsController(IAtsService ats) : Base.ApiControllerBase
{
    [HttpGet("lookups")]
    public async Task<IActionResult> Lookups(CancellationToken cancellationToken) => OkData(await ats.LookupsAsync(cancellationToken));

    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard(CancellationToken cancellationToken) => OkData(await ats.DashboardAsync(cancellationToken));

    [HttpGet("jobs/summary")]
    public async Task<IActionResult> JobSummary(CancellationToken cancellationToken) =>
        OkData(await ats.JobSummaryAsync(cancellationToken));

    [HttpGet("jobs")]
    public async Task<IActionResult> Jobs(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] string? hiringType,
        [FromQuery] string? department,
        [FromQuery] string? tab,
        CancellationToken cancellationToken) =>
        OkData(await ats.JobsAsync(search, status, hiringType, department, tab, cancellationToken));

    [HttpGet("jobs/{id:guid}")]
    public async Task<IActionResult> JobDetail(Guid id, CancellationToken cancellationToken) =>
        OkData(await ats.JobDetailAsync(id, cancellationToken));

    [HttpPost("jobs")]
    public async Task<IActionResult> CreateJob([FromBody] AtsJobWrite dto, CancellationToken cancellationToken) =>
        OkData(await ats.CreateJobAsync(dto, cancellationToken), "Job ID created.");

    [HttpPut("jobs/{id:guid}")]
    public async Task<IActionResult> UpdateJob(Guid id, [FromBody] AtsJobWrite dto, CancellationToken cancellationToken) =>
        OkData(await ats.UpdateJobAsync(id, dto, cancellationToken), "Requisition updated.");

    [HttpPost("jobs/{id:guid}/submit")]
    public async Task<IActionResult> SubmitJob(Guid id, CancellationToken cancellationToken) =>
        OkData(await ats.SubmitJobAsync(id, cancellationToken), "Submitted for approval.");

    [HttpPost("jobs/{id:guid}/decide")]
    public async Task<IActionResult> DecideJob(Guid id, [FromBody] AtsJobDecision dto, CancellationToken cancellationToken) =>
        OkData(await ats.DecideJobAsync(id, dto, cancellationToken));

    [HttpPost("jobs/{id:guid}/approve")]
    public async Task<IActionResult> ApproveJob(Guid id, CancellationToken cancellationToken) =>
        OkData(await ats.ApproveJobAsync(id, cancellationToken), "Requisition approved.");

    [HttpPost("jobs/{id:guid}/post")]
    public async Task<IActionResult> PostJob(Guid id, [FromBody] AtsPostLink? dto, CancellationToken cancellationToken) =>
        OkData(await ats.PostJobAsync(id, dto?.Link, cancellationToken), "Job posted.");

    [HttpPost("jobs/{id:guid}/close")]
    public async Task<IActionResult> CloseJob(Guid id, [FromBody] AtsJobClose? dto, CancellationToken cancellationToken) =>
        OkData(await ats.CloseJobAsync(id, dto ?? new AtsJobClose(null), cancellationToken), "Requisition closed.");

    [HttpPost("jobs/{id:guid}/assign-recruiter")]
    public async Task<IActionResult> AssignRecruiter(Guid id, [FromBody] AtsAssignRecruiter dto, CancellationToken cancellationToken) =>
        OkData(await ats.AssignRecruiterAsync(id, dto, cancellationToken), "Recruiter assigned.");

    [HttpGet("job-postings")]
    public async Task<IActionResult> JobPostings(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] string? department,
        CancellationToken cancellationToken) =>
        OkData(await ats.JobPostingsAsync(search, status, department, cancellationToken));

    [HttpGet("job-postings/{id:guid}")]
    public async Task<IActionResult> JobPosting(Guid id, CancellationToken cancellationToken) =>
        OkData(await ats.JobPostingAsync(id, cancellationToken));

    [HttpPost("job-postings")]
    public async Task<IActionResult> CreateJobPosting([FromBody] AtsJobPostingSave dto, CancellationToken cancellationToken) =>
        OkData(await ats.SaveJobPostingAsync(dto with { PostingId = null }, cancellationToken), "Job posting saved.");

    [HttpPut("job-postings/{id:guid}")]
    public async Task<IActionResult> UpdateJobPosting(Guid id, [FromBody] AtsJobPostingSave dto, CancellationToken cancellationToken) =>
        OkData(await ats.SaveJobPostingAsync(dto with { PostingId = id }, cancellationToken), "Job posting saved.");

    [HttpPost("job-postings/{id:guid}/close")]
    public async Task<IActionResult> CloseJobPosting(Guid id, CancellationToken cancellationToken) =>
        OkData(await ats.CloseJobPostingAsync(id, cancellationToken), "Job posting closed.");

    [HttpGet("applicants/summary")]
    public async Task<IActionResult> ApplicantSummary(CancellationToken cancellationToken) =>
        OkData(await ats.ApplicantSummaryAsync(cancellationToken));

    [HttpGet("applicants")]
    public async Task<IActionResult> Applicants(
        [FromQuery] string? search,
        [FromQuery] string? source,
        [FromQuery] string? stage,
        [FromQuery] Guid? jobId,
        [FromQuery] string? sort,
        [FromQuery] bool desc = true,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        [FromQuery] string? reachedStage = null,
        [FromQuery] string? timelineStage = null,
        CancellationToken cancellationToken = default) =>
        OkData(await ats.ApplicantsAsync(
            search, source, stage, jobId, sort, desc, page, pageSize, cancellationToken, from, to, reachedStage, timelineStage));

    [HttpPost("applicants")]
    public async Task<IActionResult> CreateApplicant([FromBody] AtsApplicantWrite dto, CancellationToken cancellationToken) =>
        OkData(await ats.CreateApplicantAsync(dto, cancellationToken), "Candidate saved.");

    [HttpPut("applicants/{id:guid}")]
    public async Task<IActionResult> UpdateApplicant(Guid id, [FromBody] AtsApplicantWrite dto, CancellationToken cancellationToken) =>
        OkData(await ats.UpdateApplicantAsync(id, dto, cancellationToken), "Candidate updated.");

    [HttpGet("applicants/import/template")]
    public async Task<IActionResult> ImportTemplate(CancellationToken cancellationToken)
    {
        var bytes = await ats.ApplicantImportTemplateAsync(cancellationToken);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "ats-applicants-template.xlsx");
    }

    [HttpPost("applicants/import/preview")]
    public async Task<IActionResult> ImportPreview(IFormFile file, CancellationToken cancellationToken)
    {
        if (file is null) return BadRequest(new { success = false, message = "Upload an Excel or CSV file." });
        await using var stream = file.OpenReadStream();
        return OkData(await ats.PreviewApplicantImportAsync(stream, file.FileName, cancellationToken));
    }

    [HttpPost("applicants/import")]
    public async Task<IActionResult> Import([FromBody] AtsImportBody dto, CancellationToken cancellationToken) =>
        OkData(await ats.ImportApplicantsAsync(dto.Csv, cancellationToken));

    [HttpPost("applicants/import/file")]
    public async Task<IActionResult> ImportFile(IFormFile file, [FromQuery] bool importValidOnly = true, CancellationToken cancellationToken = default)
    {
        if (file is null) return BadRequest(new { success = false, message = "Upload an Excel or CSV file." });
        await using var stream = file.OpenReadStream();
        return OkData(await ats.ImportApplicantsAsync(stream, file.FileName, importValidOnly, cancellationToken));
    }

    [HttpGet("applicants/referrals/summary")]
    public async Task<IActionResult> ReferralSummary(CancellationToken cancellationToken) =>
        OkData(await ats.ReferralSummaryAsync(cancellationToken));

    [HttpGet("applicants/referrals")]
    public async Task<IActionResult> Referrals(
        [FromQuery] string? search,
        [FromQuery] string? stage,
        [FromQuery] Guid? jobId,
        [FromQuery] string? employeeCode,
        CancellationToken cancellationToken) =>
        OkData(await ats.ReferralsAsync(search, stage, jobId, employeeCode, cancellationToken));

    [HttpGet("applicants/duplicates")]
    public async Task<IActionResult> Duplicates(CancellationToken cancellationToken) =>
        OkData(await ats.DuplicatesAsync(cancellationToken));

    [HttpPost("applicants/duplicates/merge")]
    public async Task<IActionResult> MergeDuplicates([FromBody] AtsDuplicateMerge dto, CancellationToken cancellationToken)
    {
        await ats.MergeCandidatesAsync(dto, cancellationToken);
        return OkData(true, "Candidates merged.");
    }

    [HttpPost("applicants/duplicates/dismiss")]
    public async Task<IActionResult> DismissDuplicate([FromBody] AtsDuplicateDismiss dto, CancellationToken cancellationToken)
    {
        await ats.DismissDuplicateAsync(dto, cancellationToken);
        return OkData(true, "Marked as not duplicate.");
    }

    [HttpGet("employees/resolve")]
    public async Task<IActionResult> ResolveEmployee([FromQuery] string code, CancellationToken cancellationToken) =>
        OkData(await ats.ResolveEmployeeAsync(code, cancellationToken));

    [HttpPost("candidates/{id:guid}/resume")]
    public async Task<IActionResult> UploadResume(Guid id, IFormFile file, CancellationToken cancellationToken)
    {
        await ats.UploadResumeAsync(id, file, cancellationToken);
        return OkData(true, "Resume uploaded.");
    }

    [HttpGet("applicants/{id:guid}")]
    public async Task<IActionResult> Profile(Guid id, CancellationToken cancellationToken) => OkData(await ats.ProfileAsync(id, cancellationToken));

    [HttpPost("applications/{id:guid}/move")]
    public async Task<IActionResult> Move(Guid id, [FromBody] AtsMove dto, CancellationToken cancellationToken)
    {
        await ats.MoveAsync(id, dto, cancellationToken);
        return OkData(true, "Stage updated.");
    }

    [HttpGet("interviews")]
    public async Task<IActionResult> Interviews(CancellationToken cancellationToken) => OkData(await ats.InterviewsAsync(cancellationToken));

    [HttpPost("interviews")]
    public async Task<IActionResult> Schedule([FromBody] AtsInterviewWrite dto, CancellationToken cancellationToken) =>
        OkData(await ats.ScheduleInterviewAsync(dto, cancellationToken), "Interview scheduled.");

    [HttpPost("interviews/{id:guid}/feedback")]
    public async Task<IActionResult> Feedback(Guid id, [FromBody] AtsFeedbackWrite dto, CancellationToken cancellationToken)
    {
        await ats.SubmitFeedbackAsync(id, dto, cancellationToken);
        return OkData(true, "Feedback submitted.");
    }

    [HttpGet("documents")]
    public async Task<IActionResult> Documents(CancellationToken cancellationToken) => OkData(await ats.DocumentsAsync(cancellationToken));

    [HttpPost("documents")]
    public async Task<IActionResult> AddDocument([FromBody] AtsDocumentWrite dto, CancellationToken cancellationToken) =>
        OkData(await ats.AddDocumentAsync(dto, cancellationToken), "Document recorded.");

    [HttpPost("documents/{id:guid}/verify")]
    public async Task<IActionResult> Verify(Guid id, [FromBody] AtsVerify dto, CancellationToken cancellationToken)
    {
        var emailSent = await ats.VerifyDocumentAsync(id, dto.Status, dto.Notes, dto.NotifyCandidate, cancellationToken);
        return OkData(new { emailSent }, emailSent ? "Document updated and candidate notified." : "Document updated.");
    }

    [HttpGet("documents/correction-emails/{applicationId:guid}")]
    public async Task<IActionResult> CorrectionEmails(Guid applicationId, CancellationToken cancellationToken) =>
        OkData(await ats.CorrectionEmailsAsync(applicationId, cancellationToken));

    [HttpPost("documents/request-correction")]
    public async Task<IActionResult> RequestCorrection([FromBody] AtsCorrectionRequest dto, CancellationToken cancellationToken)
    {
        var (flagged, emailSent) = await ats.RequestDocumentCorrectionAsync(dto.ApplicationId, dto.Notes, dto.NotifyCandidate, cancellationToken);
        var message = !dto.NotifyCandidate ? "Correction requested." : emailSent ? "Correction requested and candidate notified." : "Correction requested (email could not be sent).";
        return OkData(new { flagged, emailSent }, message);
    }

    [HttpGet("offers")]
    public async Task<IActionResult> Offers(CancellationToken cancellationToken) => OkData(await ats.OffersAsync(cancellationToken));

    [HttpPost("offers")]
    public async Task<IActionResult> CreateOffer([FromBody] AtsOfferWrite dto, CancellationToken cancellationToken) =>
        OkData(await ats.CreateOfferAsync(dto, cancellationToken), "Offer drafted.");

    [HttpPost("offers/{id:guid}/submit")]
    public async Task<IActionResult> SubmitOffer(Guid id, CancellationToken cancellationToken) =>
        OkData(await ats.SubmitOfferAsync(id, cancellationToken), "Offer submitted for approval.");

    [HttpPost("offers/{id:guid}/decide")]
    public async Task<IActionResult> Decide(Guid id, [FromBody] AtsOfferDecision dto, CancellationToken cancellationToken) =>
        OkData(await ats.DecideOfferAsync(id, dto, cancellationToken));

    [HttpPost("offers/{id:guid}/release")]
    public async Task<IActionResult> Release(Guid id, [FromBody] AtsOfferRelease? dto, CancellationToken cancellationToken) =>
        OkData(await ats.ReleaseOfferAsync(id, dto, cancellationToken), "Offer released.");

    [HttpPost("offers/{id:guid}/respond")]
    public async Task<IActionResult> Respond(Guid id, [FromBody] AtsOfferResponse dto, CancellationToken cancellationToken) =>
        OkData(await ats.RespondOfferAsync(id, dto, cancellationToken));

    [HttpPost("offers/{id:guid}/convert")]
    public async Task<IActionResult> Convert(Guid id, CancellationToken cancellationToken) =>
        OkData(await ats.ConvertAsync(id, cancellationToken), "Employee conversion completed.");

    [HttpGet("config")]
    public async Task<IActionResult> Config([FromQuery] string? category, CancellationToken cancellationToken) =>
        OkData(await ats.ConfigAsync(category, cancellationToken));

    [HttpPost("config")]
    public async Task<IActionResult> CreateConfig([FromBody] AtsConfigWrite dto, CancellationToken cancellationToken) =>
        OkData(await ats.SaveConfigAsync(null, dto, cancellationToken), "Configuration saved.");

    [HttpPut("config/{id:guid}")]
    public async Task<IActionResult> UpdateConfig(Guid id, [FromBody] AtsConfigWrite dto, CancellationToken cancellationToken) =>
        OkData(await ats.SaveConfigAsync(id, dto, cancellationToken), "Configuration saved.");

    [HttpGet("offer-letter-templates")]
    public async Task<IActionResult> OfferLetterTemplates(CancellationToken cancellationToken) =>
        OkData(await ats.OfferLetterTemplatesAsync(cancellationToken));

    [HttpGet("offer-letter-templates/{id:guid}")]
    public async Task<IActionResult> OfferLetterTemplate(Guid id, CancellationToken cancellationToken) =>
        OkData(await ats.OfferLetterTemplateAsync(id, cancellationToken));

    [HttpPost("offer-letter-templates")]
    public async Task<IActionResult> CreateOfferLetterTemplate([FromBody] AtsOfferLetterTemplateSave dto, CancellationToken cancellationToken) =>
        OkData(await ats.SaveOfferLetterTemplateAsync(dto with { TemplateId = null }, cancellationToken), "Offer letter template saved.");

    [HttpPut("offer-letter-templates/{id:guid}")]
    public async Task<IActionResult> UpdateOfferLetterTemplate(Guid id, [FromBody] AtsOfferLetterTemplateSave dto, CancellationToken cancellationToken) =>
        OkData(await ats.SaveOfferLetterTemplateAsync(dto with { TemplateId = id }, cancellationToken), "Offer letter template saved.");

    [HttpPost("offer-letter-templates/{id:guid}/default")]
    public async Task<IActionResult> SetDefaultOfferLetterTemplate(Guid id, CancellationToken cancellationToken) =>
        OkData(await ats.SetDefaultOfferLetterTemplateAsync(id, cancellationToken), "Default offer letter template updated.");

    [HttpPost("offer-letter-templates/{id:guid}/active")]
    public async Task<IActionResult> SetOfferLetterTemplateActive(Guid id, [FromBody] AtsOfferLetterActiveBody body, CancellationToken cancellationToken) =>
        OkData(await ats.SetOfferLetterTemplateActiveAsync(id, body.IsActive, cancellationToken), "Offer letter template status updated.");

    [HttpGet("offer-letter-templates/{id:guid}/preview.pdf")]
    public async Task<IActionResult> PreviewOfferLetterTemplatePdf(Guid id, CancellationToken cancellationToken)
    {
        var bytes = await ats.PreviewOfferLetterTemplatePdfAsync(id, cancellationToken);
        return File(bytes, "application/pdf", "offer-letter-preview.pdf");
    }

    [HttpGet("audit")]
    public async Task<IActionResult> Audit(CancellationToken cancellationToken) => OkData(await ats.AuditAsync(cancellationToken));

    [HttpGet("reports")]
    public async Task<IActionResult> Reports([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken cancellationToken) =>
        OkData(await ats.ReportAsync(from, to, cancellationToken));

    public sealed record AtsPostLink(string? Link);
    public sealed record AtsImportBody(string Csv);
    public sealed record AtsVerify(string Status, string? Notes, bool NotifyCandidate = false);
    public sealed record AtsCorrectionRequest(Guid ApplicationId, string Notes, bool NotifyCandidate = true);
    public sealed record AtsOfferLetterActiveBody(bool IsActive);
}
