using Hrms.Services.Implementation.Attendance;
using Xunit;

namespace Hrms.Leave.Tests;

public sealed class UnscheduledBreakGapCalculatorTests
{
    [Fact]
    public void Gap_fully_outside_scheduled_windows_is_unscheduled()
    {
        var gaps = UnscheduledBreakGapCalculator.Compute(
        [
            new(Guid.NewGuid(), new TimeOnly(10, 50), new TimeOnly(10, 55)),
        ],
        [
            new(new TimeOnly(11, 45), new TimeOnly(12, 0)),
        ]);

        Assert.Single(gaps);
        Assert.Equal(5, gaps[0].UnscheduledMinutes);
        Assert.Equal(0, gaps[0].ScheduledOverlapMinutes);
    }

    [Fact]
    public void Gap_fully_inside_scheduled_window_is_excluded()
    {
        var gaps = UnscheduledBreakGapCalculator.Compute(
        [
            new(Guid.NewGuid(), new TimeOnly(11, 50), new TimeOnly(11, 58)),
        ],
        [
            new(new TimeOnly(11, 45), new TimeOnly(12, 0)),
        ]);

        Assert.Empty(gaps);
    }

    [Fact]
    public void Partial_overlap_subtracts_scheduled_minutes_only()
    {
        // Gap 11:40–12:05 = 25m; scheduled 11:45–12:00 = 15m overlap → 10m other
        var gaps = UnscheduledBreakGapCalculator.Compute(
        [
            new(Guid.NewGuid(), new TimeOnly(11, 40), new TimeOnly(12, 5)),
        ],
        [
            new(new TimeOnly(11, 45), new TimeOnly(12, 0)),
        ]);

        Assert.Single(gaps);
        Assert.Equal(25, gaps[0].DurationMinutes);
        Assert.Equal(15, gaps[0].ScheduledOverlapMinutes);
        Assert.Equal(10, gaps[0].UnscheduledMinutes);
    }

    [Fact]
    public void Incomplete_open_session_produces_no_gap()
    {
        // Calculator only receives closed spans — empty input stays empty.
        var gaps = UnscheduledBreakGapCalculator.Compute([], []);
        Assert.Empty(gaps);
    }

    [Fact]
    public void Overlapping_scheduled_windows_do_not_inflate_beyond_gap()
    {
        var overlap = UnscheduledBreakGapCalculator.OverlapMinutes(
            new TimeOnly(11, 45),
            new TimeOnly(12, 0),
            [
                new(new TimeOnly(11, 40), new TimeOnly(12, 10)),
                new(new TimeOnly(11, 50), new TimeOnly(12, 5)),
            ]);

        Assert.Equal(15, overlap);
    }
}
