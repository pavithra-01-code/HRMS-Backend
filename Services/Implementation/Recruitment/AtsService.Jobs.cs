using System.Text.Json;
using Hrms.Entities;
using Hrms.Models.Recruitment;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Recruitment;

public sealed partial class AtsService
{
    public async Task<AtsJobSummary> JobSummaryAsync(CancellationToken cancellationToken)
    {
        var companyId = await EnsureDefaultsAsync(cancellationToken);
        var jobs = await db.JobRequisitions.AsNoTracking().Where(row => row.CompanyId == companyId).ToListAsync(cancellationToken);
        return new AtsJobSummary(
            jobs.Count,
            jobs.Count(row => row.Status == "Open"),
            jobs.Count(row => row.ApprovalStatus is "Pending Approval" or "Approval Pending" || row.Status == "Pending Approval"),
            jobs.Count(row => row.Status is "Closed" or "Cancelled" or "Archived"),
            jobs.Where(row => row.Status is not "Closed" and not "Cancelled" and not "Archived").Sum(row => Math.Max(0, row.Openings - row.Filled)),
            jobs.Sum(row => row.Filled));
    }

    public async Task<IReadOnlyList<AtsJobRow>> JobsAsync(
        string? search, string? status, string? hiringType, string? department, string? tab, CancellationToken cancellationToken)
    {
        var companyId = await EnsureDefaultsAsync(cancellationToken);
        return await JobsInternalAsync(companyId, search, status, hiringType, department, tab, cancellationToken);
    }

