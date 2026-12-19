#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;

/// <summary>
/// India employee PF Formula Builder AST:
/// EligiblePFWage = Min(Salary.Basic, Salary.Gross, Config.PF.WageCeiling)
/// EmployeePF = EligiblePFWage * Config.PF.EmployeeRate / 100
/// Rates and ceiling come from Statutory Rules (never hardcoded in the AST).
/// Employer PF is intentionally separate and must not use this expression.
/// </summary>
public static class GlobalPayrollIndiaPfFormula
{
    public const string FormulaCode = "PF_EE_IN";
    public const string MappedStatutoryRuleCode = "PF-IN";
    public const string WageCeilingVar = "Config.PF.WageCeiling";
    public const string EmployeeRateVar = "Config.PF.EmployeeRate";
    public const string EmployerRateVar = "Config.PF.EmployerRate";

    public const string ExpressionPreview =
        "(Min(Salary.Basic, Salary.Gross, Config.PF.WageCeiling) * Config.PF.EmployeeRate / 100)";

    public static FormulaNode BuildEmployeePfAst() =>
        FormulaAstFactory.Binary(
            "/",
            FormulaAstFactory.Binary(
                "*",
                FormulaAstFactory.Call(
                    "Min",
                    FormulaAstFactory.Var("Salary.Basic"),
                    FormulaAstFactory.Var("Salary.Gross"),
                    FormulaAstFactory.Var(WageCeilingVar)),
                FormulaAstFactory.Var(EmployeeRateVar)),
            FormulaAstFactory.Number(100m));

    public static string SerializeEmployeePfAst() =>
        FormulaNode.Serialize(BuildEmployeePfAst());

    /// <summary>
    /// Seeds Config.PF.* (and legacy Config.PfWageCeiling) from resolved statutory rules.
    /// </summary>
    public static void SeedConfigFromStatutoryRules(
        IDictionary<string, decimal> context,
        IEnumerable<(string Code, string RuleType, decimal? WageCeiling, decimal? EmployeeRate, decimal? EmployerRate)> rules)
    {
        foreach (var rule in rules)
        {
            if (!IsPfRule(rule.Code, rule.RuleType))
                continue;

            if (rule.WageCeiling is decimal ceiling && ceiling >= 0m)
            {
                context[WageCeilingVar] = ceiling;
                context["Config.PfWageCeiling"] = ceiling;
            }

            if (rule.EmployeeRate is decimal eeRate && eeRate is >= 0m and <= 100m)
                context[EmployeeRateVar] = eeRate;

            if (rule.EmployerRate is decimal erRate && erRate is >= 0m and <= 100m)
                context[EmployerRateVar] = erRate;

            break;
        }
    }

    /// <summary>
    /// Returns validation errors for PF formula inputs (missing/invalid rates, ceiling, wage deps).
    /// </summary>
    public static IReadOnlyList<string> ValidateFormulaInputs(
        IReadOnlyDictionary<string, decimal> context)
    {
        var errors = new List<string>();
        if (!context.ContainsKey("Salary.Basic") && !context.ContainsKey("BASIC")
            && !context.ContainsKey("BASIC_SALARY"))
            errors.Add("Missing Salary.Basic (required for eligible PF wage).");
        if (!context.ContainsKey("Salary.Gross") && !context.ContainsKey("Gross"))
            errors.Add("Missing Salary.Gross (required for eligible PF wage).");
        if (!context.TryGetValue(WageCeilingVar, out var ceiling))
            errors.Add($"Missing {WageCeilingVar} from Statutory Rules.");
        else if (ceiling < 0m)
            errors.Add($"{WageCeilingVar} cannot be negative.");
        if (!context.TryGetValue(EmployeeRateVar, out var eeRate))
            errors.Add($"Missing {EmployeeRateVar} from Statutory Rules.");
        else if (eeRate is < 0m or > 100m)
            errors.Add($"{EmployeeRateVar} must be between 0 and 100.");
        return errors;
    }

    public static bool IsPfRule(string? code, string? ruleType)
    {
        // Prefer RuleType; never treat PT-* codes as PF (PT-TN contains neither but "PT-TN|PF" would).
        if (!string.IsNullOrWhiteSpace(ruleType))
            return ruleType.Contains("PF", StringComparison.OrdinalIgnoreCase)
                && !ruleType.Contains("PT", StringComparison.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(code)) return false;
        if (code.Contains("PT", StringComparison.OrdinalIgnoreCase)
            && !code.Contains("PF", StringComparison.OrdinalIgnoreCase))
            return false;
        return code.Contains("PF", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Eligible wage = Min(Basic, Gross, Ceiling). When Basic is omitted, Gross is used
    /// (preserves prior adapter behaviour Min(Gross, Ceiling)).
    /// </summary>
    public static decimal EligiblePfWage(decimal gross, decimal? basic, decimal? wageCeiling)
    {
        var g = Math.Max(0m, gross);
        var b = Math.Max(0m, basic ?? g);
        var capped = wageCeiling is decimal c && c >= 0m ? Math.Min(g, c) : g;
        return Math.Min(b, capped);
    }

    public static decimal EmployeePfAmount(
        decimal gross,
        decimal? basic,
        decimal? wageCeiling,
        decimal? employeeRate)
    {
        var wage = EligiblePfWage(gross, basic, wageCeiling);
        var rate = employeeRate ?? 0m;
        if (rate < 0m) rate = 0m;
        return wage * rate / 100m;
    }
}
