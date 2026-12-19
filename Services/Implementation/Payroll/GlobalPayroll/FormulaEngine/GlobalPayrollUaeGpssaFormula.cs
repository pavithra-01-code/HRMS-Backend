#nullable enable
using System.Text.Json;
using Hrms.Models.Payroll.GlobalPayrollHub;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;

/// <summary>
/// Configuration-driven UAE GPSSA Pension helper for Global Payroll Formula Builder
/// Test Run breakdown and context seeding. Reuses existing UAE-GPSSA RatesJson
/// (Old Scheme Law No. 7 of 1999 & New Scheme Decree-Law No. 57 of 2023).
/// Employer contributions & government support never reduce employee Net Pay.
/// </summary>
public static class GlobalPayrollUaeGpssaFormula
{
    public const string DefaultRuleCode = "UAE-GPSSA";
    public const string OldSchemeKey = "OLD_LAW_7_1999";
    public const string NewSchemeKey = "NEW_LAW_57_2023";

    public sealed record GpssaSchemeParameters(
        string SchemeKey,
        string SchemeName,
        decimal EmployeeRate,
        decimal EmployerRate,
        decimal GovernmentSupportRate,
        bool GovernmentSupportEnabled,
        decimal? GovernmentSupportMaxSalary,
        decimal? MinContributionSalary,
        decimal? MaxContributionSalary,
        bool PrivateSectorApplicable,
        bool ApplyFloor = true,
        bool ApplyCeiling = true,
        IReadOnlyList<string>? PensionableComponents = null);

    public sealed record GpssaConfiguration(
        string ActiveScheme,
        GpssaSchemeParameters OldScheme,
        GpssaSchemeParameters NewScheme);

    public static bool IsGpssaRule(string? mappedCode, string? ruleType)
    {
        var code = (mappedCode ?? string.Empty).Trim();
        var rt = (ruleType ?? string.Empty).Trim();
        return code.Contains("GPSSA", StringComparison.OrdinalIgnoreCase)
            || rt.Equals("GPSSA", StringComparison.OrdinalIgnoreCase);
    }

    public static GpssaConfiguration DefaultConfiguration() => new(
        ActiveScheme: NewSchemeKey,
        OldScheme: new GpssaSchemeParameters(
            SchemeKey: OldSchemeKey,
            SchemeName: "Old Scheme – Federal Law No. 7 of 1999",
            EmployeeRate: 5m,
            EmployerRate: 12.5m,
            GovernmentSupportRate: 2.5m,
            GovernmentSupportEnabled: true,
            GovernmentSupportMaxSalary: null,
            MinContributionSalary: null,
            MaxContributionSalary: 50_000m,
            PrivateSectorApplicable: true),
        NewScheme: new GpssaSchemeParameters(
            SchemeKey: NewSchemeKey,
            SchemeName: "New Scheme – Federal Decree-Law No. 57 of 2023",
            EmployeeRate: 11m,
            EmployerRate: 15m,
            GovernmentSupportRate: 2.5m,
            GovernmentSupportEnabled: true,
            GovernmentSupportMaxSalary: 20_000m,
            MinContributionSalary: 3_000m,
            MaxContributionSalary: 70_000m,
            PrivateSectorApplicable: true));

