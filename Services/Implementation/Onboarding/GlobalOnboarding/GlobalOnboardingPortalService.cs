#nullable enable
using System.Security.Cryptography;
using System.Text.Json;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Entities.GlobalOnboarding;
using Hrms.Models.Onboarding;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.GlobalOnboarding;

public interface IGlobalOnboardingPortalService
{
    Task<GobPortalSessionDto> GetSessionAsync(string token, CancellationToken cancellationToken = default);
    Task<GobPortalStageDetailDto> GetStageDetailAsync(string token, Guid stageId, CancellationToken cancellationToken = default);
    Task<GobPortalStageDetailDto> SaveDraftAsync(string token, Guid stageId, SaveGobPortalDraftRequestDto request, CancellationToken cancellationToken = default);
    Task<GobPortalStageValidationDto> ValidateStageAsync(string token, Guid stageId, CancellationToken cancellationToken = default);
    Task<GobPortalDocumentSubmissionDto> UploadDocumentAsync(string token, Guid stageId, string documentCode, string side, IFormFile file, string? documentNumber, DateOnly? issueDate, DateOnly? expiryDate, CancellationToken cancellationToken = default);
    Task<(byte[] Bytes, string ContentType, string FileName)> DownloadDocumentAsync(string token, Guid stageId, Guid docSubmissionId, CancellationToken cancellationToken = default);
    Task DeleteDocumentAsync(string token, Guid stageId, Guid docSubmissionId, CancellationToken cancellationToken = default);
    Task<GobPortalStageDetailDto> RecordPolicyReadAsync(string token, Guid stageId, RecordGobPolicyReadRequestDto request, CancellationToken cancellationToken = default);
    Task<GobPortalStageDetailDto> AcknowledgePolicyAsync(string token, Guid stageId, AcknowledgeGobPolicyRequestDto request, CancellationToken cancellationToken = default);
    Task<GobPortalStageDetailDto> RecordVideoProgressAsync(string token, Guid stageId, RecordGobVideoProgressRequestDto request, CancellationToken cancellationToken = default);
    Task<SubmitGobQuizAttemptResponseDto> SubmitQuizAttemptAsync(string token, Guid stageId, SubmitGobQuizAttemptRequestDto request, CancellationToken cancellationToken = default);
    Task<GobPortalStageDetailDto> UploadPhotoAsync(string token, Guid stageId, IFormFile file, CancellationToken cancellationToken = default);
    Task<(byte[] Bytes, string ContentType, string FileName)> DownloadPhotoAsync(string token, Guid stageId, CancellationToken cancellationToken = default);
    Task<GobPortalStageDetailDto> SubmitESignAsync(string token, Guid stageId, SubmitGobESignRequestDto request, string? ipAddress, string? userAgent, CancellationToken cancellationToken = default);
    Task<GobPortalStageDetailDto> SubmitAcknowledgementAsync(string token, Guid stageId, SubmitGobAcknowledgementRequestDto request, CancellationToken cancellationToken = default);
    Task<GobPortalStageDetailDto> RecordVerificationConsentAsync(string token, Guid stageId, RecordGobVerificationConsentRequestDto request, CancellationToken cancellationToken = default);
    Task<GobPortalStageDetailDto> CompleteTaskAsync(string token, Guid stageId, string taskId, CompleteGobCandidateTaskRequestDto request, CancellationToken cancellationToken = default);
    Task<GobPortalStageDetailDto> CompleteCustomActivityAsync(string token, Guid stageId, CompleteGobCustomActivityRequestDto request, CancellationToken cancellationToken = default);
    Task<GobPortalStageDetailDto> SubmitStageAsync(string token, Guid stageId, SubmitGobPortalStageRequestDto request, CancellationToken cancellationToken = default);
    Task<GobPortalSessionDto> FinalSubmitAsync(string token, GobPortalFinalSubmitRequestDto request, CancellationToken cancellationToken = default);
}

