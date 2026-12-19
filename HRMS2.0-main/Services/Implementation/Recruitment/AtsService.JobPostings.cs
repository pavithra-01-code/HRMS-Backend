using System.Text.Json;
using Hrms.Entities;
using Hrms.Models.Recruitment;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Recruitment;

public sealed partial class AtsService
{
    static readonly string[] DefaultPlatforms =
    [
        "CompanyWebsite", "Naukri", "LinkedIn", "Indeed", "Instagram", "Other"
    ];

    static readonly Dictionary<string, string> PlatformLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["CompanyWebsite"] = "Company Website",
        ["Naukri"] = "Naukri.com",
        ["LinkedIn"] = "LinkedIn",
        ["Indeed"] = "Indeed",
        ["Instagram"] = "Instagram",
        ["Other"] = "Other Website",
    };

    public async Task<IReadOnlyList<AtsJobPostingRow>> JobPostingsAsync(
        string? search, string? status, string? department, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var postings = await db.JobPostings.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted)
            .OrderByDescending(row => row.CreatedDate)
            .Take(300)
            .ToListAsync(cancellationToken);

        var requisitions = await db.JobRequisitions.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.JobPostingId != null)
            .ToListAsync(cancellationToken);
        var reqByPosting = requisitions
            .Where(row => row.JobPostingId != null)
            .GroupBy(row => row.JobPostingId!.Value)
            .ToDictionary(group => group.Key, group => group.First());

        var postingIds = postings.Select(row => row.Id).ToList();
        var channels = await db.JobPostingChannels.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted && postingIds.Contains(row.JobPostingId))
            .ToListAsync(cancellationToken);
        var channelByPosting = channels.GroupBy(row => row.JobPostingId).ToDictionary(group => group.Key, group => group.ToList());

        var apps = await db.JobApplications.AsNoTracking()
            .Where(row => row.CompanyId == companyId)
            .Select(row => new { row.JobRequisitionId, row.Source })
            .ToListAsync(cancellationToken);

        var deptNames = await db.Departments.AsNoTracking()
            .Where(row => row.CompanyId == companyId)
            .ToDictionaryAsync(row => row.Id, row => row.Name, cancellationToken);

        var rows = new List<AtsJobPostingRow>();
        foreach (var posting in postings)
        {
            reqByPosting.TryGetValue(posting.Id, out var req);
            var deptName = posting.DepartmentId is long deptId && deptNames.TryGetValue(deptId, out var name) ? name : null;
            if (!string.IsNullOrWhiteSpace(department) && department != "All" && !string.Equals(deptName, department, StringComparison.OrdinalIgnoreCase))
                continue;
            if (!string.IsNullOrWhiteSpace(status) && status != "All" && !string.Equals(posting.Status, status, StringComparison.OrdinalIgnoreCase))
                continue;
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                if (!posting.JobCode.Contains(term, StringComparison.OrdinalIgnoreCase)
                    && !posting.Title.Contains(term, StringComparison.OrdinalIgnoreCase)
                    && !(deptName?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false))
                    continue;
            }

            var reqId = req?.Id;
            var applicationCount = reqId is null ? 0 : apps.Count(row => row.JobRequisitionId == reqId);
            var referralCount = reqId is null
                ? 0
                : apps.Count(row => row.JobRequisitionId == reqId && (row.Source ?? "").Contains("Referral", StringComparison.OrdinalIgnoreCase));
            channelByPosting.TryGetValue(posting.Id, out var postingChannels);
            postingChannels ??= [];
            rows.Add(new AtsJobPostingRow(
                posting.PublicId,
                req?.PublicId,
                posting.JobCode,
                posting.Title,
                deptName,
                string.IsNullOrWhiteSpace(posting.PostingType) ? "External" : posting.PostingType,
                posting.AudienceLabel,
                applicationCount,
                referralCount,
                posting.Status,
                posting.PostedDate,
                posting.ClosingDate,
                postingChannels.Count,
                postingChannels.Count(row => row.PostingStatus is "Published Manually" or "Published")));
        }
        return rows;
    }

    public async Task<AtsJobPostingDetail> JobPostingAsync(Guid id, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var posting = await db.JobPostings.AsNoTracking()
            .FirstOrDefaultAsync(row => row.CompanyId == companyId && row.PublicId == id && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Job posting was not found.");
        return await MapJobPostingDetailAsync(companyId, posting, cancellationToken);
    }

    public async Task<AtsJobPostingDetail> SaveJobPostingAsync(AtsJobPostingSave dto, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var postingType = NormalizePostingType(dto.PostingType);
        var status = string.IsNullOrWhiteSpace(dto.Status) ? "Draft" : dto.Status.Trim();
        ValidatePublish(postingType, status, dto.Channels);

        JobPosting posting;
        JobRequisition requisition;
        if (dto.PostingId is Guid publicId)
        {
            posting = await db.JobPostings
                .FirstOrDefaultAsync(row => row.CompanyId == companyId && row.PublicId == publicId && !row.IsDeleted, cancellationToken)
                ?? throw new KeyNotFoundException("Job posting was not found.");
            requisition = await db.JobRequisitions
                .FirstOrDefaultAsync(row => row.CompanyId == companyId && row.JobPostingId == posting.Id, cancellationToken)
                ?? await RequireJobAsync(companyId, dto.RequisitionId, cancellationToken);
        }
        else
        {
            requisition = await RequireJobAsync(companyId, dto.RequisitionId, cancellationToken);
            if (requisition.Status is not ("Open" or "Approved"))
                throw new InvalidOperationException("Approve the Job ID before creating a posting.");

            if (requisition.JobPostingId is long existingId)
            {
                posting = await db.JobPostings.FirstOrDefaultAsync(row => row.Id == existingId && !row.IsDeleted, cancellationToken)
                    ?? await db.JobPostings.FirstOrDefaultAsync(row => row.CompanyId == companyId && row.JobCode == requisition.JobCode && !row.IsDeleted, cancellationToken);

                if (posting is null)
                {
                    posting = new JobPosting
                    {
                        PublicId = Guid.NewGuid(),
                        CompanyId = companyId,
                        JobCode = requisition.JobCode,
                        Title = requisition.Title,
                        DepartmentId = requisition.DepartmentId,
                        DesignationId = requisition.DesignationId,
                        BranchId = requisition.BranchId,
                        EmploymentType = string.IsNullOrWhiteSpace(requisition.EmploymentType) ? "FullTime" : requisition.EmploymentType,
                        Openings = requisition.Openings,
                        MinExperienceYears = requisition.MinExperienceYears,
                        MaxExperienceYears = requisition.MaxExperienceYears,
                        Description = requisition.Description,
                        Requirements = requisition.Skills,
                        CreatedDate = DateTime.UtcNow,
                        CreatedBy = currentUser.UserId,
                        Status = "Draft"
                    };
                    db.JobPostings.Add(posting);
                    await db.SaveChangesAsync(cancellationToken);
                }

                requisition.JobPostingId = posting.Id;
            }
            else
            {
                // JobCode is unique per company. Reuse an orphan posting (same Job ID, FK not linked yet)
                // instead of inserting a duplicate and failing UX_rec_JobPosting_JobCode.
                posting = await db.JobPostings
                    .FirstOrDefaultAsync(row =>
                        row.CompanyId == companyId
                        && row.JobCode == requisition.JobCode
                        && !row.IsDeleted, cancellationToken);

                if (posting is null)
                {
                    posting = new JobPosting
                    {
                        PublicId = Guid.NewGuid(),
                        CompanyId = companyId,
                        JobCode = requisition.JobCode,
                        Title = requisition.Title,
                        DepartmentId = requisition.DepartmentId,
                        DesignationId = requisition.DesignationId,
                        BranchId = requisition.BranchId,
                        EmploymentType = string.IsNullOrWhiteSpace(requisition.EmploymentType) ? "FullTime" : requisition.EmploymentType,
                        Openings = requisition.Openings,
                        MinExperienceYears = requisition.MinExperienceYears,
                        MaxExperienceYears = requisition.MaxExperienceYears,
                        Description = requisition.Description,
                        Requirements = requisition.Skills,
                        CreatedDate = DateTime.UtcNow,
                        CreatedBy = currentUser.UserId,
                        Status = "Draft"
                    };
                    db.JobPostings.Add(posting);
                    await db.SaveChangesAsync(cancellationToken);
                }

                requisition.JobPostingId = posting.Id;
            }
        }

        posting.PostingType = postingType;
        posting.AudienceLabel = string.IsNullOrWhiteSpace(dto.Audience) ? AudienceFor(postingType) : dto.Audience.Trim();
        posting.Status = status;
        posting.PostedDate = dto.PostedDate ?? (status is "Published" or "Scheduled" ? DateOnly.FromDateTime(DateTime.UtcNow) : posting.PostedDate);
        posting.ClosingDate = dto.ExpiryDate;
        posting.AllowInternalApplications = dto.AllowInternalApplications;
        posting.AllowEmployeeReferrals = dto.AllowEmployeeReferrals;
        posting.NotifyInApp = dto.NotifyInApp;
        posting.NotifyEmail = dto.NotifyEmail;
        posting.NotificationTitle = dto.NotificationTitle;
        posting.NotificationMessage = dto.NotificationMessage;
        posting.InternalConfigJson = await NormalizeInternalConfigJsonAsync(companyId, dto.InternalConfigJson, cancellationToken);
        posting.ModifiedDate = DateTime.UtcNow;
        posting.ModifiedBy = currentUser.UserId;

        // Keep requisition ↔ posting linked so Internal Careers can resolve the opportunity.
        if (requisition.JobPostingId != posting.Id)
            requisition.JobPostingId = posting.Id;
        requisition.PostJob = status is "Published" or "Scheduled";
        requisition.ModifiedDate = DateTime.UtcNow;
        if (dto.Channels is { Count: > 0 })
        {
            var links = dto.Channels
                .Where(row => row.Selected && !string.IsNullOrWhiteSpace(row.JobPostingUrl))
                .Select(row => row.JobPostingUrl!.Trim())
                .Distinct()
                .ToList();
            requisition.PostingLinksJson = JsonSerializer.Serialize(links);
        }

        await SyncChannelsAsync(companyId, posting, dto.Channels, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync(companyId, "JobPosting", posting.PublicId, status, null, $"{posting.JobCode}:{postingType}", cancellationToken);

        if (status == "Published" && postingType is "Internal" or "Both" && posting.NotifyInApp)
            logger.LogInformation("Internal posting {JobCode} published for company {CompanyId}; in-app notify flagged.", posting.JobCode, companyId);

        return await JobPostingAsync(posting.PublicId, cancellationToken);
    }

    public async Task<AtsJobPostingDetail> CloseJobPostingAsync(Guid id, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var posting = await db.JobPostings
            .FirstOrDefaultAsync(row => row.CompanyId == companyId && row.PublicId == id && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Job posting was not found.");
        posting.Status = "Closed";
        posting.ModifiedDate = DateTime.UtcNow;
        posting.ModifiedBy = currentUser.UserId;
        var channels = await db.JobPostingChannels
            .Where(row => row.CompanyId == companyId && row.JobPostingId == posting.Id && !row.IsDeleted)
            .ToListAsync(cancellationToken);
        foreach (var channel in channels.Where(row => row.PostingStatus is not ("Closed" or "Cancelled")))
        {
            channel.PostingStatus = "Closed";
            channel.ModifiedDate = DateTime.UtcNow;
            channel.ModifiedBy = currentUser.UserId;
        }
        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync(companyId, "JobPosting", posting.PublicId, "Closed", null, posting.JobCode, cancellationToken);
        return await JobPostingAsync(id, cancellationToken);
    }

    async Task SyncChannelsAsync(
        long companyId,
        JobPosting posting,
        IReadOnlyList<AtsJobPostingChannelDto>? channels,
        CancellationToken cancellationToken)
    {
        var existing = await db.JobPostingChannels
            .Where(row => row.CompanyId == companyId && row.JobPostingId == posting.Id && !row.IsDeleted)
            .ToListAsync(cancellationToken);
        var incoming = (channels ?? [])
            .Where(row => row.Selected || !string.IsNullOrWhiteSpace(row.JobPostingUrl) || !string.IsNullOrWhiteSpace(row.WebsiteUrl))
            .ToList();

        var keepIds = new HashSet<Guid>();
        var order = 0;
        foreach (var dto in incoming)
        {
            var platformType = string.IsNullOrWhiteSpace(dto.PlatformType) ? "Other" : dto.PlatformType.Trim();
            var platformName = string.IsNullOrWhiteSpace(dto.PlatformName)
                ? (PlatformLabels.TryGetValue(platformType, out var label) ? label : platformType)
                : dto.PlatformName.Trim();
            var status = string.IsNullOrWhiteSpace(dto.PostingStatus) ? "Not Started" : dto.PostingStatus.Trim();
            if (status is "Published Manually" or "Published" && string.IsNullOrWhiteSpace(dto.JobPostingUrl))
                throw new InvalidOperationException($"{platformName} requires a job posting URL before marking Published Manually.");
            if (!string.IsNullOrWhiteSpace(dto.JobPostingUrl) && !IsHttpUrl(dto.JobPostingUrl))
                throw new InvalidOperationException($"{platformName} job posting URL must be http or https.");
            if (!string.IsNullOrWhiteSpace(dto.WebsiteUrl) && !IsHttpUrl(dto.WebsiteUrl))
                throw new InvalidOperationException($"{platformName} website URL must be http or https.");

            JobPostingChannel row;
            if (dto.Id != Guid.Empty)
            {
                row = existing.FirstOrDefault(item => item.PublicId == dto.Id)
                    ?? new JobPostingChannel
                    {
                        PublicId = Guid.NewGuid(),
                        CompanyId = companyId,
                        JobPostingId = posting.Id,
                        CreatedDate = DateTime.UtcNow,
                        CreatedBy = currentUser.UserId
                    };
                if (row.Id == 0) db.JobPostingChannels.Add(row);
            }
            else
            {
                row = existing.FirstOrDefault(item => item.PlatformType.Equals(platformType, StringComparison.OrdinalIgnoreCase) && item.PlatformName == platformName)
                    ?? new JobPostingChannel
                    {
                        PublicId = Guid.NewGuid(),
                        CompanyId = companyId,
                        JobPostingId = posting.Id,
                        CreatedDate = DateTime.UtcNow,
                        CreatedBy = currentUser.UserId
                    };
                if (row.Id == 0) db.JobPostingChannels.Add(row);
            }

            row.PlatformType = platformType;
            row.PlatformName = platformName;
            row.WebsiteUrl = NullIfBlank(dto.WebsiteUrl);
            row.JobPostingUrl = NullIfBlank(dto.JobPostingUrl);
            row.PostingStatus = status;
            row.PublishedDate = dto.PublishedDate;
            row.ExpiryDate = dto.ExpiryDate;
            row.Remarks = NullIfBlank(dto.Remarks);
            row.SortOrder = order++;
            row.ModifiedDate = DateTime.UtcNow;
            row.ModifiedBy = currentUser.UserId;
            keepIds.Add(row.PublicId);
        }

        foreach (var row in existing.Where(item => !keepIds.Contains(item.PublicId)))
        {
            row.IsDeleted = true;
            row.DeletedDate = DateTime.UtcNow;
            row.DeletedBy = currentUser.UserId;
        }
    }

    async Task<AtsJobPostingDetail> MapJobPostingDetailAsync(long companyId, JobPosting posting, CancellationToken cancellationToken)
    {
        var req = await db.JobRequisitions.AsNoTracking()
            .FirstOrDefaultAsync(row => row.CompanyId == companyId && row.JobPostingId == posting.Id, cancellationToken);
        var channels = await db.JobPostingChannels.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.JobPostingId == posting.Id && !row.IsDeleted)
            .OrderBy(row => row.SortOrder)
            .ThenBy(row => row.PlatformName)
            .ToListAsync(cancellationToken);

        var dept = posting.DepartmentId is long deptId
            ? await db.Departments.AsNoTracking().Where(row => row.Id == deptId).Select(row => row.Name).FirstOrDefaultAsync(cancellationToken)
            : null;
        var desig = posting.DesignationId is long desigId
            ? await db.Designations.AsNoTracking().Where(row => row.Id == desigId).Select(row => row.Name).FirstOrDefaultAsync(cancellationToken)
            : null;
        var branch = posting.BranchId is long branchId
            ? await db.Branches.AsNoTracking().Where(row => row.Id == branchId).Select(row => row.Name).FirstOrDefaultAsync(cancellationToken)
            : null;

        string? hiringManager = null;
        string? recruiter = null;
        if (req?.HiringManagerEmployeeId is long hmId)
            hiringManager = await EmployeeNameAsync(hmId, cancellationToken);
        if (req?.RecruiterEmployeeId is long recId)
            recruiter = await EmployeeNameAsync(recId, cancellationToken);

        IReadOnlyList<AtsApplicantRow> applications = [];
        IReadOnlyList<AtsApplicantRow> referrals = [];
        if (req is not null)
        {
            var page = await ApplicantsAsync(null, null, null, req.PublicId, "created", true, 1, 100, cancellationToken);
            applications = page.Items;
            referrals = page.Items.Where(row => (row.Source ?? "").Contains("Referral", StringComparison.OrdinalIgnoreCase)).ToList();
        }

        var activity = await db.AtsAudits.AsNoTracking()
            .Where(row => row.CompanyId == companyId && (row.EntityPublicId == posting.PublicId || (req != null && row.EntityPublicId == req.PublicId)))
            .OrderByDescending(row => row.CreatedDate)
            .Take(30)
            .Select(row => new AtsAuditRow(row.PublicId, row.Category, row.Action, row.PreviousJson, row.UpdatedJson, row.CreatedDate))
            .ToListAsync(cancellationToken);

        var channelDtos = channels.Select(MapChannel).ToList();
        if (channelDtos.Count == 0 && posting.PostingType is "External" or "Both")
        {
            channelDtos = DefaultPlatforms.Select((platform, index) => new AtsJobPostingChannelDto(
                Guid.Empty, platform, PlatformLabels[platform], null, null, "Not Started", null, null, null, index, false)).ToList();
        }

        return new AtsJobPostingDetail(
            posting.PublicId,
            req?.PublicId,
            posting.JobCode,
            posting.Title,
            dept,
            desig,
            req?.HiringType,
            posting.Openings,
            req?.Filled ?? 0,
            hiringManager,
            recruiter,
            branch,
            req?.TargetClosureDate,
            posting.Description ?? req?.Description,
            string.IsNullOrWhiteSpace(posting.PostingType) ? "External" : posting.PostingType,
            posting.AudienceLabel,
            posting.Status,
            posting.PostedDate,
            posting.ClosingDate,
            posting.AllowInternalApplications,
            posting.AllowEmployeeReferrals,
            posting.NotifyInApp,
            posting.NotifyEmail,
            posting.NotificationTitle,
            posting.NotificationMessage,
            posting.InternalConfigJson,
            channelDtos,
            applications,
            referrals,
            activity); // ApplicationItems, ReferralItems, Activity
    }

    static AtsJobPostingChannelDto MapChannel(JobPostingChannel row) =>
        new(row.PublicId, row.PlatformType, row.PlatformName, row.WebsiteUrl, row.JobPostingUrl,
            row.PostingStatus, row.PublishedDate, row.ExpiryDate, row.Remarks, row.SortOrder, true);

    async Task<string?> EmployeeNameAsync(long employeeId, CancellationToken cancellationToken)
    {
        var emp = await db.Employees.AsNoTracking().FirstOrDefaultAsync(row => row.Id == employeeId, cancellationToken);
        if (emp is null) return null;
        return $"{emp.FirstName} {emp.LastName}".Trim();
    }

    static string NormalizePostingType(string? value)
    {
        var type = (value ?? "External").Trim();
        return type is "Internal" or "External" or "Both" ? type : "External";
    }

    static string AudienceFor(string postingType) => postingType switch
    {
        "Internal" => "All Eligible Active Employees",
        "Both" => "All Eligible Active Employees",
        _ => "External Platforms"
    };

    static void ValidatePublish(string postingType, string status, IReadOnlyList<AtsJobPostingChannelDto>? channels)
    {
        if (status is not ("Published" or "Ready to Publish")) return;
        // Internal-only publish does not require external platforms.
        if (postingType is "External" or "Both")
        {
            var selected = (channels ?? []).Where(row => row.Selected).ToList();
            if (selected.Count == 0)
                throw new InvalidOperationException(
                    postingType == "Both"
                        ? "For Both posting, select at least one external platform, or switch to Internal Posting."
                        : "Select at least one external platform before publishing.");
            if (status == "Published" && selected.All(row => string.IsNullOrWhiteSpace(row.JobPostingUrl) && row.PostingStatus is not ("Published Manually" or "Published")))
                throw new InvalidOperationException("Enter at least one platform URL or mark a platform Published Manually.");
        }
    }

    static bool IsHttpUrl(string value) =>
        Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    async Task<string?> NormalizeInternalConfigJsonAsync(long companyId, string? json, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(json)) return json;
        try
        {
            var config = JsonSerializer.Deserialize<InternalAudienceConfigDto>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
            if (config is null) return json;

            if (config.EmployeePublicIds is { Count: > 0 })
            {
                var guids = config.EmployeePublicIds
                    .Select(s => Guid.TryParse(s, out var g) ? g : Guid.Empty)
                    .Where(g => g != Guid.Empty)
                    .ToList();
                if (guids.Count > 0)
                {
                    var ids = await db.Employees.AsNoTracking()
                        .Where(e => e.CompanyId == companyId && guids.Contains(e.PublicId))
                        .Select(e => e.Id)
                        .ToListAsync(cancellationToken);
                    config.EmployeeIds = ids;
                }
            }

            if (config.DepartmentPublicIds is { Count: > 0 })
            {
                var guids = config.DepartmentPublicIds
                    .Select(s => Guid.TryParse(s, out var g) ? g : Guid.Empty)
                    .Where(g => g != Guid.Empty)
                    .ToList();
                if (guids.Count > 0)
                {
                    var ids = await db.Departments.AsNoTracking()
                        .Where(d => d.CompanyId == companyId && guids.Contains(d.PublicId))
                        .Select(d => d.Id)
                        .ToListAsync(cancellationToken);
                    config.DepartmentIds = ids;
                }
            }

            if (config.BranchPublicIds is { Count: > 0 })
            {
                var guids = config.BranchPublicIds
                    .Select(s => Guid.TryParse(s, out var g) ? g : Guid.Empty)
                    .Where(g => g != Guid.Empty)
                    .ToList();
                if (guids.Count > 0)
                {
                    var ids = await db.Branches.AsNoTracking()
                        .Where(b => b.CompanyId == companyId && guids.Contains(b.PublicId))
                        .Select(b => b.Id)
                        .ToListAsync(cancellationToken);
                    config.BranchIds = ids;
                }
            }

            return JsonSerializer.Serialize(config);
        }
        catch (JsonException)
        {
            return json;
        }
    }
}
