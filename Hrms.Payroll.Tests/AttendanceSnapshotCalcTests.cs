using Hrms.Services.Implementation.Payroll;
using Xunit;

namespace Hrms.Payroll.Tests;

public sealed class AttendanceSnapshotCalcTests
{
    [Fact]
    public void Empty_attendance_period_builds_weekday_lop_fallback_instead_of_throwing()
    {
        var ledger = PayrollAttendanceDayLedger.Build(
            new DateOnly(2026, 11, 1),
            new DateOnly(2026, 11, 30),
            Array.Empty<(DateOnly, string, int, string?)>(),
            Array.Empty<(DateOnly, decimal, bool, bool, string?, bool)>());

        Assert.True(ledger.Days.Count >= 30);
        Assert.True(ledger.Attendance.WorkingDays > 0);
        Assert.Equal(0, ledger.Attendance.DaysWorked);
        Assert.True(ledger.Attendance.ExplicitLopDays > 0 || ledger.Attendance.UnpaidDays > 0);
        Assert.Contains(ledger.Days, day => day.Kind == AttendanceDayKind.WeeklyOff);
        Assert.Contains(ledger.Days, day => day.Kind == AttendanceDayKind.Absent);
    }

    [Fact]
    public void Paid_leave_on_snapshot_keeps_payable_days_higher_than_present_only()
    {
        var presentOnly = SalaryCalculationEngine.Calculate(
            30_000m,
            [
                new("BASIC", "Basic", "Earning", "PercentOf", 100m, "MASTER", null, null, true, true, true, 10),
            ],
            [
                new("PF", "IN", 0.12m, null, null, 15000m, true, 0.12m, null, null, "PF-IN"),
            ],
            new AttendanceInput(30, 20, 10, 0, 0, 0),
            payrollMonth: 11);

        var withPaidLeave = SalaryCalculationEngine.Calculate(
            30_000m,
            [
                new("BASIC", "Basic", "Earning", "PercentOf", 100m, "MASTER", null, null, true, true, true, 10),
            ],
            [
                new("PF", "IN", 0.12m, null, null, 15000m, true, 0.12m, null, null, "PF-IN"),
            ],
            new AttendanceInput(30, 20, 10, 0, 10, 0, ExplicitLopDays: 0),
            payrollMonth: 11);

        Assert.True(withPaidLeave.GrossEarnings > presentOnly.GrossEarnings);
        Assert.Equal(30m, withPaidLeave.Attendance.DaysWorked + withPaidLeave.Attendance.PaidLeaveDays);
    }
}
