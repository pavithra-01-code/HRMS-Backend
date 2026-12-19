namespace Hrms.Services.Implementation.Offboarding;

/// <summary>
/// Pure F&amp;F amount composition helpers (unit-testable). Aggregates payroll-derived engine lines
/// without inventing business amounts.
/// </summary>
public static class FinalSettlementComposeRules
{
    public sealed record EngineAmounts(
        decimal PendingSalary,
        decimal LeaveEncashment,
        decimal Bonus,
        decimal StatutoryDeduction,
        decimal NoticeRecovery,
        decimal AssetRecovery,
        decimal LoanRecovery,
        decimal OtherDeduction);

    public sealed record SettlementTotals(
        decimal TotalEarnings,
        decimal TotalDeductions,
        decimal NetPayable);

    public static SettlementTotals Compose(EngineAmounts amounts)
    {
        var earnings = Round(amounts.PendingSalary)
                       + Round(amounts.LeaveEncashment)
                       + Round(amounts.Bonus);
        var deductions = Round(amounts.StatutoryDeduction)
                         + Round(amounts.NoticeRecovery)
                         + Round(amounts.AssetRecovery)
                         + Round(amounts.LoanRecovery)
                         + Round(amounts.OtherDeduction);
        return new SettlementTotals(earnings, deductions, earnings - deductions);
    }

    public static Dictionary<string, decimal> ToLineMap(EngineAmounts amounts) =>
        new(StringComparer.OrdinalIgnoreCase)
        {
            [FinalSettlementPeriodRules.PendingSalaryLineKey] = Round(amounts.PendingSalary),
            [FinalSettlementRecoveryRules.LeaveEncashmentLineKey] = Round(amounts.LeaveEncashment),
            [FinalSettlementRecoveryRules.BonusLineKey] = Round(amounts.Bonus),
            [FinalSettlementEncashmentRules.StatutoryDeductionLineKey] = Round(amounts.StatutoryDeduction),
            [FinalSettlementRecoveryRules.NoticeRecoveryLineKey] = Round(amounts.NoticeRecovery),
            [FinalSettlementRecoveryRules.AssetRecoveryLineKey] = Round(amounts.AssetRecovery),
            [FinalSettlementRecoveryRules.LoanRecoveryLineKey] = Round(amounts.LoanRecovery),
            [FinalSettlementRecoveryRules.OtherDeductionLineKey] = Round(amounts.OtherDeduction)
        };

    /// <summary>
    /// Ensures one row per canonical key (prevents duplicates when Calculate is clicked repeatedly).
    /// Extra non-canonical / manual_* keys are preserved after the canonical block.
    /// </summary>
    public static List<(string Key, string Label, string Kind, decimal Amount)> DedupeCanonicalLines(
        IEnumerable<(string Key, string Label, string Kind, decimal Amount)> lines,
        IReadOnlyList<(string Key, string Label, string Kind)> templates)
    {
        var byKey = new Dictionary<string, (string Key, string Label, string Kind, decimal Amount)>(
            StringComparer.OrdinalIgnoreCase);
        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line.Key)) continue;
            // Keep first occurrence — ApplyEngineLine updates the first matching key.
            if (!byKey.ContainsKey(line.Key))
                byKey[line.Key] = line;
        }

        var result = new List<(string Key, string Label, string Kind, decimal Amount)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var template in templates)
        {
            if (byKey.TryGetValue(template.Key, out var existing))
                result.Add(existing with { Label = string.IsNullOrWhiteSpace(existing.Label) ? template.Label : existing.Label, Kind = template.Kind });
            else
                result.Add((template.Key, template.Label, template.Kind, 0));
            seen.Add(template.Key);
        }

        foreach (var item in byKey.Values)
        {
            if (seen.Contains(item.Key)) continue;
            result.Add(item);
        }

        return result;
    }

    public static string LineSource(string key, IReadOnlyCollection<string>? manualKeys) =>
        manualKeys is not null
        && manualKeys.Any(item => string.Equals(item, key, StringComparison.OrdinalIgnoreCase))
            ? "Manual"
            : "Payroll";

    static decimal Round(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
