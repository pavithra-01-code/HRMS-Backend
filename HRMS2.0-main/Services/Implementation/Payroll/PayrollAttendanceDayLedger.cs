#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Hrms.Services.Implementation.Payroll;

public enum AttendanceDayKind
{
    WorkingPresent,
    WorkingHalfDay,
    PaidLeave,
    OtherApprovedPaid,
    UnpaidLeave,
    Lop,
    Absent,
    WeeklyOff,
    Holiday
}

public sealed record AttendanceDayEntry(
    DateOnly Date,
    AttendanceDayKind Kind,
    decimal Unit,
    string Source,
    string? Note);

public sealed record AttendanceLedgerResult(
    AttendanceInput Attendance,
    decimal OtherApprovedPaidDays,
    decimal UnpaidDays,
    decimal ExplicitLopDays,
    IReadOnlyList<AttendanceDayEntry> Days);

/// <summary>
/// Date-level merge of attendance rows + approved leave request days.
/// Precedence: WO/Holiday → Present/Half → Approved paid leave → Other approved paid → Unpaid/LOP/Absent.
/// </summary>
public static class PayrollAttendanceDayLedger
{
    public static AttendanceLedgerResult Build(
        DateOnly start,
        DateOnly end,
        IReadOnlyList<(DateOnly Date, string Status, int LateMinutes, string? Remarks)> attendance,
        IReadOnlyList<(DateOnly Date, decimal Unit, bool IsPaid, bool IsHoliday, string? HolidayName, bool IsLopLeave)> leaveDays)
    {
        var byDate = new Dictionary<DateOnly, AttendanceDayEntry>();

        foreach (var row in attendance)
        {
            var status = row.Status ?? "";
            if (IsOff(status))
            {
                byDate[row.Date] = new AttendanceDayEntry(
                    row.Date,
                    status.Contains("Holiday", StringComparison.OrdinalIgnoreCase) ? AttendanceDayKind.Holiday : AttendanceDayKind.WeeklyOff,
                    0,
                    "Attendance",
                    status);
                continue;
            }

            if (IsLeave(status) || IsAbsent(status))
            {
                var isLop = status.Contains("LOP", StringComparison.OrdinalIgnoreCase) || IsAbsent(status);
                byDate[row.Date] = new AttendanceDayEntry(
                    row.Date,
                    isLop ? AttendanceDayKind.Lop : AttendanceDayKind.UnpaidLeave,
                    1,
                    "Attendance",
                    status);
                continue;
            }

            var half = status.Contains("Half", StringComparison.OrdinalIgnoreCase);
            byDate[row.Date] = new AttendanceDayEntry(
                row.Date,
                half ? AttendanceDayKind.WorkingHalfDay : AttendanceDayKind.WorkingPresent,
                half ? 0.5m : 1m,
                "Attendance",
                status);
        }

        foreach (var leaveDay in leaveDays)
        {
            if (leaveDay.IsHoliday)
            {
                byDate[leaveDay.Date] = new AttendanceDayEntry(
                    leaveDay.Date, AttendanceDayKind.Holiday, 0, "LeaveCalendar", leaveDay.HolidayName);
                continue;
            }

            if (byDate.TryGetValue(leaveDay.Date, out var existing)
                && (existing.Kind is AttendanceDayKind.WeeklyOff or AttendanceDayKind.Holiday
                    or AttendanceDayKind.WorkingPresent or AttendanceDayKind.WorkingHalfDay))
                continue;

            AttendanceDayKind kind;
            if (leaveDay.IsLopLeave) kind = AttendanceDayKind.Lop;
            else if (leaveDay.IsPaid) kind = AttendanceDayKind.PaidLeave;
            else kind = AttendanceDayKind.UnpaidLeave;

            byDate[leaveDay.Date] = new AttendanceDayEntry(
                leaveDay.Date, kind, leaveDay.Unit <= 0 ? 1m : leaveDay.Unit, "LeaveRequest", null);
        }

        // No punches/leave for the period: seed Sat/Sun as WO and weekdays as Absent/LOP
        // so payroll review still shows Working / Present / LOP instead of blank rows.
        if (byDate.Count == 0)
        {
            for (var day = start; day <= end; day = day.AddDays(1))
            {
                if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                {
                    byDate[day] = new AttendanceDayEntry(day, AttendanceDayKind.WeeklyOff, 0, "CalendarFallback", "Weekly off");
                    continue;
                }

                byDate[day] = new AttendanceDayEntry(
                    day, AttendanceDayKind.Absent, 1, "CalendarFallback", "No attendance punch for this date");
            }
        }

        decimal worked = 0, leave = 0, paid = 0, otherPaid = 0, unpaid = 0, lop = 0, late = 0, night = 0, off = 0;
        foreach (var day in byDate.Values)
        {
            switch (day.Kind)
            {
                case AttendanceDayKind.WeeklyOff:
                case AttendanceDayKind.Holiday:
                    off++;
                    break;
                case AttendanceDayKind.WorkingPresent:
                case AttendanceDayKind.WorkingHalfDay:
                    worked += day.Unit;
                    break;
                case AttendanceDayKind.PaidLeave:
                    leave += day.Unit;
                    paid += day.Unit;
                    break;
                case AttendanceDayKind.OtherApprovedPaid:
                    leave += day.Unit;
                    otherPaid += day.Unit;
                    break;
                case AttendanceDayKind.UnpaidLeave:
                    leave += day.Unit;
                    unpaid += day.Unit;
                    break;
                case AttendanceDayKind.Lop:
                case AttendanceDayKind.Absent:
                    leave += day.Unit;
                    lop += day.Unit;
                    unpaid += day.Unit;
                    break;
            }
        }

        foreach (var row in attendance)
        {
            if (row.LateMinutes > 0) late++;
            if ((row.Remarks ?? "").Contains("Night", StringComparison.OrdinalIgnoreCase)
                || (row.Status ?? "").Contains("Night", StringComparison.OrdinalIgnoreCase))
                night++;
        }

        var working = byDate.Count - off;
        if (working <= 0) working = Math.Max(1, (end.DayNumber - start.DayNumber + 1) - (int)off);

        // Explicit LOP when leave ledger marks LOP; otherwise unpaid residual after paid days.
        var payableUnits = worked + paid + otherPaid;
        if (lop <= 0 && unpaid > 0)
            lop = Math.Min(unpaid, Math.Max(0, working - payableUnits));

        var attendanceInput = new AttendanceInput(
            working,
            worked,
            leave,
            late,
            paid,
            night,
            otherPaid,
            unpaid,
            lop);

        return new AttendanceLedgerResult(
            attendanceInput,
            otherPaid,
            unpaid,
            lop,
            byDate.Values.OrderBy(d => d.Date).ToList());
    }

    static bool IsOff(string status) =>
        status.Contains("Week", StringComparison.OrdinalIgnoreCase)
        || status.Contains("Holiday", StringComparison.OrdinalIgnoreCase)
        || status.Equals("WO", StringComparison.OrdinalIgnoreCase);

    static bool IsLeave(string status) =>
        status.Contains("Leave", StringComparison.OrdinalIgnoreCase)
        || status.Equals("CL", StringComparison.OrdinalIgnoreCase)
        || status.Equals("SL", StringComparison.OrdinalIgnoreCase)
        || status.Equals("EL", StringComparison.OrdinalIgnoreCase)
        || status.Equals("PL", StringComparison.OrdinalIgnoreCase);

    static bool IsAbsent(string status) =>
        status.Contains("Absent", StringComparison.OrdinalIgnoreCase)
        || status.Equals("A", StringComparison.OrdinalIgnoreCase)
        || status.Contains("LOP", StringComparison.OrdinalIgnoreCase);
}
