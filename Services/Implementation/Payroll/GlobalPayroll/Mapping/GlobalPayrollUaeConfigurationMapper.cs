#nullable enable
using System.Text.Json;
using Hrms.DBContext;
using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.Mapping;

/// <summary>
/// Maps Dubai/UAE payroll configuration requirements into Global Payroll (gp.*) as Draft.
/// Idempotent: skips when a gp record with the same Code already exists for the company.
/// Does not modify India V1 tables or overwrite existing GP records.
/// </summary>
public interface IGlobalPayrollUaeConfigurationMapper
{
    Task<UaeConfigurationMapPreviewDto> PreviewAsync(
        UaeConfigurationMapRequest? request = null,
        CancellationToken ct = default);

    Task<UaeConfigurationMapResultDto> MapAsync(
        UaeConfigurationMapRequest? request = null,
        CancellationToken ct = default);
}

public sealed class GlobalPayrollUaeConfigurationMapper(
    HrmsDbContext db,
    ICurrentUserCompanyScope scope) : IGlobalPayrollUaeConfigurationMapper
{
    static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public async Task<UaeConfigurationMapPreviewDto> PreviewAsync(
        UaeConfigurationMapRequest? request = null,
        CancellationToken ct = default)
    {
        var plan = await BuildPlanAsync(ct);
        return new UaeConfigurationMapPreviewDto(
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

    public async Task<UaeConfigurationMapResultDto> MapAsync(
        UaeConfigurationMapRequest? request = null,
        CancellationToken ct = default)
    {
        var plan = await BuildPlanAsync(ct);
        var created = new List<string>();
        var skipped = new List<string>(plan.Existing);
        var warnings = new List<string>(plan.Warnings);

        foreach (var key in plan.ToCreate)
        {
            try
            {
                if (key.StartsWith("Component:", StringComparison.OrdinalIgnoreCase))
                {
                    var code = key["Component:".Length..];
                    if (await GlobalPayrollTenantQuery.PayrollComponents(db, scope)
                            .AsNoTracking()
                            .AnyAsync(c => c.Code == code, ct))
                    {
                        skipped.Add(key);
                        continue;
                    }

                    var def = GlobalPayrollUaeConfigurationCatalog.Components
                        .First(c => string.Equals(c.Code, code, StringComparison.OrdinalIgnoreCase));
                    await CreateComponentAsync(def, ct);
                    created.Add(key);
                }
                else if (key.StartsWith("Formula:", StringComparison.OrdinalIgnoreCase))
                {
                    var code = key["Formula:".Length..];
                    if (await GlobalPayrollTenantQuery.Formulas(db, scope)
                            .AsNoTracking()
                            .AnyAsync(f => f.Code == code, ct))
                    {
                        skipped.Add(key);
                        continue;
                    }

                    var def = GlobalPayrollUaeConfigurationCatalog.Formulas
                        .First(f => string.Equals(f.Code, code, StringComparison.OrdinalIgnoreCase));
                    await CreateFormulaAsync(def, ct);
                    created.Add(key);
                }
                else if (key.StartsWith("Statutory:", StringComparison.OrdinalIgnoreCase))
                {
                    var code = key["Statutory:".Length..];
                    if (await GlobalPayrollTenantQuery.StatutoryRules(db, scope)
                            .AsNoTracking()
                            .AnyAsync(r => r.Code == code, ct))
                    {
                        skipped.Add(key);
                        continue;
                    }

                    var def = GlobalPayrollUaeConfigurationCatalog.StatutoryRules
                        .First(r => string.Equals(r.Code, code, StringComparison.OrdinalIgnoreCase));
                    await CreateStatutoryAsync(def, ct);
                    created.Add(key);
                }
                else if (key.StartsWith("Structure:", StringComparison.OrdinalIgnoreCase))
                {
                    var code = key["Structure:".Length..];
                    if (await GlobalPayrollTenantQuery.SalaryStructures(db, scope)
                            .AsNoTracking()
                            .AnyAsync(s => s.Code == code, ct))
                    {
                        skipped.Add(key);
                        continue;
                    }

                    var def = GlobalPayrollUaeConfigurationCatalog.Structures
                        .First(s => string.Equals(s.Code, code, StringComparison.OrdinalIgnoreCase));
                    await CreateStructureAsync(def, ct);
                    created.Add(key);
                }
                else if (key.StartsWith("Policy:", StringComparison.OrdinalIgnoreCase))
                {
                    var code = key["Policy:".Length..];
                    if (await GlobalPayrollTenantQuery.PayrollPolicies(db, scope)
                            .AsNoTracking()
                            .AnyAsync(p => p.Code == code, ct))
                    {
                        skipped.Add(key);
                        continue;
                    }

                    await CreatePolicyAsync(ct);
                    created.Add(key);
                }
            }
            catch (Exception ex)
            {
                warnings.Add($"{key}: {ex.Message}");
                skipped.Add(key);
            }
        }

        var mappedKeys = created.Concat(skipped).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(k => k).ToList();
        return new UaeConfigurationMapResultDto(
            created.Count,
            skipped.Count,
            created,
            skipped,
            mappedKeys,
            warnings);
    }

    async Task<Plan> BuildPlanAsync(CancellationToken ct)
    {
        var warnings = new List<string>
        {
            "UAE catalog is Draft only — GPSSA/EOS/WPS rates require legal review before Publish.",
            "Emirati employees use GPSSA; expatriates use Gratuity/EOS — set cohort on employee payroll setup.",
            "Employee salary amounts / IBAN / WPS fields come from confidential HR Excel upload (Phase 6), not this mapper.",
            "WPS/SIF file generation, payslip PDF and payroll reports remain later run-desk phases.",
        };

        var componentCodes = GlobalPayrollUaeConfigurationCatalog.Components.Select(c => c.Code).ToList();
        var existingComponents = await GlobalPayrollTenantQuery.PayrollComponents(db, scope)
            .AsNoTracking()
            .Where(c => componentCodes.Contains(c.Code))
            .Select(c => c.Code)
            .ToListAsync(ct);
        var existingComponentSet = existingComponents.ToHashSet(StringComparer.OrdinalIgnoreCase);

        var formulaCodes = GlobalPayrollUaeConfigurationCatalog.Formulas.Select(f => f.Code).ToList();
        var existingFormulas = await GlobalPayrollTenantQuery.Formulas(db, scope)
            .AsNoTracking()
            .Where(f => formulaCodes.Contains(f.Code))
            .Select(f => f.Code)
            .ToListAsync(ct);
        var existingFormulaSet = existingFormulas.ToHashSet(StringComparer.OrdinalIgnoreCase);

        var statutoryCodes = GlobalPayrollUaeConfigurationCatalog.StatutoryRules.Select(r => r.Code).ToList();
        var existingStatutory = await GlobalPayrollTenantQuery.StatutoryRules(db, scope)
            .AsNoTracking()
            .Where(r => statutoryCodes.Contains(r.Code))
            .Select(r => r.Code)
            .ToListAsync(ct);
        var existingStatutorySet = existingStatutory.ToHashSet(StringComparer.OrdinalIgnoreCase);

        var structureCodes = GlobalPayrollUaeConfigurationCatalog.Structures.Select(s => s.Code).ToList();
        var existingStructures = await GlobalPayrollTenantQuery.SalaryStructures(db, scope)
            .AsNoTracking()
            .Where(s => structureCodes.Contains(s.Code))
            .Select(s => s.Code)
            .ToListAsync(ct);
        var existingStructureSet = existingStructures.ToHashSet(StringComparer.OrdinalIgnoreCase);

        var policyExists = await GlobalPayrollTenantQuery.PayrollPolicies(db, scope)
            .AsNoTracking()
            .AnyAsync(p => p.Code == GlobalPayrollUaeConfigurationCatalog.PolicyCode, ct);

        var toCreate = new List<string>();
        var existing = new List<string>();

        foreach (var c in GlobalPayrollUaeConfigurationCatalog.Components)
        {
            var key = $"Component:{c.Code}";
            if (existingComponentSet.Contains(c.Code)) existing.Add(key);
            else toCreate.Add(key);
        }

        foreach (var f in GlobalPayrollUaeConfigurationCatalog.Formulas)
        {
            var key = $"Formula:{f.Code}";
            if (existingFormulaSet.Contains(f.Code)) existing.Add(key);
            else toCreate.Add(key);
        }

        foreach (var r in GlobalPayrollUaeConfigurationCatalog.StatutoryRules)
        {
            var key = $"Statutory:{r.Code}";
            if (existingStatutorySet.Contains(r.Code)) existing.Add(key);
            else toCreate.Add(key);
        }

        foreach (var s in GlobalPayrollUaeConfigurationCatalog.Structures)
        {
            var key = $"Structure:{s.Code}";
            if (existingStructureSet.Contains(s.Code)) existing.Add(key);
            else toCreate.Add(key);
        }

        var policyKey = $"Policy:{GlobalPayrollUaeConfigurationCatalog.PolicyCode}";
        if (policyExists) existing.Add(policyKey);
        else toCreate.Add(policyKey);

        var mappedKeys = toCreate.Concat(existing).OrderBy(k => k).ToList();
        return new Plan(
            GlobalPayrollUaeConfigurationCatalog.Components.Count,
            GlobalPayrollUaeConfigurationCatalog.Formulas.Count,
            GlobalPayrollUaeConfigurationCatalog.StatutoryRules.Count,
            GlobalPayrollUaeConfigurationCatalog.Structures.Count,
            1,
            toCreate,
            existing,
            mappedKeys,
            warnings);
    }

    async Task CreateComponentAsync(GlobalPayrollUaeConfigurationCatalog.ComponentDef def, CancellationToken ct)
    {
        var component = new GpPayrollComponent
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            Code = def.Code,
            Name = def.Name,
            Description =
                $"MappedFrom:UAE.ConfigurationCatalog:{def.Code}" +
                $" | Treatment={def.Treatment}" +
                $" | Country={GlobalPayrollUaeConfigurationCatalog.CountryCode}",
            Category = def.Category,
            Status = GlobalPayrollUaeConfigurationCatalog.DraftStatus,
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
            Status = GlobalPayrollUaeConfigurationCatalog.DraftStatus,
            CalculationType = def.CalculationType,
            FormulaReference = def.FormulaReference,
            CalculationBase = def.CalculationBase,
            CountryApplicabilityJson = JsonSerializer.Serialize(
                new[] { GlobalPayrollUaeConfigurationCatalog.CountryCode },
                JsonOptions),
            EffectiveFrom = new DateOnly(2026, 1, 1),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
            VersionNo = [],
        };
        db.GpPayrollComponentVersions.Add(version);
        await db.SaveChangesAsync(ct);

        component.CurrentVersionId = version.Id;
        await db.SaveChangesAsync(ct);
    }

    async Task CreateFormulaAsync(GlobalPayrollUaeConfigurationCatalog.FormulaDef def, CancellationToken ct)
    {
        var formula = new GpPayrollFormula
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            Code = def.Code,
            Name = def.Name,
            FormulaType = "Arithmetic",
            MappedComponentCode = def.MappedComponentCode,
            Status = GlobalPayrollUaeConfigurationCatalog.DraftStatus,
            CountryCode = GlobalPayrollUaeConfigurationCatalog.CountryCode,
            CurrencyCode = GlobalPayrollUaeConfigurationCatalog.CurrencyCode,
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
            Status = GlobalPayrollUaeConfigurationCatalog.DraftStatus,
            AstJson = def.AstJson,
            ExpressionPreview = def.ExpressionPreview,
            ReturnType = "Decimal",
            Precision = 2,
            Rounding = "HalfUp",
            EffectiveFrom = new DateOnly(2026, 1, 1),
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

    async Task CreateStatutoryAsync(GlobalPayrollUaeConfigurationCatalog.StatutoryDef def, CancellationToken ct)
    {
        var rule = new GpStatutoryRule
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            Code = def.Code,
            Name = def.Name,
            Description = def.Notes,
            CountryCode = GlobalPayrollUaeConfigurationCatalog.CountryCode,
            RuleType = def.RuleType,
            Status = GlobalPayrollUaeConfigurationCatalog.DraftStatus,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
            VersionNo = [],
        };
        db.GpStatutoryRules.Add(rule);
        await db.SaveChangesAsync(ct);

        var rates = new Dictionary<string, object?>
        {
            ["source"] = "UAE.ConfigurationCatalog",
            ["currency"] = GlobalPayrollUaeConfigurationCatalog.CurrencyCode,
            ["legalReviewRequired"] = true,
        };
        if (def.EmployeeRate is decimal ee) rates["employeeRate"] = ee;
        if (def.EmployerRate is decimal er) rates["employerRate"] = er;
        if (def.WageCeiling is decimal ceiling) rates["wageCeiling"] = ceiling;

        var version = new GpStatutoryRuleVersion
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            RuleId = rule.Id,
            VersionLabel = "v0.1",
            Status = GlobalPayrollUaeConfigurationCatalog.DraftStatus,
            EmployeeRate = def.EmployeeRate,
            EmployerRate = def.EmployerRate,
            WageCeiling = def.WageCeiling,
            RatesJson = JsonSerializer.Serialize(rates, JsonOptions),
            Notes = def.Notes,
            EffectiveFrom = new DateOnly(2026, 1, 1),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
            VersionNo = [],
        };
        db.GpStatutoryRuleVersions.Add(version);
        await db.SaveChangesAsync(ct);

        rule.CurrentVersionId = version.Id;
        await db.SaveChangesAsync(ct);
    }

    async Task CreateStructureAsync(GlobalPayrollUaeConfigurationCatalog.StructureDef def, CancellationToken ct)
    {
        var structure = new GpSalaryStructure
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            Code = def.Code,
            Name = def.Name,
            Description =
                $"MappedFrom:UAE.ConfigurationCatalog:{def.Code}" +
                $" | ReferenceGross={def.ReferenceGross:0.##} {GlobalPayrollUaeConfigurationCatalog.CurrencyCode}",
            CountryCode = GlobalPayrollUaeConfigurationCatalog.CountryCode,
            SalaryBasis = def.SalaryBasis,
            Status = GlobalPayrollUaeConfigurationCatalog.DraftStatus,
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
            Status = GlobalPayrollUaeConfigurationCatalog.DraftStatus,
            EffectiveFrom = new DateOnly(2026, 1, 1),
            Notes = $"UAE Draft structure (gross {def.ReferenceGross:0.##} AED)",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
            VersionNo = [],
        };
        db.GpSalaryStructureVersions.Add(version);
        await db.SaveChangesAsync(ct);

        foreach (var line in def.Lines.OrderBy(l => l.SortOrder))
        {
            db.GpSalaryStructureLines.Add(new GpSalaryStructureLine
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                StructureVersionId = version.Id,
                ComponentCode = line.ComponentCode,
                ComponentName = line.ComponentName,
                // StructureLineDef.LineType is calculation style (Fixed/Formula); map known deduction
                // component codes to Deduction so salary setup never shows Loan Recovery as Earning.
                LineType = IsKnownDeductionComponent(line.ComponentCode) ? "Deduction" : line.LineType,
                FormulaReference = line.FormulaReference,
                FixedAmount = line.FixedAmount,
                PercentOfBase = line.PercentOfBase,
                PercentBase = line.PercentBase,
                SortOrder = line.SortOrder,
                VersionNo = [],
            });
        }

        await db.SaveChangesAsync(ct);
        structure.CurrentVersionId = version.Id;
        await db.SaveChangesAsync(ct);
    }

    async Task CreatePolicyAsync(CancellationToken ct)
    {
        const string notes =
            "DRAFT UAE monthly payroll policy — attendance/leave/LOP, approval & lock. " +
            "Leave salary, encashment and FnF treated as separate settlement flows.";

        var policy = new GpPayrollPolicy
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            Code = GlobalPayrollUaeConfigurationCatalog.PolicyCode,
            Name = "UAE Monthly Payroll Policy",
            Description = notes,
            CountryCode = GlobalPayrollUaeConfigurationCatalog.CountryCode,
            Status = GlobalPayrollUaeConfigurationCatalog.DraftStatus,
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
            Status = GlobalPayrollUaeConfigurationCatalog.DraftStatus,
            PayrollFrequency = "Monthly",
            ProrationRule = "CalendarDays",
            LopRule = "ProratedEarnings",
            RoundingRule = "HalfUp",
            Notes = notes,
            EffectiveFrom = new DateOnly(2026, 1, 1),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
            VersionNo = [],
        };
        db.GpPayrollPolicyVersions.Add(version);
        await db.SaveChangesAsync(ct);

        policy.CurrentVersionId = version.Id;
        await db.SaveChangesAsync(ct);
    }

    static bool IsKnownDeductionComponent(string? componentCode)
    {
        var code = (componentCode ?? "").Trim().ToUpperInvariant();
        return code is "LOAN_RECOVERY" or "LOAN_EMI" or "LOAN" or "LOP"
            or "SALARY_ADVANCE" or "SALARY_WITHHELD" or "WITHHELD_SALARY"
            or "FINES_DAMAGES" or "FINE" or "DAMAGE_RECOVERY"
            or "NOTICE_PAY" or "NOTICE_PERIOD_RECOVERY"
            or "HEALTH_INS_COPAY" or "HEALTH_COPAY" or "OTHER_DED"
            or "WPS_FEE" or "GPSSA_EE"
            || code.Contains("LOAN", StringComparison.Ordinal)
            || code.Contains("RECOVERY", StringComparison.Ordinal);
    }

    sealed record Plan(
        int ComponentsFound,
        int FormulasDerivable,
        int StatutoryFound,
        int StructuresFound,
        int PoliciesFound,
        List<string> ToCreate,
        List<string> Existing,
        List<string> MappedKeys,
        List<string> Warnings);
}
