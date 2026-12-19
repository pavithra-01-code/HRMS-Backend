using Hrms.DBContext;
using Hrms.Entities;
using OffboardingRow = Hrms.Entities.Offboarding;
using Hrms.Models.Team;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Implementation.Offboarding;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Team;

public sealed class ResignationApprovalService(
    HrmsDbContext db,
    TeamContextResolver team,
    IOffboardingParallelApprovalService parallelApprovals,
    IEmailSender emailSender,
    ILogger<ResignationApprovalService> logger) : IResignationApprovalService
{
    static readonly string[] PendingStatuses =
    [
        "Submitted",
        "PendingManagerReview",
        "PendingHrApproval",
        "AwaitingApprovals",
        "ApproverConfigurationRequired",
        "ClarificationRequested"
    ];

    static readonly string[] ApprovedStatuses =
    [
        "Approved",
        "NoticePeriod",
        "ExitInProgress",
        "SettlementInProgress",
        "DocumentsReady",
        "Completed"
    ];

    static readonly string[] RejectedStatuses = ["Rejected"];

    static readonly string[] AllBoardStatuses =
    [
        ..PendingStatuses,
        ..ApprovedStatuses,
        ..RejectedStatuses
    ];

    public async Task<TeamResignationLookupsDto> GetLookupsAsync(CancellationToken cancellationToken)
    {
        var context = await team.ResolveAsync(cancellationToken);
        List<TeamEmployeeOptionDto> employees;
        if (context.CanHrApprove)
        {
            employees = await db.Employees.AsNoTracking()
                .Where(row => row.CompanyId == context.CompanyId && row.IsActive)
                .OrderBy(row => row.FirstName)
                .Select(row => new TeamEmployeeOptionDto(row.PublicId, (row.FirstName + " " + row.LastName).Trim(), row.EmployeeCode))
                .Take(500)
                .ToListAsync(cancellationToken);
        }
        else if (context.ReportIds.Count == 0)
        {
            employees = [];
        }
        else
        {
            employees = await db.Employees.AsNoTracking()
                .Where(row => context.ReportIds.Contains(row.Id))
                .OrderBy(row => row.FirstName)
                .Select(row => new TeamEmployeeOptionDto(row.PublicId, (row.FirstName + " " + row.LastName).Trim(), row.EmployeeCode))
                .ToListAsync(cancellationToken);
        }

        return new TeamResignationLookupsDto(employees, ["Resignation", "Termination", "EndOfContract", "Retirement", "MutualSeparation"]);
    }

    public async Task<TeamResignationBoardDto> GetQueueAsync(TeamResignationApprovalFilterRequest request, CancellationToken cancellationToken)
    {
        var context = await team.ResolveAsync(cancellationToken);
        if (!context.CanHrApprove && context.ReportIds.Count == 0)
            return new TeamResignationBoardDto(0, 0, 0, 0, []);

        var scoped = ScopedCases(context);
        var pending = await scoped.CountAsync(row => PendingStatuses.Contains(row.Status), cancellationToken);
        var approved = await scoped.CountAsync(row => ApprovedStatuses.Contains(row.Status), cancellationToken);
        var rejected = await scoped.CountAsync(row => RejectedStatuses.Contains(row.Status), cancellationToken);
        var rows = await FilteredAsync(context, request, cancellationToken);
        var items = await MapAsync(context, rows, cancellationToken);
        return new TeamResignationBoardDto(pending, approved, rejected, pending + approved + rejected, items);
    }

    public Task<TeamResignationApprovalRowDto> ManagerApproveAsync(Guid id, TeamDecisionRequest request, CancellationToken cancellationToken) =>
        DecideAsync(id, OffboardingParallelApprovalRules.RoleReportingManager, approve: true, request.Remarks, cancellationToken);

    public Task<TeamResignationApprovalRowDto> ManagerRejectAsync(Guid id, TeamDecisionRequest request, CancellationToken cancellationToken) =>
        DecideAsync(id, OffboardingParallelApprovalRules.RoleReportingManager, approve: false, RequireRemarks(request.Remarks), cancellationToken);

    public Task<TeamResignationApprovalRowDto> DeptHeadApproveAsync(Guid id, TeamDecisionRequest request, CancellationToken cancellationToken) =>
        DecideAsync(id, OffboardingParallelApprovalRules.RoleDepartmentHead, approve: true, request.Remarks, cancellationToken);

    public Task<TeamResignationApprovalRowDto> DeptHeadRejectAsync(Guid id, TeamDecisionRequest request, CancellationToken cancellationToken) =>
        DecideAsync(id, OffboardingParallelApprovalRules.RoleDepartmentHead, approve: false, RequireRemarks(request.Remarks), cancellationToken);

    public Task<TeamResignationApprovalRowDto> HrApproveAsync(Guid id, TeamDecisionRequest request, CancellationToken cancellationToken) =>
        DecideAsync(id, OffboardingParallelApprovalRules.RoleHrApprover, approve: true, request.Remarks, cancellationToken);

    public Task<TeamResignationApprovalRowDto> HrRejectAsync(Guid id, TeamDecisionRequest request, CancellationToken cancellationToken) =>
        DecideAsync(id, OffboardingParallelApprovalRules.RoleHrApprover, approve: false, RequireRemarks(request.Remarks), cancellationToken);

    public async Task<TeamResignationApprovalRowDto> ReturnForCorrectionAsync(Guid id, string role, TeamDecisionRequest request, CancellationToken cancellationToken)
    {
        var context = await team.ResolveAsync(cancellationToken);
        await EnsureParallelAsync(id, cancellationToken);
        await parallelApprovals.DecideAsync(id, role, OffboardingParallelApprovalRules.StatusReturned, RequireRemarks(request.Remarks), cancellationToken);
        var row = await db.Offboardings.AsNoTracking().FirstAsync(item => item.PublicId == id, cancellationToken);
        return (await MapAsync(context, [row], cancellationToken))[0];
    }

    async Task<TeamResignationApprovalRowDto> DecideAsync(Guid id, string role, bool approve, string? remarks, CancellationToken cancellationToken)
    {
        var context = await team.ResolveAsync(cancellationToken);
        var row = await db.Offboardings.FirstOrDefaultAsync(item => item.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Resignation case was not found.");
        if (row.CompanyId != context.CompanyId)
            throw new ProfileRuleException("This resignation belongs to another company.");
        if (context.Owns(row.EmployeeId))
            throw new ProfileRuleException("You cannot review your own resignation.");

        var hasParallel = await db.OffboardingParallelApprovals.AsNoTracking()
            .AnyAsync(item => item.OffboardingId == row.Id && !item.IsDeleted, cancellationToken);

        if (hasParallel || row.Status is "AwaitingApprovals" or "ApproverConfigurationRequired")
        {
            if (!hasParallel)
                await parallelApprovals.InitializeForCaseAsync(row, cancellationToken);
            await parallelApprovals.DecideAsync(
                id,
                role,
                approve ? OffboardingParallelApprovalRules.StatusApproved : OffboardingParallelApprovalRules.StatusRejected,
                remarks,
                cancellationToken);
            row = await db.Offboardings.AsNoTracking().FirstAsync(item => item.PublicId == id, cancellationToken);
            return (await MapAsync(context, [row], cancellationToken))[0];
        }

        // Legacy sequential path for cases without parallel assignments.
        var manager = role == OffboardingParallelApprovalRules.RoleReportingManager;
        var from = row.Status;
        if (manager)
        {
            if (!context.CanManage(row.EmployeeId))
                throw new ProfileRuleException("You can only review resignations from your direct reports.");
            if (row.Status is not "Submitted" and not "PendingManagerReview")
                throw new ProfileRuleException("This case is not waiting for manager review.");
            row.ManagerReviewedByUserId = context.UserId;
            row.ManagerReviewedDate = DateTime.UtcNow;
            row.ManagerRemarks = Trim(remarks, 1000);
            row.Status = approve ? "PendingHrApproval" : "Rejected";
        }
        else if (role == OffboardingParallelApprovalRules.RoleHrApprover)
        {
            if (!context.CanHrApprove)
                throw new ProfileRuleException("Only HR can complete this review.");
            if (row.Status != "PendingHrApproval")
                throw new ProfileRuleException("This case is not waiting for HR review.");
            row.ApprovedByUserId = context.UserId;
            row.ApprovedDate = DateTime.UtcNow;
            row.ApprovalRemarks = Trim(remarks, 1000);
            row.Status = approve ? "Approved" : "Rejected";
            if (approve)
                row.LastWorkingDate ??= row.ProposedLastWorkingDate;
        }
        else
        {
            throw new ProfileRuleException("Department Head parallel approval is not available on this legacy case.");
        }

        row.PreviousStatus = from;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = context.UserId;
        db.OffboardingHistories.Add(new OffboardingHistory
        {
            CompanyId = row.CompanyId,
            OffboardingId = row.Id,
            Action = approve ? (manager ? "ManagerApproved" : "HrApproved") : (manager ? "ManagerRejected" : "HrRejected"),
            FromStatus = from,
            ToStatus = row.Status,
            Remarks = Trim(remarks, 1000),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = context.UserId
        });
        await db.SaveChangesAsync(cancellationToken);
        await NotifyEmployeeDecisionAsync(row, approve, manager, remarks, cancellationToken);
        return (await MapAsync(context, [row], cancellationToken))[0];
    }

    async Task EnsureParallelAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await db.Offboardings.FirstOrDefaultAsync(item => item.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Resignation case was not found.");
        var has = await db.OffboardingParallelApprovals.AsNoTracking()
            .AnyAsync(item => item.OffboardingId == row.Id && !item.IsDeleted, cancellationToken);
        if (!has)
            await parallelApprovals.InitializeForCaseAsync(row, cancellationToken);
    }

    IQueryable<OffboardingRow> ScopedCases(TeamContext context)
    {
        var query = db.Offboardings.AsNoTracking().Where(row => row.CompanyId == context.CompanyId);
        if (context.CanHrApprove)
            return query.Where(row => AllBoardStatuses.Contains(row.Status));
        if (context.EmployeeId is long actorId)
        {
            return query.Where(row =>
                AllBoardStatuses.Contains(row.Status)
                && (context.ReportIds.Contains(row.EmployeeId)
                    || db.OffboardingParallelApprovals.Any(slot =>
                        slot.OffboardingId == row.Id
                        && !slot.IsDeleted
                        && slot.ApproverEmployeeId == actorId)));
        }
        return query.Where(row => context.ReportIds.Contains(row.EmployeeId) && AllBoardStatuses.Contains(row.Status));
    }

    async Task<List<OffboardingRow>> FilteredAsync(TeamContext context, TeamResignationApprovalFilterRequest request, CancellationToken cancellationToken)
    {
        if (!context.CanHrApprove && context.ReportIds.Count == 0) return [];
        var bucket = (request.Status ?? "pending").Trim().ToLowerInvariant();
        var statuses = bucket switch
        {
            "approved" => ApprovedStatuses,
            "rejected" => RejectedStatuses,
            "all" => AllBoardStatuses,
            _ => PendingStatuses
        };

        var query = db.Offboardings.AsNoTracking()
            .Where(row => row.CompanyId == context.CompanyId && statuses.Contains(row.Status));
        if (!context.CanHrApprove)
        {
            if (context.EmployeeId is long actorId)
            {
                query = query.Where(row =>
                    context.ReportIds.Contains(row.EmployeeId)
                    || db.OffboardingParallelApprovals.Any(slot =>
                        slot.OffboardingId == row.Id
                        && !slot.IsDeleted
                        && slot.ApproverEmployeeId == actorId));
            }
            else
            {
                query = query.Where(row => context.ReportIds.Contains(row.EmployeeId));
            }
        }
        if (!string.IsNullOrWhiteSpace(request.Type))
            query = query.Where(row => row.SeparationType == request.Type);
        if (request.EmployeeId is Guid employeePublicId)
        {
            var employeePk = await db.Employees.AsNoTracking()
                .Where(row => row.PublicId == employeePublicId)
                .Select(row => (long?)row.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (employeePk is long id)
                query = query.Where(row => row.EmployeeId == id);
        }
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm;
            var matching = await db.Employees.AsNoTracking()
                .Where(row => row.CompanyId == context.CompanyId
                    && (context.CanHrApprove || context.ReportIds.Contains(row.Id))
                    && (row.FirstName.Contains(term) || row.LastName.Contains(term) || row.EmployeeCode.Contains(term)))
                .Select(row => row.Id)
                .ToListAsync(cancellationToken);
            query = query.Where(row => matching.Contains(row.EmployeeId) || row.CaseNumber.Contains(term));
        }

        return await query.OrderByDescending(row => row.CreatedDate).ToListAsync(cancellationToken);
    }

    async Task<IReadOnlyList<TeamResignationApprovalRowDto>> MapAsync(TeamContext context, List<OffboardingRow> rows, CancellationToken cancellationToken)
    {
        if (rows.Count == 0) return [];
        var employeeIds = rows.Select(row => row.EmployeeId).Distinct().ToList();
        var people = await (
            from employee in db.Employees.AsNoTracking()
            join department in db.Departments.AsNoTracking() on employee.DepartmentId equals department.Id into departments
            from department in departments.DefaultIfEmpty()
            join designation in db.Designations.AsNoTracking() on employee.DesignationId equals designation.Id into designations
            from designation in designations.DefaultIfEmpty()
            where employeeIds.Contains(employee.Id)
            select new
            {
                employee.Id,
                employee.FirstName,
                employee.LastName,
                employee.EmployeeCode,
                employee.JoinDate,
                Department = department != null ? department.Name : null,
                Designation = designation != null ? designation.Name : null
            }
        ).ToListAsync(cancellationToken);
        var assets = await db.AssetAllocations.AsNoTracking()
            .Where(row => employeeIds.Contains(row.EmployeeId) && row.IsCurrent)
            .GroupBy(row => row.EmployeeId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);
        var assetMap = assets.ToDictionary(row => row.Key, row => row.Count);
        var peopleMap = people.ToDictionary(row => row.Id);
        var caseIds = rows.Select(row => row.Id).ToList();
        var parallelRows = await db.OffboardingParallelApprovals.AsNoTracking()
            .Where(item => caseIds.Contains(item.OffboardingId) && !item.IsDeleted)
            .ToListAsync(cancellationToken);
        var parallelByCase = parallelRows.GroupBy(item => item.OffboardingId)
            .ToDictionary(group => group.Key, group => group.ToList());

        var result = new List<TeamResignationApprovalRowDto>();
        foreach (var row in rows)
        {
            peopleMap.TryGetValue(row.EmployeeId, out var person);
            parallelByCase.TryGetValue(row.Id, out var slots);
            slots ??= [];
            var summary = slots.Count == 0
                ? null
                : await parallelApprovals.GetSummaryAsync(row.Id, cancellationToken);

            var canRm = CanDecideSlot(context, slots, OffboardingParallelApprovalRules.RoleReportingManager, row)
                        || ((row.Status is "Submitted" or "PendingManagerReview") && context.CanManage(row.EmployeeId) && slots.Count == 0);
            var canDh = CanDecideSlot(context, slots, OffboardingParallelApprovalRules.RoleDepartmentHead, row);
            var canHr = CanDecideSlot(context, slots, OffboardingParallelApprovalRules.RoleHrApprover, row)
                        || (row.Status == "PendingHrApproval" && context.CanHrApprove && !context.Owns(row.EmployeeId) && slots.Count == 0);
            var canReturn = canRm || canDh || canHr;

            result.Add(new TeamResignationApprovalRowDto(
                row.PublicId,
                row.CaseNumber,
                person is null ? "" : $"{person.FirstName} {person.LastName}".Trim(),
                person?.EmployeeCode ?? "",
                row.SeparationType,
                row.LastWorkingDate ?? row.ProposedLastWorkingDate,
                row.Status,
                NextAction(row.Status, summary?.ProgressLabel),
                assetMap.GetValueOrDefault(row.EmployeeId),
                row.Reason,
                row.Details,
                canRm,
                canHr,
                row.NoticePeriodDays,
                person?.Department,
                person?.Designation,
                row.CreatedDate,
                person?.JoinDate,
                person is null ? null : ExperienceLabel(person.JoinDate),
                row.ManagerRemarks,
                row.ManagerReviewedDate,
                canDh,
                canReturn,
                summary));
        }

        return result;
    }

    bool CanDecideSlot(TeamContext context, List<OffboardingParallelApproval> slots, string role, OffboardingRow row)
    {
        if (context.Owns(row.EmployeeId)) return false;
        var slot = slots.FirstOrDefault(item => item.ApproverRole == role);
        if (slot is null) return false;
        if (slot.ApprovalStatus is not (OffboardingParallelApprovalRules.StatusPending)) return false;
        if (slot.ApproverEmployeeId is null) return false;
        if (context.EmployeeId is long self && self == slot.ApproverEmployeeId) return true;
        if (role == OffboardingParallelApprovalRules.RoleHrApprover && context.CanHrApprove) return true;
        if (role == OffboardingParallelApprovalRules.RoleReportingManager && context.CanManage(row.EmployeeId)) return true;
        return false;
    }

    async Task NotifyEmployeeDecisionAsync(OffboardingRow row, bool approve, bool manager, string? remarks, CancellationToken cancellationToken)
    {
        try
        {
            var employee = await db.Employees.AsNoTracking()
                .Where(item => item.Id == row.EmployeeId)
                .Select(item => new { item.FirstName, item.WorkEmail, item.PersonalEmail })
                .FirstOrDefaultAsync(cancellationToken);
            var to = FirstEmail(row.PersonalEmail, employee?.PersonalEmail, employee?.WorkEmail);
            if (string.IsNullOrWhiteSpace(to) || !emailSender.IsConfigured) return;
            var actor = manager ? "manager" : "HR";
            var subject = approve
                ? $"Offboarding request {row.CaseNumber} approved"
                : $"Offboarding request {row.CaseNumber} rejected";
            var body = $"""
                <p>Hello {(employee?.FirstName ?? "there")},</p>
                <p>Your offboarding request <strong>{row.CaseNumber}</strong> was {(approve ? "approved" : "rejected")} by your {actor}.</p>
                <p>Status: <strong>{row.Status}</strong></p>
                {(string.IsNullOrWhiteSpace(remarks) ? "" : $"<p>Remarks: {System.Net.WebUtility.HtmlEncode(remarks)}</p>")}
                <p>Please sign in to AETRAM HRMS to view the latest status.</p>
                """;
            await emailSender.SendAsync(to, subject, body, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not email offboarding decision for case {CaseNumber}", row.CaseNumber);
        }
    }

    static string NextAction(string status, string? progress = null) => status switch
    {
        "AwaitingApprovals" => progress ?? "Parallel approvals",
        "ApproverConfigurationRequired" => "Assign missing approvers",
        "Submitted" or "PendingManagerReview" => "Manager approval",
        "PendingHrApproval" => "HR approval",
        "ClarificationRequested" => "Clarification",
        "Rejected" => "Closed",
        _ when ApprovedStatuses.Contains(status) => "In progress",
        _ => "—"
    };

    static string ExperienceLabel(DateOnly joinDate)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var months = (today.Year - joinDate.Year) * 12 + (today.Month - joinDate.Month);
        if (today.Day < joinDate.Day) months--;
        if (months < 0) months = 0;
        var years = months / 12;
        var rem = months % 12;
        if (years == 0) return $"{rem} Month{(rem == 1 ? "" : "s")}";
        return $"{years} Year{(years == 1 ? "" : "s")} {rem} Month{(rem == 1 ? "" : "s")}";
    }

    static string RequireRemarks(string? remarks)
    {
        var text = Trim(remarks, 1000);
        if (string.IsNullOrWhiteSpace(text)) throw new ProfileRuleException("Remarks are required.");
        return text;
    }

    static string? FirstEmail(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim();

    static string? Trim(string? value, int max)
    {
        var text = value?.Trim();
        if (string.IsNullOrWhiteSpace(text)) return null;
        return text.Length <= max ? text : text[..max];
    }
}
