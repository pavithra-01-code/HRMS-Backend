using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Onboarding;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.CandidateOnboarding;

public sealed class CandidateOnboardingPortalService(HrmsDbContext db, IWebHostEnvironment env) : ICandidateOnboardingPortalService
{
    static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    static readonly Regex PersonName = new(@"^[A-Za-z]+(?:[ '\-][A-Za-z]+)*$", RegexOptions.Compiled);
    static readonly HashSet<string> Accessible = CandOnboardPortalSteps.Accessible;
    static readonly HashSet<string> Locked =
    [
        CandOnboardStatuses.Submitted, CandOnboardStatuses.Resubmitted, CandOnboardStatuses.UnderReview,
        CandOnboardStatuses.Approved, CandOnboardStatuses.Rejected, CandOnboardStatuses.Cancelled,
        CandOnboardStatuses.Expired, CandOnboardStatuses.ConvertedToEmployee
    ];

    public async Task<CandOnboardTokenValidationDto> ValidateTokenAsync(string token, CancellationToken cancellationToken)
    {
        var row = await FindByTokenAsync(token, cancellationToken);
        if (row is null)
            return new CandOnboardTokenValidationDto { IsValid = false, Reason = "This onboarding link is invalid." };
        if (row.ExpiresAt < DateTime.UtcNow)
            return new CandOnboardTokenValidationDto { IsValid = false, Reason = "Onboarding link has expired.", Status = row.Status, ExpiresAt = row.ExpiresAt };
        if (!Accessible.Contains(row.Status))
            return new CandOnboardTokenValidationDto { IsValid = false, Reason = "This onboarding link is no longer active.", Status = row.Status, ExpiresAt = row.ExpiresAt };
        return new CandOnboardTokenValidationDto
        {
            IsValid = true,
            InvitationId = row.PublicId,
            FirstName = row.FirstName,
            LastName = row.LastName,
            Status = row.Status,
            ExpiresAt = row.ExpiresAt
        };
    }

    public async Task<CandOnboardPortalSessionDto> OpenAsync(string token, string? ip, string? userAgent, CancellationToken cancellationToken)
    {
        var row = await RequireAccessibleAsync(token, cancellationToken);
        if (row.Status == CandOnboardStatuses.InvitationSent)
        {
            var from = row.Status;
            row.Status = CandOnboardStatuses.InvitationOpened;
            row.OpenedAt ??= DateTime.UtcNow;
            row.LastActivityAt = DateTime.UtcNow;
            Audit(row, "Opened", from, row.Status, ip, userAgent);
            await db.SaveChangesAsync(cancellationToken);
        }
        return await MapSessionAsync(row, cancellationToken);
    }

    public async Task<CandOnboardPortalSessionDto> GetStateAsync(string token, CancellationToken cancellationToken)
        => await MapSessionAsync(await RequireAccessibleAsync(token, cancellationToken), cancellationToken);

