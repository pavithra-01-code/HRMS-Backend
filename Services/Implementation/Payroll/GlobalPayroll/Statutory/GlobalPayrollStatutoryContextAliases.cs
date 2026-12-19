#nullable enable

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory;

/// <summary>
/// Friendly formula context aliases for statutory rule codes (Statutory.{alias}).
/// </summary>
public static class GlobalPayrollStatutoryContextAliases
{
    static readonly Dictionary<string, string[]> EmployeeAliases =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["FED-US"] = ["FederalWithholding", "Federal"],
            ["SS-US"] = ["SocialSecurity"],
            ["MED-US"] = ["Medicare"],
            ["MEDICARE-US"] = ["Medicare", "MED-US"],
            ["STATE-US"] = ["StateWithholding", "State"],
            ["PAYE-GB"] = ["Paye", "PAYE"],
            ["NI-EE-GB"] = ["NiEmployee", "NI", "EmployeeNi"],
            ["STUDENT-LOAN-GB"] = ["StudentLoan"],
            ["PF-IN"] = ["PF"],
            ["ESI-IN"] = ["ESI"],
            ["PT-TN"] = ["PT"],
            ["PT"] = ["PT"],
            ["PF"] = ["PF"],
            ["ESI"] = ["ESI"],
            ["GPSSA-AE"] = ["GPSSA"],
            ["EPF-LK"] = ["EPF"],
            ["APIT-LK"] = ["APIT"],
        };

    static readonly Dictionary<string, string[]> EmployerAliases =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["NI-ER-GB"] = ["NiEmployer", "EmployerNi"],
            ["PENSION-GB"] = ["Pension"],
            ["PF-IN"] = ["PF_ER"],
            ["ESI-IN"] = ["ESI_ER"],
            ["GRATUITY-AE"] = ["Gratuity", "EOS"],
            ["ETF-LK"] = ["ETF"],
            ["EPF-LK"] = ["EPF_ER"],
        };

    public static void ApplyEmployee(IDictionary<string, decimal> context, string ruleCode, decimal amount)
    {
        context[$"Statutory.{ruleCode}"] = amount;
        if (!EmployeeAliases.TryGetValue(ruleCode, out var aliases))
            return;
        foreach (var alias in aliases)
            context[$"Statutory.{alias}"] = amount;
    }

    public static void ApplyEmployer(IDictionary<string, decimal> context, string ruleCode, decimal amount)
    {
        context[$"Statutory.{ruleCode}_ER"] = amount;
        if (ruleCode.Contains("-ER", StringComparison.OrdinalIgnoreCase)
            || ruleCode.Contains("ETF", StringComparison.OrdinalIgnoreCase)
            || ruleCode.Contains("GRATUITY", StringComparison.OrdinalIgnoreCase)
            || ruleCode.Contains("FUTA", StringComparison.OrdinalIgnoreCase))
        {
            context[$"Statutory.{ruleCode}"] = amount;
        }

        if (!EmployerAliases.TryGetValue(ruleCode, out var aliases))
            return;
        foreach (var alias in aliases)
            context[$"Statutory.{alias}"] = amount;
    }
}