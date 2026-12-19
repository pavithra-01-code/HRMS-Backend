using AttRow = Hrms.Entities.Attendance;
using Hrms.Entities;
using Hrms.Models.Attendance;
using Hrms.Services.Implementation.Employees;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Attendance;

public sealed partial class MyAttendanceService
{
    const string WebPunchSource = "Daily Attendance";

    public async Task<DailyBoardDto> CheckInAsync(DailyPunchActionDto dto, CancellationToken cancellationToken)
    {
        var employee = await RequireEmployeeAsync(cancellationToken);
        var timeZoneId = await CompanyTimeZoneAsync(employee.CompanyId, cancellationToken);
        var today = AttendanceLocalCalendar.TodayForCompany(timeZoneId);
        await EnsureWebPunchAllowedAsync(employee, today, cancellationToken);

        var now = DateTime.UtcNow;
        var shift = await ResolveShiftAsync(employee, cancellationToken);
        var isWfhDay = await HasWebPunchEligibleWfhAsync(employee.Id, employee.CompanyId, today, cancellationToken);
        var attendance = await EnsureTodayAttendanceAsync(employee, today, shift, isWfhDay, cancellationToken);

        var openLog = await FindOpenLogAsync(attendance.Id, cancellationToken);
        if (openLog is not null)
            throw new ProfileRuleException("You are already checked in.");

        var log = new AttendanceLog
        {
            PublicId = Guid.NewGuid(),
            CompanyId = employee.CompanyId,
            AttendanceId = attendance.Id,
            CheckInTime = now,
            CheckInNote = PunchNote(dto),
            CreatedDate = now,
            CreatedBy = currentUser.UserId
        };
        db.AttendanceLogs.Add(log);
        await db.SaveChangesAsync(cancellationToken);

        var raw = BuildRawPunch(employee, today, now, "IN", dto, log.Id);
        db.AttendanceRawPunches.Add(raw);

        if (attendance.FirstCheckIn is null)
            attendance.FirstCheckIn = now;
        attendance.LateMinutes = ComputeLateMinutes(shift, now, timeZoneId);
        attendance.Status = isWfhDay ? "WorkFromHome" : attendance.LateMinutes > 0 ? "Late" : "Present";
        attendance.Source = WebPunchSource;
        attendance.ModifiedDate = now;
        await db.SaveChangesAsync(cancellationToken);

        return await GetBoardAsync(today, cancellationToken);
    }

    public async Task<DailyBoardDto> CheckOutAsync(DailyPunchActionDto dto, CancellationToken cancellationToken)
    {
        var employee = await RequireEmployeeAsync(cancellationToken);
        var today = await ResolveCompanyTodayAsync(employee.CompanyId, cancellationToken);
        await EnsureWebPunchAllowedAsync(employee, today, cancellationToken);

        var now = DateTime.UtcNow;
        var attendance = await db.Attendances
            .FirstOrDefaultAsync(row => row.EmployeeId == employee.Id && row.AttendanceDate == today, cancellationToken)
            ?? throw new ProfileRuleException("No check-in found for today.");

        var openLog = await FindOpenLogAsync(attendance.Id, cancellationToken)
            ?? throw new ProfileRuleException("You are not checked in.");

        if (now <= openLog.CheckInTime)
            throw new ProfileRuleException("Check-out time must be later than check-in time.");

        openLog.CheckOutTime = now;
        openLog.CheckOutNote = PunchNote(dto);
        openLog.WorkedMinutes = (int)Math.Max(0, Math.Round((now - openLog.CheckInTime).TotalMinutes));
        openLog.ModifiedDate = now;

        var raw = BuildRawPunch(employee, today, now, "OUT", dto, openLog.Id);
        db.AttendanceRawPunches.Add(raw);

        attendance.LastCheckOut = now;
        attendance.WorkHours = await TotalWorkHoursAsync(attendance.Id, cancellationToken);
        attendance.ModifiedDate = now;
        await db.SaveChangesAsync(cancellationToken);

        return await GetBoardAsync(today, cancellationToken);
    }

