#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalTax;

public sealed record SandboxBracketInput(decimal FromInclusive, decimal? ToInclusive, decimal RatePercent, int SortOrder);

public sealed record SandboxComponentInput(string ComponentCode, decimal Amount, string TreatmentCode, decimal? TaxablePercent);

public sealed record SandboxCalculationResult(
    decimal TaxableBase,
    decimal AnnualTax,
    string CurrencyCode,
    IReadOnlyList<string> Trace,
    IReadOnlyList<string> ValidationErrors,
    bool UsedDraftBracketsOnly);

/// <summary>
/// Configuration-only progressive bracket sandbox. Uses draft bracket rows supplied by the admin —
/// never invents government rates and never touches live payroll / India TDS V1.
/// </summary>
public static class GlobalTaxConfigSandbox
{
    public static SandboxCalculationResult Calculate(
        IReadOnlyList<SandboxComponentInput> components,
        IReadOnlyList<SandboxBracketInput> brackets,
        string currencyCode)
    {
        var errors = new List<string>(GlobalTaxBracketIntegrity.Validate(
            brackets.Select(row => new TaxBracketDraft(row.FromInclusive, row.ToInclusive, row.RatePercent, row.SortOrder)).ToList()));

        var currency = (currencyCode ?? "").Trim().ToUpperInvariant();
        if (currency.Length != 3)
            errors.Add("CurrencyCode must be a 3-letter ISO code.");

        var taxable = 0m;
        var trace = new List<string>
        {
            "Sandbox mode: draft brackets only — does not affect live payroll or India TDS V1."
        };

        foreach (var component in components)
        {
            var treatment = (component.TreatmentCode ?? "").Trim();
            var amount = decimal.Round(component.Amount, 2, MidpointRounding.AwayFromZero);
            switch (treatment)
            {
                case "Taxable":
                    taxable += amount;
                    trace.Add($"{component.ComponentCode}: Taxable {amount:0.00}");
                    break;
                case "Exempt":
                    trace.Add($"{component.ComponentCode}: Exempt {amount:0.00}");
                    break;
                case "PartiallyTaxable":
                case "Conditional":
                    var pct = component.TaxablePercent ?? 0m;
                    if (pct < 0 || pct > 100)
                        errors.Add($"{component.ComponentCode}: TaxablePercent must be 0–100.");
                    var portion = decimal.Round(amount * pct / 100m, 2, MidpointRounding.AwayFromZero);
                    taxable += portion;
                    trace.Add($"{component.ComponentCode}: Conditional {pct:0.####}% of {amount:0.00} = {portion:0.00}");
                    break;
                case "Perquisite":
                    taxable += amount;
                    trace.Add($"{component.ComponentCode}: Perquisite taxable {amount:0.00}");
                    break;
                default:
                    errors.Add($"{component.ComponentCode}: unsupported treatment '{treatment}'.");
                    break;
            }
        }

        if (errors.Count > 0)
            return new SandboxCalculationResult(taxable, 0m, currency, trace, errors, UsedDraftBracketsOnly: true);

        var ordered = brackets.OrderBy(row => row.SortOrder).ThenBy(row => row.FromInclusive).ToList();
        var tax = 0m;
        foreach (var band in ordered)
        {
            if (taxable <= band.FromInclusive) continue;
            var upper = band.ToInclusive ?? decimal.MaxValue;
            var slice = Math.Min(taxable, upper) - band.FromInclusive;
            if (slice <= 0) continue;
            slice = decimal.Round(slice, 2, MidpointRounding.AwayFromZero);
            var bandTax = decimal.Round(slice * band.RatePercent / 100m, 2, MidpointRounding.AwayFromZero);
            tax += bandTax;
            trace.Add($"Band {band.FromInclusive:0.00}-{(band.ToInclusive?.ToString("0.00") ?? "∞")} @ {band.RatePercent:0.####}% on {slice:0.00} → {bandTax:0.00}");
        }

        tax = decimal.Round(tax, 2, MidpointRounding.AwayFromZero);
        trace.Add($"Taxable base {taxable:0.00} {currency}; annual tax {tax:0.00} {currency} (sandbox).");
        return new SandboxCalculationResult(taxable, tax, currency, trace, Array.Empty<string>(), UsedDraftBracketsOnly: true);
    }
}
