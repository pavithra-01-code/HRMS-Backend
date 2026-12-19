#nullable enable
namespace Hrms.Services.Implementation.Attendance;

/// <summary>
/// Derives unscheduled (other) break gaps from closed punch sessions minus overlapping scheduled windows.
/// Does not infer restroom usage and does not feed scheduled-break excess.
/// </summary>
public static class UnscheduledBreakGapCalculator
{
    public readonly record struct SessionSpan(Guid EventId, TimeOnly CheckOut, TimeOnly NextCheckIn);

    public readonly record struct ScheduledWindow(TimeOnly Start, TimeOnly End);

    public readonly record struct GapResult(
        Guid EventId,
        TimeOnly GapStart,
        TimeOnly GapEnd,
        int DurationMinutes,
        int ScheduledOverlapMinutes,
        int UnscheduledMinutes);

    public static IReadOnlyList<GapResult> Compute(
        IReadOnlyList<SessionSpan> closedGaps,
        IReadOnlyList<ScheduledWindow> scheduledWindows)
    {
        var results = new List<GapResult>();
        foreach (var gap in closedGaps)
        {
            if (gap.NextCheckIn <= gap.CheckOut)
                continue;

            var total = (int)Math.Round((gap.NextCheckIn - gap.CheckOut).TotalMinutes);
            if (total <= 0)
                continue;

            var overlap = OverlapMinutes(gap.CheckOut, gap.NextCheckIn, scheduledWindows);
            // Avoid double-counting: only the portion outside scheduled windows is "other".
            var unscheduled = Math.Max(0, total - overlap);
            if (unscheduled <= 0)
                continue;

            results.Add(new GapResult(
                gap.EventId,
                gap.CheckOut,
                gap.NextCheckIn,
                total,
                overlap,
                unscheduled));
        }

        return results;
    }

    public static int OverlapMinutes(
        TimeOnly gapStart,
        TimeOnly gapEnd,
        IReadOnlyList<ScheduledWindow> windows)
    {
        var total = 0;
        foreach (var window in windows)
        {
            var start = window.Start;
            var end = window.End;
            if (end <= start)
                continue;
            var overlapStart = gapStart > start ? gapStart : start;
            var overlapEnd = gapEnd < end ? gapEnd : end;
            if (overlapEnd <= overlapStart)
                continue;
            total += (int)Math.Round((overlapEnd - overlapStart).TotalMinutes);
        }

        return Math.Min(total, (int)Math.Round((gapEnd - gapStart).TotalMinutes));
    }
}
