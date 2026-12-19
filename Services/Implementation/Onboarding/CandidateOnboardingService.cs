using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Hrms.Constant.Notification;
using Hrms.Constant.Options;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Common;
using Hrms.Models.Employees;
using Hrms.Models.Onboarding;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Hrms.Services.Implementation.CandidateOnboarding;

public sealed class CandidateOnboardingService(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    IEmployeeDirectoryService employees,
    IEmailSender emailSender,
    IOptions<AppOptions> appOptions,
    IWebHostEnvironment env,
    ILogger<CandidateOnboardingService> logger) : ICandidateOnboardingService
{
    static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    static readonly Regex PersonName = new(@"^[A-Za-z]+(?:[ '\-][A-Za-z]+)*$", RegexOptions.Compiled);
    static readonly Regex TemplateName = new(@"^[A-Za-z0-9]+(?:[ '\- ][A-Za-z0-9]+)*$", RegexOptions.Compiled);
    static readonly Regex YoutubeId = new(@"(?:youtu\.be/|youtube\.com/(?:embed/|shorts/|live/|v/)|[?&]v=)([A-Za-z0-9_-]{11})", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public Task<CandOnboardAccessDto> GetAccessContextAsync(CancellationToken cancellationToken)
        => Task.FromResult(new CandOnboardAccessDto(true, true, true, true, true));

    public async Task<CandOnboardLookupsDto> GetLookupsAsync(CancellationToken cancellationToken)
    {
        var companies = await db.Companies.AsNoTracking().Where(row => row.IsActive)
            .OrderBy(row => row.Name)
            .Select(row => new CandCompanyDto(
                row.PublicId, row.Name, row.Code,
                LocationOf(row.AddressLine1, row.City, row.State, row.PostalCode, row.Country),
                row.Country, row.City, row.State, row.AddressLine1, row.PostalCode))
            .ToListAsync(cancellationToken);
        var departments = await (
            from row in db.Departments.AsNoTracking()
            join org in db.Companies.AsNoTracking() on row.CompanyId equals org.Id
            where row.IsActive
            orderby org.Name, row.Name
            select new CandLookupItemDto(row.PublicId, row.Name, org.PublicId)
        ).ToListAsync(cancellationToken);
        var designations = await (
            from row in db.Designations.AsNoTracking()
            join org in db.Companies.AsNoTracking() on row.CompanyId equals org.Id
            where row.IsActive
            orderby org.Name, row.Name
            select new CandLookupItemDto(row.PublicId, row.Name, org.PublicId)
        ).ToListAsync(cancellationToken);
        var shifts = await (
            from row in db.Shifts.AsNoTracking()
            join org in db.Companies.AsNoTracking() on row.CompanyId equals org.Id
            where row.IsActive
            orderby org.Name, row.Name
            select new CandLookupItemDto(row.PublicId, row.Name, org.PublicId)
        ).ToListAsync(cancellationToken);
        var locations = await (
            from row in db.Branches.AsNoTracking()
            join org in db.Companies.AsNoTracking() on row.CompanyId equals org.Id
            where row.IsActive
            orderby org.Name, row.Name
            select new CandLookupItemDto(row.PublicId, row.Name, org.PublicId)
        ).ToListAsync(cancellationToken);
        // Reporting-manager picker: team leads, manager designations, and Flow demo logins
        // (e.g. flow.projectmanager@localhost, flow.teamlead@localhost).
        var managerRows = await (
            from row in db.Employees.AsNoTracking()
            join org in db.Companies.AsNoTracking() on row.CompanyId equals org.Id
            join des in db.Designations.AsNoTracking() on row.DesignationId equals des.Id into desJoin
            from des in desJoin.DefaultIfEmpty()
            join user in db.Users.AsNoTracking() on row.Id equals user.EmployeeId into userJoin
            from user in userJoin.DefaultIfEmpty()
            where row.IsActive
            orderby row.FirstName, row.LastName
            select new
            {
                row.PublicId,
                Name = (row.FirstName + " " + row.LastName).Trim(),
                OrgId = org.PublicId,
                row.IsTeamLead,
                row.WorkEmail,
                row.PersonalEmail,
                UserEmail = user != null ? user.Email : null,
                DesignationIsLead = des != null && des.IsLead,
                DesignationName = des != null ? des.Name : null,
            }
        ).ToListAsync(cancellationToken);
        var managers = managerRows
            .Select(row =>
            {
                var title = row.DesignationName ?? string.Empty;
                var email = FirstEmail(row.UserEmail, row.WorkEmail, row.PersonalEmail);
                var isManagerial =
                    row.IsTeamLead
                    || row.DesignationIsLead
                    || title.Contains("Manager", StringComparison.OrdinalIgnoreCase)
                    || title.Contains("Lead", StringComparison.OrdinalIgnoreCase)
                    || IsFlowTestManagerEmail(email)
                    || IsFlowTestManagerEmail(row.Name);
                return new CandLookupItemDto(row.PublicId, row.Name, row.OrgId, isManagerial, email);
            })
            .ToList();
        return new CandOnboardLookupsDto(companies, departments, designations, shifts, locations, managers);
    }

    public async Task<IReadOnlyList<CandOnboardPolicyDto>> ListPoliciesAsync(CancellationToken cancellationToken)
    {
        var rows = await db.CandidateOnboardingPolicies.AsNoTracking()
            .OrderBy(row => row.DisplayOrder).ThenBy(row => row.Title)
            .ToListAsync(cancellationToken);
        return await MapPoliciesAsync(rows, cancellationToken);
    }

    public async Task<CandOnboardPolicyDto> GetPolicyAsync(Guid id, CancellationToken cancellationToken)
        => (await MapPoliciesAsync([await RequirePolicyAsync(id, cancellationToken)], cancellationToken)).Single();

    public async Task<CandOnboardPolicyDto> CreatePolicyAsync(CreateCandOnboardPolicyDto dto, CancellationToken cancellationToken)
    {
        ValidatePolicy(dto);
        var company = await RequireCompanyAsync(dto.OrganizationCompanyGuid, cancellationToken);
        var row = new CandidateOnboardingPolicy
        {
            PublicId = Guid.NewGuid(),
            CompanyId = company.Id,
            Title = dto.Title.Trim(),
            Category = EmptyToNull(dto.Category),
            ContentHtml = dto.ContentHtml.Trim(),
            PolicyVersion = 1,
            IsMandatory = dto.IsMandatory,
            DisplayOrder = Math.Max(1, dto.DisplayOrder),
            IsActive = dto.IsActive,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.CandidateOnboardingPolicies.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return (await MapPoliciesAsync([row], cancellationToken)).Single();
    }

    public async Task<IReadOnlyList<CandOnboardPolicyDto>> CreatePoliciesBatchAsync(CreateCandOnboardPolicyBatchDto dto, CancellationToken cancellationToken)
    {
        RequireCompanyGuid(dto.OrganizationCompanyGuid);
        var sections = (dto.Sections ?? [])
            .Where(section => !string.IsNullOrWhiteSpace(section.Title) && !string.IsNullOrWhiteSpace(section.ContentHtml))
            .ToList();
        if (sections.Count == 0)
            throw new InvalidOperationException("Add at least one policy section with title and content.");
        var created = new List<CandOnboardPolicyDto>();
        var order = dto.StartingDisplayOrder > 0 ? dto.StartingDisplayOrder : 1;
        foreach (var section in sections)
        {
            created.Add(await CreatePolicyAsync(new CreateCandOnboardPolicyDto
            {
                OrganizationCompanyGuid = dto.OrganizationCompanyGuid,
                Title = section.Title,
                ContentHtml = section.ContentHtml,
                Category = dto.Category,
                IsMandatory = dto.IsMandatory,
                DisplayOrder = order++,
                IsActive = dto.IsActive
            }, cancellationToken));
        }
        return created;
    }

    public async Task<CandOnboardPolicyDto> UpdatePolicyAsync(Guid id, UpdateCandOnboardPolicyDto dto, CancellationToken cancellationToken)
    {
        ValidatePolicy(dto);
        var row = await RequirePolicyAsync(id, cancellationToken);
        var company = await RequireCompanyAsync(dto.OrganizationCompanyGuid, cancellationToken);
        var contentChanged = !string.Equals(row.ContentHtml, dto.ContentHtml.Trim(), StringComparison.Ordinal)
            || !string.Equals(row.Title, dto.Title.Trim(), StringComparison.Ordinal);
        row.CompanyId = company.Id;
        row.Title = dto.Title.Trim();
        row.Category = EmptyToNull(dto.Category);
        row.ContentHtml = dto.ContentHtml.Trim();
        row.IsMandatory = dto.IsMandatory;
        row.DisplayOrder = Math.Max(1, dto.DisplayOrder);
        row.IsActive = dto.IsActive;
        if (dto.IncrementVersion && contentChanged)
            row.PolicyVersion = Math.Max(1, row.PolicyVersion) + 1;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return (await MapPoliciesAsync([row], cancellationToken)).Single();
    }

    public async Task DeletePolicyAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await RequirePolicyAsync(id, cancellationToken);
        row.IsDeleted = true;
        row.IsActive = false;
        row.DeletedDate = DateTime.UtcNow;
        row.DeletedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CandOnboardQuizDto>> ListQuizzesAsync(CancellationToken cancellationToken)
    {
        var rows = await db.CandidateOnboardingQuizzes.AsNoTracking()
            .OrderBy(row => row.Title)
            .ToListAsync(cancellationToken);
        return await MapQuizzesAsync(rows, cancellationToken);
    }

    public async Task<CandOnboardQuizDto> GetQuizAsync(Guid id, CancellationToken cancellationToken)
        => (await MapQuizzesAsync([await RequireQuizAsync(id, cancellationToken)], cancellationToken)).Single();

    public async Task<CandOnboardQuizDto> CreateQuizAsync(CreateCandOnboardQuizDto dto, CancellationToken cancellationToken)
    {
        await ValidateQuizAsync(dto, cancellationToken);
        var company = await RequireCompanyAsync(dto.OrganizationCompanyGuid, cancellationToken);
        var row = new CandidateOnboardingQuiz
        {
            PublicId = Guid.NewGuid(),
            CompanyId = company.Id,
            Title = dto.Title.Trim(),
            Instructions = EmptyToNull(dto.Instructions),
            PassingPercent = dto.PassingPercent,
            MaxAttempts = dto.MaxAttempts,
            ShuffleQuestions = dto.ShuffleQuestions,
            ShuffleOptions = dto.ShuffleOptions,
            ShowScore = dto.ShowScore,
            ShowAnswers = dto.ShowAnswers,
            QuestionsJson = SerializeQuestions(dto.PolicyGuid, dto.Questions),
            IsActive = dto.IsActive,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.CandidateOnboardingQuizzes.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return (await MapQuizzesAsync([row], cancellationToken)).Single();
    }

    public async Task<CandOnboardQuizDto> UpdateQuizAsync(Guid id, UpdateCandOnboardQuizDto dto, CancellationToken cancellationToken)
    {
        await ValidateQuizAsync(dto, cancellationToken);
        var row = await RequireQuizAsync(id, cancellationToken);
        var company = await RequireCompanyAsync(dto.OrganizationCompanyGuid, cancellationToken);
        row.CompanyId = company.Id;
        row.Title = dto.Title.Trim();
        row.Instructions = EmptyToNull(dto.Instructions);
        row.PassingPercent = dto.PassingPercent;
        row.MaxAttempts = dto.MaxAttempts;
        row.ShuffleQuestions = dto.ShuffleQuestions;
        row.ShuffleOptions = dto.ShuffleOptions;
        row.ShowScore = dto.ShowScore;
        row.ShowAnswers = dto.ShowAnswers;
        row.QuestionsJson = SerializeQuestions(dto.PolicyGuid, dto.Questions);
        row.IsActive = dto.IsActive;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return (await MapQuizzesAsync([row], cancellationToken)).Single();
    }

    public async Task DeleteQuizAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await RequireQuizAsync(id, cancellationToken);
        row.IsDeleted = true;
        row.IsActive = false;
        row.DeletedDate = DateTime.UtcNow;
        row.DeletedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CandOnboardTemplateDto>> ListTemplatesAsync(CancellationToken cancellationToken)
    {
        var rows = await db.CandidateOnboardingTemplates.AsNoTracking()
            .OrderByDescending(row => row.IsDefault).ThenBy(row => row.Name)
            .ToListAsync(cancellationToken);
        return await MapTemplatesAsync(rows, cancellationToken);
    }

    public async Task<CandOnboardTemplateDto> CreateTemplateAsync(CreateCandOnboardTemplateDto dto, CancellationToken cancellationToken)
    {
        ValidateTemplate(dto);
        var company = await RequireCompanyAsync(dto.OrganizationCompanyGuid, cancellationToken);
        await ApplyCompanyMappingsAsync(dto, company.PublicId, cancellationToken);
        if (dto.IsDefault)
            await ClearDefaultAsync(company.Id, null, cancellationToken);
        var row = new CandidateOnboardingTemplate
        {
            PublicId = Guid.NewGuid(),
            CompanyId = company.Id,
            Name = dto.Name.Trim(),
            Description = EmptyToNull(dto.Description),
            IsDefault = dto.IsDefault,
            StepsJson = SerializeSteps(dto.Steps, dto.QuizGuids),
            CandidateOnboardingQuizId = await ResolveQuizPkAsync(dto.QuizGuid ?? dto.QuizGuids.FirstOrDefault(), cancellationToken),
            PassingPercent = dto.PassingPercent,
            MaxQuizAttempts = dto.MaxQuizAttempts,
            RequiredVideoWatchPercent = dto.RequiredVideoWatchPercent,
            IsActive = dto.IsActive,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.CandidateOnboardingTemplates.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await ReplaceTemplateChildrenAsync(row, dto, company.Id, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return (await MapTemplatesAsync([row], cancellationToken)).Single();
    }

    public async Task<CandOnboardTemplateDto> UpdateTemplateAsync(Guid id, UpdateCandOnboardTemplateDto dto, CancellationToken cancellationToken)
    {
        ValidateTemplate(dto);
        var row = await RequireTemplateAsync(id, cancellationToken);
        var company = await RequireCompanyAsync(dto.OrganizationCompanyGuid, cancellationToken);
        await ApplyCompanyMappingsAsync(dto, company.PublicId, cancellationToken);
        if (dto.IsDefault)
            await ClearDefaultAsync(company.Id, row.Id, cancellationToken);
        row.CompanyId = company.Id;
        row.Name = dto.Name.Trim();
        row.Description = EmptyToNull(dto.Description);
        row.IsDefault = dto.IsDefault;
        row.StepsJson = SerializeSteps(dto.Steps, dto.QuizGuids);
        row.CandidateOnboardingQuizId = await ResolveQuizPkAsync(dto.QuizGuid ?? dto.QuizGuids.FirstOrDefault(), cancellationToken);
        row.PassingPercent = dto.PassingPercent;
        row.MaxQuizAttempts = dto.MaxQuizAttempts;
        row.RequiredVideoWatchPercent = dto.RequiredVideoWatchPercent;
        row.IsActive = dto.IsActive;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await ReplaceTemplateChildrenAsync(row, dto, company.Id, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return (await MapTemplatesAsync([row], cancellationToken)).Single();
    }

    public async Task DeleteTemplateAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await RequireTemplateAsync(id, cancellationToken);
        row.IsDeleted = true;
        row.IsActive = false;
        row.DeletedDate = DateTime.UtcNow;
        row.DeletedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<CandOnboardVideoDto> GetVideoAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await db.CandidateOnboardingVideos.AsNoTracking()
            .FirstOrDefaultAsync(item => item.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Video not found.");
        return new CandOnboardVideoDto
        {
            Id = row.PublicId,
            Title = row.Title,
            YoutubeUrl = row.YoutubeUrl,
            RequiredWatchPercent = row.RequiredWatchPercent,
            DisplayOrder = row.DisplayOrder
        };
    }

    public async Task<PagedResult<CandOnboardInvitationListDto>> ListInvitationsAsync(CandOnboardInvitationFilterRequest request, CancellationToken cancellationToken)
    {
        var query = db.CandidateOnboardingInvitations.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(row => row.Status == request.Status);
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(row =>
                row.FirstName.Contains(term) || row.LastName.Contains(term) || row.PersonalEmail.Contains(term));
        }
        var total = await query.CountAsync(cancellationToken);
        var page = Math.Max(1, request.PageNumber);
        var size = Math.Clamp(request.PageSize, 1, 200);
        var rows = await query.OrderByDescending(row => row.CreatedDate)
            .Skip((page - 1) * size).Take(size)
            .ToListAsync(cancellationToken);
        var templateIds = rows.Select(row => row.CandidateOnboardingTemplateId).Distinct().ToList();
        var templates = await db.CandidateOnboardingTemplates.AsNoTracking()
            .Where(row => templateIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        var items = rows.Select(row => new CandOnboardInvitationListDto(
            row.PublicId,
            templates.GetValueOrDefault(row.CandidateOnboardingTemplateId)?.PublicId,
            templates.GetValueOrDefault(row.CandidateOnboardingTemplateId)?.Name,
            row.FirstName, row.LastName, row.PersonalEmail, row.Status, row.ExpiresAt, row.SubmittedAt, row.CreatedDate
        )).ToList();
        return PagedResult<CandOnboardInvitationListDto>.Create(items, total, page, size);
    }

    public async Task<CandOnboardInvitationDto> GetInvitationAsync(Guid id, CancellationToken cancellationToken)
        => await MapInvitationAsync(await RequireInvitationAsync(id, cancellationToken), cancellationToken);

    public async Task<CandOnboardInvitationDto> CreateInvitationAsync(CreateCandOnboardInvitationDto dto, CancellationToken cancellationToken)
    {
        var first = dto.FirstName.Trim();
        var last = dto.LastName.Trim();
        var email = dto.PersonalEmail.Trim().ToLowerInvariant();
        if (!PersonName.IsMatch(first))
            throw new InvalidOperationException("First name can contain letters, spaces, hyphens, and apostrophes only.");
        if (!PersonName.IsMatch(last))
            throw new InvalidOperationException("Last name can contain letters, spaces, hyphens, and apostrophes only.");
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            throw new InvalidOperationException("Enter a valid email address.");
        var templatePublicId = dto.TemplateId ?? dto.TemplateGuid
            ?? throw new InvalidOperationException("An active onboarding template is required.");
        var template = await db.CandidateOnboardingTemplates
            .FirstOrDefaultAsync(row => row.PublicId == templatePublicId && row.IsActive, cancellationToken)
            ?? throw new InvalidOperationException("An active onboarding template is required.");
        var active = await db.CandidateOnboardingInvitations.AnyAsync(
            row => row.PersonalEmail == email && CandOnboardStatuses.ActiveEmail.Contains(row.Status),
            cancellationToken);
        if (active)
            throw new InvalidOperationException("An active onboarding invitation already exists for this email.");
        var days = Math.Clamp(dto.ExpiresInDays ?? 14, 1, 90);
        var row = new CandidateOnboardingInvitation
        {
            PublicId = Guid.NewGuid(),
            CompanyId = template.CompanyId,
            CandidateOnboardingTemplateId = template.Id,
            FirstName = first,
            LastName = last,
            PersonalEmail = email,
            Status = CandOnboardStatuses.Draft,
            ExpiresAt = DateTime.UtcNow.AddDays(days),
            Remarks = EmptyToNull(dto.Remarks),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId,
            LastActivityAt = DateTime.UtcNow
        };
        db.CandidateOnboardingInvitations.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync(row, "Created", null, CandOnboardStatuses.Draft, dto.Remarks, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        if (dto.SendImmediately)
        {
            try
            {
                return (await SendInvitationAsync(row.PublicId, cancellationToken)).Invitation;
            }
            catch
            {
                // Avoid leaving an orphaned Draft that blocks retrying Create & Send with the same email.
                var audits = await db.CandidateOnboardingAudits
                    .Where(a => a.CandidateOnboardingInvitationId == row.Id)
                    .ToListAsync(cancellationToken);
                if (audits.Count > 0)
                    db.CandidateOnboardingAudits.RemoveRange(audits);
                db.CandidateOnboardingInvitations.Remove(row);
                await db.SaveChangesAsync(CancellationToken.None);
                throw;
            }
        }
        return await MapInvitationAsync(row, cancellationToken);
    }

    public async Task<IReadOnlyList<EligibleAcceptedCandidateDto>> ListEligibleAcceptedOffersAsync(CancellationToken cancellationToken)
    {
        var activeStatuses = CandOnboardStatuses.ActiveEmail
            .Concat([CandOnboardStatuses.ConvertedToEmployee])
            .ToHashSet();

        var linkedOfferIds = await db.CandidateOnboardingInvitations.AsNoTracking()
            .Where(row => row.OfferLetterId != null && activeStatuses.Contains(row.Status))
            .Select(row => row.OfferLetterId!.Value)
            .ToListAsync(cancellationToken);
        var linkedOfferSet = linkedOfferIds.ToHashSet();

        var linkedCandidateIds = await db.CandidateOnboardingInvitations.AsNoTracking()
            .Where(row => row.CandidateId != null && activeStatuses.Contains(row.Status))
            .Select(row => row.CandidateId!.Value)
            .ToListAsync(cancellationToken);
        var linkedCandidateSet = linkedCandidateIds.ToHashSet();

        var rows = await (
            from offer in db.OfferLetters.AsNoTracking()
            join candidate in db.Candidates.AsNoTracking() on offer.CandidateId equals candidate.Id
            join dept in db.Departments.AsNoTracking() on offer.DepartmentId equals dept.Id into deptJoin
            from dept in deptJoin.DefaultIfEmpty()
            join desig in db.Designations.AsNoTracking() on offer.DesignationId equals desig.Id into desigJoin
            from desig in desigJoin.DefaultIfEmpty()
            join app in db.JobApplications.AsNoTracking() on offer.JobApplicationId equals app.Id into appJoin
            from app in appJoin.DefaultIfEmpty()
            join req in db.JobRequisitions.AsNoTracking() on app.JobRequisitionId equals req.Id into reqJoin
            from req in reqJoin.DefaultIfEmpty()
            where offer.Status == "Accepted"
                  && offer.CandidateId != null
                  && !offer.IsDeleted
                  && !candidate.IsDeleted
            orderby offer.ModifiedDate descending, offer.CreatedDate descending
            select new
            {
                offer.Id,
                offer.PublicId,
                offer.OfferNumber,
                offer.JoinDate,
                offer.ModifiedDate,
                offer.CreatedDate,
                CandidateId = candidate.Id,
                CandidatePublicId = candidate.PublicId,
                candidate.FirstName,
                candidate.LastName,
                candidate.Email,
                candidate.Phone,
                JobApplicationPublicId = app != null ? (Guid?)app.PublicId : null,
                JobCode = req != null ? req.JobCode : null,
                Designation = desig != null ? desig.Name : null,
                Department = dept != null ? dept.Name : null
            }
        ).ToListAsync(cancellationToken);

        return rows
            .Where(row => !linkedOfferSet.Contains(row.Id) && !linkedCandidateSet.Contains(row.CandidateId))
            .Select(row => new EligibleAcceptedCandidateDto(
                row.PublicId,
                row.OfferNumber,
                row.CandidatePublicId,
                $"{row.FirstName} {row.LastName}".Trim(),
                row.CandidatePublicId.ToString("N")[..8].ToUpperInvariant(),
                row.Email,
                row.Phone,
                row.JobApplicationPublicId,
                row.JobCode,
                row.Designation,
                row.Department,
                row.ModifiedDate ?? row.CreatedDate,
                row.JoinDate,
                "Onboarding Pending"))
            .ToList();
    }

    public async Task<CandOnboardInvitationDto> CreateInvitationFromOfferAsync(CreateInvitationFromOfferDto dto, CancellationToken cancellationToken)
    {
        var offer = await db.OfferLetters
            .FirstOrDefaultAsync(row => row.PublicId == dto.OfferId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Accepted offer not found.");
        if (offer.Status != "Accepted")
            throw new InvalidOperationException("Only accepted offers can be imported into onboarding.");
        if (offer.CandidateId is not long candidateId)
            throw new InvalidOperationException("Offer is not linked to a candidate.");

        var candidate = await db.Candidates.FirstOrDefaultAsync(row => row.Id == candidateId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Candidate not found for this offer.");

        var duplicateOffer = await db.CandidateOnboardingInvitations.AnyAsync(
            row => row.OfferLetterId == offer.Id && CandOnboardStatuses.ActiveEmail.Contains(row.Status),
            cancellationToken);
        if (duplicateOffer)
            throw new InvalidOperationException("An active onboarding invitation already exists for this offer.");

        var duplicateCandidate = await db.CandidateOnboardingInvitations.AnyAsync(
            row => row.CandidateId == candidate.Id && CandOnboardStatuses.ActiveEmail.Contains(row.Status),
            cancellationToken);
        if (duplicateCandidate)
            throw new InvalidOperationException("An active onboarding invitation already exists for this candidate.");

        var email = candidate.Email.Trim().ToLowerInvariant();
        var duplicateEmail = await db.CandidateOnboardingInvitations.AnyAsync(
            row => row.PersonalEmail == email && CandOnboardStatuses.ActiveEmail.Contains(row.Status),
            cancellationToken);
        if (duplicateEmail)
            throw new InvalidOperationException("An active onboarding invitation already exists for this email.");

        var templatePublicId = dto.TemplateId ?? dto.TemplateGuid
            ?? throw new InvalidOperationException("An active onboarding template is required.");
        var template = await db.CandidateOnboardingTemplates
            .FirstOrDefaultAsync(row => row.PublicId == templatePublicId && row.IsActive, cancellationToken)
            ?? throw new InvalidOperationException("An active onboarding template is required.");

        var days = Math.Clamp(dto.ExpiresInDays ?? 14, 1, 90);
        var profile = new Dictionary<string, object?>
        {
            ["phone"] = candidate.Phone,
            ["mobile"] = candidate.Phone,
            ["designation"] = offer.DesignationId,
            ["department"] = offer.DepartmentId,
            ["proposedJoinDate"] = offer.JoinDate?.ToString("yyyy-MM-dd"),
            ["offerNumber"] = offer.OfferNumber,
            ["offerId"] = offer.PublicId.ToString(),
            ["candidateId"] = candidate.PublicId.ToString()
        };

        var row = new CandidateOnboardingInvitation
        {
            PublicId = Guid.NewGuid(),
            CompanyId = template.CompanyId,
            CandidateOnboardingTemplateId = template.Id,
            CandidateId = candidate.Id,
            OfferLetterId = offer.Id,
            JobApplicationId = offer.JobApplicationId,
            FirstName = candidate.FirstName.Trim(),
            LastName = candidate.LastName.Trim(),
            PersonalEmail = email,
            Status = CandOnboardStatuses.Draft,
            ExpiresAt = DateTime.UtcNow.AddDays(days),
            Remarks = EmptyToNull(dto.Remarks),
            ProfileJson = JsonSerializer.Serialize(profile, JsonOptions),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId,
            LastActivityAt = DateTime.UtcNow
        };
        db.CandidateOnboardingInvitations.Add(row);

        if (candidate.Status is not ("Hired" or "OfferAccepted"))
            candidate.Status = "OfferAccepted";

        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync(row, "CreatedFromOffer", null, CandOnboardStatuses.Draft, offer.OfferNumber, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        if (dto.SendImmediately)
        {
            try
            {
                return (await SendInvitationAsync(row.PublicId, cancellationToken)).Invitation;
            }
            catch
            {
                // Avoid leaving an orphaned Draft that blocks retrying Create & Send with the same email.
                var audits = await db.CandidateOnboardingAudits
                    .Where(a => a.CandidateOnboardingInvitationId == row.Id)
                    .ToListAsync(cancellationToken);
                if (audits.Count > 0)
                    db.CandidateOnboardingAudits.RemoveRange(audits);
                db.CandidateOnboardingInvitations.Remove(row);
                await db.SaveChangesAsync(CancellationToken.None);
                throw;
            }
        }
        return await MapInvitationAsync(row, cancellationToken);
    }

    public async Task<CandOnboardSendResultDto> SendInvitationAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await RequireInvitationAsync(id, cancellationToken);
        if (row.Status is CandOnboardStatuses.ConvertedToEmployee or CandOnboardStatuses.Cancelled)
            throw new InvalidOperationException("This invitation cannot be sent.");
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        var portalUrl = $"{appOptions.Value.PublicUrl.TrimEnd('/')}/onboard/{token}";
        await SendInvitationEmailAsync(row, portalUrl, row.Status != CandOnboardStatuses.Draft, cancellationToken);

        row.TokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();
        row.TokenHint = token[..Math.Min(8, token.Length)];
        var from = row.Status;
        row.Status = CandOnboardStatuses.InvitationSent;
        row.LastActivityAt = DateTime.UtcNow;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await AuditAsync(row, "InvitationSent", from, row.Status, null, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return new CandOnboardSendResultDto
        {
            Invitation = await MapInvitationAsync(row, cancellationToken),
            AccessToken = token,
            PortalUrl = portalUrl
        };
    }

    public async Task<CandOnboardInvitationDto> CancelInvitationAsync(Guid id, CandOnboardRemarksDto dto, CancellationToken cancellationToken)
    {
        var row = await RequireInvitationAsync(id, cancellationToken);
        if (row.Status == CandOnboardStatuses.ConvertedToEmployee)
            throw new InvalidOperationException("Converted invitations cannot be cancelled.");
        var from = row.Status;
        row.Status = CandOnboardStatuses.Cancelled;
        row.TokenHash = null;
        row.ReviewerRemarks = EmptyToNull(dto.Remarks);
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await AuditAsync(row, "Cancelled", from, row.Status, dto.Remarks, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await MapInvitationAsync(row, cancellationToken);
    }

    public async Task DeleteInvitationAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await db.CandidateOnboardingInvitations
            .FirstOrDefaultAsync(item => item.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Invitation not found.");
        db.CandidateOnboardingAudits.RemoveRange(db.CandidateOnboardingAudits.Where(item => item.CandidateOnboardingInvitationId == row.Id));
        db.CandidateOnboardingDocuments.RemoveRange(db.CandidateOnboardingDocuments.Where(item => item.CandidateOnboardingInvitationId == row.Id));
        db.CandidateOnboardingPolicyAcks.RemoveRange(db.CandidateOnboardingPolicyAcks.Where(item => item.CandidateOnboardingInvitationId == row.Id));
        db.CandidateOnboardingQuizAttempts.RemoveRange(db.CandidateOnboardingQuizAttempts.Where(item => item.CandidateOnboardingInvitationId == row.Id));
        db.CandidateOnboardingQuizOverrides.RemoveRange(db.CandidateOnboardingQuizOverrides.Where(item => item.CandidateOnboardingInvitationId == row.Id));
        db.CandidateOnboardingVideoProgresses.RemoveRange(db.CandidateOnboardingVideoProgresses.Where(item => item.CandidateOnboardingInvitationId == row.Id));
        db.CandidateOnboardingInvitations.Remove(row);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<CandOnboardInvitationDto> ApproveAsync(Guid id, CandOnboardRemarksDto dto, CancellationToken cancellationToken)
        => ReviewAsync(id, CandOnboardStatuses.Approved, "Approved", dto.Remarks, cancellationToken);

    public Task<CandOnboardInvitationDto> RejectAsync(Guid id, CandOnboardRemarksDto dto, CancellationToken cancellationToken)
        => ReviewAsync(id, CandOnboardStatuses.Rejected, "Rejected", dto.Remarks, cancellationToken);

    public Task<CandOnboardInvitationDto> RequestCorrectionAsync(Guid id, CandOnboardRemarksDto dto, CancellationToken cancellationToken)
        => ReviewAsync(id, CandOnboardStatuses.CorrectionRequired, "CorrectionRequested", dto.Remarks, cancellationToken);

    public async Task<ConvertCandidateResultDto> ConvertToEmployeeAsync(Guid id, ConvertCandidateDto dto, CancellationToken cancellationToken)
    {
        const string temporaryPassword = "atm@123";
        var row = await RequireInvitationAsync(id, cancellationToken);
        var profile = ReadProfile(row.ProfileJson);

        Employee? existing = null;
        if (row.ConvertedEmployeeId is long existingId)
            existing = await db.Employees.FirstOrDefaultAsync(item => item.Id == existingId, cancellationToken);
        existing ??= await db.Employees.FirstOrDefaultAsync(item =>
            (item.WorkEmail != null && item.WorkEmail == row.PersonalEmail)
            || (item.PersonalEmail != null && item.PersonalEmail == row.PersonalEmail), cancellationToken);

        if (existing is not null && row.Status == CandOnboardStatuses.ConvertedToEmployee)
        {
            row.ConvertedEmployeeId = existing.Id;
            ApplyInvitationProfile(existing, profile);
            await EnsureCurrentAddressAsync(existing, profile, cancellationToken);
            var createdLogin = await EnsureConvertedLoginAsync(existing, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            var emailed = createdLogin && await TrySendEmployeeCreatedEmailAsync(row, existing, temporaryPassword, cancellationToken);
            return new ConvertCandidateResultDto(row.PublicId, existing.PublicId, existing.EmployeeCode, true, emailed);
        }

        if (row.Status != CandOnboardStatuses.Approved && row.Status != CandOnboardStatuses.ConvertedToEmployee)
            throw new InvalidOperationException("Only approved invitations can be converted to employees.");
        if (dto.OrganizationId == Guid.Empty || dto.DepartmentId == Guid.Empty || dto.DesignationId == Guid.Empty || dto.ShiftId == Guid.Empty)
            throw new InvalidOperationException("Organization, department, designation and shift are required.");

        var location = await ResolveConvertLocationAsync(dto.OrganizationId, cancellationToken);

        var created = await employees.CreateAsync(new SaveEmployeeDto(
            row.FirstName,
            row.LastName,
            string.IsNullOrWhiteSpace(dto.WorkEmail) ? row.PersonalEmail : dto.WorkEmail.Trim(),
            row.PersonalEmail,
            ProfileText(profile, "phone", "Phone", "mobile", "Mobile"),
            dto.OrganizationId,
            dto.DepartmentId,
            dto.DesignationId,
            location,
            dto.ReportingManagerId,
            null,
            dto.ShiftId,
            dto.JoinDate,
            "Full-time",
            "Probation",
            true,
            temporaryPassword,
            null,
            dto.JoinDate.AddMonths(6),
            null), cancellationToken);

        var employee = await db.Employees.FirstAsync(item => item.PublicId == created.Id, cancellationToken);
        if (!string.IsNullOrWhiteSpace(dto.EmployeeCode))
            employee.EmployeeCode = dto.EmployeeCode.Trim();
        ApplyInvitationProfile(employee, profile);
        await EnsureCurrentAddressAsync(employee, profile, cancellationToken);
        await EnsureConvertedLoginAsync(employee, cancellationToken);

        var from = row.Status;
        row.Status = CandOnboardStatuses.ConvertedToEmployee;
        row.ConvertedEmployeeId = employee.Id;
        row.ConvertedAt = DateTime.UtcNow;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await AuditAsync(row, "ConvertedToEmployee", from, row.Status, employee.EmployeeCode, cancellationToken);

        // Sole hire path: mark ATS candidate/application Hired only after Onboard conversion.
        await MarkAtsHiredAfterConversionAsync(row, cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
        var emailSent = await TrySendEmployeeCreatedEmailAsync(row, employee, temporaryPassword, cancellationToken);
        return new ConvertCandidateResultDto(row.PublicId, employee.PublicId, employee.EmployeeCode, false, emailSent);
    }

    async Task MarkAtsHiredAfterConversionAsync(CandidateOnboardingInvitation invitation, CancellationToken cancellationToken)
    {
        Candidate? candidate = null;
        if (invitation.CandidateId is long candidateId)
            candidate = await db.Candidates.FirstOrDefaultAsync(row => row.Id == candidateId, cancellationToken);
        if (candidate is null && invitation.OfferLetterId is long offerIdForCandidate)
        {
            var offerCandidateId = await db.OfferLetters.AsNoTracking()
                .Where(row => row.Id == offerIdForCandidate)
                .Select(row => row.CandidateId)
                .FirstOrDefaultAsync(cancellationToken);
            if (offerCandidateId is long linkedCandidateId)
                candidate = await db.Candidates.FirstOrDefaultAsync(row => row.Id == linkedCandidateId, cancellationToken);
        }

        if (candidate is not null && candidate.Status != "Hired")
            candidate.Status = "Hired";

        long? applicationId = invitation.JobApplicationId;
        if (applicationId is null && invitation.OfferLetterId is long offerLetterId)
        {
            applicationId = await db.OfferLetters.AsNoTracking()
                .Where(row => row.Id == offerLetterId)
                .Select(row => row.JobApplicationId)
                .FirstOrDefaultAsync(cancellationToken);
        }

        if (applicationId is long appId)
        {
            var app = await db.JobApplications.FirstOrDefaultAsync(row => row.Id == appId, cancellationToken);
            if (app is not null && app.Stage != "Hired")
            {
                var previous = app.Stage;
                app.Stage = "Hired";
                app.ModifiedDate = DateTime.UtcNow;
                app.ModifiedBy = currentUser.UserId;
                db.ApplicationStageHistories.Add(new ApplicationStageHistory
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = app.CompanyId,
                    JobApplicationId = app.Id,
                    FromStage = previous,
                    ToStage = "Hired",
                    Reason = "Converted to employee via Onboard",
                    CreatedDate = DateTime.UtcNow,
                    CreatedBy = currentUser.UserId
                });

                var job = await db.JobRequisitions.FirstOrDefaultAsync(row => row.Id == app.JobRequisitionId, cancellationToken);
                if (job is not null)
                {
                    job.Filled += 1;
                    if (job.Filled >= job.Openings) job.Status = "Closed";
                }
            }
        }
    }

    public async Task<(byte[] Bytes, string ContentType, string FileName)> GenerateHrPackAsync(Guid id, CancellationToken cancellationToken)
    {
        var invitation = await MapInvitationAsync(await RequireInvitationAsync(id, cancellationToken), cancellationToken);
        var html = $"""
            <html><head><meta charset="utf-8"><title>Onboarding pack</title></head>
            <body>
            <h1>{invitation.FirstName} {invitation.LastName}</h1>
            <p>Email: {invitation.PersonalEmail}</p>
            <p>Status: {invitation.Status}</p>
            <p>Template: {invitation.TemplateName}</p>
            <p>Submitted: {invitation.SubmittedAt:yyyy-MM-dd}</p>
            </body></html>
            """;
        var bytes = Encoding.UTF8.GetBytes(html);
        var name = $"{invitation.FirstName}_{invitation.LastName}_OnboardingPack.html".Replace(' ', '_');
        return (bytes, "text/html", name);
    }

    public async Task<(byte[] Bytes, string ContentType, string FileName)> GetInvitationDocumentAsync(Guid id, Guid documentId, CancellationToken cancellationToken)
    {
        var invitation = await RequireInvitationAsync(id, cancellationToken);
        var file = await (
            from doc in db.CandidateOnboardingDocuments.IgnoreQueryFilters().AsNoTracking()
            join storage in db.FileStorages.IgnoreQueryFilters().AsNoTracking() on doc.FileStorageId equals storage.Id
            where doc.CandidateOnboardingInvitationId == invitation.Id && doc.PublicId == documentId && !doc.IsDeleted
            select storage
        ).FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Document not found.");
        var relative = file.LocalRelativePath ?? file.ObjectKey;
        if (string.IsNullOrWhiteSpace(relative))
            throw new KeyNotFoundException("Document file is missing.");
        var path = Path.Combine(env.ContentRootPath, relative.Replace('/', Path.DirectorySeparatorChar));
        if (!System.IO.File.Exists(path))
            throw new KeyNotFoundException("Document file is missing.");
        return (await System.IO.File.ReadAllBytesAsync(path, cancellationToken), file.ContentType ?? "application/octet-stream", file.FileName);
    }

    async Task<CandOnboardInvitationDto> ReviewAsync(Guid id, string status, string action, string? remarks, CancellationToken cancellationToken)
    {
        var row = await RequireInvitationAsync(id, cancellationToken);
        if (!CandOnboardStatuses.Reviewable.Contains(row.Status) && row.Status != CandOnboardStatuses.CorrectionRequired)
            throw new InvalidOperationException("This invitation is not waiting for review.");
        var from = row.Status;
        row.Status = status;
        row.ReviewerRemarks = EmptyToNull(remarks);
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        if (status == CandOnboardStatuses.Approved) row.ApprovedAt = DateTime.UtcNow;
        if (status == CandOnboardStatuses.Rejected) row.RejectedAt = DateTime.UtcNow;
        await AuditAsync(row, action, from, status, remarks, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await MapInvitationAsync(row, cancellationToken);
    }

    async Task ApplyCompanyMappingsAsync(CreateCandOnboardTemplateDto dto, Guid companyPublicId, CancellationToken cancellationToken)
    {
        var policies = (await ListPoliciesAsync(cancellationToken))
            .Where(item => item.IsActive && item.OrganizationCompanyGuid == companyPublicId)
            .OrderBy(item => item.DisplayOrder)
            .ToList();
        dto.PolicyGuids = policies.Select(item => item.Id).ToList();
        var policyIds = dto.PolicyGuids.ToHashSet();
        var quizzes = (await ListQuizzesAsync(cancellationToken))
            .Where(item => item.IsActive && item.OrganizationCompanyGuid == companyPublicId
                && item.PolicyGuid is Guid policy && policyIds.Contains(policy))
            .ToList();
        var mapped = new List<Guid>();
        foreach (var policy in policies)
        {
            var quiz = quizzes.FirstOrDefault(item => item.PolicyGuid == policy.Id);
            if (quiz is not null && !mapped.Contains(quiz.Id))
                mapped.Add(quiz.Id);
        }
        dto.QuizGuids = mapped;
        dto.QuizGuid = mapped.FirstOrDefault();
    }

    async Task ReplaceTemplateChildrenAsync(CandidateOnboardingTemplate template, CreateCandOnboardTemplateDto dto, long companyId, CancellationToken cancellationToken)
    {
        var policies = await db.CandidateOnboardingTemplatePolicies
            .Where(row => row.CandidateOnboardingTemplateId == template.Id).ToListAsync(cancellationToken);
        db.CandidateOnboardingTemplatePolicies.RemoveRange(policies);
        var documents = await db.CandidateOnboardingTemplateDocuments
            .Where(row => row.CandidateOnboardingTemplateId == template.Id).ToListAsync(cancellationToken);
        db.CandidateOnboardingTemplateDocuments.RemoveRange(documents);
        var videos = await db.CandidateOnboardingTemplateVideos
            .Where(row => row.CandidateOnboardingTemplateId == template.Id).ToListAsync(cancellationToken);
        db.CandidateOnboardingTemplateVideos.RemoveRange(videos);

        var order = 1;
        foreach (var policyId in dto.PolicyGuids)
        {
            var policy = await db.CandidateOnboardingPolicies.FirstOrDefaultAsync(row => row.PublicId == policyId, cancellationToken);
            if (policy is null) continue;
            db.CandidateOnboardingTemplatePolicies.Add(new CandidateOnboardingTemplatePolicy
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                CandidateOnboardingTemplateId = template.Id,
                CandidateOnboardingPolicyId = policy.Id,
                SortOrder = order++,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });
        }

        order = 1;
        foreach (var type in dto.RequiredDocumentTypes.Where(item => !string.IsNullOrWhiteSpace(item)))
        {
            db.CandidateOnboardingTemplateDocuments.Add(new CandidateOnboardingTemplateDocument
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                CandidateOnboardingTemplateId = template.Id,
                DocumentType = type.Trim(),
                IsMandatory = true,
                SortOrder = order++,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });
        }

        order = 1;
        foreach (var video in dto.Videos)
        {
            var videoId = await UpsertVideoAsync(video, companyId, order++, cancellationToken);
            db.CandidateOnboardingTemplateVideos.Add(new CandidateOnboardingTemplateVideo
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                CandidateOnboardingTemplateId = template.Id,
                CandidateOnboardingVideoId = videoId,
                SortOrder = video.DisplayOrder > 0 ? video.DisplayOrder : order,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });
        }
    }

    async Task<long> UpsertVideoAsync(CandOnboardTemplateVideoInputDto dto, long companyId, int order, CancellationToken cancellationToken)
    {
        var url = (dto.YoutubeUrl ?? string.Empty).Trim();
        var youtubeId = ExtractYoutubeId(url) ?? throw new InvalidOperationException("Please enter a valid YouTube link.");
        CandidateOnboardingVideo? row = null;
        if (dto.ExistingVideoGuid is Guid existing && existing != Guid.Empty)
            row = await db.CandidateOnboardingVideos.FirstOrDefaultAsync(item => item.PublicId == existing, cancellationToken);
        if (row is null)
        {
            row = new CandidateOnboardingVideo
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId,
                IsActive = true
            };
            db.CandidateOnboardingVideos.Add(row);
        }
        row.Title = string.IsNullOrWhiteSpace(dto.Title) ? "Orientation video" : dto.Title.Trim();
        row.YoutubeUrl = url.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? url : $"https://www.youtube.com/watch?v={youtubeId}";
        row.YoutubeVideoId = youtubeId;
        row.RequiredWatchPercent = Math.Clamp(dto.RequiredWatchPercent, 0, 100);
        row.DisplayOrder = dto.DisplayOrder > 0 ? dto.DisplayOrder : order;
        row.IsMandatory = true;
        row.IsActive = true;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return row.Id;
    }

    async Task ClearDefaultAsync(long companyId, long? exceptId, CancellationToken cancellationToken)
    {
        var rows = await db.CandidateOnboardingTemplates
            .Where(row => row.CompanyId == companyId && row.IsDefault && (exceptId == null || row.Id != exceptId))
            .ToListAsync(cancellationToken);
        foreach (var row in rows)
            row.IsDefault = false;
    }

    async Task AuditAsync(CandidateOnboardingInvitation invitation, string action, string? from, string? to, string? remarks, CancellationToken cancellationToken)
    {
        db.CandidateOnboardingAudits.Add(new CandidateOnboardingAudit
        {
            CompanyId = invitation.CompanyId,
            CandidateOnboardingInvitationId = invitation.Id,
            Action = action,
            ActorType = "HR",
            ActorUserId = currentUser.UserId,
            OldStatus = from,
            NewStatus = to,
            Remarks = EmptyToNull(remarks),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        });
        await Task.CompletedTask;
    }

    async Task<List<CandOnboardPolicyDto>> MapPoliciesAsync(IReadOnlyList<CandidateOnboardingPolicy> rows, CancellationToken cancellationToken)
    {
        var companyIds = rows.Select(row => row.CompanyId).Distinct().ToList();
        var companies = await db.Companies.AsNoTracking()
            .Where(row => companyIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        return rows.Select(row =>
        {
            companies.TryGetValue(row.CompanyId, out var company);
            return new CandOnboardPolicyDto
            {
                Id = row.PublicId,
                OrganizationCompanyGuid = company?.PublicId,
                OrganizationCompanyName = company?.Name,
                OrganizationCompanyCode = company?.Code,
                Title = row.Title,
                Category = row.Category,
                ContentHtml = row.ContentHtml,
                PolicyVersion = row.PolicyVersion,
                IsMandatory = row.IsMandatory,
                DisplayOrder = row.DisplayOrder,
                IsActive = row.IsActive
            };
        }).ToList();
    }

    async Task<List<CandOnboardQuizDto>> MapQuizzesAsync(IReadOnlyList<CandidateOnboardingQuiz> rows, CancellationToken cancellationToken)
    {
        var companyIds = rows.Select(row => row.CompanyId).Distinct().ToList();
        var companies = await db.Companies.AsNoTracking()
            .Where(row => companyIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        var policies = await ListPoliciesAsync(cancellationToken);
        return rows.Select(row =>
        {
            companies.TryGetValue(row.CompanyId, out var company);
            var (policyId, questions) = ParseQuestions(row.QuestionsJson);
            var policy = policyId is Guid pid ? policies.FirstOrDefault(item => item.Id == pid) : null;
            return new CandOnboardQuizDto
            {
                Id = row.PublicId,
                OrganizationCompanyGuid = company?.PublicId,
                OrganizationCompanyName = company?.Name,
                OrganizationCompanyCode = company?.Code,
                PolicyGuid = policyId,
                PolicyTitle = policy?.Title,
                Title = row.Title,
                Instructions = row.Instructions,
                PassingPercent = row.PassingPercent,
                MaxAttempts = row.MaxAttempts,
                ShuffleQuestions = row.ShuffleQuestions,
                ShuffleOptions = row.ShuffleOptions,
                ShowScore = row.ShowScore,
                ShowAnswers = row.ShowAnswers,
                IsActive = row.IsActive,
                Questions = questions
            };
        }).ToList();
    }

    async Task<List<CandOnboardTemplateDto>> MapTemplatesAsync(IReadOnlyList<CandidateOnboardingTemplate> rows, CancellationToken cancellationToken)
    {
        var ids = rows.Select(row => row.Id).ToList();
        var companyIds = rows.Select(row => row.CompanyId).Distinct().ToList();
        var companies = await db.Companies.AsNoTracking()
            .Where(row => companyIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        var policyLinks = await db.CandidateOnboardingTemplatePolicies.AsNoTracking()
            .Where(row => ids.Contains(row.CandidateOnboardingTemplateId))
            .ToListAsync(cancellationToken);
        var policyIds = policyLinks.Select(row => row.CandidateOnboardingPolicyId).Distinct().ToList();
        var policies = await db.CandidateOnboardingPolicies.AsNoTracking()
            .Where(row => policyIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        var docs = await db.CandidateOnboardingTemplateDocuments.AsNoTracking()
            .Where(row => ids.Contains(row.CandidateOnboardingTemplateId))
            .ToListAsync(cancellationToken);
        var videoLinks = await db.CandidateOnboardingTemplateVideos.AsNoTracking()
            .Where(row => ids.Contains(row.CandidateOnboardingTemplateId))
            .ToListAsync(cancellationToken);
        var videoIds = videoLinks.Select(row => row.CandidateOnboardingVideoId).Distinct().ToList();
        var videos = await db.CandidateOnboardingVideos.AsNoTracking()
            .Where(row => videoIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        var quizzes = await db.CandidateOnboardingQuizzes.AsNoTracking().ToDictionaryAsync(row => row.Id, cancellationToken);
        return rows.Select(row =>
        {
            companies.TryGetValue(row.CompanyId, out var company);
            var (steps, extraQuizzes) = ParseSteps(row.StepsJson);
            var policyGuids = policyLinks.Where(item => item.CandidateOnboardingTemplateId == row.Id)
                .OrderBy(item => item.SortOrder)
                .Select(item => policies.GetValueOrDefault(item.CandidateOnboardingPolicyId)?.PublicId)
                .Where(item => item.HasValue).Select(item => item!.Value).ToList();
            var quizGuids = extraQuizzes;
            if (row.CandidateOnboardingQuizId is long quizPk && quizzes.TryGetValue(quizPk, out var quiz) && !quizGuids.Contains(quiz.PublicId))
                quizGuids.Insert(0, quiz.PublicId);
            var videoGuids = videoLinks.Where(item => item.CandidateOnboardingTemplateId == row.Id)
                .OrderBy(item => item.SortOrder)
                .Select(item => videos.GetValueOrDefault(item.CandidateOnboardingVideoId)?.PublicId)
                .Where(item => item.HasValue).Select(item => item!.Value).ToList();
            var required = docs.Where(item => item.CandidateOnboardingTemplateId == row.Id)
                .OrderBy(item => item.SortOrder).Select(item => item.DocumentType).ToList();
            return new CandOnboardTemplateDto
            {
                Id = row.PublicId,
                Name = row.Name,
                Description = row.Description,
                IsDefault = row.IsDefault,
                OrganizationCompanyGuid = company?.PublicId,
                OrganizationCompanyName = company?.Name,
                OrganizationCompanyCode = company?.Code,
                OrganizationLocationDisplay = company is null ? null : LocationOf(company.AddressLine1, company.City, company.State, company.PostalCode, company.Country),
                Steps = steps,
                RequiredDocumentTypes = required,
                PolicyGuids = policyGuids,
                QuizGuid = quizGuids.FirstOrDefault(),
                QuizGuids = quizGuids,
                VideoGuids = videoGuids,
                PassingPercent = row.PassingPercent,
                MaxQuizAttempts = row.MaxQuizAttempts,
                RequiredVideoWatchPercent = row.RequiredVideoWatchPercent,
                IsActive = row.IsActive
            };
        }).ToList();
    }

    async Task<CandOnboardInvitationDto> MapInvitationAsync(CandidateOnboardingInvitation row, CancellationToken cancellationToken)
    {
        var template = await db.CandidateOnboardingTemplates.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == row.CandidateOnboardingTemplateId, cancellationToken);
        var documents = await (
            from doc in db.CandidateOnboardingDocuments.AsNoTracking()
            join file in db.FileStorages.AsNoTracking() on doc.FileStorageId equals file.Id
            where doc.CandidateOnboardingInvitationId == row.Id
            select new CandOnboardDocumentDto(doc.PublicId, doc.DocumentType, file.FileName, file.LocalRelativePath, file.ContentType, file.FileSizeBytes, doc.Status)
        ).ToListAsync(cancellationToken);
        documents = documents.Select(item =>
        {
            var hasFile = !string.IsNullOrWhiteSpace(item.FileName) || !string.IsNullOrWhiteSpace(item.FileUrl);
            return hasFile && string.Equals(item.Status, "Pending", StringComparison.OrdinalIgnoreCase)
                ? item with { Status = "Uploaded" }
                : item;
        }).ToList();
        var acks = await (
            from ack in db.CandidateOnboardingPolicyAcks.AsNoTracking()
            join policy in db.CandidateOnboardingPolicies.AsNoTracking() on ack.CandidateOnboardingPolicyId equals policy.Id
            where ack.CandidateOnboardingInvitationId == row.Id
            select new CandOnboardPolicyAckDto(ack.PublicId, policy.PublicId, ack.PolicyVersion, ack.AcceptedName, ack.AcceptedAt)
        ).ToListAsync(cancellationToken);
        var attempts = await (
            from attempt in db.CandidateOnboardingQuizAttempts.AsNoTracking()
            join quiz in db.CandidateOnboardingQuizzes.AsNoTracking() on attempt.CandidateOnboardingQuizId equals quiz.Id
            where attempt.CandidateOnboardingInvitationId == row.Id
            orderby attempt.AttemptNumber
            select new CandOnboardQuizAttemptDto(attempt.PublicId, quiz.PublicId, attempt.AttemptNumber, attempt.Score, attempt.ScorePercent, attempt.Passed, attempt.CompletedAt)
        ).ToListAsync(cancellationToken);
        var audits = await db.CandidateOnboardingAudits.AsNoTracking()
            .Where(item => item.CandidateOnboardingInvitationId == row.Id)
            .OrderByDescending(item => item.CreatedDate)
            .Select(item => new CandOnboardAuditDto(item.Id, item.Action, item.OldStatus, item.NewStatus, item.Remarks, item.CreatedDate))
            .ToListAsync(cancellationToken);
        Guid? converted = null;
        string? convertedCode = null;
        if (row.ConvertedEmployeeId is long empId)
        {
            var employee = await db.Employees.AsNoTracking()
                .Where(item => item.Id == empId)
                .Select(item => new { item.PublicId, item.EmployeeCode })
                .FirstOrDefaultAsync(cancellationToken);
            converted = employee?.PublicId;
            convertedCode = employee?.EmployeeCode;
        }
        return new CandOnboardInvitationDto
        {
            Id = row.PublicId,
            TemplateId = template?.PublicId,
            TemplateName = template?.Name,
            FirstName = row.FirstName,
            LastName = row.LastName,
            PersonalEmail = row.PersonalEmail,
            Status = row.Status,
            ExpiresAt = row.ExpiresAt,
            Remarks = row.Remarks,
            ReviewerRemarks = row.ReviewerRemarks,
            Profile = ParseProfile(row.ProfileJson),
            OpenedAt = row.OpenedAt,
            SubmittedAt = row.SubmittedAt,
            ApprovedAt = row.ApprovedAt,
            RejectedAt = row.RejectedAt,
            ConvertedEmployeeGuid = converted,
            ConvertedEmployeeCode = convertedCode,
            ConvertedAt = row.ConvertedAt,
            CreatedDate = row.CreatedDate,
            Documents = documents,
            PolicyAcknowledgements = acks,
            QuizAttempts = attempts,
            AuditTrail = audits
        };
    }

    async Task ValidateQuizAsync(CreateCandOnboardQuizDto dto, CancellationToken cancellationToken)
    {
        RequireCompanyGuid(dto.OrganizationCompanyGuid);
        if (dto.PolicyGuid is null || dto.PolicyGuid == Guid.Empty)
            throw new InvalidOperationException("Policy is required.");
        if (string.IsNullOrWhiteSpace(dto.Title))
            throw new InvalidOperationException("Quiz title is required.");
        ValidatePercent(dto.PassingPercent);
        ValidateAttempts(dto.MaxAttempts);
        if (dto.Questions is null || dto.Questions.Count == 0)
            throw new InvalidOperationException("At least one quiz question is required.");
        foreach (var question in dto.Questions)
        {
            if (string.IsNullOrWhiteSpace(question.Text))
                throw new InvalidOperationException("Each question needs text.");
            if (question.Options is null || question.Options.Count < 2)
                throw new InvalidOperationException("Each question needs at least two options.");
            if (question.Options.Any(option => string.IsNullOrWhiteSpace(option.Text)))
                throw new InvalidOperationException("Option text cannot be empty.");
            if (string.IsNullOrWhiteSpace(question.CorrectOptionId)
                || question.Options.All(option => !string.Equals(option.Id, question.CorrectOptionId, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Each question needs a valid correct option.");
        }
        var policy = await GetPolicyAsync(dto.PolicyGuid.Value, cancellationToken);
        if (!policy.IsActive)
            throw new InvalidOperationException("Selected policy is not active.");
        if (policy.OrganizationCompanyGuid != dto.OrganizationCompanyGuid)
            throw new InvalidOperationException("Quiz cannot be associated with a Policy belonging to another Company.");
    }

    static void ValidatePolicy(CreateCandOnboardPolicyDto dto)
    {
        RequireCompanyGuid(dto.OrganizationCompanyGuid);
        if (string.IsNullOrWhiteSpace(dto.Title))
            throw new InvalidOperationException("Policy title is required.");
        if (string.IsNullOrWhiteSpace(dto.ContentHtml))
            throw new InvalidOperationException("Policy content is required.");
    }

    static void ValidateTemplate(CreateCandOnboardTemplateDto dto)
    {
        RequireCompanyGuid(dto.OrganizationCompanyGuid);
        if (string.IsNullOrWhiteSpace(dto.Name) || !TemplateName.IsMatch(dto.Name.Trim()))
            throw new InvalidOperationException("Template name can only contain letters, numbers, spaces, hyphens, and apostrophes.");
        ValidatePercent(dto.PassingPercent);
        ValidateAttempts(dto.MaxQuizAttempts);
        if (dto.Videos is null || dto.Videos.Count == 0 || dto.Videos.All(item => string.IsNullOrWhiteSpace(item.YoutubeUrl)))
            throw new InvalidOperationException("Please enter a valid YouTube link.");
        foreach (var video in dto.Videos.Where(item => !string.IsNullOrWhiteSpace(item.YoutubeUrl)))
        {
            if (ExtractYoutubeId(video.YoutubeUrl) is null)
                throw new InvalidOperationException("Please enter a valid YouTube link.");
        }
    }

    static void RequireCompanyGuid(Guid? id)
    {
        if (id is null || id == Guid.Empty)
            throw new InvalidOperationException("Company is required");
    }

    static void ValidatePercent(decimal value)
    {
        if (value < 0 || value > 100)
            throw new InvalidOperationException("Passing percent must be a whole number between 0 and 100.");
    }

    static void ValidateAttempts(int value)
    {
        if (value is < 1 or > 5)
            throw new InvalidOperationException("Max quiz attempts must be between 1 and 5.");
    }

    async Task<Company> RequireCompanyAsync(Guid? publicId, CancellationToken cancellationToken)
    {
        RequireCompanyGuid(publicId);
        return await db.Companies.FirstOrDefaultAsync(row => row.PublicId == publicId && row.IsActive, cancellationToken)
            ?? throw new InvalidOperationException("Company is required");
    }

    async Task<CandidateOnboardingPolicy> RequirePolicyAsync(Guid id, CancellationToken cancellationToken)
        => await db.CandidateOnboardingPolicies.FirstOrDefaultAsync(row => row.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Policy not found.");

    async Task<CandidateOnboardingQuiz> RequireQuizAsync(Guid id, CancellationToken cancellationToken)
        => await db.CandidateOnboardingQuizzes.FirstOrDefaultAsync(row => row.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Quiz not found.");

    async Task<CandidateOnboardingTemplate> RequireTemplateAsync(Guid id, CancellationToken cancellationToken)
        => await db.CandidateOnboardingTemplates.FirstOrDefaultAsync(row => row.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Template not found.");

    /// <summary>
    /// Convert requires a branch/location PublicId. Prefer an existing active (or any) branch for the org;
    /// if none exist, create a Head Office location so convert is not blocked.
    /// </summary>
    async Task<Guid> ResolveConvertLocationAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        var company = await db.Companies
                .FirstOrDefaultAsync(item => item.PublicId == organizationId && !item.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException("Organization was not found.");

        var existing = await db.Branches.AsNoTracking()
            .Where(item => item.CompanyId == company.Id && !item.IsDeleted)
            .OrderByDescending(item => item.IsActive)
            .ThenByDescending(item => item.IsHeadOffice)
            .ThenBy(item => item.Name)
            .Select(item => (Guid?)item.PublicId)
            .FirstOrDefaultAsync(cancellationToken);
        if (existing is Guid locationId)
            return locationId;

        var branch = new Branch
        {
            PublicId = Guid.NewGuid(),
            CompanyId = company.Id,
            Code = "HO",
            Name = "Head Office",
            IsHeadOffice = true,
            IsActive = true,
            IsDeleted = false,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.Branches.Add(branch);
        await db.SaveChangesAsync(cancellationToken);
        return branch.PublicId;
    }

    async Task<CandidateOnboardingInvitation> RequireInvitationAsync(Guid id, CancellationToken cancellationToken)
        => await db.CandidateOnboardingInvitations.FirstOrDefaultAsync(row => row.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Invitation not found.");

    async Task<long?> ResolveQuizPkAsync(Guid? publicId, CancellationToken cancellationToken)
    {
        if (publicId is null || publicId == Guid.Empty) return null;
        return await db.CandidateOnboardingQuizzes.AsNoTracking()
            .Where(row => row.PublicId == publicId)
            .Select(row => (long?)row.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    static string SerializeQuestions(Guid? policyGuid, List<CandOnboardQuizQuestionDto> questions)
        => JsonSerializer.Serialize(new { policyPublicId = policyGuid, questions }, JsonOptions);

    static (Guid? PolicyId, List<CandOnboardQuizQuestionDto> Questions) ParseQuestions(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return (null, []);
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

    static string SerializeSteps(List<string> steps, List<Guid> quizGuids)
        => JsonSerializer.Serialize(new
        {
            steps = steps.Count == 0 ? new List<string> { "personal", "documents", "policies", "quiz", "video", "review" } : steps,
            quizPublicIds = quizGuids
        }, JsonOptions);

    static (List<string> Steps, List<Guid> Quizzes) ParseSteps(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return (["personal", "documents", "policies", "quiz", "video", "review"], []);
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

    static object? ParseProfile(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<object>(json); }
        catch { return json; }
    }

    static string? ExtractYoutubeId(string? url)
    {
        var trimmed = (url ?? string.Empty).Trim();
        if (Regex.IsMatch(trimmed, @"^[A-Za-z0-9_-]{11}$")) return trimmed;
        var match = YoutubeId.Match(trimmed);
        return match.Success ? match.Groups[1].Value : null;
    }

    static string? LocationOf(string? line, string? city, string? state, string? postal, string? country)
    {
        var parts = new[] { line, city, state, postal, country }.Where(item => !string.IsNullOrWhiteSpace(item));
        var text = string.Join(", ", parts);
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    static string? EmptyToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    static string? FirstEmail(params string?[] values) =>
        values.Select(EmptyToNull).FirstOrDefault(value => value is not null);

    /** Demo Flow accounts used for UAT (dots/underscores ignored): project manager + team lead. */
    static bool IsFlowTestManagerEmail(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var normalized = new string(value.Where(ch => char.IsLetterOrDigit(ch) || ch == '@').ToArray())
            .ToLowerInvariant();
        return normalized.Contains("flowprojectmanager", StringComparison.Ordinal)
            || normalized.Contains("flowteamlead", StringComparison.Ordinal)
            || normalized.Contains("flowmanager", StringComparison.Ordinal)
            || normalized.Contains("projectmanager@", StringComparison.Ordinal)
            || normalized.Contains("teamlead@", StringComparison.Ordinal);
    }

    static JsonElement? ReadProfile(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.Clone();
        }
        catch
        {
            return null;
        }
    }

    static string? ProfileText(JsonElement? root, params string[] names)
    {
        if (root is not JsonElement element || element.ValueKind != JsonValueKind.Object) return null;
        foreach (var name in names)
        {
            if (!element.TryGetProperty(name, out var property)) continue;
            var text = property.ValueKind switch
            {
                JsonValueKind.String => property.GetString(),
                JsonValueKind.Number => property.ToString(),
                _ => null
            };
            if (!string.IsNullOrWhiteSpace(text)) return text.Trim();
        }
        return null;
    }

    static DateOnly? ProfileDate(JsonElement? root, params string[] names)
    {
        var text = ProfileText(root, names);
        if (string.IsNullOrWhiteSpace(text)) return null;
        string[] formats = ["yyyy-MM-dd", "dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "dd MMM yyyy", "d MMMM yyyy", "dd MMMM yyyy"];
        if (DateOnly.TryParseExact(text, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var exact))
            return exact;
        if (DateOnly.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var parsed))
            return parsed;
        return DateOnly.TryParse(text, CultureInfo.GetCultureInfo("en-IN"), DateTimeStyles.AllowWhiteSpaces, out parsed)
            ? parsed
            : null;
    }

    static void ApplyInvitationProfile(Employee employee, JsonElement? profile)
    {
        var phone = ProfileText(profile, "phone", "Phone", "mobile", "Mobile");
        if (!string.IsNullOrWhiteSpace(phone)) employee.Phone = phone;
        var gender = ProfileText(profile, "gender", "Gender");
        if (!string.IsNullOrWhiteSpace(gender)) employee.Gender = gender;
        var dob = ProfileDate(profile, "dateOfBirth", "DateOfBirth", "dob", "Dob");
        if (dob is not null) employee.DateOfBirth = dob;
        var marital = ProfileText(profile, "maritalStatus", "MaritalStatus");
        if (!string.IsNullOrWhiteSpace(marital)) employee.MaritalStatus = marital;
        var nationality = ProfileText(profile, "nationality", "Nationality");
        if (!string.IsNullOrWhiteSpace(nationality)) employee.Nationality = nationality;
        var blood = ProfileText(profile, "bloodGroup", "BloodGroup");
        if (!string.IsNullOrWhiteSpace(blood)) employee.BloodGroup = blood;
        var father = ProfileText(profile, "fatherOrSpouseName", "FatherOrSpouseName");
        if (!string.IsNullOrWhiteSpace(father)) employee.FatherOrSpouseName = father;
        var photo = ProfileText(profile, "photoUrl", "PhotoUrl");
        if (!string.IsNullOrWhiteSpace(photo)) employee.PhotoUrl = photo;
        if (string.IsNullOrWhiteSpace(employee.PersonalEmail))
            employee.PersonalEmail = ProfileText(profile, "email", "Email", "personalEmail", "PersonalEmail");
        var middle = ProfileText(profile, "middleName", "MiddleName");
        if (!string.IsNullOrWhiteSpace(middle)) employee.MiddleName = middle;
    }

    async Task EnsureCurrentAddressAsync(Employee employee, JsonElement? profile, CancellationToken cancellationToken)
    {
        var line1 = ProfileText(profile, "addressLine1", "AddressLine1");
        var line2 = ProfileText(profile, "addressLine2", "AddressLine2");
        var city = ProfileText(profile, "city", "City");
        var state = ProfileText(profile, "state", "State");
        var postal = ProfileText(profile, "postalCode", "PostalCode");
        var country = ProfileText(profile, "country", "Country");
        if (string.IsNullOrWhiteSpace(line1) && string.IsNullOrWhiteSpace(city)) return;
        var exists = await db.EmployeeAddresses.AnyAsync(item => item.EmployeeId == employee.Id, cancellationToken);
        if (exists) return;
        db.EmployeeAddresses.Add(new EmployeeAddress
        {
            PublicId = Guid.NewGuid(),
            CompanyId = employee.CompanyId,
            EmployeeId = employee.Id,
            AddressType = "Present",
            AddressLine1 = line1,
            AddressLine2 = line2,
            City = city,
            State = state,
            PostalCode = postal,
            Country = country,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        });
    }

    async Task<bool> EnsureConvertedLoginAsync(Employee employee, CancellationToken cancellationToken)
    {
        var email = !string.IsNullOrWhiteSpace(employee.WorkEmail) ? employee.WorkEmail.Trim() : employee.PersonalEmail?.Trim();
        if (string.IsNullOrWhiteSpace(email)) return false;
        var normalized = email.ToUpperInvariant();
        var existing = await db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.NormalizedEmail == normalized && !item.IsDeleted, cancellationToken);
        if (existing is not null)
        {
            if (existing.EmployeeId is null) existing.EmployeeId = employee.Id;
            await EnsureSelfServiceRoleAsync(existing, employee.CompanyId, cancellationToken);
            return false;
        }

        var user = new User
        {
            PublicId = Guid.NewGuid(),
            CompanyId = employee.CompanyId,
            Email = email,
            NormalizedEmail = normalized,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("atm@123"),
            FirstName = employee.FirstName,
            LastName = employee.LastName,
            Phone = employee.Phone,
            EmployeeId = employee.Id,
            EmailConfirmed = true,
            IsActive = employee.IsActive,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.Users.Add(user);
        await EnsureSelfServiceRoleAsync(user, employee.CompanyId, cancellationToken);
        return true;
    }

    async Task EnsureSelfServiceRoleAsync(User user, long companyId, CancellationToken cancellationToken)
    {
        var hasRole = user.Id > 0 && await db.UserRoles.IgnoreQueryFilters()
            .AnyAsync(item => item.UserId == user.Id && item.CompanyId == companyId && !item.IsDeleted, cancellationToken);
        if (hasRole) return;

        var roleId = await FindSelfServiceRoleIdAsync(companyId, cancellationToken);
        if (roleId is not long id) return;

        db.UserRoles.Add(new UserRole
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            User = user,
            RoleId = id,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        });
    }

    async Task<long?> FindSelfServiceRoleIdAsync(long companyId, CancellationToken cancellationToken)
    {
        var companyRole = await db.Roles.AsNoTracking()
            .Where(item => item.IsActive && item.CompanyId == companyId
                && (item.NormalizedName == "MEMBER" || item.NormalizedName == "EMPLOYEE"
                    || item.Name == "Member" || item.Name == "Employee"))
            .Select(item => new { item.Id, item.Name, item.NormalizedName })
            .ToListAsync(cancellationToken);
        var match = companyRole.FirstOrDefault(item => item.NormalizedName == "MEMBER" || item.Name == "Member")
            ?? companyRole.FirstOrDefault();
        if (match is not null) return match.Id;

        var anyRole = await db.Roles.AsNoTracking()
            .Where(item => item.IsActive
                && (item.NormalizedName == "MEMBER" || item.NormalizedName == "EMPLOYEE"
                    || item.Name == "Member" || item.Name == "Employee"))
            .Select(item => new { item.Id, item.Name, item.NormalizedName })
            .ToListAsync(cancellationToken);
        return (anyRole.FirstOrDefault(item => item.NormalizedName == "MEMBER" || item.Name == "Member")
            ?? anyRole.FirstOrDefault())?.Id;
    }

    async Task<bool> TrySendEmployeeCreatedEmailAsync(
        CandidateOnboardingInvitation row,
        Employee employee,
        string temporaryPassword,
        CancellationToken cancellationToken)
    {
        if (!emailSender.IsConfigured)
        {
            logger.LogWarning("Convert email skipped; SMTP is not configured. Invitation {InvitationId}.", row.PublicId);
            return false;
        }

        var companyName = await db.Companies.AsNoTracking()
            .Where(item => item.Id == row.CompanyId)
            .Select(item => item.Name)
            .FirstOrDefaultAsync(cancellationToken) ?? "Aetram HRMS";
        var loginUrl = $"{appOptions.Value.PublicUrl.TrimEnd('/')}/login";
        var candidateName = $"{row.FirstName} {row.LastName}".Trim();
        var loginUsername = employee.WorkEmail ?? row.PersonalEmail;

        var template = await (
            from rule in db.NotificationRules.AsNoTracking()
            join tmpl in db.EmailTemplates.AsNoTracking() on rule.EmailTemplateId equals tmpl.Id
            where rule.CompanyId == row.CompanyId
                && rule.TriggerCode == "OnboardingEmployeeCreated"
                && rule.IsActive && !rule.IsDeleted
                && tmpl.IsActive && !tmpl.IsDeleted
            select tmpl
        ).FirstOrDefaultAsync(cancellationToken);
        template ??= await db.EmailTemplates.AsNoTracking()
            .Where(item => item.CompanyId == row.CompanyId
                && item.IsActive && !item.IsDeleted
                && (item.Code == "ONBOARDING_EMPLOYEE_CREATED" || item.Code == "OnboardingEmployeeCreated"))
            .OrderBy(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);

        var subject = ReplaceEmployeeCreatedTokens(
            template?.Subject ?? "Your Aetram HRMS employee account is ready",
            candidateName, row.PersonalEmail, employee.EmployeeCode, loginUsername, temporaryPassword, loginUrl, companyName);
        var body = EmailNotificationTemplates.RenderEmployeeCreated(
            candidateName, employee.EmployeeCode, loginUsername ?? string.Empty, temporaryPassword, loginUrl, companyName);

        try
        {
            await emailSender.SendAsync(row.PersonalEmail, subject, body, cancellationToken);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Convert-to-employee email failed for {Email} (invitation {InvitationId}).", row.PersonalEmail, row.PublicId);
            return false;
        }
    }

    static string ReplaceEmployeeCreatedTokens(
        string template,
        string candidateName,
        string candidateEmail,
        string employeeCode,
        string loginUsername,
        string temporaryPassword,
        string loginUrl,
        string companyName)
    {
        return template
            .Replace("{{CandidateName}}", candidateName, StringComparison.OrdinalIgnoreCase)
            .Replace("{{EmployeeName}}", candidateName, StringComparison.OrdinalIgnoreCase)
            .Replace("{{CandidateEmail}}", candidateEmail, StringComparison.OrdinalIgnoreCase)
            .Replace("{{EmployeeCode}}", employeeCode, StringComparison.OrdinalIgnoreCase)
            .Replace("{{LoginUsername}}", loginUsername, StringComparison.OrdinalIgnoreCase)
            .Replace("{{TemporaryPassword}}", temporaryPassword, StringComparison.OrdinalIgnoreCase)
            .Replace("{{LoginUrl}}", loginUrl, StringComparison.OrdinalIgnoreCase)
            .Replace("{{CompanyName}}", companyName, StringComparison.OrdinalIgnoreCase);
    }

    async Task SendInvitationEmailAsync(
        CandidateOnboardingInvitation row,
        string portalUrl,
        bool resend,
        CancellationToken cancellationToken)
    {
        if (!emailSender.IsConfigured)
            throw new InvalidOperationException(
                "SMTP is not configured. Set Smtp Host, Username, Password and FromAddress in appsettings.Development.local.json.");

        var companyName = await db.Companies.AsNoTracking()
            .Where(item => item.Id == row.CompanyId)
            .Select(item => item.Name)
            .FirstOrDefaultAsync(cancellationToken) ?? "Aetram HRMS";

        var trigger = resend ? "OnboardingInvitationResent" : "OnboardingInvitationSent";
        var templateCodes = resend
            ? new[] { "ONBOARDING_INVITATION_RESENT", "OnboardingInvitationResent" }
            : new[] { "ONBOARDING_INVITATION_SENT", "OnboardingInvitationSent" };

        var template = await (
            from rule in db.NotificationRules.AsNoTracking()
            join tmpl in db.EmailTemplates.AsNoTracking() on rule.EmailTemplateId equals tmpl.Id
            where rule.CompanyId == row.CompanyId
                && rule.TriggerCode == trigger
                && rule.IsActive && !rule.IsDeleted
                && tmpl.IsActive && !tmpl.IsDeleted
            select tmpl
        ).FirstOrDefaultAsync(cancellationToken);

        template ??= await db.EmailTemplates.AsNoTracking()
            .Where(item => item.CompanyId == row.CompanyId
                && item.IsActive && !item.IsDeleted
                && templateCodes.Contains(item.Code))
            .OrderBy(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);

        var candidateName = $"{row.FirstName} {row.LastName}".Trim();
        var expires = row.ExpiresAt.ToLocalTime().ToString("dd MMM yyyy", CultureInfo.InvariantCulture);
        var subject = ReplaceInviteTokens(
            template?.Subject ?? (resend
                ? "Reminder: complete your Aetram HRMS onboarding"
                : "Your Aetram HRMS onboarding invitation"),
            candidateName, row.PersonalEmail, portalUrl, companyName, expires);
        var body = resend
            ? EmailNotificationTemplates.RenderReminder(candidateName, portalUrl, expires)
            : EmailNotificationTemplates.RenderInvitation(candidateName, portalUrl, expires);

        try
        {
            await emailSender.SendAsync(row.PersonalEmail, subject, body, cancellationToken);
        }
        catch (InvalidOperationException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Invitation email failed for {Email} (invitation {InvitationId}).", row.PersonalEmail, row.PublicId);
            throw new InvalidOperationException("The invitation email could not be delivered. Verify SMTP settings and try Send again.");
        }
    }

    static string ReplaceInviteTokens(
        string template,
        string candidateName,
        string candidateEmail,
        string portalUrl,
        string companyName,
        string expires)
    {
        return template
            .Replace("{{CandidateName}}", candidateName, StringComparison.OrdinalIgnoreCase)
            .Replace("{{CandidateEmail}}", candidateEmail, StringComparison.OrdinalIgnoreCase)
            .Replace("{{PortalUrl}}", portalUrl, StringComparison.OrdinalIgnoreCase)
            .Replace("{{CompanyName}}", companyName, StringComparison.OrdinalIgnoreCase)
            .Replace("{{ExpiresAt}}", expires, StringComparison.OrdinalIgnoreCase);
    }

}
