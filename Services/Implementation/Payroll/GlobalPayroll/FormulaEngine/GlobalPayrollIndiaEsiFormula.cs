#nullable enable
using System.Text.Json;
using Hrms.Models.Payroll.GlobalPayrollHub;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;

/// <summary>
/// India ESI configurable statutory engine &amp; Formula Builder AST helper (ESI-IN / ESI_EE_IN).
/// Supports configurable wage base component mapping, eligibility threshold, contribution-period
/// continuation (Apr–Sep / Oct–Mar), separate Employee &amp; Employer rates, rounding &amp; precision,
/// and full audit breakdown. Rates/thresholds are never hardcoded into calculation logic.
/// </summary>
public static class GlobalPayrollIndiaEsiFormula
{
    public const string FormulaCode = "ESI_EE_IN";
    public const string MappedStatutoryRuleCode = "ESI-IN";

    public const decimal DefaultReferenceThreshold = 21_000m;
    public const decimal DefaultReferenceEmployeeRate = 0.75m;
    public const decimal DefaultReferenceEmployerRate = 3.25m;
    public const string DefaultPeriod1 = "Apr–Sep";
    public const string DefaultPeriod2 = "Oct–Mar";

    public const string WageCeilingVar = "Config.ESI.WageCeiling";
    public const string EmployeeRateVar = "Config.ESI.EmployeeRate";
    public const string EmployerRateVar = "Config.ESI.EmployerRate";
    public const string ContinueCoverageVar = "Config.ESI.ContinueCoverage";
    public const string CoveredInCurrentPeriodVar = "Config.ESI.CoveredInCurrentPeriod";
    public const string EligibleWageVar = "Statutory.ESI.EligibleWage";
    public const string EligibleFlagVar = "Statutory.ESI.Eligible";

    public static readonly string[] DefaultWageComponents = ["BASIC", "HRA", "SPECIAL"];

    public const string ExpressionPreview =
        "IF ((Salary.Basic + Component.HRA + Component.SPECIAL) <= Config.ESI.WageCeiling "
        + "OR Config.ESI.ContinueCoverage >= 1) "
        + "THEN ((Salary.Basic + Component.HRA + Component.SPECIAL) * Config.ESI.EmployeeRate / 100) "
        + "ELSE 0";

    public sealed record EsiConfiguration(
        decimal WageThreshold,
        decimal EmployeeRatePercent,
        decimal EmployerRatePercent,
        IReadOnlyList<string> WageComponents,
        bool ContinueContributionPeriod,
        string ContributionPeriod1,
        string ContributionPeriod2,
        string RoundingMethod,
        int Precision);

    public sealed record EsiCalculationInput(
        IReadOnlyDictionary<string, decimal> ComponentAmounts,
        decimal? GrossSalaryFallback = null,
        int PayrollMonth = 4,
        bool CoveredInCurrentContributionPeriod = false,
        string? EmployeeCategory = null,
        bool ExplicitlyExcluded = false,
        string? ExplicitExclusionReason = null);

    public sealed record EsiComponentLine(
        string ComponentCode,
        string ComponentLabel,
        decimal Amount,
        bool IncludedInEsi);

    public sealed record EsiCalculationResult(
        decimal TotalGrossSalary,
        decimal EsiWageBase,
        decimal EligibilityThreshold,
        string ContributionPeriod,
        bool ContinueContributionPeriodEnabled,
        bool CoveredInCurrentPeriod,
        string EligibilityStatus,
        string EligibilityReason,
        bool IsEligible,
        decimal EmployeeRatePercent,
        decimal EmployeeEsi,
        decimal EmployerRatePercent,
        decimal EmployerEsi,
        decimal TotalEsiContribution,
        string RoundingMethod,
        int Precision,
        string EmployeeFormulaPreview,
        string EmployerFormulaPreview,
        IReadOnlyList<EsiComponentLine> ComponentBreakdown);

