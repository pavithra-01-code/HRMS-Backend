#nullable enable
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation;

public interface IGlobalPayrollComponentEvaluator
{
    IReadOnlyList<GlobalPayrollComponentEvaluationOutcome> EvaluatePhase(
        GlobalPayrollCalculationPhase phase,
        IReadOnlyList<GlobalPayrollResolvedComponent> components,
        GlobalPayrollResolvedEmployee employee,
        IDictionary<string, decimal> context,
        IGlobalPayrollEligibilityResolver eligibility,
        IGlobalPayrollFormulaEvaluatorFacade formulas,
        out IReadOnlyList<string> warnings);
}

public sealed class GlobalPayrollComponentEvaluator : IGlobalPayrollComponentEvaluator
{
    public IReadOnlyList<GlobalPayrollComponentEvaluationOutcome> EvaluatePhase(
        GlobalPayrollCalculationPhase phase,
        IReadOnlyList<GlobalPayrollResolvedComponent> components,
        GlobalPayrollResolvedEmployee employee,
        IDictionary<string, decimal> context,
        IGlobalPayrollEligibilityResolver eligibility,
        IGlobalPayrollFormulaEvaluatorFacade formulas,
        out IReadOnlyList<string> warnings)
    {
        var warn = new List<string>();
        var phaseComponents = components.Where(c => c.Phase == phase).ToList();
        var ordered = OrderByDependency(phaseComponents, warn);
        var outcomes = new List<GlobalPayrollComponentEvaluationOutcome>();

        foreach (var component in ordered)
        {
            if (!eligibility.IsEligible(employee, component, out var reason))
            {
                outcomes.Add(new GlobalPayrollComponentEvaluationOutcome
                {
                    Code = component.Code,
                    Name = component.Name,
                    Category = component.Category,
                    Phase = phase,
                    Amount = 0m,
                    Note = reason ?? "Not eligible.",
                    Skipped = true,
                });
                continue;
            }

            if (employee.ComponentOverrides.TryGetValue(component.Code, out var overrideAmount))
            {
                var roundedOverride = GlobalPayrollFormulaEvaluator.Round(
                    overrideAmount, component.Precision, component.Rounding);
                WriteContext(context, component.Code, roundedOverride);
                AccumulateGross(phase, context, roundedOverride);
                outcomes.Add(new GlobalPayrollComponentEvaluationOutcome
                {
                    Code = component.Code,
                    Name = component.Name,
                    Category = component.Category,
                    Phase = phase,
                    Amount = roundedOverride,
                    Note = "Employee override applied.",
                });
                continue;
            }

            var (amount, preview, note) = EvaluateAmount(component, context, formulas, warn);
            WriteContext(context, component.Code, amount);
            AccumulateGross(phase, context, amount);

            outcomes.Add(new GlobalPayrollComponentEvaluationOutcome
            {
                Code = component.Code,
                Name = component.Name,
                Category = component.Category,
                Phase = phase,
                Amount = amount,
                FormulaPreview = preview,
                Note = note,
            });
        }

        warnings = warn;
        return outcomes;
    }

