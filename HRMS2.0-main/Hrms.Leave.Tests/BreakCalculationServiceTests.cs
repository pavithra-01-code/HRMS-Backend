using Hrms.Models.Break;
using Hrms.Services.Implementation.Attendance;
using Xunit;

namespace Hrms.Leave.Tests;

public sealed class BreakCalculationServiceTests
{
    readonly BreakCalculationService _sut = new();

    static BreakSessionCalcInput Slot(string name, int allowed, int grace, params (DateTime Start, DateTime? End)[] sessions) =>
        new(
            Guid.NewGuid(),
            name,
            allowed,
            grace,
            sessions.Select(row => new BreakSessionSpan(row.Start, row.End)).ToList());

    static DateTime T(int hour, int minute) => new(2026, 11, 9, hour, minute, 0, DateTimeKind.Utc);

    [Fact]
    public void Morning_15_minutes_within_limit()
    {
        var result = _sut.CalculateIndividual(Slot("Morning", 15, 0, (T(6, 15), T(6, 30))));
        Assert.Equal(15, result.ActualMinutes);
        Assert.Equal(0, result.IndividualExcessMinutes);
        Assert.Equal(0, result.BeyondGraceMinutes);
    }

    [Fact]
    public void Morning_18_minutes_excess_3_beyond_grace_3_without_grace()
    {
        var result = _sut.CalculateIndividual(Slot("Morning", 15, 0, (T(6, 15), T(6, 33))));
        Assert.Equal(18, result.ActualMinutes);
        Assert.Equal(3, result.IndividualExcessMinutes);
        Assert.Equal(3, result.BeyondGraceMinutes);
    }

    [Fact]
    public void Lunch_35_minutes_exceeds_by_5()
    {
        var result = _sut.CalculateIndividual(Slot("Lunch", 30, 0, (T(8, 0), T(8, 35))));
        Assert.Equal(35, result.ActualMinutes);
        Assert.Equal(5, result.IndividualExcessMinutes);
    }

    [Fact]
    public void Product_example_60_allowed_68_actual_5_grace_equals_8_excess_and_3_beyond()
    {
        var daily = _sut.CalculateDaily(
        [
            Slot("Morning", 15, 5, (T(6, 15), T(6, 33))),
            Slot("Lunch", 30, 5, (T(8, 0), T(8, 35))),
            Slot("Evening", 15, 5, (T(11, 15), T(11, 30))),
        ],
        new BreakDailyCalcOptions("DailyTotal", DailyGraceMinutes: 5));

        Assert.Equal(68, daily.TotalActualMinutes);
        Assert.Equal(60, daily.TotalAllowedMinutes);
        Assert.Equal(8, daily.DailyExcessMinutes);
        Assert.Equal(5, daily.TotalGraceMinutes);
        Assert.Equal(3, daily.BeyondGraceMinutes);
        Assert.Equal("Exceeded", daily.Status);
    }

    [Fact]
    public void Daily_total_68_minutes_without_grace_excess_is_8()
    {
        var daily = _sut.CalculateDaily(
        [
            Slot("Morning", 15, 0, (T(6, 15), T(6, 33))),
            Slot("Lunch", 30, 0, (T(8, 0), T(8, 35))),
            Slot("Evening", 15, 0, (T(11, 15), T(11, 30))),
        ]);
        Assert.Equal(68, daily.TotalActualMinutes);
        Assert.Equal(60, daily.TotalAllowedMinutes);
        Assert.Equal(8, daily.DailyExcessMinutes);
        Assert.Equal(8, daily.BeyondGraceMinutes);
        Assert.Equal(3, daily.Breaks[0].IndividualExcessMinutes);
        Assert.Equal(5, daily.Breaks[1].IndividualExcessMinutes);
        Assert.Equal(0, daily.Breaks[2].IndividualExcessMinutes);
        Assert.Equal(8, daily.Breaks.Sum(row => row.IndividualExcessMinutes));
    }

    [Fact]
    public void Daily_total_60_minutes_no_excess()
    {
        var daily = _sut.CalculateDaily(
        [
            Slot("Morning", 15, 0, (T(6, 15), T(6, 30))),
            Slot("Lunch", 30, 0, (T(8, 0), T(8, 30))),
            Slot("Evening", 15, 0, (T(11, 15), T(11, 30))),
        ]);
        Assert.Equal(0, daily.DailyExcessMinutes);
        Assert.Equal(0, daily.BeyondGraceMinutes);
        Assert.Equal(0, daily.ExceededBreakCount);
        Assert.Equal("WithinLimit", daily.Status);
    }

    [Fact]
    public void Within_grace_when_excess_covered_by_daily_grace()
    {
        var daily = _sut.CalculateDaily(
        [
            Slot("Morning", 15, 5, (T(6, 15), T(6, 33))),
            Slot("Lunch", 30, 5, (T(8, 0), T(8, 32))),
            Slot("Evening", 15, 5, (T(11, 15), T(11, 30))),
        ],
        new BreakDailyCalcOptions("DailyTotal", DailyGraceMinutes: 5));
        // actual 65, allowed 60 → excess 5, beyond 0
        Assert.Equal(5, daily.DailyExcessMinutes);
        Assert.Equal(0, daily.BeyondGraceMinutes);
        Assert.Equal("WithinGrace", daily.Status);
    }

    [Fact]
    public void Multiple_sessions_aggregate_for_one_break()
    {
        var result = _sut.CalculateIndividual(Slot(
            "Lunch",
            30,
            0,
            (T(8, 0), T(8, 20)),
            (T(8, 40), T(8, 50))));
        Assert.Equal(30, result.ActualMinutes);
        Assert.Equal(0, result.IndividualExcessMinutes);
        Assert.Equal(2, result.SessionCount);
    }

    [Fact]
    public void Missing_break_counts_as_missing_not_excess()
    {
        var daily = _sut.CalculateDaily(
        [
            Slot("Morning", 15, 0),
            Slot("Lunch", 30, 0, (T(8, 0), T(8, 30))),
        ]);
        Assert.Equal(1, daily.MissingBreakCount);
        Assert.Equal(0, daily.DailyExcessMinutes);
    }

    [Fact]
    public void Incomplete_break_does_not_add_actual_or_auto_close()
    {
        var result = _sut.CalculateIndividual(Slot("Morning", 15, 0, (T(6, 15), null)));
        Assert.Equal(0, result.ActualMinutes);
        Assert.Equal(1, result.IncompleteCount);
        Assert.Equal(0, result.IndividualExcessMinutes);
    }

    [Fact]
    public void Grace_period_reduces_beyond_grace_not_raw_excess()
    {
        var result = _sut.CalculateIndividual(Slot("Morning", 15, 5, (T(6, 15), T(6, 33))));
        Assert.Equal(18, result.ActualMinutes);
        Assert.Equal(3, result.IndividualExcessMinutes);
        Assert.Equal(0, result.BeyondGraceMinutes);
    }

    [Fact]
    public void Per_break_grace_mode_sums_beyond_grace()
    {
        var daily = _sut.CalculateDaily(
        [
            Slot("Morning", 15, 5, (T(6, 15), T(6, 33))), // excess 3 → beyond 0
            Slot("Lunch", 30, 0, (T(8, 0), T(8, 35))),   // excess 5 → beyond 5
            Slot("Evening", 15, 0, (T(11, 15), T(11, 30))),
        ],
        new BreakDailyCalcOptions("PerBreak"));
        Assert.Equal(8, daily.DailyExcessMinutes);
        Assert.Equal(5, daily.BeyondGraceMinutes);
        Assert.Equal("Exceeded", daily.Status);
    }
}
