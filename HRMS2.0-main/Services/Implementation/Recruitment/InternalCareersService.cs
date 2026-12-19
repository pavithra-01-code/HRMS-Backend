#nullable enable
using System.Text.Json;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Recruitment;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Recruitment;

public sealed class InternalCareersService(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    CurrentEmployeeResolver employees,
    IAtsService ats,
    IWebHostEnvironment env) : IInternalCareersService
{
    const int DefaultNewJobDays = 7;
    static readonly HashSet<string> ClosedStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Closed", "Cancelled", "Expired", "Draft", "Scheduled"
    };
    static readonly HashSet<string> InactiveApplicationStages = new(StringComparer.OrdinalIgnoreCase)
    {
        "Rejected", "Withdrawn", "Hired"
    };

    public async Task<int> OpportunityCountAsync(CancellationToken cancellationToken)
    {
        var (_, eligible) = await LoadEligibleAsync(cancellationToken);
        return eligible.Count;
    }

    public async Task<InternalCareersFilterOptions> FilterOptionsAsync(CancellationToken cancellationToken)
    {
        var (_, eligible) = await LoadEligibleAsync(cancellationToken);
        return new InternalCareersFilterOptions(
            eligible.Select(row => row.Department).Where(v => !string.IsNullOrWhiteSpace(v)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(v => v).Cast<string>().ToList(),
            eligible.Select(row => row.Location).Where(v => !string.IsNullOrWhiteSpace(v)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(v => v).Cast<string>().ToList(),
            eligible.Select(row => row.WorkMode).Where(v => !string.IsNullOrWhiteSpace(v)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(v => v).Cast<string>().ToList(),
            eligible.Select(row => row.EmploymentType).Where(v => !string.IsNullOrWhiteSpace(v)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(v => v).Cast<string>().ToList(),
            eligible.Select(row => row.ExperienceRange).Where(v => !string.IsNullOrWhiteSpace(v)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(v => v).Cast<string>().ToList());
    }

    public async Task<InternalOpportunityPage> OpportunitiesAsync(
        string? search,
        string? department,
        string? location,
        string? workMode,
        string? employmentType,
        string? experience,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var (employee, eligible) = await LoadEligibleAsync(cancellationToken);
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize <= 0 ? 20 : pageSize, 1, 100);

        IEnumerable<EligiblePosting> query = eligible;
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(row =>
                row.Posting.Title.Contains(term, StringComparison.OrdinalIgnoreCase)
                || row.Posting.JobCode.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (row.Department?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                || (row.Requisition.Skills?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                || (row.Posting.Description?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                || (row.Posting.Requirements?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false));
        }
        if (!string.IsNullOrWhiteSpace(department) && department != "All")
            query = query.Where(row => string.Equals(row.Department, department, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(location) && location != "All")
            query = query.Where(row => string.Equals(row.Location, location, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(workMode) && workMode != "All")
            query = query.Where(row => string.Equals(row.WorkMode, workMode, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(employmentType) && employmentType != "All")
            query = query.Where(row => string.Equals(row.EmploymentType, employmentType, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(experience) && experience != "All")
            query = query.Where(row => string.Equals(row.ExperienceRange, experience, StringComparison.OrdinalIgnoreCase));

        var filtered = query
            .OrderByDescending(row => row.Posting.PostedDate)
            .ThenByDescending(row => row.Posting.CreatedDate)
            .ToList();
        var total = filtered.Count;
        var pageRows = filtered.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        var bookmarkIds = await BookmarkPostingIdsAsync(employee.CompanyId, employee.Id, cancellationToken);

        return new InternalOpportunityPage(
            pageRows.Select(row => MapCard(row, bookmarkIds.Contains(row.Posting.Id))).ToList(),
            total,
            page,
            pageSize,
            eligible.Count);
    }

    public async Task<InternalOpportunityDetail> OpportunityAsync(Guid jobPostingId, CancellationToken cancellationToken)
    {
        var (employee, eligible) = await LoadEligibleAsync(cancellationToken);
        var match = eligible.FirstOrDefault(row => row.Posting.PublicId == jobPostingId)
            ?? throw new KeyNotFoundException("This opportunity is not available.");
        var bookmarked = await db.JobPostingBookmarks.AsNoTracking()
            .AnyAsync(row => row.CompanyId == employee.CompanyId
                && row.EmployeeId == employee.Id
                && row.JobPostingId == match.Posting.Id
                && !row.IsDeleted, cancellationToken);

        var email = EmployeeEmail(employee);
        var existing = string.IsNullOrWhiteSpace(email)
            ? null
            : await (
                from app in db.JobApplications.AsNoTracking()
                join candidate in db.Candidates.AsNoTracking() on app.CandidateId equals candidate.Id
                where app.CompanyId == employee.CompanyId
                    && app.JobRequisitionId == match.Requisition.Id
                    && candidate.Email == email
                    && !InactiveApplicationStages.Contains(app.Stage)
                select app
            ).FirstOrDefaultAsync(cancellationToken);

        return new InternalOpportunityDetail(
            match.Posting.PublicId,
            match.Requisition.PublicId,
            match.Posting.JobCode,
            match.Posting.Title,
            match.Department,
            match.Designation,
            match.Location,
            match.ExperienceRange,
            match.WorkMode,
            match.EmploymentType,
            match.Posting.Openings,
            match.Posting.ClosingDate,
            match.Posting.PostedDate,
            IsNew(match.Posting, match.NewJobDays),
            bookmarked,
            match.Posting.AllowInternalApplications,
            match.Posting.AllowEmployeeReferrals,
            match.Posting.Description ?? match.Requisition.Description,
            ExtractResponsibilities(match.Posting.Description ?? match.Requisition.Description),
            match.Posting.Requirements ?? match.Requisition.Skills,
            match.Requisition.Skills,
            existing is not null,
            existing?.PublicId);
    }

    public async Task<IReadOnlyList<InternalBookmarkRow>> BookmarksAsync(CancellationToken cancellationToken)
    {
        var (employee, eligible) = await LoadEligibleAsync(cancellationToken);
        var activeIds = eligible.Select(row => row.Posting.Id).ToHashSet();
        var rows = await db.JobPostingBookmarks.AsNoTracking()
            .Where(row => row.CompanyId == employee.CompanyId && row.EmployeeId == employee.Id && !row.IsDeleted)
            .OrderByDescending(row => row.CreatedDate)
            .ToListAsync(cancellationToken);
        var postingIds = rows.Select(row => row.JobPostingId).Distinct().ToList();
        var postings = await db.JobPostings.AsNoTracking()
            .Where(row => postingIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        var deptIds = postings.Values.Where(row => row.DepartmentId is not null).Select(row => row.DepartmentId!.Value).Distinct().ToList();
        var depts = await db.Departments.AsNoTracking()
            .Where(row => deptIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => row.Name, cancellationToken);

        return rows.Select(row =>
        {
            postings.TryGetValue(row.JobPostingId, out var posting);
            var dept = posting?.DepartmentId is long id && depts.TryGetValue(id, out var name) ? name : null;
            return new InternalBookmarkRow(
                row.PublicId,
                posting?.PublicId ?? Guid.Empty,
                posting?.JobCode ?? row.JobCode,
                posting?.Title ?? row.JobCode,
                dept,
                row.CreatedDate,
                activeIds.Contains(row.JobPostingId));
        }).ToList();
    }

    public async Task AddBookmarkAsync(Guid jobPostingId, CancellationToken cancellationToken)
    {
        var (employee, eligible) = await LoadEligibleAsync(cancellationToken);
        var match = eligible.FirstOrDefault(row => row.Posting.PublicId == jobPostingId)
            ?? throw new KeyNotFoundException("This opportunity is not available to bookmark.");

        var existing = await db.JobPostingBookmarks
            .FirstOrDefaultAsync(row => row.EmployeeId == employee.Id && row.JobPostingId == match.Posting.Id, cancellationToken);
        if (existing is not null)
        {
            if (!existing.IsDeleted) return;
            existing.IsDeleted = false;
            existing.DeletedDate = null;
            existing.DeletedBy = null;
            existing.CreatedDate = DateTime.UtcNow;
            existing.CreatedBy = currentUser.UserId;
            existing.JobCode = match.Posting.JobCode;
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        db.JobPostingBookmarks.Add(new JobPostingBookmark
        {
            PublicId = Guid.NewGuid(),
            CompanyId = employee.CompanyId,
            EmployeeId = employee.Id,
            JobPostingId = match.Posting.Id,
            JobCode = match.Posting.JobCode,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveBookmarkAsync(Guid jobPostingId, CancellationToken cancellationToken)
    {
        var employee = await employees.RequireAsync(cancellationToken);
        var posting = await db.JobPostings.AsNoTracking()
            .FirstOrDefaultAsync(row => row.CompanyId == employee.CompanyId && row.PublicId == jobPostingId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Job posting was not found.");
        var bookmark = await db.JobPostingBookmarks
            .FirstOrDefaultAsync(row => row.EmployeeId == employee.Id && row.JobPostingId == posting.Id && !row.IsDeleted, cancellationToken);
        if (bookmark is null) return;
        bookmark.IsDeleted = true;
        bookmark.DeletedDate = DateTime.UtcNow;
        bookmark.DeletedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<InternalApplicationRow> ApplyAsync(InternalApplyRequest dto, CancellationToken cancellationToken)
    {
        var employee = await employees.RequireAsync(cancellationToken);
        var detail = await OpportunityAsync(dto.JobPostingId, cancellationToken);
        if (!detail.AllowInternalApplications)
            throw new InvalidOperationException("Internal applications are not enabled for this posting.");
        if (detail.HasApplied)
            throw new InvalidOperationException("You already have an active application for this Job ID.");

        var email = EmployeeEmail(employee);
        if (string.IsNullOrWhiteSpace(email))
            throw new InvalidOperationException("Your employee profile must have a work or personal email to apply.");

        var phone = string.IsNullOrWhiteSpace(dto.Phone) ? employee.Phone ?? employee.WorkPhone : dto.Phone;
        if (string.IsNullOrWhiteSpace(phone))
            throw new InvalidOperationException("A mobile number is required to apply.");
        var designationName = dto.CurrentDesignation;
        if (string.IsNullOrWhiteSpace(designationName) && employee.DesignationId is long designationId)
        {
            designationName = await db.Designations.AsNoTracking()
                .Where(row => row.Id == designationId)
                .Select(row => row.Name)
                .FirstOrDefaultAsync(cancellationToken);
        }

        var row = await ats.CreateApplicantAsync(new AtsApplicantWrite(
            employee.FirstName,
            employee.LastName,
            email,
            phone,
            string.IsNullOrWhiteSpace(dto.CountryCode) ? "+91" : dto.CountryCode,
            employee.Gender,
            detail.Location,
            dto.ExperienceYears ?? 0m,
            null,
            null,
            "Internal Employee Application",
            null,
            dto.Remarks,
            detail.RequisitionId,
            dto.Skills ?? detail.Skills,
            null,
            null,
            null,
            designationName,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null), cancellationToken);

        if (!string.IsNullOrWhiteSpace(dto.ResumeBase64) && !string.IsNullOrWhiteSpace(dto.ResumeFileName))
        {
            var candidateId = await db.Candidates.AsNoTracking()
                .Where(c => c.CompanyId == employee.CompanyId && c.Email == email)
                .Select(c => c.PublicId)
                .FirstOrDefaultAsync(cancellationToken);
            if (candidateId != Guid.Empty)
                await UploadResumeBase64Async(candidateId, dto.ResumeBase64!, dto.ResumeFileName!, cancellationToken);
        }

        return new InternalApplicationRow(
            row.ApplicationId,
            detail.Id,
            detail.RequisitionId,
            row.JobCode ?? detail.JobCode,
            row.Title ?? detail.Title,
            detail.Department,
            row.Stage,
            MapEmployeeCategory(row.Stage),
            row.Source ?? "Internal Employee Application",
            row.AppliedOn,
            row.Location,
            detail.WorkMode,
            detail.Openings,
            CanWithdrawStage(row.Stage));
    }

    public async Task<InternalReferralRow> ReferAsync(InternalReferRequest dto, CancellationToken cancellationToken)
    {
        var employee = await employees.RequireAsync(cancellationToken);
        var detail = await OpportunityAsync(dto.JobPostingId, cancellationToken);
        if (!detail.AllowEmployeeReferrals)
            throw new InvalidOperationException("Employee referrals are not enabled for this posting.");
        if (string.IsNullOrWhiteSpace(dto.Email) || !dto.Email.Contains('@'))
            throw new InvalidOperationException("A valid candidate email is required.");
        if (string.IsNullOrWhiteSpace(dto.Phone))
            throw new InvalidOperationException("Candidate mobile number is required.");
        if (string.IsNullOrWhiteSpace(dto.Relationship))
            throw new InvalidOperationException("Relationship to the candidate is required.");

        var applicant = await ats.CreateApplicantAsync(new AtsApplicantWrite(
            dto.FirstName.Trim(),
            string.IsNullOrWhiteSpace(dto.LastName) ? "-" : dto.LastName.Trim(),
            dto.Email.Trim(),
            dto.Phone.Trim(),
            string.IsNullOrWhiteSpace(dto.CountryCode) ? "+91" : dto.CountryCode,
            dto.Gender,
            dto.Location ?? detail.Location,
            dto.ExperienceYears ?? 0m,
            null,
            null,
            "Employee Referral",
            employee.EmployeeCode,
            dto.Remarks,
            detail.RequisitionId,
            dto.Skills,
            null,
            null,
            null,
            dto.CurrentDesignation,
            dto.CurrentCompany,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null), cancellationToken);

        var posting = await db.JobPostings.AsNoTracking()
            .FirstAsync(row => row.PublicId == dto.JobPostingId, cancellationToken);
        var candidate = await db.Candidates.AsNoTracking()
            .FirstAsync(row => row.PublicId == applicant.CandidateId, cancellationToken);

        var referral = new EmployeeReferral
        {
            PublicId = Guid.NewGuid(),
            CompanyId = employee.CompanyId,
            ReferrerEmployeeId = employee.Id,
            CandidateName = $"{dto.FirstName.Trim()} {(string.IsNullOrWhiteSpace(dto.LastName) ? "" : dto.LastName.Trim())}".Trim(),
            CandidateEmail = dto.Email.Trim(),
            CandidatePhone = dto.Phone.Trim(),
            JobPostingId = posting.Id,
            CandidateId = candidate.Id,
            Status = "Submitted",
            ReferralDate = DateOnly.FromDateTime(DateTime.UtcNow),
            RewardStatus = "Pending",
            Remarks = dto.Remarks,
            Relationship = dto.Relationship.Trim(),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.EmployeeReferrals.Add(referral);
        await db.SaveChangesAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(dto.ResumeBase64) && !string.IsNullOrWhiteSpace(dto.ResumeFileName))
            await UploadResumeBase64Async(candidate.PublicId, dto.ResumeBase64!, dto.ResumeFileName!, cancellationToken);

        return new InternalReferralRow(
            referral.PublicId,
            detail.Id,
            detail.RequisitionId,
            detail.JobCode,
            detail.Title,
            detail.Department,
            referral.CandidateName,
            referral.CandidateEmail,
            referral.CandidatePhone,
            referral.CreatedDate);
    }

    public async Task<IReadOnlyList<InternalApplicationRow>> MyApplicationsAsync(CancellationToken cancellationToken)
    {
        var page = await MyApplicationsPageAsync(null, null, 1, 200, cancellationToken);
        return page.Items;
    }

    public async Task<InternalApplicationSummary> MyApplicationsSummaryAsync(CancellationToken cancellationToken)
    {
        var page = await MyApplicationsPageAsync(null, null, 1, 500, cancellationToken);
        return page.Summary;
    }

    public async Task<InternalApplicationPage> MyApplicationsPageAsync(
        string? search,
        string? category,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var all = await LoadMyApplicationRowsAsync(cancellationToken);
        var summary = BuildSummary(all);

        IEnumerable<InternalApplicationRow> filtered = all;
        if (!string.IsNullOrWhiteSpace(category) && !category.Equals("All", StringComparison.OrdinalIgnoreCase)
            && !category.Equals("Total", StringComparison.OrdinalIgnoreCase))
        {
            filtered = filtered.Where(row => row.Category.Equals(category, StringComparison.OrdinalIgnoreCase));
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim();
            filtered = filtered.Where(row =>
                row.Title.Contains(q, StringComparison.OrdinalIgnoreCase)
                || row.JobCode.Contains(q, StringComparison.OrdinalIgnoreCase)
                || (row.Department?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        var list = filtered.ToList();
        var items = list.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return new InternalApplicationPage(items, list.Count, page, pageSize, summary);
    }

    public async Task<InternalApplicationDetail> MyApplicationAsync(Guid applicationId, CancellationToken cancellationToken)
    {
        var owned = await RequireOwnedApplicationAsync(applicationId, cancellationToken);
        return await MapDetailAsync(owned, cancellationToken);
    }

    public async Task<(Stream Stream, string ContentType, string FileName)> DownloadMyApplicationDocumentAsync(
        Guid applicationId,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        var owned = await RequireOwnedApplicationAsync(applicationId, cancellationToken);
        var doc = await db.CandidateDocuments.AsNoTracking()
            .FirstOrDefaultAsync(row =>
                row.CompanyId == owned.Employee.CompanyId
                && row.PublicId == documentId
                && row.CandidateId == owned.Candidate.Id
                && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Document was not found.");
        if (doc.FileStorageId is null)
            throw new InvalidOperationException("Document file is not available.");

        var file = await db.FileStorages.AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == doc.FileStorageId.Value && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Document file was not found.");
        var relative = file.LocalRelativePath ?? file.ObjectKey;
        if (string.IsNullOrWhiteSpace(relative))
            throw new InvalidOperationException("Document path is missing.");
        var path = Path.Combine(
            env.ContentRootPath,
            "App_Data",
            relative.Replace('/', Path.DirectorySeparatorChar));
        if (!System.IO.File.Exists(path))
            throw new KeyNotFoundException("Document file was not found on disk.");
        Stream stream = System.IO.File.OpenRead(path);
        return (stream, string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType, file.FileName);
    }

    public async Task<InternalApplicationDetail> WithdrawApplicationAsync(Guid applicationId, CancellationToken cancellationToken)
    {
        var owned = await RequireOwnedApplicationAsync(applicationId, cancellationToken, tracking: true);
        if (!CanWithdrawStage(owned.Application.Stage))
            throw new InvalidOperationException("This application can no longer be withdrawn.");

        var previous = owned.Application.Stage;
        owned.Application.Stage = "Withdrawn";
        owned.Application.ModifiedDate = DateTime.UtcNow;
        owned.Application.ModifiedBy = currentUser.UserId;

        db.ApplicationStageHistories.Add(new ApplicationStageHistory
        {
            PublicId = Guid.NewGuid(),
            CompanyId = owned.Employee.CompanyId,
            JobApplicationId = owned.Application.Id,
            FromStage = previous,
            ToStage = "Withdrawn",
            Reason = "Withdrawn by employee",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        });
        db.AtsAudits.Add(new AtsAudit
        {
            PublicId = Guid.NewGuid(),
            CompanyId = owned.Employee.CompanyId,
            Category = "Applicant",
            EntityPublicId = owned.Application.PublicId,
            Action = "WithdrawnByEmployee",
            PreviousJson = previous,
            UpdatedJson = "Withdrawn",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        });

        await NotifyRecruitersOfWithdrawalAsync(owned, previous, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await MapDetailAsync(owned, cancellationToken);
    }

    public async Task<IReadOnlyList<InternalReferralRow>> MyReferralsAsync(CancellationToken cancellationToken)
    {
        var page = await MyReferralsPageAsync(null, 1, 200, cancellationToken);
        return page.Items;
    }

    public async Task<InternalReferralPage> MyReferralsPageAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var all = await LoadMyReferralRowsAsync(cancellationToken);

        IEnumerable<InternalReferralRow> filtered = all;
        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim();
            filtered = filtered.Where(row =>
                row.CandidateName.Contains(q, StringComparison.OrdinalIgnoreCase)
                || row.Title.Contains(q, StringComparison.OrdinalIgnoreCase)
                || row.JobCode.Contains(q, StringComparison.OrdinalIgnoreCase)
                || row.CandidateEmail.Contains(q, StringComparison.OrdinalIgnoreCase));
        }

        var list = filtered.ToList();
        var items = list.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return new InternalReferralPage(items, list.Count, page, pageSize);
    }

    public async Task<InternalReferralDetail> MyReferralAsync(Guid referralId, CancellationToken cancellationToken)
    {
        var owned = await RequireOwnedReferralAsync(referralId, cancellationToken);
        return await MapReferralDetailAsync(owned, cancellationToken);
    }

    public async Task<(Stream Stream, string ContentType, string FileName)> DownloadMyReferralDocumentAsync(
        Guid referralId,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        var owned = await RequireOwnedReferralAsync(referralId, cancellationToken);
        if (owned.Referral.CandidateId is null)
            throw new KeyNotFoundException("Document was not found.");

        var doc = await db.CandidateDocuments.AsNoTracking()
            .FirstOrDefaultAsync(row =>
                row.CompanyId == owned.Employee.CompanyId
                && row.PublicId == documentId
                && row.CandidateId == owned.Referral.CandidateId
                && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Document was not found.");
        if (doc.FileStorageId is null)
            throw new InvalidOperationException("Document file is not available.");

        var file = await db.FileStorages.AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == doc.FileStorageId.Value && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Document file was not found.");
        var relative = file.LocalRelativePath ?? file.ObjectKey;
        if (string.IsNullOrWhiteSpace(relative))
            throw new InvalidOperationException("Document path is missing.");
        var path = Path.Combine(env.ContentRootPath, "App_Data", relative.Replace('/', Path.DirectorySeparatorChar));
        if (!System.IO.File.Exists(path))
            throw new KeyNotFoundException("Document file was not found on disk.");
        Stream stream = System.IO.File.OpenRead(path);
        return (stream, string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType, file.FileName);
    }

    async Task<(Employee Employee, List<EligiblePosting> Eligible)> LoadEligibleAsync(CancellationToken cancellationToken)
    {
        var employee = await employees.TryAsync(cancellationToken)
            ?? throw new KeyNotFoundException("No employee profile is linked to your user account.");
        if (!string.Equals(employee.EmploymentStatus, "Active", StringComparison.OrdinalIgnoreCase))
            return (employee, []);

        var companyId = employee.CompanyId;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var postings = await db.JobPostings.AsNoTracking()
            .Where(row => row.CompanyId == companyId
                && !row.IsDeleted
                && (row.Status == "Published" || row.Status == "Open")
                && (row.PostingType == "Internal" || row.PostingType == "Both")
                && row.AllowInternalApplications
                && (row.PostedDate == null || row.PostedDate <= today)
                && (row.ClosingDate == null || row.ClosingDate >= today))
            .ToListAsync(cancellationToken);
        postings = postings.Where(row => !ClosedStatuses.Contains(row.Status)).ToList();

        var postingIds = postings.Select(row => row.Id).ToList();
        var jobCodes = postings.Select(row => row.JobCode).Distinct().ToList();
        var requisitions = await db.JobRequisitions.AsNoTracking()
            .Where(row => row.CompanyId == companyId
                && !row.IsDeleted
                && row.Status != "Closed"
                && row.Status != "Cancelled"
                && (row.ApprovalStatus == "Approved" || row.Status == "Open" || row.Status == "Approved")
                && (
                    (row.JobPostingId != null && postingIds.Contains(row.JobPostingId.Value))
                    || jobCodes.Contains(row.JobCode)))
            .ToListAsync(cancellationToken);
        var reqByPosting = requisitions
            .Where(row => row.JobPostingId is not null)
            .GroupBy(row => row.JobPostingId!.Value)
            .ToDictionary(group => group.Key, group => group.First());
        var reqByJobCode = requisitions
            .GroupBy(row => row.JobCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

        var deptIds = postings.Where(row => row.DepartmentId is not null).Select(row => row.DepartmentId!.Value)
            .Concat(requisitions.Where(row => row.DepartmentId is not null).Select(row => row.DepartmentId!.Value))
            .Distinct().ToList();
        var branchIds = postings.Where(row => row.BranchId is not null).Select(row => row.BranchId!.Value)
            .Concat(requisitions.Where(row => row.BranchId is not null).Select(row => row.BranchId!.Value))
            .Distinct().ToList();
        var desigIds = postings.Where(row => row.DesignationId is not null).Select(row => row.DesignationId!.Value)
            .Concat(requisitions.Where(row => row.DesignationId is not null).Select(row => row.DesignationId!.Value))
            .Distinct().ToList();

        var depts = await db.Departments.AsNoTracking()
            .Where(row => deptIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => row.Name, cancellationToken);
        var branches = await db.Branches.AsNoTracking()
            .Where(row => branchIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        var desigs = await db.Designations.AsNoTracking()
            .Where(row => desigIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => row.Name, cancellationToken);

        var eligible = new List<EligiblePosting>();
        foreach (var posting in postings)
        {
            if (!reqByPosting.TryGetValue(posting.Id, out var req)
                && !reqByJobCode.TryGetValue(posting.JobCode, out req))
                continue;
            if (!IsAudienceEligible(posting, employee)) continue;

            var deptId = posting.DepartmentId ?? req.DepartmentId;
            var branchId = posting.BranchId ?? req.BranchId;
            var desigId = posting.DesignationId ?? req.DesignationId;
            string? location = null;
            if (branchId is long bid && branches.TryGetValue(bid, out var branch))
                location = string.IsNullOrWhiteSpace(branch.City) ? branch.Name : branch.City;
            var dept = deptId is long did && depts.TryGetValue(did, out var dname) ? dname : null;
            var desig = desigId is long xid && desigs.TryGetValue(xid, out var xname) ? xname : null;
            var minExp = posting.MinExperienceYears ?? req.MinExperienceYears;
            var maxExp = posting.MaxExperienceYears ?? req.MaxExperienceYears;
            var config = ParseConfig(posting.InternalConfigJson);

            eligible.Add(new EligiblePosting(
                posting,
                req,
                dept,
                desig,
                location,
                FormatExperience(minExp, maxExp),
                string.IsNullOrWhiteSpace(req.WorkMode) ? null : req.WorkMode,
                FormatEmploymentType(posting.EmploymentType ?? req.EmploymentType),
                config.NewJobDays ?? DefaultNewJobDays));
        }

        return (employee, eligible);
    }

    static bool IsAudienceEligible(JobPosting posting, Employee employee)
    {
        var config = ParseConfig(posting.InternalConfigJson);
        var type = string.IsNullOrWhiteSpace(config.AudienceType) ? "All" : config.AudienceType.Trim();
        if (type is "All" or "EligibleEmployees" or "All Eligible Active Employees")
            return true;
        if (type is "Departments" or "Selected Departments")
        {
            var matchId = config.DepartmentIds is { Count: > 0 } && employee.DepartmentId is long deptId && config.DepartmentIds.Contains(deptId);
            return matchId;
        }
        if (type is "Branches" or "Selected Branches")
        {
            var matchId = config.BranchIds is { Count: > 0 } && employee.BranchId is long branchId && config.BranchIds.Contains(branchId);
            return matchId;
        }
        if (type is "Employees" or "Custom Employee Groups" or "Selected Employees")
        {
            var matchNumeric = config.EmployeeIds is { Count: > 0 } && config.EmployeeIds.Contains(employee.Id);
            var matchPublic = config.EmployeePublicIds is { Count: > 0 } && config.EmployeePublicIds.Any(g =>
                Guid.TryParse(g, out var p) && p == employee.PublicId);
            var matchCustom = config.CustomEmployees is { Count: > 0 }
                && config.CustomEmployees.Any(token => MatchesCustomEmployeeToken(employee, token));
            return matchNumeric || matchPublic || matchCustom;
        }
        if (type is "Entities" or "Selected Entities")
            return config.EntityIds is null || config.EntityIds.Count == 0 || config.EntityIds.Contains(employee.CompanyId);
        return true;
    }

    static InternalAudienceConfig ParseConfig(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new InternalAudienceConfig();
        try
        {
            return JsonSerializer.Deserialize<InternalAudienceConfig>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            }) ?? new InternalAudienceConfig();
        }
        catch (JsonException)
        {
            return new InternalAudienceConfig();
        }
    }

    async Task<HashSet<long>> BookmarkPostingIdsAsync(long companyId, long employeeId, CancellationToken cancellationToken)
    {
        var ids = await db.JobPostingBookmarks.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.EmployeeId == employeeId && !row.IsDeleted)
            .Select(row => row.JobPostingId)
            .ToListAsync(cancellationToken);
        return ids.ToHashSet();
    }

    static InternalOpportunityCard MapCard(EligiblePosting row, bool bookmarked) =>
        new(
            row.Posting.PublicId,
            row.Requisition.PublicId,
            row.Posting.JobCode,
            row.Posting.Title,
            row.Department,
            row.Location,
            row.ExperienceRange,
            row.WorkMode,
            row.EmploymentType,
            row.Posting.Openings,
            row.Posting.ClosingDate,
            row.Posting.PostedDate,
            IsNew(row.Posting, row.NewJobDays),
            bookmarked,
            row.Posting.AllowInternalApplications,
            row.Posting.AllowEmployeeReferrals);

    static bool IsNew(JobPosting posting, int newJobDays)
    {
        var posted = posting.PostedDate ?? DateOnly.FromDateTime(posting.CreatedDate);
        return posted >= DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-Math.Max(1, newJobDays)));
    }

    static string? FormatExperience(decimal? min, decimal? max)
    {
        if (min is null && max is null) return null;
        if (min is not null && max is null) return $"{TrimYears(min.Value)}+ yrs";
        if (min is null && max is not null) return $"Up to {TrimYears(max.Value)} yrs";
        return $"{TrimYears(min!.Value)} - {TrimYears(max!.Value)} yrs";
    }

    static string TrimYears(decimal value) =>
        value == decimal.Truncate(value) ? ((int)value).ToString() : value.ToString("0.#");

    static string? FormatEmploymentType(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return value switch
        {
            "FullTime" => "Full Time",
            "PartTime" => "Part Time",
            _ => value
        };
    }

    static string? ExtractResponsibilities(string? description)
    {
        if (string.IsNullOrWhiteSpace(description)) return null;
        var markers = new[] { "Responsibilities", "Key Responsibilities", "Role Responsibilities" };
        foreach (var marker in markers)
        {
            var index = description.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (index < 0) continue;
            return description[index..].Trim();
        }
        return description;
    }

    static string? EmployeeEmail(Employee employee) =>
        string.IsNullOrWhiteSpace(employee.WorkEmail) ? employee.PersonalEmail : employee.WorkEmail;

    static string MapEmployeeCategory(string? stage) => stage?.Trim() switch
    {
        "Hired" => "Selected",
        "Rejected" or "Withdrawn" => "Closed",
        "Offer" => "Offer",
        "L1 Interview" or "L2 Interview" or "HR Interview" => "Interview",
        _ => "Under Review"
    };

    static bool CanWithdrawStage(string? stage) =>
        !InactiveApplicationStages.Contains(stage ?? "");

    static InternalApplicationSummary BuildSummary(IReadOnlyList<InternalApplicationRow> rows) =>
        new(
            rows.Count,
            rows.Count(row => row.Category == "Under Review"),
            rows.Count(row => row.Category == "Interview"),
            rows.Count(row => row.Category == "Offer"),
            rows.Count(row => row.Category == "Selected"),
            rows.Count(row => row.Category == "Closed"));

    static (string Label, string Message) EmployeeStatusCopy(string stage, string category)
    {
        if (stage.Equals("Withdrawn", StringComparison.OrdinalIgnoreCase))
            return ("Withdrawn", "You withdrew this application. It is no longer active in the hiring pipeline.");
        if (stage.Equals("Rejected", StringComparison.OrdinalIgnoreCase))
            return ("Closed", "This application is closed. Thank you for your interest — future openings remain available in Internal Careers.");
        if (stage.Equals("Hired", StringComparison.OrdinalIgnoreCase))
            return ("Selected", "Congratulations — you have been selected for this role. HR will share joining next steps.");
        if (category == "Offer")
            return ("Offer", "An offer is in progress for this role. The recruitment team will share next steps with you.");
        if (category == "Interview")
            return ("Interview", "Your application is in the interview stage. You will be notified when a round is scheduled or updated.");
        if (stage.Equals("Applied", StringComparison.OrdinalIgnoreCase))
            return ("Submitted", "Your application has been submitted and is waiting for recruiter review.");
        return ("Under Review", "Your application is currently under review by the recruitment team. We will keep you updated on the next steps.");
    }

    static IReadOnlyList<InternalApplicationProgressStep> BuildProgress(
        string stage,
        DateTime appliedOn,
        IReadOnlyList<ApplicationStageHistory> history)
    {
        DateTime? DateFor(params string[] stages)
        {
            var hit = history.FirstOrDefault(row => stages.Any(s => s.Equals(row.ToStage, StringComparison.OrdinalIgnoreCase)));
            return hit?.CreatedDate;
        }

        var category = MapEmployeeCategory(stage);
        var closed = category == "Closed";
        var selected = category == "Selected";
        var steps = new List<(string Key, string Label)>
        {
            ("submitted", "Submitted"),
            ("underReview", "Under Review"),
            ("interview", "Interview"),
            ("offer", "Offer"),
            (closed ? "closed" : "selected", closed ? "Closed" : "Selected")
        };

        int currentIndex = stage switch
        {
            "Applied" => 0,
            "Screening" or "Documents" or "On Hold" => 1,
            "L1 Interview" or "L2 Interview" or "HR Interview" => 2,
            "Offer" => 3,
            "Hired" or "Rejected" or "Withdrawn" => 4,
            _ => 1
        };

        return steps.Select((step, index) =>
        {
            string state;
            DateTime? completedOn = null;
            if (index < currentIndex)
            {
                state = "complete";
                completedOn = step.Key switch
                {
                    "submitted" => appliedOn,
                    "underReview" => DateFor("Screening", "Documents", "On Hold") ?? appliedOn,
                    "interview" => DateFor("L1 Interview", "L2 Interview", "HR Interview"),
                    "offer" => DateFor("Offer"),
                    _ => DateFor("Hired", "Rejected", "Withdrawn")
                };
            }
            else if (index == currentIndex)
            {
                state = closed || selected ? "complete" : "current";
                completedOn = step.Key switch
                {
                    "submitted" => appliedOn,
                    "underReview" => DateFor("Screening", "Documents", "On Hold") ?? (stage != "Applied" ? appliedOn : null),
                    "interview" => DateFor("L1 Interview", "L2 Interview", "HR Interview"),
                    "offer" => DateFor("Offer"),
                    "closed" or "selected" => DateFor("Hired", "Rejected", "Withdrawn") ?? DateTime.UtcNow,
                    _ => null
                };
            }
            else state = "upcoming";

            return new InternalApplicationProgressStep(step.Key, step.Label, state, completedOn);
        }).ToList();
    }

    async Task<List<InternalApplicationRow>> LoadMyApplicationRowsAsync(CancellationToken cancellationToken)
    {
        var employee = await employees.RequireAsync(cancellationToken);
        var email = EmployeeEmail(employee);
        if (string.IsNullOrWhiteSpace(email)) return [];

        var rows = await (
            from app in db.JobApplications.AsNoTracking()
            join candidate in db.Candidates.AsNoTracking() on app.CandidateId equals candidate.Id
            join job in db.JobRequisitions.AsNoTracking() on app.JobRequisitionId equals job.Id
            where app.CompanyId == employee.CompanyId
                && candidate.Email == email
                && (app.Source == "Internal Employee Application" || app.Source == "Internal")
            orderby app.CreatedDate descending
            select new { app, job }
        ).Take(500).ToListAsync(cancellationToken);

        var postingByReq = await db.JobRequisitions.AsNoTracking()
            .Where(row => row.CompanyId == employee.CompanyId && row.JobPostingId != null)
            .ToDictionaryAsync(row => row.Id, row => row.JobPostingId!.Value, cancellationToken);
        var postingIds = postingByReq.Values.Distinct().ToList();
        var postings = await db.JobPostings.AsNoTracking()
            .Where(row => postingIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        var deptIds = rows.Where(row => row.job.DepartmentId is not null).Select(row => row.job.DepartmentId!.Value).Distinct().ToList();
        var depts = await db.Departments.AsNoTracking()
            .Where(row => deptIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => row.Name, cancellationToken);

        return rows.Select(row =>
        {
            Guid postingPublic = Guid.Empty;
            string? workMode = row.job.WorkMode;
            int? openings = row.job.Openings;
            if (postingByReq.TryGetValue(row.job.Id, out var postingId) && postings.TryGetValue(postingId, out var posting))
            {
                postingPublic = posting.PublicId;
                openings = posting.Openings;
            }
            var dept = row.job.DepartmentId is long id && depts.TryGetValue(id, out var name) ? name : null;
            return new InternalApplicationRow(
                row.app.PublicId,
                postingPublic,
                row.job.PublicId,
                row.job.JobCode,
                row.job.Title,
                dept,
                row.app.Stage,
                MapEmployeeCategory(row.app.Stage),
                row.app.Source ?? "Internal Employee Application",
                row.app.CreatedDate,
                row.app.Location,
                workMode,
                openings,
                CanWithdrawStage(row.app.Stage));
        }).ToList();
    }

    async Task<OwnedApplication> RequireOwnedApplicationAsync(Guid applicationId, CancellationToken cancellationToken, bool tracking = false)
    {
        var employee = await employees.RequireAsync(cancellationToken);
        var email = EmployeeEmail(employee)
            ?? throw new InvalidOperationException("Your employee profile must have an email to view applications.");

        var apps = tracking ? db.JobApplications.AsQueryable() : db.JobApplications.AsNoTracking();
        var candidates = tracking ? db.Candidates.AsQueryable() : db.Candidates.AsNoTracking();
        var jobs = tracking ? db.JobRequisitions.AsQueryable() : db.JobRequisitions.AsNoTracking();

        var row = await (
            from app in apps
            join candidate in candidates on app.CandidateId equals candidate.Id
            join job in jobs on app.JobRequisitionId equals job.Id
            where app.CompanyId == employee.CompanyId
                && app.PublicId == applicationId
                && candidate.Email == email
                && (app.Source == "Internal Employee Application" || app.Source == "Internal")
            select new { app, candidate, job }
        ).FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Application was not found.");

        return new OwnedApplication(employee, row.app, row.candidate, row.job);
    }

    async Task<InternalApplicationDetail> MapDetailAsync(OwnedApplication owned, CancellationToken cancellationToken)
    {
        var employee = owned.Employee;
        var app = owned.Application;
        var candidate = owned.Candidate;
        var job = owned.Job;

        string? department = null;
        if (job.DepartmentId is long deptId)
            department = await db.Departments.AsNoTracking().Where(row => row.Id == deptId).Select(row => row.Name).FirstOrDefaultAsync(cancellationToken);
        string? designation = null;
        if (job.DesignationId is long desigId)
            designation = await db.Designations.AsNoTracking().Where(row => row.Id == desigId).Select(row => row.Name).FirstOrDefaultAsync(cancellationToken);

        Guid postingPublic = Guid.Empty;
        string? workMode = job.WorkMode;
        int openings = job.Openings;
        if (job.JobPostingId is long postingId)
        {
            var posting = await db.JobPostings.AsNoTracking().FirstOrDefaultAsync(row => row.Id == postingId, cancellationToken);
            if (posting is not null)
            {
                postingPublic = posting.PublicId;
                openings = posting.Openings;
            }
        }

        var history = await db.ApplicationStageHistories.AsNoTracking()
            .Where(row => row.JobApplicationId == app.Id && !row.IsDeleted)
            .OrderBy(row => row.CreatedDate)
            .ToListAsync(cancellationToken);

        var docs = await (
            from doc in db.CandidateDocuments.AsNoTracking()
            join file in db.FileStorages.AsNoTracking() on doc.FileStorageId equals file.Id into files
            from file in files.DefaultIfEmpty()
            where doc.CompanyId == employee.CompanyId && doc.CandidateId == candidate.Id && !doc.IsDeleted
            orderby doc.CreatedDate descending
            select new InternalApplicationDocument(
                doc.PublicId,
                doc.DocumentType ?? "Document",
                doc.DocumentName ?? "Document",
                file != null ? file.ContentType : null,
                doc.CreatedDate,
                doc.FileStorageId != null)
        ).Take(50).ToListAsync(cancellationToken);

        var activity = new List<InternalApplicationActivity>
        {
            new(app.CreatedDate, "Application Submitted", $"Applied for {job.Title} ({job.JobCode}).")
        };
        foreach (var item in history)
        {
            if (item.ToStage.Equals("Withdrawn", StringComparison.OrdinalIgnoreCase))
                activity.Add(new(item.CreatedDate, "Application Withdrawn", "You withdrew this application."));
            else if (item.ToStage.Equals("Offer", StringComparison.OrdinalIgnoreCase))
                activity.Add(new(item.CreatedDate, "Offer Stage", "Your application moved to the offer stage."));
            else if (item.ToStage.Contains("Interview", StringComparison.OrdinalIgnoreCase))
                activity.Add(new(item.CreatedDate, "Interview Stage", $"Application moved to {item.ToStage}."));
            else if (item.ToStage.Equals("Hired", StringComparison.OrdinalIgnoreCase))
                activity.Add(new(item.CreatedDate, "Selected", "You were selected for this role."));
            else if (item.ToStage.Equals("Rejected", StringComparison.OrdinalIgnoreCase))
                activity.Add(new(item.CreatedDate, "Application Closed", "This application was closed."));
            else
                activity.Add(new(item.CreatedDate, "Application Updated", $"Status updated to {MapEmployeeCategory(item.ToStage)}."));
        }

        var interviews = await db.Interviews.AsNoTracking()
            .Where(row => row.CompanyId == employee.CompanyId && row.JobApplicationId == app.Id && !row.IsDeleted)
            .OrderBy(row => row.ScheduledDate)
            .Take(20)
            .ToListAsync(cancellationToken);
        foreach (var interview in interviews)
        {
            activity.Add(new(
                interview.ScheduledDate,
                "Interview Scheduled",
                $"{interview.StageName ?? "Interview"} scheduled."));
        }

        var offers = await db.OfferLetters.AsNoTracking()
            .Where(row => row.CompanyId == employee.CompanyId && row.JobApplicationId == app.Id && !row.IsDeleted
                && (row.Status == "Released" || row.Status == "Accepted" || row.Status == "Declined"))
            .OrderBy(row => row.CreatedDate)
            .Take(10)
            .ToListAsync(cancellationToken);
        foreach (var offer in offers)
            activity.Add(new(offer.CreatedDate, "Offer Released", $"Offer status: {offer.Status}."));

        activity = activity.OrderByDescending(row => row.At).ToList();

        var category = MapEmployeeCategory(app.Stage);
        var (label, message) = EmployeeStatusCopy(app.Stage, category);
        return new InternalApplicationDetail(
            app.PublicId,
            postingPublic,
            job.PublicId,
            job.JobCode,
            job.Title,
            department,
            designation,
            app.Stage,
            category,
            label,
            message,
            app.Source ?? "Internal Employee Application",
            app.CreatedDate,
            app.Location,
            workMode,
            openings,
            CanWithdrawStage(app.Stage),
            $"{employee.FirstName} {employee.LastName}".Trim(),
            employee.EmployeeCode,
            app.CurrentDesignation,
            app.ExperienceYears ?? candidate.ExperienceYears,
            app.Skills,
            app.Remarks,
            BuildProgress(app.Stage, app.CreatedDate, history),
            docs,
            activity);
    }

    async Task NotifyRecruitersOfWithdrawalAsync(OwnedApplication owned, string previousStage, CancellationToken cancellationToken)
    {
        var recipients = new HashSet<long>();
        if (owned.Job.CreatedBy is long creator) recipients.Add(creator);
        if (owned.Application.CreatedBy is long appCreator) recipients.Add(appCreator);

        var recruiterIds = await db.Users.AsNoTracking()
            .Where(row => row.CompanyId == owned.Employee.CompanyId && !row.IsDeleted && row.IsActive)
            .OrderBy(row => row.Id)
            .Select(row => row.Id)
            .Take(20)
            .ToListAsync(cancellationToken);
        foreach (var id in recruiterIds.Take(5)) recipients.Add(id);

        foreach (var userId in recipients)
        {
            if (userId == currentUser.UserId) continue;
            db.Notifications.Add(new Notification
            {
                PublicId = Guid.NewGuid(),
                CompanyId = owned.Employee.CompanyId,
                UserId = userId,
                Title = "Internal application withdrawn",
                Message = $"{owned.Employee.FirstName} {owned.Employee.LastName} withdrew their application for {owned.Job.JobCode} ({previousStage} → Withdrawn).",
                Link = "/recruitment/ats/applicants",
                Category = "Recruitment",
                CreatedDate = DateTime.UtcNow
            });
        }
    }

    sealed record OwnedApplication(Employee Employee, JobApplication Application, Candidate Candidate, JobRequisition Job);

    sealed record OwnedReferral(Employee Employee, EmployeeReferral Referral, JobPosting? Posting, JobRequisition? Requisition, string? Department);

    async Task<List<InternalReferralRow>> LoadMyReferralRowsAsync(CancellationToken cancellationToken)
    {
        var employee = await employees.RequireAsync(cancellationToken);
        var referrals = await db.EmployeeReferrals.AsNoTracking()
            .Where(row => row.CompanyId == employee.CompanyId && row.ReferrerEmployeeId == employee.Id && !row.IsDeleted)
            .OrderByDescending(row => row.CreatedDate)
            .Take(500)
            .ToListAsync(cancellationToken);

        var postingIds = referrals.Where(row => row.JobPostingId is not null).Select(row => row.JobPostingId!.Value).Distinct().ToList();
        var postings = await db.JobPostings.AsNoTracking()
            .Where(row => postingIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        var reqByPosting = await db.JobRequisitions.AsNoTracking()
            .Where(row => row.CompanyId == employee.CompanyId && row.JobPostingId != null && postingIds.Contains(row.JobPostingId.Value))
            .ToDictionaryAsync(row => row.JobPostingId!.Value, cancellationToken);
        var deptIds = reqByPosting.Values.Where(row => row.DepartmentId is not null).Select(row => row.DepartmentId!.Value).Distinct().ToList();
        var depts = await db.Departments.AsNoTracking()
            .Where(row => deptIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => row.Name, cancellationToken);

        // Employee-facing list intentionally does not join ATS application stages.
        return referrals.Select(row =>
        {
            postings.TryGetValue(row.JobPostingId ?? 0, out var posting);
            reqByPosting.TryGetValue(row.JobPostingId ?? 0, out var req);
            string? department = null;
            if (req?.DepartmentId is long deptId)
                depts.TryGetValue(deptId, out department);
            return new InternalReferralRow(
                row.PublicId,
                posting?.PublicId,
                req?.PublicId,
                posting?.JobCode ?? "",
                posting?.Title ?? "Referral",
                department,
                row.CandidateName,
                row.CandidateEmail,
                row.CandidatePhone,
                row.CreatedDate);
        }).ToList();
    }

    async Task<OwnedReferral> RequireOwnedReferralAsync(Guid referralId, CancellationToken cancellationToken)
    {
        var employee = await employees.RequireAsync(cancellationToken);
        var referral = await db.EmployeeReferrals.AsNoTracking()
            .FirstOrDefaultAsync(row =>
                row.CompanyId == employee.CompanyId
                && row.PublicId == referralId
                && row.ReferrerEmployeeId == employee.Id
                && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Referral was not found.");

        JobPosting? posting = null;
        JobRequisition? requisition = null;
        string? department = null;
        if (referral.JobPostingId is long postingId)
        {
            posting = await db.JobPostings.AsNoTracking().FirstOrDefaultAsync(row => row.Id == postingId, cancellationToken);
            requisition = await db.JobRequisitions.AsNoTracking()
                .FirstOrDefaultAsync(row => row.CompanyId == employee.CompanyId && row.JobPostingId == postingId, cancellationToken);
            if (requisition?.DepartmentId is long deptId)
                department = await db.Departments.AsNoTracking().Where(row => row.Id == deptId).Select(row => row.Name).FirstOrDefaultAsync(cancellationToken);
        }

        return new OwnedReferral(employee, referral, posting, requisition, department);
    }

    async Task<InternalReferralDetail> MapReferralDetailAsync(OwnedReferral owned, CancellationToken cancellationToken)
    {
        var employee = owned.Employee;
        var referral = owned.Referral;
        var posting = owned.Posting;

        string? location = null;
        decimal? experienceYears = null;
        string? skills = null;
        string? currentCompany = null;
        string? currentDesignation = null;
        var documents = new List<InternalReferralDocument>();

        if (referral.CandidateId is long candidateId)
        {
            var candidate = await db.Candidates.AsNoTracking()
                .FirstOrDefaultAsync(row => row.Id == candidateId && row.CompanyId == employee.CompanyId, cancellationToken);
            if (candidate is not null)
            {
                experienceYears = candidate.ExperienceYears;
                currentCompany = candidate.CurrentEmployer;
            }

            var app = await db.JobApplications.AsNoTracking()
                .Where(row => row.CompanyId == employee.CompanyId && row.CandidateId == candidateId)
                .OrderByDescending(row => row.CreatedDate)
                .FirstOrDefaultAsync(cancellationToken);
            if (app is not null)
            {
                location = app.Location;
                skills = app.Skills;
                currentDesignation = app.CurrentDesignation;
                experienceYears ??= app.ExperienceYears;
            }

            documents = await (
                from doc in db.CandidateDocuments.AsNoTracking()
                join file in db.FileStorages.AsNoTracking() on doc.FileStorageId equals file.Id into files
                from file in files.DefaultIfEmpty()
                where doc.CompanyId == employee.CompanyId && doc.CandidateId == candidateId && !doc.IsDeleted
                orderby doc.CreatedDate descending
                select new InternalReferralDocument(
                    doc.PublicId,
                    doc.DocumentType ?? "Document",
                    doc.DocumentName ?? "Document",
                    file != null ? file.ContentType : null,
                    doc.CreatedDate,
                    doc.FileStorageId != null)
            ).Take(50).ToListAsync(cancellationToken);
        }

        // Only submission-related activity — never ATS screening/interview/offer events.
        var activity = new List<InternalReferralActivity>
        {
            new(referral.CreatedDate, "Referral Submitted", $"You referred {referral.CandidateName} for {posting?.Title ?? "an internal opportunity"}.")
        };

        return new InternalReferralDetail(
            referral.PublicId,
            posting?.PublicId,
            owned.Requisition?.PublicId,
            posting?.JobCode ?? "",
            posting?.Title ?? "Referral",
            owned.Department,
            referral.CandidateName,
            referral.CandidateEmail,
            referral.CandidatePhone,
            referral.CreatedDate,
            $"{employee.FirstName} {employee.LastName}".Trim(),
            employee.EmployeeCode,
            referral.Remarks,
            location,
            experienceYears,
            skills,
            currentCompany,
            currentDesignation,
            documents,
            activity,
            referral.Relationship);
    }

    async Task UploadResumeBase64Async(Guid candidateId, string base64, string fileName, CancellationToken cancellationToken)
    {
        var bytes = Convert.FromBase64String(base64);
        await using var stream = new MemoryStream(bytes);
        var formFile = new FormFile(stream, 0, bytes.Length, "file", fileName)
        {
            Headers = new HeaderDictionary(),
            ContentType = "application/octet-stream"
        };
        await ats.UploadResumeAsync(candidateId, formFile, cancellationToken);
    }

    sealed record EligiblePosting(
        JobPosting Posting,
        JobRequisition Requisition,
        string? Department,
        string? Designation,
        string? Location,
        string? ExperienceRange,
        string? WorkMode,
        string? EmploymentType,
        int NewJobDays);

    static bool MatchesCustomEmployeeToken(Employee employee, string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return false;
        var needle = token.Trim();
        static bool Eq(string? value, string expected) =>
            !string.IsNullOrWhiteSpace(value)
            && value.Trim().Equals(expected, StringComparison.OrdinalIgnoreCase);

        var fullName = $"{employee.FirstName} {employee.LastName}".Trim();
        return Eq(employee.WorkEmail, needle)
            || Eq(employee.PersonalEmail, needle)
            || Eq(employee.EmployeeCode, needle)
            || Eq(fullName, needle)
            || Eq(employee.FirstName, needle)
            || Eq(employee.LastName, needle);
    }

    sealed class InternalAudienceConfig
    {
        public string? AudienceType { get; set; }
        public List<long>? DepartmentIds { get; set; }
        public List<long>? BranchIds { get; set; }
        public List<long>? EntityIds { get; set; }
        public List<long>? EmployeeIds { get; set; }
        public List<string>? EmployeePublicIds { get; set; }
        public List<string>? DepartmentPublicIds { get; set; }
        public List<string>? BranchPublicIds { get; set; }
        public List<string>? CustomEmployees { get; set; }
        public int? NewJobDays { get; set; }
    }
}
