#nullable enable
using System.Text.Json;
using Hrms.Models.Payroll.GlobalPayrollHub;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;

/// <summary>
/// Configuration-driven UAE Employer Pension Liability helper for Global Payroll
/// Formula Builder Test Run and runtime context seeding.
/// Employer liability only — never deducted from employee Net Pay and coordinates
/// with GPSSA to prevent duplicate employer pension calculations.
/// </summary>
public static class GlobalPayrollUaeEmployerPensionFormula
{
    public const string DefaultRuleCode = "UAE-EMPLOYER-PENSION";
    public const string DefaultFormulaCode = "UAE_EMPLOYER_PENSION";

    public const string VarEmployerRate = "Config.Pension.EmployerRate";
    public const string VarWageFloor = "Config.Pension.WageFloor";
    public const string VarWageCeiling = "Config.Pension.WageCeiling";
    public const string VarFixedContribution = "Config.Pension.FixedContribution";
    public const string VarExcludeGpssaCovered = "Config.Pension.ExcludeGpssaCovered";
    public const string VarEmployeeIsGpssaCovered = "Employee.IsGpssaCovered";

    public sealed record EmployerPensionConfiguration(
        string CalculationMethod = "Percentage",
        string SalaryBaseVariable = "Salary.Basic",
        decimal EmployerRate = 5m,
        decimal FixedContribution = 0m,
        decimal? MinContributionSalary = 3_000m,
        decimal? MaxContributionSalary = 70_000m,
        string EmployeeCategory = "AllEmployees",
        string ApplicableLegalEntity = "AllLegalEntities",
        bool ExcludeGpssaCovered = true,
        bool IncludePartTimeEmployees = false,
        bool IncludeContractEmployees = false,
        bool PreventDuplicateWithGpssaEmployer = true);

    public static bool IsEmployerPensionRule(string? mappedCode, string? ruleType)
    {
        var code = (mappedCode ?? string.Empty).Trim();
        var rt = (ruleType ?? string.Empty).Trim();
        return code.Contains("EMPLOYER-PENSION", StringComparison.OrdinalIgnoreCase)
            || code.Contains("EMPLOYER_PENSION", StringComparison.OrdinalIgnoreCase)
            || rt.Equals("EMPLOYER_PENSION", StringComparison.OrdinalIgnoreCase);
    }

    public static EmployerPensionConfiguration ParseConfiguration(string? ratesJson)
    {
        var def = new EmployerPensionConfiguration();
        if (string.IsNullOrWhiteSpace(ratesJson)) return def;

        try
        {
            using var doc = JsonDocument.Parse(ratesJson);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return def;

            static string GetStr(JsonElement el, string name, string fallback) =>
                el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(p.GetString())
                    ? p.GetString()!.Trim()
                    : fallback;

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

            var excludeGpssa = root.TryGetProperty("excludeGpssaCovered", out _)
                ? GetBool(root, "excludeGpssaCovered", def.ExcludeGpssaCovered)
                : GetBool(root, "preventDuplicateWithGpssaEmployer", def.ExcludeGpssaCovered);

            return new EmployerPensionConfiguration(
                CalculationMethod: GetStr(root, "calculationMethod", def.CalculationMethod),
                SalaryBaseVariable: GetStr(root, "contributionSalaryBasis", def.SalaryBaseVariable),
                EmployerRate: Math.Max(0m, GetDec(root, "employerRate", def.EmployerRate)),
                FixedContribution: Math.Max(0m, GetDec(root, "fixedContribution", def.FixedContribution)),
                MinContributionSalary: GetOptDec(root, "minContributionSalary", def.MinContributionSalary),
                MaxContributionSalary: GetOptDec(root, "maxContributionSalary", def.MaxContributionSalary),
                EmployeeCategory: GetStr(root, "employeeCategory", def.EmployeeCategory),
                ApplicableLegalEntity: GetStr(root, "applicableLegalEntity", def.ApplicableLegalEntity),
                ExcludeGpssaCovered: excludeGpssa,
                IncludePartTimeEmployees: GetBool(root, "includePartTimeEmployees", def.IncludePartTimeEmployees),
                IncludeContractEmployees: GetBool(root, "includeContractEmployees", def.IncludeContractEmployees),
                PreventDuplicateWithGpssaEmployer: GetBool(root, "preventDuplicateWithGpssaEmployer", def.PreventDuplicateWithGpssaEmployer));
        }
        catch
        {
            return def;
        }
    }

    public static EmployerPensionConfiguration ResolveEffectiveConfig(
        EmployerPensionConfiguration baseCfg,
        IReadOnlyDictionary<string, decimal> inputs)
    {
        decimal ReadDec(string key, decimal fallback) =>
            inputs.TryGetValue(key, out var v) ? v : fallback;

        decimal? ReadOpt(string key, decimal? fallback)
        {
            if (!inputs.TryGetValue(key, out var v)) return fallback;
            return v > 0m ? v : null;
        }

        var excludeGpssa = inputs.TryGetValue(VarExcludeGpssaCovered, out var eg)
            ? eg > 0m
            : baseCfg.ExcludeGpssaCovered;

        return baseCfg with
        {
            EmployerRate = ReadDec(VarEmployerRate, baseCfg.EmployerRate),
            FixedContribution = ReadDec(VarFixedContribution, baseCfg.FixedContribution),
            MinContributionSalary = ReadOpt(VarWageFloor, baseCfg.MinContributionSalary),
            MaxContributionSalary = ReadOpt(VarWageCeiling, baseCfg.MaxContributionSalary),
            ExcludeGpssaCovered = excludeGpssa,
        };
    }