    public static GpssaConfiguration ParseConfiguration(string? ratesJson)
    {
        var def = DefaultConfiguration();
        if (string.IsNullOrWhiteSpace(ratesJson)) return def;

        try
        {
            using var doc = JsonDocument.Parse(ratesJson);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return def;

            static decimal GetDec(JsonElement el, string name, decimal fallback)
            {
                if (!el.TryGetProperty(name, out var p)) return fallback;
                if (p.ValueKind == JsonValueKind.Number && p.TryGetDecimal(out var d)) return d;
                if (p.ValueKind == JsonValueKind.String && decimal.TryParse(p.GetString(), out var ds)) return ds;
                return fallback;
            }

            static decimal? GetOptDec(JsonElement el, string name, decimal? fallback)
            {
                if (!el.TryGetProperty(name, out var p)) return fallback;
                if (p.ValueKind == JsonValueKind.Null) return null;
                if (p.ValueKind == JsonValueKind.Number && p.TryGetDecimal(out var d)) return d > 0m ? d : null;
                if (p.ValueKind == JsonValueKind.String && decimal.TryParse(p.GetString(), out var ds)) return ds > 0m ? ds : null;
                return fallback;
            }

            static bool GetBool(JsonElement el, string name, bool fallback)
            {
                if (!el.TryGetProperty(name, out var p)) return fallback;
                if (p.ValueKind == JsonValueKind.True) return true;
                if (p.ValueKind == JsonValueKind.False) return false;
                return fallback;
            }

            static string GetStr(JsonElement el, string name, string fallback) =>
                el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(p.GetString())
                    ? p.GetString()!.Trim()
                    : fallback;

            List<string>? ParseStringArray(JsonElement el, string name)
            {
                if (!el.TryGetProperty(name, out var p) || p.ValueKind != JsonValueKind.Array) return null;
                var list = new List<string>();
                foreach (var item in p.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(item.GetString()))
                        list.Add(item.GetString()!.Trim().ToUpperInvariant());
                }
                return list.Count > 0 ? list : null;
            }

            var rootComponents = ParseStringArray(root, "pensionableComponents");

            GpssaSchemeParameters ParseScheme(JsonElement el, GpssaSchemeParameters fb) => new(
                SchemeKey: fb.SchemeKey,
                SchemeName: GetStr(el, "schemeName", fb.SchemeName),
                EmployeeRate: Math.Max(0m, GetDec(el, "employeeRate", fb.EmployeeRate)),
                EmployerRate: Math.Max(0m, GetDec(el, "employerRate", fb.EmployerRate)),
                GovernmentSupportRate: Math.Max(0m, GetDec(el, "governmentSupportRate", fb.GovernmentSupportRate)),
                GovernmentSupportEnabled: GetBool(el, "governmentSupportEnabled", fb.GovernmentSupportEnabled),
                GovernmentSupportMaxSalary: GetOptDec(el, "governmentSupportMaxSalary", fb.GovernmentSupportMaxSalary),
                MinContributionSalary: GetOptDec(el, "minContributionSalary", fb.MinContributionSalary),
                MaxContributionSalary: GetOptDec(el, "maxContributionSalary", fb.MaxContributionSalary),
                PrivateSectorApplicable: GetBool(el, "privateSectorApplicable", fb.PrivateSectorApplicable),
                ApplyFloor: GetBool(el, "applyFloor", fb.ApplyFloor),
                ApplyCeiling: GetBool(el, "applyCeiling", fb.ApplyCeiling),
                PensionableComponents: ParseStringArray(el, "pensionableComponents") ?? rootComponents ?? fb.PensionableComponents);

            var active = GetStr(root, "scheme", def.ActiveScheme);
            if (!string.Equals(active, OldSchemeKey, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(active, NewSchemeKey, StringComparison.OrdinalIgnoreCase))
            {
                active = def.ActiveScheme;
            }

            var oldScheme = def.OldScheme;
            var newScheme = def.NewScheme;

            if (root.TryGetProperty("schemes", out var schemesEl) && schemesEl.ValueKind == JsonValueKind.Object)
            {
                if (schemesEl.TryGetProperty(OldSchemeKey, out var oldEl) && oldEl.ValueKind == JsonValueKind.Object)
                    oldScheme = ParseScheme(oldEl, def.OldScheme);
                if (schemesEl.TryGetProperty(NewSchemeKey, out var newEl) && newEl.ValueKind == JsonValueKind.Object)
                    newScheme = ParseScheme(newEl, def.NewScheme);
            }
            else
            {
                // Flat legacy RatesJson fallback
                if (string.Equals(active, OldSchemeKey, StringComparison.OrdinalIgnoreCase))
                    oldScheme = ParseScheme(root, def.OldScheme);
                else
                    newScheme = ParseScheme(root, def.NewScheme);
            }

            return new GpssaConfiguration(active, oldScheme, newScheme);
        }
        catch
        {
            return def;
        }
    }

