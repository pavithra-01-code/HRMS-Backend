using Hrms.DBContext;
using Hrms.Entities;
using ExitRecord = Hrms.Entities.Offboarding;
using Hrms.Models.Offboarding;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Offboarding;

public sealed class ExitFeedbackResponseService(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    CurrentEmployeeResolver employees) : IExitFeedbackResponseService
{
    long CompanyId => currentUser.CompanyId
        ?? throw new ProfileRuleException("Company context is required.");

    public Task<MyExitFeedbackWorkspaceDto> GetMyWorkspaceAsync(Guid assignmentId, CancellationToken cancellationToken) =>
        MapMyWorkspaceAsync(assignmentId, cancellationToken);

    public async Task<MyExitFeedbackWorkspaceDto> SaveMyDraftAsync(
        Guid assignmentId,
        SaveExitFeedbackDraftDto dto,
        CancellationToken cancellationToken)
    {
        var ctx = await LoadOwnedAssignmentAsync(assignmentId, cancellationToken);
        ExitFeedbackResponseRules.EnsureEmployeeCanEdit(ctx.Interview.FeedbackAssignmentStatus);
        ExitFeedbackResponseRules.EnsureNotAlreadySubmitted(ctx.Feedback?.SubmittedAt);

        var questions = await LoadQuestionsAsync(ctx.Version.Id, cancellationToken);
        var answers = ExitFeedbackResponseRules.ValidateAndNormalize(questions, dto.Answers, requireComplete: false);

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var feedback = await RequireOrCreateFeedbackAsync(ctx.Interview, cancellationToken);
        if (feedback.SubmittedAt is not null)
            throw new ProfileRuleException("Feedback has already been submitted.");

        feedback.ResponsesJson = ExitFeedbackResponseRules.SerializeAnswers(answers);
        feedback.ModifiedDate = DateTime.UtcNow;
        feedback.ModifiedBy = currentUser.UserId;

        var from = ctx.Interview.FeedbackAssignmentStatus;
        ctx.Interview.FeedbackAssignmentStatus = ExitFeedbackResponseRules.StatusDraft;
        ctx.Interview.ModifiedDate = DateTime.UtcNow;
        ctx.Interview.ModifiedBy = currentUser.UserId;

        AddHistory(ctx.Interview, ExitFeedbackResponseRules.HistoryDraftSaved, from,
            ExitFeedbackResponseRules.StatusDraft, "Employee saved feedback draft.");

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ProfileRuleException("Feedback was changed by another request. Refresh and try again.");
        }