    static (decimal Amount, string? Preview, string? Note) EvaluateAmount(
        GlobalPayrollResolvedComponent component,
        IDictionary<string, decimal> context,
        IGlobalPayrollFormulaEvaluatorFacade formulas,
        List<string> warnings)
    {
        var calcType = (component.CalculationType ?? "Fixed").Trim();
        if (string.Equals(calcType, "Formula", StringComparison.OrdinalIgnoreCase)
            || string.Equals(calcType, "DirectInput", StringComparison.OrdinalIgnoreCase)
            || string.Equals(calcType, "Balance", StringComparison.OrdinalIgnoreCase)
            || string.Equals(calcType, "Conditional", StringComparison.OrdinalIgnoreCase)
            || string.Equals(calcType, "CapFloor", StringComparison.OrdinalIgnoreCase)
            || (string.Equals(calcType, "Input", StringComparison.OrdinalIgnoreCase) && component.FormulaAst is not null)
            || ((string.Equals(calcType, "Percent", StringComparison.OrdinalIgnoreCase)
                 || string.Equals(calcType, "Percentage", StringComparison.OrdinalIgnoreCase))
                && component.PercentOfBase is null
                && component.FormulaAst is not null))
        {
            if (component.FormulaAst is null)
            {
                warnings.Add($"{component.Code}: formula AST missing; amount set to 0.");
                return (0m, component.FormulaReference, "Formula AST missing.");
            }

            var result = formulas.Evaluate(
                component.FormulaAst,
                new Dictionary<string, decimal>(context, StringComparer.OrdinalIgnoreCase),
                component.Precision,
                component.Rounding);

            if (!result.Success)
            {
                warnings.Add($"{component.Code}: formula error — {result.Error}");
                return (0m, component.FormulaAst.ToPreview(), result.Error);
            }

            return (result.Value!.Value.AsDecimal(), component.FormulaAst.ToPreview(), null);
        }

        if (string.Equals(calcType, "Percent", StringComparison.OrdinalIgnoreCase)
            || string.Equals(calcType, "Percentage", StringComparison.OrdinalIgnoreCase))
        {
            var baseKey = string.IsNullOrWhiteSpace(component.PercentBase)
                ? "Salary.Base"
                : component.PercentBase.Trim();
            if (!context.TryGetValue(baseKey, out var baseAmount))
            {
                // Common aliases for employee assigned gross/base.
                if (string.Equals(baseKey, "Gross", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(baseKey, "Salary.Gross", StringComparison.OrdinalIgnoreCase))
                    baseAmount = context.TryGetValue("Salary.Base", out var fallback) ? fallback : 0m;
                else if (string.Equals(baseKey, "Base", StringComparison.OrdinalIgnoreCase)
                         || string.Equals(baseKey, "BaseSalary", StringComparison.OrdinalIgnoreCase)
                         || string.Equals(baseKey, "Master", StringComparison.OrdinalIgnoreCase)
                         || string.Equals(baseKey, "Salary.Master", StringComparison.OrdinalIgnoreCase))
                    baseAmount = context.TryGetValue("Salary.Base", out var fallback) ? fallback : 0m;
                else
                    baseAmount = 0m;
            }

            var pct = component.PercentOfBase ?? 0m;
            var amount = GlobalPayrollFormulaEvaluator.Round(
                baseAmount * (pct / 100m), component.Precision, component.Rounding);
            return (amount, $"{pct}% of {baseKey}", null);
        }

        // Fixed / Amount / default
        var fixedAmount = GlobalPayrollFormulaEvaluator.Round(
            component.FixedAmount ?? 0m, component.Precision, component.Rounding);
        return (fixedAmount, null, null);
    }

    static void AccumulateGross(
        GlobalPayrollCalculationPhase phase,
        IDictionary<string, decimal> context,
        decimal amount)
    {
        if (phase != GlobalPayrollCalculationPhase.Earnings) return;
        var running = context.TryGetValue("Salary.Gross", out var g) ? g : 0m;
        running = GlobalPayrollFormulaEvaluator.Round(running + amount, 2, "HalfUp");
        context["Salary.Gross"] = running;
        context["Gross"] = running;
    }

    static void WriteContext(IDictionary<string, decimal> context, string code, decimal amount)
    {
        context[code] = amount;
        context[$"Component.{code}"] = amount;
        // Common aliases for Basic / HRA style formulas
        if (string.Equals(code, "BASIC", StringComparison.OrdinalIgnoreCase)
            || string.Equals(code, "BASIC_SALARY", StringComparison.OrdinalIgnoreCase))
        {
            context["Salary.Basic"] = amount;
            context["Basic"] = amount;
        }

        if (string.Equals(code, "HRA", StringComparison.OrdinalIgnoreCase))
        {
            context["Salary.Hra"] = amount;
            context["Hra"] = amount;
        }

        if (string.Equals(code, "HOUSING", StringComparison.OrdinalIgnoreCase))
        {
            context["Salary.Housing"] = amount;
            context["Housing"] = amount;
        }

        if (string.Equals(code, "TRANSPORT", StringComparison.OrdinalIgnoreCase))
        {
            context["Salary.TransportAllowance"] = amount;
            context["Transport"] = amount;
        }
    }

    static List<GlobalPayrollResolvedComponent> OrderByDependency(
        List<GlobalPayrollResolvedComponent> components,
        List<string> warnings)
    {
        var byCode = components
            .GroupBy(c => c.Code, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var visiting = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var ordered = new List<GlobalPayrollResolvedComponent>();

        void Visit(GlobalPayrollResolvedComponent node)
        {
            if (visited.Contains(node.Code)) return;
            if (!visiting.Add(node.Code))
            {
                warnings.Add($"Circular dependency involving '{node.Code}'.");
                return;
            }

            var astDeps = node.FormulaAst is null
                ? []
                : FormulaAstWalker.CollectVariables(node.FormulaAst)
                    .Where(v => v.StartsWith("Component.", StringComparison.OrdinalIgnoreCase))
                    .Select(v => v["Component.".Length..].Trim())
                    .Where(c => !string.IsNullOrEmpty(c) && !string.Equals(c, node.Code, StringComparison.OrdinalIgnoreCase));

            foreach (var dep in node.DependsOn.Concat(astDeps).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (byCode.TryGetValue(dep, out var parent))
                    Visit(parent);
            }

            visiting.Remove(node.Code);
            visited.Add(node.Code);
            ordered.Add(node);
        }

        foreach (var c in components.OrderBy(c => c.SortOrder).ThenBy(c => c.Code, StringComparer.OrdinalIgnoreCase))
            Visit(c);

        return ordered;
    }
}
