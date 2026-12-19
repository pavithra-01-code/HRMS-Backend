#nullable enable
using System.Text.Json;
using Hrms.Services.Implementation.Payroll.GlobalTax;

namespace Hrms.Services.Implementation.Payroll.GlobalTax.Engine;

/// <summary>
/// Engineering preview strategy: progressive bands from published TaxBandsRates records.
/// NOT a legally validated country pack — used for Phase G core tests and preview only.
/// </summary>
public sealed class PublishedBandPreviewStrategy : ITaxStrategy
{
    public string StrategyCode => "PublishedBandPreview";

    public bool CanHandle(ResolvedTaxConfiguration config, TaxCalculationRequest request) =>
        string.Equals(request.StrategyCodeHint, StrategyCode, StringComparison.OrdinalIgnoreCase)
        || string.Equals(config.StrategyCode, StrategyCode, StringComparison.OrdinalIgnoreCase)
        || string.Equals(config.StrategyCode, TaxStrategyCodes.AnnualizedProjected, StringComparison.OrdinalIgnoreCase)
        || string.Equals(config.StrategyCode, "SlabBased", StringComparison.OrdinalIgnoreCase)
        || string.Equals(config.StrategyCode, "AnnualizedProgressive", StringComparison.OrdinalIgnoreCase);

    public Task<TaxStrategyResult> CalculateAsync(
        TaxCalculationRequest request,
        ResolvedTaxConfiguration config,
        TaxableIncomePreparation taxable,
        CancellationToken cancellationToken)
    {
        var bands = ExtractBands(config.BundleJson);
        var trace = new List<string>(taxable.Trace)
        {
            $"Strategy {StrategyCode} (engineering preview — not a legal country pack).",
            $"Chargeable income {taxable.TaxableBase:0.##}; bands={bands.Count}."
        };

        if (bands.Count == 0)
        {
            trace.Add("No TaxBandsRates in published snapshot — liability 0 (preview).");
            return Task.FromResult(new TaxStrategyResult(
                StrategyCode, taxable.TaxableBase, 0m, 0m, "INR", trace));
        }

        decimal tax = 0m;
        decimal prevCap = 0m;
        foreach (var band in bands.OrderBy(b => b.From))
        {
            if (taxable.TaxableBase <= band.From) continue;
            var upper = band.To ?? decimal.MaxValue;
            var width = Math.Max(0, Math.Min(taxable.TaxableBase, upper) - Math.Max(prevCap, band.From));
            var piece = decimal.Round(width * band.Rate / 100m, 2, MidpointRounding.AwayFromZero);
            tax += piece;
            trace.Add($"Band {band.From:0.##}–{(band.To?.ToString("0.##") ?? "∞")} @ {band.Rate:0.####}% on {width:0.##} → {piece:0.##}");
            prevCap = band.To ?? taxable.TaxableBase;
            if (band.To is null || taxable.TaxableBase <= band.To) break;
        }

        // Preview monthly withhold ≈ annual liability / 12 when period looks monthly.
        var months = Math.Max(1, ((request.PeriodEnd.Year - request.PeriodStart.Year) * 12)
            + request.PeriodEnd.Month - request.PeriodStart.Month + 1);
        var withheld = months <= 1
            ? decimal.Round(tax / 12m, 2, MidpointRounding.AwayFromZero)
            : tax;
        trace.Add($"Liability {tax:0.##}; period withheld preview {withheld:0.##} (months≈{months}).");

        return Task.FromResult(new TaxStrategyResult(
            StrategyCode, taxable.TaxableBase, tax, withheld, "INR", trace));
    }

    static List<(decimal From, decimal? To, decimal Rate)> ExtractBands(string bundleJson)
    {
        var list = new List<(decimal, decimal?, decimal)>();
        try
        {
            using var doc = JsonDocument.Parse(bundleJson);
            if (!doc.RootElement.TryGetProperty("records", out var records)) return list;
            foreach (var rec in records.EnumerateArray())
            {
                if (!rec.TryGetProperty("screenKey", out var sk)
                    || !string.Equals(sk.GetString(), "TaxBandsRates", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!rec.TryGetProperty("payload", out var p)) continue;
                var from = ReadDecimal(p, "fromAmount");
                var rate = ReadDecimal(p, "ratePercent");
                if (from is null || rate is null) continue;
                list.Add((from.Value, ReadDecimal(p, "toAmount"), rate.Value));
            }
        }
        catch
        {
            // ignore
        }

        return list;
    }

    static decimal? ReadDecimal(JsonElement el, string name)
    {
        if (!el.TryGetProperty(name, out var v)) return null;
        if (v.ValueKind == JsonValueKind.Number && v.TryGetDecimal(out var d)) return d;
        if (v.ValueKind == JsonValueKind.String && decimal.TryParse(v.GetString(), out var s)) return s;
        return null;
    }
}

/// <summary>Fail-closed strategy when no handler matches.</summary>
public sealed class UnsupportedTaxStrategy : ITaxStrategy
{
    public string StrategyCode => "Unsupported";

    public bool CanHandle(ResolvedTaxConfiguration config, TaxCalculationRequest request) => false;

    public Task<TaxStrategyResult> CalculateAsync(
        TaxCalculationRequest request,
        ResolvedTaxConfiguration config,
        TaxableIncomePreparation taxable,
        CancellationToken cancellationToken) =>
        throw new TaxEngineException(TaxEngineErrorCodes.StrategyUnsupported,
            $"No Global Tax strategy registered for '{config.StrategyCode}'.");
}
