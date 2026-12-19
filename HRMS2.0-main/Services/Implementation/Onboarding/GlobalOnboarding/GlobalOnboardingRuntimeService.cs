#nullable enable
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Entities.GlobalOnboarding;
using Hrms.Models.Employees;
using Hrms.Models.Onboarding;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.GlobalOnboarding;

public interface IGlobalOnboardingRuntimeService
{
    Task<GobHrAssignmentWorkspaceDto> GetAssignmentWorkspaceAsync(Guid assignmentId, CancellationToken cancellationToken = default);
    Task HealCreditReportExtractionAsync(Guid assignmentId, CancellationToken cancellationToken = default);
    Task<GobHrAssignmentWorkspaceDto> ReviewStageAsync(Guid assignmentId, Guid stageId, HrReviewGobStageRequestDto request, CancellationToken cancellationToken = default);
    Task<GobHrAssignmentWorkspaceDto> ReviewDocumentAsync(Guid assignmentId, Guid stageId, Guid docSubmissionId, HrReviewGobDocumentRequestDto request, CancellationToken cancellationToken = default);
    Task<GobHrAssignmentWorkspaceDto> UploadHrDocumentAsync(Guid assignmentId, Guid stageId, string documentCode, string side, IFormFile file, string? notes, CancellationToken cancellationToken = default);
    Task<(byte[] Bytes, string ContentType, string FileName)> DownloadDocumentForHrAsync(Guid assignmentId, Guid stageId, Guid docSubmissionId, CancellationToken cancellationToken = default);
    Task<(byte[] Bytes, string ContentType, string FileName)> DownloadPhotoForHrAsync(Guid assignmentId, Guid stageId, CancellationToken cancellationToken = default);
    Task<GobHrAssignmentWorkspaceDto> UpdateInternalTaskAsync(Guid assignmentId, Guid stageId, string taskId, HrUpdateGobTaskRequestDto request, CancellationToken cancellationToken = default);
    Task<GobHrAssignmentWorkspaceDto> UpdateVerificationCheckAsync(Guid assignmentId, Guid stageId, HrUpdateGobVerificationRequestDto request, CancellationToken cancellationToken = default);
    Task<GobHrAssignmentWorkspaceDto> RequestCibilReportAsync(Guid assignmentId, Guid stageId, HrRequestCibilReportDto request, CancellationToken cancellationToken = default);
    Task<GobHrAssignmentWorkspaceDto> SubmitCibilMdExceptionAsync(Guid assignmentId, Guid stageId, HrSubmitCibilMdExceptionDto request, IFormFile? approvalFile, CancellationToken cancellationToken = default);
    Task<GobHrAssignmentWorkspaceDto> VerifyCibilMdExceptionAsync(Guid assignmentId, Guid stageId, HrVerifyCibilMdExceptionDto request, CancellationToken cancellationToken = default);
    GobScreeningConfigDto GetScreeningConfig();
    Task<GobHrAssignmentWorkspaceDto> RunScreeningAsync(Guid assignmentId, Guid stageId, string kind, GobRunScreeningRequestDto request, CancellationToken cancellationToken = default);
    Task<GobHrAssignmentWorkspaceDto> FetchScreeningAsync(Guid assignmentId, Guid stageId, string kind, string caseId, CancellationToken cancellationToken = default);
    Task<GobHrAssignmentWorkspaceDto> ApplyQuizOverrideAsync(Guid assignmentId, Guid stageId, HrQuizOverrideGobRequestDto request, CancellationToken cancellationToken = default);
    Task<(byte[] Bytes, string ContentType, string FileName)> GenerateHrReviewPackAsync(Guid assignmentId, CancellationToken cancellationToken = default);
    Task<GobFinalChecklistDto> GetFinalChecklistAsync(Guid assignmentId, CancellationToken cancellationToken = default);
    Task<GobHrAssignmentWorkspaceDto> FinalApproveAsync(Guid assignmentId, HrFinalApproveGobRequestDto request, CancellationToken cancellationToken = default);
    Task<HrConvertGobCandidateResultDto> ConvertToEmployeeAsync(Guid assignmentId, HrConvertGobCandidateRequestDto request, CancellationToken cancellationToken = default);
    Task<GobReferenceCatalogDto> GetReferenceCatalogAsync(CancellationToken cancellationToken = default);
}

