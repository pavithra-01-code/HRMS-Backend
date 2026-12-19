using Hrms.DBContext;
using Hrms.Entities;
using AttRow = Hrms.Entities.Attendance;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Attendance;

/// <summary>
/// Old HRMS: device/web punch → HRMS_AttendanceRawPunch → IN opens / OUT closes
/// HRMS_AttendanceLog, then Daily reads those sessions. New HRMS stored vendor
/// punches as Received and never applied them, so the timeline had no sessions.
/// </summary>
internal static class AttendancePunchApplicator
{
    public static async Task ApplyPendingAsync(
        HrmsDbContext db,
        Employee employee,
        DateOnly start,
        DateOnly end,
        string? timeZoneId,
        CancellationToken cancellationToken)
    {
        var pending = await db.AttendanceRawPunches
            .Where(row => row.EmployeeId == employee.Id
                && row.CompanyId == employee.CompanyId
                && !row.IsDeleted
                && row.AttendanceDate >= start.AddDays(-1)
                && row.AttendanceDate <= end.AddDays(1)
                && (row.ProcessStatus == "Pending" || row.ProcessStatus == "Received"))
            .OrderBy(row => row.PunchTime)
            .ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);
        if (pending.Count == 0)
            return;

        foreach (var punch in pending)
            await ApplyAsync(db, employee, punch, timeZoneId, cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
    }

    public static async Task ApplyAsync(
        HrmsDbContext db,
        Employee employee,
        AttendanceRawPunch punch,
        string? timeZoneId,
        CancellationToken cancellationToken)
    {
        var local = AttendanceLocalCalendar.ToCompanyLocal(punch.PunchTime, timeZoneId);
        var date = DateOnly.FromDateTime(local);
        punch.AttendanceDate = date;

        var attendance = await db.Attendances
            .FirstOrDefaultAsync(row => row.EmployeeId == employee.Id && row.AttendanceDate == date, cancellationToken);
        if (attendance is null)
        {
            attendance = new AttRow
            {
                PublicId = Guid.NewGuid(),
                CompanyId = employee.CompanyId,
                EmployeeId = employee.Id,
                AttendanceDate = date,
                ShiftId = employee.ShiftId,
                Status = "Present",
                Source = punch.Source,
                CreatedDate = DateTime.UtcNow
            };
            db.Attendances.Add(attendance);
            await db.SaveChangesAsync(cancellationToken);
        }

        var isOut = punch.PunchType.Equals("OUT", StringComparison.OrdinalIgnoreCase);
        AttendanceLog log;
        if (isOut)
            log = await ApplyOutAsync(db, attendance, punch, cancellationToken);
        else
            log = await ApplyInAsync(db, attendance, punch, cancellationToken);

        punch.AttendanceLogId = log.Id;
        punch.ProcessStatus = "Processed";
        punch.ProcessedDate = DateTime.UtcNow;
        punch.ProcessMessage = null;

        if (attendance.FirstCheckIn is null || punch.PunchTime < attendance.FirstCheckIn)
            attendance.FirstCheckIn = isOut ? attendance.FirstCheckIn ?? punch.PunchTime : punch.PunchTime;
        if (isOut && (attendance.LastCheckOut is null || punch.PunchTime > attendance.LastCheckOut))
            attendance.LastCheckOut = punch.PunchTime;

        var minutes = await db.AttendanceLogs.AsNoTracking()
            .Where(row => row.AttendanceId == attendance.Id && row.WorkedMinutes != null)
            .SumAsync(row => row.WorkedMinutes!.Value, cancellationToken);
        attendance.WorkHours = Math.Round(minutes / 60m, 2);
        if (attendance.Status is "Unmarked" or "Not Marked" or "Absent")
            attendance.Status = "Present";
        attendance.ModifiedDate = DateTime.UtcNow;
    }

    static async Task<AttendanceLog> ApplyInAsync(
        HrmsDbContext db,
        AttRow attendance,
        AttendanceRawPunch punch,
        CancellationToken cancellationToken)
    {
        var open = await db.AttendanceLogs
            .Where(row => row.AttendanceId == attendance.Id && row.CheckOutTime == null)
            .OrderByDescending(row => row.CheckInTime)
            .FirstOrDefaultAsync(cancellationToken);
        if (open is not null)
        {
            open.CheckOutTime = open.CheckInTime;
            open.WorkedMinutes = 0;
            open.CheckOutNote = "Superseded by a later check-in";
            open.ModifiedDate = DateTime.UtcNow;
        }

        var log = new AttendanceLog
        {
            PublicId = Guid.NewGuid(),
            CompanyId = attendance.CompanyId,
            AttendanceId = attendance.Id,
            CheckInTime = punch.PunchTime,
            CheckInNote = punch.Source,
            CreatedDate = DateTime.UtcNow
        };
        db.AttendanceLogs.Add(log);
        await db.SaveChangesAsync(cancellationToken);
        return log;
    }

    static async Task<AttendanceLog> ApplyOutAsync(
        HrmsDbContext db,
        AttRow attendance,
        AttendanceRawPunch punch,
        CancellationToken cancellationToken)
    {
        var open = await db.AttendanceLogs
            .Where(row => row.AttendanceId == attendance.Id && row.CheckOutTime == null)
            .OrderByDescending(row => row.CheckInTime)
            .FirstOrDefaultAsync(cancellationToken);
        if (open is null)
        {
            open = new AttendanceLog
            {
                PublicId = Guid.NewGuid(),
                CompanyId = attendance.CompanyId,
                AttendanceId = attendance.Id,
                CheckInTime = punch.PunchTime,
                CheckInNote = punch.Source,
                CreatedDate = DateTime.UtcNow
            };
            db.AttendanceLogs.Add(open);
            await db.SaveChangesAsync(cancellationToken);
        }

        if (punch.PunchTime > open.CheckInTime)
        {
            open.CheckOutTime = punch.PunchTime;
            open.CheckOutNote = punch.Source;
            open.WorkedMinutes = MinutesBetween(open.CheckInTime, punch.PunchTime);
            open.ModifiedDate = DateTime.UtcNow;
        }

        return open;
    }

    static int MinutesBetween(DateTime from, DateTime to) =>
        (int)Math.Max(0, Math.Round((to - from).TotalMinutes));
}
