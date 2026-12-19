#nullable enable
using Hrms.Models.Payroll.GlobalPayrollHub;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;

/// <summary>
/// Configuration-driven UAE Damage Recovery employee deduction helper for
/// Global Payroll Formula Builder Test Run and safety enforcement.
/// Supports configurable Daily Wage (Wage Base / Payroll Divisor) x Maximum Recovery Days (default 5),
/// optional Monthly Recovery Cap, outstanding balance tracking, approval enforcement, and duplicate prevention.
/// </summary>
public static class GlobalPayrollUaeDamageRecoveryFormula
{
    public const string DefaultComponentCode = "DAMAGE_RECOVERY";
    public const string DefaultFormulaCode = "UAE_DAMAGE_RECOVERY";

    public const string VarApprovedRecovery = "Input.ApprovedDamageRecovery";
    public const string VarLegacyApprovedRecovery = "Input.ApprovedRecovery";
    public const string VarMonthlyDamageLimit = "Config.MonthlyDamageLimit";
    public const string VarOutstandingBalance = "Input.DamageOutstandingBalance";
    public const string VarRecoveryApproved = "Input.DamageRecoveryApproved";
    public const string VarDuplicateFlag = "Input.DamageDuplicateRecoveryFlag";

    public const string VarPayrollDivisor = "Config.PayrollDivisor";
    public const string VarMaximumRecoveryDays = "Config.MaximumRecoveryDays";
    public const string VarApplyMaxWageLimit = "Config.ApplyMaxWageLimit";
    public const string VarApplyMonthlyCap = "Config.ApplyMonthlyDamageCap";
    public const string VarSalaryBasic = "Salary.Basic";
    public const string VarSalaryGross = "Salary.Gross";
    public const string VarSalarySelected = "Salary.SelectedComponents";

    public static bool IsDamageRecoveryFormula(string? mappedCode, string? formulaCode, IEnumerable<string>? vars)
    {
        var mc = (mappedCode ?? string.Empty).Trim();
        var fc = (formulaCode ?? string.Empty).Trim();
        if (mc.Contains("DAMAGE_RECOVERY", StringComparison.OrdinalIgnoreCase)
            || fc.Contains("DAMAGE_RECOVERY", StringComparison.OrdinalIgnoreCase))
            return true;

        if (vars is null) return false;
        return vars.Any(v =>
            string.Equals(v, VarApprovedRecovery, StringComparison.OrdinalIgnoreCase)
            || string.Equals(v, VarLegacyApprovedRecovery, StringComparison.OrdinalIgnoreCase)
            || string.Equals(v, VarMonthlyDamageLimit, StringComparison.OrdinalIgnoreCase)
            || string.Equals(v, VarOutstandingBalance, StringComparison.OrdinalIgnoreCase)
            || string.Equals(v, VarMaximumRecoveryDays, StringComparison.OrdinalIgnoreCase));
    }

    public static string? ValidateInputs(IReadOnlyDictionary<string, decimal> inputs)
    {
        if (inputs.TryGetValue(VarApprovedRecovery, out var approved) && approved < 0m)
            return "Approved damage recovery amount cannot be negative.";
        if (inputs.TryGetValue(VarLegacyApprovedRecovery, out var legacy) && legacy < 0m)
            return "Approved damage recovery amount cannot be negative.";
        if (inputs.TryGetValue(VarOutstandingBalance, out var bal) && bal < 0m)
            return "Outstanding recovery balance cannot be negative.";
        if (inputs.TryGetValue(VarMonthlyDamageLimit, out var lim) && lim < 0m)
            return "Maximum deduction per period cannot be negative.";
        if (inputs.TryGetValue(VarPayrollDivisor, out var div) && div <= 0m)
            return "Payroll divisor must be greater than zero.";
        if (inputs.TryGetValue(VarMaximumRecoveryDays, out var maxDays) && maxDays <= 0m)
            return "Maximum recovery days must be greater than zero.";
        return null;
    }