public sealed class GlobalOnboardingRuntimeService(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    IEmployeeDirectoryService employeeDirectory,
    IGlobalOnboardingScreeningService screeningService,
    IEmailSender emailSender,
    IConfiguration configuration,
    ILogger<GlobalOnboardingRuntimeService> logger,
    IWebHostEnvironment env,
    IServiceScopeFactory scopeFactory) : IGlobalOnboardingRuntimeService
{
    private static readonly JsonSerializerOptions JsonOpts = GlobalOnboardingRuntimeHelpers.JsonOpts;

    private async Task<long> ResolveCompanyIdAsync(CancellationToken cancellationToken)
    {
        if (currentUser.CompanyId is long cid && cid > 0)
            return cid;

        var fallback = await db.Companies
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => !c.IsDeleted && c.IsActive)
            .OrderBy(c => c.Id)
            .Select(c => c.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (fallback <= 0)
            throw new InvalidOperationException("No active company context is available for Global Onboarding.");

        return fallback;
    }

    private async Task<string> ResolveActorNameAsync(CancellationToken cancellationToken)
    {
        if (currentUser.UserId is long uid && uid > 0)
        {
            var email = await db.Users
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(u => u.Id == uid)
                .Select(u => u.Email)
                .FirstOrDefaultAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(email)) return email!;
        }
        return "HR Admin";
    }

    public async Task<GobHrAssignmentWorkspaceDto> GetAssignmentWorkspaceAsync(
        Guid assignmentId,
        CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var assignment = await RequireAssignmentAsync(assignmentId, companyId, cancellationToken);

        // Heal package + stage progress if candidate final-submitted but statuses lagged.
        if (assignment.InvitationStatus.Equals("PackageSubmitted", StringComparison.OrdinalIgnoreCase))
        {
            var now = DateTime.UtcNow;
            var healed = false;
            if (!assignment.AssignmentStatus.Equals("Submitted", StringComparison.OrdinalIgnoreCase)
                && !assignment.AssignmentStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase)
                && !assignment.AssignmentStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase)
                && !assignment.AssignmentStatus.Equals("OnHold", StringComparison.OrdinalIgnoreCase))
            {
                assignment.AssignmentStatus = "Submitted";
                healed = true;
            }

            foreach (var st in assignment.Stages.Where(s =>
                s.IsApplicable
                && s.CandidateVisible
                && !GlobalOnboardingRuntimeHelpers.IsStageDone(s)
                && (s.StageStatus.Equals("InProgress", StringComparison.OrdinalIgnoreCase)
                    || s.StageCode.Contains("FINAL", StringComparison.OrdinalIgnoreCase)
                    || s.StageCode.Contains("ACKNOWLEDG", StringComparison.OrdinalIgnoreCase)
                    || (s.StageType ?? string.Empty).Equals("Review", StringComparison.OrdinalIgnoreCase)
                    || (s.StageNameSnapshot ?? string.Empty).Contains("Acknowledgement", StringComparison.OrdinalIgnoreCase))))
            {
                st.StageStatus = "Submitted";
                st.SubmittedAtUtc ??= now;
                st.ModifiedDate = now;
                healed = true;
            }

            if (healed)
            {
                assignment.ModifiedDate = now;
                await db.SaveChangesAsync(cancellationToken);
            }
        }

        // Never block HR Review load on PDF extraction / remote heal (was ~25s → 499).
        // Queue a background heal so bogus/missing scores still correct after first paint.
        QueueBackgroundCreditReportHeal(assignmentId);

        cancellationToken.ThrowIfCancellationRequested();
        return await BuildWorkspaceDtoAsync(assignment, cancellationToken);
    }

    public async Task HealCreditReportExtractionAsync(
        Guid assignmentId,
        CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var assignment = await RequireAssignmentAsync(assignmentId, companyId, cancellationToken);
        await TryHealCreditReportExtractionAsync(assignment, cancellationToken);
    }

    private void QueueBackgroundCreditReportHeal(Guid assignmentId)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var runtime = scope.ServiceProvider.GetRequiredService<IGlobalOnboardingRuntimeService>();
                using var healCts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
                await runtime.HealCreditReportExtractionAsync(assignmentId, healCts.Token);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Background credit report heal failed for assignment {AssignmentId}.", assignmentId);
            }
        });
    }

    public async Task<GobHrAssignmentWorkspaceDto> ReviewStageAsync(
        Guid assignmentId,
        Guid stageId,
        HrReviewGobStageRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var assignment = await RequireAssignmentAsync(assignmentId, companyId, cancellationToken);
        var stage = assignment.Stages.FirstOrDefault(s => s.PublicId == stageId)
            ?? throw new KeyNotFoundException("Onboarding stage was not found on this assignment.");

        var actor = await ResolveActorNameAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var action = (request.Action ?? string.Empty).Trim();

        var sub = await GetOrCreateSubmissionAsync(assignment, stage, cancellationToken);

        if (request.OverrideQuizPass)
        {
            var existingCount = await db.GobCandidateQuizAttempts
                .IgnoreQueryFilters()
                .CountAsync(a => a.AssignmentStageId == stage.Id, cancellationToken);

            db.GobCandidateQuizAttempts.Add(new GobCandidateQuizAttempt
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                AssignmentId = assignment.Id,
                AssignmentStageId = stage.Id,
                AttemptNumber = existingCount + 1,
                AnswersJson = "{}",
                CorrectCount = 0,
                TotalQuestions = 0,
                ScorePercent = 100,
                PassingScorePercent = 100,
                Passed = true,
                IsHrOverride = true,
                OverrideReason = string.IsNullOrWhiteSpace(request.Remarks) ? "HR Override" : request.Remarks.Trim(),
                OverrideByName = actor,
                AttemptedAtUtc = now,
            });
        }

        switch (action.ToLowerInvariant())
        {
            case "approve":
            case "completeinternal":
                stage.StageStatus = "Completed";
                stage.CompletedAtUtc = now;
                stage.ReviewedAtUtc = now;
                stage.ReviewerName = actor;
                stage.CorrectionRemarks = null;
                sub.ReviewStatus = "Approved";
                sub.CorrectionRemarks = null;
                break;

            case "requestcorrection":
                if (string.IsNullOrWhiteSpace(request.Remarks))
                    throw new InvalidOperationException("Please provide correction remarks explaining what the candidate must fix.");
                stage.StageStatus = "CorrectionRequested";
                stage.ReviewedAtUtc = now;
                stage.ReviewerName = actor;
                stage.CorrectionRemarks = request.Remarks.Trim();
                sub.ReviewStatus = "CorrectionRequested";
                sub.CorrectionRemarks = request.Remarks.Trim();
                break;

            case "reject":
                if (string.IsNullOrWhiteSpace(request.Remarks))
                    throw new InvalidOperationException("Please provide rejection remarks.");
                stage.StageStatus = "Rejected";
                stage.ReviewedAtUtc = now;
                stage.ReviewerName = actor;
                stage.CorrectionRemarks = request.Remarks.Trim();
                sub.ReviewStatus = "Rejected";
                sub.CorrectionRemarks = request.Remarks.Trim();
                break;

            case "overrideexception":
                if (string.IsNullOrWhiteSpace(request.Remarks))
                    throw new InvalidOperationException("An exception reason is required for authorized overrides.");
                stage.StageStatus = "Exception";
                stage.IsExceptionApproved = true;
                stage.ExceptionReason = request.Remarks.Trim();
                stage.ReviewedAtUtc = now;
                stage.CompletedAtUtc = now;
                stage.ReviewerName = actor;
                sub.ReviewStatus = "ExceptionApproved";
                sub.IsExceptionApproved = true;
                sub.ExceptionReason = request.Remarks.Trim();
                sub.ExceptionApprovedByName = actor;
                sub.ExceptionApprovedAtUtc = now;
                break;

            default:
                throw new InvalidOperationException($"Unsupported HR review action '{request.Action}'.");
        }

        if (request.InternalHrNotes is not null)
        {
            stage.InternalHrNotes = request.InternalHrNotes.Trim();
            sub.InternalHrNotes = request.InternalHrNotes.Trim();
        }
        sub.ReviewedByUserId = currentUser.UserId;
        sub.ReviewedByName = actor;
        sub.ReviewedAtUtc = now;
        sub.ModifiedDate = now;
        stage.ModifiedDate = now;

        if (assignment.AssignmentStatus is "Assigned" or "InvitationSent")
            assignment.AssignmentStatus = "InProgress";
        assignment.ModifiedDate = now;

        WriteHrAudit(companyId, assignment, $"StageReview_{action}", actor,
            $"HR {action} on stage '{stage.StageNameSnapshot}'" + (string.IsNullOrWhiteSpace(request.Remarks) ? "." : $": {request.Remarks.Trim()}"));

        await db.SaveChangesAsync(cancellationToken);

        if (action.Equals("RequestCorrection", StringComparison.OrdinalIgnoreCase))
        {
            await TrySendCandidateStatusEmailAsync(
                assignment,
                $"Action Required – Correction Requested ({stage.StageNameSnapshot})",
                $"HR has requested a correction on your onboarding stage <strong>{System.Net.WebUtility.HtmlEncode(stage.StageNameSnapshot)}</strong>:<br/><blockquote style=\"border-left:3px solid #b89227;padding-left:10px;margin:10px 0;\">{System.Net.WebUtility.HtmlEncode(request.Remarks ?? string.Empty)}</blockquote>Please log back into your onboarding portal to update and re-submit.",
                cancellationToken);
        }
        else if (action.Equals("Reject", StringComparison.OrdinalIgnoreCase))
        {
            await TrySendCandidateStatusEmailAsync(
                assignment,
                $"Onboarding Stage Update – {stage.StageNameSnapshot}",
                $"Your submission for <strong>{System.Net.WebUtility.HtmlEncode(stage.StageNameSnapshot)}</strong> could not be approved. Remarks: {System.Net.WebUtility.HtmlEncode(request.Remarks ?? string.Empty)}. Please contact HR for next steps.",
                cancellationToken);
        }

        return await BuildWorkspaceDtoAsync(assignment, cancellationToken);
    }

    public async Task<GobHrAssignmentWorkspaceDto> ReviewDocumentAsync(
        Guid assignmentId,
        Guid stageId,
        Guid docSubmissionId,
        HrReviewGobDocumentRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var assignment = await RequireAssignmentAsync(assignmentId, companyId, cancellationToken);
        var stage = assignment.Stages.FirstOrDefault(s => s.PublicId == stageId)
            ?? throw new KeyNotFoundException("Onboarding stage was not found.");

        var doc = await db.GobCandidateDocumentSubmissions
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(d => d.PublicId == docSubmissionId && d.AssignmentStageId == stage.Id && d.CompanyId == companyId && !d.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Document submission was not found.");

        var actor = await ResolveActorNameAsync(cancellationToken);
        var now = DateTime.UtcNow;

        doc.ReviewStatus = (request.Action ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "approve" => "Approved",
            "reject" => "Rejected",
            "requestcorrection" => "CorrectionRequested",
            _ => throw new InvalidOperationException($"Unsupported document review action '{request.Action}'."),
        };

        doc.CorrectionRemarks = string.IsNullOrWhiteSpace(request.CorrectionRemarks) ? null : request.CorrectionRemarks.Trim();
        if (request.InternalHrNotes is not null)
            doc.InternalHrNotes = request.InternalHrNotes.Trim();
        doc.ReviewedByName = actor;
        doc.ReviewedAtUtc = now;
        doc.ModifiedDate = now;

        WriteHrAudit(companyId, assignment, "DocumentReviewed", actor,
            $"HR marked document '{doc.DocumentName}' ({doc.Side}) as {doc.ReviewStatus}.");

        await db.SaveChangesAsync(cancellationToken);
        return await BuildWorkspaceDtoAsync(assignment, cancellationToken);
    }

    public async Task<(byte[] Bytes, string ContentType, string FileName)> DownloadDocumentForHrAsync(
        Guid assignmentId,
        Guid stageId,
        Guid docSubmissionId,
        CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var assignment = await RequireAssignmentAsync(assignmentId, companyId, cancellationToken);
        var stage = assignment.Stages.FirstOrDefault(s => s.PublicId == stageId)
            ?? throw new KeyNotFoundException("Onboarding stage was not found.");

        var doc = await db.GobCandidateDocumentSubmissions
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.PublicId == docSubmissionId && d.AssignmentStageId == stage.Id && d.CompanyId == companyId && !d.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Document submission not found.");

        var storage = await db.FileStorages
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == doc.FileStorageId && f.CompanyId == companyId, cancellationToken)
            ?? throw new KeyNotFoundException("Stored document file not found.");

        var fullPath = Path.Combine(env.ContentRootPath, storage.LocalRelativePath ?? storage.ObjectKey);
        if (!System.IO.File.Exists(fullPath))
            throw new FileNotFoundException("Stored document file is unavailable on disk.");

        return (await System.IO.File.ReadAllBytesAsync(fullPath, cancellationToken), storage.ContentType ?? "application/octet-stream", storage.FileName);
    }

    public async Task<(byte[] Bytes, string ContentType, string FileName)> DownloadPhotoForHrAsync(
        Guid assignmentId,
        Guid stageId,
        CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var assignment = await RequireAssignmentAsync(assignmentId, companyId, cancellationToken);
        var stage = assignment.Stages.FirstOrDefault(s => s.PublicId == stageId)
            ?? throw new KeyNotFoundException("Onboarding stage was not found.");

        var sub = await db.GobCandidateStageSubmissions
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.AssignmentStageId == stage.Id, cancellationToken);

        var capState = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub?.CapabilityStateJson);
        if (capState.Photo?.FileStorageId is null)
            throw new KeyNotFoundException("No profile photo uploaded for this stage.");

        var storage = await db.FileStorages
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == capState.Photo.FileStorageId.Value && f.CompanyId == companyId, cancellationToken)
            ?? throw new KeyNotFoundException("Stored profile photo not found.");

        var fullPath = Path.Combine(env.ContentRootPath, storage.LocalRelativePath ?? storage.ObjectKey);
        if (!System.IO.File.Exists(fullPath))
            throw new FileNotFoundException("Stored photo file is unavailable on disk.");

        return (await System.IO.File.ReadAllBytesAsync(fullPath, cancellationToken), storage.ContentType ?? "image/jpeg", storage.FileName);
    }

    public async Task<GobHrAssignmentWorkspaceDto> UploadHrDocumentAsync(
        Guid assignmentId,
        Guid stageId,
        string documentCode,
        string side,
        IFormFile file,
        string? notes,
        CancellationToken cancellationToken = default)
    {
        if (file is null || file.Length == 0)
            throw new InvalidOperationException("Please select a non-empty file to upload.");

        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var assignment = await RequireAssignmentAsync(assignmentId, companyId, cancellationToken);
        var stage = assignment.Stages.FirstOrDefault(s => s.PublicId == stageId)
            ?? throw new KeyNotFoundException("Onboarding stage was not found.");

        var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, stage);
        var normalizedCode = documentCode.Trim().ToUpperInvariant();
        var docReq = (cfg.Documents ?? []).FirstOrDefault(d => d.Code.Equals(normalizedCode, StringComparison.OrdinalIgnoreCase));
        var docName = docReq?.Name ?? normalizedCode.Replace('_', ' ');

        var normalizedSide = (side ?? "Single").Trim().ToLowerInvariant() switch
        {
            "front" => "Front",
            "back" => "Back",
            _ => "Single",
        };

        var storage = await StoreHrFileAsync(companyId, file, cancellationToken);
        var actor = await ResolveActorNameAsync(cancellationToken);
        var now = DateTime.UtcNow;

        if (docReq is { AllowMultipleFiles: false })
        {
            var prev = await db.GobCandidateDocumentSubmissions
                .IgnoreQueryFilters()
                .Where(d => d.AssignmentStageId == stage.Id && !d.IsDeleted && d.DocumentCode == normalizedCode && d.Side == normalizedSide)
                .ToListAsync(cancellationToken);
            foreach (var p in prev)
            {
                p.IsDeleted = true;
                p.ModifiedDate = now;
            }
        }

        db.GobCandidateDocumentSubmissions.Add(new GobCandidateDocumentSubmission
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            AssignmentId = assignment.Id,
            AssignmentStageId = stage.Id,
            DocumentCode = normalizedCode,
            DocumentName = docName,
            Side = normalizedSide,
            FileStorageId = storage.Id,
            FileName = storage.FileName,
            ContentType = storage.ContentType ?? "application/octet-stream",
            FileSizeBytes = storage.FileSizeBytes,
            ReviewStatus = "Approved",
            InternalHrNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            ReviewedByName = actor,
            ReviewedAtUtc = now,
            UploadedByHr = true,
            CreatedDate = now,
        });

        WriteHrAudit(companyId, assignment, "HrDocumentUploaded", actor,
            $"HR uploaded evidence document '{docName}' ({storage.FileName}) on stage '{stage.StageNameSnapshot}'.");

        if (GobCreditBureauReportProcessor.IsCreditBureauReportCode(normalizedCode)
            || GobCreditBureauReportProcessor.IsCreditVerificationStage(stage.StageCode))
        {
            await ProcessHrCreditReportExtractionAsync(assignment, stage, storage, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        return await BuildWorkspaceDtoAsync(assignment, cancellationToken);
    }

    private async Task ProcessHrCreditReportExtractionAsync(
        GobCandidateAssignment assignment,
        GobCandidateAssignmentStage stage,
        FileStorage storage,
        CancellationToken cancellationToken)
    {
        var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, stage);
        if (cfg.Capabilities?.Verification is not { Enabled: true })
            return;

        var sub = await GetOrCreateSubmissionAsync(assignment, stage, cancellationToken);
        var state = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub.CapabilityStateJson);
        var relative = storage.LocalRelativePath ?? storage.ObjectKey ?? string.Empty;
        var fullPath = Path.Combine(env.ContentRootPath, relative.Replace('/', Path.DirectorySeparatorChar));

        var candidate = await db.Candidates
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == assignment.CandidateId && !c.IsDeleted, cancellationToken);
        var candidateName = candidate is null
            ? null
            : $"{candidate.FirstName} {candidate.LastName}".Trim();

        var extraction = await GobCreditBureauReportProcessor.ExtractFromFileAsync(
            fullPath, storage.FileName, candidateName, logger, cancellationToken);
        var now = DateTime.UtcNow;
        GobCreditBureauReportProcessor.ApplyToCapabilityState(
            state, cfg.Capabilities?.Verification, extraction, now);

        sub.CapabilityStateJson = GobCreditBureauReportProcessor.SerializeCapabilityState(state);
        sub.ModifiedDate = now;
        stage.ModifiedDate = now;
        if (stage.StageStatus == "Pending")
        {
            stage.StageStatus = "InProgress";
            stage.StartedAtUtc ??= now;
        }

        var item = CibilVerificationProcessor.EnsurePrimaryCheck(
            state.Verification!, cfg.Capabilities?.Verification);
        var bureauLabel = assignment.CountryCode.Equals("AE", StringComparison.OrdinalIgnoreCase) ? "AECB" : "CIBIL";
        WriteHrAudit(assignment.CompanyId, assignment, "CreditReportExtracted",
            await ResolveActorNameAsync(cancellationToken),
            $"HR {bureauLabel} report extraction={extraction.ExtractionStatus}; Eligibility={item.EligibilityStatus}; Score={item.ScoreOrValue ?? "n/a"}.");
    }

    private async Task TryHealCreditReportExtractionAsync(
        GobCandidateAssignment assignment,
        CancellationToken cancellationToken)
    {
        var creditStages = assignment.Stages
            .Where(s => s.IsApplicable && GobCreditBureauReportProcessor.IsCreditVerificationStage(s.StageCode))
            .ToList();
        if (creditStages.Count == 0) return;

        var stageIds = creditStages.Select(s => s.Id).ToList();
        var docs = await db.GobCandidateDocumentSubmissions
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(d => stageIds.Contains(d.AssignmentStageId) && !d.IsDeleted)
            .OrderByDescending(d => d.CreatedDate)
            .ToListAsync(cancellationToken);
        if (docs.Count == 0) return;

        var candidate = await db.Candidates
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == assignment.CandidateId && !c.IsDeleted, cancellationToken);
        var candidateName = candidate is null
            ? null
            : $"{candidate.FirstName} {candidate.LastName}".Trim();

        var changed = false;
        foreach (var stage in creditStages)
        {
            var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, stage);
            if (cfg.Capabilities?.Verification is not { Enabled: true } verCap)
                continue;

            var sub = await GetOrCreateSubmissionAsync(assignment, stage, cancellationToken);
            var state = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub.CapabilityStateJson);
            var primary = state.Verification?.Checks?.FirstOrDefault();
            // Skip only when a plausible bureau score (0 or 300–900) is already persisted.
            // Values like 202 from "AECB-2026..." report refs must be re-extracted.
            var hasPlausibleScore = CibilEligibilityRuleEvaluator.TryParseScore(primary?.ScoreOrValue, out var existingScore)
                && (existingScore == 0m || existingScore is >= 300 and <= 900);
            if (hasPlausibleScore
                && primary?.Status is "Cleared" or "Review" or "Exception" or "Failed")
            {
                continue;
            }

            var report = docs.FirstOrDefault(d =>
                d.AssignmentStageId == stage.Id
                && (GobCreditBureauReportProcessor.IsCreditBureauReportCode(d.DocumentCode)
                    || (!d.DocumentCode.Contains("APPROVAL", StringComparison.OrdinalIgnoreCase)
                        && (d.DocumentName?.Contains("Credit", StringComparison.OrdinalIgnoreCase) == true
                            || d.DocumentName?.Contains("AECB", StringComparison.OrdinalIgnoreCase) == true
                            || d.DocumentName?.Contains("CIBIL", StringComparison.OrdinalIgnoreCase) == true))));
            if (report is null) continue;

            var storage = await db.FileStorages
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(f => f.Id == report.FileStorageId, cancellationToken);
            if (storage is null) continue;

            var relative = storage.LocalRelativePath ?? storage.ObjectKey ?? string.Empty;
            var fullPath = Path.Combine(env.ContentRootPath, relative.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(fullPath)) continue;

            var extraction = await GobCreditBureauReportProcessor.ExtractFromFileAsync(
                fullPath, storage.FileName, candidateName, logger, cancellationToken);
            var now = DateTime.UtcNow;
            GobCreditBureauReportProcessor.ApplyToCapabilityState(state, verCap, extraction, now);
            sub.CapabilityStateJson = GobCreditBureauReportProcessor.SerializeCapabilityState(state);
            sub.ModifiedDate = now;
            stage.ModifiedDate = now;
            if (stage.StageStatus == "Pending")
            {
                stage.StageStatus = "InProgress";
                stage.StartedAtUtc ??= now;
            }
            changed = true;

            logger.LogInformation(
                "Healed credit report extraction for assignment {AssignmentId} stage {StageCode}: {Status} score={Score}",
                assignment.PublicId, stage.StageCode, extraction.ExtractionStatus, extraction.Score);
        }

        if (changed)
            await db.SaveChangesAsync(cancellationToken);
    }

    public GobScreeningConfigDto GetScreeningConfig() => screeningService.GetConfig();

    public async Task<GobHrAssignmentWorkspaceDto> RunScreeningAsync(
        Guid assignmentId,
        Guid stageId,
        string kind,
        GobRunScreeningRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var assignment = await RequireAssignmentAsync(assignmentId, companyId, cancellationToken);
        var stage = assignment.Stages.FirstOrDefault(s => s.PublicId == stageId)
            ?? throw new KeyNotFoundException("Onboarding stage was not found.");

        var candidate = await db.Candidates
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == assignment.CandidateId && !c.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Candidate not found.");

        var mergedForm = await LoadMergedFormDataAsync(assignment, cancellationToken);
        var candidateName = $"{candidate.FirstName} {candidate.LastName}".Trim();
        var fatherName = ExtractFormText(mergedForm, "FATHER_NAME");
        var stateName = ExtractFormText(mergedForm, "STATE");
        var cityName = ExtractFormText(mergedForm, "CITY");
        var actor = await ResolveActorNameAsync(cancellationToken);

        var result = await screeningService.RunScreeningAsync(
            kind, candidateName, fatherName, stateName, cityName, request, actor, cancellationToken);

        var sub = await GetOrCreateSubmissionAsync(assignment, stage, cancellationToken);
        var state = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub.CapabilityStateJson);
        state.Verification ??= new GobVerificationRuntimeState();
        state.Verification.Screenings.Insert(0, result);
        if (state.Verification.Screenings.Count > 25)
            state.Verification.Screenings = state.Verification.Screenings.Take(25).ToList();

        sub.CapabilityStateJson = JsonSerializer.Serialize(state, JsonOpts);
        sub.ModifiedDate = DateTime.UtcNow;
        if (stage.StageStatus == "Pending")
        {
            stage.StageStatus = "InProgress";
            stage.StartedAtUtc ??= DateTime.UtcNow;
        }
        stage.ModifiedDate = DateTime.UtcNow;

        WriteHrAudit(companyId, assignment, "ScreeningExecuted", actor,
            $"Executed {result.Kind} screening ({result.ProviderMode}) → Status: {result.Status}, Risk: {result.RiskLevel}.");

        await db.SaveChangesAsync(cancellationToken);
        return await BuildWorkspaceDtoAsync(assignment, cancellationToken);
    }

    public async Task<GobHrAssignmentWorkspaceDto> FetchScreeningAsync(
        Guid assignmentId,
        Guid stageId,
        string kind,
        string caseId,
        CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var assignment = await RequireAssignmentAsync(assignmentId, companyId, cancellationToken);
        var stage = assignment.Stages.FirstOrDefault(s => s.PublicId == stageId)
            ?? throw new KeyNotFoundException("Onboarding stage was not found.");

        var actor = await ResolveActorNameAsync(cancellationToken);
        var result = await screeningService.FetchScreeningAsync(kind, caseId, actor, cancellationToken);

        var sub = await GetOrCreateSubmissionAsync(assignment, stage, cancellationToken);
        var state = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub.CapabilityStateJson);
        state.Verification ??= new GobVerificationRuntimeState();
        state.Verification.Screenings.Insert(0, result);

        sub.CapabilityStateJson = JsonSerializer.Serialize(state, JsonOpts);
        sub.ModifiedDate = DateTime.UtcNow;
        stage.ModifiedDate = DateTime.UtcNow;

        WriteHrAudit(companyId, assignment, "ScreeningFetched", actor,
            $"Fetched {result.Kind} screening Case '{caseId}' → Status: {result.Status}, Risk: {result.RiskLevel}.");

        await db.SaveChangesAsync(cancellationToken);
        return await BuildWorkspaceDtoAsync(assignment, cancellationToken);
    }

    public async Task<GobHrAssignmentWorkspaceDto> UpdateInternalTaskAsync(
        Guid assignmentId,
        Guid stageId,
        string taskId,
        HrUpdateGobTaskRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var assignment = await RequireAssignmentAsync(assignmentId, companyId, cancellationToken);
        var stage = assignment.Stages.FirstOrDefault(s => s.PublicId == stageId)
            ?? throw new KeyNotFoundException("Onboarding stage was not found.");

        var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, stage);
        var task = (cfg.Capabilities?.Tasks?.Tasks ?? []).FirstOrDefault(t => t.Id.Equals(taskId, StringComparison.OrdinalIgnoreCase))
            ?? throw new KeyNotFoundException("Task not found in stage snapshot.");

        var actor = await ResolveActorNameAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var sub = await GetOrCreateSubmissionAsync(assignment, stage, cancellationToken);
        var state = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub.CapabilityStateJson);

        var item = state.Tasks.FirstOrDefault(t => t.TaskId.Equals(task.Id, StringComparison.OrdinalIgnoreCase));
        if (item is null)
        {
            item = new GobTaskRuntimeItemState { TaskId = task.Id };
            state.Tasks.Add(item);
        }

        item.Status = request.Status;
        item.EvidenceNotes = request.EvidenceNotes?.Trim();
        item.CompletedByName = actor;
        item.CompletedAtUtc = request.Status.Equals("Completed", StringComparison.OrdinalIgnoreCase) ? now : null;

        sub.CapabilityStateJson = JsonSerializer.Serialize(state, JsonOpts);
        sub.ModifiedDate = now;

        // Auto-complete internal task stage if all mandatory tasks are now completed
        var mandatoryTasks = (cfg.Capabilities?.Tasks?.Tasks ?? []).Where(t => t.Mandatory).ToList();
        bool allMandatoryDone = mandatoryTasks.Count > 0 && mandatoryTasks.All(mt =>
            state.Tasks.Any(x => x.TaskId.Equals(mt.Id, StringComparison.OrdinalIgnoreCase) && x.Status.Equals("Completed", StringComparison.OrdinalIgnoreCase)));

        if (allMandatoryDone && !stage.CandidateVisible)
        {
            stage.StageStatus = "Completed";
            stage.CompletedAtUtc = now;
            stage.ReviewerName = actor;
            sub.ReviewStatus = "Approved";
        }
        else if (stage.StageStatus == "Pending")
        {
            stage.StageStatus = "InProgress";
            stage.StartedAtUtc ??= now;
        }
        stage.ModifiedDate = now;

        WriteHrAudit(companyId, assignment, "TaskUpdated", actor,
            $"Updated task '{task.Title}' in '{stage.StageNameSnapshot}' to '{request.Status}'.");

        await db.SaveChangesAsync(cancellationToken);
        return await BuildWorkspaceDtoAsync(assignment, cancellationToken);
    }

    public async Task<GobHrAssignmentWorkspaceDto> UpdateVerificationCheckAsync(
        Guid assignmentId,
        Guid stageId,
        HrUpdateGobVerificationRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var assignment = await RequireAssignmentAsync(assignmentId, companyId, cancellationToken);
        var stage = assignment.Stages.FirstOrDefault(s => s.PublicId == stageId)
            ?? throw new KeyNotFoundException("Onboarding stage was not found.");

        var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, stage);
        var check = (cfg.Capabilities?.Verification?.Checks ?? []).FirstOrDefault(c => c.Id.Equals(request.CheckId, StringComparison.OrdinalIgnoreCase))
            ?? throw new KeyNotFoundException("Verification check not found in stage snapshot.");

        var actor = await ResolveActorNameAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var sub = await GetOrCreateSubmissionAsync(assignment, stage, cancellationToken);
        var state = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub.CapabilityStateJson);
        state.Verification ??= new GobVerificationRuntimeState();

        var item = state.Verification.Checks.FirstOrDefault(c => c.CheckId.Equals(check.Id, StringComparison.OrdinalIgnoreCase));
        if (item is null)
        {
            item = new GobVerificationCheckResultState { CheckId = check.Id, CheckCode = check.Code };
            state.Verification.Checks.Add(item);
        }

        var resolvedStatus = (request.Status ?? string.Empty).Trim();
        var scoreRaw = request.ScoreOrValue?.Trim();
        decimal? parsedScore = CibilEligibilityRuleEvaluator.TryParseScore(scoreRaw, out var numericScore)
            ? numericScore
            : null;

        if (string.IsNullOrWhiteSpace(resolvedStatus) || resolvedStatus.Equals("Auto", StringComparison.OrdinalIgnoreCase))
        {
            // Prefer configured CIBIL rule engine; fall back to legacy AutoClearMinScore.
            if (parsedScore is null
                && !string.IsNullOrWhiteSpace(item.ScoreOrValue)
                && CibilEligibilityRuleEvaluator.TryParseScore(item.ScoreOrValue, out var existingScore))
            {
                parsedScore = existingScore;
                scoreRaw = item.ScoreOrValue;
            }

            var hasScore = parsedScore is not null;
            var eval = CibilEligibilityRuleEvaluator.Evaluate(
                cfg.Capabilities?.Verification,
                parsedScore,
                extractionFailed: !hasScore);

            CibilVerificationProcessor.ApplyEvaluation(item, eval, now, overwriteStatus: true);
            resolvedStatus = item.Status;
            if (parsedScore is not null)
                item.ScoreOrValue = parsedScore.Value.ToString("0");
        }
        else
        {
            if (parsedScore is not null)
                item.ScoreOrValue = parsedScore.Value.ToString("0");
            else if (!string.IsNullOrWhiteSpace(scoreRaw))
                item.ScoreOrValue = scoreRaw;
        }

        if (string.IsNullOrWhiteSpace(resolvedStatus))
            resolvedStatus = "Pending";

        if (resolvedStatus.Equals("Exception", StringComparison.OrdinalIgnoreCase)
            && check.RequireMdApprovalOnException
            && string.IsNullOrWhiteSpace(request.EvidenceNotes))
        {
            throw new InvalidOperationException($"MD Approval justification / evidence notes are required to record an Exception for '{check.Name}'.");
        }

        // Config-driven Evidence Check on MD Exception: if RequireMdApprovalOnException is true
        // and the stage configures an approval document, require at least one approval/HR evidence doc uploaded.
        if (resolvedStatus.Equals("Exception", StringComparison.OrdinalIgnoreCase) && check.RequireMdApprovalOnException)
        {
            var hasConfiguredApprovalDoc = (cfg.Documents ?? [])
                .Any(d => d.Enabled && d.Code.Contains("APPROVAL", StringComparison.OrdinalIgnoreCase));
            if (hasConfiguredApprovalDoc)
            {
                var hasUploadedApprovalOrHrDoc = await db.GobCandidateDocumentSubmissions
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .AnyAsync(d => d.AssignmentStageId == stage.Id
                        && !d.IsDeleted
                        && (d.UploadedByHr || d.DocumentCode.Contains("APPROVAL", StringComparison.OrdinalIgnoreCase)),
                        cancellationToken);

                if (!hasUploadedApprovalOrHrDoc)
                {
                    throw new InvalidOperationException($"Upload the supporting approval / HR evidence document before recording an Exception for '{check.Name}'.");
                }
            }

            item.ExceptionStatus = "ExceptionSubmitted";
            item.ExceptionReason = request.EvidenceNotes?.Trim();
            item.ExceptionSubmittedBy = actor;
            item.ExceptionSubmittedAtUtc = now;
            item.EligibilityStatus ??= "ReviewRequired";
        }

        if (!resolvedStatus.Equals("Auto", StringComparison.OrdinalIgnoreCase))
            item.Status = resolvedStatus;
        item.EvidenceNotes = request.EvidenceNotes?.Trim() ?? item.EvidenceNotes;
        item.RiskLevel = request.RiskLevel?.Trim() ?? item.RiskLevel;
        if (!string.IsNullOrWhiteSpace(request.ScreeningSummary))
            item.ScreeningSummary = request.ScreeningSummary.Trim();
        item.ReviewerName = actor;
        item.ReviewedAtUtc = now;
        CibilVerificationProcessor.SyncSummary(state.Verification, item);

        sub.CapabilityStateJson = JsonSerializer.Serialize(state, JsonOpts);
        sub.ModifiedDate = now;

        var mandatoryChecks = (cfg.Capabilities?.Verification?.Checks ?? []).Where(c => c.Mandatory).ToList();
        bool allCleared = mandatoryChecks.Count > 0 && mandatoryChecks.All(mc =>
            state.Verification.Checks.Any(x => x.CheckId.Equals(mc.Id, StringComparison.OrdinalIgnoreCase) &&
                (x.Status.Equals("Cleared", StringComparison.OrdinalIgnoreCase)
                 || (x.Status.Equals("Exception", StringComparison.OrdinalIgnoreCase)
                     && (!mc.RequireMdApprovalOnException || !string.IsNullOrWhiteSpace(x.EvidenceNotes))))));

        if (allCleared)
        {
            stage.StageStatus = "Completed";
            stage.CompletedAtUtc = now;
            stage.ReviewerName = actor;
            sub.ReviewStatus = "Approved";
        }
        else if (stage.StageStatus == "Pending")
        {
            stage.StageStatus = "InProgress";
            stage.StartedAtUtc ??= now;
        }
        stage.ModifiedDate = now;

        WriteHrAudit(companyId, assignment, "VerificationUpdated", actor,
            $"Recorded verification check '{check.Name}' as '{resolvedStatus}'{(string.IsNullOrWhiteSpace(item.ScoreOrValue) ? "" : $" (Score: {item.ScoreOrValue})")} in '{stage.StageNameSnapshot}'.");

        await db.SaveChangesAsync(cancellationToken);
        return await BuildWorkspaceDtoAsync(assignment, cancellationToken);
    }

    public async Task<GobHrAssignmentWorkspaceDto> RequestCibilReportAsync(
        Guid assignmentId,
        Guid stageId,
        HrRequestCibilReportDto request,
        CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var assignment = await RequireAssignmentAsync(assignmentId, companyId, cancellationToken);
        var stage = assignment.Stages.FirstOrDefault(s => s.PublicId == stageId)
            ?? throw new KeyNotFoundException("Onboarding stage was not found.");
        if (!stage.StageCode.Contains("CIBIL", StringComparison.OrdinalIgnoreCase)
            && !stage.StageCode.Contains("CREDIT", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("CIBIL report request is only available on Credit Check stages.");

        var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, stage);
        var actor = await ResolveActorNameAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var sub = await GetOrCreateSubmissionAsync(assignment, stage, cancellationToken);
        var state = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub.CapabilityStateJson);
        state.Verification ??= new GobVerificationRuntimeState();
        var item = CibilVerificationProcessor.EnsurePrimaryCheck(state.Verification, cfg.Capabilities?.Verification);

        if (!request.Resend
            && string.Equals(item.RequestStatus, "RequestSent", StringComparison.OrdinalIgnoreCase)
            && item.RequestSentAtUtc is not null
            && item.RequestSentAtUtc > now.AddHours(-1))
        {
            throw new InvalidOperationException("A CIBIL request was already sent recently. Use Resend if you need to send again.");
        }

        // Rotate invitation token so the email contains a usable portal link.
        var rawToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        assignment.InvitationTokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken))).ToLowerInvariant();
        assignment.InvitationExpiresAtUtc = now.AddDays(14);
        assignment.ModifiedDate = now;

        item.RequestStatus = "RequestSent";
        item.RequestSentAtUtc = now;
        item.ExceptionStatus ??= "ExceptionNotRequested";
        CibilVerificationProcessor.SyncSummary(state.Verification, item);
        sub.CapabilityStateJson = JsonSerializer.Serialize(state, JsonOpts);
        sub.ModifiedDate = now;
        if (stage.StageStatus == "Pending")
        {
            stage.StageStatus = "InProgress";
            stage.StartedAtUtc ??= now;
        }
        stage.ModifiedDate = now;

        var publicUrl = (configuration["App:PublicUrl"] ?? configuration["Frontend:BaseUrl"] ?? "http://localhost:5175").TrimEnd('/');
        var portalUrl = $"{publicUrl}/global-onboarding/portal/{Uri.EscapeDataString(rawToken)}";
        var remarks = string.IsNullOrWhiteSpace(request.Remarks) ? "" : $"<p>{System.Net.WebUtility.HtmlEncode(request.Remarks.Trim())}</p>";
        await TrySendCandidateStatusEmailAsync(
            assignment,
            request.Resend ? "Reminder: Upload your CIBIL Report" : "Action Required: Upload your CIBIL Report",
            $"Please upload your CIBIL credit report through the Candidate Portal to continue onboarding.<br/><p><a href=\"{portalUrl}\">Open Candidate Portal</a></p>{remarks}<p>Reference: {assignment.PublicId}</p>",
            cancellationToken);

        WriteHrAudit(companyId, assignment, request.Resend ? "CibilRequestResent" : "CibilRequestSent", actor,
            $"{(request.Resend ? "Resent" : "Sent")} CIBIL report request email for stage '{stage.StageNameSnapshot}'.");
        await db.SaveChangesAsync(cancellationToken);
        return await BuildWorkspaceDtoAsync(assignment, cancellationToken);
    }

    public async Task<GobHrAssignmentWorkspaceDto> SubmitCibilMdExceptionAsync(
        Guid assignmentId,
        Guid stageId,
        HrSubmitCibilMdExceptionDto request,
        IFormFile? approvalFile,
        CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var assignment = await RequireAssignmentAsync(assignmentId, companyId, cancellationToken);
        var stage = assignment.Stages.FirstOrDefault(s => s.PublicId == stageId)
            ?? throw new KeyNotFoundException("Onboarding stage was not found.");
        var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, stage);
        var check = (cfg.Capabilities?.Verification?.Checks ?? [])
            .FirstOrDefault(c => c.Id.Equals(request.CheckId, StringComparison.OrdinalIgnoreCase))
            ?? throw new KeyNotFoundException("Verification check not found.");

        var reason = (request.ExceptionReason ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(reason))
            throw new InvalidOperationException("Exception Reason is required.");
        if (reason.Length > 2000)
            throw new InvalidOperationException("Exception Reason exceeds the maximum length.");

        var actor = await ResolveActorNameAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var sub = await GetOrCreateSubmissionAsync(assignment, stage, cancellationToken);
        var state = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub.CapabilityStateJson);
        state.Verification ??= new GobVerificationRuntimeState();
        var item = state.Verification.Checks.FirstOrDefault(c => c.CheckId.Equals(check.Id, StringComparison.OrdinalIgnoreCase))
            ?? CibilVerificationProcessor.EnsurePrimaryCheck(state.Verification, cfg.Capabilities?.Verification);

        if (string.Equals(item.ExceptionStatus, "ExceptionSubmitted", StringComparison.OrdinalIgnoreCase)
            || string.Equals(item.ExceptionStatus, "AwaitingApprovalVerification", StringComparison.OrdinalIgnoreCase)
            || string.Equals(item.ExceptionStatus, "ExceptionApproved", StringComparison.OrdinalIgnoreCase))
        {
            if (!request.SaveAsDraft)
                throw new InvalidOperationException("An active MD exception already exists for this CIBIL check. Use View Exception / verification actions instead.");
        }

        if (!request.SaveAsDraft && approvalFile is null && item.ExceptionApprovalDocumentId is null)
            throw new InvalidOperationException("MD Approval Email / Document is required before submitting the exception.");

        var approvalDocCode = ResolveMdApprovalDocumentCode(stage.StageCode, cfg);
        Guid? approvalDocId = item.ExceptionApprovalDocumentId;
        if (approvalFile is not null)
        {
            var uploaded = await UploadHrDocumentAsync(assignmentId, stageId, approvalDocCode, "Single", approvalFile, "MD exception approval evidence", cancellationToken);
            // Re-load after nested upload mutated workspace
            assignment = await RequireAssignmentAsync(assignmentId, companyId, cancellationToken);
            stage = assignment.Stages.First(s => s.PublicId == stageId);
            sub = await GetOrCreateSubmissionAsync(assignment, stage, cancellationToken);
            state = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub.CapabilityStateJson);
            state.Verification ??= new GobVerificationRuntimeState();
            item = state.Verification.Checks.FirstOrDefault(c => c.CheckId.Equals(check.Id, StringComparison.OrdinalIgnoreCase))
                ?? CibilVerificationProcessor.EnsurePrimaryCheck(state.Verification, cfg.Capabilities?.Verification);

            var latestApproval = await db.GobCandidateDocumentSubmissions
                .IgnoreQueryFilters()
                .Where(d => d.AssignmentStageId == stage.Id && !d.IsDeleted && d.DocumentCode.Contains("APPROVAL", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(d => d.CreatedDate)
                .Select(d => d.PublicId)
                .FirstOrDefaultAsync(cancellationToken);
            approvalDocId = latestApproval == Guid.Empty ? approvalDocId : latestApproval;
            _ = uploaded;
        }

        // Apply exception across mandatory checks so Compliance/BGV multi-check gates update.
        var targetChecks = (cfg.Capabilities?.Verification?.Checks ?? [])
            .Where(c => c.Mandatory || c.Id.Equals(check.Id, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (targetChecks.Count == 0)
            targetChecks.Add(check);

        foreach (var target in targetChecks)
        {
            var targetItem = state.Verification.Checks.FirstOrDefault(c =>
                    c.CheckId.Equals(target.Id, StringComparison.OrdinalIgnoreCase))
                ?? new GobVerificationCheckResultState { CheckId = target.Id, CheckCode = target.Code };
            if (!state.Verification.Checks.Any(c => c.CheckId.Equals(target.Id, StringComparison.OrdinalIgnoreCase)))
                state.Verification.Checks.Add(targetItem);

            targetItem.ExceptionReason = reason;
            targetItem.ExceptionApprovalReference = string.IsNullOrWhiteSpace(request.ApprovalReference)
                ? targetItem.ExceptionApprovalReference
                : request.ApprovalReference.Trim();
            targetItem.ExceptionRemarks = string.IsNullOrWhiteSpace(request.RecruiterRemarks)
                ? targetItem.ExceptionRemarks
                : request.RecruiterRemarks.Trim();
            targetItem.ExceptionApprovalDocumentId = approvalDocId;
            targetItem.EvidenceNotes = reason;
            targetItem.EligibilityStatus = "ReviewRequired";

            if (request.SaveAsDraft)
            {
                targetItem.ExceptionStatus = "ExceptionDraft";
                targetItem.Status = "Review";
            }
            else
            {
                targetItem.ExceptionStatus = "AwaitingApprovalVerification";
                targetItem.Status = "Exception";
                targetItem.ExceptionSubmittedBy = actor;
                targetItem.ExceptionSubmittedAtUtc = now;
            }

            if (target.Id.Equals(check.Id, StringComparison.OrdinalIgnoreCase))
                item = targetItem;
        }

        CibilVerificationProcessor.SyncSummary(state.Verification, item);
        sub.CapabilityStateJson = JsonSerializer.Serialize(state, JsonOpts);
        sub.ModifiedDate = now;
        stage.ModifiedDate = now;
        if (stage.StageStatus == "Pending")
        {
            stage.StageStatus = "InProgress";
            stage.StartedAtUtc ??= now;
        }

        var stageLabel = string.IsNullOrWhiteSpace(stage.StageNameSnapshot) ? stage.StageCode : stage.StageNameSnapshot;
        WriteHrAudit(companyId, assignment, request.SaveAsDraft ? "MdExceptionDraftSaved" : "MdExceptionSubmitted", actor,
            request.SaveAsDraft
                ? $"Saved MD exception draft for '{stageLabel}' / '{check.Name}'."
                : $"Submitted MD exception for '{stageLabel}' / '{check.Name}' — awaiting approval verification.");
        await db.SaveChangesAsync(cancellationToken);
        return await BuildWorkspaceDtoAsync(assignment, cancellationToken);
    }

    private static string ResolveMdApprovalDocumentCode(string stageCode, GobStructuredStageConfigDto cfg)
    {
        var fromConfig = (cfg.Documents ?? [])
            .FirstOrDefault(d => d.Enabled && d.Code.Contains("APPROVAL", StringComparison.OrdinalIgnoreCase))
            ?.Code;
        if (!string.IsNullOrWhiteSpace(fromConfig))
            return fromConfig!;

        var code = stageCode.ToUpperInvariant();
        if (code.Contains("COMPLIANCE", StringComparison.Ordinal)) return "COMPLIANCE_MD_APPROVAL";
        if (code.Contains("BACKGROUND", StringComparison.Ordinal) || code.Contains("BGV", StringComparison.Ordinal))
            return "BGV_MD_APPROVAL";
        if (code.Contains("CIBIL", StringComparison.Ordinal) || code.Contains("CREDIT", StringComparison.Ordinal))
            return "CIBIL_MD_APPROVAL";
        return "HR_EVIDENCE";
    }

    public async Task<GobHrAssignmentWorkspaceDto> VerifyCibilMdExceptionAsync(
        Guid assignmentId,
        Guid stageId,
        HrVerifyCibilMdExceptionDto request,
        CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var assignment = await RequireAssignmentAsync(assignmentId, companyId, cancellationToken);
        var stage = assignment.Stages.FirstOrDefault(s => s.PublicId == stageId)
            ?? throw new KeyNotFoundException("Onboarding stage was not found.");
        var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, stage);
        var check = (cfg.Capabilities?.Verification?.Checks ?? [])
            .FirstOrDefault(c => c.Id.Equals(request.CheckId, StringComparison.OrdinalIgnoreCase))
            ?? throw new KeyNotFoundException("Verification check not found.");

        var actor = await ResolveActorNameAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var sub = await GetOrCreateSubmissionAsync(assignment, stage, cancellationToken);
        var state = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub.CapabilityStateJson);
        state.Verification ??= new GobVerificationRuntimeState();
        var item = state.Verification.Checks.FirstOrDefault(c => c.CheckId.Equals(check.Id, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("No CIBIL exception request was found to verify.");

        if (!string.Equals(item.ExceptionStatus, "AwaitingApprovalVerification", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(item.ExceptionStatus, "ExceptionSubmitted", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(item.ExceptionStatus, "ActionRequired", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Exception status '{item.ExceptionStatus ?? "None"}' is not awaiting verification.");
        }

        // Prevent self-approval when submitter identity is known.
        if (!string.IsNullOrWhiteSpace(item.ExceptionSubmittedBy)
            && item.ExceptionSubmittedBy.Equals(actor, StringComparison.OrdinalIgnoreCase)
            && request.Decision.Equals("Approve", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The same user cannot approve their own MD exception request.");
        }

        var decision = (request.Decision ?? string.Empty).Trim();
        item.ExceptionReviewedBy = actor;
        item.ExceptionReviewedAtUtc = now;
        item.ExceptionRemarks = string.IsNullOrWhiteSpace(request.ReviewerRemarks) ? item.ExceptionRemarks : request.ReviewerRemarks.Trim();

        if (decision.Equals("Approve", StringComparison.OrdinalIgnoreCase))
        {
            item.ExceptionStatus = "ExceptionApproved";
            item.Status = "Exception";
            item.EligibilityStatus = "Clear";
            stage.IsExceptionApproved = true;
            stage.ExceptionReason = item.ExceptionReason;
            stage.StageStatus = "Completed";
            stage.CompletedAtUtc = now;
            stage.ReviewerName = actor;
            sub.ReviewStatus = "ExceptionApproved";
            sub.IsExceptionApproved = true;
            sub.ExceptionReason = item.ExceptionReason;
            sub.ExceptionApprovedByName = actor;
            sub.ExceptionApprovedAtUtc = now;
        }
        else if (decision.Equals("Reject", StringComparison.OrdinalIgnoreCase))
        {
            item.ExceptionStatus = "ExceptionRejected";
            item.Status = "Review";
            item.EligibilityStatus = "ReviewRequired";
        }
        else
        {
            item.ExceptionStatus = "ActionRequired";
            item.Status = "Review";
        }

        CibilVerificationProcessor.SyncSummary(state.Verification, item);
        sub.CapabilityStateJson = JsonSerializer.Serialize(state, JsonOpts);
        sub.ModifiedDate = now;
        stage.ModifiedDate = now;

        WriteHrAudit(companyId, assignment, $"CibilException{decision}", actor,
            $"MD exception verification decision '{decision}' for '{check.Name}'.");
        await db.SaveChangesAsync(cancellationToken);
        return await BuildWorkspaceDtoAsync(assignment, cancellationToken);
    }

    public async Task<GobHrAssignmentWorkspaceDto> ApplyQuizOverrideAsync(
        Guid assignmentId,
        Guid stageId,
        HrQuizOverrideGobRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var assignment = await RequireAssignmentAsync(assignmentId, companyId, cancellationToken);
        var stage = assignment.Stages.FirstOrDefault(s => s.PublicId == stageId)
            ?? throw new KeyNotFoundException("Onboarding stage was not found.");

        var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, stage);
        var quizCap = cfg.Capabilities?.Quiz;
        if (quizCap is not { Enabled: true })
            throw new InvalidOperationException("Quiz capability is not enabled on this stage.");
        if (!quizCap.AllowHrOverride)
            throw new InvalidOperationException("HR Quiz Override is disabled in this stage configuration.");

        var action = (request.Action ?? string.Empty).Trim();
        var actor = await ResolveActorNameAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var sub = await GetOrCreateSubmissionAsync(assignment, stage, cancellationToken);
        var state = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub.CapabilityStateJson);
        state.QuizOverride ??= new GobQuizOverrideRuntimeState();

        if (action.Equals("RetryGranted", StringComparison.OrdinalIgnoreCase))
        {
            var extra = Math.Clamp(request.ExtraAttempts <= 0 ? 2 : request.ExtraAttempts, 1, 5);
            state.QuizOverride.ExtraAttemptsGranted += extra;
            state.QuizOverride.OverrideByName = actor;
            state.QuizOverride.OverrideReason = request.Remarks?.Trim();
            state.QuizOverride.OverrideAtUtc = now;

            WriteHrAudit(companyId, assignment, "QuizRetryGranted", actor,
                $"Granted +{extra} additional quiz attempt(s) in '{stage.StageNameSnapshot}'. {request.Remarks?.Trim()}".Trim());
        }
        else if (action.Equals("Approved", StringComparison.OrdinalIgnoreCase))
        {
            state.QuizOverride.HrApprovedOverride = true;
            state.QuizOverride.OverrideByName = actor;
            state.QuizOverride.OverrideReason = request.Remarks?.Trim();
            state.QuizOverride.OverrideAtUtc = now;

            var existingCount = await db.GobCandidateQuizAttempts
                .IgnoreQueryFilters()
                .CountAsync(a => a.AssignmentStageId == stage.Id, cancellationToken);

            db.GobCandidateQuizAttempts.Add(new GobCandidateQuizAttempt
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                AssignmentId = assignment.Id,
                AssignmentStageId = stage.Id,
                AttemptNumber = existingCount + 1,
                AnswersJson = "{}",
                CorrectCount = quizCap.Questions?.Count ?? 0,
                TotalQuestions = quizCap.Questions?.Count ?? 0,
                ScorePercent = 100,
                PassingScorePercent = quizCap.PassingScorePercent,
                Passed = true,
                IsHrOverride = true,
                AttemptedAtUtc = now,
            });

            WriteHrAudit(companyId, assignment, "QuizHrApproved", actor,
                $"HR approved quiz override in '{stage.StageNameSnapshot}'. {request.Remarks?.Trim()}".Trim());
        }
        else
        {
            throw new InvalidOperationException("Unsupported quiz override action. Use 'RetryGranted' or 'Approved'.");
        }

        sub.CapabilityStateJson = JsonSerializer.Serialize(state, JsonOpts);
        sub.ModifiedDate = now;
        stage.ModifiedDate = now;

        await db.SaveChangesAsync(cancellationToken);
        return await BuildWorkspaceDtoAsync(assignment, cancellationToken);
    }

    public async Task<(byte[] Bytes, string ContentType, string FileName)> GenerateHrReviewPackAsync(
        Guid assignmentId,
        CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var assignment = await RequireAssignmentAsync(assignmentId, companyId, cancellationToken);
        var ws = await BuildWorkspaceDtoAsync(assignment, cancellationToken);

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\"/>");
        sb.AppendLine($"<title>HR Review Pack – {System.Net.WebUtility.HtmlEncode(ws.CandidateName)}</title>");
        sb.AppendLine("<style>body{font-family:'Segoe UI',Arial,sans-serif;color:#111;margin:24px;line-height:1.45;}h1{font-size:20px;margin:0 0 4px;}h2{font-size:15px;margin:20px 0 8px;padding-bottom:4px;border-bottom:2px solid #b89227;color:#1f2937;}table{width:100%;border-collapse:collapse;margin-bottom:12px;font-size:12px;}th,td{border:1px solid #d1d5db;padding:6px 8px;text-align:left;vertical-align:top;}th{background:#f3f4f6;font-weight:600;}.meta{display:grid;grid-template-columns:repeat(3,1fr);gap:8px;background:#f9fafb;border:1px solid #e5e7eb;padding:12px;border-radius:6px;font-size:12px;margin-bottom:16px;}.badge{display:inline-block;padding:2px 6px;border-radius:4px;font-size:11px;font-weight:600;background:#eef2ff;color:#3730a3;}@media print{.no-print{display:none;}body{margin:10mm;}}</style></head><body>");
        sb.AppendLine($"<div style=\"display:flex;justify-content:space-between;align-items:center;margin-bottom:12px;\"><div><h1>HR Onboarding Review Pack</h1><div style=\"font-size:12px;color:#4b5563;\">{System.Net.WebUtility.HtmlEncode(ws.PackName)} (v{ws.PackVersionNumber}.0 · {System.Net.WebUtility.HtmlEncode(ws.CountryName)})</div></div><button class=\"no-print\" onclick=\"window.print()\" style=\"padding:8px 14px;background:#b89227;color:#111;border:none;border-radius:6px;font-weight:600;cursor:pointer;\">Print / Save as PDF</button></div>");
        sb.AppendLine("<div class=\"meta\">");
        sb.AppendLine($"<div><strong>Candidate:</strong> {System.Net.WebUtility.HtmlEncode(ws.CandidateName)} ({System.Net.WebUtility.HtmlEncode(ws.CandidateCode)})</div>");
        sb.AppendLine($"<div><strong>Email:</strong> {System.Net.WebUtility.HtmlEncode(ws.CandidateEmail)}</div>");
        sb.AppendLine($"<div><strong>Status:</strong> {System.Net.WebUtility.HtmlEncode(ws.AssignmentStatus)} ({ws.ProgressPercent}%)</div>");
        sb.AppendLine($"<div><strong>Position:</strong> {System.Net.WebUtility.HtmlEncode(ws.Position ?? "—")}</div>");
        sb.AppendLine($"<div><strong>Department:</strong> {System.Net.WebUtility.HtmlEncode(ws.Department ?? "—")}</div>");
        sb.AppendLine($"<div><strong>Generated:</strong> {DateTime.UtcNow:dd MMM yyyy HH:mm} UTC</div>");
        sb.AppendLine("</div>");

        foreach (var st in ws.Stages.Where(s => s.IsApplicable).OrderBy(s => s.StageOrder))
        {
            sb.AppendLine($"<h2>{st.StageOrder}. {System.Net.WebUtility.HtmlEncode(st.StageName)} <span class=\"badge\">{System.Net.WebUtility.HtmlEncode(st.StageStatus)}</span></h2>");

            var fieldLabelByCode = (st.Config.FormFields ?? [])
                .GroupBy(f => f.Code, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().Label, StringComparer.OrdinalIgnoreCase);

            // Embed candidate profile photo inline if uploaded on this stage
            if (st.CapabilityState.Photo?.Uploaded == true && st.CapabilityState.Photo.FileStorageId.HasValue)
            {
                var photoStorage = await db.FileStorages
                    .IgnoreQueryFilters().AsNoTracking()
                    .FirstOrDefaultAsync(f => f.Id == st.CapabilityState.Photo.FileStorageId.Value && f.CompanyId == companyId, cancellationToken);
                if (photoStorage is not null)
                {
                    var photoPath = Path.Combine(env.ContentRootPath, photoStorage.LocalRelativePath ?? photoStorage.ObjectKey);
                    if (System.IO.File.Exists(photoPath))
                    {
                        var photoB64 = Convert.ToBase64String(await System.IO.File.ReadAllBytesAsync(photoPath, cancellationToken));
                        var mime = photoStorage.ContentType ?? "image/jpeg";
                        sb.AppendLine($"<div style=\"margin:8px 0 12px;\"><img src=\"data:{mime};base64,{photoB64}\" alt=\"Candidate Photo\" style=\"width:96px;height:96px;object-fit:cover;border-radius:8px;border:2px solid #b89227;\"/></div>");
                    }
                }
            }

            if (st.FormData.ValueKind == JsonValueKind.Object && st.FormData.EnumerateObject().Any())
            {
                var scalarProps = new List<(string Label, string Value)>();
                var arrayProps = new List<(string SectionTitle, JsonElement ArrayVal)>();

                foreach (var prop in st.FormData.EnumerateObject())
                {
                    if (prop.Value.ValueKind == JsonValueKind.Array)
                    {
                        var secTitle = (st.Config.FormSectionConfigs ?? [])
                            .FirstOrDefault(s => s.Key.Equals(prop.Name, StringComparison.OrdinalIgnoreCase))?.Title
                            ?? prop.Name.Replace('_', ' ');
                        arrayProps.Add((secTitle, prop.Value));
                    }
                    else
                    {
                        var label = fieldLabelByCode.TryGetValue(prop.Name, out var lbl) ? lbl : prop.Name.Replace('_', ' ');
                        var val = prop.Value.ValueKind == JsonValueKind.String ? prop.Value.GetString() : prop.Value.ToString();
                        if (!string.IsNullOrWhiteSpace(val))
                            scalarProps.Add((label, val));
                    }
                }

                if (scalarProps.Count > 0)
                {
                    sb.AppendLine("<table><thead><tr><th style=\"width:34%\">Field</th><th>Submitted Value</th></tr></thead><tbody>");
                    foreach (var (lbl, val) in scalarProps)
                    {
                        sb.AppendLine($"<tr><td>{System.Net.WebUtility.HtmlEncode(lbl)}</td><td>{System.Net.WebUtility.HtmlEncode(val)}</td></tr>");
                    }
                    sb.AppendLine("</tbody></table>");
                }

                foreach (var (secTitle, arr) in arrayProps)
                {
                    var rows = arr.EnumerateArray().Where(el => el.ValueKind == JsonValueKind.Object).ToList();
                    if (rows.Count == 0) continue;
                    var cols = rows.SelectMany(r => r.EnumerateObject().Select(p => p.Name)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                    sb.AppendLine($"<h3 style=\"font-size:13px;margin:10px 0 4px;color:#374151;\">{System.Net.WebUtility.HtmlEncode(secTitle)} ({rows.Count})</h3>");
                    sb.AppendLine("<table><thead><tr>");
                    foreach (var col in cols)
                    {
                        var colLabel = fieldLabelByCode.TryGetValue(col, out var cl) ? cl : col.Replace('_', ' ');
                        sb.AppendLine($"<th>{System.Net.WebUtility.HtmlEncode(colLabel)}</th>");
                    }
                    sb.AppendLine("</tr></thead><tbody>");
                    foreach (var r in rows)
                    {
                        sb.AppendLine("<tr>");
                        foreach (var col in cols)
                        {
                            var cellVal = r.TryGetProperty(col, out var cv)
                                ? (cv.ValueKind == JsonValueKind.String ? cv.GetString() : cv.ToString())
                                : "—";
                            sb.AppendLine($"<td>{System.Net.WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(cellVal) ? "—" : cellVal)}</td>");
                        }
                        sb.AppendLine("</tr>");
                    }
                    sb.AppendLine("</tbody></table>");
                }
            }

            if (st.Documents.Count > 0)
            {
                sb.AppendLine("<table><thead><tr><th>Document</th><th>File</th><th>Number</th><th>Expiry</th><th>Review Status</th></tr></thead><tbody>");
                foreach (var d in st.Documents)
                {
                    sb.AppendLine($"<tr><td>{System.Net.WebUtility.HtmlEncode(d.DocumentName)} ({System.Net.WebUtility.HtmlEncode(d.Side)})</td><td>{System.Net.WebUtility.HtmlEncode(d.FileName)}</td><td>{System.Net.WebUtility.HtmlEncode(d.DocumentNumber ?? "—")}</td><td>{(d.ExpiryDate.HasValue ? d.ExpiryDate.Value.ToString("yyyy-MM-dd") : "—")}</td><td>{System.Net.WebUtility.HtmlEncode(d.ReviewStatus)}</td></tr>");
                }
                sb.AppendLine("</tbody></table>");
            }

            if (st.CapabilityState.Verification?.Checks is { Count: > 0 } verChecks)
            {
                sb.AppendLine("<table><thead><tr><th>Verification Check</th><th>Outcome</th><th>Score</th><th>Notes / MD Approval</th></tr></thead><tbody>");
                foreach (var vc in verChecks)
                {
                    sb.AppendLine($"<tr><td>{System.Net.WebUtility.HtmlEncode(vc.CheckCode)}</td><td>{System.Net.WebUtility.HtmlEncode(vc.Status)}</td><td>{System.Net.WebUtility.HtmlEncode(vc.ScoreOrValue ?? "—")}</td><td>{System.Net.WebUtility.HtmlEncode(vc.EvidenceNotes ?? "—")}</td></tr>");
                }
                sb.AppendLine("</tbody></table>");
            }

            if (st.CapabilityState.Verification?.Screenings is { Count: > 0 } screenings)
            {
                sb.AppendLine("<table><thead><tr><th>Screening</th><th>Mode</th><th>Risk</th><th>Matches</th><th>Summary</th><th>Executed</th></tr></thead><tbody>");
                foreach (var sc in screenings)
                {
                    sb.AppendLine($"<tr><td>{System.Net.WebUtility.HtmlEncode(sc.Kind)}</td><td>{System.Net.WebUtility.HtmlEncode(sc.ProviderMode)}</td><td>{System.Net.WebUtility.HtmlEncode(sc.RiskLevel)}</td><td>{sc.MatchedRecordsCount}</td><td>{System.Net.WebUtility.HtmlEncode(sc.Summary)}</td><td>{sc.ExecutedAtUtc:dd MMM yyyy HH:mm} UTC</td></tr>");
                }
                sb.AppendLine("</tbody></table>");
            }

            if (st.QuizAttempts.Count > 0)
            {
                sb.AppendLine("<table><thead><tr><th>Attempt</th><th>Score</th><th>Pass Mark</th><th>Result</th><th>HR Override</th></tr></thead><tbody>");
                foreach (var qa in st.QuizAttempts)
                {
                    sb.AppendLine($"<tr><td>#{qa.AttemptNumber}</td><td>{qa.ScorePercent}% ({qa.CorrectCount}/{qa.TotalQuestions})</td><td>{qa.PassingScorePercent}%</td><td>{(qa.Passed ? "Passed" : "Failed")}</td><td>{(qa.IsHrOverride ? "Yes" : "No")}</td></tr>");
                }
                sb.AppendLine("</tbody></table>");
            }

            if (st.CapabilityState.ESign?.Signed == true)
            {
                sb.AppendLine($"<p style=\"font-size:12px;\"><strong>eSign:</strong> Signed by {System.Net.WebUtility.HtmlEncode(st.CapabilityState.ESign.SignerName ?? ws.CandidateName)} on {st.CapabilityState.ESign.SignedAtUtc:dd MMM yyyy HH:mm} UTC</p>");
                if (!string.IsNullOrWhiteSpace(st.CapabilityState.ESign.SignatureData)
                    && st.CapabilityState.ESign.SignatureData.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase))
                {
                    sb.AppendLine($"<div style=\"margin:6px 0 12px;\"><img src=\"{st.CapabilityState.ESign.SignatureData}\" alt=\"Candidate Signature\" style=\"max-height:72px;border:1px solid #d1d5db;border-radius:4px;padding:4px;background:#fff;\"/></div>");
                }
            }
        }

        sb.AppendLine("</body></html>");
        var bytes = System.Text.Encoding.UTF8.GetBytes(sb.ToString());
        var safeFile = $"HR-Review-Pack-{ws.CandidateCode}.html";
        return (bytes, "text/html; charset=utf-8", safeFile);
    }

    public async Task<GobFinalChecklistDto> GetFinalChecklistAsync(
        Guid assignmentId,
        CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var assignment = await RequireAssignmentAsync(assignmentId, companyId, cancellationToken);
        var checklist = GlobalOnboardingRuntimeHelpers.BuildFinalChecklist(assignment);
        return await EnrichFinalChecklistAsync(assignment, checklist, cancellationToken);
    }

    private async Task<GobFinalChecklistDto> EnrichFinalChecklistAsync(
        GobCandidateAssignment assignment,
        GobFinalChecklistDto checklist,
        CancellationToken cancellationToken)
    {
        if (!assignment.ConvertedEmployeeId.HasValue)
            return checklist;

        var publicId = await db.Employees
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(e => e.Id == assignment.ConvertedEmployeeId.Value)
            .Select(e => (Guid?)e.PublicId)
            .FirstOrDefaultAsync(cancellationToken);

        return checklist with { ConvertedEmployeePublicId = publicId };
    }

    public async Task<GobHrAssignmentWorkspaceDto> FinalApproveAsync(
        Guid assignmentId,
        HrFinalApproveGobRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var assignment = await RequireAssignmentAsync(assignmentId, companyId, cancellationToken);

        var checklist = GlobalOnboardingRuntimeHelpers.BuildFinalChecklist(assignment);
        if (!checklist.AllMandatoryGatesSatisfied)
            throw new InvalidOperationException($"Cannot complete final approval while mandatory gates remain open: {string.Join(" ", checklist.Blockers)}");

        // Enforce V1 India 3-check pre-hire gate (CIBIL, Compliance, BGV) on Final Approval as well
        var preHireGate = await LoadAndEvaluatePreHireGateAsync(assignment, cancellationToken);
        if (!preHireGate.AllClearForApproval)
            throw new InvalidOperationException($"Cannot approve onboarding until pre-hire verifications are cleared: {string.Join(" ", preHireGate.Blockers)}");

        var actor = await ResolveActorNameAsync(cancellationToken);
        var now = DateTime.UtcNow;

        assignment.FinalApprovedAtUtc = now;
        assignment.FinalApprovedByUserId = currentUser.UserId;
        assignment.FinalApprovedByName = actor;
        assignment.FinalReviewNotes = request.ReviewNotes?.Trim();
        assignment.AssignmentStatus = "Completed";
        assignment.CompletedAtUtc = now;
        assignment.ModifiedDate = now;

        // Also mark the Final Checklist stage itself Completed if present
        var fcStage = assignment.Stages.FirstOrDefault(s => s.StageCode.Equals("FINAL_CHECKLIST", StringComparison.OrdinalIgnoreCase));
        if (fcStage is not null)
        {
            fcStage.StageStatus = "Completed";
            fcStage.CompletedAtUtc = now;
            fcStage.ReviewedAtUtc = now;
            fcStage.ReviewerName = actor;
            fcStage.ModifiedDate = now;
        }

        WriteHrAudit(companyId, assignment, "FinalOnboardingApproved", actor,
            $"Final onboarding checklist approved by {actor}. Candidate is now eligible for Employee Conversion.");

        await db.SaveChangesAsync(cancellationToken);

        await TrySendCandidateStatusEmailAsync(
            assignment,
            "Onboarding Approved",
            $"Congratulations! Your onboarding submission for <strong>{System.Net.WebUtility.HtmlEncode(assignment.PackNameSnapshot)}</strong> has been approved by HR. Our team will share your Day-1 employee login credentials shortly.",
            cancellationToken);

        return await BuildWorkspaceDtoAsync(assignment, cancellationToken);
    }

    public async Task<HrConvertGobCandidateResultDto> ConvertToEmployeeAsync(
        Guid assignmentId,
        HrConvertGobCandidateRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var assignment = await RequireAssignmentAsync(assignmentId, companyId, cancellationToken);

        if (assignment.ConvertedEmployeeId.HasValue)
        {
            var existingEmp = await db.Employees
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.Id == assignment.ConvertedEmployeeId.Value, cancellationToken);
            if (existingEmp is not null)
            {
                return new HrConvertGobCandidateResultDto(
                    assignment.PublicId,
                    existingEmp.PublicId,
                    existingEmp.EmployeeCode,
                    AlreadyConverted: true,
                    Message: $"Candidate was already converted to Employee '{existingEmp.EmployeeCode}'.");
            }
        }

        var checklist = GlobalOnboardingRuntimeHelpers.BuildFinalChecklist(assignment);
        if (!checklist.IsFinalApproved || !checklist.AllMandatoryGatesSatisfied)
            throw new InvalidOperationException("Final Checklist approval is required before converting the candidate to an Employee.");

        // Country-aware V1 Verification Gate check before Employee Conversion
        var verificationStageIds = assignment.Stages.Where(s => s.IsApplicable).Select(s => s.Id).ToList();
        var verSubs = await db.GobCandidateStageSubmissions
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => verificationStageIds.Contains(s.AssignmentStageId))
            .ToDictionaryAsync(s => s.AssignmentStageId, cancellationToken);

        var verBlockers = new List<string>();
        foreach (var st in assignment.Stages.Where(s => s.IsApplicable && !s.IsExceptionApproved))
        {
            var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, st);
            var verCap = cfg.Capabilities?.Verification;
            if (verCap is not { Enabled: true, EnforceCountryConvertGate: true })
                continue;

            var capState = verSubs.TryGetValue(st.Id, out var subRec)
                ? GlobalOnboardingRuntimeHelpers.ParseCapabilityState(subRec.CapabilityStateJson)
                : new GobStageCapabilityRuntimeState();

            foreach (var chk in (verCap.Checks ?? []).Where(c => c.Mandatory && c.BlockEmployeeConversion))
            {
                var res = capState.Verification?.Checks.FirstOrDefault(x => x.CheckId.Equals(chk.Id, StringComparison.OrdinalIgnoreCase));
                bool ok = res is not null && (
                    res.Status.Equals("Cleared", StringComparison.OrdinalIgnoreCase)
                    || (res.Status.Equals("Exception", StringComparison.OrdinalIgnoreCase)
                        && (!chk.RequireMdApprovalOnException || !string.IsNullOrWhiteSpace(res.EvidenceNotes))));
                if (!ok)
                    verBlockers.Add(chk.Name);
            }
        }
        if (verBlockers.Count > 0)
        {
            var countryHint = assignment.CountryCode.Equals("AE", StringComparison.OrdinalIgnoreCase)
                ? "Employee ID can only be created after BGV is Cleared or Exception (with MD approval evidence). Employee ID is not work authorisation in UAE."
                : "Employee ID can only be created after CIBIL, Compliance, and BGV are Cleared or Exception (with MD approval evidence).";
            throw new InvalidOperationException($"{countryHint} Pending: {string.Join(", ", verBlockers)}.");
        }

        if (request.OrganizationId == Guid.Empty || request.DepartmentId == Guid.Empty || request.DesignationId == Guid.Empty || request.ShiftId == Guid.Empty)
            throw new InvalidOperationException("Organization, Department, Designation, and Shift are required for Employee Conversion.");

        var candidate = await db.Candidates
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.Id == assignment.CandidateId && c.CompanyId == companyId && !c.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("ATS Candidate record not found.");

        // Resolve branch/location (explicit BranchId if chosen, else first active branch)
        var locationGuid = request.BranchId.HasValue && request.BranchId.Value != Guid.Empty
            ? request.BranchId.Value
            : await db.Branches
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(b => !b.IsDeleted && b.CompanyId == companyId)
                .OrderBy(b => b.Id)
                .Select(b => b.PublicId)
                .FirstOrDefaultAsync(cancellationToken);

        // Gather all submitted FormData + Documents + Photo across all stages so ZERO data is lost
        var mergedForm = await LoadMergedFormDataAsync(assignment, cancellationToken);
        var officialEmail = string.IsNullOrWhiteSpace(request.WorkEmail) ? candidate.Email : request.WorkEmail.Trim();
        var personalEmail = ExtractFormText(mergedForm, "PERSONAL_EMAIL") ?? candidate.Email;
        var mobilePhone = ExtractFormText(mergedForm, "PHONE", "PHONE_NUMBER") ?? candidate.Phone;
        var firstName = ExtractFormText(mergedForm, "FIRST_NAME") ?? candidate.FirstName;
        var lastName = ExtractFormText(mergedForm, "LAST_NAME") ?? candidate.LastName;
        const string tempPassword = "atm@123";

        // Same-email retest: link/update existing employee instead of failing duplicate OfficialEmail.
        // Matches legacy CandidateOnboarding convert behavior (reuse by work/personal email).
        var emailKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(officialEmail)) emailKeys.Add(officialEmail.Trim());
        if (!string.IsNullOrWhiteSpace(personalEmail)) emailKeys.Add(personalEmail.Trim());
        if (!string.IsNullOrWhiteSpace(candidate.Email)) emailKeys.Add(candidate.Email.Trim());

        Employee? employee = null;
        if (emailKeys.Count > 0)
        {
            var emailListLower = emailKeys.Select(e => e.ToLowerInvariant()).ToList();
            employee = await db.Employees
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(e =>
                    !e.IsDeleted
                    && e.CompanyId == companyId
                    && (
                        (e.WorkEmail != null && emailListLower.Contains(e.WorkEmail.ToLower()))
                        || (e.PersonalEmail != null && emailListLower.Contains(e.PersonalEmail.ToLower()))
                    ),
                    cancellationToken);
        }

        var saveDto = new SaveEmployeeDto(
            FirstName: firstName,
            LastName: lastName,
            OfficialEmail: officialEmail,
            PersonalEmail: personalEmail,
            Phone: mobilePhone,
            OrganizationId: request.OrganizationId,
            DepartmentId: request.DepartmentId,
            DesignationId: request.DesignationId,
            LocationId: locationGuid,
            ReportingManagerId: request.ReportingManagerId,
            SecondaryManagerId: null,
            ShiftId: request.ShiftId,
            JoinDate: request.JoinDate,
            EmploymentType: assignment.EmployeeType ?? "Full-time",
            EmploymentStatus: "Probation",
            IsActive: true,
            Password: request.CreateLogin ? tempPassword : null,
            ConfirmationDate: null,
            ProbationEndDate: request.JoinDate.AddMonths(6),
            RoleId: null);

        bool reusedExistingEmployee;
        if (employee is not null)
        {
            reusedExistingEmployee = true;
            // Keep the existing official email so UpdateAsync does not collide with itself
            // when HR left Work Email blank but candidate email differs from WorkEmail.
            var reuseOfficial = !string.IsNullOrWhiteSpace(employee.WorkEmail)
                ? employee.WorkEmail
                : officialEmail;
            await employeeDirectory.UpdateAsync(
                employee.PublicId,
                saveDto with { OfficialEmail = reuseOfficial },
                cancellationToken);
            employee = await db.Employees
                .IgnoreQueryFilters()
                .FirstAsync(e => e.PublicId == employee.PublicId, cancellationToken);
        }
        else
        {
            reusedExistingEmployee = false;
            var created = await employeeDirectory.CreateAsync(saveDto, cancellationToken);
            employee = await db.Employees
                .IgnoreQueryFilters()
                .FirstAsync(e => e.PublicId == created.Id, cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(request.EmployeeCode))
            employee.EmployeeCode = request.EmployeeCode.Trim();

        // Sync full submitted Global Onboarding profile, addresses, bank, identities, family, education, experience, docs & photo
        await SyncOnboardingDataToEmployeeAsync(assignment, employee, mergedForm, cancellationToken);

        bool loginCreated = false;
        if (request.CreateLogin)
        {
            loginCreated = await EnsureConvertedEmployeeLoginAsync(employee, tempPassword, cancellationToken);
        }

        var now = DateTime.UtcNow;
        var actor = await ResolveActorNameAsync(cancellationToken);

        assignment.ConvertedEmployeeId = employee.Id;
        assignment.ConvertedEmployeeCode = employee.EmployeeCode;
        assignment.ConvertedAtUtc = now;
        assignment.ModifiedDate = now;

        // Mark ATS Candidate & JobApplication Hired + increment JobRequisition.Filled
        await MarkAtsHiredForCandidateAsync(candidate, now, cancellationToken);

        // Auto-complete matching InductionChecklist items for pre-hire verifications if an active checklist exists
        await AutoCompleteInductionPreHireItemsAsync(employee.Id, companyId, now, cancellationToken);

        // Mark EMPLOYEE_ID stage Completed if present
        var empIdStage = assignment.Stages.FirstOrDefault(s => s.StageCode.Equals("EMPLOYEE_ID", StringComparison.OrdinalIgnoreCase));
        if (empIdStage is not null)
        {
            empIdStage.StageStatus = "Completed";
            empIdStage.CompletedAtUtc = now;
            empIdStage.ReviewerName = actor;
            empIdStage.ModifiedDate = now;
        }

        WriteHrAudit(companyId, assignment, "ConvertedToEmployee", actor,
            reusedExistingEmployee
                ? $"Linked candidate '{firstName} {lastName}' to existing HRMS Employee '{employee.EmployeeCode}' (same email; profile/docs synced)."
                : $"Converted candidate '{firstName} {lastName}' to HRMS Employee '{employee.EmployeeCode}' (full profile, documents, addresses, bank & ATS synced).");

        await db.SaveChangesAsync(cancellationToken);

        bool credentialsEmailSent = false;
        if (request.SendCredentialsEmail && request.CreateLogin)
        {
            credentialsEmailSent = await TrySendConvertedCredentialsEmailAsync(employee, officialEmail, tempPassword, cancellationToken);
        }

        return new HrConvertGobCandidateResultDto(
            assignment.PublicId,
            employee.PublicId,
            employee.EmployeeCode,
            AlreadyConverted: reusedExistingEmployee,
            Message: reusedExistingEmployee
                ? $"Linked to existing HRMS Employee '{employee.EmployeeCode}' (same email). Onboarding data synced."
                : $"Candidate successfully converted to HRMS Employee '{employee.EmployeeCode}'.",
            LoginCreated: loginCreated,
            CredentialsEmailSent: credentialsEmailSent);
    }

    public async Task<GobReferenceCatalogDto> GetReferenceCatalogAsync(CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);

        var rawPolicies = await db.CandidateOnboardingPolicies
            .IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.CompanyId == companyId && p.IsActive && !p.IsDeleted)
            .OrderBy(p => p.DisplayOrder).ThenBy(p => p.Title)
            .ToListAsync(cancellationToken);

        var policies = rawPolicies.Select(p => new GobRefOptionDto(p.PublicId, p.Title, $"v{p.PolicyVersion}")).ToList();
        var policyDetails = rawPolicies.Select(p => new GobRefPolicyDetailDto(
            p.PublicId,
            p.Title,
            $"{Math.Max(1, p.PolicyVersion)}.0",
            string.IsNullOrWhiteSpace(p.Category) ? "Governance" : p.Category,
            System.Text.RegularExpressions.Regex.Replace(p.ContentHtml ?? string.Empty, "<.*?>", " ").Trim(),
            p.IsMandatory)).ToList();

        var rawVideos = await db.CandidateOnboardingVideos
            .IgnoreQueryFilters().AsNoTracking()
            .Where(v => v.CompanyId == companyId && v.IsActive && !v.IsDeleted)
            .OrderBy(v => v.DisplayOrder).ThenBy(v => v.Title)
            .ToListAsync(cancellationToken);

        var videos = rawVideos.Select(v => new GobRefOptionDto(v.PublicId, v.Title, v.YoutubeVideoId)).ToList();
        var videoDetails = rawVideos.Select(v => new GobRefVideoDetailDto(
            v.PublicId,
            v.Title,
            v.Description,
            v.YoutubeUrl,
            Math.Clamp(v.RequiredWatchPercent <= 0 ? 80 : v.RequiredWatchPercent, 1, 100),
            v.IsMandatory)).ToList();

        var rawQuizzes = await db.CandidateOnboardingQuizzes
            .IgnoreQueryFilters().AsNoTracking()
            .Where(q => q.CompanyId == companyId && q.IsActive && !q.IsDeleted)
            .OrderBy(q => q.Title)
            .ToListAsync(cancellationToken);

        var quizzes = rawQuizzes.Select(q => new GobRefOptionDto(q.PublicId, q.Title, $"Pass {q.PassingPercent:0}%")).ToList();
        var quizDetails = rawQuizzes.Select(q => new GobRefQuizDetailDto(
            q.PublicId,
            q.Title,
            q.Instructions,
            Math.Clamp((int)Math.Round(q.PassingPercent), 1, 100),
            Math.Clamp(q.MaxAttempts <= 0 ? 3 : q.MaxAttempts, 1, 20),
            ParseLegacyQuizQuestions(q.QuestionsJson))).ToList();

        var orgs = await db.Companies
            .IgnoreQueryFilters().AsNoTracking()
            .Where(c => !c.IsDeleted && c.IsActive)
            .OrderBy(c => c.Name)
            .Select(c => new GobRefOptionDto(c.PublicId, c.Name, c.Code))
            .ToListAsync(cancellationToken);

        var depts = await db.Departments
            .IgnoreQueryFilters().AsNoTracking()
            .Where(d => d.CompanyId == companyId && !d.IsDeleted)
            .OrderBy(d => d.Name)
            .Select(d => new GobRefOptionDto(d.PublicId, d.Name, d.Code))
            .ToListAsync(cancellationToken);

        var desigs = await db.Designations
            .IgnoreQueryFilters().AsNoTracking()
            .Where(d => d.CompanyId == companyId && !d.IsDeleted)
            .OrderBy(d => d.Name)
            .Select(d => new GobRefOptionDto(d.PublicId, d.Name, d.Code))
            .ToListAsync(cancellationToken);

        var shifts = await db.Shifts
            .IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.CompanyId == companyId && !s.IsDeleted)
            .OrderBy(s => s.Name)
            .Select(s => new GobRefOptionDto(s.PublicId, s.Name, s.Code))
            .ToListAsync(cancellationToken);

        var branches = await db.Branches
            .IgnoreQueryFilters().AsNoTracking()
            .Where(b => b.CompanyId == companyId && !b.IsDeleted)
            .OrderBy(b => b.Name)
            .Select(b => new GobRefOptionDto(b.PublicId, b.Name, b.City))
            .ToListAsync(cancellationToken);

        var managers = await db.Employees
            .IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.CompanyId == companyId && !e.IsDeleted && e.IsActive)
            .OrderBy(e => e.FirstName).ThenBy(e => e.LastName)
            .Take(250)
            .Select(e => new GobRefOptionDto(e.PublicId, (e.FirstName + " " + e.LastName).Trim(), e.EmployeeCode))
            .ToListAsync(cancellationToken);

        return new GobReferenceCatalogDto(
            policies, videos, quizzes, orgs, depts, desigs, shifts,
            PolicyDetails: policyDetails,
            VideoDetails: videoDetails,
            QuizDetails: quizDetails,
            Branches: branches,
            ReportingManagers: managers);
    }

    // ═══════════════════════════════════════════════════════════════════════
    // INTERNAL HELPERS
    // ═══════════════════════════════════════════════════════════════════════

    private async Task<GobCandidateAssignment> RequireAssignmentAsync(Guid assignmentId, long companyId, CancellationToken cancellationToken) =>
        await db.GobCandidateAssignments
            .IgnoreQueryFilters()
            .AsSplitQuery()
            .Include(a => a.Stages)
            .FirstOrDefaultAsync(a => a.PublicId == assignmentId && a.CompanyId == companyId && !a.IsDeleted, cancellationToken)
        ?? throw new KeyNotFoundException("Global Onboarding assignment not found.");

    private async Task<GobCandidateStageSubmission> GetOrCreateSubmissionAsync(
        GobCandidateAssignment assignment,
        GobCandidateAssignmentStage stage,
        CancellationToken cancellationToken)
    {
        var existing = await db.GobCandidateStageSubmissions
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.AssignmentStageId == stage.Id, cancellationToken);
        if (existing is not null) return existing;

        var created = new GobCandidateStageSubmission
        {
            PublicId = Guid.NewGuid(),
            CompanyId = assignment.CompanyId,
            AssignmentId = assignment.Id,
            AssignmentStageId = stage.Id,
            FormDataJson = "{}",
            CapabilityStateJson = "{}",
            ReviewStatus = "NotSubmitted",
            CreatedDate = DateTime.UtcNow,
        };
        db.GobCandidateStageSubmissions.Add(created);
        return created;
    }

    private async Task<GobHrAssignmentWorkspaceDto> BuildWorkspaceDtoAsync(
        GobCandidateAssignment assignment,
        CancellationToken cancellationToken)
    {
        var candidate = await db.Candidates
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == assignment.CandidateId && !c.IsDeleted, cancellationToken);

        var stageIds = assignment.Stages.Select(s => s.Id).ToList();
        var submissions = await db.GobCandidateStageSubmissions
            .IgnoreQueryFilters().AsNoTracking()
            .Where(s => stageIds.Contains(s.AssignmentStageId))
            .ToDictionaryAsync(s => s.AssignmentStageId, cancellationToken);

        var docs = await db.GobCandidateDocumentSubmissions
            .IgnoreQueryFilters().AsNoTracking()
            .Where(d => stageIds.Contains(d.AssignmentStageId) && !d.IsDeleted)
            .OrderByDescending(d => d.CreatedDate)
            .ToListAsync(cancellationToken);

        var attempts = await db.GobCandidateQuizAttempts
            .IgnoreQueryFilters().AsNoTracking()
            .Where(a => stageIds.Contains(a.AssignmentStageId))
            .OrderBy(a => a.AttemptNumber)
            .ToListAsync(cancellationToken);

        var docsByStage = docs.GroupBy(d => d.AssignmentStageId).ToDictionary(g => g.Key, g => g.ToList());
        var attemptsByStage = attempts.GroupBy(a => a.AssignmentStageId).ToDictionary(g => g.Key, g => g.ToList());

        var stageDtos = new List<GobHrStageWorkspaceDto>();
        foreach (var st in assignment.Stages.OrderBy(s => s.StageOrder))
        {
            var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, st);
            submissions.TryGetValue(st.Id, out var sub);
            var stDocs = docsByStage.GetValueOrDefault(st.Id) ?? [];
            var stAttempts = attemptsByStage.GetValueOrDefault(st.Id) ?? [];
            var capState = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub?.CapabilityStateJson);
            var gates = GlobalOnboardingRuntimeHelpers.EvaluateCapabilityGates(cfg, capState, stAttempts);

            stageDtos.Add(new GobHrStageWorkspaceDto(
                st.PublicId,
                st.StageCode,
                st.StageNameSnapshot,
                st.StageType,
                st.IconKey,
                st.StageOrder,
                st.IsApplicable,
                st.IsMandatory,
                st.CandidateVisible,
                st.StageOwner,
                st.StageStatus,
                sub?.ReviewStatus ?? "NotSubmitted",
                st.ReviewerName ?? sub?.ReviewedByName,
                st.CorrectionRemarks ?? sub?.CorrectionRemarks,
                st.InternalHrNotes ?? sub?.InternalHrNotes,
                st.IsExceptionApproved || (sub?.IsExceptionApproved ?? false),
                st.ExceptionReason ?? sub?.ExceptionReason,
                st.SubmittedAtUtc,
                st.ReviewedAtUtc ?? sub?.ReviewedAtUtc,
                st.CompletedAtUtc,
                cfg,
                GlobalOnboardingRuntimeHelpers.ParseFormData(sub?.FormDataJson),
                capState,
                stDocs.Select(d => new GobHrDocumentSubmissionDto(
                    d.PublicId, d.DocumentCode, d.DocumentName, d.Side, d.FileName,
                    d.ContentType, d.FileSizeBytes, d.DocumentNumber, d.IssueDate, d.ExpiryDate,
                    d.ReviewStatus, d.CorrectionRemarks, d.InternalHrNotes, d.ReviewedByName,
                    d.ReviewedAtUtc, d.UploadedByHr, d.CreatedDate)).ToList(),
                stAttempts.Select(a => new GobPortalQuizAttemptDto(
                    a.PublicId, a.AttemptNumber, a.CorrectCount, a.TotalQuestions, a.ScorePercent,
                    a.PassingScorePercent, a.Passed, a.IsHrOverride, a.AttemptedAtUtc)).ToList(),
                gates));
        }

        var checklist = await EnrichFinalChecklistAsync(
            assignment,
            GlobalOnboardingRuntimeHelpers.BuildFinalChecklist(assignment),
            cancellationToken);
        var applicableCount = assignment.Stages.Count(s => s.IsApplicable);
        var doneCount = assignment.Stages.Count(s => s.IsApplicable && GlobalOnboardingRuntimeHelpers.IsStageDone(s));
        var progress = applicableCount == 0 ? 0 : (int)Math.Round(doneCount * 100.0 / applicableCount);

        // Avoid table-scan DetailsJson.Contains on remote SQL — pull recent company rows and filter in memory.
        var idToken = assignment.PublicId.ToString();
        var recentAudits = await db.GobAuditLogs
            .IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.CompanyId == assignment.CompanyId
                        && (a.ConfigurationId == null || a.ConfigurationId == assignment.ConfigurationId))
            .OrderByDescending(a => a.CreatedDate)
            .Take(150)
            .Select(a => new { a.PublicId, a.Action, a.ActorName, a.Summary, a.CreatedDate, a.DetailsJson })
            .ToListAsync(cancellationToken);
        var auditRows = recentAudits
            .Where(a =>
                (!string.IsNullOrEmpty(a.DetailsJson) && a.DetailsJson.Contains(idToken, StringComparison.OrdinalIgnoreCase))
                || a.Summary.Contains(idToken, StringComparison.OrdinalIgnoreCase)
                || (candidate is not null
                    && !string.IsNullOrWhiteSpace(candidate.FirstName)
                    && a.Summary.Contains(candidate.FirstName, StringComparison.OrdinalIgnoreCase)))
            .Take(40)
            .Select(a => new GobAuditLogDto(a.PublicId, a.Action, a.ActorName, a.Summary, a.CreatedDate))
            .ToList();

        // Reuse already-loaded submissions/docs — avoid a second remote round-trip pair.
        var preHireGate = EvaluatePreHireGate(
            assignment,
            submissions,
            docsByStage);

        var displayAssignmentStatus =
            assignment.InvitationStatus.Equals("PackageSubmitted", StringComparison.OrdinalIgnoreCase)
            && !assignment.AssignmentStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase)
            && !assignment.AssignmentStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase)
            && !assignment.AssignmentStatus.Equals("OnHold", StringComparison.OrdinalIgnoreCase)
                ? "Submitted"
                : assignment.AssignmentStatus;

        return new GobHrAssignmentWorkspaceDto(
            assignment.PublicId,
            assignment.CandidateId,
            candidate is not null ? $"CND-{candidate.Id:D5}" : $"CND-{assignment.CandidateId:D5}",
            candidate is not null ? $"{candidate.FirstName} {candidate.LastName}".Trim() : "Candidate",
            candidate?.Email ?? string.Empty,
            assignment.JobRole,
            assignment.DepartmentName,
            assignment.PackNameSnapshot,
            assignment.PackCodeSnapshot,
            assignment.PackVersionNumber,
            assignment.CountryCode,
            assignment.CountryName,
            displayAssignmentStatus,
            assignment.InvitationStatus,
            assignment.InvitationExpiresAtUtc,
            assignment.EffectiveFromDate,
            progress,
            stageDtos,
            checklist,
            auditRows,
            preHireGate);
    }

    private async Task<GobPreHireGateSummaryDto> LoadAndEvaluatePreHireGateAsync(
        GobCandidateAssignment assignment,
        CancellationToken cancellationToken)
    {
        var stageIds = assignment.Stages.Where(s => s.IsApplicable).Select(s => s.Id).ToList();
        var submissions = await db.GobCandidateStageSubmissions
            .IgnoreQueryFilters().AsNoTracking()
            .Where(s => stageIds.Contains(s.AssignmentStageId))
            .ToDictionaryAsync(s => s.AssignmentStageId, cancellationToken);
        var docs = await db.GobCandidateDocumentSubmissions
            .IgnoreQueryFilters().AsNoTracking()
            .Where(d => stageIds.Contains(d.AssignmentStageId) && !d.IsDeleted)
            .ToListAsync(cancellationToken);
        var docsByStage = docs.GroupBy(d => d.AssignmentStageId).ToDictionary(g => g.Key, g => g.ToList());
        return EvaluatePreHireGate(assignment, submissions, docsByStage);
    }

    private GobPreHireGateSummaryDto EvaluatePreHireGate(
        GobCandidateAssignment assignment,
        IReadOnlyDictionary<long, GobCandidateStageSubmission> submissions,
        IReadOnlyDictionary<long, List<GobCandidateDocumentSubmission>> docsByStage)
    {
        // Compute BGV timing hint from Employment END_DATE vs EffectiveFromDate (DOJ)
        string? bgvTimingHint = null;
        var empStage = assignment.Stages.FirstOrDefault(s => s.IsApplicable && s.StageCode.Equals("EMPLOYMENT", StringComparison.OrdinalIgnoreCase));
        if (empStage is not null && submissions.TryGetValue(empStage.Id, out var empSub) && assignment.EffectiveFromDate.HasValue)
        {
            var empForm = GlobalOnboardingRuntimeHelpers.ParseFormData(empSub.FormDataJson);
            if (empForm.ValueKind == JsonValueKind.Object
                && ((empForm.TryGetProperty("work_experience", out var empArr) && empArr.ValueKind == JsonValueKind.Array)
                    || (empForm.TryGetProperty("employment_records", out empArr) && empArr.ValueKind == JsonValueKind.Array)))
            {
                DateOnly? latestLwd = null;
                foreach (var row in empArr.EnumerateArray().Where(r => r.ValueKind == JsonValueKind.Object))
                {
                    if (row.TryGetProperty("END_DATE", out var ed) && ed.ValueKind == JsonValueKind.String
                        && DateOnly.TryParse(ed.GetString(), out var parsedEd))
                    {
                        if (!latestLwd.HasValue || parsedEd > latestLwd.Value)
                            latestLwd = parsedEd;
                    }
                }
                if (latestLwd.HasValue)
                {
                    var doj = assignment.EffectiveFromDate.Value;
                    var diff = doj.DayNumber - latestLwd.Value.DayNumber;
                    bgvTimingHint = diff < 0
                        ? $"LWD ({latestLwd.Value:dd MMM yyyy}) is after DOJ ({doj:dd MMM yyyy}) — initiate post-joining BGV / confirm relieving date."
                        : $"LWD ({latestLwd.Value:dd MMM yyyy}) is {diff} day(s) before DOJ ({doj:dd MMM yyyy}) — ready for pre-joining BGV.";
                }
            }
        }

        var badges = new List<GobPreHireCheckBadgeDto>();
        var blockers = new List<string>();

        // Drive pre-hire gates dynamically from whichever applicable stages have Verification enabled
        var verificationStages = assignment.Stages
            .Where(s => s.IsApplicable)
            .OrderBy(s => s.StageOrder)
            .ToList();

        foreach (var st in verificationStages)
        {
            var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, st);
            if (cfg.Capabilities?.Verification is not { Enabled: true } verCap)
                continue;

            var stDocs = docsByStage.GetValueOrDefault(st.Id) ?? [];
            bool hasReqDoc = stDocs.Any(d => !d.UploadedByHr || !d.DocumentCode.Contains("APPROVAL", StringComparison.OrdinalIgnoreCase));
            bool hasMdDoc = stDocs.Any(d => d.DocumentCode.Contains("APPROVAL", StringComparison.OrdinalIgnoreCase));

            var capState = submissions.TryGetValue(st.Id, out var subRec)
                ? GlobalOnboardingRuntimeHelpers.ParseCapabilityState(subRec.CapabilityStateJson)
                : new GobStageCapabilityRuntimeState();
            var checks = capState.Verification?.Checks ?? [];
            var mandatoryChecks = (verCap.Checks ?? []).Where(c => c.Mandatory).ToList();

            string status;
            var primary = checks.FirstOrDefault();
            string? score = checks.FirstOrDefault(c => !string.IsNullOrWhiteSpace(c.ScoreOrValue))?.ScoreOrValue
                ?? capState.Verification?.Cibil?.ScoreOrValue;

            if (st.IsExceptionApproved)
            {
                status = "Exception";
            }
            else if (mandatoryChecks.Count > 0 && mandatoryChecks.All(mc =>
                checks.Any(x => x.CheckId.Equals(mc.Id, StringComparison.OrdinalIgnoreCase) &&
                    (x.Status.Equals("Cleared", StringComparison.OrdinalIgnoreCase)
                     || (x.Status.Equals("Exception", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(x.EvidenceNotes))))))
            {
                status = checks.Any(x => x.Status.Equals("Exception", StringComparison.OrdinalIgnoreCase)) ? "Exception" : "Cleared";
            }
            else if (checks.Any(x => x.Status.Equals("Failed", StringComparison.OrdinalIgnoreCase)))
            {
                status = "Failed";
            }
            else if (checks.Any(x => x.Status.Equals("Review", StringComparison.OrdinalIgnoreCase)))
            {
                status = "Review";
            }
            else if (st.StageStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase))
            {
                status = "Cleared";
            }
            else
            {
                status = "Pending";
            }

            badges.Add(new GobPreHireCheckBadgeDto(
                st.StageCode, st.StageNameSnapshot, status, score, hasReqDoc, hasMdDoc,
                TimingHint: st.StageCode.Contains("BACKGROUND", StringComparison.OrdinalIgnoreCase) ? bgvTimingHint : null,
                EligibilityStatus: primary?.EligibilityStatus ?? capState.Verification?.Cibil?.EligibilityStatus,
                ExtractionStatus: primary?.ExtractionStatus ?? capState.Verification?.Cibil?.ExtractionStatus,
                ExceptionStatus: primary?.ExceptionStatus ?? capState.Verification?.Cibil?.ExceptionStatus,
                RequestStatus: primary?.RequestStatus ?? capState.Verification?.Cibil?.RequestStatus,
                ReportDate: primary?.ReportDate ?? capState.Verification?.Cibil?.ReportDate,
                BureauName: primary?.BureauName ?? capState.Verification?.Cibil?.BureauName,
                AppliedRuleVersion: primary?.AppliedRuleVersion ?? capState.Verification?.Cibil?.AppliedRuleVersion,
                ClearScoreThreshold: primary?.ClearScoreThreshold
                    ?? capState.Verification?.Cibil?.ClearScoreThreshold
                    ?? verCap.CibilRuleEngine?.ClearScoreThreshold
                    ?? primaryCheckThreshold(verCap),
                AppliedRuleName: primary?.AppliedRuleName ?? capState.Verification?.Cibil?.AppliedRuleName,
                ExtractionDateUtc: primary?.ReportUploadedAtUtc,
                ExtractionRemarks: primary?.ExtractionRemarks));

            bool blocksConversion = st.IsMandatory
                && (verCap.Checks ?? []).Any(c => c.BlockEmployeeConversion);
            if (blocksConversion && status is not ("Cleared" or "Exception" or "NotApplicable"))
                blockers.Add($"{st.StageNameSnapshot} is {status}");
        }

        return new GobPreHireGateSummaryDto(
            assignment.CountryCode,
            AllClearForApproval: blockers.Count == 0,
            AllClearForConversion: blockers.Count == 0,
            Checks: badges,
            Blockers: blockers);
    }

    private static decimal? primaryCheckThreshold(GobVerificationCapabilityDto verCap) =>
        (verCap.Checks ?? []).FirstOrDefault()?.AutoClearMinScore;

    private async Task<Dictionary<string, JsonElement>> LoadMergedFormDataAsync(
        GobCandidateAssignment assignment,
        CancellationToken cancellationToken)
    {
        var stageIds = assignment.Stages.Select(s => s.Id).ToList();
        var subs = await db.GobCandidateStageSubmissions
            .IgnoreQueryFilters().AsNoTracking()
            .Where(s => stageIds.Contains(s.AssignmentStageId))
            .ToListAsync(cancellationToken);

        var merged = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        foreach (var sub in subs)
        {
            var el = GlobalOnboardingRuntimeHelpers.ParseFormData(sub.FormDataJson);
            if (el.ValueKind != JsonValueKind.Object) continue;
            foreach (var prop in el.EnumerateObject())
                merged[prop.Name] = prop.Value.Clone();
        }
        return merged;
    }

    private static string? ExtractFormText(Dictionary<string, JsonElement> form, params string[] keys)
    {
        foreach (var k in keys)
        {
            if (form.TryGetValue(k, out var el) && el.ValueKind == JsonValueKind.String)
            {
                var v = el.GetString()?.Trim();
                if (!string.IsNullOrWhiteSpace(v)) return v;
            }
        }
        return null;
    }

    private static string? ExtractObjText(JsonElement obj, params string[] keys)
    {
        if (obj.ValueKind != JsonValueKind.Object) return null;
        foreach (var k in keys)
        {
            foreach (var p in obj.EnumerateObject())
            {
                if (p.Name.Equals(k, StringComparison.OrdinalIgnoreCase) && p.Value.ValueKind == JsonValueKind.String)
                {
                    var v = p.Value.GetString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(v)) return v;
                }
            }
        }
        return null;
    }

    private static bool ExtractObjBool(JsonElement obj, string key)
    {
        if (obj.ValueKind != JsonValueKind.Object) return false;
        foreach (var p in obj.EnumerateObject())
        {
            if (!p.Name.Equals(key, StringComparison.OrdinalIgnoreCase)) continue;
            if (p.Value.ValueKind == JsonValueKind.True) return true;
            if (p.Value.ValueKind == JsonValueKind.String && bool.TryParse(p.Value.GetString(), out var b)) return b;
        }
        return false;
    }

    private async Task SyncOnboardingDataToEmployeeAsync(
        GobCandidateAssignment assignment,
        Employee employee,
        Dictionary<string, JsonElement> form,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;

        // 1. Core Employee Profile Fields
        var middle = ExtractFormText(form, "MIDDLE_NAME");
        if (!string.IsNullOrWhiteSpace(middle)) employee.MiddleName = middle;
        var gender = ExtractFormText(form, "GENDER");
        if (!string.IsNullOrWhiteSpace(gender)) employee.Gender = gender;
        var dobStr = ExtractFormText(form, "DATE_OF_BIRTH");
        if (!string.IsNullOrWhiteSpace(dobStr) && DateOnly.TryParse(dobStr, out var dob)) employee.DateOfBirth = dob;
        var marital = ExtractFormText(form, "MARITAL_STATUS");
        if (!string.IsNullOrWhiteSpace(marital)) employee.MaritalStatus = marital;
        var nationality = ExtractFormText(form, "NATIONALITY");
        if (!string.IsNullOrWhiteSpace(nationality)) employee.Nationality = nationality;
        var blood = ExtractFormText(form, "BLOOD_GROUP");
        if (!string.IsNullOrWhiteSpace(blood)) employee.BloodGroup = blood;
        var father = ExtractFormText(form, "FATHER_NAME");
        if (!string.IsNullOrWhiteSpace(father)) employee.FatherOrSpouseName = father;

        // 2. Promote Profile Photo from CANDIDATE_REGISTRATION CapabilityState
        var stageIds = assignment.Stages.Select(s => s.Id).ToList();
        var subs = await db.GobCandidateStageSubmissions
            .IgnoreQueryFilters().AsNoTracking()
            .Where(s => stageIds.Contains(s.AssignmentStageId))
            .ToListAsync(cancellationToken);

        foreach (var sub in subs)
        {
            var cap = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub.CapabilityStateJson);
            if (cap.Photo?.Uploaded == true && cap.Photo.FileStorageId.HasValue)
            {
                var photoStorage = await db.FileStorages
                    .IgnoreQueryFilters().AsNoTracking()
                    .FirstOrDefaultAsync(f => f.Id == cap.Photo.FileStorageId.Value, cancellationToken);
                if (photoStorage is not null && !string.IsNullOrWhiteSpace(photoStorage.LocalRelativePath))
                {
                    employee.PhotoUrl = "/" + photoStorage.LocalRelativePath.TrimStart('/');
                    break;
                }
            }
        }

        // 3. Present & Permanent Addresses
        var existingAddr = await db.EmployeeAddresses
            .IgnoreQueryFilters()
            .AnyAsync(a => a.EmployeeId == employee.Id && !a.IsDeleted, cancellationToken);
        if (!existingAddr)
        {
            var line1 = ExtractFormText(form, "ADDRESS_LINE_1");
            var city = ExtractFormText(form, "CITY");
            if (!string.IsNullOrWhiteSpace(line1) || !string.IsNullOrWhiteSpace(city))
            {
                db.EmployeeAddresses.Add(new EmployeeAddress
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = employee.CompanyId,
                    EmployeeId = employee.Id,
                    AddressType = "Present",
                    AddressLine1 = line1,
                    AddressLine2 = ExtractFormText(form, "ADDRESS_LINE_2"),
                    City = city,
                    State = ExtractFormText(form, "STATE"),
                    PostalCode = ExtractFormText(form, "POSTAL_CODE"),
                    Country = ExtractFormText(form, "COUNTRY_OF_RESIDENCE") ?? assignment.CountryName,
                    CreatedDate = now,
                    CreatedBy = currentUser.UserId,
                });
            }

            var sameAsPerm = (form.TryGetValue("SAME_AS_PRESENT_ADDRESS", out var sp1) && sp1.ValueKind == JsonValueKind.True)
                || (form.TryGetValue("SAME_AS_PERMANENT", out var spEl) && spEl.ValueKind == JsonValueKind.True);
            var pLine1 = sameAsPerm ? line1 : ExtractFormText(form, "PERM_ADDRESS_LINE_1");
            var pCity = sameAsPerm ? city : ExtractFormText(form, "PERM_CITY");
            if (!string.IsNullOrWhiteSpace(pLine1) || !string.IsNullOrWhiteSpace(pCity))
            {
                db.EmployeeAddresses.Add(new EmployeeAddress
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = employee.CompanyId,
                    EmployeeId = employee.Id,
                    AddressType = "Permanent",
                    AddressLine1 = pLine1,
                    City = pCity,
                    State = sameAsPerm ? ExtractFormText(form, "STATE") : ExtractFormText(form, "PERM_STATE"),
                    PostalCode = sameAsPerm ? ExtractFormText(form, "POSTAL_CODE") : ExtractFormText(form, "PERM_POSTAL_CODE"),
                    Country = sameAsPerm
                        ? (ExtractFormText(form, "COUNTRY", "COUNTRY_OF_RESIDENCE") ?? assignment.CountryName)
                        : (ExtractFormText(form, "PERM_COUNTRY", "COUNTRY", "COUNTRY_OF_RESIDENCE") ?? assignment.CountryName),
                    CreatedDate = now,
                    CreatedBy = currentUser.UserId,
                });
            }
        }

        // 4. Primary Bank Account
        var bankName = ExtractFormText(form, "BANK_NAME");
        var acctNum = ExtractFormText(form, "ACCOUNT_NUMBER");
        if (!string.IsNullOrWhiteSpace(bankName) && !string.IsNullOrWhiteSpace(acctNum))
        {
            var hasBank = await db.EmployeeBankAccounts.IgnoreQueryFilters()
                .AnyAsync(b => b.EmployeeId == employee.Id && !b.IsDeleted, cancellationToken);
            if (!hasBank)
            {
                var cleanAcct = acctNum.Trim();
                db.EmployeeBankAccounts.Add(new EmployeeBankAccount
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = employee.CompanyId,
                    EmployeeId = employee.Id,
                    BankName = bankName,
                    BranchName = ExtractFormText(form, "BANK_BRANCH"),
                    IfscCode = ExtractFormText(form, "IFSC", "BANK_ROUTING_CODE")?.ToUpperInvariant(),
                    AccountType = ExtractFormText(form, "ACCOUNT_TYPE") ?? "Savings",
                    AccountHolderName = ExtractFormText(form, "ACCOUNT_HOLDER_NAME") ?? $"{employee.FirstName} {employee.LastName}".Trim(),
                    AccountNumberEncrypted = cleanAcct,
                    AccountLast4 = cleanAcct.Length >= 4 ? cleanAcct[^4..] : cleanAcct,
                    IsPrimary = true,
                    CreatedDate = now,
                    CreatedBy = currentUser.UserId,
                });
            }
        }

        // 5. Statutory Identities (Aadhaar, PAN, Passport, UAN)
        var identityPairs = new[]
        {
            ("Aadhaar", ExtractFormText(form, "AADHAAR_NUMBER")),
            ("PAN", ExtractFormText(form, "PAN_NUMBER", "TAX_IDENTIFIER")),
            ("Passport", ExtractFormText(form, "PASSPORT_NUMBER")),
            ("UAN", ExtractFormText(form, "UAN_NUMBER")),
        };
        foreach (var (idType, idVal) in identityPairs)
        {
            if (string.IsNullOrWhiteSpace(idVal)) continue;
            var clean = idVal.Trim().ToUpperInvariant();
            var exists = await db.EmployeeIdentities.IgnoreQueryFilters()
                .AnyAsync(i => i.EmployeeId == employee.Id && i.IdentityType == idType && !i.IsDeleted, cancellationToken);
            if (exists) continue;

            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(clean)));
            var masked = clean.Length <= 4 ? clean : new string('X', clean.Length - 4) + clean[^4..];
            db.EmployeeIdentities.Add(new EmployeeIdentity
            {
                PublicId = Guid.NewGuid(),
                CompanyId = employee.CompanyId,
                EmployeeId = employee.Id,
                IdentityType = idType,
                NumberEncrypted = clean,
                NumberMasked = masked,
                NumberHash = hash,
                IssuingCountry = assignment.CountryName,
                CreatedDate = now,
                CreatedBy = currentUser.UserId,
            });
        }

        // 6. Family / Dependents
        if (form.TryGetValue("family", out var famEl) && famEl.ValueKind == JsonValueKind.Array)
        {
            var hasDep = await db.EmployeeDependents.IgnoreQueryFilters()
                .AnyAsync(d => d.EmployeeId == employee.Id && !d.IsDeleted, cancellationToken);
            if (!hasDep)
            {
                foreach (var row in famEl.EnumerateArray().Where(r => r.ValueKind == JsonValueKind.Object))
                {
                    var depName = ExtractObjText(row, "DEPENDENT_NAME");
                    if (string.IsNullOrWhiteSpace(depName)) continue;
                    DateOnly? depDob = DateOnly.TryParse(ExtractObjText(row, "DATE_OF_BIRTH", "FAMILY_DOB"), out var d) ? d : null;
                    db.EmployeeDependents.Add(new EmployeeDependent
                    {
                        PublicId = Guid.NewGuid(),
                        CompanyId = employee.CompanyId,
                        EmployeeId = employee.Id,
                        DependentName = depName,
                        Relationship = ExtractObjText(row, "RELATIONSHIP", "FAMILY_RELATIONSHIP") ?? "Other",
                        DateOfBirth = depDob,
                        Gender = ExtractObjText(row, "GENDER", "FAMILY_GENDER"),
                        ContactPhone = ExtractObjText(row, "CONTACT_PHONE", "FAMILY_CONTACT"),
                        IsNominee = ExtractObjBool(row, "IS_NOMINEE"),
                        CreatedDate = now,
                        CreatedBy = currentUser.UserId,
                    });
                }
            }
        }

        // 7. Education Records
        if ((form.TryGetValue("education", out var eduEl) && eduEl.ValueKind == JsonValueKind.Array)
            || (form.TryGetValue("education_records", out eduEl) && eduEl.ValueKind == JsonValueKind.Array))
        {
            var hasEdu = await db.EmployeeEducations.IgnoreQueryFilters()
                .AnyAsync(e => e.EmployeeId == employee.Id && !e.IsDeleted, cancellationToken);
            if (!hasEdu)
            {
                foreach (var row in eduEl.EnumerateArray().Where(r => r.ValueKind == JsonValueKind.Object))
                {
                    var qual = ExtractObjText(row, "DEGREE", "QUALIFICATION", "EDUCATION_TYPE");
                    var inst = ExtractObjText(row, "INSTITUTION");
                    if (string.IsNullOrWhiteSpace(qual) || string.IsNullOrWhiteSpace(inst)) continue;
                    short? endYear = short.TryParse(ExtractObjText(row, "END_YEAR", "PASSING_YEAR"), out var y) ? y : null;
                    db.EmployeeEducations.Add(new EmployeeEducation
                    {
                        PublicId = Guid.NewGuid(),
                        CompanyId = employee.CompanyId,
                        EmployeeId = employee.Id,
                        Qualification = qual,
                        Institution = inst,
                        FieldOfStudy = ExtractObjText(row, "SPECIALISATION", "SPECIALIZATION"),
                        EndYear = endYear,
                        GradeOrScore = ExtractObjText(row, "PERCENTAGE", "PERCENTAGE_GRADE", "PERCENTAGE_CGPA"),
                        IsVerified = true,
                        CreatedDate = now,
                        CreatedBy = currentUser.UserId,
                    });
                }
            }
        }

        // 8. Employment Experience Records
        if ((form.TryGetValue("work_experience", out var expEl) && expEl.ValueKind == JsonValueKind.Array)
            || (form.TryGetValue("employment_records", out expEl) && expEl.ValueKind == JsonValueKind.Array))
        {
            var hasExp = await db.EmployeeExperiences.IgnoreQueryFilters()
                .AnyAsync(e => e.EmployeeId == employee.Id && !e.IsDeleted, cancellationToken);
            if (!hasExp)
            {
                foreach (var row in expEl.EnumerateArray().Where(r => r.ValueKind == JsonValueKind.Object))
                {
                    var comp = ExtractObjText(row, "COMPANY_NAME", "EMPLOYER_NAME");
                    var title = ExtractObjText(row, "JOB_TITLE", "DESIGNATION");
                    if (string.IsNullOrWhiteSpace(comp) || string.IsNullOrWhiteSpace(title)) continue;
                    var start = DateOnly.TryParse(ExtractObjText(row, "START_DATE"), out var sd) ? sd : DateOnly.FromDateTime(now);
                    DateOnly? end = DateOnly.TryParse(ExtractObjText(row, "END_DATE"), out var ed) ? ed : null;
                    decimal? ctc = decimal.TryParse(ExtractObjText(row, "LAST_CTC"), out var c) ? c : null;
                    db.EmployeeExperiences.Add(new EmployeeExperience
                    {
                        PublicId = Guid.NewGuid(),
                        CompanyId = employee.CompanyId,
                        EmployeeId = employee.Id,
                        CompanyName = comp,
                        JobTitle = title,
                        StartDate = start,
                        EndDate = end,
                        IsCurrent = ExtractObjBool(row, "IS_CURRENT"),
                        Responsibilities = ExtractObjText(row, "RESPONSIBILITIES"),
                        LastCtc = ctc,
                        ReasonForLeaving = ExtractObjText(row, "REASON_FOR_LEAVING", "LEAVING_REASON"),
                        CreatedDate = now,
                        CreatedBy = currentUser.UserId,
                    });
                }
            }
        }

        // 9. Promote Uploaded Onboarding Documents into EmployeeDocument
        var gobDocs = await db.GobCandidateDocumentSubmissions
            .IgnoreQueryFilters().AsNoTracking()
            .Where(d => d.AssignmentId == assignment.Id && !d.IsDeleted)
            .ToListAsync(cancellationToken);
        var existingDocFileIds = await db.EmployeeDocuments
            .IgnoreQueryFilters().AsNoTracking()
            .Where(d => d.EmployeeId == employee.Id && !d.IsDeleted)
            .Select(d => d.FileStorageId)
            .ToListAsync(cancellationToken);
        var existingSet = existingDocFileIds.ToHashSet();

        foreach (var gd in gobDocs)
        {
            if (existingSet.Contains(gd.FileStorageId)) continue;
            db.EmployeeDocuments.Add(new EmployeeDocument
            {
                PublicId = Guid.NewGuid(),
                CompanyId = employee.CompanyId,
                EmployeeId = employee.Id,
                DocumentType = gd.DocumentCode.Length > 60 ? gd.DocumentCode[..60] : gd.DocumentCode,
                DocumentName = gd.DocumentName.Length > 260 ? gd.DocumentName[..260] : gd.DocumentName,
                FileStorageId = gd.FileStorageId,
                ExpiryDate = gd.ExpiryDate,
                Notes = gd.DocumentNumber is not null ? $"Doc #: {gd.DocumentNumber}" : null,
                VerificationStatus = gd.ReviewStatus.Equals("Approved", StringComparison.OrdinalIgnoreCase) ? "Verified" : "Pending",
                VerifiedByUserId = currentUser.UserId,
                VerifiedDate = gd.ReviewStatus.Equals("Approved", StringComparison.OrdinalIgnoreCase) ? now : null,
                CreatedDate = now,
                CreatedBy = currentUser.UserId,
            });
            existingSet.Add(gd.FileStorageId);
        }
    }

    private async Task<bool> EnsureConvertedEmployeeLoginAsync(
        Employee employee,
        string temporaryPassword,
        CancellationToken cancellationToken)
    {
        var email = !string.IsNullOrWhiteSpace(employee.WorkEmail)
            ? employee.WorkEmail.Trim()
            : employee.PersonalEmail?.Trim();
        if (string.IsNullOrWhiteSpace(email)) return false;

        var normalized = email.ToUpperInvariant();
        var existing = await db.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.NormalizedEmail == normalized && !u.IsDeleted, cancellationToken);
        if (existing is not null)
        {
            if (existing.EmployeeId is null) existing.EmployeeId = employee.Id;
            return false;
        }

        var user = new User
        {
            PublicId = Guid.NewGuid(),
            CompanyId = employee.CompanyId,
            Email = email,
            NormalizedEmail = normalized,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(temporaryPassword),
            FirstName = employee.FirstName,
            LastName = employee.LastName,
            Phone = employee.Phone,
            EmployeeId = employee.Id,
            EmailConfirmed = true,
            IsActive = employee.IsActive,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId,
        };
        db.Users.Add(user);

        var roleId = await db.Roles
            .IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.IsActive && r.CompanyId == employee.CompanyId
                && (r.NormalizedName == "MEMBER" || r.NormalizedName == "EMPLOYEE" || r.Name == "Member" || r.Name == "Employee"))
            .Select(r => (long?)r.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (roleId.HasValue)
        {
            db.UserRoles.Add(new UserRole
            {
                PublicId = Guid.NewGuid(),
                CompanyId = employee.CompanyId,
                User = user,
                RoleId = roleId.Value,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId,
            });
        }
        return true;
    }

    private async Task MarkAtsHiredForCandidateAsync(Candidate candidate, DateTime now, CancellationToken cancellationToken)
    {
        if (!string.Equals(candidate.Status, "Hired", StringComparison.OrdinalIgnoreCase))
            candidate.Status = "Hired";

        var apps = await db.JobApplications
            .IgnoreQueryFilters()
            .Where(a => a.CandidateId == candidate.Id && a.CompanyId == candidate.CompanyId && !a.IsDeleted && a.Stage != "Hired")
            .OrderByDescending(a => a.CreatedDate)
            .Take(1)
            .ToListAsync(cancellationToken);

        foreach (var app in apps)
        {
            var prevStage = app.Stage;
            app.Stage = "Hired";
            app.ModifiedDate = now;
            app.ModifiedBy = currentUser.UserId;

            db.ApplicationStageHistories.Add(new ApplicationStageHistory
            {
                PublicId = Guid.NewGuid(),
                CompanyId = app.CompanyId,
                JobApplicationId = app.Id,
                FromStage = prevStage,
                ToStage = "Hired",
                Reason = "Converted to employee via Global Onboarding",
                CreatedDate = now,
                CreatedBy = currentUser.UserId,
            });

            var job = await db.JobRequisitions
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(r => r.Id == app.JobRequisitionId, cancellationToken);
            if (job is not null)
            {
                job.Filled += 1;
                if (job.Filled >= job.Openings) job.Status = "Closed";
            }
        }
    }

    private async Task AutoCompleteInductionPreHireItemsAsync(long employeeId, long companyId, DateTime now, CancellationToken cancellationToken)
    {
        var checklists = await db.InductionChecklists
            .IgnoreQueryFilters()
            .Where(c => c.EmployeeId == employeeId && c.CompanyId == companyId && !c.IsDeleted)
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);
        if (checklists.Count == 0) return;

        var items = await db.InductionChecklistItems
            .IgnoreQueryFilters()
            .Where(i => checklists.Contains(i.InductionChecklistId) && !i.IsDeleted && i.Status != "Completed")
            .ToListAsync(cancellationToken);

        foreach (var it in items)
        {
            var title = (it.TaskName ?? string.Empty).ToLowerInvariant();
            if (title.Contains("cibil") || title.Contains("compliance") || title.Contains("bgv") || title.Contains("background"))
            {
                it.Status = "Completed";
                it.CompletedDate = now;
                it.CompletedByUserId = currentUser.UserId;
                it.Remarks = "Auto-completed from cleared Global Onboarding pre-hire verification.";
            }
        }
    }

    private async Task TrySendCandidateStatusEmailAsync(
        GobCandidateAssignment assignment,
        string subject,
        string bodyHtml,
        CancellationToken cancellationToken)
    {
        if (!emailSender.IsConfigured) return;
        try
        {
            var candidate = await db.Candidates
                .IgnoreQueryFilters().AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == assignment.CandidateId && !c.IsDeleted, cancellationToken);
            if (candidate is null || string.IsNullOrWhiteSpace(candidate.Email)) return;

            var name = $"{candidate.FirstName} {candidate.LastName}".Trim();
            var html = $@"<div style=""font-family:'Segoe UI',Arial,sans-serif;max-width:620px;margin:0 auto;padding:24px;color:#111;"">
                <h2 style=""margin:0 0 12px;color:#b89227;"">{System.Net.WebUtility.HtmlEncode(subject)}</h2>
                <p>Dear {System.Net.WebUtility.HtmlEncode(name)},</p>
                <p>{bodyHtml}</p>
            </div>";
            await emailSender.SendAsync(candidate.Email, subject, html, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Candidate status email '{Subject}' failed for assignment {AssignmentId}.", subject, assignment.PublicId);
        }
    }

    private async Task<bool> TrySendConvertedCredentialsEmailAsync(
        Employee employee,
        string loginEmail,
        string tempPassword,
        CancellationToken cancellationToken)
    {
        if (!emailSender.IsConfigured || string.IsNullOrWhiteSpace(loginEmail)) return false;
        try
        {
            var publicUrl = (configuration["App:PublicUrl"] ?? configuration["Frontend:BaseUrl"] ?? "http://localhost:5173").TrimEnd('/');
            var loginUrl = $"{publicUrl}/login";
            var name = $"{employee.FirstName} {employee.LastName}".Trim();
            var html = $@"<div style=""font-family:'Segoe UI',Arial,sans-serif;max-width:620px;margin:0 auto;padding:24px;color:#111;"">
                <h2 style=""margin:0 0 12px;color:#b89227;"">Welcome to AETRAM HRMS – Your Employee Account is Ready</h2>
                <p>Dear {System.Net.WebUtility.HtmlEncode(name)},</p>
                <p>Your onboarding is complete and your employee profile has been activated.</p>
                <table style=""border-collapse:collapse;margin:16px 0;width:100%;"">
                    <tr><td style=""padding:6px 10px;border:1px solid #e5e7eb;font-weight:600;"">Employee Code</td><td style=""padding:6px 10px;border:1px solid #e5e7eb;"">{System.Net.WebUtility.HtmlEncode(employee.EmployeeCode)}</td></tr>
                    <tr><td style=""padding:6px 10px;border:1px solid #e5e7eb;font-weight:600;"">Login Username</td><td style=""padding:6px 10px;border:1px solid #e5e7eb;"">{System.Net.WebUtility.HtmlEncode(loginEmail)}</td></tr>
                    <tr><td style=""padding:6px 10px;border:1px solid #e5e7eb;font-weight:600;"">Temporary Password</td><td style=""padding:6px 10px;border:1px solid #e5e7eb;""><code>{System.Net.WebUtility.HtmlEncode(tempPassword)}</code></td></tr>
                </table>
                <p style=""margin:20px 0;""><a href=""{loginUrl}"" style=""display:inline-block;padding:10px 18px;background:#b89227;color:#111;text-decoration:none;border-radius:6px;font-weight:600;"">Sign In to HRMS</a></p>
                <p style=""font-size:12px;color:#6b7280;"">Please change your password immediately after your first sign-in.</p>
            </div>";
            await emailSender.SendAsync(loginEmail, $"Welcome! Your Employee Login Credentials ({employee.EmployeeCode})", html, cancellationToken);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Converted employee credentials email failed for {EmployeeCode}.", employee.EmployeeCode);
            return false;
        }
    }

    private async Task<FileStorage> StoreHrFileAsync(long companyId, IFormFile file, CancellationToken cancellationToken)
    {
        var folder = Path.Combine(env.ContentRootPath, "uploads", "global-onboarding", "hr-evidence");
        Directory.CreateDirectory(folder);
        var ext = Path.GetExtension(file.FileName);
        var storedName = $"{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(folder, storedName);
        await using (var stream = System.IO.File.Create(fullPath))
            await file.CopyToAsync(stream, cancellationToken);

        var relative = Path.Combine("uploads", "global-onboarding", "hr-evidence", storedName).Replace('\\', '/');
        var sha = Convert.ToHexString(SHA256.HashData(await System.IO.File.ReadAllBytesAsync(fullPath, cancellationToken)));
        var cleanName = Path.GetFileName(file.FileName);
        if (string.IsNullOrWhiteSpace(cleanName)) cleanName = storedName;
        if (cleanName.Length > 260) cleanName = cleanName[..260];

        var storage = new FileStorage
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            StorageMode = "Local",
            ObjectKey = relative,
            LocalRelativePath = relative,
            FileName = cleanName,
            ContentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType,
            FileSizeBytes = file.Length,
            Sha256 = sha,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId,
        };
        db.FileStorages.Add(storage);
        await db.SaveChangesAsync(cancellationToken);
        return storage;
    }

    private static IReadOnlyList<GobQuizQuestionConfigDto> ParseLegacyQuizQuestions(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return [];
            var list = new List<GobQuizQuestionConfigDto>();
            int idx = 1;
            foreach (var q in doc.RootElement.EnumerateArray())
            {
                if (q.ValueKind != JsonValueKind.Object) continue;
                var prompt = q.TryGetProperty("prompt", out var p) ? p.GetString()
                    : q.TryGetProperty("question", out var p2) ? p2.GetString()
                    : q.TryGetProperty("text", out var p3) ? p3.GetString() : null;
                if (string.IsNullOrWhiteSpace(prompt)) continue;

                var opts = new List<string>();
                if (q.TryGetProperty("options", out var oArr) && oArr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var o in oArr.EnumerateArray())
                    {
                        var text = o.ValueKind == JsonValueKind.String ? o.GetString() : o.ToString();
                        if (!string.IsNullOrWhiteSpace(text)) opts.Add(text);
                    }
                }
                if (opts.Count < 2) continue;

                int correct = 0;
                if (q.TryGetProperty("correctIndex", out var ci) && ci.TryGetInt32(out var ciVal))
                    correct = Math.Clamp(ciVal, 0, opts.Count - 1);
                else if (q.TryGetProperty("correctOptionIndex", out var coi) && coi.TryGetInt32(out var coiVal))
                    correct = Math.Clamp(coiVal, 0, opts.Count - 1);

                var explanation = q.TryGetProperty("explanation", out var exp) && exp.ValueKind == JsonValueKind.String
                    ? exp.GetString() : null;

                list.Add(new GobQuizQuestionConfigDto($"lib-q-{idx++}", prompt.Trim(), opts, correct, explanation));
            }
            return list;
        }
        catch
        {
            return [];
        }
    }

    private void WriteHrAudit(long companyId, GobCandidateAssignment assignment, string action, string actor, string summary)
    {
        db.GobAuditLogs.Add(new GobAuditLog
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            ConfigurationId = assignment.ConfigurationId,
            Action = action,
            ActorUserId = currentUser.UserId,
            ActorName = actor,
            Summary = summary,
            DetailsJson = JsonSerializer.Serialize(new
            {
                assignmentId = assignment.PublicId,
                candidateId = assignment.CandidateId,
            }, JsonOpts),
            CreatedDate = DateTime.UtcNow,
        });
    }
}
