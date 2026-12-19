using System.Text.Json;
using Hrms.DBContext;
using Hrms.Entities;
using ExitRecord = Hrms.Entities.Offboarding;
using Hrms.Models.Common;
using Hrms.Models.Offboarding;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Hrms.Services.Implementation.Offboarding;

public sealed class ExitFeedbackAssignmentService(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    CurrentEmployeeResolver employees,
    IEmailSender emailSender,
    ILogger<ExitFeedbackAssignmentService> logger) : IExitFeedbackAssignmentService
{
    long CompanyId => currentUser.CompanyId
        ?? throw new ProfileRuleException("Company context is required for exit feedback assignment.");

    public async Task<PagedResult<ExitFeedbackEligibleCaseDto>> ListEligibleCasesAsync(
        ExitFeedbackEligibleCaseFilterRequest request,
        CancellationToken cancellationToken)
    {
        RequireManager();
        var page = Math.Max(1, request.PageNumber);
        var size = Math.Clamp(request.PageSize <= 0 ? 20 : request.PageSize, 1, 100);
        var search = string.IsNullOrWhiteSpace(request.SearchTerm) ? null : request.SearchTerm.Trim();

        var assignedOffboardingIds = db.ExitInterviews.AsNoTracking()
            .Where(item => item.CompanyId == CompanyId
                           && !item.IsDeleted
                           && item.FeedbackFormVersionId != null)
            .Select(item => item.OffboardingId);

        var query =
            from ofb in db.Offboardings.AsNoTracking()
            join emp in db.Employees.AsNoTracking() on ofb.EmployeeId equals emp.Id
            where ofb.CompanyId == CompanyId
                  && !ofb.IsDeleted
                  && ExitFeedbackAssignmentRules.EligibleCaseStatuses.Contains(ofb.Status)
                  && !assignedOffboardingIds.Contains(ofb.Id)
            select new { ofb, emp };

        if (search is not null)
        {
            query = query.Where(item =>
                item.ofb.CaseNumber.Contains(search)
                || item.emp.FirstName.Contains(search)
                || item.emp.LastName.Contains(search)
                || (item.emp.EmployeeCode != null && item.emp.EmployeeCode.Contains(search)));
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(item => item.ofb.ModifiedDate ?? item.ofb.CreatedDate)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(item => new
            {
                item.ofb.Id,
                item.ofb.PublicId,
                item.ofb.CaseNumber,
                item.ofb.Status,
                item.ofb.LastWorkingDate,
                item.ofb.ProposedLastWorkingDate,
                EmployeePublicId = item.emp.PublicId,
                item.emp.FirstName,
                item.emp.LastName,
                item.emp.EmployeeCode
            })
            .ToListAsync(cancellationToken);

        var items = rows.Select(item => new ExitFeedbackEligibleCaseDto(
            item.PublicId,
            item.CaseNumber,
            item.Status,
            item.EmployeePublicId,
            $"{item.FirstName} {item.LastName}".Trim(),
            item.EmployeeCode,
            item.LastWorkingDate ?? item.ProposedLastWorkingDate,
            AlreadyAssigned: false)).ToList();

        return PagedResult<ExitFeedbackEligibleCaseDto>.Create(items, total, page, size);
    }

    public async Task<PagedResult<ExitFeedbackAssignmentListItemDto>> ListAssignmentsAsync(
        ExitFeedbackAssignmentFilterRequest request,
        CancellationToken cancellationToken)
    {
        RequireManager();
        var page = Math.Max(1, request.PageNumber);
        var size = Math.Clamp(request.PageSize <= 0 ? 20 : request.PageSize, 1, 100);
        var search = string.IsNullOrWhiteSpace(request.SearchTerm) ? null : request.SearchTerm.Trim();
        var status = string.IsNullOrWhiteSpace(request.Status) ? null : request.Status.Trim();

        var query =
            from interview in db.ExitInterviews.AsNoTracking()
            join ofb in db.Offboardings.AsNoTracking() on interview.OffboardingId equals ofb.Id
            join emp in db.Employees.AsNoTracking() on ofb.EmployeeId equals emp.Id
            join form in db.ExitFeedbackForms.AsNoTracking() on interview.FeedbackFormId equals form.Id
            join version in db.ExitFeedbackFormVersions.AsNoTracking() on interview.FeedbackFormVersionId equals version.Id
            join feedback in db.ExitInterviewFeedbacks.AsNoTracking()
                on new { InterviewId = interview.Id, interview.CompanyId }
                equals new { InterviewId = feedback.ExitInterviewId, feedback.CompanyId }
                into feedbackJoin
            from feedback in feedbackJoin.Where(item => !item.IsDeleted).DefaultIfEmpty()
            where interview.CompanyId == CompanyId
                  && !interview.IsDeleted
                  && interview.FeedbackFormVersionId != null
                  && !ofb.IsDeleted
            select new { interview, ofb, emp, form, version, feedback };

        if (status is not null)
            query = query.Where(item => item.interview.FeedbackAssignmentStatus == status);
        if (search is not null)
        {
            query = query.Where(item =>
                item.ofb.CaseNumber.Contains(search)
                || item.form.Name.Contains(search)
                || item.emp.FirstName.Contains(search)
                || item.emp.LastName.Contains(search)
                || (item.emp.EmployeeCode != null && item.emp.EmployeeCode.Contains(search)));
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(item => item.feedback.SubmittedAt
                ?? item.interview.FeedbackAssignedAt
                ?? item.interview.CreatedDate)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(item => new ExitFeedbackAssignmentListItemDto(
                item.interview.PublicId,
                item.ofb.PublicId,
                item.ofb.CaseNumber,
                item.emp.PublicId,
                (item.emp.FirstName + " " + item.emp.LastName).Trim(),
                item.emp.EmployeeCode,
                item.form.PublicId,
                item.form.Name,
                item.version.PublicId,
                item.version.VersionNumber,
                item.interview.FeedbackAssignmentStatus ?? ExitFeedbackAssignmentRules.StatusAssigned,
                item.interview.FeedbackAssignedAt ?? item.interview.CreatedDate,
                item.feedback != null ? item.feedback.SubmittedAt : null,
                item.feedback != null ? item.feedback.FinalizedAt : null,
                item.interview.FeedbackNotifyStatus,
                item.interview.FeedbackNotifyAttemptedAt))
            .ToListAsync(cancellationToken);

        return PagedResult<ExitFeedbackAssignmentListItemDto>.Create(rows, total, page, size);
    }

    public async Task<ExitFeedbackAssignmentDetailDto> AssignAsync(
        AssignExitFeedbackFormDto dto,
        CancellationToken cancellationToken)
    {
        RequireManager();

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var ofb = await db.Offboardings
                .FirstOrDefaultAsync(item => item.PublicId == dto.OffboardingId
                                             && item.CompanyId == CompanyId
                                             && !item.IsDeleted, cancellationToken)
                ?? throw new KeyNotFoundException("Offboarding case was not found.");

            if (!ExitFeedbackAssignmentRules.IsEligibleCaseStatus(ofb.Status))
                throw new ProfileRuleException("This offboarding case is not eligible for feedback form assignment.");

            var employee = await db.Employees.AsNoTracking()
                .FirstOrDefaultAsync(item => item.PublicId == dto.EmployeeId
                                             && item.CompanyId == CompanyId, cancellationToken)
                ?? throw new KeyNotFoundException("Employee was not found.");

            ExitFeedbackAssignmentRules.EnsureEmployeeMatchesCase(ofb.EmployeeId, employee.Id);

            var form = await db.ExitFeedbackForms
                .FirstOrDefaultAsync(item => item.PublicId == dto.FormId
                                             && item.CompanyId == CompanyId
                                             && !item.IsDeleted, cancellationToken)
                ?? throw new KeyNotFoundException("Exit feedback form was not found.");

            var version = await db.ExitFeedbackFormVersions
                .FirstOrDefaultAsync(item => item.PublicId == dto.FormVersionId
                                             && item.CompanyId == CompanyId
                                             && !item.IsDeleted, cancellationToken)
                ?? throw new KeyNotFoundException("Exit feedback form version was not found.");

            ExitFeedbackAssignmentRules.EnsureVersionBelongsToForm(version.FormId, form.Id);
            ExitFeedbackAssignmentRules.EnsurePublishedVersion(version.Status);
            ExitFeedbackAssignmentRules.EnsureSameCompany(ofb.CompanyId, form.CompanyId);

            var interview = await db.ExitInterviews
                .FirstOrDefaultAsync(item => item.OffboardingId == ofb.Id
                                             && item.CompanyId == CompanyId
                                             && !item.IsDeleted, cancellationToken);

            if (interview is null)
            {
                interview = new ExitInterview
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = CompanyId,
                    OffboardingId = ofb.Id,
                    Status = "NOT_SCHEDULED",
                    CreatedDate = DateTime.UtcNow,
                    CreatedBy = currentUser.UserId
                };
                db.ExitInterviews.Add(interview);
                await db.SaveChangesAsync(cancellationToken);
            }

            ExitFeedbackAssignmentRules.EnsureNoExistingAssignment(interview.FeedbackFormVersionId);

            interview.FeedbackFormId = form.Id;
            interview.FeedbackFormVersionId = version.Id;
            interview.FeedbackAssignmentStatus = ExitFeedbackAssignmentRules.StatusAssigned;
            interview.FeedbackAssignedAt = DateTime.UtcNow;
            interview.FeedbackAssignedByUserId = currentUser.UserId;
            interview.ModifiedDate = DateTime.UtcNow;
            interview.ModifiedBy = currentUser.UserId;

            db.ExitInterviewHistories.Add(new ExitInterviewHistory
            {
                CompanyId = CompanyId,
                ExitInterviewId = interview.Id,
                Action = ExitFeedbackAssignmentRules.HistoryAssigned,
                FromStatus = null,
                ToStatus = ExitFeedbackAssignmentRules.StatusAssigned,
                Remarks = $"Assigned published form '{form.Name}' v{version.VersionNumber}.",
                DetailsJson = JsonSerializer.Serialize(new
                {
                    formId = form.PublicId,
                    formVersionId = version.PublicId,
                    versionNumber = version.VersionNumber,
                    offboardingId = ofb.PublicId,
                    employeeId = employee.PublicId
                }),
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });

            await db.SaveChangesAsync(cancellationToken);

            await NotifyEmployeeAsync(interview, ofb, employee, form, version, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);

            return await MapHrDetailAsync(interview.Id, cancellationToken);
        }
        catch (DbUpdateException ex) when (IsDuplicateInterview(ex))
        {
            throw new ProfileRuleException("This offboarding case already has an exit interview record. Refresh and try again.");
        }
    }

    public async Task<ExitFeedbackAssignmentDetailDto?> GetByOffboardingAsync(
        Guid offboardingId,
        CancellationToken cancellationToken)
    {
        RequireManager();
        var ofb = await db.Offboardings.AsNoTracking()
            .FirstOrDefaultAsync(item => item.PublicId == offboardingId
                                         && item.CompanyId == CompanyId
                                         && !item.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Offboarding case was not found.");

        var interview = await db.ExitInterviews.AsNoTracking()
            .FirstOrDefaultAsync(item => item.OffboardingId == ofb.Id
                                         && item.CompanyId == CompanyId
                                         && !item.IsDeleted
                                         && item.FeedbackFormVersionId != null, cancellationToken);
        if (interview is null) return null;
        return await MapHrDetailAsync(interview.Id, cancellationToken);
    }

    public async Task<IReadOnlyList<MyExitFeedbackAssignmentDto>> ListMyAssignmentsAsync(CancellationToken cancellationToken)
    {
        var employeeId = await RequireMyEmployeeIdAsync(cancellationToken);
        var rows = await (
            from interview in db.ExitInterviews.AsNoTracking()
            join ofb in db.Offboardings.AsNoTracking() on interview.OffboardingId equals ofb.Id
            join form in db.ExitFeedbackForms.AsNoTracking() on interview.FeedbackFormId equals form.Id
            join version in db.ExitFeedbackFormVersions.AsNoTracking() on interview.FeedbackFormVersionId equals version.Id
            where interview.CompanyId == CompanyId
                  && !interview.IsDeleted
                  && interview.FeedbackFormVersionId != null
                  && ofb.EmployeeId == employeeId
                  && ofb.CompanyId == CompanyId
                  && !ofb.IsDeleted
            orderby interview.FeedbackAssignedAt descending
            select new MyExitFeedbackAssignmentDto(
                interview.PublicId,
                ofb.PublicId,
                ofb.CaseNumber,
                form.Name,
                version.VersionNumber,
                interview.FeedbackAssignmentStatus ?? ExitFeedbackAssignmentRules.StatusAssigned,
                interview.FeedbackAssignedAt ?? interview.CreatedDate)
        ).ToListAsync(cancellationToken);
        return rows;
    }

    public async Task<MyExitFeedbackAssignmentDetailDto> GetMyAssignmentAsync(
        Guid assignmentId,
        CancellationToken cancellationToken)
    {
        var employeeId = await RequireMyEmployeeIdAsync(cancellationToken);
        var row = await (
            from interview in db.ExitInterviews.AsNoTracking()
            join ofb in db.Offboardings.AsNoTracking() on interview.OffboardingId equals ofb.Id
            join form in db.ExitFeedbackForms.AsNoTracking() on interview.FeedbackFormId equals form.Id
            join version in db.ExitFeedbackFormVersions.AsNoTracking() on interview.FeedbackFormVersionId equals version.Id
            where interview.PublicId == assignmentId
                  && interview.CompanyId == CompanyId
                  && !interview.IsDeleted
                  && interview.FeedbackFormVersionId != null
                  && ofb.EmployeeId == employeeId
                  && ofb.CompanyId == CompanyId
                  && !ofb.IsDeleted
            select new { interview, ofb, form, version }
        ).FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Exit feedback assignment was not found.");

        var questions = await LoadQuestionsAsync(row.version.Id, cancellationToken);
        return new MyExitFeedbackAssignmentDetailDto(
            row.interview.PublicId,
            row.ofb.PublicId,
            row.ofb.CaseNumber,
            row.form.Name,
            row.version.VersionNumber,
            row.interview.FeedbackAssignmentStatus ?? ExitFeedbackAssignmentRules.StatusAssigned,
            row.interview.FeedbackAssignedAt ?? row.interview.CreatedDate,
            MapVersion(row.version, questions));
    }

    async Task NotifyEmployeeAsync(
        ExitInterview interview,
        ExitRecord ofb,
        Employee employee,
        ExitFeedbackForm form,
        ExitFeedbackFormVersion version,
        CancellationToken cancellationToken)
    {
        interview.FeedbackNotifyAttemptedAt = DateTime.UtcNow;
        var email = employee.WorkEmail?.Trim();
        if (string.IsNullOrWhiteSpace(email))
        {
            interview.FeedbackNotifyStatus = ExitFeedbackAssignmentRules.NotifySkipped;
            interview.FeedbackNotifyError = "Employee work email is missing.";
            AddNotifyHistory(interview, ExitFeedbackAssignmentRules.NotifySkipped, interview.FeedbackNotifyError);
            return;
        }

        if (!emailSender.IsConfigured)
        {
            interview.FeedbackNotifyStatus = ExitFeedbackAssignmentRules.NotifySkipped;
            interview.FeedbackNotifyError = "Email sender is not configured.";
            AddNotifyHistory(interview, ExitFeedbackAssignmentRules.NotifySkipped, interview.FeedbackNotifyError);
            return;
        }

        try
        {
            var name = $"{employee.FirstName} {employee.LastName}".Trim();
            var subject = $"Exit feedback form assigned — {form.Name}";
            var body = $"""
                <p>Hello {System.Net.WebUtility.HtmlEncode(name)},</p>
                <p>An exit feedback form has been assigned to your offboarding case <strong>{System.Net.WebUtility.HtmlEncode(ofb.CaseNumber)}</strong>.</p>
                <p>Form: <strong>{System.Net.WebUtility.HtmlEncode(form.Name)}</strong> (version {version.VersionNumber})</p>
                <p>Open <strong>Offboard → Feedback Form</strong> in AETRAM HRMS to view it.</p>
                """;
            await emailSender.SendAsync(email, subject, body, cancellationToken);
            interview.FeedbackNotifyStatus = ExitFeedbackAssignmentRules.NotifySent;
            interview.FeedbackNotifyError = null;
            AddNotifyHistory(interview, ExitFeedbackAssignmentRules.NotifySent, "Notification send attempted successfully.");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Exit feedback assignment notification failed for case {CaseNumber}", ofb.CaseNumber);
            interview.FeedbackNotifyStatus = ExitFeedbackAssignmentRules.NotifyFailed;
            interview.FeedbackNotifyError = Trim(ex.Message, 500);
            AddNotifyHistory(interview, ExitFeedbackAssignmentRules.NotifyFailed, interview.FeedbackNotifyError);
        }
    }

    void AddNotifyHistory(ExitInterview interview, string notifyStatus, string? remarks) =>
        db.ExitInterviewHistories.Add(new ExitInterviewHistory
        {
            CompanyId = CompanyId,
            ExitInterviewId = interview.Id,
            Action = ExitFeedbackAssignmentRules.HistoryNotifyAttempted,
            FromStatus = ExitFeedbackAssignmentRules.StatusAssigned,
            ToStatus = notifyStatus,
            Remarks = remarks,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        });

    async Task<ExitFeedbackAssignmentDetailDto> MapHrDetailAsync(long interviewId, CancellationToken cancellationToken)
    {
        var row = await (
            from interview in db.ExitInterviews.AsNoTracking()
            join ofb in db.Offboardings.AsNoTracking() on interview.OffboardingId equals ofb.Id
            join emp in db.Employees.AsNoTracking() on ofb.EmployeeId equals emp.Id
            join form in db.ExitFeedbackForms.AsNoTracking() on interview.FeedbackFormId equals form.Id
            join version in db.ExitFeedbackFormVersions.AsNoTracking() on interview.FeedbackFormVersionId equals version.Id
            where interview.Id == interviewId && interview.CompanyId == CompanyId
            select new { interview, ofb, emp, form, version }
        ).FirstAsync(cancellationToken);

        var questions = await LoadQuestionsAsync(row.version.Id, cancellationToken);
        return new ExitFeedbackAssignmentDetailDto(
            row.interview.PublicId,
            row.ofb.PublicId,
            row.ofb.CaseNumber,
            row.emp.PublicId,
            $"{row.emp.FirstName} {row.emp.LastName}".Trim(),
            row.form.PublicId,
            row.form.Name,
            row.version.PublicId,
            row.version.VersionNumber,
            row.interview.FeedbackAssignmentStatus ?? ExitFeedbackAssignmentRules.StatusAssigned,
            row.interview.FeedbackAssignedAt ?? row.interview.CreatedDate,
            row.interview.FeedbackNotifyStatus,
            row.interview.FeedbackNotifyAttemptedAt,
            MapVersion(row.version, questions));
    }

    async Task<IReadOnlyList<ExitFeedbackFormQuestion>> LoadQuestionsAsync(long versionId, CancellationToken cancellationToken) =>
        await db.ExitFeedbackFormQuestions.AsNoTracking()
            .Where(item => item.VersionId == versionId && !item.IsDeleted)
            .OrderBy(item => item.DisplayOrder)
            .ToListAsync(cancellationToken);

    static ExitFeedbackFormVersionDetailDto MapVersion(
        ExitFeedbackFormVersion version,
        IReadOnlyList<ExitFeedbackFormQuestion> questions) =>
        new(
            version.PublicId,
            version.VersionNumber,
            version.Status,
            version.Name,
            version.Description,
            version.PublishedDate,
            questions.Select(item => new ExitFeedbackFormQuestionDto(
                item.PublicId,
                item.QuestionKey,
                item.QuestionType,
                item.QuestionText,
                item.IsRequired,
                item.DisplayOrder,
                ExitFeedbackFormRules.DeserializeOptions(item.OptionsJson),
                item.RatingMin,
                item.RatingMax,
                item.RatingMinLabel,
                item.RatingMaxLabel)).ToList());

    async Task<long> RequireMyEmployeeIdAsync(CancellationToken cancellationToken)
    {
        var employee = await employees.TryAsync(cancellationToken);
        if (employee is null || employee.CompanyId != CompanyId)
            throw new ProfileRuleException("Exit feedback is only available for employee accounts.");
        return employee.Id;
    }

    void RequireManager() =>
        ExitFeedbackAssignmentRules.EnsureAuthorizedManager(
            currentUser.IsSystemAdmin, currentUser.Permissions, currentUser.Roles);

    static bool IsDuplicateInterview(DbUpdateException ex)
    {
        var message = ex.InnerException?.Message ?? ex.Message;
        return message.Contains("UX_ofb_ExitInterview_OffboardingId", StringComparison.OrdinalIgnoreCase)
               || message.Contains("unique", StringComparison.OrdinalIgnoreCase);
    }

    static string? Trim(string? value, int max)
    {
        var text = value?.Trim();
        if (string.IsNullOrWhiteSpace(text)) return null;
        return text.Length <= max ? text : text[..max];
    }
}