    async Task<bool> CanUseWebPunchAsync(Employee employee, DateOnly date, CancellationToken cancellationToken)
    {
        if (employee.IsWebCheckIn)
            return true;
        return await HasWebPunchEligibleWfhAsync(employee.Id, employee.CompanyId, date, cancellationToken);
    }

    async Task<WebPunchState> ResolveWebPunchStateAsync(Employee employee, Shift? shift, DateOnly today, CancellationToken cancellationToken)
    {
        var allowed = await CanUseWebPunchAsync(employee, today, cancellationToken);
        if (!allowed)
            return new WebPunchState(false, false, false, false, 0, null, DateTime.UtcNow);

        var attendance = await db.Attendances.AsNoTracking()
            .FirstOrDefaultAsync(row => row.EmployeeId == employee.Id && row.AttendanceDate == today, cancellationToken);
        AttendanceLog? openLog = null;
        var closedMinutes = 0;
        if (attendance is not null)
        {
            var logs = await db.AttendanceLogs.AsNoTracking()
                .Where(row => row.AttendanceId == attendance.Id
                    && row.CheckOutNote != "Superseded by a later check-in")
                .OrderBy(row => row.CheckInTime)
                .ToListAsync(cancellationToken);
            for (var index = 0; index < logs.Count; index++)
            {
                var log = logs[index];
                if (log.CheckOutTime is DateTime checkOut && checkOut > log.CheckInTime)
                {
                    closedMinutes += log.WorkedMinutes ?? (int)Math.Max(0, (checkOut - log.CheckInTime).TotalMinutes);
                    continue;
                }

                if (index < logs.Count - 1)
                {
                    closedMinutes += (int)Math.Max(0, (logs[index + 1].CheckInTime - log.CheckInTime).TotalMinutes);
                    continue;
                }

                openLog = log;
            }
        }

        var isCheckedIn = openLog is not null;
        return new WebPunchState(
            CanWebPunch: true,
            CanCheckIn: !isCheckedIn,
            CanCheckOut: isCheckedIn,
            IsCheckedIn: isCheckedIn,
            ClosedMinutes: closedMinutes,
            ActiveCheckInUtc: openLog is null ? null : DateTime.SpecifyKind(openLog.CheckInTime, DateTimeKind.Utc),
            ServerTimeUtc: DateTime.UtcNow);
    }

