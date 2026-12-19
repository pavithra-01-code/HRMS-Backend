#nullable enable
using System.Text.Json;
using Hrms.Models.Payroll.GlobalPayrollHub;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;

/// <summary>
/// Configuration-driven UAE End of Service Benefit (EOSB / Gratuity) helper for
/// Global Payroll Formula Builder Test Run and runtime calculation context seeding.
/// Employer liability only — never treated as an employee deduction or net-pay reduction.
/// </summary>
public static class GlobalPayrollUaeEosbFormula
{
    public const string DefaultRuleCode = "UAE-EOSB";
    public const string DefaultFormulaCode = "UAE_EOSB";

    // Supported Config.EOSB.* formula variables
    public const string VarMinEligibleServiceYears = "Config.EOSB.MinEligibleServiceYears";
    public const string VarServiceThresholdYears = "Config.EOSB.ServiceThresholdYears";
    public const string VarFirstPeriodDaysPerYear = "Config.EOSB.FirstPeriodDaysPerYear";
    public const string VarSubsequentPeriodDaysPerYear = "Config.EOSB.SubsequentPeriodDaysPerYear";
    public const string VarDayDivisor = "Config.EOSB.DayDivisor";
    public const string VarMaxCapMonths = "Config.EOSB.MaxCapMonths";
    public const string VarMaxCapAmount = "Config.EOSB.MaxCapAmount";
    public const string VarProratePartialYear = "Config.EOSB.ProratePartialYear";

    public const string VarServiceYearsInput = "Employee.ServiceYears";
    public const string VarServiceMonthsInput = "Employee.ServiceMonths";
    public const string VarEligibleServiceYears = "Employee.EligibleServiceYears";
    public const string VarEligibleFlag = "Input.EosbEligibleFlag";
    public const string VarDuplicateFlag = "Input.EosbDuplicateFlag";

    public sealed record EosbServiceTier(
        decimal FromYears,
        decimal? ToYears,
        decimal DaysPerYear,
        string Description);

    public sealed record EosbConfiguration(
        string Scheme = "STANDARD_GRATUITY",
        string CalculationMethod = "UAE_LABOUR_LAW_STANDARD",
        string ServiceBasis = "EligibleServiceYears",
        string EligibleSalaryBase = "Salary.Basic",
        decimal MinEligibleServiceYears = 1m,
        decimal ServiceThresholdYears = 5m,
        decimal FirstPeriodDaysPerYear = 21m,
        decimal SubsequentPeriodDaysPerYear = 30m,
        decimal DayDivisor = 30m,
        decimal MaxCapMonths = 24m,
        decimal? MaxCapAmount = null,
        bool ProratePartialYear = true,
        bool ExcludeUnpaidAbsence = true,
        bool SupportsAlternativeSavingsScheme = true,
        IReadOnlyList<EosbServiceTier>? ServiceTiers = null);

    public static bool IsEosbRule(string? mappedCode, string? ruleType)
    {
        var code = (mappedCode ?? string.Empty).Trim();
        var rt = (ruleType ?? string.Empty).Trim();
        return code.Contains("EOSB", StringComparison.OrdinalIgnoreCase)
            || code.Contains("GRATUITY", StringComparison.OrdinalIgnoreCase)
            || rt.Equals("EOSB_GRATUITY", StringComparison.OrdinalIgnoreCase);
    }

