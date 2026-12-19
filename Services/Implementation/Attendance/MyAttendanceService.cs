using System.Globalization;
using Hrms.Access;
using Hrms.Constant;
using Hrms.DBContext;
using Hrms.Entities;
using AttRow = Hrms.Entities.Attendance;
using Hrms.Models.Attendance;
using Hrms.Models.Time;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Attendance;

public sealed partial class MyAttendanceService(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    CurrentEmployeeResolver employees,
    IAttendanceRequestPolicyService attendanceRequestPolicies) : IMyAttendanceService
{
    public async Task<DailyBoardDto> GetBoardAsync(DateOnly anchor, CancellationToken cancellationToken)
    {
        var employee = await RequireEmployeeAsync(cancellationToken);
        var shift = employee.ShiftId is long shiftId
            ? await db.Shifts.AsNoTracking().FirstOrDefaultAsync(row => row.Id == shiftId, cancellationToken)
            : await db.Shifts.AsNoTracking().FirstOrDefaultAsync(row => row.CompanyId == employee.CompanyId && row.Code == "GEN", cancellationToken);
        var shiftName = shift?.Name ?? "General";
        var shiftStart = (shift?.StartTime ?? new TimeOnly(9, 15)).ToString("HH:mm", CultureInfo.InvariantCulture);
        var shiftEnd = (shift?.EndTime ?? new TimeOnly(18, 15)).ToString("HH:mm", CultureInfo.InvariantCulture);
        var breakTaken = TimeSpan.FromMinutes(shift?.BreakMinutes ?? 45).ToString(@"hh\:mm", CultureInfo.InvariantCulture);
        var expected = (shift?.EndTime ?? new TimeOnly(18, 15)).ToString("hh:mm tt", CultureInfo.InvariantCulture).ToUpperInvariant();

        var timeZoneId = await CompanyTimeZoneAsync(employee.CompanyId, cancellationToken);
        var today = AttendanceLocalCalendar.TodayForCompany(timeZoneId);
        var start = new DateOnly(anchor.Year, anchor.Month, 1).AddDays(-7);
        var end = new DateOnly(anchor.Year, anchor.Month, DateTime.DaysInMonth(anchor.Year, anchor.Month)).AddDays(7);
        await AttendancePunchApplicator.ApplyPendingAsync(db, employee, start, end, timeZoneId, cancellationToken);
        var rows = await db.Attendances.AsNoTracking()
            .Where(row => row.EmployeeId == employee.Id && row.AttendanceDate >= start && row.AttendanceDate <= end)
            .ToListAsync(cancellationToken);
        var attendanceIds = rows.Select(item => item.Id).ToList();
        var logs = attendanceIds.Count == 0
            ? []
            : await db.AttendanceLogs.AsNoTracking()
                .Where(row => attendanceIds.Contains(row.AttendanceId))
                .ToListAsync(cancellationToken);
        var holidays = await db.Holidays.AsNoTracking()
            .Where(row => row.CompanyId == employee.CompanyId && row.HolidayDate >= start && row.HolidayDate <= end)
            .ToListAsync(cancellationToken);
        var leaves = await db.LeaveRequests.AsNoTracking()
            .Where(row => row.EmployeeId == employee.Id && row.Status != "Cancelled" && row.StartDate <= end && row.EndDate >= start)
            .Select(row => new { row.StartDate, row.EndDate, row.LeaveTypeId })
            .ToListAsync(cancellationToken);
        var typeIds = leaves.Select(row => row.LeaveTypeId).Distinct().ToList();
        var typeNames = typeIds.Count == 0
            ? new Dictionary<long, string>()
            : await db.LeaveTypes.AsNoTracking()
                .Where(row => typeIds.Contains(row.Id))
                .ToDictionaryAsync(row => row.Id, row => row.Name, cancellationToken);
        var permissions = await db.AttendanceRegularizations.AsNoTracking()
            .Where(row => row.EmployeeId == employee.Id && row.RegularizationType == "HourlyPermission" && row.Status == "Approved"
                && row.AttendanceDate >= start && row.AttendanceDate <= end)
            .ToListAsync(cancellationToken);
        var wfhWebDates = await LoadWfhWebPunchDatesAsync(employee.Id, employee.CompanyId, start, end, cancellationToken);
        var rawPunches = await db.AttendanceRawPunches.AsNoTracking()
            .Where(row => row.EmployeeId == employee.Id
                && row.CompanyId == employee.CompanyId
                && row.AttendanceDate >= start
                && row.AttendanceDate <= end
                && !row.IsDeleted)
            .OrderBy(row => row.PunchTime)
            .ToListAsync(cancellationToken);

        var days = new List<DailyDayDto>();
        for (var date = start; date <= end; date = date.AddDays(1))
        {
            var row = rows.FirstOrDefault(item => item.AttendanceDate == date);
            var holiday = holidays.FirstOrDefault(item => item.HolidayDate == date && !item.IsOptional);
            var leave = leaves.FirstOrDefault(item => date >= item.StartDate && date <= item.EndDate);
            var permission = permissions.FirstOrDefault(item => item.AttendanceDate == date);
            var dayRaw = rawPunches.Where(item => item.AttendanceDate == date).ToList();
            var isWfhWebDay = wfhWebDates.Contains(date);
            days.Add(Describe(date, today, row, logs.Where(item => row is not null && item.AttendanceId == row.Id).ToList(), holiday, leave is null ? null : typeNames.GetValueOrDefault(leave.LeaveTypeId), permission, shiftName, shiftStart, shiftEnd, expected, shift?.BreakMinutes ?? 45, dayRaw, isWfhWebDay, timeZoneId));
        }

        var punch = await ResolveWebPunchStateAsync(employee, shift, today, cancellationToken);
        var timer = FormatTimer(punch.ClosedMinutes, punch.ActiveCheckInUtc, punch.ServerTimeUtc);
        var webPunchMessage = await ResolveWebPunchMessageAsync(employee.Id, employee.CompanyId, today, punch.CanWebPunch, cancellationToken);
        return new DailyBoardDto(
            shiftName,
            shiftStart,
            shiftEnd,
            timer,
            breakTaken,
            expected,
            true,
            days,
            punch.CanWebPunch,
            punch.CanCheckIn,
            punch.CanCheckOut,
            punch.IsCheckedIn,
            AsUtcIso(punch.ServerTimeUtc),
            AsUtcIso(punch.ActiveCheckInUtc),
            punch.ClosedMinutes,
            webPunchMessage,
            today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
    }

    async Task<DateOnly> ResolveCompanyTodayAsync(long companyId, CancellationToken cancellationToken)
    {
        var timeZoneId = await db.Companies.AsNoTracking()
            .Where(company => company.Id == companyId)
            .Select(company => company.TimeZoneId)
            .FirstOrDefaultAsync(cancellationToken);
        return AttendanceLocalCalendar.TodayForCompany(timeZoneId);
    }

    public async Task<TeamAttendanceDto> GetTeamAsync(DateOnly date, CancellationToken cancellationToken)
    {
        var manager = await employees.TryAsync(cancellationToken);
        var canViewCompany = currentUser.IsSystemAdmin
            || currentUser.Roles.Any(role => AccessRules.PeopleSettingsNavRoles.Contains(role, StringComparer.OrdinalIgnoreCase))
            || currentUser.Permissions.Contains(Permissions.Attendance.Edit)
            || currentUser.Permissions.Contains(Permissions.Attendance.Approve);

        // System admin without an employee link sees the whole org (matches dashboard "All organisations").
        long? scopeCompanyId;
        if (manager is not null)
            scopeCompanyId = manager.CompanyId;
        else if (currentUser.IsSystemAdmin)
            scopeCompanyId = null;
        else if (canViewCompany && currentUser.CompanyId is long adminCompanyId)
            scopeCompanyId = adminCompanyId;
        else
            throw new KeyNotFoundException("No employee profile is linked to your user account.");

        var companyToday = scopeCompanyId is long scopedCompany
            ? await ResolveCompanyTodayAsync(scopedCompany, cancellationToken)
            : DateOnly.FromDateTime(DateTime.Today);

        var teamQuery = db.Employees.IgnoreQueryFilters().AsNoTracking()
            .Where(row => !row.IsDeleted && row.IsActive
                && (scopeCompanyId == null || row.CompanyId == scopeCompanyId)
                && row.EmploymentStatus != "Terminated" && row.EmploymentStatus != "Inactive" && row.EmploymentStatus != "Resigned");
        if (!canViewCompany)
        {
            // Direct-report scope requires a linked manager employee.
            if (manager is null)
                throw new KeyNotFoundException("No employee profile is linked to your user account.");
            teamQuery = teamQuery.Where(row =>
                row.ReportingManagerId == manager.Id || row.SecondaryManagerId == manager.Id);
        }
        else if (!currentUser.IsSystemAdmin && scopeCompanyId is long leCompanyId)
        {
            teamQuery = SessionEmployeeQuery.ForSession(teamQuery, db, currentUser, leCompanyId);
        }

        var team = await teamQuery
            .OrderBy(row => row.FirstName)
            .ThenBy(row => row.LastName)
            .Select(row => new { row.Id, row.FirstName, row.LastName, row.EmployeeCode, row.DesignationId })
            .ToListAsync(cancellationToken);
        var designationIds = team.Select(row => row.DesignationId).Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
        var titles = designationIds.Count == 0
            ? new Dictionary<long, string>()
            : await db.Designations.AsNoTracking()
                .Where(row => designationIds.Contains(row.Id))
                .ToDictionaryAsync(row => row.Id, row => row.Name, cancellationToken);
        var memberIds = team.Select(item => item.Id).ToList();
        var attendance = memberIds.Count == 0
            ? []
            : await db.Attendances.AsNoTracking()
                .Where(row => memberIds.Contains(row.EmployeeId) && row.AttendanceDate == date)
                .ToListAsync(cancellationToken);
        var onLeave = memberIds.Count == 0
            ? new HashSet<long>()
            : (await db.LeaveRequests.AsNoTracking()
                .Where(row => memberIds.Contains(row.EmployeeId) && row.Status == "Approved" && row.StartDate <= date && row.EndDate >= date)
                .Select(row => row.EmployeeId)
                .ToListAsync(cancellationToken)).ToHashSet();
        var weekend = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
        var future = date > companyToday;
        var rows = team.Select(member =>
        {
            var title = member.DesignationId is long id && titles.TryGetValue(id, out var name) ? name : "";
            var fullName = $"{member.FirstName} {member.LastName}".Trim();
            if (weekend || future)
                return new TeamAttendanceRowDto(fullName, member.EmployeeCode, title, weekend ? "Weekend" : "Not Marked", null, null, "--", "--");
            if (onLeave.Contains(member.Id))
                return new TeamAttendanceRowDto(fullName, member.EmployeeCode, title, "OnLeave", null, null, "--", "--");
            var row = attendance.FirstOrDefault(item => item.EmployeeId == member.Id);
            if (row is null)
                return new TeamAttendanceRowDto(fullName, member.EmployeeCode, title, "Not Marked", null, null, "--", "--");
            // Incomplete days (punch in, no complete absent mark) must not appear as Absent.
            var status = row.Status;
            if (string.Equals(status, "Absent", StringComparison.OrdinalIgnoreCase) && row.FirstCheckIn is not null)
                status = row.LastCheckOut is null ? "MissingCheckout" : "Present";
            return new TeamAttendanceRowDto(
                fullName,
                member.EmployeeCode,
                title,
                status,
                Clock(row.FirstCheckIn),
                Clock(row.LastCheckOut),
                HoursLabel(row.WorkHours),
                HoursLabel(row.OvertimeHours, "00:00"));
        }).ToList();
        var clocked = rows.Count(row => row.ClockIn is not null && row.Status is "Present" or "Late");
        return new TeamAttendanceDto(date, clocked, rows.Count, rows);
    }

    public async Task<IReadOnlyList<AttendanceRequestDto>> GetRequestsAsync(CancellationToken cancellationToken)
    {
        var employee = await RequireEmployeeAsync(cancellationToken);
        var rows = await db.AttendanceRegularizations.AsNoTracking()
            .Where(row => row.EmployeeId == employee.Id)
            .OrderByDescending(row => row.AttendanceDate)
            .ToListAsync(cancellationToken);
        return rows.Select(ToDto).ToList();
    }

    public async Task<IReadOnlyList<AttendanceRequestRuleDto>> GetRequestRulesAsync(CancellationToken cancellationToken)
    {
        var employee = await RequireEmployeeAsync(cancellationToken);
        var today = await ResolveCompanyTodayAsync(employee.CompanyId, cancellationToken);
        return await AttendanceSubmissionRules.LoadAsync(db, employee.CompanyId, today, cancellationToken);
    }

    public async Task<EffectiveAttendanceRequestPolicyDto?> GetEffectivePolicyAsync(string requestType, DateOnly asOf, CancellationToken cancellationToken)
    {
        var employee = await RequireEmployeeAsync(cancellationToken);
        var date = asOf == default ? await ResolveCompanyTodayAsync(employee.CompanyId, cancellationToken) : asOf;
        return await attendanceRequestPolicies.ResolveEffectiveAsync(employee.CompanyId, employee.Id, requestType, date, cancellationToken);
    }

    public async Task<IReadOnlyList<AttendanceReasonOptionDto>> GetReasonsAsync(CancellationToken cancellationToken)
    {
        var employee = await RequireEmployeeAsync(cancellationToken);
        return await db.AttendanceReasons.AsNoTracking()
            .Where(row => row.CompanyId == employee.CompanyId && row.IsActive)
            .OrderBy(row => row.DisplayOrder)
            .ThenBy(row => row.Name)
            .Select(row => new AttendanceReasonOptionDto(row.PublicId, row.Name))
            .ToListAsync(cancellationToken);
    }

    public async Task<AttendanceRequestDto> SubmitAsync(SubmitAttendanceRequestDto dto, CancellationToken cancellationToken)
    {
        if (dto.AttendanceDate == default) throw new ProfileRuleException("Attendance Date is required.");
        var type = string.IsNullOrWhiteSpace(dto.RegularizationType) ? "" : dto.RegularizationType.Trim();
        if (type.Length == 0) throw new ProfileRuleException("Request Type is required.");

        var employee = await RequireEmployeeAsync(cancellationToken);
        string reason;
        long? attendanceReasonId = null;
        if (dto.AttendanceReasonId is Guid reasonPublicId && reasonPublicId != Guid.Empty)
        {
            var master = await db.AttendanceReasons.AsNoTracking()
                .FirstOrDefaultAsync(row => row.PublicId == reasonPublicId && row.CompanyId == employee.CompanyId && row.IsActive, cancellationToken)
                ?? throw new ProfileRuleException("Select a valid reason.");
            reason = master.Name;
            attendanceReasonId = master.Id;
        }
        else
        {
            reason = (dto.Reason ?? "").Trim();
            if (reason.Length == 0) throw new ProfileRuleException("Reason is required.");
            if (reason.Length < 5) throw new ProfileRuleException("Reason must be at least 5 characters.");
            if (reason.Length > 100) throw new ProfileRuleException("Reason cannot exceed 100 characters.");
            if (reason.All(char.IsDigit)) throw new ProfileRuleException("Reason cannot be numbers only.");
            if (reason.Count(char.IsLetter) < 2) throw new ProfileRuleException("Reason must contain meaningful text.");
        }

        var dayBased = type is "WorkFromHome" or "WFH";
        var end = dto.EndDate ?? dto.AttendanceDate;
        if (dayBased && end < dto.AttendanceDate)
            throw new ProfileRuleException("End Date cannot be earlier than Attendance Date.");

        var windows = new List<AttendanceWindowDto>();
        var windowMinutes = 0;
        if (!dayBased)
        {
            foreach (var window in dto.Windows ?? [])
            {
                if (!TimeOnly.TryParse(window.CheckIn, out var checkIn) || !TimeOnly.TryParse(window.CheckOut, out var checkOut) || checkOut <= checkIn)
                    throw new ProfileRuleException("Check-out time must be later than check-in time.");
                var minutes = (int)(checkOut - checkIn).TotalMinutes;
                windowMinutes += minutes;
                windows.Add(new AttendanceWindowDto(checkIn.ToString("HH:mm", CultureInfo.InvariantCulture), checkOut.ToString("HH:mm", CultureInfo.InvariantCulture)));
            }
            if (windows.Count == 0)
                throw new ProfileRuleException("Add at least one check-in / check-out window.");
        }

        await attendanceRequestPolicies.ValidateSubmissionAsync(
            employee.CompanyId,
            employee.Id,
            type,
            dto.AttendanceDate,
            dayBased ? end : null,
            reason,
            windowMinutes,
            cancellationToken);

        var first = windows.FirstOrDefault();
        TimeOnly? from = first is null ? null : TimeOnly.Parse(first.CheckIn, CultureInfo.InvariantCulture);
        TimeOnly? to = first is null ? null : TimeOnly.Parse(first.CheckOut, CultureInfo.InvariantCulture);
        var row = new AttendanceRegularization
        {
            PublicId = Guid.NewGuid(),
            CompanyId = employee.CompanyId,
            EmployeeId = employee.Id,
            AttendanceDate = dto.AttendanceDate,
            EndDate = dayBased ? end : null,
            RegularizationType = type,
            Unit = type == "HourlyPermission" ? "Hour" : "Day",
            ExpectedCheckIn = from is null ? null : dto.AttendanceDate.ToDateTime(from.Value),
            ExpectedCheckOut = to is null ? null : dto.AttendanceDate.ToDateTime(to.Value),
            Reason = reason,
            AttendanceReasonId = attendanceReasonId,
            Status = "Pending",
            CreatedDate = DateTime.UtcNow
        };
        db.AttendanceRegularizations.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(row);
    }

    Task<Employee> RequireEmployeeAsync(CancellationToken cancellationToken) =>
        employees.RequireAsync(cancellationToken);

    static DailyDayDto Describe(
        DateOnly date,
        DateOnly today,
        AttRow? row,
        List<AttendanceLog> logs,
        Holiday? holiday,
        string? leaveName,
        AttendanceRegularization? permission,
        string shiftName,
        string shiftStart,
        string shiftEnd,
        string expected,
        int breakMinutes,
        List<AttendanceRawPunch> dayRaw,
        bool isWfhWebDay,
        string? timeZoneId)
    {
        var dayName = date.ToString("ddd", CultureInfo.InvariantCulture);
        var dateLabel = date.ToString("dd MMM", CultureInfo.InvariantCulture);
        var tableDate = date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        var isToday = date == today;
        var punches = BuildDayPunches(row, logs, dayRaw, isWfhWebDay, timeZoneId);
        var hasPunch = punches.Count > 0;
        if (!hasPunch && date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            return Empty(date, dayName, dateLabel, tableDate, isToday, "Weekend", shiftName, shiftStart, shiftEnd, isWfhWebDay);
        if (date > today && !hasPunch)
            return Empty(date, dayName, dateLabel, tableDate, false, "Not Marked", shiftName, shiftStart, shiftEnd, isWfhWebDay);
        if (!hasPunch && holiday is not null)
            return new DailyDayDto(date, dayName, dateLabel, tableDate, isToday, "Holiday", null, holiday.Name, null, null, 0, 0, 0, 0, 0, 0, 0, shiftName, shiftStart, shiftEnd, "--", [], isWfhWebDay);
        if (!hasPunch && leaveName is not null)
            return new DailyDayDto(date, dayName, dateLabel, tableDate, isToday, "OnLeave", leaveName, null, null, null, 0, breakMinutes, 0, 0, 0, 0, 0, shiftName, shiftStart, shiftEnd, "--", [], isWfhWebDay);
        if (!hasPunch && row is null)
            return Empty(date, dayName, dateLabel, tableDate, isToday, "Not Marked", shiftName, shiftStart, shiftEnd, isWfhWebDay);

        var checkIn = punches.FirstOrDefault()?.CheckIn ?? AttendanceLocalCalendar.Clock24(row?.FirstCheckIn, timeZoneId);
        var lastPunch = punches.Count > 0 ? punches[^1] : null;
        var checkOut = lastPunch is not null && string.IsNullOrWhiteSpace(lastPunch.CheckOut)
            ? null
            : lastPunch?.CheckOut ?? AttendanceLocalCalendar.Clock24(row?.LastCheckOut, timeZoneId);
        var minutes = SessionMinutes(punches, isToday, timeZoneId);
        if (minutes == 0 && row?.WorkHours is decimal hours)
            minutes = (int)Math.Round(hours * 60m);
        var permissionMinutes = permission is { ExpectedCheckIn: DateTime from, ExpectedCheckOut: DateTime to }
            ? (int)(to - from).TotalMinutes
            : 0;
        var late = row?.LateMinutes ?? 0;
        if (late == 0)
            late = LateMinutesFromClock(checkIn, shiftStart);
        var early = EarlyMinutesFromClock(checkOut, shiftEnd, punches.Any(item => string.IsNullOrWhiteSpace(item.CheckOut) && isToday));
        var status = row?.Status ?? (hasPunch ? "Present" : "Not Marked");
        if (hasPunch && status is "Unmarked" or "Not Marked" or "Absent")
            status = late > 0 ? "Late" : "Present";
        return new DailyDayDto(
            date, dayName, dateLabel, tableDate, isToday, status, leaveName, holiday?.Name, checkIn, checkOut, minutes,
            status is "Present" or "Late" or "WorkFromHome" ? breakMinutes : 0,
            status is "Present" or "Late" or "WorkFromHome" ? breakMinutes : 0,
            0, permissionMinutes, late, early, shiftName, shiftStart, shiftEnd,
            status is "Present" or "Late" or "WorkFromHome" ? expected : "--", punches, isWfhWebDay);
    }

    static List<DailyPunchDto> BuildDayPunches(AttRow? row, List<AttendanceLog> logs, List<AttendanceRawPunch> dayRaw, bool isWfhWebDay, string? timeZoneId)
    {
        var realLogs = logs
            .Where(item => item.WorkedMinutes is null or > 0 || item.CheckOutTime is null || item.CheckOutTime > item.CheckInTime)
            .Where(item => item.CheckOutNote != "Superseded by a later check-in")
            .OrderBy(item => item.CheckInTime)
            .ToList();
        if (realLogs.Count > 0)
            return CloseEarlierOpenSessions(realLogs.Select(item => ToPunchDto(row, item, dayRaw, timeZoneId)).ToList());

        var paired = PairRawPunches(dayRaw, timeZoneId);
        if (paired.Count > 0)
            return paired;

        var checkIn = AttendanceLocalCalendar.Clock24(row?.FirstCheckIn, timeZoneId);
        if (checkIn is null)
            return [];
        return [new DailyPunchDto(checkIn, AttendanceLocalCalendar.Clock24(row?.LastCheckOut, timeZoneId), PunchSourceLabel(row, null))];
    }

    static List<DailyPunchDto> PairRawPunches(List<AttendanceRawPunch> dayRaw, string? timeZoneId)
    {
        var sessions = new List<DailyPunchDto>();
        DailyPunchDto? open = null;
        foreach (var punch in dayRaw.OrderBy(item => item.PunchTime).ThenBy(item => item.Id))
        {
            var clock = AttendanceLocalCalendar.Clock24(punch.PunchTime, timeZoneId);
            if (string.IsNullOrWhiteSpace(clock))
                continue;
            var isOut = punch.PunchType.Equals("OUT", StringComparison.OrdinalIgnoreCase);
            if (isOut)
            {
                if (open is null)
                    continue;
                sessions[^1] = open with { CheckOut = clock };
                open = null;
                continue;
            }

            if (open is not null)
                sessions[^1] = open with { CheckOut = clock };
            open = new DailyPunchDto(clock, null, string.IsNullOrWhiteSpace(punch.Source) ? "Biometric" : punch.Source);
            sessions.Add(open);
        }

        return CloseEarlierOpenSessions(sessions);
    }

    static List<DailyPunchDto> CloseEarlierOpenSessions(List<DailyPunchDto> punches)
    {
        for (var index = 0; index < punches.Count - 1; index++)
        {
            if (!string.IsNullOrWhiteSpace(punches[index].CheckOut))
                continue;
            punches[index] = punches[index] with { CheckOut = punches[index + 1].CheckIn };
        }
        return punches;
    }

    static int SessionMinutes(IReadOnlyList<DailyPunchDto> punches, bool isToday, string? timeZoneId)
    {
        var total = 0;
        var now = TimeOnly.FromDateTime(AttendanceLocalCalendar.ToCompanyLocal(DateTime.UtcNow, timeZoneId));
        foreach (var punch in punches)
        {
            if (!TimeOnly.TryParse(punch.CheckIn, CultureInfo.InvariantCulture, out var inn))
                continue;
            TimeOnly? outTime = punch.CheckOut is string text && TimeOnly.TryParse(text, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : isToday ? now : null;
            if (outTime is null)
                continue;
            var minutes = (int)Math.Max(0, (outTime.Value - inn).TotalMinutes);
            total += minutes;
        }
        return total;
    }

    static int LateMinutesFromClock(string? checkIn, string shiftStart)
    {
        if (!TimeOnly.TryParse(checkIn, CultureInfo.InvariantCulture, out var inn))
            return 0;
        if (!TimeOnly.TryParse(shiftStart, CultureInfo.InvariantCulture, out var start))
            return 0;
        return inn <= start ? 0 : (int)(inn - start).TotalMinutes;
    }

    static int EarlyMinutesFromClock(string? checkOut, string shiftEnd, bool stillRunning)
    {
        if (stillRunning || !TimeOnly.TryParse(checkOut, CultureInfo.InvariantCulture, out var outTime))
            return 0;
        if (!TimeOnly.TryParse(shiftEnd, CultureInfo.InvariantCulture, out var end))
            return 0;
        return outTime >= end ? 0 : (int)(end - outTime).TotalMinutes;
    }

    static DailyPunchDto ToPunchDto(AttRow? row, AttendanceLog log, List<AttendanceRawPunch> dayRaw, string? timeZoneId)
    {
        AttendanceRawPunch? inRaw = null;
        AttendanceRawPunch? outRaw = null;
        if (dayRaw.Count > 0)
        {
            inRaw = dayRaw.FirstOrDefault(item => item.AttendanceLogId == log.Id && item.PunchType == "IN");
            outRaw = dayRaw.FirstOrDefault(item => item.AttendanceLogId == log.Id && item.PunchType == "OUT");
        }

        return new DailyPunchDto(
            AttendanceLocalCalendar.Clock24(log.CheckInTime, timeZoneId) ?? "",
            AttendanceLocalCalendar.Clock24(log.CheckOutTime, timeZoneId),
            PunchSourceLabel(row, log),
            inRaw?.LocationLabel,
            outRaw?.LocationLabel,
            inRaw?.Latitude,
            inRaw?.Longitude,
            outRaw?.Latitude,
            outRaw?.Longitude,
            log.PublicId);
    }

    static DailyDayDto Empty(DateOnly date, string dayName, string dateLabel, string tableDate, bool isToday, string status, string shiftName, string shiftStart, string shiftEnd, bool isWfhWebDay) =>
        new(date, dayName, dateLabel, tableDate, isToday, status, null, null, null, null, 0, 0, 0, 0, 0, 0, 0, shiftName, shiftStart, shiftEnd, "--", [], isWfhWebDay);

    static AttendanceRequestDto ToDto(AttendanceRegularization row)
    {
        var windows = new List<AttendanceWindowDto>();
        if (row.ExpectedCheckIn is DateTime from && row.ExpectedCheckOut is DateTime to)
            windows.Add(new AttendanceWindowDto(from.ToString("HH:mm", CultureInfo.InvariantCulture), to.ToString("HH:mm", CultureInfo.InvariantCulture)));
        return new AttendanceRequestDto(row.PublicId, row.AttendanceDate, row.EndDate, row.RegularizationType, row.Status, row.Reason, windows);
    }

    static string HoursLabel(decimal? hours, string empty = "--")
    {
        if (hours is not decimal value || value <= 0) return empty;
        var minutes = (int)Math.Round(value * 60m);
        return $"{minutes / 60:00}:{minutes % 60:00}";
    }

    static string? Clock(DateTime? value) => value is null ? null : DateTime.SpecifyKind(value.Value, DateTimeKind.Unspecified).ToString("hh:mm tt", CultureInfo.InvariantCulture).ToUpperInvariant();

    static string? AsUtcIso(DateTime? value) =>
        value is null ? null : DateTime.SpecifyKind(value.Value, DateTimeKind.Utc).ToString("O", CultureInfo.InvariantCulture);

    /// <summary>Biometric device punches use Source/notes from sync; WFH web punch uses Daily Attendance + GPS.</summary>
    static string PunchSourceLabel(AttRow? row, AttendanceLog? log)
    {
        var note = log?.CheckInNote ?? log?.CheckOutNote;
        if (ContainsDailyWebMarker(note) || ContainsDailyWebMarker(row?.Source) || ContainsDailyWebMarker(row?.Remarks))
            return "Web";
        if (!string.IsNullOrWhiteSpace(row?.Source))
            return row.Source;
        return "Biometric";
    }

    static bool ContainsDailyWebMarker(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && value.Contains("Daily Attendance", StringComparison.OrdinalIgnoreCase);
}