    public static EsiConfiguration DefaultConfiguration() =>
        new(
            WageThreshold: DefaultReferenceThreshold,
            EmployeeRatePercent: DefaultReferenceEmployeeRate,
            EmployerRatePercent: DefaultReferenceEmployerRate,
            WageComponents: DefaultWageComponents,
            ContinueContributionPeriod: true,
            ContributionPeriod1: DefaultPeriod1,
            ContributionPeriod2: DefaultPeriod2,
            RoundingMethod: "HalfUp",
            Precision: 2);

    public static string NormalizeComponentCode(string raw)
    {
        var s = (raw ?? string.Empty).Trim();
        if (s.StartsWith("Component.", StringComparison.OrdinalIgnoreCase))
            s = s["Component.".Length..];
        else if (s.Equals("Salary.Basic", StringComparison.OrdinalIgnoreCase)
            || s.Equals("BASIC_SALARY", StringComparison.OrdinalIgnoreCase))
            s = "BASIC";
        else if (s.Equals("Salary.HRA", StringComparison.OrdinalIgnoreCase))
            s = "HRA";
        else if (s.Equals("Salary.SpecialAllowance", StringComparison.OrdinalIgnoreCase))
            s = "SPECIAL";
        return s.ToUpperInvariant();
    }

    public static string ToVariableName(string componentCode)
    {
        var code = NormalizeComponentCode(componentCode);
        return code == "BASIC" ? "Salary.Basic" : $"Component.{code}";
    }

    public static string ComponentDisplayLabel(string componentCode) =>
        NormalizeComponentCode(componentCode) switch
        {
            "BASIC" => "Basic Salary",
            "HRA" => "House Rent Allowance (HRA)",
            "SPECIAL" => "Special Allowance",
            "OTHER_EARN" => "Other Earnings",
            "BONUS" => "Bonus",
            "VARIABLE_PAY" => "Variable Pay",
            "OVERTIME" => "Overtime",
            "LTA" => "Leave Travel Allowance (LTA)",
            var other => other,
        };

    public static EsiConfiguration ParseConfiguration(
        decimal? wageCeiling,
        decimal? employeeRate,
        decimal? employerRate,
        string? ratesJson)
    {
        var threshold = wageCeiling is >= 0m ? wageCeiling.Value : DefaultReferenceThreshold;
        var eeRate = employeeRate is >= 0m and <= 100m ? employeeRate.Value : DefaultReferenceEmployeeRate;
        var erRate = employerRate is >= 0m and <= 100m ? employerRate.Value : DefaultReferenceEmployerRate;
        var continuePeriod = false;
        var period1 = DefaultPeriod1;
        var period2 = DefaultPeriod2;
        var rounding = "HalfUp";
        var precision = 2;
        List<string>? parsedComponents = null;

        if (!string.IsNullOrWhiteSpace(ratesJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(ratesJson);
                var root = doc.RootElement;
                if (root.ValueKind == JsonValueKind.Object)
                {
                    if (wageCeiling is null
                        && TryReadDecimal(root, out var jsonCeiling, "wageThreshold", "wageCeiling", "WageCeiling")
                        && jsonCeiling >= 0m)
                        threshold = jsonCeiling;

                    if (employeeRate is null
                        && TryReadDecimal(root, out var jsonEe, "employeeRate", "EmployeeRate")
                        && jsonEe is >= 0m and <= 100m)
                        eeRate = jsonEe;

                    if (employerRate is null
                        && TryReadDecimal(root, out var jsonEr, "employerRate", "EmployerRate")
                        && jsonEr is >= 0m and <= 100m)
                        erRate = jsonEr;

                    continuePeriod = ParseContinueCoverage(ratesJson);

                    if (TryReadString(root, out var p1, "contributionPeriod1", "ContributionPeriod1"))
                        period1 = p1;
                    if (TryReadString(root, out var p2, "contributionPeriod2", "ContributionPeriod2"))
                        period2 = p2;
                    if (TryReadString(root, out var rnd, "rounding", "roundingMethod", "Rounding"))
                        rounding = rnd;
                    if (TryReadDecimal(root, out var prec, "precision", "Precision") && prec is >= 0m and <= 4m)
                        precision = (int)prec;

                    foreach (var propName in new[] { "wageComponents", "WageComponents", "esiWageComponents" })
                    {
                        if (root.TryGetProperty(propName, out var arr) && arr.ValueKind == JsonValueKind.Array)
                        {
                            var list = new List<string>();
                            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                            foreach (var item in arr.EnumerateArray())
                            {
                                var raw = item.ValueKind == JsonValueKind.String ? item.GetString() : null;
                                if (string.IsNullOrWhiteSpace(raw)) continue;
                                var norm = NormalizeComponentCode(raw);
                                if (seen.Add(norm))
                                    list.Add(norm);
                            }
                            if (list.Count > 0)
                                parsedComponents = list;
                            break;
                        }
                    }
                }
            }
            catch (JsonException)
            {
                continuePeriod = ParseContinueCoverage(ratesJson);
            }
        }

        return new EsiConfiguration(
            WageThreshold: threshold,
            EmployeeRatePercent: eeRate,
            EmployerRatePercent: erRate,
            WageComponents: parsedComponents is { Count: > 0 } ? parsedComponents : DefaultWageComponents,
            ContinueContributionPeriod: continuePeriod,
            ContributionPeriod1: period1,
            ContributionPeriod2: period2,
            RoundingMethod: rounding,
            Precision: precision);
    }