    async Task<bool> HasWebPunchEligibleWfhAsync(long employeeId, long companyId, DateOnly date, CancellationToken cancellationToken)
    {
        var types = await db.AttendanceRegularizations.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.EmployeeId == employeeId
                && row.CompanyId == companyId
                && !row.IsDeleted
                && (row.Status == "Approved" || row.Status == "Verified")
                && row.AllowWebPunch
                && row.AttendanceDate <= date
                && (row.EndDate ?? row.AttendanceDate) >= date)
            .Select(row => row.RegularizationType)
            .ToListAsync(cancellationToken);
        return types.Any(AttendanceRequestValidation.IsWorkFromHome);
    }

    async Task EnsureWebPunchAllowedAsync(Employee employee, DateOnly date, CancellationToken cancellationToken)
    {
        if (await CanUseWebPunchAsync(employee, date, cancellationToken))
            return;

        var covering = await LoadCoveringWfhAsync(employee.Id, employee.CompanyId, date, cancellationToken);

        if (covering.Any(row => row.Status == "Pending"))
            throw new ProfileRuleException("Web check-in is available after your manager approves work from home and enables web check-in.");

        if (covering.Any(row => (row.Status == "Approved" || row.Status == "Verified") && !row.AllowWebPunch))
            throw new ProfileRuleException("Your manager has not enabled web check-in for this work-from-home period.");

        throw new ProfileRuleException("Web check-in is not enabled for your profile. Please use the biometric device or contact HR.");
    }

    internal async Task<string?> ResolveWebPunchMessageAsync(long employeeId, long companyId, DateOnly today, bool canWebPunch, CancellationToken cancellationToken)
    {
        if (canWebPunch)
            return null;

        var covering = await LoadCoveringWfhAsync(employeeId, companyId, today, cancellationToken);

        if (covering.Count == 0)
            return "Web check-in is not enabled for your profile. Use the biometric device or ask HR to enable web check-in.";

        if (covering.Any(row => row.Status == "Pending"))
            return "Work from home is pending manager approval. Web check-in will appear after approval when your manager enables it.";

        if (covering.Any(row => (row.Status == "Approved" || row.Status == "Verified") && row.AllowWebPunch))
            return "Web check-in is enabled for today. Refresh the page if Check in does not appear.";

        if (covering.Any(row => (row.Status == "Approved" || row.Status == "Verified") && !row.AllowWebPunch))
            return "Work from home is approved. Your manager has not enabled web check-in / check-out for these dates.";

        return null;
    }

    async Task<HashSet<DateOnly>> LoadWfhWebPunchDatesAsync(
        long employeeId,
        long companyId,
        DateOnly start,
        DateOnly end,
        CancellationToken cancellationToken)
    {
        var rows = await db.AttendanceRegularizations.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.EmployeeId == employeeId
                && row.CompanyId == companyId
                && !row.IsDeleted
                && (row.Status == "Approved" || row.Status == "Verified")
                && row.AllowWebPunch
                && row.AttendanceDate <= end
                && (row.EndDate ?? row.AttendanceDate) >= start)
            .Select(row => new { row.RegularizationType, row.AttendanceDate, row.EndDate })
            .ToListAsync(cancellationToken);

        var dates = new HashSet<DateOnly>();
        foreach (var row in rows.Where(item => AttendanceRequestValidation.IsWorkFromHome(item.RegularizationType)))
        {
            var from = row.AttendanceDate < start ? start : row.AttendanceDate;
            var to = (row.EndDate ?? row.AttendanceDate) > end ? end : (row.EndDate ?? row.AttendanceDate);
            for (var date = from; date <= to; date = date.AddDays(1))
                dates.Add(date);
        }

        return dates;
    }

    async Task<List<(string Status, bool AllowWebPunch)>> LoadCoveringWfhAsync(
        long employeeId,
        long companyId,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var rows = await db.AttendanceRegularizations.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.EmployeeId == employeeId
                && row.CompanyId == companyId
                && !row.IsDeleted
                && row.AttendanceDate <= date
                && (row.EndDate ?? row.AttendanceDate) >= date)
            .Select(row => new { row.RegularizationType, row.Status, row.AllowWebPunch })
            .ToListAsync(cancellationToken);
        return rows
            .Where(row => AttendanceRequestValidation.IsWorkFromHome(row.RegularizationType))
            .Select(row => (row.Status, row.AllowWebPunch))
            .ToList();
    }

    async Task<Shift?> ResolveShiftAsync(Employee employee, CancellationToken cancellationToken)
    {
        if (employee.ShiftId is long shiftId)
            return await db.Shifts.FirstOrDefaultAsync(row => row.Id == shiftId, cancellationToken);
        return await db.Shifts.FirstOrDefaultAsync(row => row.CompanyId == employee.CompanyId && row.Code == "GEN", cancellationToken);
    }

    async Task<string?> CompanyTimeZoneAsync(long companyId, CancellationToken cancellationToken) =>
        await db.Companies.AsNoTracking()
            .Where(company => company.Id == companyId)
            .Select(company => company.TimeZoneId)
            .FirstOrDefaultAsync(cancellationToken);

    async Task<AttRow> EnsureTodayAttendanceAsync(Employee employee, DateOnly today, Shift? shift, bool isWfhDay, CancellationToken cancellationToken)
    {
        var existing = await db.Attendances
            .FirstOrDefaultAsync(row => row.EmployeeId == employee.Id && row.AttendanceDate == today, cancellationToken);
        if (existing is not null)
            return existing;

        var row = new AttRow
        {
            PublicId = Guid.NewGuid(),
            CompanyId = employee.CompanyId,
            EmployeeId = employee.Id,
            AttendanceDate = today,
            ShiftId = shift?.Id,
            Status = isWfhDay ? "WorkFromHome" : "Present",
            Source = WebPunchSource,
            CreatedDate = DateTime.UtcNow
        };
        db.Attendances.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return row;
    }

    async Task<AttendanceLog?> FindOpenLogAsync(long attendanceId, CancellationToken cancellationToken) =>
        await db.AttendanceLogs
            .Where(row => row.AttendanceId == attendanceId && row.CheckOutTime == null)
            .OrderByDescending(row => row.CheckInTime)
            .FirstOrDefaultAsync(cancellationToken);

    async Task<decimal> TotalWorkHoursAsync(long attendanceId, CancellationToken cancellationToken)
    {
        var minutes = await db.AttendanceLogs.AsNoTracking()
            .Where(row => row.AttendanceId == attendanceId && row.WorkedMinutes != null)
            .SumAsync(row => row.WorkedMinutes!.Value, cancellationToken);
        return Math.Round(minutes / 60m, 2);
    }

    static AttendanceRawPunch BuildRawPunch(Employee employee, DateOnly date, DateTime punchTime, string punchType, DailyPunchActionDto dto, long logId) =>
        new()
        {
            PublicId = Guid.NewGuid(),
            CompanyId = employee.CompanyId,
            EmployeeId = employee.Id,
            AttendanceDate = date,
            PunchTime = punchTime,
            PunchType = punchType,
            Source = WebPunchSource,
            Note = Trim(dto.Note, 500),
            Latitude = dto.Latitude,
            Longitude = dto.Longitude,
            LocationLabel = Trim(dto.LocationLabel, 400),
            ProcessStatus = "Processed",
            AttendanceLogId = logId,
            ProcessedDate = punchTime,
            CreatedDate = punchTime
        };

    static string PunchNote(DailyPunchActionDto dto)
    {
        var label = Trim(dto.LocationLabel, 400);
        return string.IsNullOrWhiteSpace(label) ? WebPunchSource : $"{WebPunchSource} · {label}";
    }

    static int ComputeLateMinutes(Shift? shift, DateTime checkInUtc, string? timeZoneId)
    {
        var start = shift?.StartTime ?? new TimeOnly(9, 15);
        var grace = shift?.GraceMinutes ?? 0;
        var local = AttendanceLocalCalendar.ToCompanyLocal(checkInUtc, timeZoneId);
        var checkInTime = TimeOnly.FromDateTime(local);
        var allowed = start.AddMinutes(grace);
        if (checkInTime <= allowed)
            return 0;
        return (int)(checkInTime - allowed).TotalMinutes;
    }

    internal static string FormatTimer(int closedMinutes, DateTime? openCheckIn, DateTime serverUtc)
    {
        var totalMs = closedMinutes * 60_000L;
        if (openCheckIn is DateTime from)
            totalMs += Math.Max(0, (long)(serverUtc - from).TotalMilliseconds);
        return MsToTimer(totalMs);
    }

    static string MsToTimer(long ms)
    {
        var span = TimeSpan.FromMilliseconds(ms);
        var hours = (int)span.TotalHours;
        return $"{hours:00}:{span.Minutes:00}:{span.Seconds:00}";
    }

    static string? Trim(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var text = value.Trim();
        return text.Length <= max ? text : text[..max];
    }

    sealed record WebPunchState(
        bool CanWebPunch,
        bool CanCheckIn,
        bool CanCheckOut,
        bool IsCheckedIn,
        int ClosedMinutes,
        DateTime? ActiveCheckInUtc,
        DateTime ServerTimeUtc);
}
