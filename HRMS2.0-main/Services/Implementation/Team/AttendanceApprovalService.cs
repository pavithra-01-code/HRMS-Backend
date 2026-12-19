using System.Globalization;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Team;
using Hrms.Services.Implementation.Attendance;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Team;

public sealed class AttendanceApprovalService(HrmsDbContext db, TeamContextResolver team, IActivityLogger activityLogger) : IAttendanceApprovalService
{
    static readonly Dictionary<string, string> TypeLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["MissingPunch"] = "Missing Punch",
        ["AttendanceCorrection"] = "Attendance Correction",
        ["OnDuty"] = "On Duty",
        ["HourlyPermission"] = "Hourly Permission",
        ["WorkFromHome"] = "Work From Home"
    };

    public async Task<IReadOnlyList<TeamAttendanceApprovalRowDto>> GetQueueAsync(TeamAttendanceApprovalFilterRequest request, CancellationToken cancellationToken)
    {
        var context = await team.ResolveAsync(cancellationToken);
        var rows = await FilteredAsync(context, request, track: false, cancellationToken);
        return await MapAsync(context, rows, cancellationToken);
    }

    public Task<TeamAttendanceApprovalRowDto> ApproveAsync(Guid id, TeamDecisionRequest request, CancellationToken cancellationToken) =>
        DecideAsync(id, "Approved", request, cancellationToken);

    public Task<TeamAttendanceApprovalRowDto> RejectAsync(Guid id, TeamDecisionRequest request, CancellationToken cancellationToken)
    {
        request.Remarks = RequireRemarks(request.Remarks);
        return DecideAsync(id, "Rejected", request, cancellationToken);
    }

    public async Task<TeamAttendanceApprovalRowDto> VerifyAsync(Guid id, TeamDecisionRequest request, CancellationToken cancellationToken)
    {
        var context = await team.ResolveAsync(cancellationToken);
        if (!context.IsSystemAdmin)
            throw new ProfileRuleException("Only HR can verify attendance requests.");
        var row = await RequireRowAsync(id, cancellationToken);
        if (!context.CanManage(row.EmployeeId))
            throw new ProfileRuleException("You cannot verify this request.");
        if (row.Status != "Approved")
            throw new ProfileRuleException("Only an approved request can be verified.");
        row.Status = "Verified";
        row.VerifiedByUserId = context.UserId;
        row.VerifiedDate = DateTime.UtcNow;
        row.VerifyRemarks = Trim(request.Remarks, 1000);
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = context.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return (await MapAsync(context, [row], cancellationToken))[0];
    }

    public async Task<TeamBulkResultDto> ApproveAllAsync(TeamAttendanceApprovalFilterRequest request, CancellationToken cancellationToken)
    {
        request.Status = "Pending";
        var context = await team.ResolveAsync(cancellationToken);
        var rows = await FilteredAsync(context, request, track: true, cancellationToken);
        foreach (var row in rows)
        {
            Apply(row, context, "Approved", null);
            if (IsWorkFromHome(row.RegularizationType))
                row.AllowWebPunch = true;
            await AttendanceWfhApplicator.ApplyApprovedWorkFromHomeAsync(db, row, cancellationToken);
        }
        await db.SaveChangesAsync(cancellationToken);
        return new TeamBulkResultDto(rows.Count);
    }

    public async Task<TeamBulkResultDto> RejectAllAsync(TeamAttendanceApprovalFilterRequest request, TeamDecisionRequest decision, CancellationToken cancellationToken)
    {
        var remarks = RequireRemarks(decision.Remarks);
        request.Status = "Pending";
        var context = await team.ResolveAsync(cancellationToken);
        var rows = await FilteredAsync(context, request, track: true, cancellationToken);
        foreach (var row in rows)
            Apply(row, context, "Rejected", remarks);
        await db.SaveChangesAsync(cancellationToken);
        return new TeamBulkResultDto(rows.Count);
    }

    async Task<TeamAttendanceApprovalRowDto> DecideAsync(Guid id, string status, TeamDecisionRequest request, CancellationToken cancellationToken)
    {
        var context = await team.ResolveAsync(cancellationToken);
        var row = await RequireRowAsync(id, cancellationToken);
        if (context.Owns(row.EmployeeId))
            throw new ProfileRuleException("You cannot review your own request.");
        if (!context.CanManage(row.EmployeeId))
            throw new ProfileRuleException("You can only review requests from your direct reports.");
        if (row.Status != "Pending")
            throw new ProfileRuleException("Only a pending request can be reviewed.");
        Apply(row, context, status, request.Remarks);
        if (status == "Approved")
        {
            if (IsWorkFromHome(row.RegularizationType))
            {
                row.AllowWebPunch = request.EnableWebPunch != false;
                if (row.AllowWebPunch)
                    await ClearWebPunchOnOverlappingWfhAsync(row, cancellationToken);
            }
            await AttendanceWfhApplicator.ApplyApprovedWorkFromHomeAsync(db, row, cancellationToken);
        }
        await db.SaveChangesAsync(cancellationToken);
        var employeeName = await db.Employees.AsNoTracking()
            .Where(item => item.Id == row.EmployeeId)
            .Select(item => (item.FirstName + " " + item.LastName).Trim())
            .FirstOrDefaultAsync(cancellationToken) ?? "Employee";
        var typeLabel = TypeLabels.GetValueOrDefault(row.RegularizationType, row.RegularizationType);
        await activityLogger.LogAsync(
            "Attendance",
            status,
            $"{status} {typeLabel} for {employeeName}",
            "AttendanceRegularization",
            row.PublicId,
            cancellationToken: cancellationToken);
        return (await MapAsync(context, [row], cancellationToken))[0];
    }

    async Task<List<AttendanceRegularization>> FilteredAsync(TeamContext context, TeamAttendanceApprovalFilterRequest request, bool track, CancellationToken cancellationToken)
    {
        if (context.ReportIds.Count == 0) return [];
        var source = track
            ? db.AttendanceRegularizations.IgnoreQueryFilters()
            : db.AttendanceRegularizations.IgnoreQueryFilters().AsNoTracking();
        var query = source.Where(row => !row.IsDeleted && context.ReportIds.Contains(row.EmployeeId));
        if (!string.IsNullOrWhiteSpace(request.Type))
            query = query.Where(row => row.RegularizationType == request.Type);
        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(row => row.Status == request.Status);
        if (request.From is DateOnly from)
            query = query.Where(row => (row.EndDate ?? row.AttendanceDate) >= from);
        if (request.To is DateOnly to)
            query = query.Where(row => row.AttendanceDate <= to);
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm;
            var matchingEmployees = await db.Employees.AsNoTracking()
                .Where(row => context.ReportIds.Contains(row.Id)
                    && (row.FirstName.Contains(term) || row.LastName.Contains(term) || row.EmployeeCode.Contains(term)))
                .Select(row => row.Id)
                .ToListAsync(cancellationToken);
            query = query.Where(row => matchingEmployees.Contains(row.EmployeeId) || row.Reason.Contains(term));
        }

        return await query.OrderByDescending(row => row.AttendanceDate).ThenByDescending(row => row.CreatedDate).ToListAsync(cancellationToken);
    }

    async Task<IReadOnlyList<TeamAttendanceApprovalRowDto>> MapAsync(TeamContext context, List<AttendanceRegularization> rows, CancellationToken cancellationToken)
    {
        if (rows.Count == 0) return [];
        var employeeIds = rows.Select(row => row.EmployeeId).Distinct().ToList();
        var people = await db.Employees.AsNoTracking()
            .Where(row => employeeIds.Contains(row.Id))
            .Select(row => new { row.Id, row.FirstName, row.LastName, row.EmployeeCode, row.DesignationId })
            .ToListAsync(cancellationToken);
        var designationIds = people.Select(row => row.DesignationId).Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
        var titles = designationIds.Count == 0
            ? new Dictionary<long, string>()
            : await db.Designations.AsNoTracking()
                .Where(row => designationIds.Contains(row.Id))
                .ToDictionaryAsync(row => row.Id, row => row.Name, cancellationToken);
        var peopleMap = people.ToDictionary(row => row.Id);
        return rows.Select(row =>
        {
            peopleMap.TryGetValue(row.EmployeeId, out var person);
            var name = person is null ? "" : $"{person.FirstName} {person.LastName}".Trim();
            var title = person?.DesignationId is long id && titles.TryGetValue(id, out var value) ? value : "";
            return new TeamAttendanceApprovalRowDto(
                row.PublicId,
                row.AttendanceDate,
                row.EndDate,
                name,
                person?.EmployeeCode ?? "",
                title,
                row.RegularizationType,
                TypeLabels.GetValueOrDefault(row.RegularizationType, row.RegularizationType),
                row.Status,
                row.Reason,
                Windows(row),
                row.Status == "Pending" && context.CanManage(row.EmployeeId),
                row.Status == "Approved" && context.IsSystemAdmin && context.CanManage(row.EmployeeId),
                row.AllowWebPunch);
        }).ToList();
    }

    async Task<AttendanceRegularization> RequireRowAsync(Guid id, CancellationToken cancellationToken) =>
        await db.AttendanceRegularizations.IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.PublicId == id && !item.IsDeleted, cancellationToken)
        ?? throw new KeyNotFoundException("Attendance request was not found.");

    static bool IsWorkFromHome(string type) =>
        string.Equals(type, "WorkFromHome", StringComparison.OrdinalIgnoreCase)
        || string.Equals(type, "WFH", StringComparison.OrdinalIgnoreCase);

    async Task ClearWebPunchOnOverlappingWfhAsync(AttendanceRegularization approved, CancellationToken cancellationToken)
    {
        var rangeEnd = approved.EndDate ?? approved.AttendanceDate;
        var overlaps = await db.AttendanceRegularizations.IgnoreQueryFilters()
            .Where(row => row.Id != approved.Id
                && row.EmployeeId == approved.EmployeeId
                && !row.IsDeleted
                && (row.RegularizationType == "WorkFromHome" || row.RegularizationType == "WFH")
                && row.AttendanceDate <= rangeEnd
                && (row.EndDate ?? row.AttendanceDate) >= approved.AttendanceDate)
            .ToListAsync(cancellationToken);
        foreach (var row in overlaps)
            row.AllowWebPunch = false;
    }

    static void Apply(AttendanceRegularization row, TeamContext context, string status, string? remarks)
    {
        row.Status = status;
        row.ReviewedByUserId = context.UserId;
        row.ReviewedDate = DateTime.UtcNow;
        row.ReviewRemarks = Trim(remarks, 1000);
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = context.UserId;
    }

    static List<TeamAttendanceWindowDto> Windows(AttendanceRegularization row)
    {
        if (row.ExpectedCheckIn is DateTime from && row.ExpectedCheckOut is DateTime to)
            return [new TeamAttendanceWindowDto(
                from.ToString("HH:mm", CultureInfo.InvariantCulture),
                to.ToString("HH:mm", CultureInfo.InvariantCulture))];
        return [];
    }

    static string RequireRemarks(string? remarks)
    {
        var text = Trim(remarks, 1000);
        if (string.IsNullOrWhiteSpace(text)) throw new ProfileRuleException("Remarks are required.");
        return text;
    }

    static string? Trim(string? value, int max)
    {
        var text = value?.Trim();
        if (string.IsNullOrWhiteSpace(text)) return null;
        return text.Length <= max ? text : text[..max];
    }
}