    /// <summary>
    /// Resolves effective GPSSA scheme parameters by combining the active UAE-GPSSA rule
    /// with any draft Config.GPSSA.* overrides passed in Test Run inputs.
    /// </summary>
    public static GpssaSchemeParameters ResolveEffectiveScheme(
        GpssaConfiguration cfg,
        IReadOnlyDictionary<string, decimal> inputs)
    {
        // Optional Config.GPSSA.SchemeCode: 1 = Old Scheme, 2 = New Scheme
        var useOld = inputs.TryGetValue("Config.GPSSA.SchemeCode", out var sc)
            ? sc == 1m
            : string.Equals(cfg.ActiveScheme, OldSchemeKey, StringComparison.OrdinalIgnoreCase);

        var baseScheme = useOld ? cfg.OldScheme : cfg.NewScheme;

        decimal ReadDec(string key, decimal fallback) =>
            inputs.TryGetValue(key, out var v) ? v : fallback;

        decimal? ReadOpt(string key, decimal? fallback)
        {
            if (!inputs.TryGetValue(key, out var v)) return fallback;
            return v > 0m ? v : null;
        }

        var govEligible = inputs.TryGetValue("Config.GPSSA.GovernmentSupportEligible", out var ge)
            ? ge > 0m
            : (baseScheme.GovernmentSupportEnabled && baseScheme.PrivateSectorApplicable);

        var applyFloor = inputs.TryGetValue("Config.GPSSA.ApplyFloor", out var af)
            ? af > 0m
            : baseScheme.ApplyFloor;
        var applyCeiling = inputs.TryGetValue("Config.GPSSA.ApplyCeiling", out var ac)
            ? ac > 0m
            : baseScheme.ApplyCeiling;

        return baseScheme with
        {
            EmployeeRate = Math.Max(0m, ReadDec("Config.GPSSA.EmployeeRate", baseScheme.EmployeeRate)),
            EmployerRate = Math.Max(0m, ReadDec("Config.GPSSA.EmployerRate", baseScheme.EmployerRate)),
            GovernmentSupportRate = Math.Max(0m, ReadDec("Config.GPSSA.GovernmentSupportRate", baseScheme.GovernmentSupportRate)),
            GovernmentSupportEnabled = govEligible,
            GovernmentSupportMaxSalary = ReadOpt("Config.GPSSA.GovernmentSupportMaxSalary", baseScheme.GovernmentSupportMaxSalary),
            MinContributionSalary = applyFloor ? ReadOpt("Config.GPSSA.WageFloor", baseScheme.MinContributionSalary) : null,
            MaxContributionSalary = applyCeiling ? ReadOpt("Config.GPSSA.WageCeiling", baseScheme.MaxContributionSalary) : null,
            ApplyFloor = applyFloor,
            ApplyCeiling = applyCeiling,
        };
    }