    public static EosbConfiguration ParseConfiguration(string? ratesJson)
    {
        var cfg = new EosbConfiguration();
        if (string.IsNullOrWhiteSpace(ratesJson))
            return cfg;

        try
        {
            using var doc = JsonDocument.Parse(ratesJson);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return cfg;

            string GetStr(string name, string fallback) =>
                root.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(el.GetString())
                    ? el.GetString()!.Trim()
                    : fallback;

            decimal GetDec(string name, decimal fallback)
            {
                if (!root.TryGetProperty(name, out var el)) return fallback;
                if (el.ValueKind == JsonValueKind.Number && el.TryGetDecimal(out var d)) return d;
                if (el.ValueKind == JsonValueKind.String && decimal.TryParse(el.GetString(), out var ds)) return ds;
                return fallback;
            }

            decimal? GetOptDec(string name)
            {
                if (!root.TryGetProperty(name, out var el) || el.ValueKind == JsonValueKind.Null) return null;
                if (el.ValueKind == JsonValueKind.Number && el.TryGetDecimal(out var d) && d > 0m) return d;
                if (el.ValueKind == JsonValueKind.String && decimal.TryParse(el.GetString(), out var ds) && ds > 0m) return ds;
                return null;
            }

            bool GetBool(string name, bool fallback)
            {
                if (!root.TryGetProperty(name, out var el)) return fallback;
                if (el.ValueKind == JsonValueKind.True) return true;
                if (el.ValueKind == JsonValueKind.False) return false;
                return fallback;
            }

            var scheme = GetStr("scheme", cfg.Scheme);
            var calcMethod = GetStr("calculationMethod", cfg.CalculationMethod);
            var serviceBasis = GetStr("serviceBasis", cfg.ServiceBasis);
            var salaryBase = GetStr("eligibleSalaryBase", cfg.EligibleSalaryBase);

            List<EosbServiceTier>? parsedTiers = null;
            if (root.TryGetProperty("serviceTiers", out var tiersEl) && tiersEl.ValueKind == JsonValueKind.Array)
            {
                parsedTiers = new List<EosbServiceTier>();
                foreach (var tEl in tiersEl.EnumerateArray())
                {
                    if (tEl.ValueKind != JsonValueKind.Object) continue;
                    var fromY = tEl.TryGetProperty("fromYears", out var f) && f.TryGetDecimal(out var fv) ? Math.Max(0m, fv) : 0m;
                    decimal? toY = null;
                    if (tEl.TryGetProperty("toYears", out var te) && te.ValueKind == JsonValueKind.Number && te.TryGetDecimal(out var tv) && tv > 0m)
                        toY = tv;
                    var daysY = tEl.TryGetProperty("daysPerYear", out var d) && d.TryGetDecimal(out var dv) ? Math.Max(0m, dv) : 21m;
                    var desc = tEl.TryGetProperty("description", out var ds) && ds.ValueKind == JsonValueKind.String
                        ? ds.GetString() ?? ""
                        : "";
                    parsedTiers.Add(new EosbServiceTier(fromY, toY, daysY, desc));
                }
                if (parsedTiers.Count == 0) parsedTiers = null;
            }

            return new EosbConfiguration(
                Scheme: scheme,
                CalculationMethod: calcMethod,
                ServiceBasis: serviceBasis,
                EligibleSalaryBase: salaryBase,
                MinEligibleServiceYears: Math.Max(0m, GetDec("minEligibleServiceYears", cfg.MinEligibleServiceYears)),
                ServiceThresholdYears: Math.Max(1m, GetDec("serviceThresholdYears", cfg.ServiceThresholdYears)),
                FirstPeriodDaysPerYear: Math.Max(0m, GetDec("firstFiveYearsDaysPerYear", cfg.FirstPeriodDaysPerYear)),
                SubsequentPeriodDaysPerYear: Math.Max(0m, GetDec("additionalYearsDaysPerYear", cfg.SubsequentPeriodDaysPerYear)),
                DayDivisor: Math.Max(1m, GetDec("dayDivisor", cfg.DayDivisor)),
                MaxCapMonths: Math.Max(0m, GetDec("maxCapMonths", cfg.MaxCapMonths)),
                MaxCapAmount: GetOptDec("maxCapAmount"),
                ProratePartialYear: GetBool("proratePartialYear", cfg.ProratePartialYear),
                ExcludeUnpaidAbsence: GetBool("excludeUnpaidAbsence", cfg.ExcludeUnpaidAbsence),
                SupportsAlternativeSavingsScheme: GetBool("supportsAlternativeSavingsScheme", cfg.SupportsAlternativeSavingsScheme),
                ServiceTiers: parsedTiers);
        }
        catch
        {
            return cfg;
        }
    }