public sealed class GlobalOnboardingPortalService(
    HrmsDbContext db,
    IWebHostEnvironment env,
    IEmailSender emailSender,
    IConfiguration configuration,
    ILogger<GlobalOnboardingPortalService> logger) : IGlobalOnboardingPortalService
{
    private static readonly JsonSerializerOptions JsonOpts = GlobalOnboardingRuntimeHelpers.JsonOpts;

    public async Task<GobPortalSessionDto> GetSessionAsync(string token, CancellationToken cancellationToken = default)
    {
        // Probe invitation status without sync so PackageSubmitted portals load fast.
        var hash = GlobalOnboardingRuntimeHelpers.HashToken(token);
        var statusProbe = await db.GobCandidateAssignments
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => a.InvitationTokenHash == hash && !a.IsDeleted)
            .Select(a => a.InvitationStatus)
            .FirstOrDefaultAsync(cancellationToken);

        var alreadySubmitted = statusProbe != null
            && statusProbe.Equals("PackageSubmitted", StringComparison.OrdinalIgnoreCase);

        var (assignment, candidate) = await ResolveAssignmentByTokenAsync(
            token, allowCompleted: true, cancellationToken, syncPackStages: !alreadySubmitted);

        if (alreadySubmitted || IsPackageSubmitted(assignment))
        {
            if (!assignment.AssignmentStatus.Equals("Submitted", StringComparison.OrdinalIgnoreCase)
                && !assignment.AssignmentStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase))
            {
                assignment.AssignmentStatus = "Submitted";
                assignment.InvitationStatus = "PackageSubmitted";
                assignment.ModifiedDate = DateTime.UtcNow;
                await SavePortalChangesAsync(cancellationToken);
            }
            return BuildLightweightPortalSession(assignment, candidate, hasFinalSubmitted: true);
        }

        // Heal eSign/photo/ack stages already capability-complete but still InProgress
        // so Final Submit unlocks without requiring the candidate to re-sign.
        await HealCapabilityCompletedStagesAsync(assignment, cancellationToken);

        return await BuildSessionDtoAsync(assignment, candidate, cancellationToken);
    }

    public async Task<GobPortalStageDetailDto> GetStageDetailAsync(string token, Guid stageId, CancellationToken cancellationToken = default)
    {
        var (assignment, _) = await ResolveAssignmentByTokenAsync(token, allowCompleted: true, cancellationToken);
        var stage = RequireCandidateStage(assignment, stageId);
        if (!stage.CandidateVisible)
            throw new UnauthorizedAccessException(
                "This stage is an internal HR verification step (Compliance / BGV / Credit / Ops) and is not available in the candidate portal.");
        return await BuildStageDetailDtoAsync(assignment, stage, cancellationToken);
    }

    public async Task<GobPortalStageDetailDto> SaveDraftAsync(
        string token,
        Guid stageId,
        SaveGobPortalDraftRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var (assignment, candidate) = await ResolveAssignmentByTokenAsync(token, allowCompleted: false, cancellationToken);
        var stage = RequireCandidateStage(assignment, stageId);
        EnsureStageEditableByCandidate(assignment, stage);

        var sub = await GetOrCreateSubmissionAsync(assignment, stage, cancellationToken);
        sub.FormDataJson = GlobalOnboardingRuntimeHelpers.SyncDependentEmergencyContacts(request.FormData.GetRawText());
        if (request.CandidateNotes is not null)
            sub.CandidateNotes = request.CandidateNotes.Trim();
        sub.LastSavedAtUtc = DateTime.UtcNow;
        sub.ModifiedDate = DateTime.UtcNow;

        TouchInProgress(assignment, stage);
        await SavePortalChangesAsync(cancellationToken);

        // Reuse the submission we just wrote — avoids an extra remote SQL round-trip on every draft save.
        return await BuildStageDetailDtoAsync(assignment, stage, cancellationToken, knownSubmission: sub);
    }

    public async Task<GobPortalDocumentSubmissionDto> UploadDocumentAsync(
        string token,
        Guid stageId,
        string documentCode,
        string side,
        IFormFile file,
        string? documentNumber,
        DateOnly? issueDate,
        DateOnly? expiryDate,
        CancellationToken cancellationToken = default)
    {
        if (file is null || file.Length == 0)
            throw new InvalidOperationException("Please select a non-empty file to upload.");

        var isPostSubmitCreditReport = GobCreditBureauReportProcessor.IsCreditBureauReportCode(documentCode);
        var (assignment, candidate) = await ResolveAssignmentByTokenAsync(token, allowCompleted: isPostSubmitCreditReport, cancellationToken);
        var stage = RequireCandidateStage(assignment, stageId);
        if (!isPostSubmitCreditReport)
        {
            EnsureStageEditableByCandidate(assignment, stage);
        }
        else if (!stage.IsApplicable)
        {
            throw new InvalidOperationException("Credit verification stage is not applicable for this assignment.");
        }

        var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, stage);
        var docReq = (cfg.Documents ?? []).FirstOrDefault(d =>
            d.Enabled && d.Code.Equals(documentCode.Trim(), StringComparison.OrdinalIgnoreCase));

        if (docReq is null)
            throw new InvalidOperationException($"Document requirement '{documentCode}' is not configured for this stage.");
        if (!docReq.CandidateUpload)
            throw new InvalidOperationException($"Document '{docReq.Name}' is restricted to HR upload only.");

        var maxBytes = Math.Max(1, docReq.MaxSizeMb) * 1024L * 1024L;
        if (file.Length > maxBytes)
            throw new InvalidOperationException($"File exceeds the maximum allowed size of {docReq.MaxSizeMb} MB for '{docReq.Name}'.");

        var ext = Path.GetExtension(file.FileName).TrimStart('.').ToUpperInvariant();
        var allowedFormats = docReq.AllowedFormats is { Count: > 0 } af ? af : ["PDF", "JPG", "JPEG", "PNG"];
        if (!allowedFormats.Any(f => f.Equals(ext, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"Unsupported file format '.{ext}'. Allowed formats: {string.Join(", ", allowedFormats)}.");

        var rawSide = (side ?? string.Empty).Trim();
        // Preserve per-entry sides (e.g. Entry-{uuid}) so Education certificates stay linked to each row.
        var normalizedSide =
            rawSide.StartsWith("Entry-", StringComparison.OrdinalIgnoreCase) ? rawSide
            : rawSide.Equals("Front", StringComparison.OrdinalIgnoreCase) ? "Front"
            : rawSide.Equals("Back", StringComparison.OrdinalIgnoreCase) ? "Back"
            : "Single";

        var storage = await StoreFileAsync(assignment.CompanyId, file, cancellationToken);

        // If multiple files are not allowed for this document/side, soft-delete previous upload for same code+side
        if (!docReq.AllowMultipleFiles)
        {
            var prev = await db.GobCandidateDocumentSubmissions
                .IgnoreQueryFilters()
                .Where(d => d.AssignmentStageId == stage.Id
                    && !d.IsDeleted
                    && d.DocumentCode == docReq.Code
                    && d.Side == normalizedSide)
                .ToListAsync(cancellationToken);
            foreach (var p in prev)
            {
                p.IsDeleted = true;
                p.ModifiedDate = DateTime.UtcNow;
            }
        }

        var row = new GobCandidateDocumentSubmission
        {
            PublicId = Guid.NewGuid(),
            CompanyId = assignment.CompanyId,
            AssignmentId = assignment.Id,
            AssignmentStageId = stage.Id,
            DocumentCode = docReq.Code,
            DocumentName = docReq.Name,
            Side = normalizedSide,
            FileStorageId = storage.Id,
            FileName = storage.FileName,
            ContentType = storage.ContentType ?? "application/octet-stream",
            FileSizeBytes = storage.FileSizeBytes,
            DocumentNumber = string.IsNullOrWhiteSpace(documentNumber) ? null : documentNumber.Trim(),
            IssueDate = issueDate,
            ExpiryDate = expiryDate,
            ReviewStatus = "Uploaded",
            UploadedByHr = false,
            CreatedDate = DateTime.UtcNow,
        };
        db.GobCandidateDocumentSubmissions.Add(row);

        TouchInProgress(assignment, stage);
        WriteCandidateAudit(assignment, candidate, "CandidateDocumentUploaded",
            $"Candidate uploaded '{docReq.Name}' ({normalizedSide}) in stage '{stage.StageNameSnapshot}'.");

        if (isPostSubmitCreditReport || GobCreditBureauReportProcessor.IsCreditBureauReportCode(docReq.Code))
        {
            await ProcessCibilReportUploadAsync(assignment, candidate, stage, storage, cancellationToken);
        }

        await SavePortalChangesAsync(cancellationToken);

        return new GobPortalDocumentSubmissionDto(
            row.PublicId, row.DocumentCode, row.DocumentName, row.Side, row.FileName,
            row.ContentType, row.FileSizeBytes, row.DocumentNumber, row.IssueDate, row.ExpiryDate,
            row.ReviewStatus, row.CorrectionRemarks, row.CreatedDate);
    }

    public async Task<(byte[] Bytes, string ContentType, string FileName)> DownloadDocumentAsync(
        string token,
        Guid stageId,
        Guid docSubmissionId,
        CancellationToken cancellationToken = default)
    {
        var (assignment, _) = await ResolveAssignmentByTokenAsync(token, allowCompleted: true, cancellationToken);
        var stage = RequireCandidateStage(assignment, stageId);

        var doc = await db.GobCandidateDocumentSubmissions
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.PublicId == docSubmissionId && d.AssignmentStageId == stage.Id && d.AssignmentId == assignment.Id && !d.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Document submission not found.");

        var storage = await db.FileStorages
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == doc.FileStorageId && f.CompanyId == assignment.CompanyId, cancellationToken)
            ?? throw new KeyNotFoundException("Stored document file not found.");

        var fullPath = Path.Combine(env.ContentRootPath, storage.LocalRelativePath ?? storage.ObjectKey);
        if (!System.IO.File.Exists(fullPath))
            throw new FileNotFoundException("Stored document file is unavailable on disk.");

        var bytes = await System.IO.File.ReadAllBytesAsync(fullPath, cancellationToken);
        return (bytes, storage.ContentType ?? "application/octet-stream", storage.FileName);
    }

    public async Task DeleteDocumentAsync(
        string token,
        Guid stageId,
        Guid docSubmissionId,
        CancellationToken cancellationToken = default)
    {
        var (assignment, candidate) = await ResolveAssignmentByTokenAsync(token, allowCompleted: false, cancellationToken);
        var stage = RequireCandidateStage(assignment, stageId);
        EnsureStageEditableByCandidate(assignment, stage);

        var doc = await db.GobCandidateDocumentSubmissions
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(d => d.PublicId == docSubmissionId && d.AssignmentStageId == stage.Id && d.AssignmentId == assignment.Id && !d.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Document submission not found.");

        doc.IsDeleted = true;
        doc.ModifiedDate = DateTime.UtcNow;

        WriteCandidateAudit(assignment, candidate, "CandidateDocumentRemoved",
            $"Candidate removed uploaded document '{doc.DocumentName}' ({doc.Side}) from stage '{stage.StageNameSnapshot}'.");

        await SavePortalChangesAsync(cancellationToken);
    }

    public async Task<GobPortalStageValidationDto> ValidateStageAsync(
        string token,
        Guid stageId,
        CancellationToken cancellationToken = default)
    {
        var (assignment, _) = await ResolveAssignmentByTokenAsync(token, allowCompleted: true, cancellationToken);
        var stage = RequireCandidateStage(assignment, stageId);

        if (!stage.IsApplicable)
            return new GobPortalStageValidationDto(true, Array.Empty<string>());

        var sub = await db.GobCandidateStageSubmissions
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.AssignmentStageId == stage.Id, cancellationToken);

        var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, stage);
        var formData = GlobalOnboardingRuntimeHelpers.ParseFormData(sub?.FormDataJson);
        var capState = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub?.CapabilityStateJson);
        var uploadedDocs = await db.GobCandidateDocumentSubmissions
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(d => d.AssignmentStageId == stage.Id && !d.IsDeleted)
            .ToListAsync(cancellationToken);
        var quizAttempts = await LoadQuizAttemptsAsync(stage.Id, cancellationToken);

        var errors = GlobalOnboardingRuntimeHelpers.ValidateCandidateStageSubmission(cfg, formData, capState, uploadedDocs, quizAttempts);
        return new GobPortalStageValidationDto(errors.Count == 0, errors);
    }

    public async Task<(byte[] Bytes, string ContentType, string FileName)> DownloadPhotoAsync(
        string token,
        Guid stageId,
        CancellationToken cancellationToken = default)
    {
        var (assignment, _) = await ResolveAssignmentByTokenAsync(token, allowCompleted: true, cancellationToken);
        var stage = RequireCandidateStage(assignment, stageId);

        var sub = await db.GobCandidateStageSubmissions
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.AssignmentStageId == stage.Id, cancellationToken);

        var capState = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub?.CapabilityStateJson);
        if (capState.Photo?.FileStorageId is null)
            throw new KeyNotFoundException("No profile photo has been uploaded for this stage.");

        var storage = await db.FileStorages
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == capState.Photo.FileStorageId.Value && f.CompanyId == assignment.CompanyId, cancellationToken)
            ?? throw new KeyNotFoundException("Stored photo file not found.");

        var rootPath = Path.GetFullPath(env.ContentRootPath);
        var fullPath = Path.GetFullPath(Path.Combine(rootPath, storage.LocalRelativePath ?? storage.ObjectKey));
        if (!fullPath.StartsWith(rootPath, StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException("Invalid file path.");
        if (!System.IO.File.Exists(fullPath))
            throw new FileNotFoundException("Stored photo file is unavailable on disk.");

        var bytes = await System.IO.File.ReadAllBytesAsync(fullPath, cancellationToken);
        return (bytes, storage.ContentType ?? "image/jpeg", storage.FileName);
    }

    public async Task<GobPortalStageDetailDto> RecordPolicyReadAsync(
        string token,
        Guid stageId,
        RecordGobPolicyReadRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var (assignment, _) = await ResolveAssignmentByTokenAsync(token, allowCompleted: false, cancellationToken);
        var stage = RequireCandidateStage(assignment, stageId);
        EnsureStageEditableByCandidate(assignment, stage);

        var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, stage);
        var polCap = cfg.Capabilities?.Policies;
        if (polCap is not { Enabled: true })
            throw new InvalidOperationException("Policies capability is not enabled on this stage.");

        var policy = (polCap.Policies ?? []).FirstOrDefault(p => p.Id.Equals(request.PolicyId, StringComparison.OrdinalIgnoreCase))
            ?? throw new KeyNotFoundException("Policy item not found in stage snapshot.");

        var sub = await GetOrCreateSubmissionAsync(assignment, stage, cancellationToken);
        var state = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub.CapabilityStateJson);
        var attempts = await LoadQuizAttemptsAsync(stage.Id, cancellationToken);
        var gates = GlobalOnboardingRuntimeHelpers.EvaluateCapabilityGates(cfg, state, attempts);
        if (gates.ActivityGates is not null &&
            gates.ActivityGates.TryGetValue("POLICY", out var polGate) &&
            !polGate.Unlocked)
            throw new InvalidOperationException(polGate.LockReason ?? "Complete prerequisite activities before completing policies.");

        var item = state.Policies.FirstOrDefault(p => p.PolicyId.Equals(policy.Id, StringComparison.OrdinalIgnoreCase));
        if (item is null)
        {
            item = new GobPolicyRuntimeItemState { PolicyId = policy.Id };
            state.Policies.Add(item);
        }

        item.ReadSeconds = Math.Max(item.ReadSeconds, Math.Max(0, request.ReadSeconds));
        if (request.ReadCompleted || item.ReadSeconds >= policy.MinReadSeconds)
            item.ReadCompleted = true;

        sub.CapabilityStateJson = JsonSerializer.Serialize(state, JsonOpts);
        sub.LastSavedAtUtc = DateTime.UtcNow;
        sub.ModifiedDate = DateTime.UtcNow;

        TouchInProgress(assignment, stage);
        await SavePortalChangesAsync(cancellationToken);
        return await BuildStageDetailDtoAsync(assignment, stage, cancellationToken);
    }

    public async Task<GobPortalStageDetailDto> AcknowledgePolicyAsync(
        string token,
        Guid stageId,
        AcknowledgeGobPolicyRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.AcceptedName))
            throw new InvalidOperationException("Please type your full name to acknowledge this policy.");

        var (assignment, candidate) = await ResolveAssignmentByTokenAsync(token, allowCompleted: false, cancellationToken);
        var stage = RequireCandidateStage(assignment, stageId);
        EnsureStageEditableByCandidate(assignment, stage);

        var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, stage);
        var polCap = cfg.Capabilities?.Policies;
        if (polCap is not { Enabled: true })
            throw new InvalidOperationException("Policies capability is not enabled on this stage.");

        var policy = (polCap.Policies ?? []).FirstOrDefault(p => p.Id.Equals(request.PolicyId, StringComparison.OrdinalIgnoreCase))
            ?? throw new KeyNotFoundException("Policy item not found in stage snapshot.");

        var sub = await GetOrCreateSubmissionAsync(assignment, stage, cancellationToken);
        var state = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub.CapabilityStateJson);
        var attempts = await LoadQuizAttemptsAsync(stage.Id, cancellationToken);
        var gates = GlobalOnboardingRuntimeHelpers.EvaluateCapabilityGates(cfg, state, attempts);
        if (gates.ActivityGates is not null &&
            gates.ActivityGates.TryGetValue("POLICY", out var polGate) &&
            !polGate.Unlocked)
            throw new InvalidOperationException(polGate.LockReason ?? "Complete prerequisite activities before completing policies.");

        var item = state.Policies.FirstOrDefault(p => p.PolicyId.Equals(policy.Id, StringComparison.OrdinalIgnoreCase));
        if (item is null)
        {
            item = new GobPolicyRuntimeItemState { PolicyId = policy.Id };
            state.Policies.Add(item);
        }

        if (policy.RequireFullRead && !item.ReadCompleted)
            throw new InvalidOperationException($"Please complete reading '{policy.Title}' before acknowledging it.");

        item.Acknowledged = true;
        item.AcceptedName = request.AcceptedName.Trim();
        item.AcknowledgedAtUtc = DateTime.UtcNow;

        sub.CapabilityStateJson = JsonSerializer.Serialize(state, JsonOpts);
        sub.LastSavedAtUtc = DateTime.UtcNow;
        sub.ModifiedDate = DateTime.UtcNow;

        TouchInProgress(assignment, stage);
        WriteCandidateAudit(assignment, candidate, "PolicyAcknowledged",
            $"Candidate acknowledged policy '{policy.Title}' (v{policy.Version}) in stage '{stage.StageNameSnapshot}'.");

        await SavePortalChangesAsync(cancellationToken);
        return await BuildStageDetailDtoAsync(assignment, stage, cancellationToken);
    }

    public async Task<GobPortalStageDetailDto> RecordVideoProgressAsync(
        string token,
        Guid stageId,
        RecordGobVideoProgressRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var (assignment, candidate) = await ResolveAssignmentByTokenAsync(token, allowCompleted: false, cancellationToken);
        var stage = RequireCandidateStage(assignment, stageId);
        EnsureStageEditableByCandidate(assignment, stage);

        var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, stage);
        var vidCap = cfg.Capabilities?.Videos;
        if (vidCap is not { Enabled: true })
            throw new InvalidOperationException("Videos capability is not enabled on this stage.");

        var video = (vidCap.Videos ?? []).FirstOrDefault(v => v.Id.Equals(request.VideoId, StringComparison.OrdinalIgnoreCase))
            ?? throw new KeyNotFoundException("Video item not found in stage snapshot.");

        var sub = await GetOrCreateSubmissionAsync(assignment, stage, cancellationToken);
        var state = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub.CapabilityStateJson);
        var attempts = await LoadQuizAttemptsAsync(stage.Id, cancellationToken);

        // Authoritative backend prerequisite enforcement: Policies BEFORE Videos!
        var gates = GlobalOnboardingRuntimeHelpers.EvaluateCapabilityGates(cfg, state, attempts);
        if (!gates.VideosUnlocked)
            throw new InvalidOperationException(gates.VideosLockReason ?? "Mandatory policies must be acknowledged before watching videos.");

        var pct = Math.Clamp(request.WatchPercent, 0, 100);
        var item = state.Videos.FirstOrDefault(v => v.VideoId.Equals(video.Id, StringComparison.OrdinalIgnoreCase));
        if (item is null)
        {
            item = new GobVideoRuntimeItemState { VideoId = video.Id };
            state.Videos.Add(item);
        }

        item.WatchedSeconds = Math.Max(item.WatchedSeconds, Math.Max(0, request.WatchedSeconds));
        item.WatchPercent = Math.Max(item.WatchPercent, pct);
        if (item.WatchPercent >= video.MinWatchPercent && !item.Completed)
        {
            item.Completed = true;
            item.CompletedAtUtc = DateTime.UtcNow;
            WriteCandidateAudit(assignment, candidate, "VideoCompleted",
                $"Candidate completed orientation video '{video.Title}' ({item.WatchPercent}%) in stage '{stage.StageNameSnapshot}'.");
        }

        sub.CapabilityStateJson = JsonSerializer.Serialize(state, JsonOpts);
        sub.LastSavedAtUtc = DateTime.UtcNow;
        sub.ModifiedDate = DateTime.UtcNow;

        TouchInProgress(assignment, stage);
        await SavePortalChangesAsync(cancellationToken);
        return await BuildStageDetailDtoAsync(assignment, stage, cancellationToken);
    }

    public async Task<SubmitGobQuizAttemptResponseDto> SubmitQuizAttemptAsync(
        string token,
        Guid stageId,
        SubmitGobQuizAttemptRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var (assignment, candidate) = await ResolveAssignmentByTokenAsync(token, allowCompleted: false, cancellationToken);
        var stage = RequireCandidateStage(assignment, stageId);
        EnsureStageEditableByCandidate(assignment, stage);

        var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, stage);
        var quizCap = cfg.Capabilities?.Quiz;
        if (quizCap is not { Enabled: true })
            throw new InvalidOperationException("Quiz capability is not enabled on this stage.");

        var questions = quizCap.Questions ?? [];
        if (questions.Count == 0)
            throw new InvalidOperationException("No quiz questions are configured in this stage snapshot.");

        var sub = await GetOrCreateSubmissionAsync(assignment, stage, cancellationToken);
        var state = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub.CapabilityStateJson);
        var existingAttempts = await LoadQuizAttemptsAsync(stage.Id, cancellationToken);

        // Authoritative backend prerequisite enforcement: Policies AND Videos BEFORE Quiz!
        var gates = GlobalOnboardingRuntimeHelpers.EvaluateCapabilityGates(cfg, state, existingAttempts);
        if (!gates.QuizUnlocked)
            throw new InvalidOperationException(gates.QuizLockReason ?? "Prerequisites must be completed before attempting the quiz.");

        if (state.QuizOverride?.HrApprovedOverride == true || existingAttempts.Any(a => a.Passed || a.IsHrOverride))
            throw new InvalidOperationException("You have already passed this assessment.");

        var extraGranted = Math.Max(0, state.QuizOverride?.ExtraAttemptsGranted ?? 0);
        var effectiveMaxAttempts = quizCap.MaxAttempts + extraGranted;
        if (existingAttempts.Count >= effectiveMaxAttempts)
            throw new InvalidOperationException($"Maximum quiz attempts ({effectiveMaxAttempts}) exhausted. Please contact HR for review or override.");

        int correct = 0;
        var answers = request.Answers ?? new Dictionary<string, int>();
        foreach (var q in questions)
        {
            if (answers.TryGetValue(q.Id, out var chosen) && chosen == q.CorrectOptionIndex)
                correct++;
        }

        int scorePercent = (int)Math.Round(correct * 100.0 / questions.Count);
        bool passed = scorePercent >= quizCap.PassingScorePercent;
        int attemptNum = existingAttempts.Count + 1;

        var attempt = new GobCandidateQuizAttempt
        {
            PublicId = Guid.NewGuid(),
            CompanyId = assignment.CompanyId,
            AssignmentId = assignment.Id,
            AssignmentStageId = stage.Id,
            AttemptNumber = attemptNum,
            AnswersJson = JsonSerializer.Serialize(answers, JsonOpts),
            CorrectCount = correct,
            TotalQuestions = questions.Count,
            ScorePercent = scorePercent,
            PassingScorePercent = quizCap.PassingScorePercent,
            Passed = passed,
            AttemptedAtUtc = DateTime.UtcNow,
        };
        db.GobCandidateQuizAttempts.Add(attempt);

        TouchInProgress(assignment, stage);
        WriteCandidateAudit(assignment, candidate, passed ? "QuizPassed" : "QuizFailed",
            $"Candidate quiz attempt #{attemptNum} in '{stage.StageNameSnapshot}': {scorePercent}% (pass mark {quizCap.PassingScorePercent}%) — {(passed ? "PASSED" : "FAILED")}.");

        await SavePortalChangesAsync(cancellationToken);

        int remaining = Math.Max(0, effectiveMaxAttempts - attemptNum);
        bool locked = !passed && remaining == 0;
        string msg = passed
            ? $"Congratulations! You passed with {scorePercent}% ({correct}/{questions.Count})."
            : locked
                ? $"Score {scorePercent}% did not meet the {quizCap.PassingScorePercent}% pass mark. No attempts remaining — contact HR."
                : $"Score {scorePercent}% did not meet the {quizCap.PassingScorePercent}% pass mark. {remaining} attempt(s) remaining.";

        return new SubmitGobQuizAttemptResponseDto(
            Attempt: new GobPortalQuizAttemptDto(attempt.PublicId, attempt.AttemptNumber, attempt.CorrectCount, attempt.TotalQuestions, attempt.ScorePercent, attempt.PassingScorePercent, attempt.Passed, attempt.IsHrOverride, attempt.AttemptedAtUtc),
            Passed: passed,
            AttemptsRemaining: remaining,
            IsLocked: locked,
            Message: msg);
    }

    public async Task<GobPortalStageDetailDto> UploadPhotoAsync(
        string token,
        Guid stageId,
        IFormFile file,
        CancellationToken cancellationToken = default)
    {
        if (file is null || file.Length == 0)
            throw new InvalidOperationException("Please provide a valid photo image.");

        var (assignment, candidate) = await ResolveAssignmentByTokenAsync(token, allowCompleted: false, cancellationToken);
        var stage = RequireCandidateStage(assignment, stageId);
        EnsureStageEditableByCandidate(assignment, stage);

        var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, stage);
        var photoCap = cfg.Capabilities?.Photo;
        if (photoCap is not { Enabled: true })
            throw new InvalidOperationException("Photo capability is not enabled on this stage.");

        var ext = Path.GetExtension(file.FileName).TrimStart('.').ToUpperInvariant();
        var allowed = photoCap.AllowedFormats is { Count: > 0 } af ? af : ["JPG", "JPEG", "PNG"];
        if (!allowed.Any(f => f.Equals(ext, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"Unsupported photo format '.{ext}'. Allowed: {string.Join(", ", allowed)}.");

        if (file.Length > Math.Max(1, photoCap.MaxSizeMb) * 1024L * 1024L)
            throw new InvalidOperationException($"Photo exceeds maximum size of {photoCap.MaxSizeMb} MB.");

        var storage = await StoreFileAsync(assignment.CompanyId, file, cancellationToken);

        var sub = await GetOrCreateSubmissionAsync(assignment, stage, cancellationToken);
        var state = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub.CapabilityStateJson);
        state.Photo = new GobPhotoRuntimeState
        {
            Uploaded = true,
            FileStorageId = storage.Id,
            FilePublicId = storage.PublicId,
            FileName = storage.FileName,
            UploadedAtUtc = DateTime.UtcNow,
        };

        sub.CapabilityStateJson = JsonSerializer.Serialize(state, JsonOpts);
        sub.LastSavedAtUtc = DateTime.UtcNow;
        sub.ModifiedDate = DateTime.UtcNow;

        TouchInProgress(assignment, stage);
        TryAutoSubmitCapabilityStage(stage, cfg, state, []);
        WriteCandidateAudit(assignment, candidate, "PhotoUploaded",
            $"Candidate uploaded photograph in stage '{stage.StageNameSnapshot}'.");

        await SavePortalChangesAsync(cancellationToken);
        return await BuildStageDetailDtoAsync(assignment, stage, cancellationToken);
    }

    public async Task<GobPortalStageDetailDto> SubmitESignAsync(
        string token,
        Guid stageId,
        SubmitGobESignRequestDto request,
        string? ipAddress,
        string? userAgent,
        CancellationToken cancellationToken = default)
    {
        if (!request.ConsentConfirmed)
            throw new InvalidOperationException("You must confirm electronic signature consent before signing.");
        if (string.IsNullOrWhiteSpace(request.SignerName))
            throw new InvalidOperationException("Please type your full legal name to sign.");

        var (assignment, candidate) = await ResolveAssignmentByTokenAsync(token, allowCompleted: false, cancellationToken);
        var stage = RequireCandidateStage(assignment, stageId);
        EnsureStageEditableByCandidate(assignment, stage);

        var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, stage);
        if (cfg.Capabilities?.ESign is not { Enabled: true })
            throw new InvalidOperationException("eSign capability is not enabled on this stage.");

        var sub = await GetOrCreateSubmissionAsync(assignment, stage, cancellationToken);
        var state = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub.CapabilityStateJson);
        state.ESign = new GobESignRuntimeState
        {
            Signed = true,
            SignerName = request.SignerName.Trim(),
            SignatureData = request.SignatureData,
            IpAddress = ipAddress,
            UserAgent = userAgent is { Length: > 240 } ? userAgent[..240] : userAgent,
            SignedAtUtc = DateTime.UtcNow,
        };

        sub.CapabilityStateJson = JsonSerializer.Serialize(state, JsonOpts);
        sub.LastSavedAtUtc = DateTime.UtcNow;
        sub.ModifiedDate = DateTime.UtcNow;

        TouchInProgress(assignment, stage);
        TryAutoSubmitCapabilityStage(stage, cfg, state, []);
        WriteCandidateAudit(assignment, candidate, "ESignCompleted",
            $"Candidate completed eSign for '{cfg.Capabilities.ESign.DocumentTitle}' in stage '{stage.StageNameSnapshot}'.");

        await SavePortalChangesAsync(cancellationToken);
        return await BuildStageDetailDtoAsync(assignment, stage, cancellationToken);
    }

    public async Task<GobPortalStageDetailDto> SubmitAcknowledgementAsync(
        string token,
        Guid stageId,
        SubmitGobAcknowledgementRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var (assignment, candidate) = await ResolveAssignmentByTokenAsync(token, allowCompleted: false, cancellationToken);
        var stage = RequireCandidateStage(assignment, stageId);
        EnsureStageEditableByCandidate(assignment, stage);

        var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, stage);
        var ackCap = cfg.Capabilities?.Acknowledgement;
        if (ackCap is not { Enabled: true })
            throw new InvalidOperationException("Acknowledgement capability is not enabled on this stage.");

        if (ackCap.RequireCheckbox && !request.CheckboxConfirmed)
            throw new InvalidOperationException("Please check the acknowledgement confirmation box.");
        if (ackCap.RequireTypedName && string.IsNullOrWhiteSpace(request.TypedName))
            throw new InvalidOperationException("Please type your full name to confirm acknowledgement.");

        var sub = await GetOrCreateSubmissionAsync(assignment, stage, cancellationToken);
        var state = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub.CapabilityStateJson);
        state.Acknowledgement = new GobAcknowledgementRuntimeState
        {
            Acknowledged = true,
            TypedName = request.TypedName?.Trim(),
            CheckedItems = request.CheckedItems ?? [],
            AcknowledgedAtUtc = DateTime.UtcNow,
        };

        sub.CapabilityStateJson = JsonSerializer.Serialize(state, JsonOpts);
        sub.LastSavedAtUtc = DateTime.UtcNow;
        sub.ModifiedDate = DateTime.UtcNow;

        TouchInProgress(assignment, stage);
        TryAutoSubmitCapabilityStage(stage, cfg, state, []);
        WriteCandidateAudit(assignment, candidate, "StageAcknowledged",
            $"Candidate completed acknowledgement in stage '{stage.StageNameSnapshot}'.");

        await SavePortalChangesAsync(cancellationToken);
        return await BuildStageDetailDtoAsync(assignment, stage, cancellationToken);
    }

    public async Task<GobPortalStageDetailDto> RecordVerificationConsentAsync(
        string token,
        Guid stageId,
        RecordGobVerificationConsentRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var (assignment, candidate) = await ResolveAssignmentByTokenAsync(token, allowCompleted: false, cancellationToken);
        var stage = RequireCandidateStage(assignment, stageId);
        EnsureStageEditableByCandidate(assignment, stage);

        var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, stage);
        if (cfg.Capabilities?.Verification is not { Enabled: true })
            throw new InvalidOperationException("Verification capability is not enabled on this stage.");

        var sub = await GetOrCreateSubmissionAsync(assignment, stage, cancellationToken);
        var state = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub.CapabilityStateJson);
        state.Verification ??= new GobVerificationRuntimeState();
        state.Verification.ConsentGiven = request.ConsentGiven;
        state.Verification.ConsentAtUtc = request.ConsentGiven ? DateTime.UtcNow : null;

        sub.CapabilityStateJson = JsonSerializer.Serialize(state, JsonOpts);
        sub.LastSavedAtUtc = DateTime.UtcNow;
        sub.ModifiedDate = DateTime.UtcNow;

        TouchInProgress(assignment, stage);
        WriteCandidateAudit(assignment, candidate, "VerificationConsentRecorded",
            $"Candidate recorded verification consent ({request.ConsentGiven}) in stage '{stage.StageNameSnapshot}'.");

        await SavePortalChangesAsync(cancellationToken);
        return await BuildStageDetailDtoAsync(assignment, stage, cancellationToken);
    }

    public async Task<GobPortalStageDetailDto> CompleteTaskAsync(
        string token,
        Guid stageId,
        string taskId,
        CompleteGobCandidateTaskRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var (assignment, candidate) = await ResolveAssignmentByTokenAsync(token, allowCompleted: false, cancellationToken);
        var stage = RequireCandidateStage(assignment, stageId);
        EnsureStageEditableByCandidate(assignment, stage);

        var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, stage);
        var task = (cfg.Capabilities?.Tasks?.Tasks ?? []).FirstOrDefault(t =>
            t.Id.Equals(taskId, StringComparison.OrdinalIgnoreCase) && t.CandidateVisible)
            ?? throw new KeyNotFoundException("Candidate-visible task not found in this stage.");

        var sub = await GetOrCreateSubmissionAsync(assignment, stage, cancellationToken);
        var state = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub.CapabilityStateJson);
        var item = state.Tasks.FirstOrDefault(t => t.TaskId.Equals(task.Id, StringComparison.OrdinalIgnoreCase));
        if (item is null)
        {
            item = new GobTaskRuntimeItemState { TaskId = task.Id };
            state.Tasks.Add(item);
        }
        item.Status = "Completed";
        item.EvidenceNotes = request.EvidenceNotes?.Trim();
        item.CompletedByName = $"{candidate.FirstName} {candidate.LastName}".Trim();
        item.CompletedAtUtc = DateTime.UtcNow;

        sub.CapabilityStateJson = JsonSerializer.Serialize(state, JsonOpts);
        sub.LastSavedAtUtc = DateTime.UtcNow;
        sub.ModifiedDate = DateTime.UtcNow;

        TouchInProgress(assignment, stage);
        await SavePortalChangesAsync(cancellationToken);
        return await BuildStageDetailDtoAsync(assignment, stage, cancellationToken);
    }

    public async Task<GobPortalStageDetailDto> CompleteCustomActivityAsync(
        string token,
        Guid stageId,
        CompleteGobCustomActivityRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var (assignment, _) = await ResolveAssignmentByTokenAsync(token, allowCompleted: false, cancellationToken);
        var stage = RequireCandidateStage(assignment, stageId);
        EnsureStageEditableByCandidate(assignment, stage);

        var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, stage);
        if (cfg.Capabilities?.CustomActivity is not { Enabled: true })
            throw new InvalidOperationException("Custom Activity capability is not enabled on this stage.");

        var sub = await GetOrCreateSubmissionAsync(assignment, stage, cancellationToken);
        var state = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub.CapabilityStateJson);
        state.CustomActivity = new GobCustomActivityRuntimeState
        {
            Confirmed = request.Confirmed,
            Notes = request.Notes?.Trim(),
            ConfirmedAtUtc = request.Confirmed ? DateTime.UtcNow : null,
        };

        sub.CapabilityStateJson = JsonSerializer.Serialize(state, JsonOpts);
        sub.LastSavedAtUtc = DateTime.UtcNow;
        sub.ModifiedDate = DateTime.UtcNow;

        TouchInProgress(assignment, stage);
        await SavePortalChangesAsync(cancellationToken);
        return await BuildStageDetailDtoAsync(assignment, stage, cancellationToken);
    }

    public async Task<GobPortalStageDetailDto> SubmitStageAsync(
        string token,
        Guid stageId,
        SubmitGobPortalStageRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var (assignment, candidate) = await ResolveAssignmentByTokenAsync(token, allowCompleted: false, cancellationToken);
        var stage = RequireCandidateStage(assignment, stageId);
        EnsureStageEditableByCandidate(assignment, stage);

        var sub = await GetOrCreateSubmissionAsync(assignment, stage, cancellationToken);
        if (request.FormData.HasValue && request.FormData.Value.ValueKind == JsonValueKind.Object)
            sub.FormDataJson = GlobalOnboardingRuntimeHelpers.SyncDependentEmergencyContacts(request.FormData.Value.GetRawText());
        if (request.CandidateNotes is not null)
            sub.CandidateNotes = request.CandidateNotes.Trim();

        var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, stage);
        var formData = GlobalOnboardingRuntimeHelpers.ParseFormData(sub.FormDataJson);
        var capState = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub.CapabilityStateJson);
        var uploadedDocs = await db.GobCandidateDocumentSubmissions
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(d => d.AssignmentStageId == stage.Id && !d.IsDeleted)
            .ToListAsync(cancellationToken);
        var quizAttempts = await LoadQuizAttemptsAsync(stage.Id, cancellationToken);

        var errors = GlobalOnboardingRuntimeHelpers.ValidateCandidateStageSubmission(cfg, formData, capState, uploadedDocs, quizAttempts);
        if (errors.Count > 0)
            throw new InvalidOperationException(string.Join(" ", errors));

        var now = DateTime.UtcNow;
        bool requiresHrReview = cfg.CompletionCriteria?.RequireHrReview ?? cfg.Basic?.RequireHrReview ?? true;
        bool requiresApproval = cfg.Approvals?.ApprovalRequired == true || cfg.CompletionCriteria?.RequireApprovalGate == true;

        sub.SubmissionVersion += 1;
        sub.LastSavedAtUtc = now;
        sub.LastSubmittedAtUtc = now;
        sub.CorrectionRemarks = null;
        sub.ModifiedDate = now;

        stage.SubmittedAtUtc = now;
        stage.CorrectionRemarks = null;
        stage.ModifiedDate = now;
        if (stage.StartedAtUtc is null) stage.StartedAtUtc = now;

        if (!requiresHrReview && !requiresApproval)
        {
            stage.StageStatus = "Completed";
            stage.CompletedAtUtc = now;
            sub.ReviewStatus = "Approved";
        }
        else
        {
            stage.StageStatus = "Submitted";
            sub.ReviewStatus = "PendingReview";
        }

        TouchInProgress(assignment, stage);
        WriteCandidateAudit(assignment, candidate, "StageSubmitted",
            $"Candidate submitted stage '{stage.StageNameSnapshot}' (v{sub.SubmissionVersion}) → {stage.StageStatus}.");

        await SavePortalChangesAsync(cancellationToken);
        return await BuildStageDetailDtoAsync(assignment, stage, cancellationToken);
    }

    public async Task<GobPortalSessionDto> FinalSubmitAsync(
        string token,
        GobPortalFinalSubmitRequestDto request,
        CancellationToken cancellationToken = default)
    {
        // Skip pack-stage sync here: session load already healed the assignment.
        // allowCompleted: true so already-submitted packages can return the success session.
        var (assignment, candidate) = await ResolveAssignmentByTokenAsync(
            token, allowCompleted: true, cancellationToken, syncPackStages: false);

        if (IsPackageSubmitted(assignment) || await HasFinalOnboardingSubmittedAsync(assignment, cancellationToken))
        {
            var healed = false;
            if (!IsPackageSubmitted(assignment))
            {
                assignment.InvitationStatus = "PackageSubmitted";
                healed = true;
            }
            if (!assignment.AssignmentStatus.Equals("Submitted", StringComparison.OrdinalIgnoreCase)
                && !assignment.AssignmentStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase))
            {
                assignment.AssignmentStatus = "Submitted";
                healed = true;
            }
            if (healed)
            {
                assignment.ModifiedDate = DateTime.UtcNow;
                await SavePortalChangesAsync(cancellationToken);
            }
            return BuildLightweightPortalSession(assignment, candidate, hasFinalSubmitted: true);
        }

        if (!request.DeclarationConfirmed)
            throw new InvalidOperationException("Please confirm the final onboarding declaration before submitting.");

        var now = DateTime.UtcNow;

        // Hide Induction from candidate path before blocker checks (HR-only).
        foreach (var induction in assignment.Stages.Where(s =>
            s.StageCode.Equals("INDUCTION", StringComparison.OrdinalIgnoreCase)))
        {
            if (induction.CandidateVisible || induction.IsMandatory)
            {
                induction.CandidateVisible = false;
                induction.IsMandatory = false;
                induction.ModifiedDate = now;
            }
        }

        // Heal capability-complete stages still stuck InProgress (e.g. eSign signed, stage not submitted).
        await HealCapabilityCompletedStagesAsync(assignment, cancellationToken);

        var blockers = ComputeFinalSubmitBlockers(assignment);
        if (blockers.Count > 0)
            throw new InvalidOperationException($"Cannot complete final submission: {string.Join(" ", blockers)}");

        // Auto-complete final/ack stages and any remaining in-progress candidate stages so HR Review
        // progress + checklist treat the package as submitted (not stuck on InProgress).
        foreach (var st in assignment.Stages.Where(s =>
            s.IsApplicable && s.CandidateVisible &&
            !IsStageSubmittedOrDone(s) &&
            (IsPackageFinalStage(s)
             || s.StageStatus.Equals("InProgress", StringComparison.OrdinalIgnoreCase))))
        {
            st.StageStatus = "Submitted";
            st.SubmittedAtUtc ??= now;
            st.ModifiedDate = now;
        }

        // Candidate package submitted for HR review (CIBIL / approve still happen after this).
        assignment.AssignmentStatus = "Submitted";
        assignment.InvitationStatus = "PackageSubmitted";

        // Ensure candidate has at least 14 days to upload post-submit CIBIL / AECB report
        var cibilStage = assignment.Stages.FirstOrDefault(s =>
            s.IsApplicable && GobCreditBureauReportProcessor.IsCreditVerificationStage(s.StageCode));
        if (cibilStage is not null)
        {
            var minCibilExpiry = now.AddDays(14);
            if (!assignment.InvitationExpiresAtUtc.HasValue || assignment.InvitationExpiresAtUtc.Value < minCibilExpiry)
                assignment.InvitationExpiresAtUtc = minCibilExpiry;
        }
        assignment.ModifiedDate = now;

        WriteCandidateAudit(assignment, candidate, "FinalOnboardingSubmitted",
            $"Candidate submitted final onboarding package '{assignment.PackNameSnapshot}' v{assignment.PackVersionNumber}.");

        var previousTimeout = db.Database.GetCommandTimeout();
        db.Database.SetCommandTimeout(120);
        try
        {
            await SavePortalChangesAsync(cancellationToken);
        }
        finally
        {
            db.Database.SetCommandTimeout(previousTimeout);
        }

        try
        {
            await TrySendPostSubmitEmailsAsync(assignment, candidate, token, cibilStage is not null, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Post-submit emails failed after final submit for assignment {AssignmentId}.", assignment.PublicId);
        }

        // Fast response — full BuildSessionDtoAsync was timing out (>90s) on remote SQL after save.
        return BuildLightweightPortalSession(assignment, candidate, hasFinalSubmitted: true);
    }

    private async Task TrySendPostSubmitEmailsAsync(
        GobCandidateAssignment assignment,
        Candidate candidate,
        string rawToken,
        bool hasCibilStage,
        CancellationToken cancellationToken)
    {
        if (!emailSender.IsConfigured) return;

        var candidateFullName = $"{candidate.FirstName} {candidate.LastName}".Trim();
        var publicUrl = (configuration["App:PublicUrl"] ?? configuration["Frontend:BaseUrl"] ?? "http://localhost:5173").TrimEnd('/');
        var portalUrl = $"{publicUrl}/global-onboarding/portal/{Uri.EscapeDataString(rawToken)}";

        // 1. Candidate confirmation + 14-day CIBIL upload link (India V1 flow)
        if (!string.IsNullOrWhiteSpace(candidate.Email))
        {
            try
            {
                var cibilNote = hasCibilStage
                    ? "<p><strong>Next Step (India Pre-Hire):</strong> Please upload your official CIBIL Credit Report (PDF) within 14 days using the same secure portal link below.</p>"
                    : string.Empty;
                var body = $@"<div style=""font-family:'Segoe UI',Arial,sans-serif;max-width:620px;margin:0 auto;padding:24px;color:#111;"">
                    <h2 style=""margin:0 0 12px;color:#b89227;"">Onboarding Submission Received</h2>
                    <p>Dear {System.Net.WebUtility.HtmlEncode(candidateFullName)},</p>
                    <p>Thank you for completing and submitting your onboarding package (<strong>{System.Net.WebUtility.HtmlEncode(assignment.PackNameSnapshot)}</strong>). Our HR &amp; Verification teams will review your submission shortly.</p>
                    {cibilNote}
                    <p style=""margin:20px 0;""><a href=""{portalUrl}"" style=""display:inline-block;padding:10px 18px;background:#b89227;color:#111;text-decoration:none;border-radius:6px;font-weight:600;"">Open Candidate Onboarding Portal</a></p>
                </div>";
                await emailSender.SendAsync(candidate.Email, $"Onboarding Submitted – {assignment.PackNameSnapshot}", body, cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Post-submit candidate email failed for assignment {AssignmentId}.", assignment.PublicId);
            }
        }

        // 2. Internal Compliance / BGV team alert emails if configured
        var internalRecipients = new[]
        {
            ("Compliance / CIBIL", configuration["GlobalOnboarding:ComplianceEmail"] ?? configuration["Onboarding:ComplianceEmail"]),
            ("BGV", configuration["GlobalOnboarding:BgvEmail"] ?? configuration["Onboarding:BgvEmail"]),
        };
        foreach (var (teamLabel, recipient) in internalRecipients)
        {
            if (string.IsNullOrWhiteSpace(recipient)) continue;
            try
            {
                var reviewUrl = $"{publicUrl}/global-onboarding/assignments/{assignment.PublicId}/review";
                var body = $@"<div style=""font-family:'Segoe UI',Arial,sans-serif;max-width:620px;margin:0 auto;padding:24px;color:#111;"">
                    <h2 style=""margin:0 0 12px;color:#b89227;"">{teamLabel} Verification Ready</h2>
                    <p>Candidate <strong>{System.Net.WebUtility.HtmlEncode(candidateFullName)}</strong> ({System.Net.WebUtility.HtmlEncode(candidate.Email)}) has submitted their {System.Net.WebUtility.HtmlEncode(assignment.CountryName)} onboarding package.</p>
                    <p>Pack: {System.Net.WebUtility.HtmlEncode(assignment.PackNameSnapshot)} v{assignment.PackVersionNumber}</p>
                    <p style=""margin:20px 0;""><a href=""{reviewUrl}"" style=""display:inline-block;padding:10px 18px;background:#111;color:#f5c542;text-decoration:none;border-radius:6px;font-weight:600;"">Open HR Review Workspace</a></p>
                </div>";
                await emailSender.SendAsync(recipient.Trim(), $"[{teamLabel}] Candidate Onboarding Ready – {candidateFullName}", body, cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Post-submit {Team} alert email failed for assignment {AssignmentId}.", teamLabel, assignment.PublicId);
            }
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    // INTERNAL HELPERS
    // ═══════════════════════════════════════════════════════════════════════

    private async Task<(GobCandidateAssignment Assignment, Candidate Candidate)> ResolveAssignmentByTokenAsync(
        string token,
        bool allowCompleted,
        CancellationToken cancellationToken,
        // Default OFF: pack sync hits remote SQL hard and bumps assignment VersionNo.
        // Only GetSession should sync so draft/upload/submit stay fast and concurrency-safe.
        bool syncPackStages = false)
    {
        if (string.IsNullOrWhiteSpace(token))
            throw new UnauthorizedAccessException("Invitation token is required.");

        var hash = GlobalOnboardingRuntimeHelpers.HashToken(token);
        var assignment = await db.GobCandidateAssignments
            .IgnoreQueryFilters()
            .Include(a => a.Stages)
            .FirstOrDefaultAsync(a => a.InvitationTokenHash == hash && !a.IsDeleted, cancellationToken)
            ?? throw new UnauthorizedAccessException("Invalid or unrecognized Global Onboarding invitation link.");

        if (assignment.AssignmentStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException("This onboarding assignment has been cancelled.");

        if (assignment.InvitationExpiresAtUtc.HasValue && assignment.InvitationExpiresAtUtc.Value < DateTime.UtcNow
            && !assignment.AssignmentStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException("This onboarding invitation link has expired. Please contact HR to extend your link.");

        if (!allowCompleted)
        {
            if (assignment.AssignmentStatus.Equals("OnHold", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Your onboarding is currently on hold. Please contact HR.");
            if (assignment.AssignmentStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase)
                || assignment.AssignmentStatus.Equals("Submitted", StringComparison.OrdinalIgnoreCase)
                || IsPackageSubmitted(assignment))
                throw new InvalidOperationException("This onboarding package has already been submitted for HR review.");
        }

        var candidate = await db.Candidates
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == assignment.CandidateId && c.CompanyId == assignment.CompanyId && !c.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Candidate profile associated with this invitation could not be found.");

        // Keep assignment stages aligned with live pack config:
        // - hide HR-only / disabled stages from the portal
        // - add newly enabled stages (e.g. Photo Capture / eSign) to in-flight assignments
        // Only session bootstrap should sync — write paths must stay lean on remote SQL.
        if (syncPackStages)
            await SyncAssignmentStagesFromPackAsync(assignment, cancellationToken);

        return (assignment, candidate);
    }

    /// <summary>
    /// Remote UAT SQL + assignment rowversion: retry once when a concurrent portal
    /// draft/upload/session-sync wins the VersionNo race.
    /// </summary>
    private async Task SavePortalChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return;
        }
        catch (DbUpdateConcurrencyException ex)
        {
            logger.LogWarning(ex, "Portal SaveChanges concurrency conflict — reloading assignment and retrying once.");
            foreach (var entry in db.ChangeTracker.Entries<GobCandidateAssignment>())
                await entry.ReloadAsync(cancellationToken);

            // Drop stale assignment-only mutations; stage/doc/submission edits remain tracked.
            foreach (var entry in db.ChangeTracker.Entries<GobCandidateAssignment>())
            {
                if (entry.State == EntityState.Modified)
                    entry.State = EntityState.Unchanged;
            }

            await db.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>
    /// Reconciles assignment stages from the live configuration pack.
    /// Snapshots previously froze stages at assign-time, so enabling Photo/eSign later
    /// (or turning Candidate Visible off for Compliance/BGV) did not affect existing portals.
    /// </summary>
    private async Task SyncAssignmentStagesFromPackAsync(
        GobCandidateAssignment assignment,
        CancellationToken cancellationToken)
    {
        var packStages = await db.GobConfigurationStages
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => s.ConfigurationId == assignment.ConfigurationId && !s.IsDeleted)
            .OrderBy(s => s.SortOrder)
            .ToListAsync(cancellationToken);

        if (packStages.Count == 0) return;

        var byCode = packStages
            .GroupBy(s => s.StageCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var existingByCode = assignment.Stages
            .GroupBy(s => s.StageCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var candidateContext = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["Country"] = assignment.CountryCode,
            ["CountryName"] = assignment.CountryName,
            ["Legal Entity"] = assignment.LegalEntityName,
            ["Department"] = assignment.DepartmentName,
            ["Employee Type"] = assignment.EmployeeType,
            ["Employment Type"] = assignment.EmployeeType,
            ["Job Role"] = assignment.JobRole,
            ["Work Location"] = assignment.WorkLocation,
        };

        var now = DateTime.UtcNow;
        var dirty = false;

        // 1) Update visibility / metadata on stages already on the assignment.
        foreach (var stage in assignment.Stages)
        {
            if (!byCode.TryGetValue(stage.StageCode, out var packStage)) continue;

            // Induction is HR-only: never block candidate final submit / journey.
            var isInduction = stage.StageCode.Equals("INDUCTION", StringComparison.OrdinalIgnoreCase);
            var isCibil = GobCreditBureauReportProcessor.IsCreditVerificationStage(stage.StageCode)
                && assignment.CountryCode.Equals("IN", StringComparison.OrdinalIgnoreCase);
            var shouldBeVisible = !isInduction && packStage.IsEnabled && packStage.CandidateVisible;
            if (stage.CandidateVisible != shouldBeVisible)
            {
                stage.CandidateVisible = shouldBeVisible;
                dirty = true;
            }

            // When CIBIL becomes candidate-facing, refresh snapshot so portal gets CandidateEditable + mandatory report.
            if (isCibil
                && shouldBeVisible
                && !string.IsNullOrWhiteSpace(packStage.ConfigJson)
                && packStage.ConfigJson.Trim() != "{}"
                && !string.Equals(stage.StageSnapshotJson, packStage.ConfigJson, StringComparison.Ordinal))
            {
                var snapshotMissingCandidateEdit =
                    string.IsNullOrWhiteSpace(stage.StageSnapshotJson)
                    || stage.StageSnapshotJson.IndexOf("\"candidateEditable\":true", StringComparison.OrdinalIgnoreCase) < 0;
                if (snapshotMissingCandidateEdit
                    || stage.StageSnapshotJson!.IndexOf("CIBIL_REPORT", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    stage.StageSnapshotJson = packStage.ConfigJson;
                    dirty = true;
                }
            }

            if (!string.Equals(stage.StageNameSnapshot, packStage.Name, StringComparison.Ordinal))
            {
                stage.StageNameSnapshot = packStage.Name;
                dirty = true;
            }

            if (!string.Equals(stage.StageOwner, packStage.StageOwner, StringComparison.Ordinal))
            {
                stage.StageOwner = packStage.StageOwner;
                dirty = true;
            }

            var shouldBeMandatory = isInduction ? false : packStage.IsMandatory;
            if (stage.IsMandatory != shouldBeMandatory)
            {
                stage.IsMandatory = shouldBeMandatory;
                dirty = true;
            }

            if (!string.Equals(stage.IconKey, packStage.IconKey, StringComparison.OrdinalIgnoreCase))
            {
                stage.IconKey = packStage.IconKey;
                dirty = true;
            }

            // Keep Candidate Registration form tabs in sync with the live pack so Education /
            // Experience sections added to registration appear for already-assigned candidates.
            if (stage.StageCode.Equals("CANDIDATE_REGISTRATION", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(packStage.ConfigJson)
                && packStage.ConfigJson.Trim() != "{}"
                && !string.Equals(stage.StageSnapshotJson, packStage.ConfigJson, StringComparison.Ordinal))
            {
                var snapshotMissingEducation =
                    string.IsNullOrWhiteSpace(stage.StageSnapshotJson)
                    || stage.StageSnapshotJson.IndexOf("\"education\"", StringComparison.OrdinalIgnoreCase) < 0;
                var packHasEducation =
                    packStage.ConfigJson.IndexOf("\"education\"", StringComparison.OrdinalIgnoreCase) >= 0;
                var snapshotHasExperienceStatus =
                    !string.IsNullOrWhiteSpace(stage.StageSnapshotJson)
                    && stage.StageSnapshotJson.IndexOf("experience_status", StringComparison.OrdinalIgnoreCase) >= 0;
                var packDroppedExperienceStatus =
                    packStage.ConfigJson.IndexOf("experience_status", StringComparison.OrdinalIgnoreCase) < 0;
                if ((snapshotMissingEducation && packHasEducation)
                    || (snapshotHasExperienceStatus && packDroppedExperienceStatus))
                {
                    stage.StageSnapshotJson = packStage.ConfigJson;
                    dirty = true;
                }
            }

            if (dirty)
                stage.ModifiedDate = now;
        }

        // 2) Add enabled pack stages that were never snapshotted onto this assignment
        //    (common when Photo Capture / eSign were enabled after the pack was assigned).
        foreach (var packStage in packStages.Where(s => s.IsEnabled))
        {
            if (existingByCode.ContainsKey(packStage.StageCode)) continue;

            var stageSnapshotJson = string.IsNullOrWhiteSpace(packStage.ConfigJson) || packStage.ConfigJson.Trim() == "{}"
                ? GlobalOnboardingStarterData.SerializeStarterConfig(
                    assignment.CountryCode, packStage.StageCode, packStage.Instructions)
                : packStage.ConfigJson;

            var parsedCfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(
                assignment.CountryCode,
                new GobCandidateAssignmentStage
                {
                    StageCode = packStage.StageCode,
                    StageSnapshotJson = stageSnapshotJson,
                });
            var hasConditions = packStage.IsConditional || (parsedCfg.Conditions?.Rules is { Count: > 0 });
            var isApplicable = !hasConditions
                || GlobalOnboardingRuntimeHelpers.EvaluateConditions(parsedCfg.Conditions, candidateContext);

            var added = new GobCandidateAssignmentStage
            {
                PublicId = Guid.NewGuid(),
                CompanyId = assignment.CompanyId,
                AssignmentId = assignment.Id,
                StageCode = packStage.StageCode,
                StageNameSnapshot = packStage.Name,
                StageType = packStage.StageType,
                IconKey = packStage.IconKey,
                StageOrder = packStage.SortOrder,
                IsApplicable = isApplicable,
                IsMandatory = packStage.IsMandatory,
                IsConditional = packStage.IsConditional,
                CandidateVisible = packStage.CandidateVisible,
                ConditionSummary = packStage.ConditionSummary,
                StageOwner = packStage.StageOwner,
                StageStatus = isApplicable ? "Pending" : "NotApplicable",
                StageSnapshotJson = stageSnapshotJson,
                CreatedDate = now,
            };
            assignment.Stages.Add(added);
            existingByCode[packStage.StageCode] = added;
            dirty = true;
        }

        // 3) Collapse duplicate stage-code rows (e.g. two Induction shells with same SortOrder).
        foreach (var group in assignment.Stages
            .GroupBy(s => s.StageCode, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1))
        {
            var keep = group.OrderBy(s => s.Id).First();
            foreach (var dup in group.Where(s => s.Id != keep.Id))
            {
                if (dup.IsApplicable
                    || dup.IsMandatory
                    || dup.CandidateVisible
                    || !dup.StageStatus.Equals("NotApplicable", StringComparison.OrdinalIgnoreCase))
                {
                    dup.IsApplicable = false;
                    dup.IsMandatory = false;
                    dup.CandidateVisible = false;
                    dup.StageStatus = "NotApplicable";
                    dup.ModifiedDate = now;
                    dirty = true;
                }
            }
            existingByCode[keep.StageCode] = keep;
        }

        // 4) Heal Induction Kit form snapshot + visibility for packs that carry Induction forms.
        foreach (var induction in assignment.Stages.Where(s =>
            s.StageCode.Equals("INDUCTION", StringComparison.OrdinalIgnoreCase)))
        {
            if (!byCode.TryGetValue(induction.StageCode, out var packInduction))
                continue;

            var snapshotMissingForms =
                string.IsNullOrWhiteSpace(induction.StageSnapshotJson)
                || induction.StageSnapshotJson.Trim() == "{}"
                || induction.StageSnapshotJson.IndexOf("\"formFields\"", StringComparison.OrdinalIgnoreCase) < 0
                || induction.StageSnapshotJson.IndexOf("POST_APPLIED_FOR", StringComparison.OrdinalIgnoreCase) < 0;
            // Strip legacy "HR Confirmation (Internal)" — convert fields live on HR Review convert panel.
            var snapshotHasHrConfirmation =
                !string.IsNullOrWhiteSpace(induction.StageSnapshotJson)
                && (induction.StageSnapshotJson.IndexOf("hr_confirmation", StringComparison.OrdinalIgnoreCase) >= 0
                    || induction.StageSnapshotJson.IndexOf("HR_CONFIRMED_JOINING_DATE", StringComparison.OrdinalIgnoreCase) >= 0
                    || induction.StageSnapshotJson.IndexOf("HR Confirmation (Internal)", StringComparison.OrdinalIgnoreCase) >= 0);
            if (snapshotMissingForms || snapshotHasHrConfirmation)
            {
                induction.StageSnapshotJson = GlobalOnboardingStarterData.SerializeStarterConfig(
                    assignment.CountryCode, induction.StageCode, packInduction.Instructions, induction.StageType);
                dirty = true;
            }

            // Induction Kit is candidate-facing once forms are present.
            if (!induction.CandidateVisible || !induction.IsApplicable)
            {
                induction.CandidateVisible = true;
                induction.IsApplicable = true;
                if (induction.StageStatus.Equals("NotApplicable", StringComparison.OrdinalIgnoreCase))
                    induction.StageStatus = "Pending";
                dirty = true;
            }

            if (dirty)
                induction.ModifiedDate = now;
        }

        // 5) Re-align stage order with current pack SortOrder so Photo/eSign land in the right place.
        //    Prefer Experience (EMPLOYMENT) before Education in the candidate journey.
        var orderedCodes = PreferEmploymentBeforeEducation(packStages.Select(s => s.StageCode).ToList());
        var order = 1;
        foreach (var code in orderedCodes)
        {
            if (!existingByCode.TryGetValue(code, out var stage)) continue;
            if (!stage.IsApplicable) continue;
            if (stage.StageOrder != order)
            {
                stage.StageOrder = order;
                stage.ModifiedDate = now;
                dirty = true;
            }
            order++;
        }

        foreach (var orphan in assignment.Stages
            .Where(s => s.IsApplicable && !byCode.ContainsKey(s.StageCode))
            .OrderBy(s => s.StageOrder))
        {
            if (orphan.StageOrder != order)
            {
                orphan.StageOrder = order;
                orphan.ModifiedDate = now;
                dirty = true;
            }
            order++;
        }

        if (dirty)
            await SavePortalChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Candidate journey preference: Experience (EMPLOYMENT) before Education when both are present.
    /// </summary>
    private static List<string> PreferEmploymentBeforeEducation(IReadOnlyList<string> codes)
    {
        var list = codes.ToList();
        var empIdx = list.FindIndex(c => c.Equals("EMPLOYMENT", StringComparison.OrdinalIgnoreCase));
        var eduIdx = list.FindIndex(c => c.Equals("EDUCATION", StringComparison.OrdinalIgnoreCase));
        if (empIdx < 0 || eduIdx < 0 || empIdx < eduIdx)
            return list;

        (list[eduIdx], list[empIdx]) = (list[empIdx], list[eduIdx]);
        return list;
    }

    private static GobCandidateAssignmentStage RequireCandidateStage(GobCandidateAssignment assignment, Guid stageId)
    {
        var stage = assignment.Stages.FirstOrDefault(s => s.PublicId == stageId && s.IsApplicable)
            ?? throw new KeyNotFoundException("Onboarding stage was not found in your assigned pack.");

        return stage;
    }

    private static (bool IsLocked, string? LockReason) ComputeStageLock(
        GobCandidateAssignment assignment,
        GobCandidateAssignmentStage stage)
    {
        var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, stage);
        var mode = cfg.Dependencies?.ExecutionMode ?? "Sequential";
        if (mode.Equals("StartImmediately", StringComparison.OrdinalIgnoreCase) ||
            mode.Equals("Parallel", StringComparison.OrdinalIgnoreCase))
            return (false, null);

        // Sequential candidate-visible dependency check: previous mandatory candidate-visible stage must be Submitted/Completed/Approved
        var prevMandatory = assignment.Stages
            .Where(s => s.IsApplicable && s.CandidateVisible && s.IsMandatory && s.StageOrder < stage.StageOrder)
            .OrderByDescending(s => s.StageOrder)
            .FirstOrDefault();

        if (prevMandatory is not null && !IsStageSubmittedOrDone(prevMandatory))
            return (true, $"Complete and submit '{prevMandatory.StageNameSnapshot}' first.");

        return (false, null);
    }

    private static bool IsStageSubmittedOrDone(GobCandidateAssignmentStage st) =>
        st.IsExceptionApproved ||
        st.StageStatus.Equals("Submitted", StringComparison.OrdinalIgnoreCase) ||
        st.StageStatus.Equals("UnderReview", StringComparison.OrdinalIgnoreCase) ||
        st.StageStatus.Equals("Resubmitted", StringComparison.OrdinalIgnoreCase) ||
        st.StageStatus.Equals("Approved", StringComparison.OrdinalIgnoreCase) ||
        st.StageStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase) ||
        st.StageStatus.Equals("Exception", StringComparison.OrdinalIgnoreCase);

    private static void EnsureStageEditableByCandidate(GobCandidateAssignment assignment, GobCandidateAssignmentStage stage)
    {
        if (!stage.IsApplicable)
            throw new InvalidOperationException("This stage is marked Not Applicable for your onboarding journey.");

        if (!stage.CandidateVisible)
            throw new InvalidOperationException(
                "This stage is handled by HR (Compliance / Credit / BGV / Ops) and is not editable in the candidate portal.");

        var (locked, reason) = ComputeStageLock(assignment, stage);
        if (locked)
            throw new InvalidOperationException(reason ?? "This stage is currently locked until prerequisites are completed.");

        if (stage.StageStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase) ||
            stage.StageStatus.Equals("Approved", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("This stage has already been approved and locked.");
    }

    private static bool IsPackageFinalStage(GobCandidateAssignmentStage st)
    {
        var code = st.StageCode ?? string.Empty;
        var type = st.StageType ?? string.Empty;
        var name = st.StageNameSnapshot ?? string.Empty;
        return code.Contains("FINAL", StringComparison.OrdinalIgnoreCase)
            || code.Contains("ACKNOWLEDG", StringComparison.OrdinalIgnoreCase)
            || type.Equals("Review", StringComparison.OrdinalIgnoreCase)
            || type.Contains("Final Checklist", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Acknowledgement", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsPackageSubmitted(GobCandidateAssignment assignment) =>
        assignment.InvitationStatus.Equals("PackageSubmitted", StringComparison.OrdinalIgnoreCase);

    private async Task<bool> HasFinalOnboardingSubmittedAsync(
        GobCandidateAssignment assignment,
        CancellationToken cancellationToken)
    {
        if (IsPackageSubmitted(assignment))
            return true;

        var assignmentIdToken = assignment.PublicId.ToString();
        // Bounded lookback — full-table Contains on DetailsJson was too slow on remote UAT.
        var since = DateTime.UtcNow.AddDays(-120);
        return await db.GobAuditLogs
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(l =>
                l.CompanyId == assignment.CompanyId &&
                l.Action == "FinalOnboardingSubmitted" &&
                l.CreatedDate >= since &&
                l.DetailsJson != null)
            .OrderByDescending(l => l.CreatedDate)
            .Take(50)
            .AnyAsync(l => l.DetailsJson!.Contains(assignmentIdToken), cancellationToken);
    }

    /// <summary>
    /// Minimal portal session for final-submit success — avoids heavy audit/submission queries
    /// that were timing out after SaveChanges on remote SQL.
    /// </summary>
    private static GobPortalSessionDto BuildLightweightPortalSession(
        GobCandidateAssignment assignment,
        Candidate candidate,
        bool hasFinalSubmitted)
    {
        var candidateVisible = assignment.Stages
            .Where(s => s.CandidateVisible)
            .OrderBy(s => s.StageOrder)
            .ToList();

        int applicable = 0, done = 0, cCompleted = 0, cInProgress = 0, cPending = 0, cCorrection = 0, cLocked = 0, cNa = 0;
        var summaries = new List<GobPortalStageSummaryDto>();

        foreach (var st in candidateVisible)
        {
            if (!st.IsApplicable)
            {
                cNa++;
                summaries.Add(new GobPortalStageSummaryDto(
                    st.PublicId, st.StageCode, st.StageNameSnapshot, null, st.StageType, st.IconKey,
                    st.StageOrder, false, st.IsMandatory, "NotApplicable", false, null, null, 0,
                    null, null, null));
                continue;
            }

            applicable++;
            var isDone = IsStageSubmittedOrDone(st);
            if (isDone) { done++; cCompleted++; }
            else if (st.StageStatus.Equals("CorrectionRequired", StringComparison.OrdinalIgnoreCase)) cCorrection++;
            else if (st.StageStatus.Equals("InProgress", StringComparison.OrdinalIgnoreCase)) cInProgress++;
            else cPending++;

            summaries.Add(new GobPortalStageSummaryDto(
                st.PublicId, st.StageCode, st.StageNameSnapshot, null, st.StageType, st.IconKey,
                st.StageOrder, true, st.IsMandatory, st.StageStatus, false, null, st.CorrectionRemarks, 0,
                null, st.SubmittedAtUtc, st.CompletedAtUtc));
        }

        int pct = applicable == 0 ? 0 : (int)Math.Round(done * 100.0 / applicable);
        var cibilStage = assignment.Stages.FirstOrDefault(s =>
            s.IsApplicable && GobCreditBureauReportProcessor.IsCreditVerificationStage(s.StageCode));

        return new GobPortalSessionDto(
            assignment.PublicId,
            $"{candidate.FirstName} {candidate.LastName}".Trim(),
            candidate.Email,
            assignment.JobRole,
            assignment.DepartmentName,
            assignment.LegalEntityName,
            assignment.WorkLocation ?? assignment.CountryName,
            assignment.PackNameSnapshot,
            assignment.PackCodeSnapshot,
            assignment.PackVersionNumber,
            assignment.CountryCode,
            assignment.CountryName,
            assignment.AssignmentStatus,
            assignment.EffectiveFromDate,
            assignment.InvitationExpiresAtUtc,
            pct,
            done,
            applicable,
            null,
            false,
            new GobPortalStatusBreakdownDto(cCompleted, cInProgress, cPending, cCorrection, cLocked, cNa),
            null,
            null,
            null,
            Array.Empty<GobPortalRecentUpdateDto>(),
            !hasFinalSubmitted,
            Array.Empty<string>(),
            summaries,
            CibilStageId: cibilStage?.PublicId,
            // Banner is only a fallback when CIBIL stays HR-only; candidate-visible CIBIL uses the journey stage.
            CibilUploadAvailable: cibilStage is not null && hasFinalSubmitted && !cibilStage.CandidateVisible,
            CibilReportUploaded: false,
            HasFinalSubmitted: hasFinalSubmitted);
    }

    private static List<string> ComputeFinalSubmitBlockers(GobCandidateAssignment assignment)
    {
        var blockers = new List<string>();
        foreach (var st in assignment.Stages
            .Where(s => s.IsApplicable && s.CandidateVisible && s.IsMandatory)
            .OrderBy(s => s.StageOrder))
        {
            if (IsPackageFinalStage(st)) continue;
            if (st.StageCode.Equals("INDUCTION", StringComparison.OrdinalIgnoreCase)) continue;

            if (!IsStageSubmittedOrDone(st))
                blockers.Add($"Mandatory stage '{st.StageNameSnapshot}' is still {st.StageStatus}.");
        }
        return blockers;
    }

    private async Task<GobPortalSessionDto> BuildSessionDtoAsync(
        GobCandidateAssignment assignment,
        Candidate candidate,
        CancellationToken cancellationToken)
    {
        // Candidate portal must only surface CandidateVisible stages.
        // HR-only stages (CIBIL / Compliance / BGV / IT / Admin) are reviewed in HR workspace — matching V1.
        var candidateVisibleStages = assignment.Stages
            .Where(s => s.CandidateVisible)
            .OrderBy(s => s.StageOrder)
            .ToList();

        var stageIds = candidateVisibleStages.Select(s => s.Id).ToList();
        var submissionsByStage = await db.GobCandidateStageSubmissions
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => stageIds.Contains(s.AssignmentStageId))
            .ToDictionaryAsync(s => s.AssignmentStageId, cancellationToken);

        var companyName = await db.Companies
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => c.Id == assignment.CompanyId)
            .Select(c => c.Name)
            .FirstOrDefaultAsync(cancellationToken);

        var assignmentIdToken = assignment.PublicId.ToString();
        var recentLogs = await db.GobAuditLogs
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(l => l.CompanyId == assignment.CompanyId &&
                        l.DetailsJson != null && l.DetailsJson.Contains(assignmentIdToken) &&
                        (l.Action == "StageSubmitted" || l.Action == "StageDraftSaved" ||
                         l.Action == "CandidateDocumentUploaded" || l.Action == "PolicyAcknowledged" ||
                         l.Action == "QuizAttemptSubmitted" || l.Action == "PhotoUploaded" ||
                         l.Action == "ESignCompleted" || l.Action == "FinalOnboardingSubmitted" ||
                         l.Action == "HrStageApproved" || l.Action == "HrCorrectionRequested" ||
                         l.Action == "PackAssigned"))
            .OrderByDescending(l => l.CreatedDate)
            .Take(6)
            .ToListAsync(cancellationToken);

        var summaries = new List<GobPortalStageSummaryDto>();
        int applicableCount = 0;
        int doneCount = 0;
        int cCompleted = 0, cInProgress = 0, cPending = 0, cCorrection = 0, cLocked = 0, cNotApplicable = 0;

        Guid? photoStageId = null;
        bool hasProfilePhoto = false;
        GobPortalStageSummaryDto? nextStage = null;

        foreach (var st in candidateVisibleStages)
        {
            var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, st);
            var stageDesc = cfg.Instructions?.BeforeStage ?? cfg.Instructions?.DuringStage;
            submissionsByStage.TryGetValue(st.Id, out var sub);

            if (cfg.Capabilities?.Photo?.Enabled == true && st.IsApplicable)
            {
                photoStageId ??= st.PublicId;
                var capState = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub?.CapabilityStateJson);
                if (capState.Photo?.Uploaded == true)
                {
                    photoStageId = st.PublicId;
                    hasProfilePhoto = true;
                }
            }

            if (!st.IsApplicable)
            {
                cNotApplicable++;
                summaries.Add(new GobPortalStageSummaryDto(
                    st.PublicId,
                    st.StageCode,
                    st.StageNameSnapshot,
                    stageDesc,
                    st.StageType,
                    st.IconKey,
                    st.StageOrder,
                    false,
                    st.IsMandatory,
                    "NotApplicable",
                    false,
                    null,
                    null,
                    0,
                    sub?.LastSavedAtUtc,
                    null,
                    null));
                continue;
            }

            applicableCount++;
            var (isLocked, lockReason) = ComputeStageLock(assignment, st);
            bool isDone = IsStageSubmittedOrDone(st);
            if (isDone) doneCount++;

            if (isDone) cCompleted++;
            else if (st.StageStatus.Equals("CorrectionRequired", StringComparison.OrdinalIgnoreCase)) cCorrection++;
            else if (isLocked) cLocked++;
            else if (st.StageStatus.Equals("InProgress", StringComparison.OrdinalIgnoreCase)) cInProgress++;
            else cPending++;

            var summary = new GobPortalStageSummaryDto(
                st.PublicId,
                st.StageCode,
                st.StageNameSnapshot,
                stageDesc,
                st.StageType,
                st.IconKey,
                st.StageOrder,
                true,
                st.IsMandatory,
                st.StageStatus,
                isLocked,
                lockReason,
                st.CorrectionRemarks,
                GlobalOnboardingRuntimeHelpers.CountEnabledCapabilities(cfg.Capabilities, candidateOnly: true),
                sub?.LastSavedAtUtc,
                st.SubmittedAtUtc,
                st.CompletedAtUtc);

            summaries.Add(summary);

            if (nextStage is null && !isDone && !isLocked)
                nextStage = summary;
        }

        // Next up prefers the next pending stage AFTER the first in-progress stage if one exists, else first actionable
        var firstInProgress = summaries.FirstOrDefault(s => s.IsApplicable && s.StageStatus.Equals("InProgress", StringComparison.OrdinalIgnoreCase));
        var nextUp = firstInProgress is not null
            ? summaries.FirstOrDefault(s => s.IsApplicable && s.StageOrder > firstInProgress.StageOrder && !s.IsLocked &&
                !s.StageStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase) &&
                !s.StageStatus.Equals("Approved", StringComparison.OrdinalIgnoreCase) &&
                !s.StageStatus.Equals("Submitted", StringComparison.OrdinalIgnoreCase))
              ?? nextStage
            : nextStage;

        int pct = applicableCount == 0 ? 0 : (int)Math.Round(doneCount * 100.0 / applicableCount);

        var recentUpdates = new List<GobPortalRecentUpdateDto>();
        foreach (var log in recentLogs)
        {
            var statusTag = log.Action switch
            {
                "HrStageApproved" or "StageSubmitted" or "FinalOnboardingSubmitted" => "Completed",
                "HrCorrectionRequested" => "CorrectionRequired",
                _ => "InProgress",
            };
            recentUpdates.Add(new GobPortalRecentUpdateDto(
                log.Action.Replace("Hr", "HR ").Replace("Candidate", ""),
                log.Summary,
                statusTag,
                log.CreatedDate));
        }
        if (recentUpdates.Count == 0)
        {
            foreach (var st in summaries.Where(s => s.IsApplicable && (s.CompletedAtUtc.HasValue || s.SubmittedAtUtc.HasValue || s.LastSavedAtUtc.HasValue))
                .OrderByDescending(s => s.CompletedAtUtc ?? s.SubmittedAtUtc ?? s.LastSavedAtUtc)
                .Take(4))
            {
                var ts = st.CompletedAtUtc ?? st.SubmittedAtUtc ?? st.LastSavedAtUtc ?? DateTime.UtcNow;
                recentUpdates.Add(new GobPortalRecentUpdateDto(
                    st.StageName,
                    st.CompletedAtUtc.HasValue ? "Completed" : st.SubmittedAtUtc.HasValue ? "Submitted for review" : "In progress · Draft saved",
                    st.StageStatus,
                    ts));
            }
        }

        var blockers = ComputeFinalSubmitBlockers(assignment);
        var hasFinalSubmitted = await HasFinalOnboardingSubmittedAsync(assignment, cancellationToken);

        // Post-submit / pre-hire CIBIL (India) or AECB (UAE) report upload info
        var cibilStage = assignment.Stages.FirstOrDefault(s =>
            s.IsApplicable && GobCreditBureauReportProcessor.IsCreditVerificationStage(s.StageCode));
        bool cibilReportUploaded = false;
        if (cibilStage is not null)
        {
            var uploadedCodes = await db.GobCandidateDocumentSubmissions
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(d => d.AssignmentStageId == cibilStage.Id && !d.IsDeleted)
                .Select(d => d.DocumentCode)
                .ToListAsync(cancellationToken);
            cibilReportUploaded = uploadedCodes.Any(GobCreditBureauReportProcessor.IsCreditBureauReportCode);
        }

        return new GobPortalSessionDto(
            assignment.PublicId,
            $"{candidate.FirstName} {candidate.LastName}".Trim(),
            candidate.Email,
            assignment.JobRole,
            assignment.DepartmentName,
            companyName ?? assignment.LegalEntityName,
            assignment.WorkLocation ?? assignment.CountryName,
            assignment.PackNameSnapshot,
            assignment.PackCodeSnapshot,
            assignment.PackVersionNumber,
            assignment.CountryCode,
            assignment.CountryName,
            assignment.AssignmentStatus,
            assignment.EffectiveFromDate,
            assignment.InvitationExpiresAtUtc,
            pct,
            doneCount,
            applicableCount,
            photoStageId,
            hasProfilePhoto,
            new GobPortalStatusBreakdownDto(cCompleted, cInProgress, cPending, cCorrection, cLocked, cNotApplicable),
            nextUp?.StageId,
            nextUp?.StageName,
            nextUp?.Description,
            recentUpdates,
            !hasFinalSubmitted && blockers.Count == 0,
            blockers,
            summaries,
            CibilStageId: cibilStage?.PublicId,
            // Banner is only a fallback when CIBIL stays HR-only; candidate-visible CIBIL uses the journey stage.
            CibilUploadAvailable: cibilStage is not null && hasFinalSubmitted && !cibilStage.CandidateVisible,
            CibilReportUploaded: cibilReportUploaded,
            HasFinalSubmitted: hasFinalSubmitted);
    }

    private async Task<GobPortalStageDetailDto> BuildStageDetailDtoAsync(
        GobCandidateAssignment assignment,
        GobCandidateAssignmentStage stage,
        CancellationToken cancellationToken,
        GobCandidateStageSubmission? knownSubmission = null)
    {
        var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, stage);
        var (isLocked, lockReason) = ComputeStageLock(assignment, stage);

        var sub = knownSubmission ?? await db.GobCandidateStageSubmissions
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.AssignmentStageId == stage.Id, cancellationToken);

        var needsDocuments = (cfg.Documents ?? []).Any(d => d.Enabled && d.CandidateUpload)
            || cfg.Capabilities?.Photo?.Enabled == true
            || cfg.Capabilities?.ESign?.Enabled == true;
        var docs = needsDocuments
            ? await db.GobCandidateDocumentSubmissions
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(d => d.AssignmentStageId == stage.Id && !d.IsDeleted)
                .OrderByDescending(d => d.CreatedDate)
                .ToListAsync(cancellationToken)
            : [];

        var quizEnabled = cfg.Capabilities?.Quiz is { Enabled: true };
        var attempts = quizEnabled
            ? await LoadQuizAttemptsAsync(stage.Id, cancellationToken)
            : [];
        var capState = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub?.CapabilityStateJson);
        var gates = GlobalOnboardingRuntimeHelpers.EvaluateCapabilityGates(cfg, capState, attempts);

        GobPortalQuizStateDto? quizDto = null;
        if (cfg.Capabilities?.Quiz is { Enabled: true } quizCap)
        {
            var extraGranted = Math.Max(0, capState.QuizOverride?.ExtraAttemptsGranted ?? 0);
            var hrOverrideApproved = capState.QuizOverride?.HrApprovedOverride == true;
            var effectiveMax = quizCap.MaxAttempts + extraGranted;
            var passed = hrOverrideApproved || attempts.Any(a => a.Passed || a.IsHrOverride);
            var remaining = Math.Max(0, effectiveMax - attempts.Count);
            var quizLocked = !gates.QuizUnlocked || (!passed && remaining == 0);
            var quizLockReason = !gates.QuizUnlocked
                ? gates.QuizLockReason
                : (!passed && remaining == 0 ? "Maximum quiz attempts exhausted. Contact HR for review or override." : null);

            quizDto = new GobPortalQuizStateDto(
                Enabled: true,
                Required: quizCap.Required,
                Title: quizCap.Title,
                Description: quizCap.Description,
                PassingScorePercent: quizCap.PassingScorePercent,
                MaxAttempts: effectiveMax,
                AttemptsUsed: attempts.Count,
                AttemptsRemaining: remaining,
                Passed: passed,
                IsLocked: quizLocked,
                LockReason: quizLockReason,
                Questions: (quizCap.Questions ?? [])
                    .Select(q => new GobPortalQuizQuestionDto(q.Id, q.Prompt, q.Options))
                    .ToList(),
                Attempts: attempts.Select(a => new GobPortalQuizAttemptDto(
                    a.PublicId, a.AttemptNumber, a.CorrectCount, a.TotalQuestions, a.ScorePercent,
                    a.PassingScorePercent, a.Passed, a.IsHrOverride, a.AttemptedAtUtc)).ToList(),
                ExtraAttemptsGranted: extraGranted,
                HrApprovedOverride: hrOverrideApproved);
        }

        var formData = GlobalOnboardingRuntimeHelpers.ParseFormData(sub?.FormDataJson);
        if (stage.StageCode.Equals("INDUCTION", StringComparison.OrdinalIgnoreCase)
            || (cfg.FormFields ?? []).Any(f => !string.IsNullOrWhiteSpace(f.AutofillFromStageCode)))
        {
            formData = await ApplyRegistrationAutofillAsync(assignment, cfg, formData, cancellationToken);
        }

        var (candidateSections, candidateFields) = GlobalOnboardingRuntimeHelpers.FilterFormForCandidatePortal(cfg);
        formData = GlobalOnboardingRuntimeHelpers.StripHrOnlyFormDataKeys(formData);

        // Note: InternalHrNotes are NEVER exposed in GobPortalStageDetailDto!
        return new GobPortalStageDetailDto(
            StageId: stage.PublicId,
            StageCode: stage.StageCode,
            StageName: stage.StageNameSnapshot,
            StageType: stage.StageType,
            IconKey: stage.IconKey,
            StageOrder: stage.StageOrder,
            IsMandatory: stage.IsMandatory,
            StageStatus: stage.StageStatus,
            IsLocked: isLocked,
            LockReason: lockReason,
            CorrectionRemarks: stage.CorrectionRemarks ?? sub?.CorrectionRemarks,
            InstructionsBefore: cfg.Instructions?.BeforeStage,
            InstructionsDuring: cfg.Instructions?.DuringStage,
            InstructionsAfter: cfg.Instructions?.AfterSubmission,
            UploadInstructions: cfg.Instructions?.UploadInstructions,
            FormSections: candidateSections,
            FormFields: candidateFields,
            DocumentRequirements: (cfg.Documents ?? []).Where(d => d.Enabled && d.CandidateUpload).OrderBy(d => d.SortOrder).ToList(),
            SanitizedCapabilities: GlobalOnboardingRuntimeHelpers.SanitizeCapabilitiesForCandidate(cfg.Capabilities),
            FormData: formData,
            CapabilityState: capState,
            Quiz: quizDto,
            Gates: gates,
            UploadedDocuments: docs.Select(d => new GobPortalDocumentSubmissionDto(
                d.PublicId, d.DocumentCode, d.DocumentName, d.Side, d.FileName,
                d.ContentType, d.FileSizeBytes, d.DocumentNumber, d.IssueDate, d.ExpiryDate,
                d.ReviewStatus, d.CorrectionRemarks, d.CreatedDate)).ToList(),
            LastSavedAtUtc: sub?.LastSavedAtUtc,
            LastSubmittedAtUtc: sub?.LastSubmittedAtUtc,
            Activities: GlobalOnboardingRuntimeHelpers.ResolveStageActivities(stage.StageCode, stage.StageType, cfg, candidateOnly: true));
    }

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

    private async Task<List<GobCandidateQuizAttempt>> LoadQuizAttemptsAsync(long stageId, CancellationToken cancellationToken) =>
        await db.GobCandidateQuizAttempts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => a.AssignmentStageId == stageId)
            .OrderBy(a => a.AttemptNumber)
            .ToListAsync(cancellationToken);

    private async Task<JsonElement> ApplyRegistrationAutofillAsync(
        GobCandidateAssignment assignment,
        GobStructuredStageConfigDto cfg,
        JsonElement currentForm,
        CancellationToken cancellationToken)
    {
        var sourceStages = assignment.Stages
            .Where(s =>
                s.StageCode.Equals("CANDIDATE_REGISTRATION", StringComparison.OrdinalIgnoreCase)
                || s.StageCode.Equals("IDENTITY_DOCUMENTS", StringComparison.OrdinalIgnoreCase))
            .OrderBy(s => s.StageCode.Equals("CANDIDATE_REGISTRATION", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ToList();
        if (sourceStages.Count == 0)
            return currentForm;

        var sourceIds = sourceStages.Select(s => s.Id).ToList();
        var sourceSubs = await db.GobCandidateStageSubmissions
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => sourceIds.Contains(s.AssignmentStageId))
            .ToListAsync(cancellationToken);

        var merged = currentForm;
        // Registration first, then Identity overlays ID numbers.
        foreach (var st in sourceStages)
        {
            var sub = sourceSubs.FirstOrDefault(s => s.AssignmentStageId == st.Id);
            if (sub is null || string.IsNullOrWhiteSpace(sub.FormDataJson)) continue;
            var sourceForm = GlobalOnboardingRuntimeHelpers.ParseFormData(sub.FormDataJson);
            merged = GlobalOnboardingRuntimeHelpers.MergeAutofillFormData(
                merged,
                sourceForm,
                cfg.FormFields,
                cfg.FormSectionConfigs);
        }

        // Prefill role fields from assignment snapshot when empty.
        if (merged.ValueKind == JsonValueKind.Object)
        {
            var dict = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in merged.EnumerateObject())
                dict[p.Name] = p.Value.Clone();

            void PutIfEmpty(string code, string? value)
            {
                if (string.IsNullOrWhiteSpace(value)) return;
                if (dict.TryGetValue(code, out var cur)
                    && cur.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(cur.GetString()))
                    return;
                if (dict.ContainsKey(code)
                    && dict[code].ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null or JsonValueKind.String))
                    return;
                dict[code] = JsonSerializer.SerializeToElement(value);
            }

            PutIfEmpty("POST_APPLIED_FOR", assignment.JobRole);
            PutIfEmpty("JOINING_DESIGNATION", assignment.JobRole);
            PutIfEmpty("ID_CARD_DESIGNATION", assignment.JobRole);
            PutIfEmpty("DIVISION", assignment.DepartmentName);
            PutIfEmpty("ID_CARD_DIVISION", assignment.DepartmentName);
            if (assignment.EffectiveFromDate is DateOnly doj)
                PutIfEmpty("JOINING_DATE", doj.ToString("yyyy-MM-dd"));

            merged = JsonSerializer.SerializeToElement(dict);
        }

        return merged;
    }

    private static void TouchInProgress(GobCandidateAssignment assignment, GobCandidateAssignmentStage stage)
    {
        var now = DateTime.UtcNow;
        // Only mutate assignment when values actually change. Unconditionally setting
        // ModifiedDate dirties VersionNo and causes DbUpdateConcurrencyException when
        // draft autosave races upload/submit on remote SQL.
        if (assignment.StartedAtUtc is null) assignment.StartedAtUtc = now;
        if (assignment.AssignmentStatus is "Assigned" or "InvitationSent"
            && !assignment.InvitationStatus.Equals("PackageSubmitted", StringComparison.OrdinalIgnoreCase))
        {
            assignment.AssignmentStatus = "InProgress";
            assignment.ModifiedDate = now;
        }

        if (stage.StartedAtUtc is null) stage.StartedAtUtc = now;
        if (stage.StageStatus is "Pending")
            stage.StageStatus = "InProgress";
        stage.ModifiedDate = now;
    }

    /// <summary>
    /// Capability-primary stages (Photo / eSign / Acknowledgement) used to stay InProgress after
    /// the candidate finished the capability, which blocked Final Submit. Mark Submitted when
    /// required capabilities are complete and the stage has no mandatory candidate form/docs.
    /// </summary>
    private static bool TryAutoSubmitCapabilityStage(
        GobCandidateAssignmentStage stage,
        GobStructuredStageConfigDto cfg,
        GobStageCapabilityRuntimeState state,
        IReadOnlyList<GobCandidateQuizAttempt> quizAttempts)
    {
        if (IsStageSubmittedOrDone(stage))
            return false;

        var hasRequiredForms = (cfg.FormFields ?? []).Any(f =>
            f.Enabled && f.Required && !f.ReadOnly && f.CandidateEditable);
        var hasRequiredDocs = (cfg.Documents ?? []).Any(d =>
            d.Enabled && d.CandidateUpload && d.Mandatory);
        if (hasRequiredForms || hasRequiredDocs)
            return false;

        var caps = cfg.Capabilities;
        // Photo / eSign / Acknowledgement stages often omit Required=true; Enabled is enough.
        bool anyCap =
            caps?.Policies is { Enabled: true, Required: true }
            || caps?.Videos is { Enabled: true, Required: true }
            || caps?.Quiz is { Enabled: true, Required: true }
            || caps?.Acknowledgement is { Enabled: true }
            || caps?.ESign is { Enabled: true }
            || caps?.Photo is { Enabled: true };
        if (!anyCap)
            return false;

        var gates = GlobalOnboardingRuntimeHelpers.EvaluateCapabilityGates(cfg, state, quizAttempts);
        if (caps?.Policies is { Enabled: true, Required: true } && !gates.PoliciesComplete) return false;
        if (caps?.Videos is { Enabled: true, Required: true } && !gates.VideosComplete) return false;
        if (caps?.Quiz is { Enabled: true, Required: true } && !gates.QuizComplete) return false;
        if (caps?.Acknowledgement is { Enabled: true } && !gates.AcknowledgementComplete) return false;
        if (caps?.ESign is { Enabled: true } && !gates.ESignComplete) return false;
        if (caps?.Photo is { Enabled: true } && !gates.PhotoComplete) return false;

        var now = DateTime.UtcNow;
        stage.StageStatus = "Submitted";
        stage.SubmittedAtUtc ??= now;
        stage.ModifiedDate = now;
        return true;
    }

    /// <summary>
    /// Persist auto-submit for stages already capability-complete but still InProgress
    /// (common for eSign before this heal existed).
    /// </summary>
    private async Task HealCapabilityCompletedStagesAsync(
        GobCandidateAssignment assignment,
        CancellationToken cancellationToken)
    {
        var stuck = assignment.Stages
            .Where(s =>
                s.IsApplicable
                && s.CandidateVisible
                && !IsStageSubmittedOrDone(s)
                && (s.StageStatus.Equals("InProgress", StringComparison.OrdinalIgnoreCase)
                    || s.StageStatus.Equals("Pending", StringComparison.OrdinalIgnoreCase)))
            .ToList();
        if (stuck.Count == 0) return;

        var stageIds = stuck.Select(s => s.Id).ToList();
        var submissions = await db.GobCandidateStageSubmissions
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => stageIds.Contains(s.AssignmentStageId))
            .ToDictionaryAsync(s => s.AssignmentStageId, cancellationToken);

        var dirty = false;
        foreach (var stage in stuck)
        {
            if (!submissions.TryGetValue(stage.Id, out var sub)) continue;
            var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, stage);
            var state = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub.CapabilityStateJson);
            var quizAttempts = cfg.Capabilities?.Quiz is { Enabled: true }
                ? await LoadQuizAttemptsAsync(stage.Id, cancellationToken)
                : [];
            if (TryAutoSubmitCapabilityStage(stage, cfg, state, quizAttempts))
                dirty = true;
        }

        if (dirty)
            await SavePortalChangesAsync(cancellationToken);
    }

    private async Task ProcessCibilReportUploadAsync(
        GobCandidateAssignment assignment,
        Candidate candidate,
        GobCandidateAssignmentStage stage,
        FileStorage storage,
        CancellationToken cancellationToken)
    {
        var cfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(assignment.CountryCode, stage);
        var sub = await GetOrCreateSubmissionAsync(assignment, stage, cancellationToken);
        var state = GlobalOnboardingRuntimeHelpers.ParseCapabilityState(sub.CapabilityStateJson);

        var relative = storage.LocalRelativePath ?? storage.ObjectKey ?? string.Empty;
        var fullPath = Path.Combine(env.ContentRootPath, relative.Replace('/', Path.DirectorySeparatorChar));
        var candidateName = $"{candidate.FirstName} {candidate.LastName}".Trim();
        var extraction = await GobCreditBureauReportProcessor.ExtractFromFileAsync(
            fullPath, storage.FileName, candidateName, logger, cancellationToken);

        var now = DateTime.UtcNow;
        GobCreditBureauReportProcessor.ApplyToCapabilityState(
            state, cfg.Capabilities?.Verification, extraction, now);
        var item = CibilVerificationProcessor.EnsurePrimaryCheck(
            state.Verification!, cfg.Capabilities?.Verification);

        sub.CapabilityStateJson = GobCreditBureauReportProcessor.SerializeCapabilityState(state);
        sub.ModifiedDate = now;
        stage.ModifiedDate = now;
        if (stage.StageStatus == "Pending")
        {
            stage.StageStatus = "InProgress";
            stage.StartedAtUtc ??= now;
        }

        var bureauLabel = assignment.CountryCode.Equals("AE", StringComparison.OrdinalIgnoreCase) ? "AECB" : "CIBIL";
        WriteCandidateAudit(assignment, candidate, "CibilReportUploaded",
            $"Candidate uploaded {bureauLabel} report. Extraction={extraction.ExtractionStatus}; Eligibility={item.EligibilityStatus}; Score={item.ScoreOrValue ?? "n/a"}.");

        var engine = cfg.Capabilities?.Verification?.CibilRuleEngine;
        if (engine?.RecruiterNotificationEnabled != false && !item.RecruiterNotified)
        {
            await TryNotifyRecruiterCibilAsync(assignment, candidate, item, cancellationToken);
            item.RecruiterNotified = true;
            CibilVerificationProcessor.SyncSummary(state.Verification!, item);
            sub.CapabilityStateJson = GobCreditBureauReportProcessor.SerializeCapabilityState(state);
        }
    }

    private async Task TryNotifyRecruiterCibilAsync(
        GobCandidateAssignment assignment,
        Candidate candidate,
        GobVerificationCheckResultState item,
        CancellationToken cancellationToken)
    {
        if (!emailSender.IsConfigured) return;
        try
        {
            var to = configuration["GlobalOnboarding:ComplianceEmail"]
                ?? configuration["Onboarding:ComplianceEmail"];
            if (assignment.AssignedByUserId is long uid)
            {
                var ownerEmail = await db.Users.IgnoreQueryFilters().AsNoTracking()
                    .Where(u => u.Id == uid && !u.IsDeleted)
                    .Select(u => u.Email)
                    .FirstOrDefaultAsync(cancellationToken);
                if (!string.IsNullOrWhiteSpace(ownerEmail)) to = ownerEmail;
            }
            if (string.IsNullOrWhiteSpace(to)) return;

            var publicUrl = (configuration["App:PublicUrl"] ?? configuration["Frontend:BaseUrl"] ?? "http://localhost:5175").TrimEnd('/');
            var reviewUrl = $"{publicUrl}/global-onboarding/assignments/{assignment.PublicId}/review";
            var eligibility = item.EligibilityStatus ?? "Pending";
            var subject = item.ExtractionStatus is "ExtractionFailed" or "ManualVerificationRequired" or "ReportInvalid"
                ? $"CIBIL Report Uploaded – Manual Verification Required – {candidate.FirstName} {candidate.LastName}"
                : $"CIBIL Report Uploaded – {candidate.FirstName} {candidate.LastName} – {eligibility}";
            var resultLine = eligibility switch
            {
                "Clear" => "CIBIL Result: CLEAR",
                "ReviewRequired" => "CIBIL Result: REVIEW REQUIRED – MD Exception Required",
                _ => "CIBIL Result: MANUAL VERIFICATION REQUIRED",
            };
            var html = $@"<div style=""font-family:'Segoe UI',Arial,sans-serif;max-width:640px;margin:0 auto;padding:24px;color:#111;"">
                <h2 style=""margin:0 0 12px;color:#b89227;"">{System.Net.WebUtility.HtmlEncode(subject)}</h2>
                <p><strong>{System.Net.WebUtility.HtmlEncode(resultLine)}</strong></p>
                <ul>
                  <li>Candidate: {System.Net.WebUtility.HtmlEncode($"{candidate.FirstName} {candidate.LastName}")}</li>
                  <li>Candidate ID: CND-{candidate.Id:D5}</li>
                  <li>Job Title: {System.Net.WebUtility.HtmlEncode(assignment.JobRole ?? "—")}</li>
                  <li>Department: {System.Net.WebUtility.HtmlEncode(assignment.DepartmentName ?? "—")}</li>
                  <li>CIBIL Score: {System.Net.WebUtility.HtmlEncode(item.ScoreOrValue ?? "Not extracted")}</li>
                  <li>Report Date: {System.Net.WebUtility.HtmlEncode(item.ReportDate?.ToString("dd MMM yyyy") ?? "—")}</li>
                  <li>Bureau: {System.Net.WebUtility.HtmlEncode(item.BureauName ?? "—")}</li>
                  <li>Extraction Status: {System.Net.WebUtility.HtmlEncode(item.ExtractionStatus ?? "—")}</li>
                  <li>Eligibility: {System.Net.WebUtility.HtmlEncode(eligibility)}</li>
                  <li>Applied Rule: {System.Net.WebUtility.HtmlEncode(item.AppliedRuleName ?? "—")} v{item.AppliedRuleVersion?.ToString() ?? "—"}</li>
                </ul>
                <p><a href=""{reviewUrl}"">Open HR Review</a></p>
            </div>";
            await emailSender.SendAsync(to, subject, html, cancellationToken);
            WriteCandidateAudit(assignment, candidate, "CibilRecruiterNotified",
                $"Recruiter/compliance notified about CIBIL upload for {candidate.FirstName} {candidate.LastName}.");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "CIBIL recruiter notification failed for assignment {AssignmentId}", assignment.PublicId);
        }
    }

    private void WriteCandidateAudit(GobCandidateAssignment assignment, Candidate candidate, string action, string summary)
    {
        db.GobAuditLogs.Add(new GobAuditLog
        {
            PublicId = Guid.NewGuid(),
            CompanyId = assignment.CompanyId,
            ConfigurationId = assignment.ConfigurationId,
            Action = action,
            ActorName = $"{candidate.FirstName} {candidate.LastName} (Candidate)".Trim(),
            Summary = summary,
            DetailsJson = JsonSerializer.Serialize(new
            {
                assignmentId = assignment.PublicId,
                candidateId = assignment.CandidateId,
            }, JsonOpts),
            CreatedDate = DateTime.UtcNow,
        });
    }

    private async Task<FileStorage> StoreFileAsync(long companyId, IFormFile file, CancellationToken cancellationToken)
    {
        var folder = Path.Combine(env.ContentRootPath, "uploads", "global-onboarding");
        Directory.CreateDirectory(folder);
        var ext = Path.GetExtension(file.FileName);
        var storedName = $"{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(folder, storedName);
        await using (var stream = System.IO.File.Create(fullPath))
            await file.CopyToAsync(stream, cancellationToken);

        var relative = Path.Combine("uploads", "global-onboarding", storedName).Replace('\\', '/');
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
        };
        db.FileStorages.Add(storage);
        await SavePortalChangesAsync(cancellationToken);
        return storage;
    }
}
