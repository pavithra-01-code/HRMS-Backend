namespace Hrms.Services.Implementation.Dashboard;

/// <summary>
/// Historical workforce snapshots from employment dates — never uses today's IsActive.
/// On-roll as of D: JoinDate &lt;= D and (TerminationDate is null or TerminationDate &gt; D).
/// </summary>
public static class WorkforceTrendMath
{
    public readonly record struct EmployeeSnap(DateOnly JoinDate, DateOnly? TerminationDate);

    public readonly record struct MonthBucket(
        string MonthKey,
        string Label,
        DateOnly MonthStart,
        DateOnly MonthEnd,
        int OpeningHeadcount,
        int Joined,
        int Exited,
        int ClosingHeadcount,
        int NetChange,
        decimal PercentageChange);

    public readonly record struct TrendResult(
        DateOnly PeriodStart,
        DateOnly PeriodEnd,
        int StartingHeadcount,
        int TotalJoined,
        int TotalExited,
        int ClosingHeadcount,
        int NetChange,
        decimal PercentageChange,
        IReadOnlyList<MonthBucket> Months,
        string? HighestJoiningMonth,
        int HighestJoiningCount,
        string? HighestExitMonth,
        int HighestExitCount,
        decimal AverageMonthlyGrowth,
        string GrowthSummary);

    /// <summary>
    /// Treat termination dates before join as missing so bad rows do not break reconciliation.
    /// </summary>
    public static DateOnly? EffectiveTermination(DateOnly joinDate, DateOnly? terminationDate) =>
        terminationDate is DateOnly left && left >= joinDate ? left : null;

    public static bool IsOnRoll(DateOnly joinDate, DateOnly? terminationDate, DateOnly asOf)
    {
        var left = EffectiveTermination(joinDate, terminationDate);
        return joinDate <= asOf && (left is null || left > asOf);
    }

    public static int CountOnRoll(IReadOnlyList<EmployeeSnap> employees, DateOnly asOf)
    {
        var count = 0;
        for (var i = 0; i < employees.Count; i++)
        {
            var row = employees[i];
            if (IsOnRoll(row.JoinDate, row.TerminationDate, asOf)) count++;
        }
        return count;
    }

    public static IReadOnlyList<(DateOnly Start, DateOnly End)> BuildMonthRange(DateOnly periodStart, DateOnly periodEnd)
    {
        if (periodEnd < periodStart)
            (periodStart, periodEnd) = (periodEnd, periodStart);

        var start = new DateOnly(periodStart.Year, periodStart.Month, 1);
        var endMonth = new DateOnly(periodEnd.Year, periodEnd.Month, 1);
        var months = new List<(DateOnly Start, DateOnly End)>();
        for (var cursor = start; cursor <= endMonth; cursor = cursor.AddMonths(1))
        {
            var monthEnd = cursor.AddMonths(1).AddDays(-1);
            if (monthEnd > periodEnd) monthEnd = periodEnd;
            var monthStart = cursor < periodStart ? periodStart : cursor;
            months.Add((monthStart, monthEnd));
        }
        return months;
    }

    public static decimal PercentageChange(int opening, int netChange) =>
        opening <= 0 ? 0m : Math.Round(netChange * 100m / opening, 2, MidpointRounding.AwayFromZero);

    public static TrendResult Build(IReadOnlyList<EmployeeSnap> employees, DateOnly periodStart, DateOnly periodEnd)
    {
        var months = BuildMonthRange(periodStart, periodEnd);
        if (months.Count == 0)
        {
            return new TrendResult(
                periodStart,
                periodEnd,
                0,
                0,
                0,
                0,
                0,
                0m,
                Array.Empty<MonthBucket>(),
                null,
                0,
                null,
                0,
                0m,
                "No workforce movement in the selected period.");
        }

        var openingAsOf = periodStart.AddDays(-1);
        var starting = CountOnRoll(employees, openingAsOf);
        var buckets = new List<MonthBucket>(months.Count);
        string? maxJoinMonth = null;
        var maxJoin = -1;
        string? maxExitMonth = null;
        var maxExit = -1;
        var totalJoined = 0;
        var totalExited = 0;

        foreach (var (monthStart, monthEnd) in months)
        {
            var calendarStart = new DateOnly(monthStart.Year, monthStart.Month, 1);
            var opening = CountOnRoll(employees, monthStart.AddDays(-1));
            var joined = 0;
            var exited = 0;
            for (var i = 0; i < employees.Count; i++)
            {
                var row = employees[i];
                if (row.JoinDate >= monthStart && row.JoinDate <= monthEnd) joined++;
                var left = EffectiveTermination(row.JoinDate, row.TerminationDate);
                if (left is DateOnly exitDay && exitDay >= monthStart && exitDay <= monthEnd) exited++;
            }

            var monthClosing = CountOnRoll(employees, monthEnd);
            var net = joined - exited;
            var monthKey = calendarStart.ToString("yyyy-MM");
            var label = calendarStart.ToString("MMM yyyy");
            buckets.Add(new MonthBucket(
                monthKey,
                label,
                monthStart,
                monthEnd,
                opening,
                joined,
                exited,
                monthClosing,
                net,
                PercentageChange(opening, net)));

            totalJoined += joined;
            totalExited += exited;
            if (joined > maxJoin)
            {
                maxJoin = joined;
                maxJoinMonth = label;
            }
            if (exited > maxExit)
            {
                maxExit = exited;
                maxExitMonth = label;
            }
        }

        var closing = buckets[^1].ClosingHeadcount;
        var netChange = totalJoined - totalExited;
        var pct = PercentageChange(starting, netChange);
        var avg = months.Count == 0
            ? 0m
            : Math.Round((decimal)netChange / months.Count, 1, MidpointRounding.AwayFromZero);

        var growthSummary = netChange >= 0
            ? $"Workforce grew by {netChange} employees from {starting} to {closing} ({FormatSignedPercent(pct)})."
            : $"Workforce reduced by {Math.Abs(netChange)} employees from {starting} to {closing} ({FormatSignedPercent(pct)}).";

        return new TrendResult(
            periodStart,
            periodEnd,
            starting,
            totalJoined,
            totalExited,
            closing,
            netChange,
            pct,
            buckets,
            maxJoinMonth,
            Math.Max(maxJoin, 0),
            maxExitMonth,
            Math.Max(maxExit, 0),
            avg,
            growthSummary);
    }

    static string FormatSignedPercent(decimal value) =>
        value >= 0 ? $"+{value:0.##}%" : $"{value:0.##}%";
}
