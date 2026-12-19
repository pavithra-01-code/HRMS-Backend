using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Team;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Team;

public sealed class LeaveApprovalService(
    HrmsDbContext db,
    TeamContextResolver team,
    ICurrentUserService currentUser,
    IActivityLogger activityLogger,
    ISpecialPermissionLeaveService spl) : ILeaveApprovalService
{
    public async Task<TeamLeaveApprovalLookupsDto> GetLookupsAsync(CancellationToken cancellationToken)
    {
        var context = await team.ResolveAsync(cancellationToken);
        var types = await db.LeaveTypes.AsNoTracking()
            .Where(row => row.CompanyId == context.CompanyId && row.IsActive)
            .OrderBy(row => row.Name)
            .Select(row => new TeamLeaveTypeOptionDto(row.PublicId, row.Code, row.Name))
            .ToListAsync(cancellationToken);
        return new TeamLeaveApprovalLookupsDto(types);
    }

    public async Task<TeamLeaveApprovalBoardDto> GetBoardAsync(TeamLeaveApprovalFilterRequest request, CancellationToken cancellationToken)
    {
        var context = await team.ResolveAsync(cancellationToken);
        // HR / Super Admin see company-wide leave; managers/leads see direct reports only.
        var companyWide = context.CanHrApprove || context.IsSystemAdmin;
        if (!companyWide && context.ReportIds.Count == 0)
            return new TeamLeaveApprovalBoardDto(0, 0, 0, 0, []);

        var query = db.LeaveRequests.AsNoTracking()
            .Where(row => row.CompanyId == context.CompanyId && row.Status != "Cancelled");
        if (!companyWide)
            query = query.Where(row => context.ReportIds.Contains(row.EmployeeId));
        else if (!context.IsSystemAdmin)
        {
            var sessionEmployeeIds = SessionEmployeeQuery.EmployeeIdScope(db, currentUser, context.CompanyId);
            query = query.Where(row => sessionEmployeeIds.Contains(row.EmployeeId));
        }

        var all = await query.ToListAsync(cancellationToken);
        var approved = all.Count(row => StatusEquals(row.Status, "Approved"));
        var pending = all.Count(row => StatusEquals(row.Status, "Pending"));
        var rejected = all.Count(row => StatusEquals(row.Status, "Rejected"));

        var filtered = all.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(request.Status))
            filtered = filtered.Where(row => StatusEquals(row.Status, request.Status));
        if (request.LeaveTypeId is Guid typeId)
        {
            var typePk = await db.LeaveTypes.AsNoTracking()
                .Where(row => row.PublicId == typeId)
                .Select(row => (long?)row.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (typePk is long id)
                filtered = filtered.Where(row => row.LeaveTypeId == id);
        }
        if (request.From is DateOnly from)
            filtered = filtered.Where(row => row.EndDate >= from);
        if (request.To is DateOnly to)
            filtered = filtered.Where(row => row.StartDate <= to);
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm;
            var employeeScope = db.Employees.AsNoTracking()
                .Where(row => row.CompanyId == context.CompanyId);
            if (!companyWide)
                employeeScope = employeeScope.Where(row => context.ReportIds.Contains(row.Id));
            else if (!context.IsSystemAdmin)
                employeeScope = SessionEmployeeQuery.ForSession(employeeScope, db, currentUser, context.CompanyId);
            var matching = await employeeScope
                .Where(row => row.FirstName.Contains(term) || row.LastName.Contains(term) || row.EmployeeCode.Contains(term))
                .Select(row => row.Id)
                .ToListAsync(cancellationToken);
            var typeIds = await db.LeaveTypes.AsNoTracking()
                .Where(row => row.CompanyId == context.CompanyId && row.Name.Contains(term))
                .Select(row => row.Id)
                .ToListAsync(cancellationToken);
            filtered = filtered.Where(row => matching.Contains(row.EmployeeId) || typeIds.Contains(row.LeaveTypeId) || (row.Reason != null && row.Reason.Contains(term)));
        }

        var rows = filtered.OrderByDescending(row => row.CreatedDate).ToList();
        return new TeamLeaveApprovalBoardDto(approved, pending, rejected, all.Count, await MapAsync(context, rows, cancellationToken));
    }

    public Task<TeamLeaveApprovalRowDto> ApproveAsync(Guid id, TeamDecisionRequest request, CancellationToken cancellationToken) =>
        DecideAsync(id, "Approved", request.Remarks, false, cancellationToken);

    public Task<TeamLeaveApprovalRowDto> RejectAsync(Guid id, TeamDecisionRequest request, CancellationToken cancellationToken) =>
        DecideAsync(id, "Rejected", RequireRemarks(request.Remarks), true, cancellationToken);

    async Task<TeamLeaveApprovalRowDto> DecideAsync(Guid id, string status, string? remarks, bool isReject, CancellationToken cancellationToken)
    {
        var context = await team.ResolveAsync(cancellationToken);
        var row = await db.LeaveRequests.FirstOrDefaultAsync(item => item.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Leave request was not found.");
        if (context.Owns(row.EmployeeId))
            throw new ProfileRuleException("You cannot review your own leave request.");
        var companyWide = context.CanHrApprove || context.IsSystemAdmin;
        if (!companyWide && !context.CanManage(row.EmployeeId))
            throw new ProfileRuleException("You can only review leave from your direct reports.");
        if (companyWide && row.CompanyId != context.CompanyId)
            throw new ProfileRuleException("You can only review leave in your organisation.");
        if (companyWide && !context.IsSystemAdmin)
            await SessionEmployeeQuery.EnsureEmployeeInSessionAsync(db, currentUser, context.CompanyId, row.EmployeeId, cancellationToken);
        if (!StatusEquals(row.Status, "Pending"))
            throw new ProfileRuleException("Only a pending request can be reviewed.");
        row.Status = status;
        row.ApprovedByUserId = context.UserId;
        row.ApprovedDate = DateTime.UtcNow;
        if (isReject) row.RejectionReason = remarks;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = context.UserId;
        await db.SaveChangesAsync(cancellationToken);
        if (await spl.IsSplLeaveTypeAsync(row.CompanyId, row.LeaveTypeId, cancellationToken))
        {
            var leaveDays = row.IsHalfDay ? 0.5m : row.TotalDays;
            if (isReject)
            {
                await spl.ReleaseForRejectedOrCancelledLeaveAsync(
                    row.CompanyId, row.EmployeeId, row.Id, (short)row.StartDate.Year,
                    leaveDays, wasApproved: false, context.UserId, cancellationToken);
            }
            else
            {
                await spl.ConsumeForApprovedLeaveAsync(
                    row.CompanyId, row.EmployeeId, row.Id, (short)row.StartDate.Year,
                    leaveDays, context.UserId, cancellationToken);
            }
        }
        var employeeName = await db.Employees.AsNoTracking()
            .Where(item => item.Id == row.EmployeeId)
            .Select(item => (item.FirstName + " " + item.LastName).Trim())
            .FirstOrDefaultAsync(cancellationToken) ?? "Employee";
        await activityLogger.LogAsync(
            "Leave",
            status,
            $"{status} leave for {employeeName}",
            "LeaveRequest",
            row.PublicId,
            cancellationToken: cancellationToken);
        return (await MapAsync(context, [row], cancellationToken))[0];
    }

    async Task<IReadOnlyList<TeamLeaveApprovalRowDto>> MapAsync(TeamContext context, List<LeaveRequest> rows, CancellationToken cancellationToken)
    {
        if (rows.Count == 0) return [];
        var employeeIds = rows.Select(row => row.EmployeeId).Distinct().ToList();
        var people = await db.Employees.AsNoTracking()
            .Where(row => employeeIds.Contains(row.Id))
            .Select(row => new { row.Id, row.FirstName, row.LastName, row.EmployeeCode, row.DepartmentId })
            .ToListAsync(cancellationToken);
        var departmentIds = people.Select(row => row.DepartmentId).Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
        var departments = departmentIds.Count == 0
            ? new Dictionary<long, string>()
            : await db.Departments.AsNoTracking()
                .Where(row => departmentIds.Contains(row.Id))
                .ToDictionaryAsync(row => row.Id, row => row.Name, cancellationToken);
        var typeIds = rows.Select(row => row.LeaveTypeId).Distinct().ToList();
        var types = await db.LeaveTypes.AsNoTracking()
            .Where(row => typeIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => row.Name, cancellationToken);
        var requestIds = rows.Select(row => row.Id).ToList();
        var handovers = await db.LeaveHandovers.AsNoTracking()
            .Where(row => requestIds.Contains(row.LeaveRequestId))
            .ToListAsync(cancellationToken);
        var colleagueIds = handovers.Select(row => row.HandoverToEmployeeId).Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
        var names = colleagueIds.Count == 0
            ? new Dictionary<long, string>()
            : await db.Employees.AsNoTracking()
                .Where(row => colleagueIds.Contains(row.Id))
                .ToDictionaryAsync(row => row.Id, row => (row.FirstName + " " + row.LastName).Trim(), cancellationToken);
        var peopleMap = people.ToDictionary(row => row.Id);
        return rows.Select(row =>
        {
            peopleMap.TryGetValue(row.EmployeeId, out var person);
            var handover = handovers.FirstOrDefault(item => item.LeaveRequestId == row.Id);
            var colleague = handover?.HandoverToEmployeeId is long id ? names.GetValueOrDefault(id) : null;
            var department = person?.DepartmentId is long deptId ? departments.GetValueOrDefault(deptId, "") : "";
            return new TeamLeaveApprovalRowDto(
                row.PublicId,
                person is null ? "" : $"{person.FirstName} {person.LastName}".Trim(),
                person?.EmployeeCode ?? "",
                department,
                types.GetValueOrDefault(row.LeaveTypeId, ""),
                row.StartDate,
                row.EndDate,
                row.TotalDays,
                colleague,
                handover?.Status,
                row.Status,
                DateOnly.FromDateTime(row.CreatedDate),
                row.Reason ?? "",
                StatusEquals(row.Status, "Pending")
                    && (context.CanHrApprove || context.IsSystemAdmin || context.CanManage(row.EmployeeId)));
        }).ToList();
    }

    static bool StatusEquals(string? actual, string expected) =>
        string.Equals(actual?.Trim(), expected, StringComparison.OrdinalIgnoreCase);

    static string RequireRemarks(string? remarks)
    {
        var text = remarks?.Trim();
        if (string.IsNullOrWhiteSpace(text)) throw new ProfileRuleException("Remarks are required.");
        return text.Length <= 1000 ? text : text[..1000];
    }
}
