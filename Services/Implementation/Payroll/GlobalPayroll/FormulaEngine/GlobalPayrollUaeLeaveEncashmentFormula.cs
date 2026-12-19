#nullable enable
using Hrms.Models.Payroll.GlobalPayrollHub;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;

/// <summary>
/// UAE Termination Leave Encashment calculation helper &amp; sandboxed AST builder:
/// Daily Basic Wage = Salary.Basic / Config.LeaveWageDivisor (default 30)
/// Final Eligible Days = MaxDaysEnabled ? Min(Input.EligibleUnusedLeaveDays, Config.MaxEncashableDays) : Input.EligibleUnusedLeaveDays
/// Leave Encashment = Daily Basic Wage × Final Eligible Days
/// Final Payout = MaxPayoutEnabled ? Min(Leave Encashment, Config.LeaveEncashmentMaxPayout) : Leave Encashment
/// Categorized strictly as an Additional Earning — never treated as an employee deduction.
/// </summary>
public static class GlobalPayrollUaeLeaveEncashmentFormula
{
    public const string FormulaCode = "UAE_LEAVE_ENCASHMENT";
    public const string ComponentCode = "LEAVE_ENCASHMENT";
    public const decimal DefaultDivisor = 30m;

    public const string BasicSalaryVar = "Salary.Basic";
    public const string EligibleLeaveDaysVar = "Input.EligibleUnusedLeaveDays";
    public const string LegacyLeaveDaysVar = "Leave.EncashDays";
    public const string WageDivisorVar = "Config.LeaveWageDivisor";
    public const string MaxEncashableDaysVar = "Config.MaxEncashableDays";
    public const string MaxPayoutAmountVar = "Config.LeaveEncashmentMaxPayout";
    public const string DuplicateFlagVar = "Input.LeaveEncashmentDuplicateFlag";

