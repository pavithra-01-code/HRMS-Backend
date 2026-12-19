#nullable enable
using System.Text.Json;
using Hrms.DBContext;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalTax.Engine;

/// <summary>
/// Builds taxable base from payroll component amounts + approved Tax Mapping in the published snapshot.
/// Does not recompute salary or attendance.
/// </summary>
public sealed class TaxableIncomePreparer(HrmsDbContext db) : ITaxableIncomePreparer
{
    public async Task<TaxableIncomePreparation> PrepareAsync(
        TaxCalculationRequest request,
        ResolvedTaxConfiguration config,
        CancellationToken cancellationToken)
    {
        var mappings = ExtractMappings(config.BundleJson);
        var lines = new List<TaxableIncomeLine>();
        var trace = new List<string>
        {
            $"Taxable income prep using snapshot {config.SnapshotPublicId} / version {config.RuleVersionPublicId}."
        };

        decimal taxable = 0m;
        foreach (var (code, amount) in request.ComponentAmounts)
        {
            if (string.IsNullOrWhiteSpace(code)) continue;
            if (!mappings.TryGetValue(code.Trim(), out var map))
            {
                trace.Add($"Component '{code}' amount {amount:0.##} — unmapped; excluded from taxable base.");
                lines.Add(new TaxableIncomeLine(code, amount, "Unmapped", "Unmapped", false));
                continue;
            }

            var included = IsTaxableTreatment(map.Treatment);
            var contrib = included ? ApplyPercent(amount, map.TaxablePercent) : 0m;
            if (included) taxable += contrib;
            trace.Add(
                $"Component '{code}' {amount:0.##} treatment={map.Treatment} category={map.Category} → {(included ? contrib : 0m):0.##}.");
            lines.Add(new TaxableIncomeLine(code, amount, map.Treatment, map.Category, included));
        }

        // Optional DB cross-check: ensure mapped codes still exist for company (configuration integrity).
        if (mappings.Count > 0)
        {
            var codes = mappings.Keys.ToList();
            var existing = await db.PayrollComponents.AsNoTracking()
                .Where(c => c.CompanyId == request.CompanyId && !c.IsDeleted && codes.Contains(c.Code))
                .Select(c => c.Code)
                .ToListAsync(cancellationToken);
            foreach (var missing in codes.Except(existing, StringComparer.OrdinalIgnoreCase))
                trace.Add($"Warning: mapped component '{missing}' not found as active payroll component.");
        }

        trace.Add($"Taxable base = {taxable:0.##}.");
        return new TaxableIncomePreparation(taxable, lines, trace);
    }

    static bool IsTaxableTreatment(string treatment) =>
        treatment is "FullyTaxable" or "PartiallyTaxable" or "TaxableAboveThreshold" or "Deductible";

    static decimal ApplyPercent(decimal amount, decimal? percent) =>
        percent is null or 100 ? amount : decimal.Round(amount * percent.Value / 100m, 2, MidpointRounding.AwayFromZero);

    static Dictionary<string, (string Treatment, string Category, decimal? TaxablePercent)> ExtractMappings(string bundleJson)
    {
        var map = new Dictionary<string, (string, string, decimal?)>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var doc = JsonDocument.Parse(bundleJson);
            if (!doc.RootElement.TryGetProperty("records", out var records)) return map;
            foreach (var rec in records.EnumerateArray())
            {
                if (!rec.TryGetProperty("screenKey", out var sk)
                    || !string.Equals(sk.GetString(), "TaxMapping", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!rec.TryGetProperty("payload", out var payload)) continue;
                var code = ReadString(payload, "payrollComponentCode");
                if (string.IsNullOrWhiteSpace(code)) continue;
                var treatment = ReadString(payload, "taxTreatment") ?? "FullyTaxable";
                var category = ReadString(payload, "taxCategory") ?? "Unknown";
                var pct = ReadDecimal(payload, "taxablePercent");
                map[code] = (treatment, category, pct);
            }
        }
        catch
        {
            // empty map → all components unmapped
        }

        return map;
    }

    static string? ReadString(JsonElement el, string name) =>
        el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    static decimal? ReadDecimal(JsonElement el, string name)
    {
        if (!el.TryGetProperty(name, out var v)) return null;
        if (v.ValueKind == JsonValueKind.Number && v.TryGetDecimal(out var d)) return d;
        if (v.ValueKind == JsonValueKind.String && decimal.TryParse(v.GetString(), out var s)) return s;
        return null;
    }
}