    public static string? ValidateEffectiveConfig(EmployerPensionConfiguration cfg)
    {
        if (cfg.EmployerRate < 0m || cfg.EmployerRate > 100m)
            return "Employer Contribution Rate must be between 0% and 100%.";
        if (cfg.FixedContribution < 0m)
            return "Fixed Employer Contribution cannot be negative.";
        if (cfg.MinContributionSalary.HasValue && cfg.MaxContributionSalary.HasValue
            && cfg.MinContributionSalary.Value > cfg.MaxContributionSalary.Value)
            return "Minimum Contribution Salary cannot exceed Maximum Contribution Salary.";
        return null;
    }

    public static void SeedConfigContext(
        IDictionary<string, decimal> context,
        EmployerPensionConfiguration cfg,
        bool overwriteExisting = false)
    {
        void Set(string key, decimal val)
        {
            if (overwriteExisting || !context.ContainsKey(key))
                context[key] = val;
        }

        Set(VarEmployerRate, cfg.EmployerRate);
        Set(VarWageFloor, cfg.MinContributionSalary ?? 0m);
        Set(VarWageCeiling, cfg.MaxContributionSalary ?? 0m);
        Set(VarFixedContribution, cfg.FixedContribution);
        Set(VarExcludeGpssaCovered, cfg.ExcludeGpssaCovered ? 1m : 0m);
        Set(VarEmployeeIsGpssaCovered, 0m);
    }

    public static GlobalPayrollEmployerPensionSimulationBreakdownDto ComputeBreakdown(
        IReadOnlyDictionary<string, decimal> inputs,
        EmployerPensionConfiguration cfg,
        decimal? astEvaluatedResult)
    {
        var salaryVar = string.IsNullOrWhiteSpace(cfg.SalaryBaseVariable)
            ? "Salary.Basic"
            : cfg.SalaryBaseVariable;

        var inputSalary = inputs.TryGetValue("Salary.ContributionAccountSalary", out var cs) && cs > 0m
            ? cs
            : (inputs.TryGetValue(salaryVar, out var sb) && sb > 0m
                ? sb
                : (inputs.TryGetValue("Salary.Basic", out var b) ? Math.Max(0m, b) : 0m));

        var floor = cfg.MinContributionSalary ?? 0m;
        var ceiling = cfg.MaxContributionSalary ?? 0m;

        var clampedByMin = floor > 0m && inputSalary < floor;
        var usedSalary = floor > 0m ? Math.Max(inputSalary, floor) : inputSalary;
        var clampedByMax = ceiling > 0m && usedSalary > ceiling;
        if (ceiling > 0m)
            usedSalary = Math.Min(usedSalary, ceiling);

        var isGpssaCovered = inputs.TryGetValue(VarEmployeeIsGpssaCovered, out var gc) && gc > 0m;
        var excludedByGpssa = cfg.ExcludeGpssaCovered && isGpssaCovered;

        decimal computedAmount;
        if (excludedByGpssa)
        {
            computedAmount = 0m;
        }
        else if (astEvaluatedResult.HasValue)
        {
            computedAmount = Round2(Math.Max(0m, astEvaluatedResult.Value));
        }
        else if (string.Equals(cfg.CalculationMethod, "Fixed", StringComparison.OrdinalIgnoreCase))
        {
            computedAmount = Round2(cfg.FixedContribution);
        }
        else
        {
            computedAmount = Round2((usedSalary * cfg.EmployerRate) / 100m);
        }

        var notes = excludedByGpssa
            ? "Employee is covered under GPSSA — Employer Pension skipped to prevent duplicate employer pension contribution. Employee Net Pay impact: AED 0.00."
            : "Employer Liability only — included in employer cost and never deducted from employee Net Pay (AED 0.00 employee deduction).";

        return new GlobalPayrollEmployerPensionSimulationBreakdownDto(
            CalculationMethod: cfg.CalculationMethod,
            SalaryBaseVariable: salaryVar,
            InputSalary: Round2(inputSalary),
            MinContributionSalary: cfg.MinContributionSalary,
            MaxContributionSalary: cfg.MaxContributionSalary,
            UsedContributionSalary: Round2(usedSalary),
            ClampedByMin: clampedByMin,
            ClampedByMax: clampedByMax,
            EmployerRate: cfg.EmployerRate,
            FixedContribution: Round2(cfg.FixedContribution),
            EmployerContribution: computedAmount,
            ExcludeGpssaCovered: cfg.ExcludeGpssaCovered,
            EmployeeCoveredUnderGpssa: isGpssaCovered,
            ExcludedByGpssa: excludedByGpssa,
            IsEmployerLiability: true,
            EmployerCostImpact: computedAmount,
            EmployeeNetPayImpact: 0m,
            Notes: notes);
    }

    private static decimal Round2(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
