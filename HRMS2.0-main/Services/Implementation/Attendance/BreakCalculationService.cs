#nullable enable
using Hrms.Models.Break;
using Hrms.Services.Interface;

namespace Hrms.Services.Implementation.Attendance;

public sealed class BreakCalculationService : IBreakCalculationService
{
    public BreakIndividualResult CalculateIndividual(BreakSessionCalcInput input, DateTime? asOfUtc = null)
    {
        var now = asOfUtc ?? DateTime.UtcNow;
        var actual = 0;
        var incomplete = 0;
        foreach (var session in input.Sessions)
        {
            if (session.EndUtc is DateTime end && end >= session.StartUtc)
            {
                actual += (int)Math.Round((end - session.StartUtc).TotalMinutes);
                continue;
            }

            incomplete++;
            _ = now;
        }

        var excess = Math.Max(0, actual - input.AllowedMinutes);
        var beyondGrace = Math.Max(0, excess - Math.Max(0, input.GraceMinutes));
        return new BreakIndividualResult(
            input.ConfigurationId,
            input.BreakName,
            input.AllowedMinutes,
            input.GraceMinutes,
            actual,
            excess,
            beyondGrace,
            input.Sessions.Count,
            incomplete);
    }

    public BreakDailyResult CalculateDaily(
        IReadOnlyList<BreakSessionCalcInput> breaks,
        BreakDailyCalcOptions? options = null,
        DateTime? asOfUtc = null)
    {
        var opts = options ?? new BreakDailyCalcOptions();
        var individuals = breaks.Select(row => CalculateIndividual(row, asOfUtc)).ToList();
        var totalAllowed = individuals.Sum(row => row.AllowedMinutes);
        var totalActual = individuals.Sum(row => row.ActualMinutes);
        var dailyExcess = Math.Max(0, totalActual - totalAllowed);
        var incomplete = individuals.Sum(row => row.IncompleteCount);
        var missing = individuals.Count(row => row.SessionCount == 0);

        int totalGrace;
        int beyondGrace;
        var mode = string.IsNullOrWhiteSpace(opts.GraceMode) ? "DailyTotal" : opts.GraceMode.Trim();
        if (string.Equals(mode, "PerBreak", StringComparison.OrdinalIgnoreCase))
        {
            totalGrace = individuals.Sum(row => Math.Max(0, row.GraceMinutes));
            beyondGrace = individuals.Sum(row => row.BeyondGraceMinutes);
        }
        else
        {
            // DailyTotal: single grace pool for the day (policy-level).
            totalGrace = Math.Max(0, opts.DailyGraceMinutes);
            if (totalGrace == 0 && individuals.Count > 0)
                totalGrace = individuals.Max(row => Math.Max(0, row.GraceMinutes));
            beyondGrace = Math.Max(0, dailyExcess - totalGrace);
        }

        var exceeded = individuals.Count(row => row.BeyondGraceMinutes > 0);
        if (!string.Equals(mode, "PerBreak", StringComparison.OrdinalIgnoreCase) && beyondGrace > 0)
            exceeded = Math.Max(exceeded, 1);

        var status = incomplete > 0 ? "Incomplete"
            : beyondGrace > 0 ? "Exceeded"
            : dailyExcess > 0 ? "WithinGrace"
            : totalActual > 0 ? "WithinLimit"
            : "NotRecorded";

        return new BreakDailyResult(
            individuals,
            totalAllowed,
            totalActual,
            dailyExcess,
            totalGrace,
            beyondGrace,
            exceeded,
            incomplete,
            missing,
            status);
    }
}
