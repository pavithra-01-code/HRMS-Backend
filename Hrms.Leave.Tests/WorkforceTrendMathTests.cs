using Hrms.Services.Implementation.Dashboard;
using Xunit;

namespace Hrms.Leave.Tests;

public class WorkforceTrendMathTests
{
    [Fact]
    public void Historical_snapshot_includes_later_exits_without_using_IsActive()
    {
        var people = new List<WorkforceTrendMath.EmployeeSnap>
        {
            new(new DateOnly(2025, 1, 1), null),
            new(new DateOnly(2025, 1, 1), new DateOnly(2026, 8, 15)),
            new(new DateOnly(2026, 7, 10), null),
        };

        Assert.Equal(2, WorkforceTrendMath.CountOnRoll(people, new DateOnly(2026, 6, 30)));
        Assert.Equal(3, WorkforceTrendMath.CountOnRoll(people, new DateOnly(2026, 7, 31)));
        Assert.Equal(2, WorkforceTrendMath.CountOnRoll(people, new DateOnly(2026, 8, 31)));
    }

    [Fact]
    public void Monthly_rows_reconcile_opening_joined_exited_to_closing()
    {
        var people = new List<WorkforceTrendMath.EmployeeSnap>
        {
            new(new DateOnly(2025, 1, 1), null),
            new(new DateOnly(2025, 1, 1), null),
            new(new DateOnly(2025, 1, 1), new DateOnly(2026, 6, 20)),
            new(new DateOnly(2026, 6, 5), null),
            new(new DateOnly(2026, 6, 12), null),
        };

        var trend = WorkforceTrendMath.Build(people, new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30));
        Assert.Single(trend.Months);
        var june = trend.Months[0];
        Assert.Equal(june.OpeningHeadcount + june.Joined - june.Exited, june.ClosingHeadcount);
        Assert.Equal(trend.StartingHeadcount + trend.TotalJoined - trend.TotalExited, trend.ClosingHeadcount);
    }

    [Fact]
    public void Zero_starting_headcount_does_not_divide_by_zero()
    {
        var people = new List<WorkforceTrendMath.EmployeeSnap>
        {
            new(new DateOnly(2026, 6, 10), null),
        };
        var trend = WorkforceTrendMath.Build(people, new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30));
        Assert.Equal(0, trend.StartingHeadcount);
        Assert.Equal(0m, trend.PercentageChange);
        Assert.Equal(1, trend.ClosingHeadcount);
    }

    [Fact]
    public void Invalid_termination_before_join_is_ignored()
    {
        var people = new List<WorkforceTrendMath.EmployeeSnap>
        {
            new(new DateOnly(2026, 6, 10), new DateOnly(2026, 5, 1)),
        };
        var trend = WorkforceTrendMath.Build(people, new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30));
        Assert.Equal(0, trend.TotalExited);
        Assert.Equal(1, trend.ClosingHeadcount);
        Assert.Equal(trend.StartingHeadcount + trend.TotalJoined - trend.TotalExited, trend.ClosingHeadcount);
    }

    [Fact]
    public void Multi_month_opening_matches_prior_closing()
    {
        var people = new List<WorkforceTrendMath.EmployeeSnap>
        {
            new(new DateOnly(2025, 1, 1), null),
            new(new DateOnly(2026, 6, 15), null),
            new(new DateOnly(2025, 1, 1), new DateOnly(2026, 7, 10)),
        };
        var trend = WorkforceTrendMath.Build(people, new DateOnly(2026, 6, 1), new DateOnly(2026, 8, 31));
        Assert.Equal(3, trend.Months.Count);
        for (var i = 1; i < trend.Months.Count; i++)
            Assert.Equal(trend.Months[i - 1].ClosingHeadcount, trend.Months[i].OpeningHeadcount);
        Assert.Equal(trend.StartingHeadcount + trend.TotalJoined - trend.TotalExited, trend.ClosingHeadcount);
    }
}