    public async Task<AtsJobDetail> JobDetailAsync(Guid id, CancellationToken cancellationToken)
    {
        var companyId = await EnsureDefaultsAsync(cancellationToken);
        var row = await db.JobRequisitions.AsNoTracking().FirstOrDefaultAsync(item => item.CompanyId == companyId && item.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Job requisition not found.");
        var departments = await db.Departments.AsNoTracking().Where(item => item.CompanyId == companyId)
            .ToDictionaryAsync(item => item.Id, item => item, cancellationToken);
        var designations = await db.Designations.AsNoTracking().Where(item => item.CompanyId == companyId)
            .ToDictionaryAsync(item => item.Id, item => item, cancellationToken);
        var branches = await db.Branches.AsNoTracking().Where(item => item.CompanyId == companyId)
            .ToDictionaryAsync(item => item.Id, item => item, cancellationToken);
        var employees = await db.Employees.AsNoTracking().Where(item => item.CompanyId == companyId)
            .Select(item => new { item.Id, item.PublicId, Name = (item.FirstName + " " + item.LastName).Trim() })
            .ToDictionaryAsync(item => item.Id, cancellationToken);
        string? Emp(long? empId) => empId is long value && employees.TryGetValue(value, out var emp) ? emp.Name : null;
        Guid? EmpPublic(long? empId) => empId is long value && employees.TryGetValue(value, out var emp) ? emp.PublicId : null;

        var appsPage = await ApplicantsAsync(null, null, null, id, null, true, 1, 500, cancellationToken);
        var apps = appsPage.Items;
        var interviews = (await InterviewsAsync(cancellationToken))
            .Where(item => item.JobCode == row.JobCode || apps.Any(app => string.Equals(app.Email, item.Email, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        var documents = (await DocumentsAsync(cancellationToken)).Where(item => item.JobCode == row.JobCode).ToList();
        var offers = (await OffersAsync(cancellationToken)).Where(item => item.JobCode == row.JobCode).ToList();
        var activity = await db.AtsAudits.AsNoTracking()
            .Where(item => item.CompanyId == companyId && item.EntityPublicId == id)
            .OrderByDescending(item => item.CreatedDate)
            .Take(100)
            .Select(item => new AtsAuditRow(item.PublicId, item.Category, item.Action, item.PreviousJson, item.UpdatedJson, item.CreatedDate))
            .ToListAsync(cancellationToken);

        JobPosting? posting = null;
        if (row.JobPostingId is long postingId)
            posting = await db.JobPostings.AsNoTracking().FirstOrDefaultAsync(item => item.Id == postingId, cancellationToken);

        var links = string.IsNullOrWhiteSpace(row.PostingLinksJson)
            ? Array.Empty<string>()
            : JsonSerializer.Deserialize<List<string>>(row.PostingLinksJson)?.ToArray() ?? [];

        var shortlisted = apps.Count(item => item.Stage is "L1 Interview" or "L2 Interview" or "HR Interview" or "Documents" or "Offer");
        var rejected = apps.Count(item => item.Stage == "Rejected");
        var inPipeline = apps.Count(item => item.Stage is not "Hired" and not "Rejected");
        var pipelineStage = ResolvePipelineStage(row, offers);

        return new AtsJobDetail(
            row.PublicId, row.JobCode, row.Title, row.HiringType, row.Openings, row.Filled, row.Status, row.ApprovalStatus,
            row.DepartmentId is long dept && departments.TryGetValue(dept, out var deptRow) ? deptRow.Name : null,
            row.DesignationId is long desig && designations.TryGetValue(desig, out var desigRow) ? desigRow.Name : null,
            row.BranchId is long branch && branches.TryGetValue(branch, out var branchRow) ? branchRow.Name : null,
            row.EmploymentType, row.WorkMode, row.Priority,
            Emp(row.HiringManagerEmployeeId), Emp(row.ReportingManagerEmployeeId), Emp(row.RecruiterEmployeeId),
            row.DepartmentId is long d && departments.TryGetValue(d, out var dRow) ? dRow.PublicId : null,
            row.DesignationId is long g && designations.TryGetValue(g, out var gRow) ? gRow.PublicId : null,
            row.BranchId is long b && branches.TryGetValue(b, out var bRow) ? bRow.PublicId : null,
            EmpPublic(row.HiringManagerEmployeeId), EmpPublic(row.ReportingManagerEmployeeId), EmpPublic(row.RecruiterEmployeeId),
            EmpPublic(row.ReplacingEmployeeId), Emp(row.ReplacingEmployeeId), row.ReplacementReason, row.LastWorkingDate,
            row.MinExperienceYears, row.MaxExperienceYears, row.Skills, row.Description,
            row.CreatedDate, row.ApprovedDate, row.TargetClosureDate, row.ClosedDate, row.ClosedReason, row.ApprovalRemarks,
            row.PostJob || row.JobPostingId != null, links, posting?.Status, posting?.PostedDate, posting?.ClosingDate,
            apps.Count, inPipeline, shortlisted, rejected, pipelineStage, apps, interviews, documents, offers, activity);
    }

    public async Task<AtsJobRow> CreateJobAsync(AtsJobWrite dto, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        if (string.IsNullOrWhiteSpace(dto.Title)) throw new InvalidOperationException("Role / designation is required.");
        var format = await FormatAsync(companyId, cancellationToken);
        var year = DateTime.UtcNow.Year;
        var sequence = await db.JobRequisitions.CountAsync(row => row.CompanyId == companyId && row.CreatedDate.Year == year, cancellationToken) + 1;
        string code;
        do
        {
            code = AtsWorkflow.NextJobCode(format.Prefix, year, sequence, format.Digits);
            sequence++;
        }
        while (await db.JobRequisitions.AnyAsync(row => row.CompanyId == companyId && row.JobCode == code, cancellationToken));

        var submit = dto.SubmitForApproval;
        var row = new JobRequisition
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            JobCode = code,
            Title = dto.Title.Trim(),
            HiringType = string.IsNullOrWhiteSpace(dto.HiringType) ? "New" : dto.HiringType.Trim(),
            Openings = Math.Max(1, dto.Openings),
            DepartmentId = await DepartmentIdAsync(dto.DepartmentId, cancellationToken),
            DesignationId = await DesignationIdAsync(dto.DesignationId, cancellationToken),
            BranchId = await BranchIdAsync(dto.BranchId, cancellationToken),
            HiringManagerEmployeeId = await EmployeeIdAsync(dto.HiringManagerId, cancellationToken),
            ReportingManagerEmployeeId = await EmployeeIdAsync(dto.ReportingManagerId, cancellationToken),
            RecruiterEmployeeId = await EmployeeIdAsync(dto.RecruiterId, cancellationToken),
            ReplacingEmployeeId = await EmployeeIdAsync(dto.ReplacingEmployeeId, cancellationToken),
            ReplacementReason = dto.ReplacementReason,
            LastWorkingDate = dto.LastWorkingDate,
            EmploymentType = dto.EmploymentType,
            WorkMode = dto.WorkMode,
            Priority = dto.Priority,
            MinExperienceYears = dto.MinExperienceYears,
            MaxExperienceYears = dto.MaxExperienceYears,
            TargetClosureDate = dto.TargetClosureDate,
            Skills = dto.Skills,
            Description = dto.Description,
            PostJob = dto.PostJob,
            Status = submit ? "Pending Approval" : "Draft",
            ApprovalStatus = submit ? "Pending Approval" : "Draft",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.JobRequisitions.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync(companyId, "Job", row.PublicId, submit ? "Submitted" : "Created", null, row.JobCode, cancellationToken);
        return (await JobsInternalAsync(companyId, row.JobCode, null, null, null, null, cancellationToken)).First();
    }

    public async Task<AtsJobRow> UpdateJobAsync(Guid id, AtsJobWrite dto, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var row = await RequireJobAsync(companyId, id, cancellationToken);
        if (row.Status is "Closed" or "Cancelled") throw new InvalidOperationException("Closed requisitions cannot be edited.");
        ApplyWrite(row, dto);
        row.DepartmentId = await DepartmentIdAsync(dto.DepartmentId, cancellationToken) ?? row.DepartmentId;
        row.DesignationId = await DesignationIdAsync(dto.DesignationId, cancellationToken) ?? row.DesignationId;
        row.BranchId = await BranchIdAsync(dto.BranchId, cancellationToken) ?? row.BranchId;
        row.HiringManagerEmployeeId = await EmployeeIdAsync(dto.HiringManagerId, cancellationToken) ?? row.HiringManagerEmployeeId;
        row.ReportingManagerEmployeeId = await EmployeeIdAsync(dto.ReportingManagerId, cancellationToken) ?? row.ReportingManagerEmployeeId;
        row.RecruiterEmployeeId = await EmployeeIdAsync(dto.RecruiterId, cancellationToken) ?? row.RecruiterEmployeeId;
        row.ReplacingEmployeeId = await EmployeeIdAsync(dto.ReplacingEmployeeId, cancellationToken) ?? row.ReplacingEmployeeId;
        if (dto.SubmitForApproval)
        {
            row.Status = "Pending Approval";
            row.ApprovalStatus = "Pending Approval";
        }
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync(companyId, "Job", row.PublicId, dto.SubmitForApproval ? "Submitted" : "Updated", null, row.JobCode, cancellationToken);
        return (await JobsInternalAsync(companyId, row.JobCode, null, null, null, null, cancellationToken)).First();
    }

    public async Task<AtsJobRow> SubmitJobAsync(Guid id, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var row = await RequireJobAsync(companyId, id, cancellationToken);
        if (row.Status is not "Draft" and not "Returned") throw new InvalidOperationException("Only draft or returned requisitions can be submitted.");
        row.Status = "Pending Approval";
        row.ApprovalStatus = "Pending Approval";
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync(companyId, "Job", row.PublicId, "Submitted", null, row.JobCode, cancellationToken);
        return (await JobsInternalAsync(companyId, row.JobCode, null, null, null, null, cancellationToken)).First();
    }

    public async Task<AtsJobRow> DecideJobAsync(Guid id, AtsJobDecision dto, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var row = await RequireJobAsync(companyId, id, cancellationToken);
        if (row.ApprovalStatus is not "Pending Approval" and not "Approval Pending" && row.Status != "Pending Approval")
            throw new InvalidOperationException("Requisition is not awaiting approval.");
        var decision = (dto.Decision ?? "").Trim().ToLowerInvariant();
        row.ApprovalRemarks = dto.Remarks;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        switch (decision)
        {
            case "approve":
            case "approved":
                row.ApprovalStatus = "Approved";
                row.Status = "Open";
                row.ApprovedDate = DateTime.UtcNow;
                break;
            case "reject":
            case "rejected":
                row.ApprovalStatus = "Rejected";
                row.Status = "Rejected";
                break;
            case "return":
            case "returned":
                row.ApprovalStatus = "Returned";
                row.Status = "Returned";
                break;
            default:
                throw new InvalidOperationException("Decision must be approve, reject, or return.");
        }
        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync(companyId, "Job", row.PublicId, row.ApprovalStatus, null, dto.Remarks ?? row.JobCode, cancellationToken);
        return (await JobsInternalAsync(companyId, row.JobCode, null, null, null, null, cancellationToken)).First();
    }

    public async Task<AtsJobRow> ApproveJobAsync(Guid id, CancellationToken cancellationToken) =>
        await DecideJobAsync(id, new AtsJobDecision("approve", null), cancellationToken);

    public async Task<AtsJobRow> PostJobAsync(Guid id, string? link, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var row = await RequireJobAsync(companyId, id, cancellationToken);
        if (row.Status != "Open") throw new InvalidOperationException("Approve the requisition before posting it.");
        if (row.JobPostingId is null)
        {
            // JobCode is unique per company — reuse an orphan posting instead of inserting a duplicate.
            var posting = await db.JobPostings
                .FirstOrDefaultAsync(item =>
                    item.CompanyId == companyId
                    && item.JobCode == row.JobCode
                    && !item.IsDeleted, cancellationToken);
            if (posting is null)
            {
                posting = new JobPosting
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = companyId,
                    JobCode = row.JobCode,
                    Title = row.Title,
                    DepartmentId = row.DepartmentId,
                    DesignationId = row.DesignationId,
                    BranchId = row.BranchId,
                    EmploymentType = string.IsNullOrWhiteSpace(row.EmploymentType) ? "FullTime" : row.EmploymentType,
                    Openings = row.Openings,
                    MinExperienceYears = row.MinExperienceYears,
                    MaxExperienceYears = row.MaxExperienceYears,
                    Description = row.Description,
                    Requirements = row.Skills,
                    PostedDate = DateOnly.FromDateTime(DateTime.UtcNow),
                    ClosingDate = row.TargetClosureDate,
                    Status = "Open",
                    CreatedDate = DateTime.UtcNow,
                    CreatedBy = currentUser.UserId
                };
                db.JobPostings.Add(posting);
                await db.SaveChangesAsync(cancellationToken);
            }
            row.JobPostingId = posting.Id;
        }
        var links = string.IsNullOrWhiteSpace(row.PostingLinksJson) ? new List<string>() : JsonSerializer.Deserialize<List<string>>(row.PostingLinksJson) ?? [];
        if (!string.IsNullOrWhiteSpace(link)) links.Add(link.Trim());
        row.PostingLinksJson = JsonSerializer.Serialize(links.Distinct());
        row.PostJob = true;
        row.ModifiedDate = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync(companyId, "Job", row.PublicId, "Posted", null, row.JobCode, cancellationToken);
        return (await JobsInternalAsync(companyId, row.JobCode, null, null, null, null, cancellationToken)).First();
    }

    public async Task<AtsJobRow> CloseJobAsync(Guid id, AtsJobClose dto, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var row = await RequireJobAsync(companyId, id, cancellationToken);
        row.Status = "Closed";
        row.ClosedDate = DateTime.UtcNow;
        row.ClosedReason = dto.Reason;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync(companyId, "Job", row.PublicId, "Closed", null, dto.Reason ?? row.JobCode, cancellationToken);
        return (await JobsInternalAsync(companyId, row.JobCode, null, null, null, null, cancellationToken)).First();
    }

    public async Task<AtsJobRow> AssignRecruiterAsync(Guid id, AtsAssignRecruiter dto, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var row = await RequireJobAsync(companyId, id, cancellationToken);
        var recruiterId = await EmployeeIdAsync(dto.RecruiterId, cancellationToken)
            ?? throw new InvalidOperationException("Recruiter was not found.");
        row.RecruiterEmployeeId = recruiterId;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync(companyId, "Job", row.PublicId, "RecruiterAssigned", null, dto.RecruiterId.ToString(), cancellationToken);
        return (await JobsInternalAsync(companyId, row.JobCode, null, null, null, null, cancellationToken)).First();
    }

    async Task<List<AtsJobRow>> JobsInternalAsync(
        long companyId, string? search, string? status, string? hiringType, string? department, string? tab, CancellationToken cancellationToken)
    {
        var jobs = db.JobRequisitions.AsNoTracking().Where(row => row.CompanyId == companyId);
        var scope = (tab ?? "active").Trim().ToLowerInvariant();
        jobs = scope switch
        {
            "approval" => jobs.Where(row => row.ApprovalStatus == "Pending Approval" || row.Status == "Pending Approval"),
            "posted" => jobs.Where(row => row.PostJob || row.JobPostingId != null),
            "archived" => jobs.Where(row => row.Status == "Closed" || row.Status == "Cancelled" || row.Status == "Archived"),
            _ => jobs.Where(row => row.Status != "Closed" && row.Status != "Cancelled" && row.Status != "Archived")
        };
        if (!string.IsNullOrWhiteSpace(status) && status != "All") jobs = jobs.Where(row => row.Status == status);
        if (!string.IsNullOrWhiteSpace(hiringType) && hiringType != "All") jobs = jobs.Where(row => row.HiringType == hiringType);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            jobs = jobs.Where(row => row.JobCode.Contains(term) || row.Title.Contains(term));
        }
        var list = await jobs.OrderByDescending(row => row.CreatedDate).Take(300).ToListAsync(cancellationToken);
        if (!string.IsNullOrWhiteSpace(department) && department != "All")
        {
            var deptIds = await db.Departments.AsNoTracking()
                .Where(row => row.CompanyId == companyId && row.Name == department)
                .Select(row => row.Id)
                .ToListAsync(cancellationToken);
            list = list.Where(row => row.DepartmentId != null && deptIds.Contains(row.DepartmentId.Value)).ToList();
        }
        var deptMap = await db.Departments.AsNoTracking().Where(row => row.CompanyId == companyId)
            .ToDictionaryAsync(row => row.Id, row => row.Name, cancellationToken);
        var desigMap = await db.Designations.AsNoTracking().Where(row => row.CompanyId == companyId)
            .ToDictionaryAsync(row => row.Id, row => row.Name, cancellationToken);
        var recruiters = await db.Employees.AsNoTracking().Where(row => row.CompanyId == companyId)
            .Select(row => new { row.Id, Name = (row.FirstName + " " + row.LastName).Trim() })
            .ToDictionaryAsync(row => row.Id, row => row.Name, cancellationToken);
        var counts = await db.JobApplications.AsNoTracking().Where(row => row.CompanyId == companyId)
            .GroupBy(row => row.JobRequisitionId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Key, row => row.Count, cancellationToken);
        return list.Select(row => new AtsJobRow(
            row.PublicId, row.JobCode, row.Title, row.HiringType, row.Openings, row.Filled, row.Status, row.ApprovalStatus,
            row.DepartmentId is long dept && deptMap.TryGetValue(dept, out var deptName) ? deptName : null,
            row.DesignationId is long desig && desigMap.TryGetValue(desig, out var desigName) ? desigName : null,
            counts.TryGetValue(row.Id, out var count) ? count : 0, row.CreatedDate,
            row.PostJob || row.JobPostingId != null,
            row.RecruiterEmployeeId is long rec && recruiters.TryGetValue(rec, out var recName) ? recName : null)).ToList();
    }

    static void ApplyWrite(JobRequisition row, AtsJobWrite dto)
    {
        row.Title = string.IsNullOrWhiteSpace(dto.Title) ? row.Title : dto.Title.Trim();
        row.HiringType = string.IsNullOrWhiteSpace(dto.HiringType) ? row.HiringType : dto.HiringType.Trim();
        row.Openings = dto.Openings > 0 ? dto.Openings : row.Openings;
        row.ReplacementReason = dto.ReplacementReason ?? row.ReplacementReason;
        row.LastWorkingDate = dto.LastWorkingDate ?? row.LastWorkingDate;
        row.EmploymentType = dto.EmploymentType ?? row.EmploymentType;
        row.WorkMode = dto.WorkMode ?? row.WorkMode;
        row.Priority = dto.Priority ?? row.Priority;
        row.MinExperienceYears = dto.MinExperienceYears ?? row.MinExperienceYears;
        row.MaxExperienceYears = dto.MaxExperienceYears ?? row.MaxExperienceYears;
        row.TargetClosureDate = dto.TargetClosureDate ?? row.TargetClosureDate;
        row.Skills = dto.Skills ?? row.Skills;
        row.Description = dto.Description ?? row.Description;
        row.PostJob = dto.PostJob;
    }

    static string ResolvePipelineStage(JobRequisition row, IReadOnlyList<AtsOfferRow> offers)
    {
        if (row.Status is "Closed" or "Cancelled" or "Archived") return "Closed";
        if (row.Status is "Draft" or "Pending Approval" or "Rejected" or "Returned") return "Requisition Created";
        if (row.ApprovalStatus == "Approved" && row.Status != "Open") return "Approved";
        if (row.Status == "Open" && offers.Any(item => item.Status is "Released" or "Accepted")) return "Offer";
        if (row.Status == "Open") return "Hiring In Progress";
        if (row.ApprovalStatus == "Approved") return "Approved";
        return "Requisition Created";
    }

    async Task<long?> BranchIdAsync(Guid? id, CancellationToken cancellationToken) =>
        id is null ? null : await db.Branches.Where(row => row.PublicId == id).Select(row => (long?)row.Id).FirstOrDefaultAsync(cancellationToken);
}
