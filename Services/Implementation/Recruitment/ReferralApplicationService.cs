using System.Text.Json;
using Hrms.Constant.Notification;
using Hrms.Constant.Options;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Recruitment;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Hrms.Services.Implementation.Recruitment;

public sealed class ReferralApplicationService(
    HrmsDbContext db,
    IEmailSender emailSender,
    IOptions<AppOptions> appOptions,
    IWebHostEnvironment env,
    IResumeTextExtractor resumes,
    ILogger<ReferralApplicationService> logger) : IReferralApplicationService
{
    static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    static readonly HashSet<string> ClosedJobStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Closed", "Cancelled", "Archived", "Rejected", "Draft", "Pending Approval", "Returned"
    };

    public async Task<(string LinkStatus, bool EmailAccepted, string InvitationUrl)> IssueAsync(long referralId, CancellationToken cancellationToken)
    {
        var referral = await db.EmployeeReferrals.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.Id == referralId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Referral was not found.");
        await ReferralApplicationCatalog.EnsureAsync(db, referral.CompanyId, referral.CreatedBy, cancellationToken);
        var (sent, url) = await SendInvitationAsync(referral, cancellationToken);
        return (await CurrentLinkStatusAsync(referral, cancellationToken), sent, url);
    }

    public async Task<(string LinkStatus, bool EmailAccepted, string InvitationUrl)> ResendAsync(long companyId, long referralId, CancellationToken cancellationToken)
    {
        var referral = await db.EmployeeReferrals.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.Id == referralId && row.CompanyId == companyId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Referral was not found.");
        if (referral.JobApplicationId is not null || string.Equals(referral.Status, "Application Linked", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("This referral already has a submitted application.");
        var job = await LoadJobAsync(referral, cancellationToken);
        if (!job.Accepting)
            throw new InvalidOperationException("This job is no longer accepting applications.");
        await ReferralApplicationCatalog.EnsureAsync(db, referral.CompanyId, referral.CreatedBy, cancellationToken);
        var (sent, url) = await SendInvitationAsync(referral, cancellationToken);
        return (await CurrentLinkStatusAsync(referral, cancellationToken), sent, url);
    }

    public async Task<ReferralApplicationStart> StartAsync(string token, CancellationToken cancellationToken)
    {
        var bundle = await LoadByTokenAsync(token, cancellationToken);
        if (bundle.Invitation.OpenedAt is null && bundle.State == "Valid")
        {
            bundle.Invitation.OpenedAt = DateTime.UtcNow;
            bundle.Invitation.ModifiedDate = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
        }
        var account = await FindAccountAsync(bundle.Referral.CompanyId, bundle.Referral.CandidateEmail, cancellationToken);
        return new ReferralApplicationStart(
            bundle.State,
            bundle.Message,
            account is not null,
            bundle.Referral.CandidateEmail,
            bundle.Referral.CandidateName,
            bundle.ReferrerName,
            bundle.ReferrerTitle,
            bundle.Organization,
            bundle.Referral.CreatedDate,
            bundle.Job,
            resumes.IsAvailable);
    }

    public Task<ReferralAuthResult> CreateAccountAsync(string token, ReferralAccountRequest request, CancellationToken cancellationToken) =>
        AuthenticateAsync(token, request.Password, request.ConfirmPassword, create: true, cancellationToken);

    public Task<ReferralAuthResult> SignInAsync(string token, ReferralSignInRequest request, CancellationToken cancellationToken) =>
        AuthenticateAsync(token, request.Password, request.Password, create: false, cancellationToken);

    public async Task<ReferralWorkspace> WorkspaceAsync(string token, string? sessionToken, CancellationToken cancellationToken)
    {
        var bundle = await RequireSessionAsync(token, sessionToken, cancellationToken);
        return await BuildWorkspaceAsync(bundle, cancellationToken);
    }

    public async Task<ReferralWorkspace> SaveAsync(string token, string? sessionToken, ReferralDraftSave save, CancellationToken cancellationToken)
    {
        var bundle = await RequireEditableAsync(token, sessionToken, cancellationToken);
        var draft = bundle.Draft!;
        draft.FormJson = JsonSerializer.Serialize(save.Form ?? ReadForm(draft), JsonOptions);
        var requested = Math.Clamp(save.Step, 3, 8);
        if (requested > draft.LastStep + 1)
            throw new InvalidOperationException("Complete the current step before continuing.");
        draft.LastStep = Math.Max(draft.LastStep, requested);
        draft.ModifiedDate = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return await BuildWorkspaceAsync(bundle, cancellationToken);
    }

    public async Task<ReferralWorkspace> SaveResumeAsync(string token, string? sessionToken, IFormFile file, CancellationToken cancellationToken)
    {
        var bundle = await RequireEditableAsync(token, sessionToken, cancellationToken);
        if (file is null || file.Length == 0) throw new InvalidOperationException("Resume file is required.");
        if (file.Length > 5 * 1024 * 1024) throw new InvalidOperationException("Resume must be 5 MB or smaller.");
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (extension is not (".pdf" or ".doc" or ".docx"))
            throw new InvalidOperationException("Resume must be a PDF, DOC, or DOCX file.");

        var relative = Path.Combine("ats-resumes", $"{Guid.NewGuid():N}{extension}").Replace('\\', '/');
        var path = Path.Combine(env.ContentRootPath, "App_Data", relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using (var stream = File.Create(path))
            await file.CopyToAsync(stream, cancellationToken);

        var stored = new FileStorage
        {
            PublicId = Guid.NewGuid(),
            CompanyId = bundle.Referral.CompanyId,
            StorageMode = "Local",
            ObjectKey = relative,
            LocalRelativePath = relative,
            FileName = SafeFileName(file.FileName),
            ContentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType,
            FileSizeBytes = file.Length,
            CreatedDate = DateTime.UtcNow
        };
        db.FileStorages.Add(stored);
        await db.SaveChangesAsync(cancellationToken);
        var draft = bundle.Draft!;
        draft.ResumeFileId = stored.Id;
        draft.ResumeFileName = stored.FileName;
        draft.LastStep = Math.Max(draft.LastStep, 4);
        await ExtractAndApplyResumeAsync(draft, path, stored.FileName, cancellationToken);
        draft.ModifiedDate = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return await BuildWorkspaceAsync(bundle, cancellationToken);
    }

    public async Task<ReferralWorkspace> RetryResumeExtractionAsync(string token, string? sessionToken, CancellationToken cancellationToken)
    {
        var bundle = await RequireEditableAsync(token, sessionToken, cancellationToken);
        var draft = bundle.Draft!;
        if (draft.ResumeFileId is not long fileId)
            throw new InvalidOperationException("Upload a resume first before running extraction.");

        var stored = await db.FileStorages.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == fileId, cancellationToken)
            ?? throw new KeyNotFoundException("Stored resume file was not found.");

        var relative = (stored.LocalRelativePath ?? stored.ObjectKey ?? "").Replace('/', Path.DirectorySeparatorChar);
        var path = Path.Combine(env.ContentRootPath, "App_Data", relative);
        await ExtractAndApplyResumeAsync(draft, path, stored.FileName ?? draft.ResumeFileName ?? "resume.pdf", cancellationToken);
        draft.ModifiedDate = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return await BuildWorkspaceAsync(bundle, cancellationToken);
    }

    public async Task<ReferralWorkspace> RemoveResumeAsync(string token, string? sessionToken, CancellationToken cancellationToken)
    {
        var bundle = await RequireEditableAsync(token, sessionToken, cancellationToken);
        var draft = bundle.Draft!;
        draft.ResumeFileId = null;
        draft.ResumeFileName = null;
        var form = ReadForm(draft);
        form.Extraction = null;
        form.AutoFilledFields = [];
        draft.FormJson = JsonSerializer.Serialize(form, JsonOptions);
        draft.ModifiedDate = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return await BuildWorkspaceAsync(bundle, cancellationToken);
    }

    async Task ExtractAndApplyResumeAsync(
        ReferralApplicationDraft draft,
        string filePath,
        string fileName,
        CancellationToken cancellationToken)
    {
        var form = ReadForm(draft);
        try
        {
            if (!resumes.IsAvailable || !File.Exists(filePath))
            {
                form.Extraction = new ResumeExtractionSummary
                {
                    Status = "Failed",
                    Message = "We couldn't automatically extract your resume details. You can continue by entering your information manually.",
                    ExtractedAt = DateTime.UtcNow,
                    ParserVersion = ResumeStructuredParser.ParserVersion
                };
            }
            else
            {
                await using var stream = File.OpenRead(filePath);
                var rawText = await resumes.ExtractAsync(stream, fileName, cancellationToken);
                var parsed = ResumeStructuredParser.Parse(rawText);
                ResumeStructuredParser.ApplyToForm(form, parsed);
                logger.LogInformation(
                    "Resume extraction finished with status {Status} ({Sections} sections) for draft {DraftId}",
                    parsed.Summary.Status,
                    parsed.Summary.ExtractedSections.Count,
                    draft.PublicId);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Resume extraction failed for draft {DraftId}", draft.PublicId);
            form.Extraction = new ResumeExtractionSummary
            {
                Status = "Failed",
                Message = "We couldn't automatically extract your resume details. You can continue by entering your information manually.",
                ExtractedAt = DateTime.UtcNow,
                ParserVersion = ResumeStructuredParser.ParserVersion
            };
        }
        draft.FormJson = JsonSerializer.Serialize(form, JsonOptions);
    }

    public async Task<ReferralSubmitResult> SubmitAsync(
        string token, string? sessionToken, string? ip, ReferralApplicationForm? form, CancellationToken cancellationToken)
    {
        var bundle = await RequireSessionAsync(token, sessionToken, cancellationToken);
        var draft = bundle.Draft!;
        if (string.Equals(draft.Status, "Submitted", StringComparison.OrdinalIgnoreCase) && draft.JobApplicationId is long existingId)
            return await ExistingSubmitResultAsync(bundle.Referral.CompanyId, existingId, cancellationToken);
        if (!bundle.Job.AcceptingApplications)
            throw new InvalidOperationException("This job is no longer accepting applications.");
        if (form is not null)
            draft.FormJson = JsonSerializer.Serialize(form, JsonOptions);
        var applicationForm = ReadForm(draft);
        var questions = await LoadQuestionsAsync(bundle.Referral.CompanyId, voluntary: false, cancellationToken);
        var problems = Validate(applicationForm, questions, draft.ResumeFileId is not null);
        if (problems.Count > 0)
            throw new InvalidOperationException(string.Join(" ", problems));

        await ReferralApplicationCatalog.EnsureAsync(db, bundle.Referral.CompanyId, null, cancellationToken);
        var sourceName = await SourceNameAsync(bundle.Referral.CompanyId, cancellationToken);
        var employee = await db.Employees.IgnoreQueryFilters().AsNoTracking()
            .FirstAsync(row => row.Id == bundle.Referral.ReferrerEmployeeId, cancellationToken);
        var job = await db.JobRequisitions.IgnoreQueryFilters()
            .FirstAsync(row => row.Id == bundle.JobRequisitionId && !row.IsDeleted, cancellationToken);

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var email = bundle.Referral.CandidateEmail.Trim();
        var people = await db.Candidates.IgnoreQueryFilters()
            .Where(row => row.CompanyId == bundle.Referral.CompanyId && !row.IsDeleted && row.MergedIntoCandidateId == null)
            .ToListAsync(cancellationToken);
        var candidate = people.FirstOrDefault(row => string.Equals(row.Email, email, StringComparison.OrdinalIgnoreCase));
        var now = DateTime.UtcNow;
        if (candidate is null)
        {
            candidate = new Candidate
            {
                PublicId = Guid.NewGuid(),
                CompanyId = bundle.Referral.CompanyId,
                FirstName = applicationForm.GivenName!.Trim(),
                LastName = string.IsNullOrWhiteSpace(applicationForm.FamilyName) ? "-" : applicationForm.FamilyName.Trim(),
                Email = email,
                Source = sourceName,
                Status = "Active",
                CreatedDate = now
            };
            db.Candidates.Add(candidate);
            await db.SaveChangesAsync(cancellationToken);
        }

        var duplicate = await db.JobApplications.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.CompanyId == bundle.Referral.CompanyId
                && row.CandidateId == candidate.Id
                && row.JobRequisitionId == job.Id
                && !row.IsDeleted, cancellationToken);
        if (duplicate is not null)
            throw new InvalidOperationException("An application for this job already exists for this email address.");

        ApplyProfile(candidate, applicationForm, sourceName);
        candidate.ModifiedDate = now;
        var currentWork = applicationForm.Work.FirstOrDefault(row => row.CurrentlyWorking) ?? applicationForm.Work.FirstOrDefault();
        var firstEducation = applicationForm.Education.FirstOrDefault();
        var years = ReferralApplicationRules.ExperienceYears(
            applicationForm.Work.Select(row => (ParseDate(row.StartDate), ParseDate(row.EndDate), row.CurrentlyWorking)),
            DateOnly.FromDateTime(now));

        var application = new JobApplication
        {
            PublicId = Guid.NewGuid(),
            CompanyId = bundle.Referral.CompanyId,
            CandidateId = candidate.Id,
            JobRequisitionId = job.Id,
            Stage = "Applied",
            Source = sourceName,
            ReferringEmployeeCode = employee.EmployeeCode,
            CountryCode = NullIfBlank(applicationForm.CountryCode),
            Location = NullIfBlank(applicationForm.City),
            ExperienceYears = years,
            CurrentDesignation = NullIfBlank(currentWork?.JobTitle),
            CurrentCompany = NullIfBlank(currentWork?.Company),
            HighestQualification = NullIfBlank(firstEducation?.Degree),
            Specialization = NullIfBlank(firstEducation?.FieldOfStudy),
            University = NullIfBlank(firstEducation?.Institution),
            Skills = job.Skills,
            CreatedDate = now
        };
        db.JobApplications.Add(application);
        await db.SaveChangesAsync(cancellationToken);
        db.ApplicationStageHistories.Add(new ApplicationStageHistory
        {
            PublicId = Guid.NewGuid(),
            CompanyId = bundle.Referral.CompanyId,
            JobApplicationId = application.Id,
            ToStage = "Applied",
            Reason = "Referral application submitted",
            CreatedDate = now
        });

        await ReplaceChildRowsAsync(candidate, applicationForm, now, cancellationToken);
        await SaveAnswersAsync(bundle.Referral.CompanyId, application.Id, applicationForm, now, cancellationToken);
        db.Set<JobApplicationConsent>().Add(new JobApplicationConsent
        {
            PublicId = Guid.NewGuid(),
            CompanyId = bundle.Referral.CompanyId,
            JobApplicationId = application.Id,
            PolicyVersion = (await TermsAsync(bundle.Referral.CompanyId, cancellationToken)).Version,
            Accepted = true,
            AcceptedAt = now,
            IpAddress = string.IsNullOrWhiteSpace(ip) ? null : ip.Trim()[..Math.Min(ip.Trim().Length, 64)],
            CreatedDate = now
        });

        if (draft.ResumeFileId is long fileId)
        {
            candidate.ResumeFileId = fileId;
            var already = await db.CandidateDocuments.IgnoreQueryFilters().AnyAsync(row =>
                row.CompanyId == candidate.CompanyId && row.CandidateId == candidate.Id && row.FileStorageId == fileId && !row.IsDeleted, cancellationToken);
            if (!already)
            {
                db.CandidateDocuments.Add(new CandidateDocument
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = candidate.CompanyId,
                    CandidateId = candidate.Id,
                    DocumentType = "Resume",
                    DocumentName = draft.ResumeFileName ?? "Resume",
                    FileStorageId = fileId,
                    Status = "Pending",
                    CreatedDate = now
                });
            }
        }

        var account = await FindAccountAsync(bundle.Referral.CompanyId, email, cancellationToken);
        if (account is not null)
        {
            account.CandidateId = candidate.Id;
            account.ModifiedDate = now;
        }

        bundle.Referral.CandidateId = candidate.Id;
        bundle.Referral.JobApplicationId = application.Id;
        bundle.Referral.JobRequisitionId = job.Id;
        bundle.Referral.Status = "Application Linked";
        bundle.Referral.ModifiedDate = now;
        draft.Status = "Submitted";
        draft.JobApplicationId = application.Id;
        draft.SubmittedAt = now;
        draft.SessionTokenHash = null;
        draft.SessionExpiresAt = null;
        draft.LastStep = 8;
        draft.ModifiedDate = now;

        db.AtsAudits.Add(new AtsAudit
        {
            PublicId = Guid.NewGuid(),
            CompanyId = bundle.Referral.CompanyId,
            Category = "Applicant",
            EntityPublicId = application.PublicId,
            Action = "ReferralSubmit",
            UpdatedJson = bundle.Referral.PublicId.ToString(),
            CreatedDate = now
        });
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return new ReferralSubmitResult(application.PublicId, job.JobCode, "Application submitted.");
    }

    async Task<(bool Accepted, string Url)> SendInvitationAsync(EmployeeReferral referral, CancellationToken cancellationToken)
    {
        var days = ReferralApplicationCatalog.ExpiryDays(await ConfigAsync(referral.CompanyId, cancellationToken));
        var raw = ReferralApplicationRules.NewToken();
        var invitation = await db.Set<ReferralInvitation>().IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.EmployeeReferralId == referral.Id && !row.IsDeleted, cancellationToken);
        if (invitation is null)
        {
            invitation = new ReferralInvitation
            {
                PublicId = Guid.NewGuid(),
                CompanyId = referral.CompanyId,
                EmployeeReferralId = referral.Id,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = referral.CreatedBy
            };
            db.Set<ReferralInvitation>().Add(invitation);
        }
        invitation.TokenHash = ReferralApplicationRules.HashToken(raw);
        invitation.ExpiresAt = DateTime.UtcNow.AddDays(days);
        invitation.ModifiedDate = DateTime.UtcNow;
        invitation.SentAt = DateTime.UtcNow;

        var job = await LoadJobAsync(referral, cancellationToken);
        var referrer = await db.Employees.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.Id == referral.ReferrerEmployeeId)
            .Select(row => (row.FirstName + " " + row.LastName).Trim())
            .FirstOrDefaultAsync(cancellationToken);
        var url = $"{appOptions.Value.PublicUrl.TrimEnd('/')}/apply/{raw}";
        var html = EmailNotificationTemplates.RenderReferralInvitation(
            referral.CandidateName,
            string.IsNullOrWhiteSpace(referrer) ? "An employee" : referrer,
            job.Card.Title,
            job.Card.JobCode,
            url,
            $"{invitation.ExpiresAt:dd MMM yyyy} UTC");
        var accepted = false;
        if (!emailSender.IsConfigured)
        {
            invitation.EmailStatus = "Skipped";
            invitation.EmailDetail = "skipped-not-configured";
            logger.LogWarning("Referral invitation for referral {ReferralId} was not emailed because email is not configured.", referral.PublicId);
        }
        else
        {
            try
            {
                await emailSender.SendAsync(referral.CandidateEmail, $"Complete your application — {job.Card.Title}", html, cancellationToken);
                invitation.EmailStatus = "Sent";
                invitation.EmailDetail = null;
                accepted = true;
            }
            catch (Exception ex)
            {
                invitation.EmailStatus = "Failed";
                invitation.EmailDetail = "failed";
                logger.LogWarning(ex, "Referral invitation email failed for referral {ReferralId}", referral.PublicId);
            }
        }
        referral.Status = accepted ? "Invitation Sent" : "Submitted";
        referral.ModifiedDate = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return (accepted, url);
    }

    async Task<ReferralAuthResult> AuthenticateAsync(
        string token, string? password, string? confirm, bool create, CancellationToken cancellationToken)
    {
        var bundle = await LoadByTokenAsync(token, cancellationToken);
        if (bundle.State == "Submitted")
            throw new InvalidOperationException("This application has already been submitted.");
        if (bundle.State == "Expired")
            throw new InvalidOperationException(bundle.Message ?? "This invitation has expired.");
        if (bundle.State == "Closed")
            throw new InvalidOperationException(bundle.Message ?? "This job is no longer accepting applications.");
        var problem = ReferralApplicationRules.PasswordProblem(password);
        if (problem is not null) throw new InvalidOperationException(problem);
        if (!string.Equals(password, confirm, StringComparison.Ordinal))
            throw new InvalidOperationException("Passwords do not match.");

        var email = bundle.Referral.CandidateEmail.Trim().ToUpperInvariant();
        var account = await FindAccountAsync(bundle.Referral.CompanyId, bundle.Referral.CandidateEmail, cancellationToken);
        if (create)
        {
            if (account is not null)
                throw new InvalidOperationException("An account already exists for this email. Sign in to continue.");
            account = new CandidatePortalAccount
            {
                PublicId = Guid.NewGuid(),
                CompanyId = bundle.Referral.CompanyId,
                NormalizedEmail = email,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
                CreatedDate = DateTime.UtcNow
            };
            db.Set<CandidatePortalAccount>().Add(account);
            await db.SaveChangesAsync(cancellationToken);
        }
        else
        {
            if (account is null || !BCrypt.Net.BCrypt.Verify(password, account.PasswordHash))
                throw new InvalidOperationException("Sign in failed. Check your password and try again.");
        }

        var draft = bundle.Draft ?? await CreateDraftAsync(bundle, account, cancellationToken);
        draft.CandidatePortalAccountId = account.Id;
        var session = ReferralApplicationRules.NewToken();
        draft.SessionTokenHash = ReferralApplicationRules.HashToken(session);
        draft.SessionExpiresAt = DateTime.UtcNow.AddHours(12);
        draft.ModifiedDate = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        bundle = bundle with { Draft = draft };
        var workspace = await BuildWorkspaceAsync(bundle, cancellationToken);
        return new ReferralAuthResult(session, draft.SessionExpiresAt.Value, workspace);
    }

    async Task<ReferralApplicationDraft> CreateDraftAsync(Bundle bundle, CandidatePortalAccount account, CancellationToken cancellationToken)
    {
        var name = bundle.Referral.CandidateName.Trim();
        var space = name.IndexOf(' ');
        var form = new ReferralApplicationForm
        {
            GivenName = space < 0 ? name : name[..space],
            FamilyName = space < 0 ? "" : name[(space + 1)..],
            Phone = bundle.Referral.CandidatePhone
        };
        var draft = new ReferralApplicationDraft
        {
            PublicId = Guid.NewGuid(),
            CompanyId = bundle.Referral.CompanyId,
            EmployeeReferralId = bundle.Referral.Id,
            CandidatePortalAccountId = account.Id,
            FormJson = JsonSerializer.Serialize(form, JsonOptions),
            LastStep = 3,
            Status = "Draft",
            CreatedDate = DateTime.UtcNow
        };
        db.Set<ReferralApplicationDraft>().Add(draft);
        await db.SaveChangesAsync(cancellationToken);
        return draft;
    }

    async Task<Bundle> RequireEditableAsync(string token, string? sessionToken, CancellationToken cancellationToken)
    {
        var bundle = await RequireSessionAsync(token, sessionToken, cancellationToken);
        if (string.Equals(bundle.Draft!.Status, "Submitted", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("This application has already been submitted.");
        if (!bundle.Job.AcceptingApplications)
            throw new InvalidOperationException("This job is no longer accepting applications.");
        return bundle;
    }

    async Task<Bundle> RequireSessionAsync(string token, string? sessionToken, CancellationToken cancellationToken)
    {
        var bundle = await LoadByTokenAsync(token, cancellationToken);
        var draft = bundle.Draft;
        var hash = ReferralApplicationRules.HashToken(sessionToken ?? "");
        if (draft is null || draft.SessionTokenHash is null || draft.SessionExpiresAt is null
            || draft.SessionExpiresAt < DateTime.UtcNow
            || !string.Equals(draft.SessionTokenHash, hash, StringComparison.Ordinal))
            throw new InvalidOperationException("Sign in to continue this application.");
        return bundle;
    }

    async Task<Bundle> LoadByTokenAsync(string token, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token)) throw new KeyNotFoundException("This application link is not valid.");
        var hash = ReferralApplicationRules.HashToken(token.Trim());
        var invitation = await db.Set<ReferralInvitation>().IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.TokenHash == hash && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("This application link is not valid.");
        var referral = await db.EmployeeReferrals.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.Id == invitation.EmployeeReferralId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("This application link is not valid.");
        var draft = await db.Set<ReferralApplicationDraft>().IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.EmployeeReferralId == referral.Id && !row.IsDeleted, cancellationToken);
        var job = await LoadJobAsync(referral, cancellationToken);
        var employee = await db.Employees.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == referral.ReferrerEmployeeId, cancellationToken);
        string? title = null;
        if (employee?.DesignationId is long designationId)
        {
            title = await db.Designations.IgnoreQueryFilters().AsNoTracking()
                .Where(row => row.Id == designationId && !row.IsDeleted)
                .Select(row => row.Name)
                .FirstOrDefaultAsync(cancellationToken);
        }
        var organization = await db.Companies.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.Id == referral.CompanyId)
            .Select(row => row.Name)
            .FirstOrDefaultAsync(cancellationToken);
        var submitted = draft?.Status == "Submitted" || referral.JobApplicationId is not null;
        var expired = invitation.ExpiresAt < DateTime.UtcNow && !submitted;
        string state;
        string? message = null;
        if (submitted)
        {
            state = "Submitted";
            message = "This application has been submitted.";
        }
        else if (!job.Accepting)
        {
            state = "Closed";
            message = "This job is no longer accepting applications.";
        }
        else if (expired)
        {
            state = "Expired";
            message = "This invitation has expired. Ask the person who referred you to send a new link.";
        }
        else state = "Valid";

        return new Bundle(
            invitation, referral, draft, job.Card, job.Accepting, job.RequisitionId,
            employee is null ? "An employee" : $"{employee.FirstName} {employee.LastName}".Trim(),
            title, organization, state, message);
    }

    async Task<JobContext> LoadJobAsync(EmployeeReferral referral, CancellationToken cancellationToken)
    {
        JobRequisition? requisition = null;
        if (referral.JobRequisitionId is long requisitionId)
            requisition = await db.JobRequisitions.IgnoreQueryFilters().AsNoTracking()
                .FirstOrDefaultAsync(row => row.Id == requisitionId && !row.IsDeleted, cancellationToken);
        JobPosting? posting = null;
        if (referral.JobPostingId is long postingId)
            posting = await db.JobPostings.IgnoreQueryFilters().AsNoTracking()
                .FirstOrDefaultAsync(row => row.Id == postingId && !row.IsDeleted, cancellationToken);
        requisition ??= posting is null ? null : await db.JobRequisitions.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(row => row.CompanyId == referral.CompanyId && row.JobPostingId == posting.Id && !row.IsDeleted, cancellationToken);
        requisition ??= posting is null ? null : await db.JobRequisitions.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(row => row.CompanyId == referral.CompanyId && row.JobCode == posting.JobCode && !row.IsDeleted, cancellationToken);

        string? department = null;
        var departmentId = posting?.DepartmentId ?? requisition?.DepartmentId;
        if (departmentId is long deptId)
            department = await db.Departments.IgnoreQueryFilters().AsNoTracking()
                .Where(row => row.Id == deptId).Select(row => row.Name).FirstOrDefaultAsync(cancellationToken);
        string? location = null;
        var branchId = posting?.BranchId ?? requisition?.BranchId;
        if (branchId is long bid)
        {
            var branch = await db.Branches.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(row => row.Id == bid, cancellationToken);
            location = branch is null ? null : (string.IsNullOrWhiteSpace(branch.City) ? branch.Name : branch.City);
        }
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var postingOpen = posting is null || ((posting.Status == "Published" || posting.Status == "Open")
            && (posting.ClosingDate is null || posting.ClosingDate >= today));
        var jobOpen = requisition is not null
            && !ClosedJobStatuses.Contains(requisition.Status)
            && !ClosedJobStatuses.Contains(requisition.ApprovalStatus ?? "")
            && postingOpen;
        var card = new ReferralJobCard(
            posting?.JobCode ?? requisition?.JobCode ?? "",
            posting?.Title ?? requisition?.Title ?? "Job",
            department,
            location,
            requisition?.EmploymentType ?? posting?.EmploymentType,
            requisition?.WorkMode,
            posting?.Description ?? requisition?.Description,
            posting?.Requirements ?? requisition?.Skills,
            jobOpen);
        return new JobContext(card, jobOpen, requisition?.Id ?? referral.JobRequisitionId ?? 0);
    }

    async Task<ReferralWorkspace> BuildWorkspaceAsync(Bundle bundle, CancellationToken cancellationToken)
    {
        var draft = bundle.Draft ?? throw new InvalidOperationException("Sign in to continue this application.");
        var questions = await LoadQuestionsAsync(bundle.Referral.CompanyId, voluntary: false, cancellationToken);
        var disclosures = await LoadQuestionsAsync(bundle.Referral.CompanyId, voluntary: true, cancellationToken);
        var terms = await TermsAsync(bundle.Referral.CompanyId, cancellationToken);
        var submitted = string.Equals(draft.Status, "Submitted", StringComparison.OrdinalIgnoreCase);
        var percent = submitted ? 100 : (int)Math.Round(Math.Clamp(draft.LastStep, 1, 8) / 8d * 100);
        return new ReferralWorkspace(
            draft.LastStep,
            submitted ? "Submitted" : "Draft",
            percent,
            ReadForm(draft),
            questions,
            disclosures,
            terms,
            draft.ResumeFileName,
            resumes.IsAvailable,
            bundle.Job.JobCode);
    }

    async Task<IReadOnlyList<ReferralQuestionDto>> LoadQuestionsAsync(long companyId, bool voluntary, CancellationToken cancellationToken)
    {
        var category = voluntary ? "VoluntaryDisclosure" : "ApplicationQuestion";
        var rows = await ConfigAsync(companyId, cancellationToken);
        return rows.Where(row => row.Category == category && row.IsActive)
            .OrderBy(row => row.SortOrder)
            .Select(MapQuestion)
            .ToList();
    }

    static ReferralQuestionDto MapQuestion(AtsConfigItem row)
    {
        var type = "text";
        var required = false;
        var help = "";
        var options = new List<string>();
        try
        {
            using var json = JsonDocument.Parse(string.IsNullOrWhiteSpace(row.PayloadJson) ? "{}" : row.PayloadJson);
            var root = json.RootElement;
            if (root.TryGetProperty("type", out var typeNode)) type = typeNode.GetString() ?? type;
            if (root.TryGetProperty("required", out var requiredNode) && requiredNode.ValueKind is JsonValueKind.True or JsonValueKind.False)
                required = requiredNode.GetBoolean();
            if (root.TryGetProperty("help", out var helpNode)) help = helpNode.GetString() ?? "";
            if (root.TryGetProperty("options", out var optionsNode) && optionsNode.ValueKind == JsonValueKind.Array)
                options.AddRange(optionsNode.EnumerateArray().Select(item => item.GetString() ?? "").Where(item => item.Length > 0));
        }
        catch (JsonException)
        {
            type = "text";
        }
        var voluntary = row.Category == "VoluntaryDisclosure";
        if (voluntary) required = false;
        if (type == "yesno" && options.Count == 0) options.AddRange(["Yes", "No"]);
        return new ReferralQuestionDto(row.Code, row.Name, help, type, required, voluntary, options);
    }

    async Task<ReferralTermsDto> TermsAsync(long companyId, CancellationToken cancellationToken)
    {
        var rows = await ConfigAsync(companyId, cancellationToken);
        var row = rows.FirstOrDefault(item => item.Category == "CareerTerms" && item.Code == "TERMS" && item.IsActive);
        if (row is null) return new ReferralTermsDto("1", "By submitting this application you confirm the information is accurate.");
        try
        {
            using var json = JsonDocument.Parse(row.PayloadJson);
            var version = json.RootElement.TryGetProperty("version", out var versionNode) ? versionNode.GetString() : "1";
            var text = json.RootElement.TryGetProperty("text", out var textNode) ? textNode.GetString() : row.Name;
            return new ReferralTermsDto(string.IsNullOrWhiteSpace(version) ? "1" : version, string.IsNullOrWhiteSpace(text) ? row.Name : text);
        }
        catch (JsonException)
        {
            return new ReferralTermsDto("1", row.Name);
        }
    }

    async Task<List<AtsConfigItem>> ConfigAsync(long companyId, CancellationToken cancellationToken) =>
        await db.AtsConfigItems.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted)
            .ToListAsync(cancellationToken);

    async Task<string> SourceNameAsync(long companyId, CancellationToken cancellationToken)
    {
        var rows = await ConfigAsync(companyId, cancellationToken);
        return rows.FirstOrDefault(row => row.Category == "Source" && row.Code == ReferralApplicationRules.InternalReferralSourceCode && row.IsActive)?.Name
            ?? ReferralApplicationRules.InternalReferralSourceName;
    }

    async Task<string> CurrentLinkStatusAsync(EmployeeReferral referral, CancellationToken cancellationToken)
    {
        var invitation = await db.Set<ReferralInvitation>().IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(row => row.EmployeeReferralId == referral.Id && !row.IsDeleted, cancellationToken);
        var draft = await db.Set<ReferralApplicationDraft>().IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(row => row.EmployeeReferralId == referral.Id && !row.IsDeleted, cancellationToken);
        var submitted = draft?.Status == "Submitted" || referral.JobApplicationId is not null;
        return ReferralApplicationRules.LinkStatus(new ReferralLinkInput(
            invitation is not null,
            invitation?.EmailStatus == "Sent",
            invitation is not null && invitation.ExpiresAt < DateTime.UtcNow && !submitted,
            draft is not null && !submitted,
            submitted,
            invitation is null && (referral.CandidateId is not null || referral.JobApplicationId is not null)));
    }

    async Task<CandidatePortalAccount?> FindAccountAsync(long companyId, string email, CancellationToken cancellationToken)
    {
        var normalized = email.Trim().ToUpperInvariant();
        return await db.Set<CandidatePortalAccount>().IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.CompanyId == companyId && row.NormalizedEmail == normalized && !row.IsDeleted, cancellationToken);
    }

    async Task<ReferralSubmitResult> ExistingSubmitResultAsync(long companyId, long applicationId, CancellationToken cancellationToken)
    {
        var app = await db.JobApplications.IgnoreQueryFilters().AsNoTracking()
            .FirstAsync(row => row.Id == applicationId && row.CompanyId == companyId, cancellationToken);
        var code = await db.JobRequisitions.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.Id == app.JobRequisitionId)
            .Select(row => row.JobCode)
            .FirstAsync(cancellationToken);
        return new ReferralSubmitResult(app.PublicId, code, "Application submitted.");
    }

    async Task ReplaceChildRowsAsync(Candidate candidate, ReferralApplicationForm form, DateTime now, CancellationToken cancellationToken)
    {
        var work = await db.Set<CandidateWorkExperience>().IgnoreQueryFilters()
            .Where(row => row.CandidateId == candidate.Id && !row.IsDeleted).ToListAsync(cancellationToken);
        foreach (var row in work) { row.IsDeleted = true; row.DeletedDate = now; }
        var education = await db.Set<CandidateEducation>().IgnoreQueryFilters()
            .Where(row => row.CandidateId == candidate.Id && !row.IsDeleted).ToListAsync(cancellationToken);
        foreach (var row in education) { row.IsDeleted = true; row.DeletedDate = now; }
        var languages = await db.Set<CandidateLanguage>().IgnoreQueryFilters()
            .Where(row => row.CandidateId == candidate.Id && !row.IsDeleted).ToListAsync(cancellationToken);
        foreach (var row in languages) { row.IsDeleted = true; row.DeletedDate = now; }

        var order = 0;
        foreach (var item in form.Work.Where(row => !string.IsNullOrWhiteSpace(row.JobTitle) && !string.IsNullOrWhiteSpace(row.Company)))
        {
            db.Set<CandidateWorkExperience>().Add(new CandidateWorkExperience
            {
                PublicId = Guid.NewGuid(),
                CompanyId = candidate.CompanyId,
                CandidateId = candidate.Id,
                JobTitle = item.JobTitle!.Trim(),
                Employer = item.Company!.Trim(),
                Location = NullIfBlank(item.Location),
                StartDate = ParseDate(item.StartDate),
                EndDate = item.CurrentlyWorking ? null : ParseDate(item.EndDate),
                IsCurrent = item.CurrentlyWorking,
                Description = NullIfBlank(item.Description),
                SortOrder = order++,
                CreatedDate = now
            });
        }
        order = 0;
        foreach (var item in form.Education.Where(row => !string.IsNullOrWhiteSpace(row.Institution) && !string.IsNullOrWhiteSpace(row.Degree)))
        {
            db.Set<CandidateEducation>().Add(new CandidateEducation
            {
                PublicId = Guid.NewGuid(),
                CompanyId = candidate.CompanyId,
                CandidateId = candidate.Id,
                Institution = item.Institution!.Trim(),
                Degree = item.Degree!.Trim(),
                FieldOfStudy = NullIfBlank(item.FieldOfStudy),
                Grade = NullIfBlank(item.Grade),
                StartDate = ParseDate(item.StartDate),
                EndDate = ParseDate(item.EndDate),
                SortOrder = order++,
                CreatedDate = now
            });
        }
        order = 0;
        foreach (var item in form.Languages.Where(row => !string.IsNullOrWhiteSpace(row.Language)))
        {
            db.Set<CandidateLanguage>().Add(new CandidateLanguage
            {
                PublicId = Guid.NewGuid(),
                CompanyId = candidate.CompanyId,
                CandidateId = candidate.Id,
                LanguageName = item.Language!.Trim(),
                ReadingLevel = NullIfBlank(item.Reading),
                SpeakingLevel = NullIfBlank(item.Speaking),
                WritingLevel = NullIfBlank(item.Writing),
                SortOrder = order++,
                CreatedDate = now
            });
        }
    }

    async Task SaveAnswersAsync(long companyId, long applicationId, ReferralApplicationForm form, DateTime now, CancellationToken cancellationToken)
    {
        var questions = await LoadQuestionsAsync(companyId, false, cancellationToken);
        var disclosures = await LoadQuestionsAsync(companyId, true, cancellationToken);
        foreach (var question in questions.Concat(disclosures))
        {
            form.Answers.TryGetValue(question.Code, out var value);
            if (string.IsNullOrWhiteSpace(value)) continue;
            db.Set<JobApplicationAnswer>().Add(new JobApplicationAnswer
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                JobApplicationId = applicationId,
                QuestionCode = question.Code,
                Prompt = question.Prompt,
                Answer = value.Trim(),
                IsVoluntary = question.Voluntary,
                CreatedDate = now
            });
        }
    }

    static List<string> Validate(ReferralApplicationForm form, IReadOnlyList<ReferralQuestionDto> questions, bool hasResume)
    {
        var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(form.GivenName)) problems.Add("Given name is required.");
        if (string.IsNullOrWhiteSpace(form.FamilyName)) problems.Add("Family name is required.");
        if (string.IsNullOrWhiteSpace(form.Phone)) problems.Add("Phone number is required.");
        if (string.IsNullOrWhiteSpace(form.Country)) problems.Add("Country is required.");
        if (string.IsNullOrWhiteSpace(form.AddressLine1)) problems.Add("Address line 1 is required.");
        if (string.IsNullOrWhiteSpace(form.City)) problems.Add("City is required.");
        if (!hasResume) problems.Add("Upload a resume before submitting.");
        if (!form.Work.Any(row => !string.IsNullOrWhiteSpace(row.JobTitle) && !string.IsNullOrWhiteSpace(row.Company)))
            problems.Add("Add at least one work experience.");
        if (!form.Education.Any(row => !string.IsNullOrWhiteSpace(row.Institution) && !string.IsNullOrWhiteSpace(row.Degree)))
            problems.Add("Add at least one education record.");
        var missing = ReferralApplicationRules.MissingRequiredAnswers(
            questions.Select(row => new ReferralQuestionCheck(row.Code, row.Prompt, row.Required)),
            form.Answers);
        foreach (var prompt in missing) problems.Add($"Answer required: {prompt}");
        if (!form.AcceptTerms) problems.Add("Accept the terms to submit your application.");
        return problems;
    }

    static void ApplyProfile(Candidate candidate, ReferralApplicationForm form, string source)
    {
        candidate.FirstName = form.GivenName!.Trim();
        candidate.LastName = string.IsNullOrWhiteSpace(form.FamilyName) ? "-" : form.FamilyName.Trim();
        candidate.PreferredName = NullIfBlank(form.PreferredName);
        candidate.Phone = form.Phone?.Trim();
        candidate.Country = NullIfBlank(form.Country);
        candidate.AddressLine1 = NullIfBlank(form.AddressLine1);
        candidate.AddressLine2 = NullIfBlank(form.AddressLine2);
        candidate.City = NullIfBlank(form.City);
        candidate.StateRegion = NullIfBlank(form.State);
        candidate.PostalCode = NullIfBlank(form.PostalCode);
        candidate.Source = source;
        var current = form.Work.FirstOrDefault(row => row.CurrentlyWorking) ?? form.Work.FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(current?.Company)) candidate.CurrentEmployer = current.Company.Trim();
    }

    static ReferralApplicationForm ReadForm(ReferralApplicationDraft draft)
    {
        if (string.IsNullOrWhiteSpace(draft.FormJson)) return new ReferralApplicationForm();
        try
        {
            var form = JsonSerializer.Deserialize<ReferralApplicationForm>(draft.FormJson, JsonOptions) ?? new ReferralApplicationForm();
            form.Work ??= [];
            form.Education ??= [];
            form.Languages ??= [];
            form.Skills ??= [];
            form.Certifications ??= [];
            form.AutoFilledFields ??= [];
            form.Answers = new Dictionary<string, string?>(form.Answers ?? new Dictionary<string, string?>(), StringComparer.OrdinalIgnoreCase);
            return form;
        }
        catch (JsonException)
        {
            return new ReferralApplicationForm();
        }
    }

    static DateOnly? ParseDate(string? value) =>
        DateOnly.TryParse(value, out var date) ? date : null;

    static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    static string SafeFileName(string fileName)
    {
        var name = Path.GetFileName(fileName);
        return name.Length <= 260 ? name : name[..260];
    }

    sealed record JobContext(ReferralJobCard Card, bool Accepting, long RequisitionId);

    sealed record Bundle(
        ReferralInvitation Invitation,
        EmployeeReferral Referral,
        ReferralApplicationDraft? Draft,
        ReferralJobCard Job,
        bool Accepting,
        long JobRequisitionId,
        string? ReferrerName,
        string? ReferrerTitle,
        string? Organization,
        string State,
        string? Message);
}

public sealed class UnsupportedResumeTextExtractor : IResumeTextExtractor
{
    public bool IsAvailable => false;

    public Task<string?> ExtractAsync(Stream content, string fileName, CancellationToken cancellationToken) =>
        Task.FromResult<string?>(null);
}