    public async Task<CandOnboardPortalSessionDto> SaveProfileAsync(string token, SaveCandOnboardProfileDto dto, CancellationToken cancellationToken)
    {
        var row = await RequireWritableAsync(token, cancellationToken);
        var incoming = dto.Profile.ValueKind is JsonValueKind.Object ? dto.Profile : default;
        var profile = MergeProfile(row.ProfileJson, incoming);
        profile["email"] = row.PersonalEmail;
        if (string.IsNullOrWhiteSpace(Text(profile, "firstName"))) profile["firstName"] = row.FirstName;
        if (string.IsNullOrWhiteSpace(Text(profile, "lastName"))) profile["lastName"] = row.LastName;
        ValidateEducation(profile);
        if (IsIndiaCountry(profile))
        {
            profile["taxIdentificationType"] = "PAN";
            profile["taxId"] = null;
        }
        else
        {
            profile["taxIdentificationType"] = "TRN";
            profile["aadhaarNumber"] = null;
            profile["panNumber"] = null;
        }
        row.ProfileJson = profile.ToJsonString(JsonOptions);
        TouchInProgress(row);
        var progress = ReadProgress(row.ProgressJson);
        if (!string.IsNullOrWhiteSpace(dto.CurrentStep)) progress.CurrentStep = dto.CurrentStep.Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(dto.PersonalSection)) progress.PersonalSection = dto.PersonalSection.Trim().ToLowerInvariant();
        row.ProgressJson = JsonSerializer.Serialize(progress, JsonOptions);
        await db.SaveChangesAsync(cancellationToken);
        return await MapSessionAsync(row, cancellationToken);
    }

    public async Task<CandOnboardPortalSessionDto> SaveDocumentAsync(string token, string documentType, IFormFile file, CancellationToken cancellationToken)
    {
        var row = await RequireWritableAsync(token, cancellationToken);
        var type = (documentType ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(type))
            throw new InvalidOperationException("Document type is required.");
        if (file is null || file.Length == 0)
            throw new InvalidOperationException("Choose a file to upload.");
        if (file.Length > 5 * 1024 * 1024)
            throw new InvalidOperationException("Each file must be 5 MB or smaller.");

        var stored = await StoreFileAsync(row.CompanyId, file, cancellationToken);
        var existing = await db.CandidateOnboardingDocuments.IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.CandidateOnboardingInvitationId == row.Id && !item.IsDeleted
                && item.DocumentType.ToLower() == type.ToLower(), cancellationToken);
        if (existing is not null)
        {
            existing.FileStorageId = stored.Id;
            existing.Status = "Uploaded";
            existing.ModifiedDate = DateTime.UtcNow;
        }
        else
        {
            db.CandidateOnboardingDocuments.Add(new CandidateOnboardingDocument
            {
                PublicId = Guid.NewGuid(),
                CompanyId = row.CompanyId,
                CandidateOnboardingInvitationId = row.Id,
                DocumentType = type.Length <= 100 ? type : type[..100],
                FileStorageId = stored.Id,
                Status = "Uploaded",
                CreatedDate = DateTime.UtcNow
            });
        }

        var profile = MergeProfile(row.ProfileJson, default);
        if (string.Equals(type, CandOnboardSpecialDocumentTypes.CandidatePhoto, StringComparison.OrdinalIgnoreCase))
            profile["photoUrl"] = stored.LocalRelativePath;
        if (string.Equals(type, CandOnboardSpecialDocumentTypes.CandidateEsign, StringComparison.OrdinalIgnoreCase)
            || string.Equals(type, CandOnboardSpecialDocumentTypes.Signature, StringComparison.OrdinalIgnoreCase))
        {
            profile["signatureUrl"] = stored.LocalRelativePath;
            profile["signatureFileName"] = stored.FileName;
            profile["signatureConfirmed"] = true;
            profile["signatureConfirmedAt"] = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        }
        row.ProfileJson = profile.ToJsonString(JsonOptions);
        TouchInProgress(row);
        await db.SaveChangesAsync(cancellationToken);
        return await MapSessionAsync(row, cancellationToken);
    }

    public async Task<(byte[] Bytes, string ContentType, string FileName)> GetDocumentFileAsync(string token, string documentType, CancellationToken cancellationToken)
    {
        var row = await RequireAccessibleAsync(token, cancellationToken);
        var type = (documentType ?? string.Empty).Trim();
        var file = await (
            from doc in db.CandidateOnboardingDocuments.IgnoreQueryFilters().AsNoTracking()
            join storage in db.FileStorages.IgnoreQueryFilters().AsNoTracking() on doc.FileStorageId equals storage.Id
            where doc.CandidateOnboardingInvitationId == row.Id && !doc.IsDeleted
                && doc.DocumentType.ToLower() == type.ToLower()
            select storage
        ).FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Document not found.");
        var relative = file.LocalRelativePath ?? file.ObjectKey;
        var path = Path.Combine(env.ContentRootPath, relative.Replace('/', Path.DirectorySeparatorChar));
        if (!System.IO.File.Exists(path))
            throw new KeyNotFoundException("Document file is missing.");
        return (await System.IO.File.ReadAllBytesAsync(path, cancellationToken), file.ContentType ?? "application/octet-stream", file.FileName);
    }

    public async Task<CandOnboardPortalSessionDto> AcknowledgePolicyAsync(string token, AcknowledgeCandOnboardPolicyDto dto, string? ip, string? userAgent, CancellationToken cancellationToken)
    {
        var row = await RequireWritableAsync(token, cancellationToken);
        var name = (dto.AcceptedName ?? string.Empty).Trim();
        if (!PersonName.IsMatch(name))
            throw new InvalidOperationException("Type your full legal name using letters, spaces, hyphens, or apostrophes.");
        var policy = await db.CandidateOnboardingPolicies.IgnoreQueryFilters().FirstOrDefaultAsync(item => item.PublicId == dto.PolicyGuid && item.IsActive && !item.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Policy not found.");
        var already = await db.CandidateOnboardingPolicyAcks.IgnoreQueryFilters().AnyAsync(
            item => item.CandidateOnboardingInvitationId == row.Id && item.CandidateOnboardingPolicyId == policy.Id && !item.IsDeleted,
            cancellationToken);
        if (!already)
        {
            db.CandidateOnboardingPolicyAcks.Add(new CandidateOnboardingPolicyAck
            {
                PublicId = Guid.NewGuid(),
                CompanyId = row.CompanyId,
                CandidateOnboardingInvitationId = row.Id,
                CandidateOnboardingPolicyId = policy.Id,
                PolicyVersion = policy.PolicyVersion,
                AcceptedName = name,
                AcceptedAt = DateTime.UtcNow,
                IpAddress = Truncate(ip, 64),
                UserAgent = Truncate(userAgent, 512),
                CreatedDate = DateTime.UtcNow
            });
        }
        TouchInProgress(row);
        await db.SaveChangesAsync(cancellationToken);
        return await MapSessionAsync(row, cancellationToken);
    }

    public async Task<CandOnboardPortalQuizDto> GetQuizAsync(string token, CancellationToken cancellationToken)
    {
        var session = await GetStateAsync(token, cancellationToken);
        return session.Quiz ?? new CandOnboardPortalQuizDto { QuizComplete = true };
    }

    public async Task<CandOnboardQuizAttemptResultDto> SubmitQuizAsync(string token, SubmitCandOnboardQuizAttemptDto dto, CancellationToken cancellationToken)
    {
        var row = await RequireWritableAsync(token, cancellationToken);
        var quizDto = await MapQuizAsync(row, cancellationToken);
        if (quizDto is null || quizDto.QuizComplete)
            return new CandOnboardQuizAttemptResultDto { QuizComplete = true, Session = await MapSessionAsync(row, cancellationToken) };
        if (quizDto.IsLocked)
            throw new InvalidOperationException("No quiz attempts remain.");
        var quiz = await db.CandidateOnboardingQuizzes.IgnoreQueryFilters().FirstOrDefaultAsync(item => item.PublicId == quizDto.Id && !item.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Quiz not found.");
        var (_, questions) = ParseQuestions(quiz.QuestionsJson);
        if (questions.Count == 0)
            throw new InvalidOperationException("Quiz has no questions.");
        if (dto.Answers.Count < questions.Count || questions.Any(question => dto.Answers.All(answer => !string.Equals(answer.QuestionId, question.Id, StringComparison.OrdinalIgnoreCase))))
            throw new InvalidOperationException("Answer every quiz question.");

        decimal score = 0;
        decimal max = 0;
        foreach (var question in questions)
        {
            var points = question.Points <= 0 ? 1m : question.Points;
            max += points;
            var chosen = dto.Answers.FirstOrDefault(answer => string.Equals(answer.QuestionId, question.Id, StringComparison.OrdinalIgnoreCase));
            if (chosen is not null && string.Equals(chosen.OptionId, question.CorrectOptionId, StringComparison.OrdinalIgnoreCase))
                score += points;
        }
        var percent = max == 0 ? 0 : Math.Round(score * 100m / max, 2);
        var passed = percent >= quizDto.PassingPercent;
        var attemptNumber = quizDto.AttemptsUsed + 1;
        var attempt = new CandidateOnboardingQuizAttempt
        {
            PublicId = Guid.NewGuid(),
            CompanyId = row.CompanyId,
            CandidateOnboardingInvitationId = row.Id,
            CandidateOnboardingQuizId = quiz.Id,
            AttemptNumber = attemptNumber,
            AnswersJson = JsonSerializer.Serialize(dto.Answers, JsonOptions),
            Score = score,
            ScorePercent = percent,
            Passed = passed,
            StartedAt = DateTime.UtcNow,
            CompletedAt = DateTime.UtcNow,
            CreatedDate = DateTime.UtcNow
        };
        db.CandidateOnboardingQuizAttempts.Add(attempt);
        TouchInProgress(row);
        Audit(row, passed ? "QuizPassed" : "QuizFailed", row.Status, row.Status, null, null);
        await db.SaveChangesAsync(cancellationToken);
        var session = await MapSessionAsync(row, cancellationToken);
        return new CandOnboardQuizAttemptResultDto
        {
            Attempt = new CandOnboardQuizAttemptDto(attempt.PublicId, quiz.PublicId, attemptNumber, score, percent, passed, attempt.CompletedAt),
            QuizComplete = session.Progress.QuizComplete,
            AttemptsRemaining = session.Quiz?.AttemptsRemaining ?? 0,
            IsLocked = session.Quiz?.IsLocked ?? false,
            Session = session
        };
    }

    public async Task<CandOnboardPortalSessionDto> SaveVideoProgressAsync(string token, SaveCandOnboardVideoProgressDto dto, CancellationToken cancellationToken)
    {
        var row = await RequireWritableAsync(token, cancellationToken);
        var video = await db.CandidateOnboardingVideos.IgnoreQueryFilters().FirstOrDefaultAsync(item => item.PublicId == dto.VideoGuid && item.IsActive && !item.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Video not found.");
        var required = video.RequiredWatchPercent <= 0 ? 80 : video.RequiredWatchPercent;
        var percent = Math.Clamp(dto.WatchedPercent, 0, 100);
        var complete = percent >= required;
        var progress = await db.CandidateOnboardingVideoProgresses.IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.CandidateOnboardingInvitationId == row.Id && item.CandidateOnboardingVideoId == video.Id && !item.IsDeleted, cancellationToken);
        if (progress is null)
        {
            progress = new CandidateOnboardingVideoProgress
            {
                PublicId = Guid.NewGuid(),
                CompanyId = row.CompanyId,
                CandidateOnboardingInvitationId = row.Id,
                CandidateOnboardingVideoId = video.Id,
                StartedAt = DateTime.UtcNow,
                CreatedDate = DateTime.UtcNow
            };
            db.CandidateOnboardingVideoProgresses.Add(progress);
        }
        progress.LastPositionSeconds = Math.Max(0, dto.LastPositionSeconds);
        progress.HighestPositionSeconds = Math.Max(progress.HighestPositionSeconds, progress.LastPositionSeconds);
        progress.DurationSeconds = Math.Max(0, dto.DurationSeconds);
        progress.WatchedPercent = Math.Max(progress.WatchedPercent, percent);
        if (complete && !progress.IsCompleted)
        {
            progress.IsCompleted = true;
            progress.CompletedAt = DateTime.UtcNow;
        }
        TouchInProgress(row);
        await db.SaveChangesAsync(cancellationToken);
        return await MapSessionAsync(row, cancellationToken);
    }

    public async Task<CandOnboardPortalSessionDto> SubmitAsync(string token, CandOnboardFinalSubmitDto dto, string? ip, string? userAgent, CancellationToken cancellationToken)
    {
        var row = await RequireWritableAsync(token, cancellationToken);
        var session = await MapSessionAsync(row, cancellationToken);
        var incomplete = IncompleteSubmitSteps(session);
        if (incomplete.Count > 0)
            throw new InvalidOperationException(
                $"Complete these onboarding steps before submitting: {string.Join("; ", incomplete)}.");
        if (!dto.AcknowledgementConfirmed)
            throw new InvalidOperationException("Confirm the acknowledgement to submit.");

        var profile = MergeProfile(row.ProfileJson, default);
        profile["acknowledgementConfirmed"] = true;
        profile["acknowledgementConfirmedAt"] = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        row.ProfileJson = profile.ToJsonString(JsonOptions);
        var from = row.Status;
        row.Status = from == CandOnboardStatuses.CorrectionRequired ? CandOnboardStatuses.Resubmitted : CandOnboardStatuses.Submitted;
        row.SubmittedAt = DateTime.UtcNow;
        row.SubmittedIp = Truncate(ip, 64);
        row.SubmittedUserAgent = Truncate(userAgent, 512);
        row.TokenHash = null;
        row.LastActivityAt = DateTime.UtcNow;
        Audit(row, "Submitted", from, row.Status, ip, userAgent);
        await db.SaveChangesAsync(cancellationToken);
        return await MapSessionAsync(row, cancellationToken);
    }

    async Task<CandidateOnboardingInvitation> RequireAccessibleAsync(string token, CancellationToken cancellationToken)
    {
        var row = await FindByTokenAsync(token, cancellationToken)
            ?? throw new KeyNotFoundException("This onboarding link is invalid.");
        if (row.ExpiresAt < DateTime.UtcNow)
            throw new InvalidOperationException("Onboarding link has expired.");
        if (!Accessible.Contains(row.Status) && !Locked.Contains(row.Status))
            throw new InvalidOperationException("This onboarding link is no longer active.");
        if (!Accessible.Contains(row.Status) && Locked.Contains(row.Status))
            return row;
        return row;
    }

    async Task<CandidateOnboardingInvitation> RequireWritableAsync(string token, CancellationToken cancellationToken)
    {
        var row = await RequireAccessibleAsync(token, cancellationToken);
        if (!Accessible.Contains(row.Status))
            throw new InvalidOperationException("This onboarding form is locked.");
        return row;
    }

    async Task<CandidateOnboardingInvitation?> FindByTokenAsync(string token, CancellationToken cancellationToken)
    {
        var hash = HashToken(token);
        if (string.IsNullOrWhiteSpace(hash)) return null;
        await db.Database.OpenConnectionAsync(cancellationToken);
        await using (var command = db.Database.GetDbConnection().CreateCommand())
        {
            command.CommandText = "EXEC sp_set_session_context @key = N'IsSystemAdmin', @value = 1;";
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        return await db.CandidateOnboardingInvitations.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => !row.IsDeleted && (row.TokenHash == hash || row.CorrectionTokenHash == hash), cancellationToken);
    }

    async Task<CandOnboardPortalSessionDto> MapSessionAsync(CandidateOnboardingInvitation row, CancellationToken cancellationToken)
    {
        var company = await db.Companies.IgnoreQueryFilters().AsNoTracking().Where(item => item.Id == row.CompanyId && !item.IsDeleted).Select(item => new { item.Name }).FirstOrDefaultAsync(cancellationToken);
        var template = await db.CandidateOnboardingTemplates.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == row.CandidateOnboardingTemplateId && !item.IsDeleted, cancellationToken);
        var steps = NormalizeSteps(template?.StepsJson);
        var requiredDocs = await db.CandidateOnboardingTemplateDocuments.IgnoreQueryFilters().AsNoTracking()
            .Where(item => item.CandidateOnboardingTemplateId == row.CandidateOnboardingTemplateId && !item.IsDeleted)
            .OrderBy(item => item.SortOrder)
            .Select(item => item.DocumentType)
            .ToListAsync(cancellationToken);
        var documents = await (
            from doc in db.CandidateOnboardingDocuments.IgnoreQueryFilters().AsNoTracking()
            join file in db.FileStorages.IgnoreQueryFilters().AsNoTracking() on doc.FileStorageId equals file.Id
            where doc.CandidateOnboardingInvitationId == row.Id && !doc.IsDeleted && !file.IsDeleted
            select new CandOnboardDocumentDto(doc.PublicId, doc.DocumentType, file.FileName, file.LocalRelativePath, file.ContentType, file.FileSizeBytes, doc.Status)
        ).ToListAsync(cancellationToken);
        documents = documents.Select(DisplayDocument).ToList();

        var policies = await MapPoliciesAsync(row, cancellationToken);
        var videos = await MapVideosAsync(row, cancellationToken);
        var quiz = await MapQuizAsync(row, cancellationToken);
        var profile = ParseProfile(row.ProfileJson);
        var progress = ComputeProgress(row, steps, requiredDocs, documents, policies, videos, quiz);

        return new CandOnboardPortalSessionDto
        {
            InvitationId = row.PublicId,
            FirstName = row.FirstName,
            LastName = row.LastName,
            PersonalEmail = row.PersonalEmail,
            Status = row.Status,
            ExpiresAt = row.ExpiresAt,
            CompanyName = company?.Name ?? "Aetram HRMS",
            TemplateName = template?.Name,
            ReadOnly = !Accessible.Contains(row.Status),
            Steps = steps,
            RequiredDocumentTypes = requiredDocs,
            Profile = profile,
            Progress = progress,
            Documents = documents,
            Policies = policies,
            Videos = videos,
            Quiz = quiz,
            ReviewerRemarks = row.ReviewerRemarks
        };
    }

    async Task<List<CandOnboardPortalPolicyDto>> MapPoliciesAsync(CandidateOnboardingInvitation row, CancellationToken cancellationToken)
    {
        var linked = await (
            from link in db.CandidateOnboardingTemplatePolicies.IgnoreQueryFilters().AsNoTracking()
            join policy in db.CandidateOnboardingPolicies.IgnoreQueryFilters().AsNoTracking() on link.CandidateOnboardingPolicyId equals policy.Id
            where link.CandidateOnboardingTemplateId == row.CandidateOnboardingTemplateId && !link.IsDeleted && policy.IsActive && !policy.IsDeleted
            orderby link.SortOrder
            select policy
        ).ToListAsync(cancellationToken);
        if (linked.Count == 0)
        {
            linked = await db.CandidateOnboardingPolicies.IgnoreQueryFilters().AsNoTracking()
                .Where(item => item.CompanyId == row.CompanyId && item.IsActive && !item.IsDeleted)
                .OrderBy(item => item.DisplayOrder).ThenBy(item => item.Title)
                .Take(8)
                .ToListAsync(cancellationToken);
        }
        var acks = await db.CandidateOnboardingPolicyAcks.IgnoreQueryFilters().AsNoTracking()
            .Where(item => item.CandidateOnboardingInvitationId == row.Id && !item.IsDeleted)
            .ToListAsync(cancellationToken);
        return linked.Select(policy =>
        {
            var ack = acks.FirstOrDefault(item => item.CandidateOnboardingPolicyId == policy.Id);
            return new CandOnboardPortalPolicyDto
            {
                Id = policy.PublicId,
                Title = policy.Title,
                ContentHtml = policy.ContentHtml,
                PolicyVersion = policy.PolicyVersion,
                IsMandatory = policy.IsMandatory,
                IsAcknowledged = ack is not null,
                AcceptedName = ack?.AcceptedName
            };
        }).ToList();
    }

    async Task<List<CandOnboardPortalVideoDto>> MapVideosAsync(CandidateOnboardingInvitation row, CancellationToken cancellationToken)
    {
        var linked = await (
            from link in db.CandidateOnboardingTemplateVideos.IgnoreQueryFilters().AsNoTracking()
            join video in db.CandidateOnboardingVideos.IgnoreQueryFilters().AsNoTracking() on link.CandidateOnboardingVideoId equals video.Id
            where link.CandidateOnboardingTemplateId == row.CandidateOnboardingTemplateId && !link.IsDeleted && video.IsActive && !video.IsDeleted
            orderby link.SortOrder, video.DisplayOrder
            select video
        ).ToListAsync(cancellationToken);
        if (linked.Count == 0)
        {
            linked = await db.CandidateOnboardingVideos.IgnoreQueryFilters().AsNoTracking()
                .Where(item => item.CompanyId == row.CompanyId && item.IsActive && !item.IsDeleted)
                .OrderBy(item => item.DisplayOrder).ThenBy(item => item.Title)
                .Take(8)
                .ToListAsync(cancellationToken);
        }
        var progress = await db.CandidateOnboardingVideoProgresses.IgnoreQueryFilters().AsNoTracking()
            .Where(item => item.CandidateOnboardingInvitationId == row.Id && !item.IsDeleted)
            .ToListAsync(cancellationToken);
        return linked.Select(video =>
        {
            var watch = progress.FirstOrDefault(item => item.CandidateOnboardingVideoId == video.Id);
            return new CandOnboardPortalVideoDto
            {
                Id = video.PublicId,
                Title = video.Title,
                Description = video.Description,
                YoutubeUrl = video.YoutubeUrl,
                YoutubeVideoId = video.YoutubeVideoId,
                RequiredWatchPercent = video.RequiredWatchPercent <= 0 ? 80 : video.RequiredWatchPercent,
                WatchedPercent = watch?.WatchedPercent ?? 0,
                IsCompleted = watch?.IsCompleted == true
            };
        }).ToList();
    }

    async Task<CandOnboardPortalQuizDto?> MapQuizAsync(CandidateOnboardingInvitation row, CancellationToken cancellationToken)
    {
        var template = await db.CandidateOnboardingTemplates.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == row.CandidateOnboardingTemplateId && !item.IsDeleted, cancellationToken);
        if (template is null) return null;
        var (_, extra) = ParseSteps(template.StepsJson);
        CandidateOnboardingQuiz? quiz = null;
        if (template.CandidateOnboardingQuizId is long quizId)
            quiz = await db.CandidateOnboardingQuizzes.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(item => item.Id == quizId && item.IsActive && !item.IsDeleted, cancellationToken);
        if (quiz is null && extra.Count > 0)
            quiz = await db.CandidateOnboardingQuizzes.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(item => extra.Contains(item.PublicId) && item.IsActive && !item.IsDeleted, cancellationToken);
        quiz ??= await db.CandidateOnboardingQuizzes.IgnoreQueryFilters().AsNoTracking()
            .Where(item => item.CompanyId == row.CompanyId && item.IsActive && !item.IsDeleted)
            .OrderBy(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (quiz is null) return null;

        var attempts = await db.CandidateOnboardingQuizAttempts.IgnoreQueryFilters().AsNoTracking()
            .Where(item => item.CandidateOnboardingInvitationId == row.Id && item.CandidateOnboardingQuizId == quiz.Id && !item.IsDeleted)
            .OrderBy(item => item.AttemptNumber)
            .ToListAsync(cancellationToken);
        var max = template.MaxQuizAttempts > 0 ? template.MaxQuizAttempts : quiz.MaxAttempts;
        if (max <= 0) max = 3;
        var used = attempts.Count;
        var passed = attempts.Any(item => item.Passed);
        var remaining = Math.Max(0, max - used);
        var (_, questions) = ParseQuestions(quiz.QuestionsJson);
        return new CandOnboardPortalQuizDto
        {
            Id = quiz.PublicId,
            Title = quiz.Title,
            Instructions = quiz.Instructions,
            PassingPercent = template.PassingPercent > 0 ? template.PassingPercent : quiz.PassingPercent,
            MaxAttempts = max,
            AttemptsUsed = used,
            AttemptsRemaining = remaining,
            QuizComplete = passed,
            IsLocked = !passed && remaining == 0,
            ShowScore = quiz.ShowScore,
            Questions = questions.Select(question => new CandOnboardPortalQuizQuestionDto
            {
                Id = question.Id,
                Text = question.Text,
                Options = question.Options,
                Points = question.Points
            }).ToList(),
            Attempts = attempts.Select(item => new CandOnboardQuizAttemptDto(item.PublicId, quiz.PublicId, item.AttemptNumber, item.Score, item.ScorePercent, item.Passed, item.CompletedAt)).ToList()
        };
    }

    static List<string> IncompleteSubmitSteps(CandOnboardPortalSessionDto session)
    {
        var missing = new List<string>();
        var progress = session.Progress;
        if (!progress.PersonalComplete)
            missing.Add("Personal details");
        if (!progress.DocumentsComplete)
            missing.Add("Documents");
        if (!progress.PoliciesComplete)
        {
            var pending = session.Policies
                .Where(item => item.IsMandatory && !item.IsAcknowledged)
                .Select(item => item.Title)
                .Where(title => !string.IsNullOrWhiteSpace(title))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (pending.Count == 0)
                missing.Add("Policies");
            else if (pending.Count <= 3)
                missing.Add($"Policies ({string.Join(", ", pending)})");
            else
                missing.Add($"Policies ({pending.Count} mandatory not acknowledged, including {string.Join(", ", pending.Take(3))})");
        }
        if (!progress.QuizComplete)
            missing.Add("Quiz");
        if (!progress.VideoComplete)
        {
            var pendingVideos = session.Videos
                .Where(item => !item.IsCompleted)
                .Select(item => item.Title)
                .Where(title => !string.IsNullOrWhiteSpace(title))
                .Take(3)
                .ToList();
            missing.Add(pendingVideos.Count == 0
                ? "Video"
                : $"Video ({string.Join(", ", pendingVideos)})");
        }
        if (!progress.PhotoComplete)
            missing.Add("Photo");
        if (!progress.EsignComplete)
            missing.Add("eSign / signature confirmation");
        return missing;
    }

    CandOnboardPortalProgressDto ComputeProgress(
        CandidateOnboardingInvitation row,
        IReadOnlyList<string> steps,
        IReadOnlyList<string> requiredDocs,
        IReadOnlyList<CandOnboardDocumentDto> documents,
        IReadOnlyList<CandOnboardPortalPolicyDto> policies,
        IReadOnlyList<CandOnboardPortalVideoDto> videos,
        CandOnboardPortalQuizDto? quiz)
    {
        var profile = MergeProfile(row.ProfileJson, default);
        var saved = ReadProgress(row.ProgressJson);
        var types = documents.Select(item => item.DocumentType).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var personal = IsPersonalComplete(profile);
        var docs = IsDocumentsComplete(profile, requiredDocs, types);
        var policiesDone = policies.Count == 0 || policies.Where(item => item.IsMandatory).All(item => item.IsAcknowledged);
        var quizDone = quiz is null || quiz.QuizComplete;
        var videoDone = videos.Count == 0 || videos.All(item => item.IsCompleted);
        var photo = types.Contains(CandOnboardSpecialDocumentTypes.CandidatePhoto) || !string.IsNullOrWhiteSpace(Text(profile, "photoUrl"));
        var esign = (types.Contains(CandOnboardSpecialDocumentTypes.CandidateEsign) || !string.IsNullOrWhiteSpace(Text(profile, "signatureUrl")))
            && Flag(profile, "signatureConfirmed");
        var review = Flag(profile, "acknowledgementConfirmed");
        var flags = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase)
        {
            [CandOnboardPortalSteps.Personal] = personal,
            [CandOnboardPortalSteps.Documents] = docs,
            [CandOnboardPortalSteps.Policies] = policiesDone,
            [CandOnboardPortalSteps.Quiz] = quizDone,
            [CandOnboardPortalSteps.Video] = videoDone,
            [CandOnboardPortalSteps.Photo] = photo,
            [CandOnboardPortalSteps.Esign] = esign,
            [CandOnboardPortalSteps.Review] = review
        };
        var done = steps.Count(step => flags.GetValueOrDefault(step));
        return new CandOnboardPortalProgressDto
        {
            CurrentStep = steps.Contains(saved.CurrentStep) ? saved.CurrentStep : steps.FirstOrDefault() ?? CandOnboardPortalSteps.Personal,
            PersonalSection = string.IsNullOrWhiteSpace(saved.PersonalSection) ? "personal" : saved.PersonalSection,
            PersonalComplete = personal,
            DocumentsComplete = docs,
            PoliciesComplete = policiesDone,
            QuizComplete = quizDone,
            VideoComplete = videoDone,
            PhotoComplete = photo,
            EsignComplete = esign,
            ReviewComplete = review,
            Percent = steps.Count == 0 ? 0 : (int)Math.Round(100d * done / steps.Count)
        };
    }

    static bool IsPersonalComplete(JsonObject profile)
    {
        if (string.IsNullOrWhiteSpace(Text(profile, "firstName")) || string.IsNullOrWhiteSpace(Text(profile, "lastName")))
            return false;
        if (string.IsNullOrWhiteSpace(Text(profile, "gender")) || string.IsNullOrWhiteSpace(Text(profile, "dateOfBirth")))
            return false;
        if (string.IsNullOrWhiteSpace(Text(profile, "phone")) || string.IsNullOrWhiteSpace(Text(profile, "addressLine1")))
            return false;
        if (string.IsNullOrWhiteSpace(Text(profile, "city")) || string.IsNullOrWhiteSpace(Text(profile, "state")) || string.IsNullOrWhiteSpace(Text(profile, "postalCode")))
            return false;
        var fresher = Flag(profile, "isFresher");
        var experience = ArrayOf(profile, "experience");
        if (!fresher && experience.Count == 0) return false;
        if (!EducationComplete(profile)) return false;
        return ArrayOf(profile, "contacts").Any(item =>
            !string.IsNullOrWhiteSpace(Text(item, "contactName")) && !string.IsNullOrWhiteSpace(Text(item, "phone")));
    }

    static bool IsIndiaCountry(JsonObject profile)
    {
        var country = Text(profile, "country");
        return string.IsNullOrWhiteSpace(country) || string.Equals(country, "India", StringComparison.OrdinalIgnoreCase);
    }

    static bool IsDocumentsComplete(JsonObject profile, IReadOnlyList<string> requiredDocs, HashSet<string> types)
    {
        var identity = IsIndiaCountry(profile)
            ? new[] { CandOnboardSpecialDocumentTypes.AadhaarCopy, CandOnboardSpecialDocumentTypes.PanCopy }
            : new[] { CandOnboardSpecialDocumentTypes.TrnCopy };
        if (identity.Any(type => !types.Contains(type)))
            return false;
        if (!string.IsNullOrWhiteSpace(Text(profile, "passportNumber")) && !types.Contains(CandOnboardSpecialDocumentTypes.PassportCopy))
            return false;
        if (!string.IsNullOrWhiteSpace(Text(profile, "uanNumber")) && !types.Contains(CandOnboardSpecialDocumentTypes.UanCopy))
            return false;
        if (!string.IsNullOrWhiteSpace(Text(profile, "visaNumber")) && !types.Contains(CandOnboardSpecialDocumentTypes.VisaCopy))
            return false;
        var extra = requiredDocs.Where(type =>
            !identity.Contains(type, StringComparer.OrdinalIgnoreCase)
            && !type.Equals(CandOnboardSpecialDocumentTypes.PassportCopy, StringComparison.OrdinalIgnoreCase)
            && !type.Equals(CandOnboardSpecialDocumentTypes.UanCopy, StringComparison.OrdinalIgnoreCase)
            && !type.Equals(CandOnboardSpecialDocumentTypes.VisaCopy, StringComparison.OrdinalIgnoreCase)
            && !type.StartsWith(CandOnboardSpecialDocumentTypes.EducationPrefix, StringComparison.OrdinalIgnoreCase)
            && !type.StartsWith(CandOnboardSpecialDocumentTypes.ExperiencePrefix, StringComparison.OrdinalIgnoreCase)
            && !type.Equals(CandOnboardSpecialDocumentTypes.CandidatePhoto, StringComparison.OrdinalIgnoreCase)
            && !type.Equals(CandOnboardSpecialDocumentTypes.CandidateEsign, StringComparison.OrdinalIgnoreCase)
            && !type.Equals(CandOnboardSpecialDocumentTypes.Signature, StringComparison.OrdinalIgnoreCase));
        return extra.All(types.Contains);
    }

    static bool EducationComplete(JsonObject profile)
    {
        var rows = ArrayOf(profile, "education");
        bool Has(string type) => rows.Count(item => string.Equals(Text(item, "qualification"), type, StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(Text(item, "institution"))
            && !string.IsNullOrWhiteSpace(Text(item, "endYear"))) >= 1;
        return Has("SSLC") && Has("HSC") && Has("UG");
    }

    static void ValidateEducation(JsonObject profile)
    {
        var rows = ArrayOf(profile, "education");
        var sslc = rows.Count(item => string.Equals(Text(item, "qualification"), "SSLC", StringComparison.OrdinalIgnoreCase));
        var hsc = rows.Count(item => string.Equals(Text(item, "qualification"), "HSC", StringComparison.OrdinalIgnoreCase));
        if (sslc > 1 || hsc > 1)
            throw new InvalidOperationException("SSLC and HSC can be added only once.");
        foreach (var row in rows)
        {
            if (string.IsNullOrWhiteSpace(Text(row, "qualification")) || string.IsNullOrWhiteSpace(Text(row, "institution")))
                throw new InvalidOperationException("Each education record needs a qualification and institution.");
            var year = Text(row, "endYear");
            if (!string.IsNullOrWhiteSpace(year) && (!int.TryParse(year, out var value) || value < 1950 || value > DateTime.UtcNow.Year))
                throw new InvalidOperationException("Education completion year is invalid.");
        }
    }

    async Task<FileStorage> StoreFileAsync(long companyId, IFormFile file, CancellationToken cancellationToken)
    {
        var folder = Path.Combine(env.ContentRootPath, "uploads", "candidate-onboarding");
        Directory.CreateDirectory(folder);
        var extension = Path.GetExtension(file.FileName);
        var storedName = $"{Guid.NewGuid():N}{extension}";
        var path = Path.Combine(folder, storedName);
        await using (var stream = System.IO.File.Create(path))
            await file.CopyToAsync(stream, cancellationToken);
        var relative = Path.Combine("uploads", "candidate-onboarding", storedName).Replace('\\', '/');
        var sha = Convert.ToHexString(SHA256.HashData(await System.IO.File.ReadAllBytesAsync(path, cancellationToken)));
        var storage = new FileStorage
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            StorageMode = "Local",
            ObjectKey = relative,
            LocalRelativePath = relative,
            FileName = Path.GetFileName(file.FileName) is { Length: > 0 } name ? (name.Length <= 260 ? name : name[..260]) : storedName,
            ContentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType,
            FileSizeBytes = file.Length,
            Sha256 = sha,
            CreatedDate = DateTime.UtcNow
        };
        db.FileStorages.Add(storage);
        await db.SaveChangesAsync(cancellationToken);
        return storage;
    }

    static void TouchInProgress(CandidateOnboardingInvitation row)
    {
        row.LastActivityAt = DateTime.UtcNow;
        row.ModifiedDate = DateTime.UtcNow;
        if (row.Status is CandOnboardStatuses.InvitationSent or CandOnboardStatuses.InvitationOpened)
            row.Status = CandOnboardStatuses.InProgress;
    }

    void Audit(CandidateOnboardingInvitation row, string action, string? from, string? to, string? ip, string? userAgent)
    {
        db.CandidateOnboardingAudits.Add(new CandidateOnboardingAudit
        {
            CompanyId = row.CompanyId,
            CandidateOnboardingInvitationId = row.Id,
            Action = action,
            ActorType = "Candidate",
            ActorEmail = row.PersonalEmail,
            OldStatus = from,
            NewStatus = to,
            IpAddress = Truncate(ip, 64),
            UserAgent = Truncate(userAgent, 512),
            CreatedDate = DateTime.UtcNow
        });
    }

    static JsonObject MergeProfile(string? existing, JsonElement incoming)
    {
        var profile = string.IsNullOrWhiteSpace(existing)
            ? new JsonObject()
            : JsonNode.Parse(existing) as JsonObject ?? new JsonObject();
        if (incoming.ValueKind != JsonValueKind.Object)
            return profile;
        foreach (var property in incoming.EnumerateObject())
            profile[property.Name] = JsonNode.Parse(property.Value.GetRawText());
        return profile;
    }

    static object? ParseProfile(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new JsonObject();
        try { return JsonSerializer.Deserialize<object>(json, JsonOptions); }
        catch { return json; }
    }

    static CandOnboardDocumentDto DisplayDocument(CandOnboardDocumentDto document)
    {
        var hasFile = !string.IsNullOrWhiteSpace(document.FileName) || !string.IsNullOrWhiteSpace(document.FileUrl);
        if (hasFile && string.Equals(document.Status, "Pending", StringComparison.OrdinalIgnoreCase))
            return document with { Status = "Uploaded" };
        return document;
    }

    static CandOnboardPortalProgressDto ReadProgress(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new CandOnboardPortalProgressDto();
        try { return JsonSerializer.Deserialize<CandOnboardPortalProgressDto>(json, JsonOptions) ?? new CandOnboardPortalProgressDto(); }
        catch { return new CandOnboardPortalProgressDto(); }
    }

    static List<string> NormalizeSteps(string? json)
    {
        var (steps, _) = ParseSteps(json ?? string.Empty);
        var normalized = steps
            .Select(item => item.Trim().ToLowerInvariant())
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (normalized.Count == 0)
            normalized.AddRange(CandOnboardPortalSteps.Default);
        foreach (var extra in new[] { CandOnboardPortalSteps.Photo, CandOnboardPortalSteps.Esign })
        {
            normalized.Remove(extra);
        }
        var review = normalized.IndexOf(CandOnboardPortalSteps.Review);
        if (review < 0)
        {
            normalized.Add(CandOnboardPortalSteps.Photo);
            normalized.Add(CandOnboardPortalSteps.Esign);
            normalized.Add(CandOnboardPortalSteps.Review);
        }
        else
        {
            normalized.Insert(review, CandOnboardPortalSteps.Photo);
            normalized.Insert(review + 1, CandOnboardPortalSteps.Esign);
        }
        return normalized.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    static (List<string> Steps, List<Guid> Quizzes) ParseSteps(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return ([.. CandOnboardPortalSteps.Default], []);
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind == JsonValueKind.Array)
            return (doc.RootElement.Deserialize<List<string>>() ?? [], []);
        var steps = doc.RootElement.TryGetProperty("steps", out var list)
            ? list.Deserialize<List<string>>() ?? []
            : [];
        var quizzes = doc.RootElement.TryGetProperty("quizPublicIds", out var ids)
            ? ids.Deserialize<List<Guid>>() ?? []
            : [];
        return (steps, quizzes);
    }

    static (Guid? PolicyId, List<CandOnboardQuizQuestionDto> Questions) ParseQuestions(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return (null, []);
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind == JsonValueKind.Array)
            return (null, doc.RootElement.Deserialize<List<CandOnboardQuizQuestionDto>>(JsonOptions) ?? []);
        var policy = doc.RootElement.TryGetProperty("policyPublicId", out var pid) && pid.ValueKind == JsonValueKind.String && Guid.TryParse(pid.GetString(), out var guid)
            ? guid : (Guid?)null;
        var questions = doc.RootElement.TryGetProperty("questions", out var list)
            ? list.Deserialize<List<CandOnboardQuizQuestionDto>>(JsonOptions) ?? []
            : [];
        return (policy, questions);
    }

    static string HashToken(string? token)
    {
        var value = (token ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    }

    static string Text(JsonObject obj, string name)
    {
        var node = obj[name];
        if (node is null) return string.Empty;
        if (node is JsonValue value && value.TryGetValue<string>(out var text))
            return (text ?? string.Empty).Trim();
        return node.ToString().Trim();
    }

    static bool Flag(JsonObject obj, string name)
    {
        var node = obj[name];
        if (node is JsonValue value)
        {
            if (value.TryGetValue<bool>(out var flag)) return flag;
            if (value.TryGetValue<string>(out var text) && bool.TryParse(text, out var parsed)) return parsed;
        }
        return false;
    }

    static List<JsonObject> ArrayOf(JsonObject obj, string name)
    {
        if (obj[name] is not JsonArray array) return [];
        return array.OfType<JsonObject>().ToList();
    }

    static string? Truncate(string? value, int max)
        => string.IsNullOrWhiteSpace(value) ? null : (value.Length <= max ? value : value[..max]);
}
