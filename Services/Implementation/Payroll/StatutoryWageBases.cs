namespace Hrms.Services.Implementation.Payroll;

/// <summary>Canonical wage-base codes for statutory rules. Calculation must read these — not invent per-type hardcodes.</summary>
public static class StatutoryWageBases
{
    public const string PfEligible = "PfEligible";
    public const string EsiEligible = "EsiEligible";
    public const string PtEligible = "PtEligible";
    public const string LwfEligible = "LwfEligible";
    public const string Taxable = "Taxable";
    public const string Master = "Master";
    public const string Gross = "Gross";
    public const string Basic = "Basic";
    public const string Selected = "Selected";

    public static string DefaultFor(string? ruleType) =>
        (ruleType ?? "").Trim().ToUpperInvariant() switch
        {
            "PF" => PfEligible,
            "ESI" => EsiEligible,
            "PT" => PtEligible,
            "LWF" => LwfEligible,
            "TDS" => Taxable,
            _ => Master
        };

    public static string Normalize(string? value, string? ruleType)
    {
        if (string.IsNullOrWhiteSpace(value)) return DefaultFor(ruleType);
        var key = value.Trim();
        return key switch
        {
            var x when x.Equals(PfEligible, StringComparison.OrdinalIgnoreCase) => PfEligible,
            var x when x.Equals(EsiEligible, StringComparison.OrdinalIgnoreCase) => EsiEligible,
            var x when x.Equals(PtEligible, StringComparison.OrdinalIgnoreCase) => PtEligible,
            var x when x.Equals(LwfEligible, StringComparison.OrdinalIgnoreCase) => LwfEligible,
            var x when x.Equals(Taxable, StringComparison.OrdinalIgnoreCase) => Taxable,
            var x when x.Equals(Master, StringComparison.OrdinalIgnoreCase) => Master,
            var x when x.Equals(Gross, StringComparison.OrdinalIgnoreCase) => Gross,
            var x when x.Equals(Basic, StringComparison.OrdinalIgnoreCase) => Basic,
            var x when x.Equals(Selected, StringComparison.OrdinalIgnoreCase) => Selected,
            _ => DefaultFor(ruleType)
        };
    }

    public static string DisplayLabel(string? wageBaseType, string? ruleType) =>
        Normalize(wageBaseType, ruleType) switch
        {
            PfEligible => "PF eligible earnings",
            EsiEligible => "ESI eligible earnings",
            PtEligible => "PT eligible salary",
            LwfEligible => "LWF eligible earnings",
            Taxable => "Annual taxable income",
            Master => "Master salary",
            Gross => "Gross salary",
            Basic => "Basic only",
            Selected => "Selected components",
            _ => "Configured wage base"
        };

    public static IReadOnlyList<string> ParseComponentCodes(string? csv) =>
        string.IsNullOrWhiteSpace(csv)
            ? []
            : csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(code => code.ToUpperInvariant())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

    public static string? JoinComponentCodes(IEnumerable<string>? codes)
    {
        var list = (codes ?? [])
            .Where(code => !string.IsNullOrWhiteSpace(code))
            .Select(code => code.Trim().ToUpperInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return list.Count == 0 ? null : string.Join(',', list);
    }
}
