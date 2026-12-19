using Hrms.Models.Payroll.GlobalPayrollHub;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;

/// <summary>
/// Server-side safety &amp; breakdown helper for UAE Variable Earnings formulas:
/// SALES_INCENTIVE (UAE_SALES_INCENTIVE) and VARIABLE_PAY (UAE_VARIABLE_PAY).
/// Enforces non-negative inputs, formal approval guard, duplicate transaction guard,
/// and optional threshold / cap reporting alongside the sandboxed AST evaluator.
/// </summary>
public static class GlobalPayrollUaeVariableEarningsFormula
{
    public static bool IsVariableEarningFormula(
        string? mappedComponentCode,
        string? formulaCode,
        IReadOnlyCollection<string> variables)
    {
        var mapped = (mappedComponentCode ?? string.Empty).Trim().ToUpperInvariant();
        var code = (formulaCode ?? string.Empty).Trim().ToUpperInvariant();
        if (mapped is "SALES_INCENTIVE" or "VARIABLE_PAY") return true;
        if (code is "UAE_SALES_INCENTIVE" or "UAE_VARIABLE_PAY") return true;

        return variables.Any(v =>
            string.Equals(v, "Input.ApprovedSalesAmount", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(v, "Input.ApprovedVariablePay", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(v, "Input.SalesIncentiveApproved", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(v, "Input.VariablePayApproved", StringComparison.OrdinalIgnoreCase));
    }

    public static bool IsSalesIncentive(
        string? mappedComponentCode,
        string? formulaCode,
        IReadOnlyCollection<string> variables)
    {
        var mapped = (mappedComponentCode ?? string.Empty).Trim().ToUpperInvariant();
        var code = (formulaCode ?? string.Empty).Trim().ToUpperInvariant();
        if (mapped == "SALES_INCENTIVE" || code == "UAE_SALES_INCENTIVE") return true;
        return variables.Any(v =>
            string.Equals(v, "Input.ApprovedSalesAmount", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(v, "Config.CommissionRate", StringComparison.OrdinalIgnoreCase));
    }

    public static string? ValidateInputs(IReadOnlyDictionary<string, decimal> inputs)
    {
        string[] nonNegativeKeys =
        [
            "Input.ApprovedSalesAmount",
            "Input.ApprovedVariablePay",
            "Config.CommissionRate",
            "Config.SalesMinimumThreshold",
            "Config.SalesMaxIncentive",
            "Config.VariablePayMaxCap",
        ];

        foreach (var key in nonNegativeKeys)
        {
            if (inputs.TryGetValue(key, out var val) && val < 0m)
                return $"Negative value is not allowed for {key} ({val}).";
        }

        if (inputs.TryGetValue("Config.CommissionRate", out var rate) && rate > 100m)
            return $"Commission rate cannot exceed 100% ({rate}%).";

        return null;
    }

    public static void SeedSafeDefaults(IDictionary<string, decimal> inputs)
    {
        if (!inputs.ContainsKey("Input.SalesIncentiveApproved"))
            inputs["Input.SalesIncentiveApproved"] = 1m;
        if (!inputs.ContainsKey("Input.SalesDuplicateTransactionFlag"))
            inputs["Input.SalesDuplicateTransactionFlag"] = 0m;
        if (!inputs.ContainsKey("Input.VariablePayApproved"))
            inputs["Input.VariablePayApproved"] = 1m;
        if (!inputs.ContainsKey("Input.VariablePayDuplicateFlag"))
            inputs["Input.VariablePayDuplicateFlag"] = 0m;
    }

    public static GlobalPayrollVariableEarningSimulationBreakdownDto ComputeBreakdown(
        IReadOnlyDictionary<string, decimal> inputs,
        decimal evaluatedAmount,
        bool isSalesIncentive,
        string? calculationType = null)
    {
        var componentCode = isSalesIncentive ? "SALES_INCENTIVE" : "VARIABLE_PAY";

        var approvedFlag = isSalesIncentive
            ? inputs.GetValueOrDefault("Input.SalesIncentiveApproved", 1m)
            : inputs.GetValueOrDefault("Input.VariablePayApproved", 1m);

        var duplicateFlag = isSalesIncentive
            ? inputs.GetValueOrDefault("Input.SalesDuplicateTransactionFlag", 0m)
            : inputs.GetValueOrDefault("Input.VariablePayDuplicateFlag", 0m);

        var isApproved = approvedFlag >= 1m;
        var duplicateBlocked = duplicateFlag >= 1m;

        var approvedInputAmount = isSalesIncentive
            ? inputs.GetValueOrDefault("Input.ApprovedSalesAmount", 0m)
            : inputs.GetValueOrDefault("Input.ApprovedVariablePay", 0m);

        var commissionRate = isSalesIncentive
            ? inputs.GetValueOrDefault("Config.CommissionRate", 0m)
            : (decimal?)null;

        var threshold = isSalesIncentive && inputs.TryGetValue("Config.SalesMinimumThreshold", out var t) && t > 0m
            ? t
            : (decimal?)null;

        var cap = isSalesIncentive
            ? (inputs.TryGetValue("Config.SalesMaxIncentive", out var sc) && sc > 0m ? sc : (decimal?)null)
            : (inputs.TryGetValue("Config.VariablePayMaxCap", out var vc) && vc > 0m ? vc : (decimal?)null);

        var finalAmount = Math.Max(0m, evaluatedAmount);
        string validationStatus;
        string notes;

        if (!isApproved)
        {
            finalAmount = 0m;
            validationStatus = "Blocked (Unapproved Transaction)";
            notes = $"{componentCode} requires formal HR/Finance approval before payroll inclusion.";
        }
        else if (duplicateBlocked)
        {
            finalAmount = 0m;
            validationStatus = "Blocked (Duplicate Transaction)";
            notes = $"Duplicate {componentCode} transaction detected for the same source/period — payout blocked.";
        }
        else
        {
            if (cap.HasValue && finalAmount > cap.Value)
                finalAmount = cap.Value;

            finalAmount = Math.Round(finalAmount, 2, MidpointRounding.AwayFromZero);
            validationStatus = "Approved & Validated";
            notes = isSalesIncentive
                ? $"Variable Earning ({calculationType ?? "Commission"}): increases Gross Pay by AED {finalAmount:N2}."
                : $"Variable Earning ({calculationType ?? "DirectInput"}): increases Gross Pay by AED {finalAmount:N2}.";
        }

        return new GlobalPayrollVariableEarningSimulationBreakdownDto(
            ComponentCode: componentCode,
            CalculationType: calculationType ?? (isSalesIncentive ? "Commission" : "DirectInput"),
            ApprovedInputAmount: Math.Round(approvedInputAmount, 2, MidpointRounding.AwayFromZero),
            CommissionRatePercent: commissionRate,
            MinimumThreshold: threshold,
            MaximumCap: cap,
            CalculatedAmount: finalAmount,
            IsApproved: isApproved,
            DuplicateBlocked: duplicateBlocked,
            IncreasesGrossPay: true,
            ValidationStatus: validationStatus,
            Notes: notes);
    }
}