    /// <summary>
    /// Seeds Config.EOSB.* variables into the formula evaluation context from the active
    /// UAE-EOSB statutory rule without overwriting explicit caller overrides (e.g., draft preview).
    /// </summary>
    public static void SeedConfigContext(
        IDictionary<string, decimal> context,
        EosbConfiguration cfg,
        bool overwriteExisting = false)
    {
        void Set(string key, decimal val)
        {
            if (overwriteExisting || !context.ContainsKey(key))
                context[key] = val;
        }

        Set(VarMinEligibleServiceYears, cfg.MinEligibleServiceYears);
        Set(VarServiceThresholdYears, cfg.ServiceThresholdYears);
        Set(VarFirstPeriodDaysPerYear, cfg.FirstPeriodDaysPerYear);
        Set(VarSubsequentPeriodDaysPerYear, cfg.SubsequentPeriodDaysPerYear);
        Set(VarDayDivisor, cfg.DayDivisor);
        Set(VarMaxCapMonths, cfg.MaxCapMonths);
        Set(VarMaxCapAmount, cfg.MaxCapAmount ?? 0m);
        Set(VarProratePartialYear, cfg.ProratePartialYear ? 1m : 0m);
        Set(VarEligibleFlag, 1m);
        Set(VarDuplicateFlag, 0m);
    }

    /// <summary>
    /// Resolves effective EOSB configuration by combining stored statutory rule defaults
    /// with any draft Config.EOSB.* overrides provided in Test Run inputs.
    /// </summary>
    public static EosbConfiguration ResolveEffectiveConfig(
        EosbConfiguration baseConfig,
        IReadOnlyDictionary<string, decimal> inputs)
    {
        decimal Read(string key, decimal fallback) =>
            inputs.TryGetValue(key, out var v) ? v : fallback;

        var capAmt = inputs.TryGetValue(VarMaxCapAmount, out var ca) && ca > 0m
            ? ca
            : baseConfig.MaxCapAmount;

        var prorate = inputs.TryGetValue(VarProratePartialYear, out var pr)
            ? pr > 0m
            : baseConfig.ProratePartialYear;

        return baseConfig with
        {
            MinEligibleServiceYears = Math.Max(0m, Read(VarMinEligibleServiceYears, baseConfig.MinEligibleServiceYears)),
            ServiceThresholdYears = Math.Max(1m, Read(VarServiceThresholdYears, baseConfig.ServiceThresholdYears)),
            FirstPeriodDaysPerYear = Math.Max(0m, Read(VarFirstPeriodDaysPerYear, baseConfig.FirstPeriodDaysPerYear)),
            SubsequentPeriodDaysPerYear = Math.Max(0m, Read(VarSubsequentPeriodDaysPerYear, baseConfig.SubsequentPeriodDaysPerYear)),
            DayDivisor = Math.Max(1m, Read(VarDayDivisor, baseConfig.DayDivisor)),
            MaxCapMonths = Math.Max(0m, Read(VarMaxCapMonths, baseConfig.MaxCapMonths)),
            MaxCapAmount = capAmt,
            ProratePartialYear = prorate,
        };
    }

    /// <summary>
    /// Computes unrounded eligible service years from Test Run inputs:
    /// prefers Employee.ServiceYears + Employee.ServiceMonths/12 if supplied,
    /// else Employee.EligibleServiceYears, else (Employee.ServiceDays - UnpaidAbsenceDays)/365.
    /// Applies CompletedYears truncation only when proratePartialYear is explicitly disabled.
    /// </summary>
    public static decimal ResolveEligibleServiceYears(
        IDictionary<string, decimal> inputs,
        EosbConfiguration cfg)
    {
        decimal rawYears;
        var hasYearsMonths = inputs.ContainsKey(VarServiceYearsInput) || inputs.ContainsKey(VarServiceMonthsInput);
        if (hasYearsMonths)
        {
            var yrs = inputs.TryGetValue(VarServiceYearsInput, out var y) ? Math.Max(0m, y) : 0m;
            var mos = inputs.TryGetValue(VarServiceMonthsInput, out var m) ? Math.Max(0m, m) : 0m;
            rawYears = yrs + (mos / 12m);
        }
        else if (inputs.TryGetValue(VarEligibleServiceYears, out var direct))
        {
            rawYears = Math.Max(0m, direct);
        }
        else if (inputs.TryGetValue("Input.EligibleServiceYears", out var legacyDirect))
        {
            rawYears = Math.Max(0m, legacyDirect);
        }
        else if (inputs.TryGetValue("Employee.ServiceDays", out var days))
        {
            var unpaid = cfg.ExcludeUnpaidAbsence && inputs.TryGetValue("Employee.UnpaidAbsenceDays", out var u)
                ? Math.Max(0m, u)
                : 0m;
            rawYears = Math.Max(0m, (days - unpaid) / 365m);
        }
        else
        {
            rawYears = 0m;
        }

        // Apply unpaid absence deduction if provided alongside ServiceYears/Months
        if (hasYearsMonths && cfg.ExcludeUnpaidAbsence
            && inputs.TryGetValue("Employee.UnpaidAbsenceDays", out var unpaidDays) && unpaidDays > 0m)
        {
            rawYears = Math.Max(0m, rawYears - (unpaidDays / 365m));
        }

        var effectiveYears = cfg.ProratePartialYear
            ? rawYears
            : Math.Floor(rawYears);

        // Seed back into evalInputs so AST formulas using Employee.EligibleServiceYears receive the authoritative value.
        inputs[VarEligibleServiceYears] = effectiveYears;
        inputs["Input.EligibleServiceYears"] = effectiveYears;
        return effectiveYears;
    }