    public static IReadOnlyList<string> ValidateConfiguration(
        EsiConfiguration config,
        DateOnly? effectiveFrom = null,
        DateOnly? effectiveTo = null)
    {
        var errors = new List<string>();
        if (config.WageThreshold <= 0m)
            errors.Add("ESI Eligibility Threshold must be greater than 0.");
        if (config.EmployeeRatePercent is < 0m or > 100m)
            errors.Add("Employee ESI rate must be between 0% and 100%.");
        if (config.EmployerRatePercent is < 0m or > 100m)
            errors.Add("Employer ESI rate must be between 0% and 100%.");
        if (config.WageComponents is null || config.WageComponents.Count == 0)
            errors.Add("At least one salary component must be mapped to the ESI Wage Base.");
        else
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in config.WageComponents)
            {
                var norm = NormalizeComponentCode(c);
                if (!seen.Add(norm))
                    errors.Add($"Duplicate ESI wage base component mapping detected: {norm}.");
            }
        }
        if (effectiveFrom.HasValue && effectiveTo.HasValue && effectiveTo.Value < effectiveFrom.Value)
            errors.Add("EffectiveTo cannot be earlier than EffectiveFrom.");
        return errors;
    }

    public static string ResolveContributionPeriod(
        int payrollMonth,
        string period1 = DefaultPeriod1,
        string period2 = DefaultPeriod2)
    {
        var month = Math.Clamp(payrollMonth, 1, 12);
        return month is >= 4 and <= 9 ? period1 : period2;
    }

    public static EsiCalculationResult Calculate(
        EsiConfiguration config,
        EsiCalculationInput input)
    {
        var includedSet = new HashSet<string>(
            config.WageComponents.Select(NormalizeComponentCode),
            StringComparer.OrdinalIgnoreCase);

        // Normalize all provided component amounts by canonical code
        var normalizedAmounts = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in input.ComponentAmounts)
        {
            var code = NormalizeComponentCode(kvp.Key);
            if (string.IsNullOrWhiteSpace(code)
                || code.StartsWith("CONFIG.", StringComparison.OrdinalIgnoreCase)
                || code.StartsWith("STATUTORY.", StringComparison.OrdinalIgnoreCase)
                || code.StartsWith("PERIOD.", StringComparison.OrdinalIgnoreCase)
                || code.Equals("SALARY.GROSS", StringComparison.OrdinalIgnoreCase))
                continue;
            normalizedAmounts[code] = Math.Max(0m, kvp.Value);
        }

        // Build ordered component breakdown: all configured wage components first, then any extra components present
        var breakdownLines = new List<EsiComponentLine>();
        var emitted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        decimal esiWage = 0m;
        decimal totalComponentGross = 0m;

        foreach (var compCode in config.WageComponents.Select(NormalizeComponentCode))
        {
            if (!emitted.Add(compCode)) continue;
            var amt = normalizedAmounts.TryGetValue(compCode, out var v) ? v : 0m;
            esiWage += amt;
            totalComponentGross += amt;
            breakdownLines.Add(new EsiComponentLine(
                compCode,
                ComponentDisplayLabel(compCode),
                amt,
                IncludedInEsi: true));
        }

        foreach (var kvp in normalizedAmounts)
        {
            if (!emitted.Add(kvp.Key)) continue;
            var included = includedSet.Contains(kvp.Key);
            if (included) esiWage += kvp.Value;
            totalComponentGross += kvp.Value;
            breakdownLines.Add(new EsiComponentLine(
                kvp.Key,
                ComponentDisplayLabel(kvp.Key),
                kvp.Value,
                IncludedInEsi: included));
        }

        // Fallback to Gross only when no individual component amounts were supplied at all
        if (normalizedAmounts.Count == 0 && input.GrossSalaryFallback is > 0m)
        {
            esiWage = input.GrossSalaryFallback.Value;
            totalComponentGross = input.GrossSalaryFallback.Value;
        }

        var totalGross = input.GrossSalaryFallback is > 0m
            ? Math.Max(input.GrossSalaryFallback.Value, totalComponentGross)
            : totalComponentGross;

        var periodLabel = ResolveContributionPeriod(
            input.PayrollMonth,
            config.ContributionPeriod1,
            config.ContributionPeriod2);

        string eligibilityStatus;
        string eligibilityReason;
        bool isEligible;
        var categoryPrefix = string.IsNullOrWhiteSpace(input.EmployeeCategory)
            ? string.Empty
            : $"[{input.EmployeeCategory}] ";

        if (input.ExplicitlyExcluded)
        {
            isEligible = false;
            eligibilityStatus = "Ineligible with Reason";
            eligibilityReason = string.IsNullOrWhiteSpace(input.ExplicitExclusionReason)
                ? $"{categoryPrefix}Excluded from ESI by configured statutory rule."
                : $"{categoryPrefix}{input.ExplicitExclusionReason}";
        }
        else if (esiWage <= 0m && !input.CoveredInCurrentContributionPeriod)
        {
            isEligible = false;
            eligibilityStatus = "Pending Eligibility Determination";
            eligibilityReason = $"{categoryPrefix}ESI wage base is ₹0.00; eligibility pending salary components for {periodLabel}.";
        }
        else if (esiWage <= config.WageThreshold)
        {
            isEligible = true;
            eligibilityStatus = "Eligible";
            eligibilityReason =
                $"{categoryPrefix}ESI wage base ₹{esiWage:N2} is within the configured eligibility threshold of ₹{config.WageThreshold:N2} for contribution period {periodLabel}.";
        }
        else if (config.ContinueContributionPeriod && input.CoveredInCurrentContributionPeriod)
        {
            isEligible = true;
            eligibilityStatus = "Continuing Coverage";
            eligibilityReason =
                $"{categoryPrefix}ESI wage base ₹{esiWage:N2} exceeds ₹{config.WageThreshold:N2}, but coverage continues through the active contribution period ({periodLabel}) under the statutory continuation rule.";
        }
        else
        {
            isEligible = false;
            eligibilityStatus = "Not Eligible";
            eligibilityReason =
                $"{categoryPrefix}ESI wage base ₹{esiWage:N2} exceeds eligibility threshold ₹{config.WageThreshold:N2} for {periodLabel} with no active contribution-period continuation.";
        }

        var rawEe = isEligible ? esiWage * config.EmployeeRatePercent / 100m : 0m;
        var rawEr = isEligible ? esiWage * config.EmployerRatePercent / 100m : 0m;
        var eeAmount = ApplyRounding(rawEe, config.RoundingMethod, config.Precision);
        var erAmount = ApplyRounding(rawEr, config.RoundingMethod, config.Precision);
        var totalEsi = ApplyRounding(eeAmount + erAmount, config.RoundingMethod, config.Precision);

        var eeFormula = isEligible
            ? $"₹{esiWage:N2} × {config.EmployeeRatePercent}% = ₹{eeAmount:N2}"
            : "₹0.00 (Not Eligible)";
        var erFormula = isEligible
            ? $"₹{esiWage:N2} × {config.EmployerRatePercent}% = ₹{erAmount:N2} (Employer Cost — not deducted from Net Pay)"
            : "₹0.00 (Not Eligible)";

        return new EsiCalculationResult(
            TotalGrossSalary: totalGross,
            EsiWageBase: esiWage,
            EligibilityThreshold: config.WageThreshold,
            ContributionPeriod: periodLabel,
            ContinueContributionPeriodEnabled: config.ContinueContributionPeriod,
            CoveredInCurrentPeriod: input.CoveredInCurrentContributionPeriod,
            EligibilityStatus: eligibilityStatus,
            EligibilityReason: eligibilityReason,
            IsEligible: isEligible,
            EmployeeRatePercent: config.EmployeeRatePercent,
            EmployeeEsi: eeAmount,
            EmployerRatePercent: config.EmployerRatePercent,
            EmployerEsi: erAmount,
            TotalEsiContribution: totalEsi,
            RoundingMethod: config.RoundingMethod,
            Precision: config.Precision,
            EmployeeFormulaPreview: eeFormula,
            EmployerFormulaPreview: erFormula,
            ComponentBreakdown: breakdownLines);
    }

    public static GlobalPayrollEsiSimulationBreakdownDto ToSimulationBreakdown(EsiCalculationResult r) =>
        new(
            r.TotalGrossSalary,
            r.EsiWageBase,
            r.EligibilityThreshold,
            r.ContributionPeriod,
            r.ContinueContributionPeriodEnabled,
            r.CoveredInCurrentPeriod,
            r.EligibilityStatus,
            r.EligibilityReason,
            r.IsEligible,
            r.EmployeeRatePercent,
            r.EmployeeEsi,
            r.EmployerRatePercent,
            r.EmployerEsi,
            r.TotalEsiContribution,
            r.RoundingMethod,
            r.Precision,
            r.EmployeeFormulaPreview,
            r.EmployerFormulaPreview,
            r.ComponentBreakdown.Select(c => new GlobalPayrollEsiComponentBreakdownDto(
                c.ComponentCode, c.ComponentLabel, c.Amount, c.IncludedInEsi)).ToList());

    public static FormulaNode BuildEsiWageAst(IReadOnlyList<string>? wageComponents = null)
    {
        var comps = wageComponents is { Count: > 0 } ? wageComponents : DefaultWageComponents;
        FormulaNode? expr = null;
        foreach (var c in comps)
        {
            var node = FormulaAstFactory.Var(ToVariableName(c));
            expr = expr is null ? node : FormulaAstFactory.Binary("+", expr, node);
        }
        return expr ?? FormulaAstFactory.Var("Salary.Basic");
    }

    public static FormulaNode BuildEmployeeEsiAst(IReadOnlyList<string>? wageComponents = null)
    {
        var wage = BuildEsiWageAst(wageComponents);
        var eligible = FormulaAstFactory.Binary(
            "||",
            FormulaAstFactory.Binary("<=", wage, FormulaAstFactory.Var(WageCeilingVar)),
            FormulaAstFactory.Binary(">=", FormulaAstFactory.Var(ContinueCoverageVar), FormulaAstFactory.Number(1m)));
        var amount = FormulaAstFactory.Binary(
            "/",
            FormulaAstFactory.Binary("*", BuildEsiWageAst(wageComponents), FormulaAstFactory.Var(EmployeeRateVar)),
            FormulaAstFactory.Number(100m));
        return FormulaAstFactory.If(eligible, amount, FormulaAstFactory.Number(0m));
    }

    public static string SerializeEmployeeEsiAst() =>
        FormulaNode.Serialize(BuildEmployeeEsiAst());

    public static void SeedConfigFromStatutoryRules(
        IDictionary<string, decimal> context,
        IEnumerable<(string Code, string RuleType, decimal? WageCeiling, decimal? EmployeeRate, decimal? EmployerRate, string? RatesJson)> rules)
    {
        foreach (var rule in rules)
        {
            if (!IsEsiRule(rule.Code, rule.RuleType))
                continue;

            var cfg = ParseConfiguration(rule.WageCeiling, rule.EmployeeRate, rule.EmployerRate, rule.RatesJson);
            context[WageCeilingVar] = cfg.WageThreshold;
            context["Config.EsiWageCeiling"] = cfg.WageThreshold;
            context[EmployeeRateVar] = cfg.EmployeeRatePercent;
            context[EmployerRateVar] = cfg.EmployerRatePercent;
            context[ContinueCoverageVar] = cfg.ContinueContributionPeriod ? 1m : 0m;
            break;
        }
    }

    public static bool ParseContinueCoverage(string? ratesJson)
    {
        if (string.IsNullOrWhiteSpace(ratesJson))
            return false;
        try
        {
            using var doc = JsonDocument.Parse(ratesJson);
            var root = doc.RootElement;
            foreach (var name in new[] { "continueContributionPeriod", "ContinueContributionPeriod", "continueCoverage" })
            {
                if (root.TryGetProperty(name, out var prop))
                {
                    if (prop.ValueKind == JsonValueKind.True) return true;
                    if (prop.ValueKind == JsonValueKind.False) return false;
                    if (prop.ValueKind == JsonValueKind.Number && prop.TryGetDecimal(out var n))
                        return n != 0m;
                    if (prop.ValueKind == JsonValueKind.String
                        && bool.TryParse(prop.GetString(), out var b))
                        return b;
                }
            }
        }
        catch (JsonException)
        {
            // ignore malformed rates JSON — treat as no continuation
        }

        return ratesJson.Contains("CONTINUE", StringComparison.OrdinalIgnoreCase);
    }

    public static IReadOnlyList<string> ValidateFormulaInputs(
        IReadOnlyDictionary<string, decimal> context)
    {
        var errors = new List<string>();
        if (!HasAny(context, "Salary.Basic", "BASIC", "BASIC_SALARY"))
            errors.Add("Missing Salary.Basic (required for ESI wage).");
        if (!HasAny(context, "Component.HRA", "HRA", "Salary.HRA"))
            errors.Add("Missing Component.HRA (required for ESI wage).");
        if (!HasAny(context, "Component.SPECIAL", "SPECIAL", "Salary.SpecialAllowance"))
            errors.Add("Missing Component.SPECIAL (required for ESI wage).");
        if (!context.TryGetValue(WageCeilingVar, out var ceiling))
            errors.Add($"Missing {WageCeilingVar} from Statutory Rules.");
        else if (ceiling < 0m)
            errors.Add($"{WageCeilingVar} cannot be negative.");
        if (!context.TryGetValue(EmployeeRateVar, out var eeRate))
            errors.Add($"Missing {EmployeeRateVar} from Statutory Rules.");
        else if (eeRate is < 0m or > 100m)
            errors.Add($"{EmployeeRateVar} must be between 0 and 100.");
        if (!context.TryGetValue(EmployerRateVar, out var erRate))
            errors.Add($"Missing {EmployerRateVar} from Statutory Rules.");
        else if (erRate is < 0m or > 100m)
            errors.Add($"{EmployerRateVar} must be between 0 and 100.");
        return errors;
    }

    static bool HasAny(IReadOnlyDictionary<string, decimal> context, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (context.ContainsKey(key))
                return true;
        }
        return false;
    }

    public static bool IsEsiRule(string? code, string? ruleType)
    {
        if (!string.IsNullOrWhiteSpace(ruleType))
            return ruleType.Contains("ESI", StringComparison.OrdinalIgnoreCase);
        return !string.IsNullOrWhiteSpace(code)
            && code.Contains("ESI", StringComparison.OrdinalIgnoreCase);
    }

    public static decimal ResolveAmount(IDictionary<string, decimal> context, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (context.TryGetValue(key, out var value))
                return Math.Max(0m, value);
        }
        return 0m;
    }

    public static decimal ResolveAmount(IReadOnlyDictionary<string, decimal> context, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (context.TryGetValue(key, out var value))
                return Math.Max(0m, value);
        }
        return 0m;
    }

    public static decimal EligibleEsiWage(
        decimal basic,
        decimal hra,
        decimal special)
        => Math.Max(0m, basic) + Math.Max(0m, hra) + Math.Max(0m, special);

    public static decimal EligibleEsiWageFromContext(IDictionary<string, decimal> context) =>
        EligibleEsiWage(
            ResolveAmount(context, "Salary.Basic", "BASIC", "BASIC_SALARY"),
            ResolveAmount(context, "Component.HRA", "HRA", "Salary.HRA"),
            ResolveAmount(context, "Component.SPECIAL", "SPECIAL", "Salary.SpecialAllowance"));

    public static decimal EligibleEsiWageFromContext(IReadOnlyDictionary<string, decimal> context) =>
        EligibleEsiWage(
            ResolveAmount(context, "Salary.Basic", "BASIC", "BASIC_SALARY"),
            ResolveAmount(context, "Component.HRA", "HRA", "Salary.HRA"),
            ResolveAmount(context, "Component.SPECIAL", "SPECIAL", "Salary.SpecialAllowance"));

    public static decimal EligibleEsiWageFromContext(
        IReadOnlyDictionary<string, decimal> context,
        IReadOnlyList<string> wageComponents)
    {
        if (wageComponents is null || wageComponents.Count == 0)
            return EligibleEsiWageFromContext(context);

        decimal total = 0m;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in wageComponents)
        {
            var code = NormalizeComponentCode(raw);
            if (!seen.Add(code)) continue;
            total += code switch
            {
                "BASIC" => ResolveAmount(context, "Salary.Basic", "Component.BASIC", "BASIC", "BASIC_SALARY"),
                "HRA" => ResolveAmount(context, "Component.HRA", "HRA", "Salary.HRA"),
                "SPECIAL" => ResolveAmount(context, "Component.SPECIAL", "SPECIAL", "Salary.SpecialAllowance"),
                _ => ResolveAmount(context, $"Component.{code}", code),
            };
        }
        return total;
    }

    public static bool IsEligible(
        decimal esiWage,
        decimal? wageCeiling,
        bool continueCoverage)
    {
        if (continueCoverage)
            return true;
        if (wageCeiling is null)
            return esiWage >= 0m;
        return esiWage <= wageCeiling.Value;
    }

    public static decimal ContributionAmount(decimal esiWage, decimal? rate, bool eligible)
    {
        if (!eligible)
            return 0m;
        var r = rate ?? 0m;
        if (r < 0m) r = 0m;
        return esiWage * r / 100m;
    }

    public static FormulaTestRunBreakdownDto BuildTestRunBreakdown(
        IReadOnlyDictionary<string, decimal> inputs,
        EsiConfiguration? configuration = null)
    {
        var cfg = configuration ?? new EsiConfiguration(
            WageThreshold: inputs.TryGetValue(WageCeilingVar, out var ceilingVal) ? ceilingVal : DefaultReferenceThreshold,
            EmployeeRatePercent: inputs.TryGetValue(EmployeeRateVar, out var eeVal) ? eeVal : DefaultReferenceEmployeeRate,
            EmployerRatePercent: inputs.TryGetValue(EmployerRateVar, out var erVal) ? erVal : DefaultReferenceEmployerRate,
            WageComponents: DefaultWageComponents,
            ContinueContributionPeriod: inputs.TryGetValue(ContinueCoverageVar, out var contVal) && contVal >= 1m,
            ContributionPeriod1: DefaultPeriod1,
            ContributionPeriod2: DefaultPeriod2,
            RoundingMethod: "HalfUp",
            Precision: 2);

        // Allow explicit test inputs to override rule defaults for interactive simulation
        var effectiveThreshold = inputs.TryGetValue(WageCeilingVar, out var cOverride) ? cOverride : cfg.WageThreshold;
        var effectiveEeRate = inputs.TryGetValue(EmployeeRateVar, out var eeOverride) ? eeOverride : cfg.EmployeeRatePercent;
        var effectiveErRate = inputs.TryGetValue(EmployerRateVar, out var erOverride) ? erOverride : cfg.EmployerRatePercent;
        var continueFlag = inputs.TryGetValue(ContinueCoverageVar, out var contOverride)
            ? contOverride >= 1m
            : cfg.ContinueContributionPeriod;
        // Back-compat: if CoveredInCurrentPeriod is omitted while ContinueCoverage >= 1, treat as continuing
        var coveredFlag = inputs.TryGetValue(CoveredInCurrentPeriodVar, out var covOverride)
            ? covOverride >= 1m
            : continueFlag;
        var payrollMonth = inputs.TryGetValue("Period.Month", out var mVal) && mVal is >= 1m and <= 12m
            ? (int)mVal
            : 4;

        var effectiveCfg = cfg with
        {
            WageThreshold = effectiveThreshold,
            EmployeeRatePercent = effectiveEeRate,
            EmployerRatePercent = effectiveErRate,
            ContinueContributionPeriod = continueFlag,
        };

        var compMap = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in inputs)
        {
            var key = kvp.Key;
            if (key.StartsWith("Config.", StringComparison.OrdinalIgnoreCase)
                || key.StartsWith("Statutory.", StringComparison.OrdinalIgnoreCase)
                || key.StartsWith("Period.", StringComparison.OrdinalIgnoreCase)
                || key.Equals("Salary.Gross", StringComparison.OrdinalIgnoreCase))
                continue;
            var norm = NormalizeComponentCode(key);
            if (!compMap.ContainsKey(norm) || kvp.Value > 0m)
                compMap[norm] = Math.Max(0m, kvp.Value);
        }

        decimal? grossFallback = inputs.TryGetValue("Salary.Gross", out var gVal) && gVal > 0m
            ? gVal
            : null;

        var result = Calculate(
            effectiveCfg,
            new EsiCalculationInput(
                ComponentAmounts: compMap,
                GrossSalaryFallback: grossFallback,
                PayrollMonth: payrollMonth,
                CoveredInCurrentContributionPeriod: coveredFlag));

        return new FormulaTestRunBreakdownDto(
            EligibleWage: result.EsiWageBase,
            Eligible: result.IsEligible ? 1m : 0m,
            EmployeeContribution: result.EmployeeEsi,
            EmployerContribution: result.EmployerEsi,
            Notes: result.EligibilityReason,
            EsiBreakdown: ToSimulationBreakdown(result));
    }

    public static void SeedRuntimeWageAliases(IDictionary<string, decimal> context)
    {
        // Ensure formula variables resolve (0 when component absent this period).
        if (!context.ContainsKey("Component.HRA"))
            context["Component.HRA"] = ResolveAmount(context, "HRA", "Salary.HRA");
        if (!context.ContainsKey("Component.SPECIAL"))
            context["Component.SPECIAL"] = ResolveAmount(context, "SPECIAL", "Salary.SpecialAllowance");
        if (!context.ContainsKey("Salary.Basic")
            && (context.ContainsKey("BASIC") || context.ContainsKey("BASIC_SALARY")))
            context["Salary.Basic"] = ResolveAmount(context, "BASIC", "BASIC_SALARY");

        var wage = EligibleEsiWageFromContext(context);
        context[EligibleWageVar] = wage;
        var continueCoverage = context.TryGetValue(ContinueCoverageVar, out var cont) && cont >= 1m;
        var ceiling = context.TryGetValue(WageCeilingVar, out var c) ? c : (decimal?)null;
        context[EligibleFlagVar] = IsEligible(wage, ceiling, continueCoverage) ? 1m : 0m;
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

    static bool TryReadDecimal(JsonElement root, out decimal value, params string[] names)
    {
        foreach (var n in names)
        {
            if (root.TryGetProperty(n, out var prop))
            {
                if (prop.ValueKind == JsonValueKind.Number && prop.TryGetDecimal(out value))
                    return true;
                if (prop.ValueKind == JsonValueKind.String && decimal.TryParse(prop.GetString(), out value))
                    return true;
            }
        }
        value = 0m;
        return false;
    }

    static bool TryReadString(JsonElement root, out string value, params string[] names)
    {
        foreach (var n in names)
        {
            if (root.TryGetProperty(n, out var prop) && prop.ValueKind == JsonValueKind.String)
            {
                var s = prop.GetString();
                if (!string.IsNullOrWhiteSpace(s))
                {
                    value = s.Trim();
                    return true;
                }
            }
        }
        value = string.Empty;
        return false;
    }
}
