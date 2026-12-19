using Hrms.Services.Implementation.Employees;

namespace Hrms.Services.Implementation.Offboarding;

/// <summary>
/// Pure helpers for F&amp;F eligible salary period (Phase 6C). Unit-testable; no payroll formulas.
/// </summary>
public static class FinalSettlementPeriodRules
{
    public const string PendingSalaryLineKey = "pending_salary";

    public sealed record EligiblePeriod(
        DateOnly PeriodStart,
        DateOnly PeriodEnd,
        DateOnly ConfirmedLwd,
        DateOnly MonthStart,
        DateOnly? PaidThroughDate,
        DateOnly JoinDate,
        string BasisNote);

    /// <summary>
    /// PeriodEnd = confirmed LWD.
    /// PeriodStart = later of payroll month first day, join date, and day after paid-through (when known).
    /// Does not invent a paid-through date when none is supplied.
    /// </summary>
    public static EligiblePeriod Resolve(
        DateOnly confirmedLwd,
        DateOnly joinDate,
        DateOnly? paidThroughDate)
    {
        if (confirmedLwd < joinDate)
            throw new ProfileRuleException("Confirmed last working date cannot be before the employee join date.");

        var monthStart = new DateOnly(confirmedLwd.Year, confirmedLwd.Month, 1);
        var start = monthStart > joinDate ? monthStart : joinDate;
        DateOnly? usedPaidThrough = null;
        var note = "Period starts at the later of payroll month start and join date.";

        if (paidThroughDate is DateOnly paid)
        {
            if (paid >= confirmedLwd)
            {
                // Already paid through LWD — empty payable window (caller maps pending_salary = 0).
                return new EligiblePeriod(
                    confirmedLwd.AddDays(1),
                    confirmedLwd,
                    confirmedLwd,
                    monthStart,
                    paid,
                    joinDate,
                    "Employee is already paid through the confirmed last working date.");
            }

            var dayAfter = paid.AddDays(1);
            if (dayAfter > start)
            {
                start = dayAfter;
                usedPaidThrough = paid;
                note = "Period starts the day after the last released payroll period end.";
            }
            else
            {
                usedPaidThrough = paid;
                note = "Released payroll ended before the eligible window; period uses month start / join date.";
            }
        }

        if (start > confirmedLwd)
        {
            return new EligiblePeriod(
                start,
                confirmedLwd,
                confirmedLwd,
                monthStart,
                usedPaidThrough,
                joinDate,
                "No unpaid days remain in the eligible settlement window.");
        }

        return new EligiblePeriod(start, confirmedLwd, confirmedLwd, monthStart, usedPaidThrough, joinDate, note);
    }

    public static bool HasPayableDays(EligiblePeriod period) =>
        period.PeriodStart <= period.PeriodEnd;

    public static void EnsureConfirmedLwd(DateOnly? lastWorkingDate)
    {
        if (lastWorkingDate is null)
            throw new ProfileRuleException(
                "Confirmed last working date is required before calculating settlement from payroll.");
    }

}
