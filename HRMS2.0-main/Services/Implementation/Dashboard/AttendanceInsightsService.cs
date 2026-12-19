using System.Globalization;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Dashboard;
using Hrms.Services.Implementation.Attendance;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Dashboard;

/// <summary>
/// HR dashboard attendance insights for the Workforce Trend drawer.
/// Aggregates existing Attendance, LeaveRequest, AttendanceRegularization and AttendanceLog data.
/// Leave/WFH/permissions/exceptions/check-ins aggregate existing attendance data.
/// Break Analysis in the UI prefers dedicated EmployeeBreakLog monitoring APIs;
/// bundle break rows still fall back to session-gap vs Shift.BreakMinutes when no break logs exist.
/// </summary>
public sealed class AttendanceInsightsService(HrmsDbContext db, ICurrentUserService currentUser) : IAttendanceInsightsService
{
    public async Task<AttendanceInsightsBundleDto> GetBundleAsync(AttendanceInsightsFilter filter, CancellationToken cancellationToken)
    {
        var scope = await ResolveScopeAsync(filter, cancellationToken);
        var (start, end) = ResolvePeriod(filter);
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize <= 0 ? 20 : filter.PageSize, 1, 100);
        var search = (filter.Search ?? string.Empty).Trim();

        var employees = await LoadEmployeesAsync(scope, cancellationToken);
        if (!string.IsNullOrWhiteSpace(search))
        {
            employees = employees
                .Where(row =>
                    row.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || row.Code.Contains(search, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        var employeeIds = employees.Select(row => row.Id).ToList();
        var employeeById = employees.ToDictionary(row => row.Id);

        var attendances = employeeIds.Count == 0
            ? []
            : await db.Attendances.AsNoTracking()
                .Where(row =>
                    !row.IsDeleted
                    && employeeIds.Contains(row.EmployeeId)
                    && row.AttendanceDate >= start
                    && row.AttendanceDate <= end)
                .Select(row => new AttSnap(
                    row.Id,
                    row.EmployeeId,
                    row.AttendanceDate,
                    row.FirstCheckIn,
                    row.LastCheckOut,
                    row.Status,
                    row.WorkHours,
                    row.ShiftId,
                    row.Remarks))
                .ToListAsync(cancellationToken);

        var leaveDays = employeeIds.Count == 0
            ? []
            : await (
                from day in db.LeaveRequestDays.AsNoTracking()
                join req in db.LeaveRequests.AsNoTracking() on day.LeaveRequestId equals req.Id
                join type in db.LeaveTypes.AsNoTracking() on req.LeaveTypeId equals type.Id
                where !day.IsDeleted
                      && !req.IsDeleted
                      && employeeIds.Contains(req.EmployeeId)
                      && day.LeaveDate >= start
                      && day.LeaveDate <= end
                select new LeaveSnap(req.EmployeeId, day.LeaveDate, day.Unit, req.Status, type.Name)
            ).ToListAsync(cancellationToken);

        var requests = employeeIds.Count == 0
            ? []
            : await db.AttendanceRegularizations.AsNoTracking()
                .Where(row =>
                    !row.IsDeleted
                    && employeeIds.Contains(row.EmployeeId)
                    && row.AttendanceDate <= end
                    && (row.EndDate ?? row.AttendanceDate) >= start)
                .Select(row => new RequestSnap(
                    row.PublicId,
                    row.EmployeeId,
                    row.AttendanceDate,
                    row.EndDate,
                    row.RegularizationType,
                    row.Status,
                    row.ExpectedCheckIn,
                    row.ExpectedCheckOut,
                    row.ReviewRemarks,
                    row.ReviewedByUserId))
                .ToListAsync(cancellationToken);

        var shiftBreak = await db.Shifts.AsNoTracking()
            .Where(row => !row.IsDeleted)
            .Select(row => new { row.Id, row.BreakMinutes })
            .ToDictionaryAsync(row => row.Id, row => row.BreakMinutes, cancellationToken);

        var attendanceIds = attendances.Select(row => row.Id).ToList();
        var logs = attendanceIds.Count == 0
            ? []
            : await db.AttendanceLogs.AsNoTracking()
                .Where(row => !row.IsDeleted && attendanceIds.Contains(row.AttendanceId))
                .Select(row => new LogSnap(row.AttendanceId, row.CheckInTime, row.CheckOutTime, row.CheckOutNote))
                .ToListAsync(cancellationToken);
        var logsByAttendance = logs.GroupBy(row => row.AttendanceId).ToDictionary(group => group.Key, group => group.ToList());

        var approvedLeave = leaveDays.Where(row => IsApproved(row.Status)).ToList();
        var approvedWfh = ExpandRequests(requests.Where(row =>
            IsApproved(row.Status) && AttendanceRequestValidation.IsWorkFromHome(row.Type)).ToList(), start, end);
        var approvedOd = ExpandRequests(requests.Where(row =>
            IsApproved(row.Status)
            && AttendanceSubmissionTypes.Normalize(row.Type) == "OnDuty").ToList(), start, end);
        var approvedPermissions = requests
            .Where(row => IsApproved(row.Status) && AttendanceSubmissionTypes.Normalize(row.Type) == "HourlyPermission")
            .Where(row => row.Date >= start && row.Date <= end)
            .ToList();

        var leaveByEmployee = approvedLeave.GroupBy(row => row.EmployeeId).ToDictionary(group => group.Key, group => group.ToList());
        var wfhByEmployee = approvedWfh.GroupBy(row => row.EmployeeId).ToDictionary(group => group.Key, group => group.ToList());
        var coveredLeaveDates = approvedLeave.Select(row => (row.EmployeeId, row.Date)).ToHashSet();
        var coveredWfhDates = approvedWfh.Select(row => (row.EmployeeId, row.Date)).ToHashSet();
        var coveredOdDates = approvedOd.Select(row => (row.EmployeeId, row.Date)).ToHashSet();
        var coveredPermissionDates = approvedPermissions.Select(row => (row.EmployeeId, row.Date)).ToHashSet();

        var leaveWfhRows = BuildLeaveWfhRows(employeeById, leaveByEmployee, wfhByEmployee, leaveDays, filter.Status);
        var allPermissions = requests
            .Where(row => AttendanceSubmissionTypes.Normalize(row.Type) == "HourlyPermission")
            .Where(row => row.Date >= start && row.Date <= end)
            .ToList();
        var permissionRows = BuildPermissionRows(employeeById, allPermissions, filter.Status);

        var pendingLeaveDates = leaveDays
            .Where(row => IsPending(row.Status))
            .Select(row => (row.EmployeeId, row.Date))
            .ToHashSet();
        var rejectedLeaveDates = leaveDays
            .Where(row => IsRejected(row.Status))
            .Select(row => (row.EmployeeId, row.Date))
            .ToHashSet();
        var pendingWfhDates = ExpandRequests(requests.Where(row =>
                IsPending(row.Status) && AttendanceRequestValidation.IsWorkFromHome(row.Type)).ToList(), start, end)
            .Select(row => (row.EmployeeId, row.Date))
            .ToHashSet();
        var rejectedWfhDates = ExpandRequests(requests.Where(row =>
                IsRejected(row.Status) && AttendanceRequestValidation.IsWorkFromHome(row.Type)).ToList(), start, end)
            .Select(row => (row.EmployeeId, row.Date))
            .ToHashSet();

        var exceptionRows = BuildExceptions(
            attendances,
            employeeById,
            coveredLeaveDates,
            coveredWfhDates,
            coveredOdDates,
            coveredPermissionDates,
            pendingLeaveDates,
            rejectedLeaveDates,
            pendingWfhDates,
            rejectedWfhDates,
            requests);
        var checkInRows = BuildCheckIns(attendances, employeeById);
        var breakSummaries = employeeIds.Count == 0
            ? []
            : await db.EmployeeBreakDailySummaries.AsNoTracking()
                .Where(row =>
                    employeeIds.Contains(row.EmployeeId)
                    && row.AttendanceDate >= start
                    && row.AttendanceDate <= end
                    && row.TotalExcessMinutes > 0)
                .ToListAsync(cancellationToken);
        var breakRows = breakSummaries.Count > 0
            ? BuildBreaksFromSummaries(breakSummaries, employeeById)
            : BuildBreaks(attendances, logsByAttendance, employeeById, shiftBreak);

        var summary = new AttendanceInsightsSummaryDto(
            leaveWfhRows.Count(row => row.LeaveDays > 0),
            leaveWfhRows.Sum(row => row.LeaveDays),
            leaveWfhRows.Count(row => row.WfhDays > 0),
            leaveWfhRows.Sum(row => row.WfhDays),
            approvedPermissions.Select(row => row.EmployeeId).Distinct().Count(),
            exceptionRows
                .Where(IsNotPunchedWithoutApprovedLeaveWfh)
                .Select(row => row.EmployeeId)
                .Distinct()
                .Count(),
            breakRows.Count,
            breakRows.Sum(row => row.ExcessMinutes),
            employeeIds.Count);

        var checkInSummary = new CheckInInsightSummaryDto(
            checkInRows.Count(row => row.FirstCheckIn is not null && row.LastCheckOut is not null && row.LastCheckOut != "Not Recorded"),
            checkInRows.Count(row => row.FirstCheckIn is not null && (row.LastCheckOut is null || row.LastCheckOut == "Not Recorded")),
            checkInRows.Count(row => row.FirstCheckIn is null && row.LastCheckOut is not null && row.LastCheckOut != "Not Recorded"),
            FormatDuration(AverageWorkMinutes(attendances)),
            attendances.Count == 0 ? null : attendances.Max(row => row.Date));

        var breakSummary = new BreakInsightSummaryDto(
            breakRows.Count,
            breakRows.Sum(row => row.ExcessMinutes),
            breakRows.Sum(row => row.Occurrences),
            breakRows.Count == 0 ? 0 : (int)Math.Round(breakRows.Average(row => row.ExcessMinutes)));

        return new AttendanceInsightsBundleDto(
            new AttendanceInsightsPeriodDto(start, end),
            summary,
            Page(leaveWfhRows, page, pageSize),
            Page(permissionRows, page, pageSize),
            Page(exceptionRows, page, pageSize),
            Page(checkInRows, page, pageSize),
            checkInSummary,
            Page(breakRows, page, pageSize),
            breakSummary);
    }

    public async Task<AttendanceInsightsDashboardSummaryDto> GetDashboardSummaryAsync(
        AttendanceInsightsFilter filter,
        CancellationToken cancellationToken)
    {
        var scope = await ResolveScopeAsync(filter, cancellationToken);
        var (start, end) = ResolvePeriod(filter);
        // Keep home charts bounded so daily aggregation stays responsive.
        if (end.DayNumber - start.DayNumber > 89)
            start = end.AddDays(-89);

        var employees = await LoadEmployeesAsync(scope, cancellationToken);
        var employeeIds = employees.Select(row => row.Id).ToList();
        var employeeById = employees.ToDictionary(row => row.Id);
        var tracked = employeeIds.Count;

        var attendances = employeeIds.Count == 0
            ? []
            : await db.Attendances.AsNoTracking()
                .Where(row =>
                    !row.IsDeleted
                    && employeeIds.Contains(row.EmployeeId)
                    && row.AttendanceDate >= start
                    && row.AttendanceDate <= end)
                .Select(row => new AttSnap(
                    row.Id,
                    row.EmployeeId,
                    row.AttendanceDate,
                    row.FirstCheckIn,
                    row.LastCheckOut,
                    row.Status,
                    row.WorkHours,
                    row.ShiftId,
                    row.Remarks))
                .ToListAsync(cancellationToken);

        var leaveDays = employeeIds.Count == 0
            ? []
            : await (
                from day in db.LeaveRequestDays.AsNoTracking()
                join req in db.LeaveRequests.AsNoTracking() on day.LeaveRequestId equals req.Id
                join type in db.LeaveTypes.AsNoTracking() on req.LeaveTypeId equals type.Id
                where !day.IsDeleted
                      && !req.IsDeleted
                      && employeeIds.Contains(req.EmployeeId)
                      && day.LeaveDate >= start
                      && day.LeaveDate <= end
                select new LeaveSnap(req.EmployeeId, day.LeaveDate, day.Unit, req.Status, type.Name)
            ).ToListAsync(cancellationToken);

       var requests = employeeIds.Count == 0
            ? []
            : await db.AttendanceRegularizations.AsNoTracking()
                .Where(row =>
                    !row.IsDeleted
                    && employeeIds.Contains(row.EmployeeId)
                    && row.AttendanceDate <= end
                    && (row.EndDate ?? row.AttendanceDate) >= start)
                .Select(row => new RequestSnap(
                    row.PublicId,
                    row.EmployeeId,
                    row.AttendanceDate,
                    row.EndDate,
                    row.RegularizationType,
                    row.Status,
                    row.ExpectedCheckIn,
                    row.ExpectedCheckOut,
                    row.ReviewRemarks,
                    row.ReviewedByUserId))
                .ToListAsync(cancellationToken);

        var shiftBreak = await db.Shifts.AsNoTracking()
            .Where(row => !row.IsDeleted)
            .Select(row => new { row.Id, row.BreakMinutes })
            .ToDictionaryAsync(row => row.Id, row => row.BreakMinutes, cancellationToken);

        var attendanceIds = attendances.Select(row => row.Id).ToList();
        var logs = attendanceIds.Count == 0
            ? []
            : await db.AttendanceLogs.AsNoTracking()
                .Where(row => !row.IsDeleted && attendanceIds.Contains(row.AttendanceId))
                .Select(row => new LogSnap(row.AttendanceId, row.CheckInTime, row.CheckOutTime, row.CheckOutNote))
                .ToListAsync(cancellationToken);
        var logsByAttendance = logs.GroupBy(row => row.AttendanceId).ToDictionary(group => group.Key, group => group.ToList());

        var approvedLeave = leaveDays.Where(row => IsApproved(row.Status)).ToList();
        var approvedWfh = ExpandRequests(requests.Where(row =>
            IsApproved(row.Status) && AttendanceRequestValidation.IsWorkFromHome(row.Type)).ToList(), start, end);
        var approvedOd = ExpandRequests(requests.Where(row =>
            IsApproved(row.Status)
            && AttendanceSubmissionTypes.Normalize(row.Type) == "OnDuty").ToList(), start, end);
        var approvedPermissions = requests
            .Where(row => IsApproved(row.Status) && AttendanceSubmissionTypes.Normalize(row.Type) == "HourlyPermission")
            .Where(row => row.Date >= start && row.Date <= end)
            .ToList();

        var leaveByEmployee = approvedLeave.GroupBy(row => row.EmployeeId).ToDictionary(group => group.Key, group => group.ToList());
        var wfhByEmployee = approvedWfh.GroupBy(row => row.EmployeeId).ToDictionary(group => group.Key, group => group.ToList());
        var coveredLeaveDates = approvedLeave.Select(row => (row.EmployeeId, row.Date)).ToHashSet();
        var coveredWfhDates = approvedWfh.Select(row => (row.EmployeeId, row.Date)).ToHashSet();
        var coveredOdDates = approvedOd.Select(row => (row.EmployeeId, row.Date)).ToHashSet();
        var coveredPermissionDates = approvedPermissions.Select(row => (row.EmployeeId, row.Date)).ToHashSet();

        var leaveWfhRows = BuildLeaveWfhRows(employeeById, leaveByEmployee, wfhByEmployee, leaveDays, null);
        var pendingLeaveDates = leaveDays
            .Where(row => IsPending(row.Status))
            .Select(row => (row.EmployeeId, row.Date))
            .ToHashSet();
        var rejectedLeaveDates = leaveDays
            .Where(row => IsRejected(row.Status))
            .Select(row => (row.EmployeeId, row.Date))
            .ToHashSet();
        var pendingWfhDates = ExpandRequests(requests.Where(row =>
                IsPending(row.Status) && AttendanceRequestValidation.IsWorkFromHome(row.Type)).ToList(), start, end)
            .Select(row => (row.EmployeeId, row.Date))
            .ToHashSet();
        var rejectedWfhDates = ExpandRequests(requests.Where(row =>
                IsRejected(row.Status) && AttendanceRequestValidation.IsWorkFromHome(row.Type)).ToList(), start, end)
            .Select(row => (row.EmployeeId, row.Date))
            .ToHashSet();
        var exceptionRows = BuildExceptions(
            attendances,
            employeeById,
            coveredLeaveDates,
            coveredWfhDates,
            coveredOdDates,
            coveredPermissionDates,
            pendingLeaveDates,
            rejectedLeaveDates,
            pendingWfhDates,
            rejectedWfhDates,
            requests);

        var breakSummaries = employeeIds.Count == 0
            ? []
            : await db.EmployeeBreakDailySummaries.AsNoTracking()
                .Where(row =>
                    employeeIds.Contains(row.EmployeeId)
                    && row.AttendanceDate >= start
                    && row.AttendanceDate <= end
                    && row.TotalExcessMinutes > 0)
                .ToListAsync(cancellationToken);
        var usedBreakLogs = breakSummaries.Count > 0;
        var breakRows = usedBreakLogs
            ? BuildBreaksFromSummaries(breakSummaries, employeeById)
            : BuildBreaks(attendances, logsByAttendance, employeeById, shiftBreak);

        var summary = new AttendanceInsightsSummaryDto(
            leaveWfhRows.Count(row => row.LeaveDays > 0),
            leaveWfhRows.Sum(row => row.LeaveDays),
            leaveWfhRows.Count(row => row.WfhDays > 0),
            leaveWfhRows.Sum(row => row.WfhDays),
            approvedPermissions.Select(row => row.EmployeeId).Distinct().Count(),
            exceptionRows
                .Where(IsNotPunchedWithoutApprovedLeaveWfh)
                .Select(row => row.EmployeeId)
                .Distinct()
                .Count(),
            breakRows.Count,
            breakRows.Sum(row => row.ExcessMinutes),
            tracked);

        var byDay = attendances.GroupBy(row => row.Date).ToDictionary(group => group.Key, group => group.ToList());
        var wfhByDay = approvedWfh
            .GroupBy(row => row.Date)
            .ToDictionary(group => group.Key, group => group.Select(row => row.EmployeeId).Distinct().Count());
        var breakByDay = usedBreakLogs
            ? breakSummaries
                .GroupBy(row => row.AttendanceDate)
                .ToDictionary(group => group.Key, group => group.Select(row => row.EmployeeId).Distinct().Count())
            : BuildDailyBreakExceededCounts(attendances, logsByAttendance, shiftBreak);
        var daily = new List<AttendanceInsightsDailyTrendPointDto>();
        for (var cursor = start; cursor <= end; cursor = cursor.AddDays(1))
        {
            byDay.TryGetValue(cursor, out var slice);
            slice ??= [];
            var present = slice.Count(row =>
                string.Equals(row.Status, "Present", StringComparison.OrdinalIgnoreCase)
                || string.Equals(row.Status, "Late", StringComparison.OrdinalIgnoreCase));
            var absent = slice.Count(row => string.Equals(row.Status, "Absent", StringComparison.OrdinalIgnoreCase));
            var onLeave = slice.Count(row =>
                string.Equals(row.Status, "OnLeave", StringComparison.OrdinalIgnoreCase)
                || string.Equals(row.Status, "On Leave", StringComparison.OrdinalIgnoreCase));
            wfhByDay.TryGetValue(cursor, out var wfh);
            breakByDay.TryGetValue(cursor, out var breakExceeded);
            daily.Add(new AttendanceInsightsDailyTrendPointDto(
                cursor.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                cursor.ToString("dd MMM", CultureInfo.InvariantCulture),
                present,
                absent,
                onLeave,
                tracked,
                PercentOfTracked(present, tracked),
                wfh,
                PercentOfTracked(wfh, tracked),
                breakExceeded,
                PercentOfTracked(breakExceeded, tracked)));
        }

        return new AttendanceInsightsDashboardSummaryDto(
            new AttendanceInsightsPeriodDto(start, end),
            summary,
            daily,
            new AttendanceInsightsLeaveWfhDistributionDto(
                summary.OnLeaveEmployees,
                summary.OnLeaveDays,
                summary.WorkFromHomeEmployees,
                summary.WorkFromHomeDays),
            usedBreakLogs ? "EmployeeBreakLog" : "SessionGapEstimate");
    }

    public async Task<EmployeeAttendanceHistoryDto> GetEmployeeHistoryAsync(
        Guid employeeId,
        AttendanceInsightsFilter filter,
        CancellationToken cancellationToken)
    {
        var scope = await ResolveScopeAsync(filter, cancellationToken);
        var (start, end) = ResolvePeriod(filter);
        var employee = await db.Employees.AsNoTracking()
            .Where(row => row.PublicId == employeeId && !row.IsDeleted)
            .Select(row => new
            {
                row.Id,
                row.PublicId,
                row.EmployeeCode,
                Name = ((row.FirstName ?? "") + " " + (row.LastName ?? "")).Trim(),
                row.CompanyId,
                row.DepartmentId,
                row.BranchId,
                row.DesignationId,
                row.ReportingManagerId,
            })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Employee was not found.");

        if (scope.CompanyId is long company && employee.CompanyId != company)
            throw new UnauthorizedAccessException("Employee is outside the selected organization.");
        if (scope.DepartmentId is long dept && employee.DepartmentId != dept)
            throw new UnauthorizedAccessException("Employee is outside the selected department.");
        if (scope.BranchId is long branch && employee.BranchId != branch)
            throw new UnauthorizedAccessException("Employee is outside the selected location.");

        var department = employee.DepartmentId is long d
            ? await db.Departments.AsNoTracking().Where(row => row.Id == d).Select(row => row.Name).FirstOrDefaultAsync(cancellationToken)
            : null;
        var location = employee.BranchId is long b
            ? await db.Branches.AsNoTracking().Where(row => row.Id == b).Select(row => row.Name).FirstOrDefaultAsync(cancellationToken)
            : null;
        var designation = employee.DesignationId is long des
            ? await db.Designations.AsNoTracking().Where(row => row.Id == des).Select(row => row.Name).FirstOrDefaultAsync(cancellationToken)
            : null;
        var manager = employee.ReportingManagerId is long mgr
            ? await db.Employees.AsNoTracking()
                .Where(row => row.Id == mgr)
                .Select(row => ((row.FirstName ?? "") + " " + (row.LastName ?? "")).Trim())
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        var attendances = await db.Attendances.AsNoTracking()
            .Where(row => !row.IsDeleted && row.EmployeeId == employee.Id && row.AttendanceDate >= start && row.AttendanceDate <= end)
            .Select(row => new AttSnap(row.Id, row.EmployeeId, row.AttendanceDate, row.FirstCheckIn, row.LastCheckOut, row.Status, row.WorkHours, row.ShiftId, row.Remarks))
            .ToListAsync(cancellationToken);
        var attendanceIds = attendances.Select(row => row.Id).ToList();
        var logs = attendanceIds.Count == 0
            ? []
            : await db.AttendanceLogs.AsNoTracking()
                .Where(row => !row.IsDeleted && attendanceIds.Contains(row.AttendanceId))
                .Select(row => new LogSnap(row.AttendanceId, row.CheckInTime, row.CheckOutTime, row.CheckOutNote))
                .ToListAsync(cancellationToken);
        var logsByAttendance = logs.GroupBy(row => row.AttendanceId).ToDictionary(group => group.Key, group => group.ToList());
        var shiftBreak = await db.Shifts.AsNoTracking()
            .Where(row => !row.IsDeleted)
            .Select(row => new { row.Id, row.BreakMinutes })
            .ToDictionaryAsync(row => row.Id, row => row.BreakMinutes, cancellationToken);

        var leaveDays = await (
            from day in db.LeaveRequestDays.AsNoTracking()
            join req in db.LeaveRequests.AsNoTracking() on day.LeaveRequestId equals req.Id
            where !day.IsDeleted && !req.IsDeleted && req.EmployeeId == employee.Id && day.LeaveDate >= start && day.LeaveDate <= end && req.Status == "Approved"
            select new { day.LeaveDate, day.Unit }
        ).ToListAsync(cancellationToken);

        var wfhDates = ExpandRequests(
            await db.AttendanceRegularizations.AsNoTracking()
                .Where(row =>
                    !row.IsDeleted
                    && row.EmployeeId == employee.Id
                    && row.Status == "Approved"
                    && row.AttendanceDate <= end
                    && (row.EndDate ?? row.AttendanceDate) >= start)
                .Select(row => new RequestSnap(row.PublicId, row.EmployeeId, row.AttendanceDate, row.EndDate, row.RegularizationType, row.Status, row.ExpectedCheckIn, row.ExpectedCheckOut, row.ReviewRemarks, row.ReviewedByUserId))
                .ToListAsync(cancellationToken),
            start,
            end)
            .Where(row => AttendanceRequestValidation.IsWorkFromHome(row.Type))
            .Select(row => row.Date)
            .ToHashSet();

        var permissions = await db.AttendanceRegularizations.AsNoTracking()
            .Where(row =>
                !row.IsDeleted
                && row.EmployeeId == employee.Id
                && row.Status == "Approved"
                && row.AttendanceDate >= start
                && row.AttendanceDate <= end)
            .ToListAsync(cancellationToken);
        var permissionCount = permissions.Count(row => AttendanceSubmissionTypes.Normalize(row.RegularizationType) == "HourlyPermission");

        var days = new List<EmployeeAttendanceDayDto>();
        for (var cursor = start; cursor <= end; cursor = cursor.AddDays(1))
        {
            var att = attendances.FirstOrDefault(row => row.Date == cursor);
            var allowed = att?.ShiftId is long shiftId && shiftBreak.TryGetValue(shiftId, out var mins) ? mins : 60;
            var gap = att is null ? 0 : SessionGapMinutes(logsByAttendance.GetValueOrDefault(att.Id) ?? []);
            var excess = Math.Max(0, gap - allowed);
            var leaveUnit = leaveDays.Where(row => row.LeaveDate == cursor).Sum(row => row.Unit);
            string type;
            if (leaveUnit > 0) type = "Leave";
            else if (wfhDates.Contains(cursor)) type = "WFH";
            else if (att is null) type = cursor.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? "Weekly Off" : "Absent";
            else if (string.Equals(att.Status, "OnLeave", StringComparison.OrdinalIgnoreCase)) type = "Leave";
            else if (att.FirstCheckIn is null && att.LastCheckOut is null) type = "Missing Punch";
            else if (att.FirstCheckIn is not null && att.LastCheckOut is null) type = "Missing Check-out";
            else type = NormalizeStatus(att.Status);

            days.Add(new EmployeeAttendanceDayDto(
                cursor,
                cursor.ToString("ddd", CultureInfo.InvariantCulture),
                Clock(att?.FirstCheckIn),
                att?.LastCheckOut is null && att?.FirstCheckIn is not null ? "Not Recorded" : Clock(att?.LastCheckOut),
                gap,
                allowed,
                excess,
                FormatDuration(WorkMinutes(att)),
                type,
                att?.Remarks));
        }

        var present = days.Count(row => row.AttendanceType is "Present" or "Late" or "WorkFromHome");
        var leaveTotal = leaveDays.Sum(row => row.Unit);
        var wfhTotal = (decimal)wfhDates.Count;
        var breakDays = days.Count(row => row.ExcessMinutes > 0);
        var totalHours = FormatDuration(attendances.Sum(WorkMinutes));
        var workingDenom = Math.Max(1, days.Count(row => row.AttendanceType is not ("Weekly Off" or "Holiday")));
        var donut = new List<AttendanceDonutSliceDto>
        {
            new("present", "Present", Math.Round(present * 100m / workingDenom, 1)),
            new("leave", "Leave", Math.Round(leaveTotal * 100m / workingDenom, 1)),
            new("wfh", "WFH", Math.Round(wfhTotal * 100m / workingDenom, 1)),
            new("permission", "Permission", Math.Round(permissionCount * 100m / workingDenom, 1)),
        };

        return new EmployeeAttendanceHistoryDto(
            employee.PublicId,
            string.IsNullOrWhiteSpace(employee.Name) ? employee.EmployeeCode : employee.Name,
            employee.EmployeeCode,
            department ?? "—",
            location ?? "—",
            designation,
            manager,
            new EmployeeAttendanceHistorySummaryDto(present, leaveTotal, wfhTotal, permissionCount, breakDays, totalHours),
            days,
            donut);
    }

    public async Task MarkReviewedAsync(AttendanceInsightReviewDto dto, CancellationToken cancellationToken)
    {
        var employee = await db.Employees.FirstOrDefaultAsync(row => row.PublicId == dto.EmployeeId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Employee was not found.");
        var attendance = await db.Attendances.FirstOrDefaultAsync(
            row => !row.IsDeleted && row.EmployeeId == employee.Id && row.AttendanceDate == dto.Date,
            cancellationToken);
        if (attendance is null)
            throw new KeyNotFoundException("Attendance record was not found for the selected date.");

        var stamp = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        var note = $"[{stamp}] {dto.Category}/{dto.Action}: {(dto.Remarks ?? "Reviewed").Trim()}";
        attendance.Remarks = string.IsNullOrWhiteSpace(attendance.Remarks) ? note : $"{attendance.Remarks}\n{note}";
        attendance.ModifiedDate = DateTime.UtcNow;
        attendance.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
    }

    async Task<Scope> ResolveScopeAsync(AttendanceInsightsFilter filter, CancellationToken cancellationToken)
    {
        long? companyId = null;
        if (filter.OrganizationId is Guid org && org != Guid.Empty)
        {
            companyId = await db.Companies.AsNoTracking()
                .Where(row => row.PublicId == org)
                .Select(row => (long?)row.Id)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException("The selected organization is not available.");
        }

        long? departmentId = null;
        if (filter.DepartmentId is Guid dept && dept != Guid.Empty)
        {
            departmentId = await db.Departments.AsNoTracking()
                .Where(row => row.PublicId == dept && (companyId == null || row.CompanyId == companyId))
                .Select(row => (long?)row.Id)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException("The selected department is not available.");
        }

        long? branchId = null;
        if (filter.LocationId is Guid loc && loc != Guid.Empty)
        {
            branchId = await db.Branches.AsNoTracking()
                .Where(row => row.PublicId == loc && (companyId == null || row.CompanyId == companyId))
                .Select(row => (long?)row.Id)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException("The selected location is not available.");
        }

        return new Scope(companyId, departmentId, branchId);
    }

    async Task<List<EmpSnap>> LoadEmployeesAsync(Scope scope, CancellationToken cancellationToken)
    {
        var query = db.Employees.AsNoTracking().Where(row => !row.IsDeleted);
        if (scope.CompanyId is long company)
        {
            query = query.Where(row => row.CompanyId == company);
            query = SessionEmployeeQuery.ForSession(query, db, currentUser, company);
        }
        else if (currentUser.CompanyId is long sessionCompany)
        {
            query = SessionEmployeeQuery.ForSession(query, db, currentUser, sessionCompany);
        }
        if (scope.DepartmentId is long dept) query = query.Where(row => row.DepartmentId == dept);
        if (scope.BranchId is long branch) query = query.Where(row => row.BranchId == branch);

        var rows = await query
            .Select(row => new
            {
                row.Id,
                row.PublicId,
                row.EmployeeCode,
                Name = ((row.FirstName ?? "") + " " + (row.LastName ?? "")).Trim(),
                row.DepartmentId,
                row.BranchId,
            })
            .ToListAsync(cancellationToken);

        var deptIds = rows.Where(row => row.DepartmentId.HasValue).Select(row => row.DepartmentId!.Value).Distinct().ToList();
        var branchIds = rows.Where(row => row.BranchId.HasValue).Select(row => row.BranchId!.Value).Distinct().ToList();
        var departments = deptIds.Count == 0
            ? new Dictionary<long, string>()
            : await db.Departments.AsNoTracking().Where(row => deptIds.Contains(row.Id)).ToDictionaryAsync(row => row.Id, row => row.Name, cancellationToken);
        var branches = branchIds.Count == 0
            ? new Dictionary<long, string>()
            : await db.Branches.AsNoTracking().Where(row => branchIds.Contains(row.Id)).ToDictionaryAsync(row => row.Id, row => row.Name, cancellationToken);

        return rows.Select(row => new EmpSnap(
            row.Id,
            row.PublicId,
            string.IsNullOrWhiteSpace(row.Name) ? row.EmployeeCode : row.Name,
            row.EmployeeCode,
            row.DepartmentId is long d && departments.TryGetValue(d, out var dn) ? dn : "—",
            row.BranchId is long b && branches.TryGetValue(b, out var bn) ? bn : "—")).ToList();
    }

    static (DateOnly Start, DateOnly End) ResolvePeriod(AttendanceInsightsFilter filter)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (filter.StartDate is DateOnly start && filter.EndDate is DateOnly end)
            return start <= end ? (start, end) : (end, start);
        return (today.AddDays(-29), today);
    }

    static bool IsApproved(string status) =>
        string.Equals(status, "Approved", StringComparison.OrdinalIgnoreCase)
        || string.Equals(status, "Verified", StringComparison.OrdinalIgnoreCase);

    static bool IsPending(string status) =>
        string.Equals(status, "Pending", StringComparison.OrdinalIgnoreCase)
        || string.Equals(status, "Submitted", StringComparison.OrdinalIgnoreCase)
        || string.Equals(status, "WaitingApproval", StringComparison.OrdinalIgnoreCase);

    static bool IsRejected(string status) =>
        string.Equals(status, "Rejected", StringComparison.OrdinalIgnoreCase)
        || string.Equals(status, "Denied", StringComparison.OrdinalIgnoreCase)
        || string.Equals(status, "Cancelled", StringComparison.OrdinalIgnoreCase);

    static List<RequestDay> ExpandRequests(IReadOnlyList<RequestSnap> rows, DateOnly start, DateOnly end)
    {
        var result = new List<RequestDay>();
        foreach (var row in rows)
        {
            var from = row.Date < start ? start : row.Date;
            var to = (row.EndDate ?? row.Date);
            if (to > end) to = end;
            for (var cursor = from; cursor <= to; cursor = cursor.AddDays(1))
                result.Add(new RequestDay(row.EmployeeId, cursor, row.Type, row.Status));
        }
        return result;
    }

    static List<LeaveWfhInsightRowDto> BuildLeaveWfhRows(
        Dictionary<long, EmpSnap> employees,
        Dictionary<long, List<LeaveSnap>> leaveByEmployee,
        Dictionary<long, List<RequestDay>> wfhByEmployee,
        IReadOnlyList<LeaveSnap> allLeave,
        string? statusFilter)
    {
        var ids = leaveByEmployee.Keys.Union(wfhByEmployee.Keys).Distinct();
        var rows = new List<LeaveWfhInsightRowDto>();
        foreach (var id in ids)
        {
            if (!employees.TryGetValue(id, out var emp)) continue;
            var leave = leaveByEmployee.GetValueOrDefault(id) ?? [];
            var wfh = wfhByEmployee.GetValueOrDefault(id) ?? [];
            var leaveDays = leave.Sum(row => row.Unit);
            var wfhDays = (decimal)wfh.Count;
            if (leaveDays <= 0 && wfhDays <= 0) continue;
            var lastLeave = leave.Count == 0 ? (DateOnly?)null : leave.Max(row => row.Date);
            var lastWfh = wfh.Count == 0 ? (DateOnly?)null : wfh.Max(row => row.Date);
            DateOnly? last = lastLeave is null ? lastWfh
                : lastWfh is null ? lastLeave
                : lastLeave > lastWfh ? lastLeave : lastWfh;
            var leaveType = leave.OrderByDescending(row => row.Date).Select(row => row.LeaveType).FirstOrDefault();
            var statuses = allLeave.Where(row => row.EmployeeId == id).Select(row => row.Status)
                .Concat(wfh.Select(row => row.Status))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var status = statuses.Count == 1 ? statuses[0] : statuses.Contains("Approved", StringComparer.OrdinalIgnoreCase) ? "Approved" : statuses.FirstOrDefault() ?? "Approved";
            if (!string.IsNullOrWhiteSpace(statusFilter)
                && !string.Equals(status, statusFilter, StringComparison.OrdinalIgnoreCase))
                continue;
            rows.Add(new LeaveWfhInsightRowDto(
                emp.PublicId, emp.Name, emp.Code, emp.Department, emp.Location,
                leaveDays, wfhDays, last, leaveType, status));
        }
        return rows.OrderBy(row => row.EmployeeName).ToList();
    }

    static List<PermissionInsightRowDto> BuildPermissionRows(
        Dictionary<long, EmpSnap> employees,
        IReadOnlyList<RequestSnap> permissions,
        string? statusFilter)
    {
        var rows = new List<PermissionInsightRowDto>();
        foreach (var row in permissions)
        {
            if (!employees.TryGetValue(row.EmployeeId, out var emp)) continue;
            if (!string.IsNullOrWhiteSpace(statusFilter)
                && !string.Equals(row.Status, statusFilter, StringComparison.OrdinalIgnoreCase)
                && string.Equals(statusFilter, "Approved", StringComparison.OrdinalIgnoreCase) == false)
            {
                // keep when filter matches below
            }
            if (!string.IsNullOrWhiteSpace(statusFilter)
                && !string.Equals(row.Status, statusFilter, StringComparison.OrdinalIgnoreCase))
                continue;

            var minutes = row.ExpectedCheckIn is DateTime from && row.ExpectedCheckOut is DateTime to
                ? Math.Max(0, (int)(to - from).TotalMinutes)
                : 0;
            rows.Add(new PermissionInsightRowDto(
                row.PublicId,
                emp.PublicId,
                emp.Name,
                emp.Code,
                emp.Department,
                "Hourly Permission",
                row.Date,
                minutes,
                row.Status,
                null));
        }
        return rows.OrderByDescending(row => row.Date).ThenBy(row => row.EmployeeName).ToList();
    }

    static List<ExceptionInsightRowDto> BuildExceptions(
        IReadOnlyList<AttSnap> attendances,
        Dictionary<long, EmpSnap> employees,
        HashSet<(long EmployeeId, DateOnly Date)> leave,
        HashSet<(long EmployeeId, DateOnly Date)> wfh,
        HashSet<(long EmployeeId, DateOnly Date)> od,
        HashSet<(long EmployeeId, DateOnly Date)> permission,
        HashSet<(long EmployeeId, DateOnly Date)> pendingLeave,
        HashSet<(long EmployeeId, DateOnly Date)> rejectedLeave,
        HashSet<(long EmployeeId, DateOnly Date)> pendingWfh,
        HashSet<(long EmployeeId, DateOnly Date)> rejectedWfh,
        IReadOnlyList<RequestSnap> requests)
    {
        var rows = new List<ExceptionInsightRowDto>();
        foreach (var att in attendances)
        {
            if (!employees.TryGetValue(att.EmployeeId, out var emp)) continue;
            var key = (att.EmployeeId, att.Date);
            var coveredByLeaveOrWfh = leave.Contains(key) || wfh.Contains(key);
            var covered = coveredByLeaveOrWfh
                || od.Contains(key)
                || permission.Contains(key);
            var waitingLeaveOrWfh = pendingLeave.Contains(key) || pendingWfh.Contains(key);
            var rejectedLeaveOrWfh = rejectedLeave.Contains(key) || rejectedWfh.Contains(key);
            var related = requests
                .Where(row =>
                    row.EmployeeId == att.EmployeeId
                    && att.Date >= row.Date
                    && att.Date <= (row.EndDate ?? row.Date))
                .OrderByDescending(row => IsApproved(row.Status))
                .ThenByDescending(row => IsPending(row.Status))
                .FirstOrDefault();
            var relatedLabel = ResolveRelatedLabel(
                leave.Contains(key),
                wfh.Contains(key),
                pendingLeave.Contains(key),
                pendingWfh.Contains(key),
                rejectedLeave.Contains(key),
                rejectedWfh.Contains(key),
                related);
            var (status, classification) = ClassifyException(
                covered,
                waitingLeaveOrWfh,
                rejectedLeaveOrWfh,
                related);

            // Not punched: no check-in and no check-out (with or without Leave/WFH cover).
            if (att.FirstCheckIn is null && att.LastCheckOut is null)
            {
                var notPunchedCategory = coveredByLeaveOrWfh
                    ? (leave.Contains(key) ? "Not Punched · Approved Leave" : "Not Punched · Approved WFH")
                    : waitingLeaveOrWfh
                        ? "Not Punched · Leave/WFH Waiting Approval"
                        : rejectedLeaveOrWfh
                            ? "Not Punched · Leave/WFH Not Approved"
                            : "Not Punched · No Leave/WFH";
                rows.Add(new ExceptionInsightRowDto(
                    emp.PublicId, emp.Name, emp.Code, emp.Department,
                    notPunchedCategory,
                    att.Date,
                    null,
                    null,
                    relatedLabel,
                    status,
                    classification));
                continue;
            }

            if (att.FirstCheckIn is null && att.LastCheckOut is not null)
            {
                rows.Add(new ExceptionInsightRowDto(
                    emp.PublicId, emp.Name, emp.Code, emp.Department,
                    "Missing Check-in",
                    att.Date,
                    null,
                    Clock(att.LastCheckOut),
                    relatedLabel,
                    status,
                    classification));
            }

            if (att.FirstCheckIn is not null && att.LastCheckOut is null)
            {
                rows.Add(new ExceptionInsightRowDto(
                    emp.PublicId, emp.Name, emp.Code, emp.Department,
                    "Missing Check-out",
                    att.Date,
                    Clock(att.FirstCheckIn),
                    "Not Recorded",
                    relatedLabel,
                    status,
                    classification));
            }

            if (att.LateMinutesImplied() && !covered)
            {
                // Late is informational via LateMinutes on entity — only flag when status is Late and no coverage.
                if (string.Equals(att.Status, "Late", StringComparison.OrdinalIgnoreCase))
                {
                    rows.Add(new ExceptionInsightRowDto(
                        emp.PublicId, emp.Name, emp.Code, emp.Department,
                        "Late Check-in",
                        att.Date,
                        Clock(att.FirstCheckIn),
                        Clock(att.LastCheckOut) ?? "Not Recorded",
                        relatedLabel,
                        status,
                        classification));
                }
            }
        }
        return rows.OrderByDescending(row => row.Date).ThenBy(row => row.EmployeeName).ToList();
    }

    static string? ResolveRelatedLabel(
        bool approvedLeave,
        bool approvedWfh,
        bool pendingLeave,
        bool pendingWfh,
        bool rejectedLeave,
        bool rejectedWfh,
        RequestSnap? related)
    {
        if (approvedLeave) return "Leave (Approved)";
        if (approvedWfh) return "WFH (Approved)";
        if (pendingLeave) return "Leave (Waiting Approval)";
        if (pendingWfh) return "WFH (Waiting Approval)";
        if (rejectedLeave) return "Leave (Not Approved)";
        if (rejectedWfh) return "WFH (Not Approved)";
        return related is null ? null : $"{related.Type} ({related.Status})";
    }

    static (string Status, string Classification) ClassifyException(
        bool covered,
        bool waitingLeaveOrWfh,
        bool rejectedLeaveOrWfh,
        RequestSnap? related)
    {
        if (covered)
            return ("Covered by approved Leave/WFH", "Covered");

        if (waitingLeaveOrWfh || (related is not null && IsPending(related.Status)))
            return ("Waiting Approval", "Waiting Approval");

        if (rejectedLeaveOrWfh || (related is not null && IsRejected(related.Status)))
            return ("Not Approved", "Not Approved");

        return ("Not Punched · No Approved Leave/WFH", "Without Permission");
    }

    static bool IsWithoutPermissionClassification(string? classification) =>
        classification is "Without Permission"
            or "Waiting Approval"
            or "Not Approved"
            or "Confirmed Without Permission"
            or "Pending Attendance Review";

    /// <summary>Not punched and Leave/WFH is missing, pending, or rejected (not approved).</summary>
    static bool IsNotPunchedWithoutApprovedLeaveWfh(ExceptionInsightRowDto row) =>
        row.ExceptionType.StartsWith("Not Punched", StringComparison.OrdinalIgnoreCase)
        && IsWithoutPermissionClassification(row.Classification);

    static List<CheckInInsightRowDto> BuildCheckIns(IReadOnlyList<AttSnap> attendances, Dictionary<long, EmpSnap> employees)
    {
        return attendances
            .GroupBy(row => row.EmployeeId)
            .Select(group =>
            {
                var latest = group.OrderByDescending(row => row.Date).First();
                if (!employees.TryGetValue(latest.EmployeeId, out var emp)) return null;
                var status = latest.FirstCheckIn is not null && latest.LastCheckOut is null
                    ? "Missing Check-out"
                    : latest.FirstCheckIn is null && latest.LastCheckOut is not null
                        ? "Missing Check-in"
                        : NormalizeStatus(latest.Status);
                return new CheckInInsightRowDto(
                    emp.PublicId,
                    emp.Name,
                    emp.Code,
                    emp.Department,
                    latest.Date,
                    Clock(latest.FirstCheckIn),
                    latest.FirstCheckIn is not null && latest.LastCheckOut is null ? "Not Recorded" : Clock(latest.LastCheckOut),
                    FormatDuration(WorkMinutes(latest)),
                    status);
            })
            .Where(row => row is not null)
            .Cast<CheckInInsightRowDto>()
            .OrderBy(row => row.EmployeeName)
            .ToList();
    }

    static decimal PercentOfTracked(int count, int tracked) =>
        tracked <= 0 ? 0m : Math.Round(count * 100m / tracked, 1, MidpointRounding.AwayFromZero);

    /// <summary>Per-day distinct employees whose session gaps exceed shift break allowance.</summary>
    static Dictionary<DateOnly, int> BuildDailyBreakExceededCounts(
        IReadOnlyList<AttSnap> attendances,
        Dictionary<long, List<LogSnap>> logsByAttendance,
        Dictionary<long, int> shiftBreak)
    {
        var byDay = new Dictionary<DateOnly, HashSet<long>>();
        foreach (var att in attendances)
        {
            var logs = logsByAttendance.GetValueOrDefault(att.Id) ?? [];
            var gap = SessionGapMinutes(logs);
            if (gap <= 0) continue;
            var allowed = att.ShiftId is long shiftId && shiftBreak.TryGetValue(shiftId, out var mins) ? mins : 60;
            if (gap - allowed <= 0) continue;
            if (!byDay.TryGetValue(att.Date, out var set))
            {
                set = [];
                byDay[att.Date] = set;
            }
            set.Add(att.EmployeeId);
        }
        return byDay.ToDictionary(pair => pair.Key, pair => pair.Value.Count);
    }

    static List<BreakInsightRowDto> BuildBreaksFromSummaries(
        IReadOnlyList<EmployeeBreakDailySummary> summaries,
        Dictionary<long, EmpSnap> employees)
    {
        var byEmployee = new Dictionary<long, BreakAgg>();
        foreach (var summary in summaries)
        {
            if (!byEmployee.TryGetValue(summary.EmployeeId, out var agg))
            {
                agg = new BreakAgg(0, 0, 0, null, summary.TotalAllowedMinutes);
                byEmployee[summary.EmployeeId] = agg;
            }
            byEmployee[summary.EmployeeId] = agg with
            {
                MaxBreak = Math.Max(agg.MaxBreak, summary.TotalActualMinutes),
                Excess = agg.Excess + summary.TotalExcessMinutes,
                Occurrences = agg.Occurrences + Math.Max(1, summary.ExceededBreakCount),
                LastDate = summary.AttendanceDate,
                Allowed = summary.TotalAllowedMinutes,
            };
        }

        var rows = new List<BreakInsightRowDto>();
        foreach (var (employeeId, agg) in byEmployee)
        {
            if (!employees.TryGetValue(employeeId, out var emp)) continue;
            rows.Add(new BreakInsightRowDto(
                emp.PublicId,
                emp.Name,
                emp.Code,
                emp.Department,
                agg.MaxBreak,
                agg.Allowed,
                agg.Excess,
                agg.Occurrences,
                agg.LastDate,
                "Open"));
        }
        return rows.OrderByDescending(row => row.ExcessMinutes).ThenBy(row => row.EmployeeName).ToList();
    }

    static List<BreakInsightRowDto> BuildBreaks(
        IReadOnlyList<AttSnap> attendances,
        Dictionary<long, List<LogSnap>> logsByAttendance,
        Dictionary<long, EmpSnap> employees,
        Dictionary<long, int> shiftBreak)
    {
        var byEmployee = new Dictionary<long, BreakAgg>();
        foreach (var att in attendances)
        {
            var logs = logsByAttendance.GetValueOrDefault(att.Id) ?? [];
            var gap = SessionGapMinutes(logs);
            if (gap <= 0) continue;
            var allowed = att.ShiftId is long shiftId && shiftBreak.TryGetValue(shiftId, out var mins) ? mins : 60;
            var excess = gap - allowed;
            if (excess <= 0) continue;
            if (!byEmployee.TryGetValue(att.EmployeeId, out var agg))
            {
                agg = new BreakAgg(0, 0, 0, null, allowed);
                byEmployee[att.EmployeeId] = agg;
            }
            byEmployee[att.EmployeeId] = agg with
            {
                MaxBreak = Math.Max(agg.MaxBreak, gap),
                Excess = agg.Excess + excess,
                Occurrences = agg.Occurrences + 1,
                LastDate = att.Date,
                Allowed = allowed,
            };
        }

        var rows = new List<BreakInsightRowDto>();
        foreach (var (employeeId, agg) in byEmployee)
        {
            if (!employees.TryGetValue(employeeId, out var emp)) continue;
            rows.Add(new BreakInsightRowDto(
                emp.PublicId,
                emp.Name,
                emp.Code,
                emp.Department,
                agg.MaxBreak,
                agg.Allowed,
                agg.Excess,
                agg.Occurrences,
                agg.LastDate,
                "Open"));
        }
        return rows.OrderByDescending(row => row.ExcessMinutes).ThenBy(row => row.EmployeeName).ToList();
    }

    /// <summary>
    /// Break intervals = gaps between consecutive closed AttendanceLog sessions on the same day.
    /// Does not treat missing-punch span or single in/out gap as a break.
    /// </summary>
    static int SessionGapMinutes(IReadOnlyList<LogSnap> logs)
    {
        var sessions = logs
            .Where(row => row.CheckOutNote != "Superseded by a later check-in")
            .Where(row => row.CheckOutTime is DateTime outAt && outAt > row.CheckInTime)
            .OrderBy(row => row.CheckInTime)
            .ToList();
        if (sessions.Count < 2) return 0;
        var total = 0;
        for (var i = 1; i < sessions.Count; i++)
        {
            var previousOut = sessions[i - 1].CheckOutTime!.Value;
            var nextIn = sessions[i].CheckInTime;
            if (nextIn > previousOut)
                total += (int)(nextIn - previousOut).TotalMinutes;
        }
        return total;
    }

    static AttendanceInsightsPageDto<T> Page<T>(IReadOnlyList<T> rows, int page, int pageSize)
    {
        var total = rows.Count;
        var items = rows.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return new AttendanceInsightsPageDto<T>(items, total, page, pageSize);
    }

    static string? Clock(DateTime? value) =>
        value is null ? null : value.Value.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);

    static int WorkMinutes(AttSnap? row)
    {
        if (row is null) return 0;
        if (row.WorkHours is decimal hours) return (int)Math.Round(hours * 60m);
        if (row.FirstCheckIn is DateTime inn && row.LastCheckOut is DateTime outt && outt > inn)
            return (int)(outt - inn).TotalMinutes;
        return 0;
    }

    static int AverageWorkMinutes(IReadOnlyList<AttSnap> rows)
    {
        var values = rows.Select(WorkMinutes).Where(value => value > 0).ToList();
        return values.Count == 0 ? 0 : (int)Math.Round(values.Average());
    }

    static string FormatDuration(int minutes)
    {
        if (minutes <= 0) return "0h 0m";
        var hours = minutes / 60;
        var mins = minutes % 60;
        return $"{hours}h {mins}m";
    }

    static string NormalizeStatus(string status) => status switch
    {
        "OnLeave" => "Leave",
        "WorkFromHome" => "WFH",
        "Unmarked" => "Absent",
        _ => status,
    };

    sealed record Scope(long? CompanyId, long? DepartmentId, long? BranchId);
    sealed record EmpSnap(long Id, Guid PublicId, string Name, string Code, string Department, string Location);
    sealed record AttSnap(
        long Id,
        long EmployeeId,
        DateOnly Date,
        DateTime? FirstCheckIn,
        DateTime? LastCheckOut,
        string Status,
        decimal? WorkHours,
        long? ShiftId,
        string? Remarks)
    {
        public bool LateMinutesImplied() => string.Equals(Status, "Late", StringComparison.OrdinalIgnoreCase);
    }
    sealed record LeaveSnap(long EmployeeId, DateOnly Date, decimal Unit, string Status, string LeaveType);
    sealed record RequestSnap(
        Guid PublicId,
        long EmployeeId,
        DateOnly Date,
        DateOnly? EndDate,
        string Type,
        string Status,
        DateTime? ExpectedCheckIn,
        DateTime? ExpectedCheckOut,
        string? ReviewRemarks,
        long? ReviewedByUserId);
    sealed record RequestDay(long EmployeeId, DateOnly Date, string Type, string Status);
    sealed record LogSnap(long AttendanceId, DateTime CheckInTime, DateTime? CheckOutTime, string? CheckOutNote);
    sealed record BreakAgg(int MaxBreak, int Excess, int Occurrences, DateOnly? LastDate, int Allowed);
}