    public static void SeedSafeDefaults(IDictionary<string, decimal> evalInputs)
    {
        // Alias Input.ApprovedRecovery <-> Input.ApprovedDamageRecovery
        var hasApproved = evalInputs.TryGetValue(VarApprovedRecovery, out var approved);
        var hasLegacy = evalInputs.TryGetValue(VarLegacyApprovedRecovery, out var legacy);
        if (!hasApproved && hasLegacy)
        {
            approved = legacy;
            evalInputs[VarApprovedRecovery] = approved;
        }
        else if (hasApproved && !hasLegacy)
        {
            evalInputs[VarLegacyApprovedRecovery] = approved;
        }
        else if (!hasApproved)
        {
            approved = 0m;
            evalInputs[VarApprovedRecovery] = 0m;
            evalInputs[VarLegacyApprovedRecovery] = 0m;
        }

        if (!evalInputs.ContainsKey(VarOutstandingBalance))
            evalInputs[VarOutstandingBalance] = approved;

        if (!evalInputs.ContainsKey(VarRecoveryApproved))
            evalInputs[VarRecoveryApproved] = 1m;

        if (!evalInputs.ContainsKey(VarDuplicateFlag))
            evalInputs[VarDuplicateFlag] = 0m;

        if (!evalInputs.ContainsKey(VarPayrollDivisor))
            evalInputs[VarPayrollDivisor] = 30m;

        if (!evalInputs.ContainsKey(VarMaximumRecoveryDays))
            evalInputs[VarMaximumRecoveryDays] = 5m;

        if (!evalInputs.ContainsKey(VarApplyMaxWageLimit))
            evalInputs[VarApplyMaxWageLimit] = 1m;

        if (!evalInputs.ContainsKey(VarApplyMonthlyCap))
            evalInputs[VarApplyMonthlyCap] = 0m;

        if (!evalInputs.ContainsKey(VarMonthlyDamageLimit))
            evalInputs[VarMonthlyDamageLimit] = 0m;
    }

