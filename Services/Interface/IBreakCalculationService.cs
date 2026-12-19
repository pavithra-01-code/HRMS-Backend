#nullable enable
using Hrms.Models.Break;

namespace Hrms.Services.Interface;

/// <summary>
/// Centralized break duration math (single source of truth for ESS + HR Insights).
/// Policy:
/// - Excess = max(0, actual − allowed) — raw overage before grace.
/// - Beyond grace = max(0, excess − grace) for a break, or daily pool when GraceMode is DailyTotal.
/// - Example: 60 allowed, 68 actual, 5 daily grace → excess 8, beyond grace 3.
/// - Incomplete sessions contribute 0 actual until closed; missing breaks are not excess.
/// - Never add individual and daily beyond-grace together for a single KPI.
/// </summary>
public interface IBreakCalculationService
{
    BreakIndividualResult CalculateIndividual(BreakSessionCalcInput input, DateTime? asOfUtc = null);

    BreakDailyResult CalculateDaily(
        IReadOnlyList<BreakSessionCalcInput> breaks,
        BreakDailyCalcOptions? options = null,
        DateTime? asOfUtc = null);
}
