#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

/// <summary>
/// Pure, side-effect-free rules for the Global Payroll Run Desk (unit-testable).
/// </summary>
public static class GlobalPayrollRunRules
{
    static readonly HashSet<string> RefreshStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "AttendanceFetched", "AttendanceApproved",
    };

    static readonly HashSet<string> LateStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Processing", "HrVerified", "FinanceApproved",
    };

    /// <summary>
    /// Refresh attendance is allowed from AttendanceFetched / AttendanceApproved.
    /// Processing/HrVerified/FinanceApproved are allowed only with controlled adjustment.
    /// Draft, Locked and Released are never allowed.
    /// </summary>
    public static bool IsRefreshAttendanceAllowed(string? status, bool allowControlledAdjustment)
    {
        if (string.IsNullOrWhiteSpace(status))
            return false;
        var s = status.Trim();
        if (RefreshStatuses.Contains(s))
            return true;
        return allowControlledAdjustment && LateStatuses.Contains(s);
    }

    /// <summary>
    /// Light validation of the pay frequency against the period length.
    /// Throws <see cref="InvalidOperationException"/> on a clear mismatch.
    /// Unknown frequencies (e.g. custom) are not validated.
    /// </summary>
    public static void ValidatePeriodForFrequency(string? frequency, DateOnly periodStart, DateOnly periodEnd)
    {
        var error = GetPeriodFrequencyError(frequency, periodStart, periodEnd);
        if (error is not null)
            throw new InvalidOperationException(error);
    }

    /// <summary>Returns a validation message, or null when the period fits the frequency.</summary>
    public static string? GetPeriodFrequencyError(string? frequency, DateOnly periodStart, DateOnly periodEnd)
    {
        if (periodEnd < periodStart)
            return "Period end must be on or after period start.";

        var freq = NormalizeFrequency(frequency);
        var days = periodEnd.DayNumber - periodStart.DayNumber + 1;
        var sameMonth = periodStart.Year == periodEnd.Year && periodStart.Month == periodEnd.Month;

        switch (freq)
        {
            case "Monthly":
                if (!sameMonth && (days < 27 || days > 31))
                    return $"Monthly frequency requires a period of about one month (27–31 days or within one calendar month); got {days} day(s).";
                // Same-month periods are accepted (partial months, joiner/leaver runs).
                return null;

            case "Weekly":
                if (days < 6 || days > 8)
                    return $"Weekly frequency requires a period of 6–8 days; got {days} day(s).";
                return null;

            case "Biweekly":
                if (days < 13 || days > 16)
                    return $"Biweekly frequency requires a period of 13–16 days; got {days} day(s).";
                return null;

            case "Semimonthly":
                if (!sameMonth)
                    return "Semimonthly frequency requires a period within a single calendar month.";
                var daysInMonth = DateTime.DaysInMonth(periodEnd.Year, periodEnd.Month);
                var endsMidOrEnd = (periodEnd.Day >= 14 && periodEnd.Day <= 16) || periodEnd.Day == daysInMonth;
                if (!endsMidOrEnd)
                    return "Semimonthly period must end around the 15th or on the last day of the month.";
                if (periodStart.Day != 1 && (periodStart.Day < 15 || periodStart.Day > 17))
                    return "Semimonthly period must start on the 1st or around the 16th of the month.";
                if (days > 17)
                    return $"Semimonthly period should be about half a month; got {days} day(s).";
                return null;

            default:
                return null;
        }
    }

    public static string NormalizeFrequency(string? frequency)
    {
        var f = (frequency ?? "Monthly").Trim().Replace("-", "").Replace(" ", "").Replace("_", "");
        if (f.Equals("Monthly", StringComparison.OrdinalIgnoreCase)) return "Monthly";
        if (f.Equals("Weekly", StringComparison.OrdinalIgnoreCase)) return "Weekly";
        if (f.Equals("Biweekly", StringComparison.OrdinalIgnoreCase)
            || f.Equals("Fortnightly", StringComparison.OrdinalIgnoreCase)) return "Biweekly";
        if (f.Equals("Semimonthly", StringComparison.OrdinalIgnoreCase)
            || f.Equals("Bimonthly", StringComparison.OrdinalIgnoreCase)) return "Semimonthly";
        return string.IsNullOrWhiteSpace(frequency) ? "Monthly" : frequency.Trim();
    }
}
