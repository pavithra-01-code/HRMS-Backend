#nullable enable
using Hrms.Models.Payroll.GlobalPayrollHub;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory;

internal static class GlobalPayrollStatutoryAdapterMath
{
    internal static decimal Round2(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);

    internal static string RuleKey(SimulateStatutoryRuleDto dto) =>
        string.IsNullOrWhiteSpace(dto.RuleCode) ? "" : dto.RuleCode.Trim().ToUpperInvariant();

    internal static bool RuleContains(SimulateStatutoryRuleDto dto, params string[] tokens) =>
        tokens.Any(t => RuleKey(dto).Contains(t, StringComparison.OrdinalIgnoreCase));

    internal static decimal PercentOf(decimal wageBase, decimal? ratePercent) =>
        Round2(wageBase * ((ratePercent ?? 0m) / 100m));

    internal static decimal WageBase(decimal gross, decimal? ceiling) =>
        ceiling is > 0 ? Math.Min(gross, ceiling.Value) : gross;

    internal static decimal CapContribution(decimal amount, decimal? maxCap) =>
        maxCap is > 0 ? Math.Min(amount, maxCap.Value) : amount;

    /// <summary>Simple progressive monthly bands: each slab is (upTo, rate%). null upTo = remainder.</summary>
    internal static decimal ProgressiveTax(decimal taxable, IReadOnlyList<(decimal? UpTo, decimal RatePercent)> slabs)
    {
        if (taxable <= 0)
            return 0m;

        decimal remaining = taxable;
        decimal tax = 0m;
        decimal prevCap = 0m;

        foreach (var (upTo, rate) in slabs)
        {
            if (remaining <= 0)
                break;

            decimal bandWidth = upTo switch
            {
                null => remaining,
                decimal cap => Math.Max(0m, Math.Min(remaining, cap - prevCap)),
            };

            if (upTo is decimal u)
                prevCap = u;

            tax += bandWidth * (rate / 100m);
            remaining -= bandWidth;
        }

        return Round2(tax);
    }

    internal static GlobalPayrollStatutoryRuleSimulationDto BuildResult(
        string countryCode,
        string adapterLabel,
        decimal gross,
        decimal wageBase,
        decimal employee,
        decimal employer,
        string disclaimer,
        IReadOnlyList<string> notes) =>
        new(
            countryCode,
            adapterLabel,
            gross,
            wageBase,
            employee,
            employer,
            employee + employer,
            disclaimer,
            notes);
}