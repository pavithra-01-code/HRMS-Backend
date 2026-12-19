#nullable enable
using System.Globalization;
using System.Text.Json;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.Mapping;

/// <summary>
/// Maps India V1 (pay.*) configuration into Global Payroll (gp.*) as Draft.
/// Idempotent: skips when a gp record with the same Code already exists for the company.
/// Does not modify India V1 tables or overwrite existing GP records.
/// </summary>
public interface IGlobalPayrollIndiaConfigurationMapper
{
    Task<IndiaConfigurationMapPreviewDto> PreviewAsync(
        IndiaConfigurationMapRequest? request = null,
        CancellationToken ct = default);

    Task<IndiaConfigurationMapResultDto> MapAsync(
        IndiaConfigurationMapRequest? request = null,
        CancellationToken ct = default);
}

public sealed class GlobalPayrollIndiaConfigurationMapper(
    HrmsDbContext db,
    ICurrentUserCompanyScope scope) : IGlobalPayrollIndiaConfigurationMapper
{
    public static readonly string[] ComponentCodes =
    [
        "BASIC", "HRA", "LTA", "SPECIAL", "OTHER_EARN",
        "PF", "ESI", "PT", "VPF", "TDS", "OTHER_DED",
    ];

    public static readonly string[] FormulaCodes =
        ["BASIC_PCT", "HRA_PCT", "LTA_FIXED", "SPECIAL_BALANCE", "PF_EE_IN", "ESI_EE_IN", "PT_EE_TN"];

    public static readonly string[] StructureCodes =
        ["AETRAM-STD", "STR-STAFF", "STR-LEAD", "STR-INTERN"];

    public static readonly string[] StatutoryTargetCodes =
        ["PF-IN", "ESI-IN", "PT-TN"];

    static readonly Dictionary<string, string> ComponentFormulaRefs =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["BASIC"] = "BASIC_PCT",
            ["HRA"] = "HRA_PCT",
            ["LTA"] = "LTA_FIXED",
            ["SPECIAL"] = "SPECIAL_BALANCE",
            ["PF"] = "PF-IN",
            ["ESI"] = "ESI-IN",
            ["PT"] = "PT-TN",
        };

    static readonly Dictionary<string, string> DefaultStatutoryByRuleType =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["PF"] = "PF-IN",
            ["ESI"] = "ESI-IN",
            ["PT"] = "PT-TN",
        };

    const string DraftStatus = "Draft";
    const string DefaultPolicyCode = "POL-PAY-IN";
    const string CountryCode = "IN";
    const string CurrencyCode = "INR";

    public async Task<IndiaConfigurationMapPreviewDto> PreviewAsync(
        IndiaConfigurationMapRequest? request = null,
        CancellationToken ct = default)
    {
        var plan = await BuildPlanAsync(ct);
        return new IndiaConfigurationMapPreviewDto(
            plan.ComponentsFound,
            plan.FormulasDerivable,
            plan.StatutoryFound,
            plan.StructuresFound,
            plan.PoliciesFound,
            plan.ToCreate.Count,
            plan.Existing.Count,
            plan.ToCreate,
            plan.Existing,
            plan.MappedKeys,
            plan.Warnings);
    }

    public async Task<IndiaConfigurationMapResultDto> MapAsync(
        IndiaConfigurationMapRequest? request = null,
        CancellationToken ct = default)
    {
        var plan = await BuildPlanAsync(ct);
        var created = new List<string>();
        var skipped = new List<string>(plan.Existing);
        var warnings = new List<string>(plan.Warnings);

        // Create each target independently so a missing formula/statutory table cannot
        // roll back already-mapped components from India Payroll.
        foreach (var key in plan.ToCreate)
        {
            try
            {
                if (key.StartsWith("Component:", StringComparison.OrdinalIgnoreCase))
                {
                    var code = key["Component:".Length..];
                    if (!plan.SourceComponents.TryGetValue(code, out var src))
                    {
                        warnings.Add($"Component '{code}' disappeared before apply; skipped.");
                        skipped.Add(key);
                        continue;
                    }

                    if (await GlobalPayrollTenantQuery.PayrollComponents(db, scope)
                            .AsNoTracking()
                            .AnyAsync(c => c.Code == code, ct))
                    {
                        skipped.Add(key);
                        continue;
                    }

                    await CreateComponentAsync(src, ct);
                    created.Add(key);
                }
                else if (key.StartsWith("Formula:", StringComparison.OrdinalIgnoreCase))
                {
                    var code = key["Formula:".Length..];
                    if (!plan.FormulaDefs.TryGetValue(code, out var def))
                    {
                        warnings.Add($"Formula '{code}' could not be derived; skipped.");
                        skipped.Add(key);
                        continue;
                    }

                    if (await GlobalPayrollTenantQuery.Formulas(db, scope)
                            .AsNoTracking()
                            .AnyAsync(f => f.Code == code, ct))
                    {
                        skipped.Add(key);
                        continue;
                    }

                    await CreateFormulaAsync(def, ct);
                    created.Add(key);
                }
                else if (key.StartsWith("Statutory:", StringComparison.OrdinalIgnoreCase))
                {
                    var code = key["Statutory:".Length..];
                    if (!plan.SourceStatutory.TryGetValue(code, out var src))
                    {
                        warnings.Add($"Statutory '{code}' disappeared before apply; skipped.");
                        skipped.Add(key);
                        continue;
                    }

                    if (await GlobalPayrollTenantQuery.StatutoryRules(db, scope)
                            .AsNoTracking()
                            .AnyAsync(r => r.Code == code, ct))
                    {
                        skipped.Add(key);
                        continue;
                    }

                    await CreateStatutoryAsync(src, code, ct);
                    created.Add(key);
                }
                else if (key.StartsWith("Structure:", StringComparison.OrdinalIgnoreCase))
                {
                    var code = key["Structure:".Length..];
                    if (!plan.SourceStructures.TryGetValue(code, out var src))
                    {
                        warnings.Add($"Structure '{code}' disappeared before apply; skipped.");
                        skipped.Add(key);
                        continue;
                    }

                    if (await GlobalPayrollTenantQuery.SalaryStructures(db, scope)
                            .AsNoTracking()
                            .AnyAsync(s => s.Code == code, ct))
                    {
                        skipped.Add(key);
                        continue;
                    }

                    await CreateStructureAsync(src, ct);
                    created.Add(key);
                }
                else if (key.StartsWith("Policy:", StringComparison.OrdinalIgnoreCase))
                {
                    var code = key["Policy:".Length..];
                    plan.SourcePolicies.TryGetValue(code, out var src);
                    await CreatePolicyAsync(code, src, warnings, ct);
                    created.Add(key);
                }
            }
            catch (Exception ex)
            {
                warnings.Add($"{key} failed: {ex.GetBaseException().Message}");
                skipped.Add(key);
                // Clear a failed EF change-tracker state so the next target can still save.
                foreach (var entry in db.ChangeTracker.Entries().Where(e => e.State != EntityState.Unchanged).ToList())
                    entry.State = EntityState.Detached;
            }
        }

        return new IndiaConfigurationMapResultDto(
            created.Count,
            skipped.Count,
            created,
            skipped,
            plan.MappedKeys,
            warnings);
    }

    async Task<MapPlan> BuildPlanAsync(CancellationToken ct)
    {
        var warnings = new List<string>();
        var toCreate = new List<string>();
        var existing = new List<string>();
        var mappedKeys = new List<string>();

        // Same entry point as ops/payroll/configuration ListComponents — ensure live India
        // catalog exists for this company, without modifying AetramPayrollCatalog itself.
        await AetramPayrollCatalog.EnsureAsync(db, scope.CompanyId, ct);

        var sourceComponents = await LoadSourceComponentsAsync(warnings, ct);
        var sourceStatutory = await LoadSourceStatutoryAsync(warnings, ct);
        var sourceStructures = await LoadSourceStructuresAsync(warnings, ct);
        var sourcePolicies = await LoadSourcePoliciesAsync(ct);
        var formulaDefs = BuildFormulaDefs(sourceComponents, warnings);

        var componentCodes = sourceComponents.Keys.ToList();
        var existingComponents = componentCodes.Count == 0
            ? []
            : await GlobalPayrollTenantQuery.PayrollComponents(db, scope)
                .AsNoTracking()
                .Where(c => componentCodes.Contains(c.Code))
                .Select(c => c.Code)
                .ToListAsync(ct);
        var existingComponentSet = existingComponents.ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var code in componentCodes.OrderBy(c => c, StringComparer.OrdinalIgnoreCase))
        {
            var key = $"Component:{code}";
            mappedKeys.Add(key);
            if (existingComponentSet.Contains(code))
                existing.Add(key);
            else
                toCreate.Add(key);
        }

        var formulaCodes = formulaDefs.Keys.ToList();
        var existingFormulas = formulaCodes.Count == 0
            ? []
            : await GlobalPayrollTenantQuery.Formulas(db, scope)
                .AsNoTracking()
                .Where(f => formulaCodes.Contains(f.Code))
                .Select(f => f.Code)
                .ToListAsync(ct);
        var existingFormulaSet = existingFormulas.ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var code in formulaCodes.OrderBy(c => c, StringComparer.OrdinalIgnoreCase))
        {
            var key = $"Formula:{code}";
            mappedKeys.Add(key);
            if (existingFormulaSet.Contains(code))
                existing.Add(key);
            else
                toCreate.Add(key);
        }

        var statutoryCodes = sourceStatutory.Keys.ToList();
        var existingStatutory = statutoryCodes.Count == 0
            ? []
            : await GlobalPayrollTenantQuery.StatutoryRules(db, scope)
                .AsNoTracking()
                .Where(r => statutoryCodes.Contains(r.Code))
                .Select(r => r.Code)
                .ToListAsync(ct);
        var existingStatutorySet = existingStatutory.ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var code in sourceStatutory.Keys.OrderBy(c => c, StringComparer.OrdinalIgnoreCase))
        {
            var key = $"Statutory:{code}";
            mappedKeys.Add(key);
            if (existingStatutorySet.Contains(code))
                existing.Add(key);
            else
                toCreate.Add(key);
        }

        var structureCodes = sourceStructures.Keys.ToList();
        var existingStructures = structureCodes.Count == 0
            ? []
            : await GlobalPayrollTenantQuery.SalaryStructures(db, scope)
                .AsNoTracking()
                .Where(s => structureCodes.Contains(s.Code))
                .Select(s => s.Code)
                .ToListAsync(ct);
        var existingStructureSet = existingStructures.ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var code in structureCodes.OrderBy(c => c, StringComparer.OrdinalIgnoreCase))
        {
            var key = $"Structure:{code}";
            mappedKeys.Add(key);
            if (existingStructureSet.Contains(code))
                existing.Add(key);
            else
                toCreate.Add(key);
        }

        // Policies: only real India payroll policies. Do not invent a placeholder policy.
        var policyTargets = new Dictionary<string, PayrollPolicy?>(StringComparer.OrdinalIgnoreCase);
        foreach (var (code, policy) in sourcePolicies)
            policyTargets[code] = policy;
        if (policyTargets.Count == 0)
            warnings.Add("No pay.PayrollPolicy found for this company; no Global Payroll policy was created.");

        var policyCodes = policyTargets.Keys.ToList();
        var existingPolicies = await GlobalPayrollTenantQuery.PayrollPolicies(db, scope)
            .AsNoTracking()
            .Where(p => policyCodes.Contains(p.Code))
            .Select(p => p.Code)
            .ToListAsync(ct);
        var existingPolicySet = existingPolicies.ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var code in policyTargets.Keys)
        {
            var key = $"Policy:{code}";
            mappedKeys.Add(key);
            if (existingPolicySet.Contains(code))
                existing.Add(key);
            else
                toCreate.Add(key);
        }

        return new MapPlan(
            sourceComponents,
            sourceStatutory,
            sourceStructures,
            policyTargets,
            formulaDefs,
            toCreate,
            existing,
            mappedKeys,
            warnings,
            sourceComponents.Count,
            formulaDefs.Count,
            sourceStatutory.Count,
            sourceStructures.Count,
            policyTargets.Count);
    }

    async Task<Dictionary<string, PayrollComponent>> LoadSourceComponentsAsync(
        List<string> warnings,
        CancellationToken ct)
    {
        var rows = await db.PayrollComponents.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => c.CompanyId == scope.CompanyId && !c.IsDeleted)
            .ToListAsync(ct);

        var byCode = rows
            .GroupBy(c => c.Code, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        if (byCode.Count == 0)
            warnings.Add("No pay.PayrollComponent rows for this company; nothing to map.");

        return byCode;
    }

    async Task<Dictionary<string, PayrollStatutoryRule>> LoadSourceStatutoryAsync(
        List<string> warnings,
        CancellationToken ct)
    {
        var rows = await db.PayrollStatutoryRules.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r => r.CompanyId == scope.CompanyId && !r.IsDeleted)
            .ToListAsync(ct);

        var result = new Dictionary<string, PayrollStatutoryRule>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in rows)
        {
            if (string.IsNullOrWhiteSpace(row.RuleCode))
            {
                warnings.Add($"Statutory rule id {row.Id} has no RuleCode; skipped.");
                continue;
            }

            if (result.ContainsKey(row.RuleCode))
                continue;

            var targetCode = row.RuleCode;
            result[targetCode] = row;

            if (row.EmployeeRate is null && !string.Equals(row.RuleType, "PT", StringComparison.OrdinalIgnoreCase))
                warnings.Add($"Statutory {targetCode}: EmployeeRate is null on source (MappedFrom:pay.PayrollStatutoryRule:{row.RuleCode}).");
            if (row.EmployerRate is null &&
                (string.Equals(row.RuleType, "PF", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(row.RuleType, "ESI", StringComparison.OrdinalIgnoreCase)))
                warnings.Add($"Statutory {targetCode}: EmployerRate is null on source — not invented.");
        }

        return result;
    }

    async Task<Dictionary<string, SalaryStructure>> LoadSourceStructuresAsync(
        List<string> warnings,
        CancellationToken ct)
    {
        var rows = await db.SalaryStructures.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => s.CompanyId == scope.CompanyId && !s.IsDeleted)
            .ToListAsync(ct);

        var structureIds = rows.Select(s => s.Id).ToList();
        var lines = await db.SalaryStructureComponents.IgnoreQueryFilters()
            .AsNoTracking()
            .Include(l => l.PayrollComponent)
            .Where(l => l.CompanyId == scope.CompanyId && !l.IsDeleted && structureIds.Contains(l.SalaryStructureId))
            .ToListAsync(ct);

        foreach (var structure in rows)
        {
            structure.SalaryStructureComponents = lines
                .Where(l => l.SalaryStructureId == structure.Id)
                .ToList();
        }

        var byCode = rows
            .GroupBy(s => s.Code, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        return byCode;
    }

    async Task<Dictionary<string, PayrollPolicy?>> LoadSourcePoliciesAsync(CancellationToken ct)
    {
        // Only India (INR) payroll policies required by the mapped components/structures.
        var rows = await db.PayrollPolicies.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(p =>
                p.CompanyId == scope.CompanyId &&
                !p.IsDeleted &&
                p.CurrencyCode == CurrencyCode)
            .OrderBy(p => p.Id)
            .ToListAsync(ct);

        var result = new Dictionary<string, PayrollPolicy?>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            if (!result.ContainsKey(row.Code))
                result[row.Code] = row;
        }

        return result;
    }

    static Dictionary<string, FormulaDef> BuildFormulaDefs(
        IReadOnlyDictionary<string, PayrollComponent> components,
        List<string> warnings)
    {
        var result = new Dictionary<string, FormulaDef>(StringComparer.OrdinalIgnoreCase);

        foreach (var component in components.Values.OrderBy(c => c.DisplayOrder).ThenBy(c => c.Code, StringComparer.OrdinalIgnoreCase))
        {
            var formulaCode = FormulaCodeFor(component);
            if (formulaCode is null)
            {
                if (string.Equals(component.FormulaType, "PercentOf", StringComparison.OrdinalIgnoreCase) &&
                    component.Percentage is null)
                    warnings.Add($"Formula for {component.Code}: Percentage is null; component mapped without a formula.");
                else if (string.Equals(component.FormulaType, "FixedAmount", StringComparison.OrdinalIgnoreCase) &&
                         component.DefaultAmount is null)
                    warnings.Add($"Formula for {component.Code}: DefaultAmount is null; component mapped without a formula.");
                continue;
            }

            if (result.ContainsKey(formulaCode))
                continue;

            FormulaNode ast;
            string preview;
            if (string.Equals(component.Code, "SPECIAL", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(component.FormulaType, "Balance", StringComparison.OrdinalIgnoreCase))
            {
                ast = BuildSpecialBalanceAst();
                preview = "Salary.Base - Component.BASIC - Component.HRA - Component.LTA";
            }
            else if (string.Equals(component.FormulaType, "PercentOf", StringComparison.OrdinalIgnoreCase) &&
                     component.Percentage is decimal pct)
            {
                ast = BuildPercentOfBaseAst(pct, component.PercentageOf);
                var baseName = BaseVariableName(component.PercentageOf);
                preview = $"{baseName} * {pct.ToString(CultureInfo.InvariantCulture)} / 100";
            }
            else if (string.Equals(component.FormulaType, "FixedAmount", StringComparison.OrdinalIgnoreCase) &&
                     component.DefaultAmount is decimal amount)
            {
                ast = new LiteralNode { Number = amount };
                preview = amount.ToString(CultureInfo.InvariantCulture);
            }
            else if (string.Equals(component.FormulaType, "Balance", StringComparison.OrdinalIgnoreCase))
            {
                ast = new VariableNode { Name = "Salary.Base" };
                preview = "Salary.Base (balance — source has no expression)";
                warnings.Add($"Formula {formulaCode}: source {component.Code} is Balance without an expression; mapped as Salary.Base.");
            }
            else
            {
                continue;
            }

            result[formulaCode] = new FormulaDef(
                formulaCode,
                $"{component.Name} ({component.FormulaType})",
                component.Code,
                FormulaNode.Serialize(ast),
                preview,
                $"MappedFrom:pay.PayrollComponent:{component.Code}");
        }

        // Employee PF Formula Builder AST mapped to statutory rule PF-IN (not component PF).
        // Always seed with India V1 map so Statutory Rules can own the calculation expression.
        if (!result.ContainsKey(GlobalPayrollIndiaPfFormula.FormulaCode))
        {
            result[GlobalPayrollIndiaPfFormula.FormulaCode] = new FormulaDef(
                GlobalPayrollIndiaPfFormula.FormulaCode,
                "Employee PF (PF-IN)",
                GlobalPayrollIndiaPfFormula.MappedStatutoryRuleCode,
                GlobalPayrollIndiaPfFormula.SerializeEmployeePfAst(),
                GlobalPayrollIndiaPfFormula.ExpressionPreview,
                "MappedFrom:statutory:PF-IN | rates from Config.PF.* / Statutory Rules");
        }

        if (!result.ContainsKey(GlobalPayrollIndiaEsiFormula.FormulaCode))
        {
            result[GlobalPayrollIndiaEsiFormula.FormulaCode] = new FormulaDef(
                GlobalPayrollIndiaEsiFormula.FormulaCode,
                "Employee ESI (ESI-IN)",
                GlobalPayrollIndiaEsiFormula.MappedStatutoryRuleCode,
                GlobalPayrollIndiaEsiFormula.SerializeEmployeeEsiAst(),
                GlobalPayrollIndiaEsiFormula.ExpressionPreview,
                "MappedFrom:statutory:ESI-IN | rates from Config.ESI.* / Statutory Rules");
        }

        if (!result.ContainsKey(GlobalPayrollIndiaPtHalfYearly.FormulaCode))
        {
            result[GlobalPayrollIndiaPtHalfYearly.FormulaCode] = new FormulaDef(
                GlobalPayrollIndiaPtHalfYearly.FormulaCode,
                "Employee PT (PT-TN)",
                GlobalPayrollIndiaPtHalfYearly.MappedStatutoryRuleCode,
                GlobalPayrollIndiaPtHalfYearly.SerializeEmployeePtAst(),
                GlobalPayrollIndiaPtHalfYearly.ExpressionPreview,
                "MappedFrom:statutory:PT-TN | half-yearly FLOOR(liability/6) from Statutory slabs");
        }

        return result;
    }

    static string? FormulaCodeFor(PayrollComponent src)
    {
        if (string.Equals(src.Code, "BASIC", StringComparison.OrdinalIgnoreCase) && src.Percentage is not null)
            return "BASIC_PCT";
        if (string.Equals(src.Code, "HRA", StringComparison.OrdinalIgnoreCase) && src.Percentage is not null)
            return "HRA_PCT";
        if (string.Equals(src.Code, "LTA", StringComparison.OrdinalIgnoreCase) && src.DefaultAmount is not null)
            return "LTA_FIXED";
        if (string.Equals(src.Code, "SPECIAL", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(src.FormulaType, "Balance", StringComparison.OrdinalIgnoreCase))
            return "SPECIAL_BALANCE";
        if (string.Equals(src.FormulaType, "PercentOf", StringComparison.OrdinalIgnoreCase) && src.Percentage is not null)
            return $"{src.Code}_PCT";
        if (string.Equals(src.FormulaType, "FixedAmount", StringComparison.OrdinalIgnoreCase) && src.DefaultAmount is not null)
            return $"{src.Code}_FIXED";
        if (string.Equals(src.FormulaType, "Balance", StringComparison.OrdinalIgnoreCase))
            return $"{src.Code}_BALANCE";
        if (string.Equals(src.FormulaType, "Statutory", StringComparison.OrdinalIgnoreCase))
        {
            if (ComponentFormulaRefs.TryGetValue(src.Code, out var statutoryRef))
                return statutoryRef;
        }

        return null;
    }

    static string BaseVariableName(string? percentageOf)
    {
        if (string.IsNullOrWhiteSpace(percentageOf) ||
            percentageOf.Equals("MASTER", StringComparison.OrdinalIgnoreCase) ||
            percentageOf.Equals("GROSS", StringComparison.OrdinalIgnoreCase) ||
            percentageOf.Equals("CTC", StringComparison.OrdinalIgnoreCase))
            return "Salary.Base";
        return $"Component.{percentageOf.Trim().ToUpperInvariant()}";
    }

    static FormulaNode BuildPercentOfBaseAst(decimal percentage, string? percentageOf) =>
        new BinaryOpNode
        {
            Operator = "*",
            Left = new VariableNode { Name = BaseVariableName(percentageOf) },
            Right = new BinaryOpNode
            {
                Operator = "/",
                Left = new LiteralNode { Number = percentage },
                Right = new LiteralNode { Number = 100 },
            },
        };

    static FormulaNode BuildSpecialBalanceAst() =>
        new BinaryOpNode
        {
            Operator = "-",
            Left = new BinaryOpNode
            {
                Operator = "-",
                Left = new BinaryOpNode
                {
                    Operator = "-",
                    Left = new VariableNode { Name = "Salary.Base" },
                    Right = new VariableNode { Name = "Component.BASIC" },
                },
                Right = new VariableNode { Name = "Component.HRA" },
            },
            Right = new VariableNode { Name = "Component.LTA" },
        };

    async Task CreateComponentAsync(PayrollComponent src, CancellationToken ct)
    {
        var formulaRef = FormulaCodeFor(src);

        var category = MapCategory(src.ComponentType);
        var description =
            $"MappedFrom:pay.PayrollComponent:{src.Code}" +
            $" | FormulaType={src.FormulaType}" +
            (src.Percentage is decimal p
                ? $" | Percentage={p.ToString(CultureInfo.InvariantCulture)}"
                : string.Empty) +
            (src.DefaultAmount is decimal a
                ? $" | DefaultAmount={a.ToString(CultureInfo.InvariantCulture)}"
                : string.Empty);

        var component = new GpPayrollComponent
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            Code = src.Code,
            Name = src.Name,
            Description = description,
            Category = category,
            Status = DraftStatus,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
            VersionNo = [],
        };
        db.GpPayrollComponents.Add(component);
        await db.SaveChangesAsync(ct);

        var version = new GpPayrollComponentVersion
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            ComponentId = component.Id,
            VersionLabel = "v0.1",
            Status = DraftStatus,
            CalculationType = src.FormulaType,
            FormulaReference = formulaRef,
            CalculationBase = src.PercentageOf,
            Taxability = src.IsTaxable ? "Taxable" : "NonTaxable",
            ProrationRule = src.IsProratable ? "Proratable" : "NotProratable",
            CountryApplicabilityJson = JsonSerializer.Serialize(new[] { CountryCode }),
            EffectiveFrom = src.EffectiveFrom,
            EffectiveTo = src.EffectiveTo,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
            VersionNo = [],
        };
        db.GpPayrollComponentVersions.Add(version);
        await db.SaveChangesAsync(ct);

        component.CurrentVersionId = version.Id;
        await db.SaveChangesAsync(ct);
    }

    async Task CreateFormulaAsync(FormulaDef def, CancellationToken ct)
    {
        var formula = new GpPayrollFormula
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            Code = def.Code,
            Name = def.Name,
            FormulaType = "Arithmetic",
            MappedComponentCode = def.MappedComponentCode,
            Status = DraftStatus,
            CountryCode = CountryCode,
            CurrencyCode = CurrencyCode,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
            IsActive = true,
            VersionNo = [],
        };
        db.GpPayrollFormulas.Add(formula);
        await db.SaveChangesAsync(ct);

        var version = new GpPayrollFormulaVersion
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            FormulaId = formula.Id,
            VersionLabel = "v0.1",
            Status = DraftStatus,
            AstJson = def.AstJson,
            ExpressionPreview = def.ExpressionPreview,
            ReturnType = "Decimal",
            Precision = 2,
            Rounding = "HalfUp",
            EffectiveFrom = new DateOnly(DateTime.UtcNow.Year, 1, 1),
            Notes = def.Notes,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
            VersionNo = [],
        };
        db.GpPayrollFormulaVersions.Add(version);
        await db.SaveChangesAsync(ct);

        formula.CurrentVersionId = version.Id;
        await db.SaveChangesAsync(ct);
    }

    async Task CreateStatutoryAsync(PayrollStatutoryRule src, string targetCode, CancellationToken ct)
    {
        var rule = new GpStatutoryRule
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            Code = targetCode,
            Name = src.Name,
            Description = $"MappedFrom:pay.PayrollStatutoryRule:{src.RuleCode}",
            CountryCode = CountryCode,
            RuleType = src.RuleType,
            Status = DraftStatus,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
            VersionNo = [],
        };
        db.GpStatutoryRules.Add(rule);
        await db.SaveChangesAsync(ct);

        // Preserve bands / eligibility / months as JSON — do not invent values.
        var ratesPayload = new Dictionary<string, object?>();
        if (src.MinSalary is decimal minSal)
            ratesPayload["minSalary"] = minSal;
        if (src.MaxSalary is decimal maxSal)
            ratesPayload["maxSalary"] = maxSal;
        if (!string.IsNullOrWhiteSpace(src.State))
            ratesPayload["state"] = src.State;
        if (!string.IsNullOrWhiteSpace(src.DeductionMonths))
            ratesPayload["deductionMonths"] = src.DeductionMonths;
        if (!string.IsNullOrWhiteSpace(src.SourceReference))
            ratesPayload["sourceReference"] = src.SourceReference;
        if (src.FixedAmount is decimal fixedAmt)
            ratesPayload["fixedAmount"] = fixedAmt;

        string? slabsJson = null;
        if (!string.IsNullOrWhiteSpace(src.BandsCsv))
        {
            slabsJson = BuildSlabsJsonFromBandsCsv(src.BandsCsv);
            ratesPayload["bandsCsv"] = src.BandsCsv;
        }

        var version = new GpStatutoryRuleVersion
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            RuleId = rule.Id,
            VersionLabel = "v0.1",
            Status = DraftStatus,
            EmployeeRate = src.EmployeeRate,
            EmployerRate = src.EmployerRate,
            WageCeiling = src.MaxSalary,
            ContributionCeiling = src.FixedAmount,
            RatesJson = ratesPayload.Count > 0
                ? JsonSerializer.Serialize(ratesPayload)
                : null,
            SlabsJson = slabsJson,
            Notes =
                $"MappedFrom:pay.PayrollStatutoryRule:{src.RuleCode}" +
                (string.IsNullOrWhiteSpace(src.Notes) ? string.Empty : $" | {src.Notes}") +
                (string.IsNullOrWhiteSpace(src.DeductionMonths)
                    ? string.Empty
                    : $" | DeductionMonths={src.DeductionMonths}") +
                (string.IsNullOrWhiteSpace(src.BandsCsv)
                    ? string.Empty
                    : " | BandsCsv preserved in SlabsJson/RatesJson"),
            EffectiveFrom = src.EffectiveFrom,
            EffectiveTo = src.EffectiveTo,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
            VersionNo = [],
        };
        db.GpStatutoryRuleVersions.Add(version);
        await db.SaveChangesAsync(ct);

        rule.CurrentVersionId = version.Id;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Converts India V1 BandsCsv (min:max:amount|...) into SlabsJson array.
    /// Unsupported/malformed segments are kept as raw entries — values are never invented.
    /// </summary>
    static string BuildSlabsJsonFromBandsCsv(string bandsCsv)
    {
        var slabs = new List<Dictionary<string, object?>>();
        foreach (var segment in bandsCsv.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = segment.Split(':', StringSplitOptions.None);
            if (parts.Length < 3)
            {
                slabs.Add(new Dictionary<string, object?> { ["raw"] = segment });
                continue;
            }

            decimal? ParseDec(string s) =>
                decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out var d)
                    ? d
                    : null;

            slabs.Add(new Dictionary<string, object?>
            {
                ["min"] = string.IsNullOrWhiteSpace(parts[0]) ? null : ParseDec(parts[0]),
                ["max"] = string.IsNullOrWhiteSpace(parts[1]) ? null : ParseDec(parts[1]),
                ["amount"] = string.IsNullOrWhiteSpace(parts[2]) ? null : ParseDec(parts[2]),
                ["raw"] = segment,
            });
        }

        return JsonSerializer.Serialize(slabs);
    }

    async Task CreateStructureAsync(SalaryStructure src, CancellationToken ct)
    {
        var structure = new GpSalaryStructure
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            Code = src.Code,
            Name = src.Name,
            Description =
                $"MappedFrom:pay.SalaryStructure:{src.Code}" +
                $" | Currency={src.CurrencyCode}" +
                (string.IsNullOrWhiteSpace(src.PayStyle) ? string.Empty : $" | PayStyle={src.PayStyle}") +
                (src.GrossSalary is decimal g
                    ? $" | GrossSalary={g.ToString(CultureInfo.InvariantCulture)}"
                    : string.Empty),
            CountryCode = CountryCode,
            SalaryBasis = string.IsNullOrWhiteSpace(src.PayStyle) ? "Monthly" : src.PayStyle,
            Status = DraftStatus,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
            VersionNo = [],
        };
        db.GpSalaryStructures.Add(structure);
        await db.SaveChangesAsync(ct);

        var version = new GpSalaryStructureVersion
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            StructureId = structure.Id,
            VersionLabel = "v0.1",
            Status = DraftStatus,
            EffectiveFrom = src.EffectiveFrom,
            EffectiveTo = src.EffectiveTo,
            Notes = $"MappedFrom:pay.SalaryStructure:{src.Code}",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
            VersionNo = [],
        };
        db.GpSalaryStructureVersions.Add(version);
        await db.SaveChangesAsync(ct);

        var lines = src.SalaryStructureComponents
            .Where(l => !l.IsDeleted)
            .OrderBy(l => l.DisplayOrder)
            .ThenBy(l => l.Id)
            .ToList();

        var sort = 1;
        foreach (var line in lines)
        {
            var component = line.PayrollComponent;
            var componentCode = component?.Code;
            if (string.IsNullOrWhiteSpace(componentCode))
                continue;

            var (lineType, formulaRef) = ResolveStructureLineType(line, component);
            db.GpSalaryStructureLines.Add(new GpSalaryStructureLine
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                StructureVersionId = version.Id,
                ComponentCode = componentCode,
                ComponentName = component?.Name,
                LineType = lineType,
                FormulaReference = formulaRef,
                FixedAmount = line.OverrideAmount,
                PercentOfBase = line.OverridePercentage,
                PercentBase = line.OverridePercentageOf,
                SortOrder = line.DisplayOrder > 0 ? line.DisplayOrder : sort,
                VersionNo = [],
            });
            sort++;
        }

        await db.SaveChangesAsync(ct);
        structure.CurrentVersionId = version.Id;
        await db.SaveChangesAsync(ct);
    }

    static (string LineType, string? FormulaReference) ResolveStructureLineType(
        SalaryStructureComponent line,
        PayrollComponent? component)
    {
        var overrideType = line.OverrideFormulaType ?? component?.FormulaType;

        if (line.OverridePercentage is not null)
            return ("Percent", null);

        if (line.OverrideAmount is not null)
            return ("Fixed", null);

        if (string.Equals(overrideType, "Statutory", StringComparison.OrdinalIgnoreCase))
        {
            var statutoryRef = component is null ? null : FormulaCodeFor(component);
            return ("Statutory", statutoryRef);
        }

        if (string.Equals(overrideType, "PercentOf", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(overrideType, "Balance", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(overrideType, "FixedAmount", StringComparison.OrdinalIgnoreCase))
        {
            var formulaRef = component is null ? null : FormulaCodeFor(component);
            if (string.Equals(overrideType, "FixedAmount", StringComparison.OrdinalIgnoreCase) && line.OverrideAmount is null && formulaRef is null)
                return ("Fixed", null);
            if (formulaRef is not null && line.OverrideAmount is null && line.OverridePercentage is null)
                return (string.Equals(overrideType, "FixedAmount", StringComparison.OrdinalIgnoreCase) ? "Fixed" : "Formula", formulaRef);
        }

        if (string.Equals(overrideType, "FixedAmount", StringComparison.OrdinalIgnoreCase))
            return ("Fixed", null);

        return ("Fixed", null);
    }

    async Task CreatePolicyAsync(
        string code,
        PayrollPolicy? src,
        List<string> warnings,
        CancellationToken ct)
    {
        string name;
        string? description;
        string? frequency;
        string? lopRule;
        string? rounding;
        int? cutoff;
        DateOnly? effectiveFrom;
        DateOnly? effectiveTo;
        string notes;

        if (src is not null)
        {
            name = src.Name;
            description = $"MappedFrom:pay.PayrollPolicy:{src.Code}";
            frequency = src.PayFrequency;
            lopRule = src.LopMode;
            rounding = src.RoundingMode;
            cutoff = src.AttendanceCutoffDay;
            effectiveFrom = src.EffectiveFrom;
            effectiveTo = src.EffectiveTo;
            notes =
                $"MappedFrom:pay.PayrollPolicy:{src.Code}" +
                $" | LopWageBase={src.LopWageBase}" +
                (src.LopDenominatorDays is decimal d
                    ? $" | LopDenominatorDays={d.ToString(CultureInfo.InvariantCulture)}"
                    : string.Empty);
        }
        else
        {
            name = "India Monthly Payroll Policy";
            description = "Draft POL-PAY-IN created because no pay.PayrollPolicy existed; structural defaults only.";
            frequency = "Monthly";
            lopRule = "ProratedEarnings";
            rounding = "HalfUp";
            cutoff = null;
            effectiveFrom = new DateOnly(DateTime.UtcNow.Year, 1, 1);
            effectiveTo = null;
            notes = "MappedFrom:defaults (no pay.PayrollPolicy) — no statutory rates invented.";
            warnings.Add("Created POL-PAY-IN with structural defaults only (no source PayrollPolicy row).");
        }

        var policy = new GpPayrollPolicy
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            Code = code,
            Name = name,
            Description = description,
            CountryCode = CountryCode,
            Status = DraftStatus,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
            VersionNo = [],
        };
        db.GpPayrollPolicies.Add(policy);
        await db.SaveChangesAsync(ct);

        var version = new GpPayrollPolicyVersion
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            PolicyId = policy.Id,
            VersionLabel = "v0.1",
            Status = DraftStatus,
            PayrollFrequency = frequency,
            ProrationRule = "CalendarDays",
            LopRule = lopRule,
            RoundingRule = rounding,
            CutoffDay = cutoff,
            Notes = notes,
            EffectiveFrom = effectiveFrom,
            EffectiveTo = effectiveTo,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
            VersionNo = [],
        };
        db.GpPayrollPolicyVersions.Add(version);
        await db.SaveChangesAsync(ct);

        policy.CurrentVersionId = version.Id;
        await db.SaveChangesAsync(ct);
    }

    static string MapCategory(string componentType)
    {
        if (string.Equals(componentType, "Earning", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(componentType, "Earnings", StringComparison.OrdinalIgnoreCase))
            return "Earnings";
        if (string.Equals(componentType, "Contribution", StringComparison.OrdinalIgnoreCase))
            return "Contribution";
        return "Deduction";
    }

    sealed record FormulaDef(
        string Code,
        string Name,
        string MappedComponentCode,
        string AstJson,
        string ExpressionPreview,
        string Notes);

    sealed class MapPlan(
        Dictionary<string, PayrollComponent> sourceComponents,
        Dictionary<string, PayrollStatutoryRule> sourceStatutory,
        Dictionary<string, SalaryStructure> sourceStructures,
        Dictionary<string, PayrollPolicy?> sourcePolicies,
        Dictionary<string, FormulaDef> formulaDefs,
        List<string> toCreate,
        List<string> existing,
        List<string> mappedKeys,
        List<string> warnings,
        int componentsFound,
        int formulasDerivable,
        int statutoryFound,
        int structuresFound,
        int policiesFound)
    {
        public Dictionary<string, PayrollComponent> SourceComponents { get; } = sourceComponents;
        public Dictionary<string, PayrollStatutoryRule> SourceStatutory { get; } = sourceStatutory;
        public Dictionary<string, SalaryStructure> SourceStructures { get; } = sourceStructures;
        public Dictionary<string, PayrollPolicy?> SourcePolicies { get; } = sourcePolicies;
        public Dictionary<string, FormulaDef> FormulaDefs { get; } = formulaDefs;
        public List<string> ToCreate { get; } = toCreate;
        public List<string> Existing { get; } = existing;
        public List<string> MappedKeys { get; } = mappedKeys;
        public List<string> Warnings { get; } = warnings;
        public int ComponentsFound { get; } = componentsFound;
        public int FormulasDerivable { get; } = formulasDerivable;
        public int StatutoryFound { get; } = statutoryFound;
        public int StructuresFound { get; } = structuresFound;
        public int PoliciesFound { get; } = policiesFound;
    }
}