        return await MapMyWorkspaceAsync(assignmentId, cancellationToken);
    }

    public async Task<MyExitFeedbackWorkspaceDto> SubmitMyResponsesAsync(
        Guid assignmentId,
        SubmitExitFeedbackDto dto,
        CancellationToken cancellationToken)
    {
        var ctx = await LoadOwnedAssignmentAsync(assignmentId, cancellationToken);
        ExitFeedbackResponseRules.EnsureEmployeeCanEdit(ctx.Interview.FeedbackAssignmentStatus);
        ExitFeedbackResponseRules.EnsureNotAlreadySubmitted(ctx.Feedback?.SubmittedAt);

        var questions = await LoadQuestionsAsync(ctx.Version.Id, cancellationToken);
        var answers = ExitFeedbackResponseRules.ValidateAndNormalize(questions, dto.Answers, requireComplete: true);

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var feedback = await RequireOrCreateFeedbackAsync(ctx.Interview, cancellationToken);
        if (feedback.SubmittedAt is not null)
            throw new ProfileRuleException("Feedback has already been submitted.");

        feedback.ResponsesJson = ExitFeedbackResponseRules.SerializeAnswers(answers);
        feedback.SubmittedAt = DateTime.UtcNow;
        feedback.SubmittedByUserId = currentUser.UserId;
        feedback.ModifiedDate = DateTime.UtcNow;
        feedback.ModifiedBy = currentUser.UserId;

        var from = ctx.Interview.FeedbackAssignmentStatus;
        ctx.Interview.FeedbackAssignmentStatus = ExitFeedbackResponseRules.StatusSubmitted;
        ctx.Interview.ModifiedDate = DateTime.UtcNow;
        ctx.Interview.ModifiedBy = currentUser.UserId;

        AddHistory(ctx.Interview, ExitFeedbackResponseRules.HistorySubmitted, from,
            ExitFeedbackResponseRules.StatusSubmitted, "Employee submitted exit feedback.");

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ProfileRuleException("Feedback was changed by another request. Refresh and try again.");
        }

        return await MapMyWorkspaceAsync(assignmentId, cancellationToken);
    }

    public Task<ExitFeedbackHrReviewDto> GetHrReviewAsync(Guid assignmentId, CancellationToken cancellationToken) =>
        MapHrReviewAsync(assignmentId, cancellationToken);

    public async Task<ExitFeedbackHrReviewDto> SaveHrNotesAsync(
        Guid assignmentId,
        SaveExitFeedbackHrNotesDto dto,
        CancellationToken cancellationToken)
    {
        RequireManager();
        var ctx = await LoadAssignmentAsync(assignmentId, cancellationToken);
        var status = ctx.Interview.FeedbackAssignmentStatus;
        if (string.Equals(status, ExitFeedbackResponseRules.StatusFinalized, StringComparison.OrdinalIgnoreCase))
            throw new ProfileRuleException("Finalized feedback notes are locked.");
        if (!string.Equals(status, ExitFeedbackResponseRules.StatusSubmitted, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(status, ExitFeedbackResponseRules.StatusReviewed, StringComparison.OrdinalIgnoreCase))
            throw new ProfileRuleException("HR notes can be saved after the employee submits feedback.");

        var feedback = await RequireOrCreateFeedbackAsync(ctx.Interview, cancellationToken);
        feedback.InternalHrNotes = Trim(dto.InternalHrNotes, 2000);
        feedback.ModifiedDate = DateTime.UtcNow;
        feedback.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return await MapHrReviewAsync(assignmentId, cancellationToken);
    }

    public async Task<ExitFeedbackHrReviewDto> MarkReviewedAsync(
        Guid assignmentId,
        SaveExitFeedbackHrNotesDto dto,
        CancellationToken cancellationToken)
    {
        RequireManager();
        var ctx = await LoadAssignmentAsync(assignmentId, cancellationToken);
        ExitFeedbackResponseRules.EnsureCanReview(ctx.Interview.FeedbackAssignmentStatus);

        var feedback = await RequireOrCreateFeedbackAsync(ctx.Interview, cancellationToken);
        if (dto.InternalHrNotes is not null)
            feedback.InternalHrNotes = Trim(dto.InternalHrNotes, 2000);
        feedback.ModifiedDate = DateTime.UtcNow;
        feedback.ModifiedBy = currentUser.UserId;

        var from = ctx.Interview.FeedbackAssignmentStatus;
        ctx.Interview.FeedbackAssignmentStatus = ExitFeedbackResponseRules.StatusReviewed;
        ctx.Interview.ModifiedDate = DateTime.UtcNow;
        ctx.Interview.ModifiedBy = currentUser.UserId;
        AddHistory(ctx.Interview, ExitFeedbackResponseRules.HistoryReviewed, from,
            ExitFeedbackResponseRules.StatusReviewed, "HR marked exit feedback as reviewed.");
        await db.SaveChangesAsync(cancellationToken);
        return await MapHrReviewAsync(assignmentId, cancellationToken);
    }

    public async Task<ExitFeedbackHrReviewDto> FinalizeAsync(
        Guid assignmentId,
        SaveExitFeedbackHrNotesDto dto,
        CancellationToken cancellationToken)
    {
        RequireManager();
        var ctx = await LoadAssignmentAsync(assignmentId, cancellationToken);
        ExitFeedbackResponseRules.EnsureCanFinalize(ctx.Interview.FeedbackAssignmentStatus);

        var feedback = await RequireOrCreateFeedbackAsync(ctx.Interview, cancellationToken);
        if (feedback.SubmittedAt is null)
            throw new ProfileRuleException("Cannot finalize feedback that has not been submitted by the employee.");
        if (dto.InternalHrNotes is not null)
            feedback.InternalHrNotes = Trim(dto.InternalHrNotes, 2000);
        feedback.FinalizedAt = DateTime.UtcNow;
        feedback.FinalizedByUserId = currentUser.UserId;
        feedback.ModifiedDate = DateTime.UtcNow;
        feedback.ModifiedBy = currentUser.UserId;

        var from = ctx.Interview.FeedbackAssignmentStatus;
        ctx.Interview.FeedbackAssignmentStatus = ExitFeedbackResponseRules.StatusFinalized;
        // Interview scheduling status only — does not complete the offboarding case.
        ctx.Interview.Status = "Completed";
        ctx.Interview.InterviewDate ??= DateOnly.FromDateTime(DateTime.UtcNow);
        ctx.Interview.ModifiedDate = DateTime.UtcNow;
        ctx.Interview.ModifiedBy = currentUser.UserId;

        AddHistory(ctx.Interview, ExitFeedbackResponseRules.HistoryFinalized, from,
            ExitFeedbackResponseRules.StatusFinalized,
            "HR finalized exit feedback. Offboarding case status was not changed.");
        await db.SaveChangesAsync(cancellationToken);
        return await MapHrReviewAsync(assignmentId, cancellationToken);
    }

    async Task<MyExitFeedbackWorkspaceDto> MapMyWorkspaceAsync(Guid assignmentId, CancellationToken cancellationToken)
    {
        var ctx = await LoadOwnedAssignmentAsync(assignmentId, cancellationToken);
        var questions = await LoadQuestionsAsync(ctx.Version.Id, cancellationToken);
        var answers = ExitFeedbackResponseRules.DeserializeAnswers(ctx.Feedback?.ResponsesJson);
        return new MyExitFeedbackWorkspaceDto(
            ctx.Interview.PublicId,
            ctx.Offboarding.PublicId,
            ctx.Offboarding.CaseNumber,
            ctx.Form.Name,
            ctx.Version.VersionNumber,
            ctx.Interview.FeedbackAssignmentStatus ?? ExitFeedbackResponseRules.StatusAssigned,
            ctx.Interview.FeedbackAssignedAt ?? ctx.Interview.CreatedDate,
            ctx.Feedback?.SubmittedAt,
            ctx.Feedback?.FinalizedAt,
            MapVersion(ctx.Version, questions),
            answers);
    }

    async Task<ExitFeedbackHrReviewDto> MapHrReviewAsync(Guid assignmentId, CancellationToken cancellationToken)
    {
        RequireManager();
        var ctx = await LoadAssignmentAsync(assignmentId, cancellationToken);
        var questions = await LoadQuestionsAsync(ctx.Version.Id, cancellationToken);
        var answers = ExitFeedbackResponseRules.DeserializeAnswers(ctx.Feedback?.ResponsesJson);
        return new ExitFeedbackHrReviewDto(
            ctx.Interview.PublicId,
            ctx.Offboarding.PublicId,
            ctx.Offboarding.CaseNumber,
            ctx.Employee.PublicId,
            $"{ctx.Employee.FirstName} {ctx.Employee.LastName}".Trim(),
            ctx.Employee.EmployeeCode,
            ctx.Form.PublicId,
            ctx.Form.Name,
            ctx.Version.PublicId,
            ctx.Version.VersionNumber,
            ctx.Interview.FeedbackAssignmentStatus ?? ExitFeedbackResponseRules.StatusAssigned,
            ctx.Interview.FeedbackAssignedAt ?? ctx.Interview.CreatedDate,
            ctx.Feedback?.SubmittedAt,
            ctx.Feedback?.FinalizedAt,
            ctx.Interview.FeedbackNotifyStatus,
            ctx.Feedback?.InternalHrNotes,
            MapVersion(ctx.Version, questions),
            answers);
    }

    async Task<AssignmentContext> LoadOwnedAssignmentAsync(Guid assignmentId, CancellationToken cancellationToken)
    {
        var employeeId = await RequireMyEmployeeIdAsync(cancellationToken);
        var ctx = await LoadAssignmentAsync(assignmentId, cancellationToken);
        if (ctx.Offboarding.EmployeeId != employeeId)
            throw new KeyNotFoundException("Exit feedback assignment was not found.");
        return ctx;
    }

    async Task<AssignmentContext> LoadAssignmentAsync(Guid assignmentId, CancellationToken cancellationToken)
    {
        var row = await (
            from interview in db.ExitInterviews
            join ofb in db.Offboardings on interview.OffboardingId equals ofb.Id
            join emp in db.Employees on ofb.EmployeeId equals emp.Id
            join form in db.ExitFeedbackForms on interview.FeedbackFormId equals form.Id
            join version in db.ExitFeedbackFormVersions on interview.FeedbackFormVersionId equals version.Id
            where interview.PublicId == assignmentId
                  && interview.CompanyId == CompanyId
                  && !interview.IsDeleted
                  && interview.FeedbackFormVersionId != null
                  && ofb.CompanyId == CompanyId
                  && !ofb.IsDeleted
            select new { interview, ofb, emp, form, version }
        ).FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Exit feedback assignment was not found.");

        var feedback = await db.ExitInterviewFeedbacks
            .FirstOrDefaultAsync(item => item.ExitInterviewId == row.interview.Id
                                         && item.CompanyId == CompanyId
                                         && !item.IsDeleted, cancellationToken);

        return new AssignmentContext(row.interview, row.ofb, row.emp, row.form, row.version, feedback);
    }

    async Task<ExitInterviewFeedback> RequireOrCreateFeedbackAsync(
        ExitInterview interview,
        CancellationToken cancellationToken)
    {
        var existing = await db.ExitInterviewFeedbacks
            .FirstOrDefaultAsync(item => item.ExitInterviewId == interview.Id
                                         && item.CompanyId == CompanyId
                                         && !item.IsDeleted, cancellationToken);
        if (existing is not null) return existing;

        var created = new ExitInterviewFeedback
        {
            PublicId = Guid.NewGuid(),
            CompanyId = CompanyId,
            ExitInterviewId = interview.Id,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.ExitInterviewFeedbacks.Add(created);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return created;
        }
        catch (DbUpdateException)
        {
            db.Entry(created).State = EntityState.Detached;
            return await db.ExitInterviewFeedbacks
                .FirstAsync(item => item.ExitInterviewId == interview.Id
                                    && item.CompanyId == CompanyId
                                    && !item.IsDeleted, cancellationToken);
        }
    }

    void AddHistory(ExitInterview interview, string action, string? from, string? to, string remarks) =>
        db.ExitInterviewHistories.Add(new ExitInterviewHistory
        {
            CompanyId = CompanyId,
            ExitInterviewId = interview.Id,
            Action = action,
            FromStatus = from,
            ToStatus = to,
            Remarks = remarks,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        });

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
        ExitFeedbackResponseRules.EnsureAuthorizedManager(
            currentUser.IsSystemAdmin, currentUser.Permissions, currentUser.Roles);

    static string? Trim(string? value, int max)
    {
        var text = value?.Trim();
        if (string.IsNullOrWhiteSpace(text)) return null;
        return text.Length <= max ? text : text[..max];
    }

    sealed record AssignmentContext(
        ExitInterview Interview,
        ExitRecord Offboarding,
        Employee Employee,
        ExitFeedbackForm Form,
        ExitFeedbackFormVersion Version,
        ExitInterviewFeedback? Feedback);
}
