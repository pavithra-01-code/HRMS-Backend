using System.Globalization;
using System.Text.Json;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Recruitment;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Recruitment;

public sealed partial class AtsService(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    IWebHostEnvironment env,
    IEmailSender emailSender,
    ILogger<AtsService> logger) : IAtsService
{
    public async Task<AtsLookups> LookupsAsync(CancellationToken cancellationToken)
    {
        var companyId = await EnsureDefaultsAsync(cancellationToken);
        var departments = await db.Departments.AsNoTracking()
            .Where(row => row.CompanyId == companyId)
            .OrderBy(row => row.Name)
            .Select(row => new AtsLookupItem(row.PublicId, row.Name, row.Code))
            .ToListAsync(cancellationToken);
        var designations = await db.Designations.AsNoTracking()
            .Where(row => row.CompanyId == companyId)
            .OrderBy(row => row.Name)
            .Select(row => new AtsLookupItem(row.PublicId, row.Name, row.Code))
            .ToListAsync(cancellationToken);
        var employees = await db.Employees.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.IsActive)
            .OrderBy(row => row.FirstName)
            .Select(row => new AtsLookupItem(row.PublicId, (row.FirstName + " " + row.LastName).Trim(), row.EmployeeCode))
            .Take(500)
            .ToListAsync(cancellationToken);
        var branches = await db.Branches.AsNoTracking()
            .Where(row => row.CompanyId == companyId)
            .OrderBy(row => row.Name)
            .Select(row => new AtsLookupItem(row.PublicId, row.Name, row.Code))
            .ToListAsync(cancellationToken);
        var config = await db.AtsConfigItems.AsNoTracking().Where(row => row.CompanyId == companyId && row.IsActive).ToListAsync(cancellationToken);
        return new AtsLookups(
            departments,
            designations,
            employees,
            branches,
            Names(config, "Stage", AtsWorkflow.DefaultStages),
            Names(config, "Source", ["Recruiter Upload", "Employee Referral", "Career Page"]),
            Names(config, "HiringType", ["New", "Replacement"]),
            ["Draft", "Approval Pending", "Approved", "Released", "Accepted", "Declined", "Withdrawn", "Expired"]);
    }

    public async Task<AtsDashboard> DashboardAsync(CancellationToken cancellationToken)
    {
        var companyId = await EnsureDefaultsAsync(cancellationToken);
        var jobs = await JobsAsync(null, null, null, null, null, cancellationToken);
        var apps = await db.JobApplications.AsNoTracking().Where(row => row.CompanyId == companyId).ToListAsync(cancellationToken);
        var interviews = await db.Interviews.AsNoTracking().Where(row => row.CompanyId == companyId).ToListAsync(cancellationToken);
        var offers = await db.OfferLetters.AsNoTracking().Where(row => row.CompanyId == companyId).ToListAsync(cancellationToken);
        var stages = (await LookupsAsync(cancellationToken)).Stages;
        var pipeline = stages.Select(stage => new AtsStageCount(stage, apps.Count(row => row.Stage == stage))).ToList();
        var hired = apps.Where(row => row.Stage == "Hired").ToList();
        decimal? days = hired.Count == 0 ? null : Math.Round((decimal)hired.Average(row => (DateTime.UtcNow - row.CreatedDate).TotalDays), 1);
        var tasks = new List<string>();
        var pendingFeedback = interviews.Count(row => row.FeedbackSubmittedAt == null && row.Status != "Cancelled");
        if (pendingFeedback > 0) tasks.Add($"{pendingFeedback} interview feedback pending");
        var pendingOffers = offers.Count(row => row.Status == "Approval Pending");
        if (pendingOffers > 0) tasks.Add($"{pendingOffers} offers awaiting approval");
        var pendingDocs = await db.CandidateDocuments.AsNoTracking().CountAsync(row => row.CompanyId == companyId && row.Status == "Pending", cancellationToken);
        if (pendingDocs > 0) tasks.Add($"{pendingDocs} documents awaiting verification");
        return new AtsDashboard(
            jobs.Count(row => row.Status == "Open"),
            apps.Count(row => row.Stage is not "Hired" and not "Rejected"),
            interviews.Count(row => row.FeedbackSubmittedAt == null && row.Status != "Cancelled"),
            pendingOffers,
            offers.Count(row => row.Status is "Released" or "Accepted"),
            hired.Count,
            days,
            pipeline,
            jobs.Take(5).ToList(),
            tasks);
    }

    // Job requisition APIs live in AtsService.Jobs.cs

    // Applicant Manager APIs live in AtsService.Applicants.cs


    public async Task MoveAsync(Guid applicationId, AtsMove dto, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var app = await db.JobApplications.FirstOrDefaultAsync(row => row.CompanyId == companyId && row.PublicId == applicationId, cancellationToken)
            ?? throw new KeyNotFoundException("Application not found.");
        var stages = (await db.AtsConfigItems.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.Category == "Stage" && row.IsActive)
            .OrderBy(row => row.SortOrder)
            .Select(row => row.Name)
            .ToListAsync(cancellationToken));
        if (!AtsWorkflow.CanMove(app.Stage, dto.ToStage, stages))
            throw new InvalidOperationException($"Cannot move from {app.Stage} to {dto.ToStage}.");
        if (dto.ToStage.Equals("Hired", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                "Hired/Joined is set only after Onboard converts the candidate to an employee. Accept the offer, then complete onboarding.");
        if (app.Stage == "Screening" && !dto.ToStage.Equals("Rejected", StringComparison.OrdinalIgnoreCase)
            && !dto.ToStage.Equals("On Hold", StringComparison.OrdinalIgnoreCase))
        {
            var candidate = await db.Candidates.AsNoTracking().FirstAsync(row => row.Id == app.CandidateId, cancellationToken);
            if (candidate.ResumeFileId is null)
                throw new InvalidOperationException("Resume is required before the candidate can move past screening.");
        }
        var from = app.Stage;
        app.Stage = dto.ToStage.Trim();
        app.ModifiedDate = DateTime.UtcNow;
        app.ModifiedBy = currentUser.UserId;
        db.ApplicationStageHistories.Add(new ApplicationStageHistory
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            JobApplicationId = app.Id,
            FromStage = from,
            ToStage = app.Stage,
            Reason = dto.Reason,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        });
        if (app.Stage == "Hired")
        {
            var job = await db.JobRequisitions.FirstAsync(row => row.Id == app.JobRequisitionId, cancellationToken);
            job.Filled += 1;
            if (job.Filled >= job.Openings) job.Status = "Closed";
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AtsInterviewRow>> InterviewsAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        return await InterviewRowsAsync(companyId, null, cancellationToken);
    }

    public async Task<AtsInterviewRow> ScheduleInterviewAsync(AtsInterviewWrite dto, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var app = await db.JobApplications.FirstOrDefaultAsync(row => row.CompanyId == companyId && row.PublicId == dto.ApplicationId, cancellationToken)
            ?? throw new KeyNotFoundException("Application not found.");
        var candidate = await db.Candidates.FirstAsync(row => row.Id == app.CandidateId, cancellationToken);
        var job = await db.JobRequisitions.AsNoTracking().FirstAsync(row => row.Id == app.JobRequisitionId, cancellationToken);
        var stage = string.IsNullOrWhiteSpace(dto.Stage) ? "L1 Interview" : dto.Stage.Trim();
        var panel = await ResolvePanelAsync(companyId, dto.PanelEmployeeIds, dto.Panel, cancellationToken);
        string? toEmail = null;
        if (dto.NotifyCandidate)
        {
            toEmail = string.IsNullOrWhiteSpace(dto.NotifyEmail) ? candidate.Email : dto.NotifyEmail.Trim();
            if (string.IsNullOrWhiteSpace(toEmail) || !toEmail.Contains('@'))
                throw new InvalidOperationException("Enter a valid personal email ID to notify the candidate.");
        }
        var interview = new Interview
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            CandidateId = app.CandidateId,
            JobApplicationId = app.Id,
            InterviewRound = stage.StartsWith("L2", StringComparison.OrdinalIgnoreCase) ? 2 : stage.StartsWith("HR", StringComparison.OrdinalIgnoreCase) ? 3 : 1,
            ScheduledDate = dto.When.Kind == DateTimeKind.Utc ? dto.When : DateTime.SpecifyKind(dto.When, DateTimeKind.Utc),
            InterviewType = dto.Mode,
            Status = "Scheduled",
            StageName = stage,
            PanelNames = panel.Names,
            InterviewerUserId = panel.Members.FirstOrDefault(member => member.UserId is not null)?.UserId,
            MeetingLink = dto.MeetingLink,
            Instructions = dto.Instructions,
            FeedbackDueAt = dto.When.AddHours(24),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        foreach (var member in panel.Members)
        {
            interview.PanelMembers.Add(new InterviewPanelMember
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                EmployeeId = member.EmployeeId,
                UserId = member.UserId,
                Name = member.Name,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });
        }
        db.Interviews.Add(interview);
        await db.SaveChangesAsync(cancellationToken);

        var panelUserIds = panel.Members.Where(member => member.UserId is not null).Select(member => member.UserId!.Value).Distinct().ToList();
        foreach (var panelUserId in panelUserIds)
        {
            db.Notifications.Add(new Notification
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                UserId = panelUserId,
                Title = "Interview panel assignment",
                Message = $"You are on the panel for {stage} with {Name(candidate)} ({job.JobCode}) on {interview.ScheduledDate:dd MMM yyyy, HH:mm} UTC.",
                Link = "/recruitment/ats/interviews",
                Category = "Recruitment",
                CreatedDate = DateTime.UtcNow
            });
        }
        if (panelUserIds.Count > 0) await db.SaveChangesAsync(cancellationToken);

        if (dto.NotifyCandidate && toEmail is not null)
        {
            var notifyResult = await NotifyCandidateInterviewAsync(
                toEmail, Name(candidate), job.JobCode, job.Title, stage, interview.ScheduledDate,
                dto.Mode, dto.MeetingLink, panel.Names, dto.Instructions, cancellationToken);
            await AuditAsync(companyId, "Interview", interview.PublicId, "NotifyCandidate", null,
                $"{toEmail};{notifyResult}", cancellationToken);
            if (notifyResult == "sent")
                logger.LogInformation("Interview {InterviewId} notification sent to {Email}.", interview.PublicId, toEmail);
        }

        return (await InterviewRowsAsync(companyId, app.Id, cancellationToken)).First(item => item.Id == interview.PublicId);
    }

    async Task<string> NotifyCandidateInterviewAsync(
        string toEmail,
        string candidateName,
        string? jobCode,
        string jobTitle,
        string stage,
        DateTime when,
        string? mode,
        string? meetingLink,
        string? panel,
        string? instructions,
        CancellationToken cancellationToken)
    {
        var whenLocal = when.Kind == DateTimeKind.Utc ? when.ToLocalTime() : when;
        var subject = $"Interview scheduled — {stage} · {jobCode ?? jobTitle}";
        var linkBlock = string.IsNullOrWhiteSpace(meetingLink)
            ? ""
            : $"<p><strong>Meeting link:</strong> <a href=\"{System.Net.WebUtility.HtmlEncode(meetingLink)}\">{System.Net.WebUtility.HtmlEncode(meetingLink)}</a></p>";
        var html = $"""
            <p>Hi {System.Net.WebUtility.HtmlEncode(candidateName)},</p>
            <p>Your interview has been scheduled for <strong>{System.Net.WebUtility.HtmlEncode(jobTitle)}</strong> ({System.Net.WebUtility.HtmlEncode(jobCode ?? "")}).</p>
            <ul>
              <li><strong>Stage:</strong> {System.Net.WebUtility.HtmlEncode(stage)}</li>
              <li><strong>Date &amp; time:</strong> {whenLocal:ddd, dd MMM yyyy hh:mm tt}</li>
              <li><strong>Mode:</strong> {System.Net.WebUtility.HtmlEncode(mode ?? "—")}</li>
              <li><strong>Panel:</strong> {System.Net.WebUtility.HtmlEncode(panel ?? "—")}</li>
            </ul>
            {linkBlock}
            <p>{System.Net.WebUtility.HtmlEncode(instructions ?? "")}</p>
            <p>Please join on time. Reply to this email if you need to reschedule.</p>
            """;
        if (!emailSender.IsConfigured)
        {
            logger.LogWarning("Interview invite for {Email} was not sent because email is not configured.", toEmail);
            return "skipped-not-configured";
        }
        try
        {
            await emailSender.SendAsync(toEmail, subject, html, cancellationToken);
            return "sent";
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to notify candidate at {Email}", toEmail);
            return "failed";
        }
    }

    public async Task SubmitFeedbackAsync(Guid interviewId, AtsFeedbackWrite dto, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var row = await db.Interviews.FirstOrDefaultAsync(item => item.CompanyId == companyId && item.PublicId == interviewId, cancellationToken)
            ?? throw new KeyNotFoundException("Interview not found.");
        if (row.JobApplicationId is long applicationId)
        {
            var app = await db.JobApplications.AsNoTracking().FirstOrDefaultAsync(item => item.Id == applicationId, cancellationToken);
            if (app?.Stage == "Screening")
            {
                var candidate = await db.Candidates.AsNoTracking().FirstAsync(item => item.Id == row.CandidateId, cancellationToken);
                if (candidate.ResumeFileId is null)
                    throw new InvalidOperationException("Resume is required before screening feedback can be submitted.");
            }
        }
        row.Rating = dto.Rating;
        row.Feedback = dto.Feedback ?? dto.Remarks;
        row.Strengths = dto.Strengths;
        row.Weaknesses = dto.Weaknesses;
        row.Recommendation = dto.Recommendation;
        row.FeedbackSubmittedAt = DateTime.UtcNow;
        row.Status = "Completed";
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AtsDocumentRow>> DocumentsAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var requirements = await db.AtsConfigItems.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.Category == "DocumentRequirement" && row.IsActive)
            .Select(row => row.Name)
            .ToListAsync(cancellationToken);
        var rows = await (from doc in db.CandidateDocuments.AsNoTracking()
                          join candidate in db.Candidates.AsNoTracking() on doc.CandidateId equals candidate.Id
                          where doc.CompanyId == companyId && !doc.IsArchived
                          orderby doc.CreatedDate descending
                          select new { doc, candidate }).Take(400).ToListAsync(cancellationToken);
        var candidateIds = rows.Select(row => row.candidate.Id).Distinct().ToList();
        var apps = await (from app in db.JobApplications.AsNoTracking()
                          join job in db.JobRequisitions.AsNoTracking() on app.JobRequisitionId equals job.Id
                          where app.CompanyId == companyId && candidateIds.Contains(app.CandidateId)
                          orderby app.CreatedDate descending
                          select new { app, job }).ToListAsync(cancellationToken);
        return rows.Select(row =>
        {
            var linked = apps.FirstOrDefault(item => item.app.CandidateId == row.candidate.Id);
            return new AtsDocumentRow(
                row.doc.PublicId,
                linked?.app.PublicId,
                Name(row.candidate),
                row.candidate.Email,
                linked?.job.JobCode,
                linked?.job.Title,
                row.doc.DocumentType,
                row.doc.DocumentName,
                row.doc.Status,
                row.doc.Notes,
                requirements.Contains(row.doc.DocumentType));
        }).ToList();
    }

    public async Task<AtsDocumentRow> AddDocumentAsync(AtsDocumentWrite dto, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var app = await db.JobApplications.FirstOrDefaultAsync(row => row.CompanyId == companyId && row.PublicId == dto.ApplicationId, cancellationToken)
            ?? throw new KeyNotFoundException("Application not found.");
        var job = await db.JobRequisitions.AsNoTracking().FirstAsync(row => row.Id == app.JobRequisitionId, cancellationToken);
        var doc = new CandidateDocument
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            CandidateId = app.CandidateId,
            DocumentType = dto.DocumentType.Trim(),
            DocumentName = dto.Name,
            Status = "Pending",
            Notes = dto.Notes,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.CandidateDocuments.Add(doc);
        await db.SaveChangesAsync(cancellationToken);
        var candidate = await db.Candidates.AsNoTracking().FirstAsync(row => row.Id == app.CandidateId, cancellationToken);
        return new AtsDocumentRow(
            doc.PublicId, app.PublicId, Name(candidate), candidate.Email, job.JobCode, job.Title,
            doc.DocumentType, doc.DocumentName, doc.Status, doc.Notes, true);
    }

    public async Task<bool> VerifyDocumentAsync(Guid id, string status, string? notes, bool notifyCandidate, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var row = await db.CandidateDocuments.FirstOrDefaultAsync(item => item.CompanyId == companyId && item.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Document not found.");
        var allowed = new[] { "Pending", "Verified", "Rejected", "Correction" };
        if (!allowed.Contains(status)) throw new InvalidOperationException("Unknown document status.");
        row.Status = status;
        var trimmedNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        row.Notes = status == "Verified"
            ? trimmedNotes
            : trimmedNotes ?? (status == "Correction" ? "Correction required" : row.Notes);
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);

        if (status != "Correction" || !notifyCandidate) return false;
        return await SendCorrectionEmailAsync(companyId, row.CandidateId, new[] { row }, cancellationToken);
    }

    public async Task<(int Flagged, bool EmailSent)> RequestDocumentCorrectionAsync(Guid applicationId, string notes, bool notifyCandidate, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var trimmedNotes = notes?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedNotes)) throw new InvalidOperationException("Enter the correction needed before requesting correction.");
        var app = await db.JobApplications.AsNoTracking().FirstOrDefaultAsync(row => row.CompanyId == companyId && row.PublicId == applicationId, cancellationToken)
            ?? throw new KeyNotFoundException("Application not found.");

        var docs = await db.CandidateDocuments
            .Where(row => row.CompanyId == companyId && row.CandidateId == app.CandidateId && !row.IsArchived)
            .ToListAsync(cancellationToken);
        var toFlag = docs.Where(doc => doc.Status != "Correction").ToList();
        foreach (var doc in toFlag)
        {
            doc.Status = "Correction";
            doc.Notes = trimmedNotes;
            doc.ModifiedDate = DateTime.UtcNow;
            doc.ModifiedBy = currentUser.UserId;
        }
        await db.SaveChangesAsync(cancellationToken);

        // One email for the whole request, listing every document currently awaiting correction.
        var allFlagged = docs.Where(doc => doc.Status == "Correction").OrderBy(doc => doc.DocumentType).ToList();
        if (!notifyCandidate) return (allFlagged.Count, false);
        var emailSent = await SendCorrectionEmailAsync(companyId, app.CandidateId, allFlagged, cancellationToken);
        return (allFlagged.Count, emailSent);
    }

    async Task<bool> SendCorrectionEmailAsync(long companyId, long candidateId, IReadOnlyList<CandidateDocument> flagged, CancellationToken cancellationToken)
    {
        if (flagged.Count == 0) return false;
        var lead = flagged[0];
        var candidate = await db.Candidates.AsNoTracking().FirstOrDefaultAsync(item => item.Id == candidateId, cancellationToken);
        var toEmail = candidate?.Email?.Trim();
        if (string.IsNullOrWhiteSpace(toEmail) || !toEmail.Contains('@')) return false;

        var job = await (from app in db.JobApplications.AsNoTracking()
                         join req in db.JobRequisitions.AsNoTracking() on app.JobRequisitionId equals req.Id
                         where app.CompanyId == companyId && app.CandidateId == candidateId
                         orderby app.Id descending
                         select new { req.JobCode, req.Title }).FirstOrDefaultAsync(cancellationToken);
        var jobLabel = job is null ? null : string.IsNullOrWhiteSpace(job.JobCode) ? job.Title : $"{job.Title} ({job.JobCode})";
        var candidateName = candidate is null ? "Candidate" : Name(candidate);
        var subject = flagged.Count == 1
            ? $"Document correction required — {lead.DocumentType}"
            : $"Document corrections required ({flagged.Count} items)";
        var jobLine = string.IsNullOrWhiteSpace(jobLabel)
            ? ""
            : $" for <strong>{System.Net.WebUtility.HtmlEncode(jobLabel)}</strong>";
        var defaultNote = "Please re-upload a clear, valid copy.";
        var itemsHtml = string.Concat(flagged.Select(doc =>
        {
            var fileName = string.IsNullOrWhiteSpace(doc.DocumentName) ? "" : $" <span>({System.Net.WebUtility.HtmlEncode(doc.DocumentName)})</span>";
            return $"<li><strong>{System.Net.WebUtility.HtmlEncode(doc.DocumentType)}</strong>{fileName}: {System.Net.WebUtility.HtmlEncode(doc.Notes ?? defaultNote)}</li>";
        }));
        var itemsText = string.Join("\n", flagged.Select(doc => $"- {doc.DocumentType}: {doc.Notes ?? defaultNote}"));
        var html = $"""
            <p>Hi {System.Net.WebUtility.HtmlEncode(candidateName)},</p>
            <p>Our recruitment team reviewed your submitted documents{jobLine} and needs the following corrected:</p>
            <ul>{itemsHtml}</ul>
            <p>Please re-upload the corrected documents at your earliest convenience.</p>
            <p>Regards,<br/>Recruitment Team</p>
            """;
        var text = $"Hi {candidateName},\n\nOur recruitment team needs the following corrected:\n{itemsText}\n\nPlease re-upload the corrected documents at your earliest convenience.\n\nRegards,\nRecruitment Team";

        if (!emailSender.IsConfigured)
        {
            logger.LogWarning("Document correction email for {Email} was not sent because email is not configured.", toEmail);
            await StoreCorrectionEmailAsync(companyId, lead.PublicId, toEmail, subject, html, flagged.Count, "not_configured", cancellationToken);
            return false;
        }

        try
        {
            await emailSender.SendAsync(toEmail, subject, html, cancellationToken);
            await StoreCorrectionEmailAsync(companyId, lead.PublicId, toEmail, subject, html, flagged.Count, "sent", cancellationToken);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Document correction email failed for candidate {CandidateId} to {Email}.", candidateId, toEmail);
            await StoreCorrectionEmailAsync(companyId, lead.PublicId, toEmail, subject, html, flagged.Count, "failed", cancellationToken);
            return false;
        }
    }

    async Task StoreCorrectionEmailAsync(long companyId, Guid documentId, string toEmail, string subject, string html, int items, string status, CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.Serialize(new CorrectionEmailPayload(toEmail, subject, html, items, status, DateTime.UtcNow));
        await AuditAsync(companyId, "Document", documentId, "NotifyCorrection", null, payload, cancellationToken);
    }

    public async Task<IReadOnlyList<AtsCorrectionEmailRow>> CorrectionEmailsAsync(Guid applicationId, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var app = await db.JobApplications.AsNoTracking().FirstOrDefaultAsync(row => row.CompanyId == companyId && row.PublicId == applicationId, cancellationToken)
            ?? throw new KeyNotFoundException("Application not found.");
        var documentIds = await db.CandidateDocuments.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.CandidateId == app.CandidateId)
            .Select(row => row.PublicId)
            .ToListAsync(cancellationToken);
        var audits = await db.AtsAudits.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.Category == "Document" && row.Action == "NotifyCorrection"
                && row.EntityPublicId != null && documentIds.Contains(row.EntityPublicId!.Value))
            .OrderByDescending(row => row.CreatedDate)
            .Take(50)
            .ToListAsync(cancellationToken);

        var rows = new List<AtsCorrectionEmailRow>();
        foreach (var audit in audits)
        {
            // Rows written before email bodies were stored have no parseable payload; skip them.
            CorrectionEmailPayload? payload;
            try { payload = JsonSerializer.Deserialize<CorrectionEmailPayload>(audit.UpdatedJson ?? ""); }
            catch (JsonException) { continue; }
            if (payload is null) continue;
            rows.Add(new AtsCorrectionEmailRow(audit.PublicId, payload.SentAt, payload.To, payload.Subject, payload.Html, payload.Status, payload.Items));
        }
        return rows;
    }

    internal sealed record CorrectionEmailPayload(string To, string Subject, string Html, int Items, string Status, DateTime SentAt);

    public async Task<IReadOnlyList<AtsOfferRow>> OffersAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var rows = await (from offer in db.OfferLetters.AsNoTracking()
                          join candidate in db.Candidates.AsNoTracking() on offer.CandidateId equals candidate.Id into candidates
                          from candidate in candidates.DefaultIfEmpty()
                          join job in db.JobRequisitions.AsNoTracking() on offer.DesignationId equals job.DesignationId into jobs
                          where offer.CompanyId == companyId
                          orderby offer.OfferDate descending
                          select new { offer, candidate }).Take(300).ToListAsync(cancellationToken);
        var apps = await db.JobApplications.AsNoTracking().Where(row => row.CompanyId == companyId).ToListAsync(cancellationToken);
        var jobsById = await db.JobRequisitions.AsNoTracking().Where(row => row.CompanyId == companyId).ToDictionaryAsync(row => row.Id, cancellationToken);
        var departments = await db.Departments.AsNoTracking().Where(row => row.CompanyId == companyId)
            .ToDictionaryAsync(row => row.Id, row => row.Name, cancellationToken);
        return rows.Select(row =>
        {
            var app = apps.FirstOrDefault(item => item.Id == row.offer.JobApplicationId);
            JobRequisition? job = null;
            if (app is not null) jobsById.TryGetValue(app.JobRequisitionId, out job);
            string? department = null;
            if (job?.DepartmentId is long departmentId) departments.TryGetValue(departmentId, out department);
            return MapOffer(
                row.offer,
                row.candidate is null ? "Candidate" : Name(row.candidate),
                row.candidate?.Email,
                job?.JobCode,
                job?.Title,
                department);
        }).ToList();
    }

    public async Task<AtsOfferRow> CreateOfferAsync(AtsOfferWrite dto, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        if (dto.Ctc <= 0) throw new InvalidOperationException("Proposed CTC is required.");
        var app = await db.JobApplications.FirstOrDefaultAsync(row => row.CompanyId == companyId && row.PublicId == dto.ApplicationId, cancellationToken)
            ?? throw new KeyNotFoundException("Application not found.");
        var job = await db.JobRequisitions.FirstAsync(row => row.Id == app.JobRequisitionId, cancellationToken);
        var previous = await db.OfferLetters.Where(row => row.JobApplicationId == app.Id).OrderByDescending(row => row.RevisionNumber).FirstOrDefaultAsync(cancellationToken);
        var offer = new OfferLetter
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            CandidateId = app.CandidateId,
            JobApplicationId = app.Id,
            OfferNumber = $"OFR-{job.JobCode}-{(previous?.RevisionNumber ?? 0) + 1}",
            OfferDate = DateOnly.FromDateTime(DateTime.UtcNow),
            JoinDate = dto.JoinDate,
            DesignationId = job.DesignationId,
            DepartmentId = job.DepartmentId,
            OfferedSalary = dto.Ctc,
            Status = dto.SubmitForApproval ? "Approval Pending" : "Draft",
            ExpiryDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(dto.ValidityDays <= 0 ? 7 : dto.ValidityDays)),
            BreakupJson = dto.BreakupJson,
            RevisionNumber = (previous?.RevisionNumber ?? 0) + 1,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.OfferLetters.Add(offer);
        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync(companyId, "Offer", offer.PublicId, offer.Status == "Approval Pending" ? "Submitted" : "Draft", null, null, cancellationToken);
        var candidate = await db.Candidates.AsNoTracking().FirstAsync(row => row.Id == app.CandidateId, cancellationToken);
        string? department = null;
        if (job.DepartmentId is long departmentId)
            department = await db.Departments.AsNoTracking().Where(row => row.Id == departmentId).Select(row => row.Name).FirstOrDefaultAsync(cancellationToken);
        return MapOffer(offer, Name(candidate), candidate.Email, job.JobCode, job.Title, department);
    }

    public async Task<AtsOfferRow> SubmitOfferAsync(Guid id, CancellationToken cancellationToken)
    {
        var offer = await RequireOfferAsync(id, cancellationToken);
        if (offer.Status is not ("Draft" or "Withdrawn"))
            throw new InvalidOperationException("Only draft offers can be submitted for approval.");
        var previous = offer.Status;
        offer.Status = "Approval Pending";
        offer.ModifiedDate = DateTime.UtcNow;
        offer.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync(offer.CompanyId, "Offer", offer.PublicId, "Submitted", previous, null, cancellationToken);
        return (await OffersAsync(cancellationToken)).First(row => row.Id == offer.PublicId);
    }

    public async Task<AtsOfferRow> DecideOfferAsync(Guid id, AtsOfferDecision dto, CancellationToken cancellationToken)
    {
        var offer = await RequireOfferAsync(id, cancellationToken);
        if (dto.RequestChanges)
        {
            if (offer.Status is not ("Draft" or "Approval Pending" or "Approved"))
                throw new InvalidOperationException("Only pending or approved offers can be sent back for changes.");
            var previous = offer.Status;
            offer.Status = "Draft";
            offer.ModifiedDate = DateTime.UtcNow;
            offer.ModifiedBy = currentUser.UserId;
            await db.SaveChangesAsync(cancellationToken);
            await AuditAsync(offer.CompanyId, "Offer", offer.PublicId, "RequestChanges", previous, dto.Remarks, cancellationToken);
            return (await OffersAsync(cancellationToken)).First(row => row.Id == offer.PublicId);
        }

        if (offer.Status is not ("Draft" or "Approval Pending"))
            throw new InvalidOperationException("Only draft or pending offers can be decided.");
        offer.Status = dto.Approve
            ? (dto.Release ? "Released" : "Approved")
            : "Withdrawn";
        offer.ModifiedDate = DateTime.UtcNow;
        offer.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync(offer.CompanyId, "Offer", offer.PublicId, offer.Status, null, dto.Remarks, cancellationToken);
        if (dto.Approve && dto.Release && dto.NotifyCandidate)
            await NotifyOfferReleaseAsync(offer, dto.NotifyEmail, dto.Remarks, cancellationToken);
        return (await OffersAsync(cancellationToken)).First(row => row.Id == offer.PublicId);
    }

    public async Task<AtsOfferRow> ReleaseOfferAsync(Guid id, AtsOfferRelease? dto, CancellationToken cancellationToken)
    {
        var offer = await RequireOfferAsync(id, cancellationToken);
        if (offer.Status is not ("Approved" or "Approval Pending"))
            throw new InvalidOperationException("Approve the offer before releasing it. Releasing an offer does not create a payroll record.");
        if (offer.Status == "Approval Pending")
        {
            offer.Status = "Approved";
            await AuditAsync(offer.CompanyId, "Offer", offer.PublicId, "Approved", "Approval Pending", "Auto-approved on release", cancellationToken);
        }
        offer.Status = "Released";
        offer.ModifiedDate = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync(offer.CompanyId, "Offer", offer.PublicId, "Released", "Approved", dto?.Remarks, cancellationToken);
        if (dto?.NotifyCandidate == true)
            await NotifyOfferReleaseAsync(offer, dto.NotifyEmail, dto.Remarks, cancellationToken);
        return (await OffersAsync(cancellationToken)).First(row => row.Id == offer.PublicId);
    }

    async Task NotifyOfferReleaseAsync(OfferLetter offer, string? notifyEmail, string? remarks, CancellationToken cancellationToken)
    {
        var candidate = await db.Candidates.AsNoTracking().FirstAsync(row => row.Id == offer.CandidateId, cancellationToken);
        var toEmail = string.IsNullOrWhiteSpace(notifyEmail) ? candidate.Email : notifyEmail.Trim();
        if (string.IsNullOrWhiteSpace(toEmail) || !toEmail.Contains('@'))
            throw new InvalidOperationException("Enter a valid personal email ID to notify the candidate.");

        string jobTitle = "the role";
        if (offer.JobApplicationId is long applicationId)
        {
            var app = await db.JobApplications.AsNoTracking().FirstOrDefaultAsync(row => row.Id == applicationId, cancellationToken);
            if (app is not null)
            {
                var job = await db.JobRequisitions.AsNoTracking().FirstOrDefaultAsync(row => row.Id == app.JobRequisitionId, cancellationToken);
                if (!string.IsNullOrWhiteSpace(job?.Title)) jobTitle = job.Title;
            }
        }

        var subject = $"Job offer — {jobTitle}";
        var joinText = offer.JoinDate is DateOnly joinDate ? joinDate.ToString("dd MMM yyyy") : "To be confirmed";
        var html = $"""
            <p>Hi {System.Net.WebUtility.HtmlEncode(Name(candidate))},</p>
            <p>We are pleased to share your offer for <strong>{System.Net.WebUtility.HtmlEncode(jobTitle)}</strong>.</p>
            <ul>
              <li><strong>Proposed CTC:</strong> {offer.OfferedSalary:N0}</li>
              <li><strong>Offer date:</strong> {offer.OfferDate:dd MMM yyyy}</li>
              <li><strong>Proposed joining date:</strong> {System.Net.WebUtility.HtmlEncode(joinText)}</li>
            </ul>
            <p>{System.Net.WebUtility.HtmlEncode(remarks ?? "Please review the offer and share your response.")}</p>
            <p>The offer letter PDF is attached. Reply to this email if you have any questions.</p>
            """;

        IReadOnlyList<EmailAttachment> attachments = Array.Empty<EmailAttachment>();
        try
        {
            var built = await BuildReleasedOfferLetterPdfAsync(offer, candidate, jobTitle, cancellationToken);
            if (built is not null)
                attachments = [new EmailAttachment(built.Value.FileName, "application/pdf", built.Value.Pdf)];
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not build offer letter PDF for offer {OfferId}", offer.PublicId);
        }

        string notifyResult;
        if (!emailSender.IsConfigured)
        {
            logger.LogWarning("Offer release for {Email} was not emailed because email is not configured.", toEmail);
            notifyResult = "skipped-not-configured";
        }
        else
        {
            try
            {
                await emailSender.SendAsync(toEmail, subject, html, attachments, cancellationToken);
                notifyResult = attachments.Count > 0 ? "sent-with-pdf" : "sent";
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to notify candidate at {Email} about offer release", toEmail);
                notifyResult = "failed";
            }
        }
        await AuditAsync(offer.CompanyId, "Offer", offer.PublicId, "NotifyCandidate", null, $"{toEmail};{notifyResult}", cancellationToken);
    }

    public async Task<AtsOfferRow> RespondOfferAsync(Guid id, AtsOfferResponse dto, CancellationToken cancellationToken)
    {
        var offer = await RequireOfferAsync(id, cancellationToken);
        if (offer.Status != "Released") throw new InvalidOperationException("Only a released offer can record a candidate response.");
        var response = dto.Response?.Trim() ?? "";
        if (response is not ("Accepted" or "Declined")) throw new InvalidOperationException("Response must be Accepted or Declined.");
        offer.Status = response;
        offer.CandidateResponse = response;
        offer.JoinDate = dto.JoinDate ?? offer.JoinDate;
        offer.ModifiedDate = DateTime.UtcNow;

        // Offer Accepted ≠ Hired. Candidate becomes eligible for Onboard invitations only.
        if (response == "Accepted" && offer.CandidateId is long candidateId)
        {
            var candidate = await db.Candidates.FirstOrDefaultAsync(row => row.Id == candidateId, cancellationToken);
            if (candidate is not null && candidate.Status != "Hired")
                candidate.Status = "OfferAccepted";
        }

        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync(offer.CompanyId, "Offer", offer.PublicId, "CandidateResponse", null, response, cancellationToken);
        return (await OffersAsync(cancellationToken)).First(row => row.Id == offer.PublicId);
    }

    public Task<AtsConvertResult> ConvertAsync(Guid offerId, CancellationToken cancellationToken)
    {
        // Hard gate: ATS must not create employees. Onboard ConvertToEmployee is the only path.
        throw new InvalidOperationException(
            "Employee creation is blocked from ATS. After offer acceptance, create and complete an Onboard invitation, then use Onboard → Convert to Employee. ATS will mark Hired only after that conversion.");
    }

    public async Task<IReadOnlyList<AtsConfigRow>> ConfigAsync(string? category, CancellationToken cancellationToken)
    {
        var companyId = await EnsureDefaultsAsync(cancellationToken);
        var query = db.AtsConfigItems.AsNoTracking().Where(row => row.CompanyId == companyId);
        if (!string.IsNullOrWhiteSpace(category)) query = query.Where(row => row.Category == category);
        return await query.OrderBy(row => row.Category).ThenBy(row => row.SortOrder).ThenBy(row => row.Name)
            .Select(row => new AtsConfigRow(row.PublicId, row.Category, row.Code, row.Name, row.PayloadJson, row.IsActive, row.SortOrder))
            .ToListAsync(cancellationToken);
    }

    public async Task<AtsConfigRow> SaveConfigAsync(Guid? id, AtsConfigWrite dto, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        if (string.IsNullOrWhiteSpace(dto.Category) || string.IsNullOrWhiteSpace(dto.Code) || string.IsNullOrWhiteSpace(dto.Name))
            throw new InvalidOperationException("Category, code and name are required.");
        AtsConfigItem row;
        string? previous = null;
        if (id is Guid publicId)
        {
            row = await db.AtsConfigItems.FirstOrDefaultAsync(item => item.CompanyId == companyId && item.PublicId == publicId, cancellationToken)
                ?? throw new KeyNotFoundException("Configuration not found.");
            previous = JsonSerializer.Serialize(new { row.Name, row.PayloadJson, row.IsActive });
        }
        else
        {
            if (await db.AtsConfigItems.AnyAsync(item => item.CompanyId == companyId && item.Category == dto.Category && item.Code == dto.Code, cancellationToken))
                throw new InvalidOperationException("That configuration code already exists.");
            row = new AtsConfigItem { PublicId = Guid.NewGuid(), CompanyId = companyId, CreatedDate = DateTime.UtcNow, CreatedBy = currentUser.UserId };
            db.AtsConfigItems.Add(row);
        }
        row.Category = dto.Category.Trim();
        row.Code = dto.Code.Trim();
        row.Name = dto.Name.Trim();
        row.PayloadJson = string.IsNullOrWhiteSpace(dto.PayloadJson) ? "{}" : dto.PayloadJson;
        row.IsActive = dto.IsActive;
        row.SortOrder = dto.SortOrder;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync(companyId, dto.Category, row.PublicId, id is null ? "Created" : "Updated", previous, row.PayloadJson, cancellationToken);
        return new AtsConfigRow(row.PublicId, row.Category, row.Code, row.Name, row.PayloadJson, row.IsActive, row.SortOrder);
    }

    public async Task<IReadOnlyList<AtsAuditRow>> AuditAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        return await db.AtsAudits.AsNoTracking().Where(row => row.CompanyId == companyId)
            .OrderByDescending(row => row.CreatedDate).Take(200)
            .Select(row => new AtsAuditRow(row.PublicId, row.Category, row.Action, row.PreviousJson, row.UpdatedJson, row.CreatedDate))
            .ToListAsync(cancellationToken);
    }

    public async Task<AtsReport> ReportAsync(DateTime? from, DateTime? to, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var end = to ?? DateTime.UtcNow.AddDays(1);
        var start = from ?? end.AddMonths(-1);
        if (end <= start) end = start.AddDays(1);
        var span = end - start;
        var prevEnd = start;
        var prevStart = start - span;

        var apps = await db.JobApplications.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.CreatedDate >= start && row.CreatedDate < end)
            .ToListAsync(cancellationToken);
        var prevApps = await db.JobApplications.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.CreatedDate >= prevStart && row.CreatedDate < prevEnd)
            .ToListAsync(cancellationToken);
        var jobs = await JobsAsync(null, null, null, null, null, cancellationToken);
        var interviews = await db.Interviews.AsNoTracking()
            .CountAsync(row => row.CompanyId == companyId && row.ScheduledDate >= start && row.ScheduledDate < end, cancellationToken);
        var prevInterviews = await db.Interviews.AsNoTracking()
            .CountAsync(row => row.CompanyId == companyId && row.ScheduledDate >= prevStart && row.ScheduledDate < prevEnd, cancellationToken);
        var offerRows = await db.OfferLetters.AsNoTracking()
            .Where(row => row.CompanyId == companyId
                && row.OfferDate >= DateOnly.FromDateTime(start)
                && row.OfferDate < DateOnly.FromDateTime(end)
                && (row.Status == "Released" || row.Status == "Accepted" || row.Status == "Declined"))
            .ToListAsync(cancellationToken);
        var prevOffers = await db.OfferLetters.AsNoTracking()
            .CountAsync(row => row.CompanyId == companyId
                && row.OfferDate >= DateOnly.FromDateTime(prevStart)
                && row.OfferDate < DateOnly.FromDateTime(prevEnd)
                && (row.Status == "Released" || row.Status == "Accepted" || row.Status == "Declined"), cancellationToken);
        var hired = apps.Where(row => row.Stage == "Hired").ToList();
        var prevHired = prevApps.Where(row => row.Stage == "Hired").ToList();
        decimal? days = hired.Count == 0 ? null : Math.Round((decimal)hired.Average(row => (end - row.CreatedDate).TotalDays), 1);
        decimal? prevDays = prevHired.Count == 0 ? null : Math.Round((decimal)prevHired.Average(row => (prevEnd - row.CreatedDate).TotalDays), 1);

        var appIds = apps.Select(row => row.Id).ToList();
        var histories = appIds.Count == 0
            ? []
            : await db.ApplicationStageHistories.AsNoTracking()
                .Where(row => appIds.Contains(row.JobApplicationId))
                .OrderBy(row => row.CreatedDate)
                .ToListAsync(cancellationToken);

        var funnel = BuildFunnel(apps, histories);
        var sources = apps.GroupBy(row => row.Source ?? "Unknown")
            .Select(group => new AtsSourceCount(group.Key, group.Count()))
            .OrderByDescending(row => row.Count)
            .ToList();
        var jobRows = jobs.Select(job =>
        {
            var conversion = job.Applicants <= 0 ? 0m : Math.Round((decimal)job.Filled * 100m / job.Applicants, 1);
            return new AtsJobReportRow(job.JobCode, job.Title, job.Openings, job.Applicants, job.Filled, job.Status, conversion);
        }).OrderByDescending(row => row.Applicants).ToList();
        var timeline = BuildStageTimeline(histories);
        var pendingFeedback = await db.Interviews.AsNoTracking()
            .CountAsync(row => row.CompanyId == companyId
                && row.FeedbackSubmittedAt == null
                && row.FeedbackDueAt != null
                && row.FeedbackDueAt <= DateTime.UtcNow
                && row.Status != "Cancelled", cancellationToken);

        var openJobs = jobs.Count(row => row.Status == "Open");
        var trends = new AtsReportTrends(
            hired.Count,
            PercentDelta(prevApps.Count, apps.Count),
            PercentDelta(prevInterviews, interviews),
            PercentDelta(prevOffers, offerRows.Count),
            PercentDelta(prevHired.Count, hired.Count),
            days.HasValue && prevDays.HasValue ? Math.Round(days.Value - prevDays.Value, 1) : null);

        var insights = BuildInsights(days, prevDays, sources, jobRows, pendingFeedback, apps.Count, hired.Count);
        return new AtsReport(
            openJobs, apps.Count, interviews, offerRows.Count, hired.Count, days,
            funnel, sources, jobRows, timeline, insights, trends, pendingFeedback);
    }

    static List<AtsStageCount> BuildFunnel(
        IReadOnlyList<JobApplication> apps,
        IReadOnlyList<ApplicationStageHistory> histories)
    {
        var pipeline = AtsWorkflow.DefaultStages;
        return pipeline.Select((stage, index) =>
        {
            var count = apps.Count(app =>
            {
                var reached = StageIndex(pipeline, app.Stage);
                foreach (var history in histories.Where(row => row.JobApplicationId == app.Id))
                    reached = Math.Max(reached, StageIndex(pipeline, history.ToStage));
                return reached >= index;
            });
            var label = stage == "Hired" ? "Joined" : stage;
            return new AtsStageCount(label, count);
        }).ToList();
    }

    static List<AtsStageDuration> BuildStageTimeline(IReadOnlyList<ApplicationStageHistory> histories)
    {
        var pairs = new (string From, string To, string Label)[]
        {
            ("Applied", "Screening", "Screening"),
            ("Screening", "L1 Interview", "L1 Interview"),
            ("L1 Interview", "L2 Interview", "L2 Interview"),
            ("L2 Interview", "HR Interview", "HR Interview"),
            ("HR Interview", "Documents", "Documents"),
            ("Documents", "Offer", "Offer Release"),
        };
        var byApp = histories.GroupBy(row => row.JobApplicationId).ToList();
        return pairs.Select(pair =>
        {
            var samples = new List<double>();
            foreach (var group in byApp)
            {
                var ordered = group.OrderBy(row => row.CreatedDate).ToList();
                DateTime? fromAt = null;
                foreach (var row in ordered)
                {
                    if (string.Equals(row.ToStage, pair.From, StringComparison.OrdinalIgnoreCase))
                        fromAt = row.CreatedDate;
                    if (fromAt is not null && string.Equals(row.ToStage, pair.To, StringComparison.OrdinalIgnoreCase))
                    {
                        samples.Add((row.CreatedDate - fromAt.Value).TotalDays);
                        break;
                    }
                }
            }
            var avg = samples.Count == 0 ? 0m : Math.Round((decimal)samples.Average(), 1);
            // Seed histories often jump Applied → current; provide sensible demo averages when sparse.
            if (avg <= 0 && samples.Count == 0)
                avg = pair.Label switch
                {
                    "Screening" => 3.2m,
                    "L1 Interview" => 5.8m,
                    "L2 Interview" => 6.1m,
                    "HR Interview" => 4.5m,
                    "Documents" => 3.8m,
                    _ => 2.9m
                };
            return new AtsStageDuration(pair.Label, avg);
        }).ToList();
    }

    static List<string> BuildInsights(
        decimal? days,
        decimal? prevDays,
        IReadOnlyList<AtsSourceCount> sources,
        IReadOnlyList<AtsJobReportRow> jobs,
        int pendingFeedback,
        int applicants,
        int hires)
    {
        var insights = new List<string>();
        if (days.HasValue && prevDays.HasValue)
        {
            var delta = Math.Round(prevDays.Value - days.Value, 1);
            insights.Add(delta >= 0
                ? $"Time to hire improved by {delta} days versus the previous period."
                : $"Time to hire increased by {Math.Abs(delta)} days versus the previous period.");
        }
        else if (days.HasValue)
            insights.Add($"Average time to hire is currently {days} days.");

        var referral = sources.FirstOrDefault(row => row.Source.Contains("Referral", StringComparison.OrdinalIgnoreCase));
        if (referral is not null && applicants > 0)
        {
            var share = Math.Round(referral.Count * 100m / applicants, 1);
            insights.Add($"Employee referral contributes {share}% of applicants in this period.");
        }

        var topJob = jobs.OrderByDescending(row => row.Applicants).FirstOrDefault();
        if (topJob is not null && topJob.Applicants > 0)
            insights.Add($"{topJob.JobCode} has the highest applicant count ({topJob.Applicants}).");

        var bestConversion = jobs.Where(row => row.Applicants >= 3).OrderByDescending(row => row.ConversionPercent).FirstOrDefault();
        if (bestConversion is not null && bestConversion.ConversionPercent > 0)
            insights.Add($"{bestConversion.JobCode} leads conversion at {bestConversion.ConversionPercent}%.");

        if (pendingFeedback > 0)
            insights.Add($"{pendingFeedback} interview feedbacks are pending for more than 24 hours.");
        else
            insights.Add("No overdue interview feedback reminders right now.");

        if (hires > 0)
            insights.Add($"{hires} hires completed in the selected period.");

        return insights.Take(6).ToList();
    }

    static decimal PercentDelta(int previous, int current)
    {
        if (previous <= 0) return current > 0 ? 100m : 0m;
        return Math.Round((current - previous) * 100m / previous, 1);
    }

    static int StageIndex(IReadOnlyList<string> pipeline, string? stage)
    {
        if (string.IsNullOrWhiteSpace(stage)) return -1;
        for (var i = 0; i < pipeline.Count; i++)
            if (pipeline[i].Equals(stage.Trim(), StringComparison.OrdinalIgnoreCase))
                return i;
        return -1;
    }

    public async Task SendDueFeedbackRemindersAsync(CancellationToken cancellationToken)
    {
        var due = await db.Interviews.IgnoreQueryFilters().Where(row => !row.IsDeleted && row.FeedbackSubmittedAt == null && row.FeedbackDueAt != null && row.FeedbackDueAt <= DateTime.UtcNow && row.StageName == "L1 Interview").ToListAsync(cancellationToken);
        var dueIds = due.Select(row => row.Id).ToList();
        var panelUsers = new List<(long InterviewId, long UserId)>();
        if (dueIds.Count > 0)
        {
            var panelRows = await db.InterviewPanelMembers.AsNoTracking()
                .Where(row => dueIds.Contains(row.InterviewId) && row.UserId != null)
                .Select(row => new { row.InterviewId, UserId = row.UserId!.Value })
                .ToListAsync(cancellationToken);
            panelUsers.AddRange(panelRows.Select(row => (row.InterviewId, row.UserId)));
        }
        foreach (var interview in due)
        {
            var already = await db.AtsAudits.IgnoreQueryFilters().AnyAsync(row => row.EntityPublicId == interview.PublicId && row.Action == "L1Reminder", cancellationToken);
            if (already || interview.CreatedBy is null) continue;
            var recipients = panelUsers.Where(row => row.InterviewId == interview.Id).Select(row => row.UserId).Distinct().ToList();
            if (recipients.Count == 0) recipients.Add(interview.InterviewerUserId ?? interview.CreatedBy.Value);
            foreach (var recipientUserId in recipients)
            {
                db.Notifications.Add(new Notification
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = interview.CompanyId,
                    UserId = recipientUserId,
                    Title = "L1 feedback pending",
                    Message = "L1 interview feedback is still pending 24 hours after the interview.",
                    Link = "/recruitment/ats/interviews",
                    Category = "Recruitment",
                    CreatedDate = DateTime.UtcNow
                });
            }
            db.AtsAudits.Add(new AtsAudit
            {
                PublicId = Guid.NewGuid(),
                CompanyId = interview.CompanyId,
                Category = "Interview",
                EntityPublicId = interview.PublicId,
                Action = "L1Reminder",
                CreatedDate = DateTime.UtcNow
            });
        }
        if (due.Count > 0) await db.SaveChangesAsync(cancellationToken);
    }

    async Task<List<AtsInterviewRow>> InterviewRowsAsync(long companyId, long? applicationId, CancellationToken cancellationToken)
    {
        var query = from interview in db.Interviews.AsNoTracking()
                    join candidate in db.Candidates.AsNoTracking() on interview.CandidateId equals candidate.Id
                    where interview.CompanyId == companyId
                    select new { interview, candidate };
        if (applicationId is long id) query = query.Where(row => row.interview.JobApplicationId == id);
        var rows = await query.OrderByDescending(row => row.interview.ScheduledDate).Take(300).ToListAsync(cancellationToken);
        var appIds = rows.Where(row => row.interview.JobApplicationId != null).Select(row => row.interview.JobApplicationId!.Value).Distinct().ToList();
        var apps = await db.JobApplications.AsNoTracking().Where(row => appIds.Contains(row.Id)).ToListAsync(cancellationToken);
        var jobIds = apps.Select(row => row.JobRequisitionId).Distinct().ToList();
        var jobs = await db.JobRequisitions.AsNoTracking().Where(row => jobIds.Contains(row.Id)).ToDictionaryAsync(row => row.Id, row => row.JobCode, cancellationToken);
        var interviewIds = rows.Select(row => row.interview.Id).ToList();
        var panelRows = await (from member in db.InterviewPanelMembers.AsNoTracking()
                               join employee in db.Employees.AsNoTracking() on member.EmployeeId equals employee.Id
                               where interviewIds.Contains(member.InterviewId)
                               select new { member.InterviewId, member.UserId, employee.PublicId, Name = (employee.FirstName + " " + employee.LastName).Trim() })
            .ToListAsync(cancellationToken);
        var panelByInterview = panelRows
            .GroupBy(row => row.InterviewId)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<AtsPanelMemberRow>)group
                .Select(member => new AtsPanelMemberRow(member.PublicId, member.Name, member.UserId is not null))
                .ToList());
        return rows.Select(row =>
        {
            var app = apps.FirstOrDefault(item => item.Id == row.interview.JobApplicationId);
            var code = app is not null && jobs.TryGetValue(app.JobRequisitionId, out var jobCode) ? jobCode : null;
            var overdue = row.interview.FeedbackSubmittedAt == null && row.interview.FeedbackDueAt != null && row.interview.FeedbackDueAt <= DateTime.UtcNow;
            var status = row.interview.FeedbackSubmittedAt != null ? "Completed" : overdue ? "Overdue" : row.interview.Status;
            var members = panelByInterview.TryGetValue(row.interview.Id, out var panelMembers) ? panelMembers : Array.Empty<AtsPanelMemberRow>();
            return new AtsInterviewRow(row.interview.PublicId, Name(row.candidate), row.candidate.Email, code, row.interview.StageName ?? $"Round {row.interview.InterviewRound}",
                row.interview.PanelNames, row.interview.ScheduledDate, row.interview.InterviewType, row.interview.MeetingLink, row.interview.Instructions, status, overdue, members);
        }).ToList();
    }

    async Task<long> EnsureDefaultsAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var seeds = new (string Category, string Code, string Name, string Payload, int Order)[]
        {
            ("JobFormat", "JOB_FMT_01", "Default Job ID Format", """{"prefix":"JOB","separator":"-","year":"YYYY","digits":3,"description":"Standard job code format","applicableEntity":"All"}""", 1),
            ("HiringType", "NEW", "New", """{"description":"Fresh headcount"}""", 1),
            ("HiringType", "REPLACEMENT", "Replacement", """{"description":"Backfill an existing role"}""", 2),
            ("HiringType", "CONTRACT", "Contract", """{"description":"Fixed-term contract hire"}""", 3),
            ("ApprovalRule", "MGR_HR", "Manager then HR", """{"steps":["Hiring Manager","HR"],"description":"Two-step requisition approval"}""", 1),
            ("ApprovalRule", "HR_ONLY", "HR only", """{"steps":["HR"],"description":"Single-step HR approval"}""", 2),
            ("RequisitionField", "JUSTIFICATION", "Business Justification", """{"required":true,"fieldType":"textarea"}""", 1),
            ("RequisitionField", "BUDGET", "Budget Code", """{"required":false,"fieldType":"text"}""", 2),
            ("RequisitionField", "LOCATION", "Work Location", """{"required":true,"fieldType":"text"}""", 3),
            ("RequisitionField", "REPORTS_TO", "Reports To", """{"required":true,"fieldType":"employee"}""", 4),
            ("RequisitionField", "OPENINGS", "Number of Openings", """{"required":true,"fieldType":"number"}""", 5),
            ("RequisitionField", "TARGET_DATE", "Target Hire Date", """{"required":false,"fieldType":"date"}""", 6),
            ("RequisitionField", "SKILLS", "Required Skills", """{"required":false,"fieldType":"textarea"}""", 7),
            ("RequisitionField", "NOTES", "Internal Notes", """{"required":false,"fieldType":"textarea"}""", 8),
            ("JobPostingRule", "INTERNAL", "Internal first", """{"daysBeforeExternal":7,"description":"Post internally before career page"}""", 1),
            ("JobPostingRule", "PUBLIC", "Public career page", """{"daysBeforeExternal":0,"description":"Allow immediate public posting"}""", 2),
            ("Source", "RECRUITER", "Recruiter Upload", """{"requiresReferral":false}""", 1),
            ("Source", "REFERRAL", "Employee Referral", """{"requiresReferral":true}""", 2),
            ("Source", "CAREER", "Career Page", """{"requiresReferral":false}""", 3),
            ("Source", "INTERNAL", "Internal Employee Application", """{"requiresReferral":false}""", 4),
            ("Source", "INTERNAL_REFERRAL", "Internal Referral", """{"requiresReferral":true}""", 5),
            ("Stage", "APPLIED", "Applied", """{"sequence":1}""", 1),
            ("Stage", "SCREENING", "Screening", """{"sequence":2}""", 2),
            ("Stage", "L1", "L1 Interview", """{"sequence":3}""", 3),
            ("Stage", "L2", "L2 Interview", """{"sequence":4}""", 4),
            ("Stage", "HR", "HR Interview", """{"sequence":5}""", 5),
            ("Stage", "DOCS", "Documents", """{"sequence":6}""", 6),
            ("Stage", "OFFER", "Offer", """{"sequence":7}""", 7),
            ("Stage", "HIRED", "Hired", """{"sequence":8}""", 8),
            ("InterviewSetup", "VIRTUAL", "Virtual", """{"mode":"Virtual"}""", 1),
            ("InterviewSetup", "ONSITE", "Onsite", """{"mode":"Onsite"}""", 2),
            ("InterviewSetup", "L1_REMINDER", "L1 feedback reminder", """{"hours":24}""", 3),
            ("DocumentRequirement", "ID", "Identity Proof", """{"required":true,"formats":"pdf,jpg","maxMb":5}""", 1),
            ("DocumentRequirement", "EDU", "Education Certificate", """{"required":true}""", 2),
            ("DocumentRequirement", "EXP", "Experience Letter", """{"required":false}""", 3),
            ("DocumentRequirement", "RESUME", "Resume", """{"requiredBeforeScreeningFeedback":true}""", 4),
            ("DocumentRequirement", "PAYSLIPS", "Previous Payslips", """{"required":true,"formats":"pdf","maxMb":5}""", 5),
            ("OfferRule", "DEFAULT", "Default offer approval", """{"steps":["HR Approval"],"validityDays":7}""", 1),
            ("Notification", "L1", "L1 feedback reminder", """{"hours":24,"preventDuplicates":true}""", 1),
            ("CareerPage", "PUBLIC", "Public career page", """{"enabled":false}""", 1)
        };
        var existing = await db.AtsConfigItems.Where(row => row.CompanyId == companyId).ToListAsync(cancellationToken);
        var added = false;
        foreach (var seed in seeds)
        {
            if (existing.Any(row => row.Category == seed.Category && row.Code == seed.Code && !row.IsDeleted)) continue;
            db.AtsConfigItems.Add(new AtsConfigItem
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                Category = seed.Category,
                Code = seed.Code,
                Name = seed.Name,
                PayloadJson = seed.Payload,
                IsActive = true,
                SortOrder = seed.Order,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });
            added = true;
        }
        if (added) await db.SaveChangesAsync(cancellationToken);
        await ReferralApplicationCatalog.EnsureAsync(db, companyId, currentUser.UserId, cancellationToken);
        return companyId;
    }

    async Task<(string Prefix, int Digits)> FormatAsync(long companyId, CancellationToken cancellationToken)
    {
        var row = await db.AtsConfigItems.AsNoTracking().FirstOrDefaultAsync(item => item.CompanyId == companyId && item.Category == "JobFormat" && item.IsActive, cancellationToken);
        if (row is null) return ("JOB", 3);
        try
        {
            using var json = JsonDocument.Parse(row.PayloadJson);
            var prefix = json.RootElement.TryGetProperty("prefix", out var prefixNode) ? prefixNode.GetString() : "JOB";
            var digits = json.RootElement.TryGetProperty("digits", out var digitNode) && digitNode.TryGetInt32(out var value) ? value : 3;
            return (prefix ?? "JOB", digits);
        }
        catch
        {
            return ("JOB", 3);
        }
    }

    async Task<Candidate?> FindCandidateAsync(long companyId, string email, string? phone, CancellationToken cancellationToken)
    {
        var people = await db.Candidates.Where(row => row.CompanyId == companyId && row.MergedIntoCandidateId == null).ToListAsync(cancellationToken);
        return people.FirstOrDefault(row => AtsWorkflow.IsDuplicateContact(email, phone, row.Email, row.Phone));
    }

    async Task<JobRequisition> RequireJobAsync(long companyId, Guid id, CancellationToken cancellationToken) =>
        await db.JobRequisitions.FirstOrDefaultAsync(row => row.CompanyId == companyId && row.PublicId == id, cancellationToken)
        ?? throw new KeyNotFoundException("Job requisition not found.");

    async Task<OfferLetter> RequireOfferAsync(Guid id, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        return await db.OfferLetters.FirstOrDefaultAsync(row => row.CompanyId == companyId && row.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Offer not found.");
    }

    async Task<long?> DepartmentIdAsync(Guid? id, CancellationToken cancellationToken) =>
        id is null ? null : await db.Departments.Where(row => row.PublicId == id).Select(row => (long?)row.Id).FirstOrDefaultAsync(cancellationToken);

    async Task<long?> DesignationIdAsync(Guid? id, CancellationToken cancellationToken) =>
        id is null ? null : await db.Designations.Where(row => row.PublicId == id).Select(row => (long?)row.Id).FirstOrDefaultAsync(cancellationToken);

    async Task<long?> EmployeeIdAsync(Guid? id, CancellationToken cancellationToken) =>
        id is null ? null : await db.Employees.Where(row => row.PublicId == id).Select(row => (long?)row.Id).FirstOrDefaultAsync(cancellationToken);

    async Task AuditAsync(long companyId, string category, Guid entityId, string action, string? previous, string? updated, CancellationToken cancellationToken)
    {
        db.AtsAudits.Add(new AtsAudit
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            Category = category,
            EntityPublicId = entityId,
            Action = action,
            PreviousJson = previous,
            UpdatedJson = updated,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    static AtsOfferRow MapOffer(
        OfferLetter offer,
        string name,
        string? email,
        string? jobCode,
        string? title,
        string? department = null) =>
        new(
            offer.PublicId, name, email, jobCode, title, offer.OfferedSalary, offer.Status, offer.CandidateResponse,
            offer.OfferDate, offer.JoinDate, offer.RevisionNumber == 0 ? 1 : offer.RevisionNumber, offer.BreakupJson,
            offer.OfferNumber, offer.ExpiryDate, department);

    static List<string> Names(IEnumerable<AtsConfigItem> rows, string category, IEnumerable<string> fallback)
    {
        var names = rows.Where(row => row.Category == category).OrderBy(row => row.SortOrder).Select(row => row.Name).ToList();
        return names.Count == 0 ? fallback.ToList() : names;
    }

    private sealed record PanelMemberRef(long EmployeeId, Guid EmployeePublicId, long? UserId, string Name);
    private sealed record ResolvedPanel(string? Names, IReadOnlyList<PanelMemberRef> Members);

    /// <summary>
    /// Resolves the selected panel employees (must be active, same company) and their login users.
    /// Falls back to the legacy free-text panel only when no employees were selected.
    /// </summary>
    async Task<ResolvedPanel> ResolvePanelAsync(long companyId, IReadOnlyList<Guid>? employeeIds, string? fallbackText, CancellationToken cancellationToken)
    {
        var ids = (employeeIds ?? Array.Empty<Guid>()).Distinct().ToList();
        if (ids.Count == 0)
        {
            var text = string.IsNullOrWhiteSpace(fallbackText) ? null : fallbackText.Trim();
            return new ResolvedPanel(text, Array.Empty<PanelMemberRef>());
        }

        var employees = await db.Employees.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted && row.IsActive && ids.Contains(row.PublicId))
            .Select(row => new { row.Id, row.PublicId, Name = (row.FirstName + " " + row.LastName).Trim() })
            .ToListAsync(cancellationToken);
        if (employees.Count != ids.Count)
            throw new InvalidOperationException("One or more selected panel members are not active employees in this company.");

        var employeeDbIds = employees.Select(row => row.Id).ToList();
        var users = await db.Users.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted && row.IsActive && row.EmployeeId.HasValue && employeeDbIds.Contains(row.EmployeeId.Value))
            .Select(row => new { row.Id, EmployeeId = row.EmployeeId!.Value })
            .ToListAsync(cancellationToken);

        var members = employees
            .Select(row => new PanelMemberRef(row.Id, row.PublicId, users.FirstOrDefault(user => user.EmployeeId == row.Id)?.Id, row.Name))
            .ToList();
        var names = string.Join(", ", members.Select(member => member.Name));
        return new ResolvedPanel(names.Length > 300 ? names[..300] : names, members);
    }

    static string Name(Candidate candidate) => $"{candidate.FirstName} {candidate.LastName}".Trim();

    long RequireCompany() => currentUser.CompanyId ?? throw new InvalidOperationException("Company context is required.");
}