    public static GlobalPayrollEosbSimulationBreakdownDto ComputeBreakdown(
        IReadOnlyDictionary<string, decimal> inputs,
        EosbConfiguration cfg,
        decimal eligibleServiceYears,
        decimal? astEvaluatedResult)
    {
        var salaryVar = string.IsNullOrWhiteSpace(cfg.EligibleSalaryBase) ? "Salary.Basic" : cfg.EligibleSalaryBase;
        var eligibleSalaryBase = inputs.TryGetValue(salaryVar, out var sb)
            ? sb
            : (inputs.TryGetValue("Salary.Basic", out var b) ? b : 0m);

        var dailySalary = cfg.DayDivisor > 0m ? eligibleSalaryBase / cfg.DayDivisor : 0m;

        var employeeEligibleFlag = !inputs.TryGetValue(VarEligibleFlag, out var ef) || ef > 0m;
        var duplicateBlocked = inputs.TryGetValue(VarDuplicateFlag, out var df) && df >= 1m;
        var meetsMinService = eligibleServiceYears >= cfg.MinEligibleServiceYears;
        var isEligible = employeeEligibleFlag && !duplicateBlocked && meetsMinService && eligibleSalaryBase > 0m;

        var tiers = cfg.ServiceTiers is { Count: > 0 }
            ? cfg.ServiceTiers.OrderBy(t => t.FromYears).ToList()
            : new List<EosbServiceTier>
            {
                new(0m, cfg.ServiceThresholdYears, cfg.FirstPeriodDaysPerYear, $"First {cfg.ServiceThresholdYears:0.##} Years"),
                new(cfg.ServiceThresholdYears, null, cfg.SubsequentPeriodDaysPerYear, $"Above {cfg.ServiceThresholdYears:0.##} Years"),
            };

        var tierBreakdowns = new List<GlobalPayrollEosbTierBreakdownDto>();
        decimal totalBeforeCap = 0m;
        for (int i = 0; i < tiers.Count; i++)
        {
            var t = tiers[i];
            decimal yearsInTier = 0m;
            if (isEligible && eligibleServiceYears > t.FromYears)
            {
                var upper = t.ToYears.HasValue ? Math.Min(eligibleServiceYears, t.ToYears.Value) : eligibleServiceYears;
                yearsInTier = Math.Max(0m, upper - t.FromYears);
            }
            var gratDays = Math.Round(yearsInTier * t.DaysPerYear, 4, MidpointRounding.AwayFromZero);
            var tierAmt = Round2(dailySalary * yearsInTier * t.DaysPerYear);
            totalBeforeCap += tierAmt;
            tierBreakdowns.Add(new GlobalPayrollEosbTierBreakdownDto(
                TierOrder: i + 1,
                Description: string.IsNullOrWhiteSpace(t.Description)
                    ? (t.ToYears.HasValue ? $"Years {t.FromYears:0.##}–{t.ToYears:0.##}" : $"Above {t.FromYears:0.##} Years")
                    : t.Description,
                FromYears: t.FromYears,
                ToYears: t.ToYears,
                ServiceYearsInTier: Math.Round(yearsInTier, 4, MidpointRounding.AwayFromZero),
                DaysPerYear: t.DaysPerYear,
                GratuityDays: gratDays,
                TierAmount: tierAmt));
        }

        totalBeforeCap = Round2(totalBeforeCap);
        var firstYears = tierBreakdowns.Count > 0 ? tierBreakdowns[0].ServiceYearsInTier : 0m;
        var firstAmount = tierBreakdowns.Count > 0 ? tierBreakdowns[0].TierAmount : 0m;
        var subYears = tierBreakdowns.Count > 1 ? tierBreakdowns.Skip(1).Sum(x => x.ServiceYearsInTier) : 0m;
        var subAmount = tierBreakdowns.Count > 1 ? Round2(tierBreakdowns.Skip(1).Sum(x => x.TierAmount)) : 0m;

        decimal? monthsCap = cfg.MaxCapMonths > 0m ? Round2(eligibleSalaryBase * cfg.MaxCapMonths) : null;
        decimal? effectiveCap = (monthsCap, cfg.MaxCapAmount) switch
        {
            (decimal m, decimal a) when a > 0m => Math.Min(m, a),
            (decimal m, _) => m,
            (null, decimal a) when a > 0m => a,
            _ => null,
        };

        var cappedAmount = effectiveCap.HasValue
            ? Math.Min(totalBeforeCap, effectiveCap.Value)
            : totalBeforeCap;

        var finalAmount = !isEligible
            ? 0m
            : astEvaluatedResult.HasValue && tiers.Count <= 2
                ? Round2(Math.Max(0m, astEvaluatedResult.Value))
                : Round2(cappedAmount);

        var capApplied = isEligible && effectiveCap.HasValue && totalBeforeCap > effectiveCap.Value;

        var eligibilityReason = !employeeEligibleFlag
            ? "Ineligible employee category / scheme exclusion — gratuity is AED 0.00."
            : duplicateBlocked
                ? "Duplicate EOSB gratuity calculation blocked for this settlement."
                : !meetsMinService
                    ? $"Eligible service ({eligibleServiceYears:0.####} yrs) is below configured minimum ({cfg.MinEligibleServiceYears:0.##} yr)."
                    : "Eligible for UAE End-of-Service Gratuity (Employer Liability only).";

        var notes = !isEligible
            ? $"{eligibilityReason} Employer liability only."
            : capApplied
                ? $"Maximum cap (AED {effectiveCap!.Value:N2}) applied. Employer liability only — not deducted from employee Net Pay."
                : "Calculated via sandboxed AST engine using configured UAE EOSB statutory tiers. Employer liability only — not deducted from employee Net Pay.";

        return new GlobalPayrollEosbSimulationBreakdownDto(
            EligibleServiceYears: Math.Round(eligibleServiceYears, 4, MidpointRounding.AwayFromZero),
            EligibleSalaryBase: Round2(eligibleSalaryBase),
            SalaryBaseVariable: salaryVar,
            DailySalary: Math.Round(dailySalary, 4, MidpointRounding.AwayFromZero),
            DayDivisor: cfg.DayDivisor,
            ServiceThresholdYears: cfg.ServiceThresholdYears,
            MinEligibleServiceYears: cfg.MinEligibleServiceYears,
            FirstPeriodYears: Math.Round(firstYears, 4, MidpointRounding.AwayFromZero),
            FirstPeriodDaysPerYear: cfg.FirstPeriodDaysPerYear,
            FirstPeriodAmount: firstAmount,
            SubsequentPeriodYears: Math.Round(subYears, 4, MidpointRounding.AwayFromZero),
            SubsequentPeriodDaysPerYear: cfg.SubsequentPeriodDaysPerYear,
            SubsequentPeriodAmount: subAmount,
            TotalBeforeCap: totalBeforeCap,
            MaxCapMonths: cfg.MaxCapMonths,
            MaxCapAmount: effectiveCap,
            CapApplied: capApplied,
            FinalGratuityAmount: finalAmount,
            ProratePartialYear: cfg.ProratePartialYear,
            IsEmployerLiability: true,
            ReducesNetPay: false,
            Notes: notes,
            IsEligible: isEligible,
            EligibilityReason: eligibilityReason,
            DuplicateBlocked: duplicateBlocked,
            TierBreakdowns: tierBreakdowns);
    }

    private static decimal Round2(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