    public static GlobalPayrollDamageRecoverySimulationBreakdownDto ComputeBreakdown(
        IReadOnlyDictionary<string, decimal> inputs,
        decimal? astEvaluatedResult,
        string calculationMethod = "DailyWageLimit")
    {
        var approvedAmount = inputs.TryGetValue(VarApprovedRecovery, out var app) ? Math.Max(0m, app) : 0m;
        var outstanding = inputs.TryGetValue(VarOutstandingBalance, out var bal) ? Math.Max(0m, bal) : approvedAmount;
        var maxLimit = inputs.TryGetValue(VarMonthlyDamageLimit, out var lim) ? Math.Max(0m, lim) : 0m;
        var isApproved = !inputs.TryGetValue(VarRecoveryApproved, out var appFlag) || appFlag > 0m;
        var duplicateBlocked = inputs.TryGetValue(VarDuplicateFlag, out var dupFlag) && dupFlag > 0m;

        var divisor = inputs.TryGetValue(VarPayrollDivisor, out var d) && d > 0m ? d : 30m;
        var maxRecoveryDays = inputs.TryGetValue(VarMaximumRecoveryDays, out var md) && md > 0m ? md : 5m;
        var applyMaxWageLimit = !inputs.TryGetValue(VarApplyMaxWageLimit, out var awl) || awl > 0m;
        var applyMonthlyCap = inputs.TryGetValue(VarApplyMonthlyCap, out var amc) && amc > 0m;

        // Resolve selected wage base from supplied inputs
        string wageBase = VarSalaryBasic;
        decimal wageBaseAmount = 0m;
        if (inputs.TryGetValue(VarSalarySelected, out var selVal) && selVal > 0m)
        {
            wageBase = VarSalarySelected;
            wageBaseAmount = selVal;
        }
        else if (inputs.TryGetValue(VarSalaryGross, out var grossVal) && grossVal > 0m
                 && (!inputs.TryGetValue(VarSalaryBasic, out var bCheck) || bCheck <= 0m))
        {
            wageBase = VarSalaryGross;
            wageBaseAmount = grossVal;
        }
        else if (inputs.TryGetValue(VarSalaryBasic, out var basicVal) && basicVal > 0m)
        {
            wageBase = VarSalaryBasic;
            wageBaseAmount = basicVal;
        }

        var dailyWage = wageBaseAmount > 0m ? Math.Round(wageBaseAmount / divisor, 4, MidpointRounding.AwayFromZero) : 0m;
        var maxRecoveryAmount = wageBaseAmount > 0m ? Round2((wageBaseAmount / divisor) * maxRecoveryDays) : 0m;

        bool wageLimitApplied = false;
        bool monthlyCapApplied = false;
        decimal deduction;

        if (!isApproved || duplicateBlocked)
        {
            deduction = 0m;
        }
        else
        {
            var baseAmt = astEvaluatedResult.HasValue
                ? Math.Max(0m, astEvaluatedResult.Value)
                : approvedAmount;

            // Never exceed approved damage amount
            if (approvedAmount > 0m && baseAmt > approvedAmount)
                baseAmt = approvedAmount;

            // Enforce Daily Wage x Maximum Recovery Days limit when enabled and wage base > 0
            if (applyMaxWageLimit && wageBaseAmount > 0m)
            {
                if (approvedAmount > maxRecoveryAmount)
                    wageLimitApplied = true;
                if (baseAmt > maxRecoveryAmount)
                {
                    baseAmt = maxRecoveryAmount;
                    wageLimitApplied = true;
                }
            }

            // Enforce optional Monthly Recovery Cap (or legacy Config.MonthlyDamageLimit when wage base not supplied)
            var enforceMonthlyLimit = maxLimit > 0m && (applyMonthlyCap || wageBaseAmount <= 0m);
            if (enforceMonthlyLimit && baseAmt > maxLimit)
            {
                baseAmt = maxLimit;
                monthlyCapApplied = true;
            }

            // Never exceed outstanding balance when tracked
            if (outstanding > 0m && baseAmt > outstanding)
                baseAmt = outstanding;

            deduction = Round2(baseAmt);
        }

        var remaining = outstanding > 0m
            ? Round2(Math.Max(0m, outstanding - deduction))
            : 0m;

        string notes;
        if (duplicateBlocked)
        {
            notes = "Duplicate recovery prevented for this incident / payroll period (AED 0.00 deducted).";
        }
        else if (!isApproved)
        {
            notes = "Recovery skipped — damage recovery transaction is not formally approved (AED 0.00 deducted).";
        }
        else if (deduction == 0m)
        {
            notes = "No damage recovery deduction for this period (AED 0.00).";
        }
        else if (wageBaseAmount > 0m && applyMaxWageLimit)
        {
            var capNote = monthlyCapApplied
                ? $" Optional monthly cap (AED {maxLimit:N2}) further capped recovery."
                : wageLimitApplied
                    ? $" Capped at {maxRecoveryDays:0.##}-day maximum recovery (AED {maxRecoveryAmount:N2})."
                    : " Within configured maximum recovery limit.";
            notes = $"Daily Wage = AED {wageBaseAmount:N2} / {divisor:0.##} = AED {Round2(dailyWage):N2}; Max Recovery = AED {Round2(dailyWage):N2} × {maxRecoveryDays:0.##} = AED {maxRecoveryAmount:N2}; Final Recovery = AED {deduction:N2}.{capNote} Remaining balance: AED {remaining:N2}.";
        }
        else if (maxLimit > 0m && approvedAmount > maxLimit)
        {
            notes = $"Deduction capped at configured monthly limit (AED {maxLimit:N2}). Remaining balance: AED {remaining:N2}. Employee Deduction — reduces Net Pay.";
        }
        else
        {
            notes = $"Employee Deduction of AED {deduction:N2} reduces Net Pay. Remaining balance: AED {remaining:N2}.";
        }

        return new GlobalPayrollDamageRecoverySimulationBreakdownDto(
            CalculationMethod: calculationMethod,
            InputRecoveryAmount: Round2(approvedAmount),
            ApprovedRecoveryAmount: isApproved ? Round2(approvedAmount) : 0m,
            OutstandingBalance: Round2(outstanding),
            MaxDeductionPerPeriod: maxLimit > 0m ? Round2(maxLimit) : null,
            CalculatedDeduction: deduction,
            RemainingBalance: remaining,
            IsApproved: isApproved,
            DuplicateBlocked: duplicateBlocked,
            ReducesNetPay: true,
            NetPayImpact: -deduction,
            Notes: notes,
            WageBase: wageBase,
            WageBaseAmount: Round2(wageBaseAmount),
            PayrollDivisor: divisor,
            DailyWage: Round2(dailyWage),
            MaximumRecoveryDays: maxRecoveryDays,
            MaximumRecoveryAmount: maxRecoveryAmount,
            ApplyMaxWageLimit: applyMaxWageLimit,
            ApplyMonthlyCap: applyMonthlyCap,
            MonthlyCapAmount: applyMonthlyCap && maxLimit > 0m ? Round2(maxLimit) : null,
            WageLimitApplied: wageLimitApplied,
            MonthlyCapApplied: monthlyCapApplied);
    }

    private static decimal Round2(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