    public static GlobalPayrollGpssaSimulationBreakdownDto SeedAndComputeBreakdown(
        IDictionary<string, decimal> evalInputs,
        GpssaSchemeParameters scheme)
    {
        var inputSalary = evalInputs.TryGetValue("Salary.ContributionAccountSalary", out var cs) && cs > 0m
            ? cs
            : (evalInputs.TryGetValue("Salary.Basic", out var b) ? Math.Max(0m, b) : 0m);

        var eligibleNationality = !evalInputs.TryGetValue("Input.GpssaEligibleNationality", out var nat) || nat > 0m;
        var registered = !evalInputs.TryGetValue("Input.GpssaRegistered", out var reg) || reg > 0m;
        var duplicateBlocked = evalInputs.TryGetValue("Input.GpssaDuplicateFlag", out var dup) && dup >= 1m;
        var isEligible = eligibleNationality && registered && !duplicateBlocked;

        var eligibilityReason = !eligibleNationality
            ? "Ineligible: GPSSA pension applies only to eligible UAE Nationals (Expatriates excluded)."
            : !registered
                ? "Ineligible: Employee is not registered under GPSSA."
                : duplicateBlocked
                    ? "Blocked: Duplicate GPSSA contribution detected for this payroll period."
                    : $"Eligible UAE National enrolled under {scheme.SchemeName}.";

        var includedComponents = scheme.PensionableComponents is { Count: > 0 }
            ? scheme.PensionableComponents
            : new[] { "BASIC", "HOUSING", "TRANSPORT" };

        var floor = scheme.ApplyFloor ? (scheme.MinContributionSalary ?? 0m) : 0m;
        var ceiling = scheme.ApplyCeiling ? (scheme.MaxContributionSalary ?? 0m) : 0m;

        var clampedMin = isEligible && floor > 0m && inputSalary < floor;
        var actualSalary = !isEligible
            ? 0m
            : (floor > 0m ? Math.Max(inputSalary, floor) : inputSalary);
        var clampedMax = isEligible && ceiling > 0m && actualSalary > ceiling;
        if (isEligible && ceiling > 0m)
            actualSalary = Math.Min(actualSalary, ceiling);

        // Seed authoritative Config.GPSSA.* variables for AST evaluator
        evalInputs["Salary.ContributionAccountSalary"] = isEligible ? inputSalary : 0m;
        evalInputs["Config.GPSSA.EmployeeRate"] = scheme.EmployeeRate;
        evalInputs["Config.GPSSA.EmployerRate"] = scheme.EmployerRate;
        evalInputs["Config.GPSSA.WageFloor"] = floor;
        evalInputs["Config.GPSSA.WageCeiling"] = ceiling;
        evalInputs["Config.GPSSA.GovernmentSupportRate"] = scheme.GovernmentSupportRate;
        evalInputs["Config.GPSSA.GovernmentSupportMaxSalary"] = scheme.GovernmentSupportMaxSalary ?? 0m;
        evalInputs["Config.GPSSA.GovernmentSupportEligible"] = scheme.GovernmentSupportEnabled ? 1m : 0m;
        evalInputs["Config.GPSSA.ContributionSalary"] = actualSalary;
        if (!evalInputs.ContainsKey("Input.GpssaEligibleNationality")) evalInputs["Input.GpssaEligibleNationality"] = 1m;
        if (!evalInputs.ContainsKey("Input.GpssaRegistered")) evalInputs["Input.GpssaRegistered"] = 1m;
        if (!evalInputs.ContainsKey("Input.GpssaDuplicateFlag")) evalInputs["Input.GpssaDuplicateFlag"] = 0m;

        var employeeContribution = isEligible ? Round2((actualSalary * scheme.EmployeeRate) / 100m) : 0m;
        var employerContribution = isEligible ? Round2((actualSalary * scheme.EmployerRate) / 100m) : 0m;

        var qualifiesForGovSupport = isEligible
            && scheme.GovernmentSupportEnabled
            && (!scheme.GovernmentSupportMaxSalary.HasValue
                || scheme.GovernmentSupportMaxSalary.Value <= 0m
                || actualSalary < scheme.GovernmentSupportMaxSalary.Value);

        var govSupportAmount = qualifiesForGovSupport
            ? Round2((actualSalary * scheme.GovernmentSupportRate) / 100m)
            : 0m;

        var totalEmployerAndGovt = Round2(employerContribution + govSupportAmount);

        var notes = !isEligible
            ? $"{eligibilityReason} Employee deduction, employer cost, and government support are all AED 0.00."
            : qualifiesForGovSupport
                ? $"{scheme.SchemeName}. Employer contribution and government support are reported separately and never deducted from employee Net Pay."
                : $"{scheme.SchemeName}. Government support not applied (either disabled or contribution salary AED {actualSalary:N2} meets/exceeds threshold). Employer contribution never reduces employee Net Pay.";

        return new GlobalPayrollGpssaSimulationBreakdownDto(
            SchemeKey: scheme.SchemeKey,
            SchemeName: scheme.SchemeName,
            InputSalary: Round2(inputSalary),
            MinContributionSalary: scheme.ApplyFloor ? scheme.MinContributionSalary : null,
            MaxContributionSalary: scheme.ApplyCeiling ? scheme.MaxContributionSalary : null,
            ActualContributionSalary: Round2(actualSalary),
            ClampedByMin: clampedMin,
            ClampedByMax: clampedMax,
            EmployeeRate: scheme.EmployeeRate,
            EmployeeContribution: employeeContribution,
            EmployerRate: scheme.EmployerRate,
            EmployerContribution: employerContribution,
            GovernmentSupportEligible: qualifiesForGovSupport,
            GovernmentSupportRate: scheme.GovernmentSupportRate,
            GovernmentSupportMaxSalary: scheme.GovernmentSupportMaxSalary,
            GovernmentSupportAmount: govSupportAmount,
            TotalEmployerAndGovtContribution: totalEmployerAndGovt,
            EmployerReducesNetPay: false,
            Notes: notes,
            IsEligible: isEligible,
            EligibilityReason: eligibilityReason,
            DuplicateBlocked: duplicateBlocked,
            IncludedComponents: includedComponents);
    }

    private static decimal Round2(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