    public static bool IsLeaveEncashmentFormula(
        string? mappedComponentCode,
        string? formulaCode,
        IReadOnlyCollection<string> variables)
    {
        var mapped = (mappedComponentCode ?? string.Empty).Trim().ToUpperInvariant();
        var code = (formulaCode ?? string.Empty).Trim().ToUpperInvariant();
        if (mapped is "LEAVE_ENCASHMENT" or "LEAVE_ENCASH") return true;
        if (code is "UAE_LEAVE_ENCASHMENT" or "AE_LEAVE_ENCASH") return true;

        return variables.Any(v =>
            string.Equals(v, EligibleLeaveDaysVar, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(v, WageDivisorVar, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(v, LegacyLeaveDaysVar, StringComparison.OrdinalIgnoreCase));
    }

    public static string? ValidateInputs(IReadOnlyDictionary<string, decimal> inputs)
    {
        if (inputs.TryGetValue(BasicSalaryVar, out var basic) && basic < 0m)
            return "Basic Salary cannot be negative.";

        if (inputs.TryGetValue(EligibleLeaveDaysVar, out var days) && days < 0m)
            return "Approved Eligible Unused Leave Days cannot be negative.";

        if (inputs.TryGetValue(LegacyLeaveDaysVar, out var legacyDays) && legacyDays < 0m)
            return "Leave encashment days cannot be negative.";

        if (inputs.TryGetValue(WageDivisorVar, out var divisor) && divisor <= 0m)
            return "Daily Wage Divisor must be greater than zero.";

        if (inputs.TryGetValue(MaxEncashableDaysVar, out var maxDays) && maxDays < 0m)
            return "Maximum Encashable Days cannot be negative.";

        if (inputs.TryGetValue(MaxPayoutAmountVar, out var maxPayout) && maxPayout < 0m)
            return "Maximum Payout Amount cannot be negative.";

        return null;
    }

    public static void SeedSafeDefaults(IDictionary<string, decimal> inputs)
    {
        if (!inputs.ContainsKey(WageDivisorVar) || inputs[WageDivisorVar] <= 0m)
            inputs[WageDivisorVar] = DefaultDivisor;

        if (!inputs.ContainsKey(EligibleLeaveDaysVar))
        {
            inputs[EligibleLeaveDaysVar] = inputs.TryGetValue(LegacyLeaveDaysVar, out var legacy) && legacy > 0m
                ? legacy
                : 0m;
        }
        if (!inputs.ContainsKey(LegacyLeaveDaysVar))
            inputs[LegacyLeaveDaysVar] = inputs[EligibleLeaveDaysVar];

        if (!inputs.ContainsKey(DuplicateFlagVar))
            inputs[DuplicateFlagVar] = 0m;
    }

    public static FormulaNode BuildLeaveEncashmentAst(
        decimal? divisorOverride = null,
        bool maxDaysEnabled = false,
        bool maxPayoutEnabled = false)
    {
        FormulaNode divisorNode = divisorOverride is > 0m
            ? FormulaAstFactory.Number(divisorOverride.Value)
            : FormulaAstFactory.Var(WageDivisorVar);

        FormulaNode daysNode = maxDaysEnabled
            ? FormulaAstFactory.Call("Min", FormulaAstFactory.Var(EligibleLeaveDaysVar), FormulaAstFactory.Var(MaxEncashableDaysVar))
            : FormulaAstFactory.Var(EligibleLeaveDaysVar);

        FormulaNode dailyWage = FormulaAstFactory.Binary("/", FormulaAstFactory.Var(BasicSalaryVar), divisorNode);
        FormulaNode payout = FormulaAstFactory.Binary("*", dailyWage, daysNode);

        if (maxPayoutEnabled)
        {
            payout = FormulaAstFactory.Call("Min", payout, FormulaAstFactory.Var(MaxPayoutAmountVar));
        }

        return FormulaAstFactory.If(
            FormulaAstFactory.Binary(">", FormulaAstFactory.Var(EligibleLeaveDaysVar), FormulaAstFactory.Number(0m)),
            payout,
            FormulaAstFactory.Number(0m));
    }

    public static GlobalPayrollLeaveEncashmentSimulationBreakdownDto ComputeBreakdown(
        IReadOnlyDictionary<string, decimal> inputs,
        decimal? astEvaluatedPayout = null,
        int precision = 2,
        string rounding = "HalfUp")
    {
        var basic = inputs.TryGetValue(BasicSalaryVar, out var b) ? Math.Max(0m, b) : 0m;
        var divisor = inputs.TryGetValue(WageDivisorVar, out var d) && d > 0m ? d : DefaultDivisor;
        var approvedDays = inputs.TryGetValue(EligibleLeaveDaysVar, out var ld)
            ? Math.Max(0m, ld)
            : (inputs.TryGetValue(LegacyLeaveDaysVar, out var lld) ? Math.Max(0m, lld) : 0m);

        var maxDaysEnabled = inputs.TryGetValue(MaxEncashableDaysVar, out var md) && md > 0m;
        decimal? maxDaysVal = maxDaysEnabled ? md : null;
        var maxPayoutEnabled = inputs.TryGetValue(MaxPayoutAmountVar, out var mp) && mp > 0m;
        decimal? maxPayoutVal = maxPayoutEnabled ? mp : null;

        var duplicateBlocked = inputs.TryGetValue(DuplicateFlagVar, out var dup) && dup >= 1m;

        var dailyBasicWage = ApplyRounding(basic / divisor, rounding, precision);
        var finalEligibleDays = approvedDays <= 0m
            ? 0m
            : (maxDaysEnabled && maxDaysVal.HasValue ? Math.Min(approvedDays, maxDaysVal.Value) : approvedDays);

        var rawPayout = finalEligibleDays <= 0m ? 0m : (basic / divisor) * finalEligibleDays;
        var calculatedPayout = ApplyRounding(Math.Max(0m, rawPayout), rounding, precision);

        decimal uncappedOrCapped = calculatedPayout;
        var payoutCapApplied = false;
        if (maxPayoutEnabled && maxPayoutVal.HasValue && calculatedPayout > maxPayoutVal.Value)
        {
            uncappedOrCapped = ApplyRounding(maxPayoutVal.Value, rounding, precision);
            payoutCapApplied = true;
        }

        var finalPayout = duplicateBlocked
            ? 0m
            : (astEvaluatedPayout is not null && !maxPayoutEnabled && !maxDaysEnabled
                ? ApplyRounding(Math.Max(0m, astEvaluatedPayout.Value), rounding, precision)
                : uncappedOrCapped);

        var daysCapApplied = maxDaysEnabled && maxDaysVal.HasValue && approvedDays > maxDaysVal.Value;

        var step1 = $"AED {basic:N2} / {divisor:0.##} = AED {dailyBasicWage:N2}";
        var step2 = daysCapApplied
            ? $"Min({approvedDays:0.##}, {maxDaysVal:0.##}) = {finalEligibleDays:0.##} days (Max days cap applied)"
            : $"{finalEligibleDays:0.##} days";
        var step3 = duplicateBlocked
            ? "AED 0.00 (Duplicate encashment prevented for this settlement period)"
            : payoutCapApplied
                ? $"Min(AED {dailyBasicWage:N2} × {finalEligibleDays:0.##}, AED {maxPayoutVal:N2}) = AED {finalPayout:N2}"
                : $"AED {dailyBasicWage:N2} × {finalEligibleDays:0.##} = AED {finalPayout:N2}";

        string explanation;
        if (duplicateBlocked)
        {
            explanation = "Duplicate termination leave encashment blocked — employee already has an encashment in this payroll run.";
        }
        else if (approvedDays <= 0m)
        {
            explanation = "Approved eligible unused leave days = 0; termination leave encashment payout is AED 0.00.";
        }
        else
        {
            var caps = new List<string>();
            if (daysCapApplied) caps.Add($"max encashable days limit ({maxDaysVal:0.##} days)");
            if (payoutCapApplied) caps.Add($"max payout cap (AED {maxPayoutVal:N2})");
            var capNote = caps.Count > 0 ? $" Applied: {string.Join(" and ", caps)}." : " No cap applied.";
            explanation =
                $"Termination leave encashment calculated on Basic Salary (AED {basic:N2} / {divisor:0.##} = AED {dailyBasicWage:N2}/day) × {finalEligibleDays:0.##} eligible days = AED {finalPayout:N2}.{capNote}";
        }

        return new GlobalPayrollLeaveEncashmentSimulationBreakdownDto(
            EncashmentScenario: "Termination",
            WageBasis: "Basic Salary",
            BasicSalary: basic,
            Divisor: divisor,
            DailyBasicWage: dailyBasicWage,
            ApprovedEligibleLeaveDays: approvedDays,
            MaxEncashableDaysEnabled: maxDaysEnabled,
            MaxEncashableDays: maxDaysVal,
            FinalEligibleDays: finalEligibleDays,
            MaxPayoutEnabled: maxPayoutEnabled,
            MaxPayoutAmount: maxPayoutVal,
            CalculatedPayout: calculatedPayout,
            FinalPayout: finalPayout,
            DaysCapApplied: daysCapApplied,
            PayoutCapApplied: payoutCapApplied,
            DuplicateBlocked: duplicateBlocked,
            Step1Formula: step1,
            Step2Formula: step2,
            Step3Formula: step3,
            Explanation: explanation);
    }

    static decimal ApplyRounding(decimal value, string roundingMethod, int precision)
    {
        var p = Math.Clamp(precision, 0, 4);
        var factor = (decimal)Math.Pow(10, p);
        return (roundingMethod ?? "HalfUp").Trim().ToUpperInvariant() switch
        {
            "CEIL" or "CEILING" or "UP" => Math.Ceiling(value * factor) / factor,
            "FLOOR" or "DOWN" => Math.Floor(value * factor) / factor,
            "NONE" => value,
            _ => decimal.Round(value, p, MidpointRounding.AwayFromZero),
        };
    }
}
