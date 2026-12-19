namespace Hrms.Services.Implementation.Payroll;

/// <summary>Half-yearly PT policy parsed from ConditionsJson (configurable; not hardcoded).</summary>
public sealed record PtPolicy(
    string CalculationMethod,
    string AssessmentPeriod1,
    string AssessmentPeriod2,
    decimal MonthlyAdvanceAmount,
    IReadOnlyList<int> AdvanceDeductionMonths,
    IReadOnlyList<int> FinalAdjustmentMonths,
    string SalaryBasis,
    string AdjustmentMethod,
    bool EnableNewJoinerProration,
    bool EnableSalaryChangeRecalculation,
    bool AllowOverpaymentAdjustment,
    bool ApplyConfiguredStatesOnly,
    bool ExcludeExempt,
    /// <summary>
    /// When true (default), half-yearly advance is not deducted in a zero-earned-gross month.
    /// Liability remains open and is collected via later advances / final reconciliation (audited as Deferred).
    /// </summary>
    bool DeferAdvanceWhenZeroEarnedGross = true)
{
    public const string HalfYearlyCumulative = "HalfYearlyCumulative";
    public const string FixedOrBands = "FixedOrBands";

    public bool IsHalfYearly =>
        CalculationMethod.Equals(HalfYearlyCumulative, StringComparison.OrdinalIgnoreCase);

    public static PtPolicy DefaultLegacy { get; } = new(
        FixedOrBands,
        "4-9",
        "10-3",
        208m,
        Array.Empty<int>(),
        Array.Empty<int>(),
        "MonthlyWage",
        "None",
        true,
        true,
        true,
        true,
        false,
        true);

    public static PtPolicy Parse(string? conditionsJson)
    {
        if (string.IsNullOrWhiteSpace(conditionsJson)) return DefaultLegacy;
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(conditionsJson);
            var root = doc.RootElement;
            bool Flag(string name, bool fallback) =>
                root.TryGetProperty(name, out var value) && value.ValueKind is System.Text.Json.JsonValueKind.True or System.Text.Json.JsonValueKind.False
                    ? value.GetBoolean()
                    : fallback;
            string Text(string name, string fallback) =>
                root.TryGetProperty(name, out var value) && value.ValueKind == System.Text.Json.JsonValueKind.String
                    ? (value.GetString() ?? fallback)
                    : fallback;
            decimal Money(string name, decimal fallback)
            {
                if (!root.TryGetProperty(name, out var value)) return fallback;
                if (value.ValueKind == System.Text.Json.JsonValueKind.Number && value.TryGetDecimal(out var amount))
                    return amount;
                if (value.ValueKind == System.Text.Json.JsonValueKind.String
                    && decimal.TryParse(value.GetString(), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var parsed))
                    return parsed;
                return fallback;
            }

            var method = Text("calculationMethod", FixedOrBands);
            // Backward-compatible: older PT rules without calculationMethod stay on fixed/bands.
            if (string.IsNullOrWhiteSpace(method)) method = FixedOrBands;

            return new PtPolicy(
                method,
                Text("assessmentPeriod1", "4-9"),
                Text("assessmentPeriod2", "10-3"),
                Money("monthlyAdvanceAmount", 208m),
                ParseMonthList(Text("advanceDeductionMonths", "")),
                ParseMonthList(Text("finalAdjustmentMonths", "")),
                Text("salaryBasis", "CumulativeEarnedGross"),
                Text("adjustmentMethod", "FinalReconciliation"),
                Flag("enableNewJoinerProration", true),
                Flag("enableSalaryChangeRecalculation", true),
                Flag("allowOverpaymentAdjustment", true),
                Flag("applyConfiguredStatesOnly", true),
                Flag("excludeExempt", false),
                Flag("deferAdvanceWhenZeroEarnedGross", true));
        }
        catch
        {
            return DefaultLegacy;
        }
    }

    public static IReadOnlyList<int> ParseMonthList(string? csv)
    {
        if (string.IsNullOrWhiteSpace(csv)) return Array.Empty<int>();
        return csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => int.TryParse(part, out var m) ? m : -1)
            .Where(m => m is >= 1 and <= 12)
            .Distinct()
            .OrderBy(m => m)
            .ToList();
    }

    /// <summary>Builds the default company half-yearly ConditionsJson for PT-TN seeding.</summary>
    public static string DefaultHalfYearlyConditionsJson() =>
        System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["calculationMethod"] = HalfYearlyCumulative,
            ["assessmentPeriod1"] = "4-9",
            ["assessmentPeriod2"] = "10-3",
            ["monthlyAdvanceAmount"] = 208,
            ["advanceDeductionMonths"] = "4,5,6,7,8,10,11,12,1,2",
            ["finalAdjustmentMonths"] = "9,3",
            ["salaryBasis"] = "CumulativeEarnedGross",
            ["adjustmentMethod"] = "FinalReconciliation",
            ["enableNewJoinerProration"] = true,
            ["enableSalaryChangeRecalculation"] = true,
            ["allowOverpaymentAdjustment"] = true,
            ["applyConfiguredStatesOnly"] = true,
            ["excludeExempt"] = false,
            ["deferAdvanceWhenZeroEarnedGross"] = true
        });

    public const string CompanyBandsCsv = "0:21000:0|21001:30000:180|30001:45000:425|45001:60000:930|60001:75000:1025|75001::1250";
}
