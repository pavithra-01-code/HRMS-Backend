#nullable enable
using System.Text.Json;
using Hrms.DBContext;
using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation;

public interface IGlobalPayrollConfigurationResolver
{
    Task<GlobalPayrollResolvedConfiguration> ResolveForLegalEntityAsync(
        Guid legalEntityPublicId,
        Guid? configurationProfilePublicId,
        string? countryCodeOverride,
        CancellationToken ct);

    Task<GlobalPayrollResolvedEmployee> ResolveEmployeeAsync(
        Guid legalEntityPublicId,
        GlobalPayrollCalculationEmployeeRequestDto employeeRequest,
        CancellationToken ct);

    Task<IReadOnlyList<GlobalPayrollResolvedComponent>> ResolveComponentsAsync(
        GlobalPayrollResolvedEmployee employee,
        string countryCode,
        IReadOnlyList<GlobalPayrollInlineComponentDto>? inlineComponents,
        CancellationToken ct);

    Task<IReadOnlyList<GlobalPayrollResolvedStatutoryRule>> ResolveStatutoryRulesAsync(
        string countryCode,
        CancellationToken ct);
}

public sealed class GlobalPayrollConfigurationResolver(
    HrmsDbContext db,
    ICurrentUserCompanyScope scope,
    ICurrentUserService currentUser) : IGlobalPayrollConfigurationResolver
{
    public async Task<GlobalPayrollResolvedConfiguration> ResolveForLegalEntityAsync(
        Guid legalEntityPublicId,
        Guid? configurationProfilePublicId,
        string? countryCodeOverride,
        CancellationToken ct)
    {
        var legalEntity = await GlobalPayrollTenantQuery.RequireLegalEntityAsync(
            db, scope, currentUser, legalEntityPublicId, ct);
        legalEntity = await GlobalPayrollTenantQuery.LegalEntities(db, scope)
            .AsNoTracking()
            .Include(e => e.Organization)
            .FirstOrDefaultAsync(e => e.Id == legalEntity.Id, ct)
            ?? throw new KeyNotFoundException("Legal entity was not found.");

        GpPayrollConfigurationProfile? profile = null;
        if (configurationProfilePublicId is Guid pid && pid != Guid.Empty)
        {
            profile = await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
                .AsNoTracking()
                .Include(p => p.CalculationSettingsVersion)
                .FirstOrDefaultAsync(p => p.PublicId == pid, ct);
        }

        // Never silently fall back to Draft. Prefer Published, then Active.
        profile ??= await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
            .AsNoTracking()
            .Include(p => p.CalculationSettingsVersion)
            .Where(p => p.LegalEntityId == legalEntity.Id
                && (p.Status == "Published" || p.Status == "Active"))
            .OrderByDescending(p => p.Status == "Published")
            .ThenByDescending(p => p.PublishedDate ?? p.ModifiedDate ?? p.CreatedDate)
            .FirstOrDefaultAsync(ct);

        var country = !string.IsNullOrWhiteSpace(countryCodeOverride)
            ? countryCodeOverride.Trim().ToUpperInvariant()
            : legalEntity.CountryCode;

        // Resolve Calculation Settings from the profile's pinned published version
        // (never a country-only latest lookup).
        GlobalPayrollCalculationSettingsBagDto? calcSettings = null;
        Guid? calcSettingsVersionPublicId = null;
        string? calcSettingsVersionLabel = null;
        if (profile?.CalculationSettingsVersion is { IsDeleted: false } pinned
            && (string.Equals(pinned.Status, "Published", StringComparison.OrdinalIgnoreCase)
                || string.Equals(pinned.Status, "Inactive", StringComparison.OrdinalIgnoreCase)))
        {
            calcSettings = GlobalPayrollCalculationSettingsSerializer.ParseOrDefault(pinned.SettingsJson);
            calcSettingsVersionPublicId = pinned.PublicId;
            calcSettingsVersionLabel = pinned.VersionLabel;
        }
        else if (profile is not null)
        {
            var settingsHeaderId = await GlobalPayrollTenantQuery.CalculationSettings(db, scope)
                .AsNoTracking()
                .Where(s => s.ConfigurationProfileId == profile.Id)
                .Select(s => (long?)s.Id)
                .FirstOrDefaultAsync(ct);
            if (settingsHeaderId is long sid)
            {
                var publishedVersion = await GlobalPayrollTenantQuery.CalculationSettingsVersions(db, scope)
                    .AsNoTracking()
                    .Where(v => v.SettingsId == sid && v.Status == "Published")
                    .OrderByDescending(v => v.PublishedDate ?? v.CreatedDate)
                    .FirstOrDefaultAsync(ct);
                if (publishedVersion is not null)
                {
                    calcSettings = GlobalPayrollCalculationSettingsSerializer.ParseOrDefault(
                        publishedVersion.SettingsJson);
                    calcSettingsVersionPublicId = publishedVersion.PublicId;
                    calcSettingsVersionLabel = publishedVersion.VersionLabel;
                }
            }
        }

        var refs = new Dictionary<string, object?>
        {
            ["legalEntityId"] = legalEntity.PublicId,
            ["organizationId"] = legalEntity.Organization.PublicId,
            ["countryPackId"] = legalEntity.CountryPackId,
            ["configurationProfileId"] = profile?.PublicId,
            ["countryPackVersionId"] = profile?.CountryPackVersionId,
            ["configurationTemplateId"] = profile?.ConfigurationTemplateId,
            ["configurationTemplateVersionId"] = profile?.ConfigurationTemplateVersionId,
            ["profileVersionLabel"] = profile?.VersionLabel,
            ["calculationSettingsVersionId"] = calcSettingsVersionPublicId,
            ["calculationSettingsVersionLabel"] = calcSettingsVersionLabel,
        };

        return new GlobalPayrollResolvedConfiguration
        {
            CompanyId = legalEntity.CompanyId,
            OrganizationId = legalEntity.OrganizationId,
            OrganizationPublicId = legalEntity.Organization.PublicId,
            LegalEntityId = legalEntity.Id,
            LegalEntityPublicId = legalEntity.PublicId,
            CountryCode = country,
            CurrencyCode = profile?.CurrencyCode ?? legalEntity.CurrencyCode,
            ConfigurationProfileId = profile?.Id,
            ConfigurationProfilePublicId = profile?.PublicId,
            ProfileVersionsJson = JsonSerializer.Serialize(refs),
            CountryPackId = legalEntity.CountryPackId ?? profile?.CountryPackId,
            CountryPackVersionId = profile?.CountryPackVersionId,
            TemplateId = profile?.ConfigurationTemplateId,
            TemplateVersionId = profile?.ConfigurationTemplateVersionId,
            CalculationSettingsVersionId = calcSettingsVersionPublicId,
            CalculationSettingsVersionLabel = calcSettingsVersionLabel,
            CalculationSettings = calcSettings,
        };
    }

    public async Task<GlobalPayrollResolvedEmployee> ResolveEmployeeAsync(
        Guid legalEntityPublicId,
        GlobalPayrollCalculationEmployeeRequestDto employeeRequest,
        CancellationToken ct)
    {
        var legalEntity = await GlobalPayrollTenantQuery.RequireLegalEntityAsync(
            db, scope, currentUser, legalEntityPublicId, ct);

        GpEmployeePayrollProfile? profile = null;
        if (employeeRequest.EmployeePayrollProfileId is Guid setupId && setupId != Guid.Empty)
        {
            profile = await GlobalPayrollTenantQuery.EmployeePayrollProfiles(db, scope)
                .AsNoTracking()
                .Include(p => p.ComponentOverrides)
                .Include(p => p.ConfigurationProfile)
                .FirstOrDefaultAsync(p => p.PublicId == setupId, ct)
                ?? throw new KeyNotFoundException("Employee payroll profile was not found.");
        }
        else if (employeeRequest.EmployeePublicId is Guid empId && empId != Guid.Empty)
        {
            var employee = await GlobalPayrollTenantQuery.GroupEmployees(db, scope)
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.PublicId == empId, ct)
                ?? throw new KeyNotFoundException("Employee was not found.");

            var asOf = DateOnly.FromDateTime(DateTime.UtcNow);
            profile = await GlobalPayrollTenantQuery.EmployeePayrollProfiles(db, scope)
                .AsNoTracking()
                .Include(p => p.ComponentOverrides)
                .Include(p => p.ConfigurationProfile)
                .Where(p => p.EmployeeId == employee.Id
                    && p.LegalEntityId == legalEntity.Id
                    && (p.Status == "Active" || p.Status == "Draft")
                    && (p.EffectiveFrom == null || p.EffectiveFrom <= asOf)
                    && (p.EffectiveTo == null || p.EffectiveTo >= asOf))
                .OrderByDescending(p => p.Status == "Active")
                .ThenByDescending(p => p.EffectiveFrom)
                .ThenByDescending(p => p.ModifiedDate ?? p.CreatedDate)
                .FirstOrDefaultAsync(ct);

            if (profile is null)
            {
                return new GlobalPayrollResolvedEmployee
                {
                    EmployeeId = employee.Id,
                    EmployeePublicId = employee.PublicId,
                    EmployeeCode = employee.EmployeeCode ?? empId.ToString("N")[..8],
                    BaseSalary = 0m,
                    CountryCode = legalEntity.CountryCode,
                    CurrencyCode = legalEntity.CurrencyCode,
                };
            }
        }
        else
        {
            throw new InvalidOperationException(
                "EmployeePublicId or EmployeePayrollProfileId is required.");
        }

        GlobalPayrollTenantQuery.EnsureSameCompany(profile.CompanyId, scope, "employee payroll profile");
        if (profile.LegalEntityId != legalEntity.Id)
            throw new InvalidOperationException("Employee payroll profile belongs to another legal entity.");

        var overrides = profile.ComponentOverrides
            .Where(o => !o.IsDeleted
                && string.Equals(o.Status, "Active", StringComparison.OrdinalIgnoreCase)
                && o.OverrideValue is not null
                && !string.Equals(o.OverrideType, "Disabled", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(
                o => o.ComponentCode,
                o => o.OverrideValue!.Value,
                StringComparer.OrdinalIgnoreCase);

        if (profile.ConfigurationProfileId is long cfgId)
        {
            var cfg = profile.ConfigurationProfile
                ?? await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(p => p.Id == cfgId, ct);
            if (cfg is not null
                && !string.Equals(cfg.Status, "Published", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(cfg.Status, "Active", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"Employee '{profile.EmployeeCode}' is bound to Configuration Profile '{cfg.VersionLabel}' "
                    + $"with status '{cfg.Status}'. Draft profiles cannot be used for payroll calculation.");
            }
        }

        return new GlobalPayrollResolvedEmployee
        {
            EmployeeId = profile.EmployeeId,
            EmployeePublicId = profile.EmployeePublicId,
            EmployeeCode = profile.EmployeeCode,
            EmployeePayrollProfileId = profile.Id,
            ConfigurationProfileId = profile.ConfigurationProfileId,
            ConfigurationProfilePublicId = profile.ConfigurationProfile?.PublicId,
            BaseSalary = profile.BaseSalary,
            EmploymentType = profile.EmploymentType,
            PayrollGroup = profile.PayrollGroup,
            PayFrequency = profile.PayFrequency,
            SalaryStructureId = profile.SalaryStructureId,
            CountryCode = profile.CountryCode,
            CurrencyCode = profile.CurrencyCode,
            TaxProfileJson = profile.TaxProfileJson,
            FieldValuesJson = profile.FieldValuesJson,
            StatutoryAssignmentsJson = profile.StatutoryAssignmentsJson,
            ComponentOverrides = overrides,
        };
    }

    public async Task<IReadOnlyList<GlobalPayrollResolvedComponent>> ResolveComponentsAsync(
        GlobalPayrollResolvedEmployee employee,
        string countryCode,
        IReadOnlyList<GlobalPayrollInlineComponentDto>? inlineComponents,
        CancellationToken ct)
    {
        if (inlineComponents is { Count: > 0 })
        {
            return inlineComponents.Select((c, i) => new GlobalPayrollResolvedComponent
            {
                Code = c.Code.Trim().ToUpperInvariant(),
                Name = string.IsNullOrWhiteSpace(c.Name) ? c.Code : c.Name.Trim(),
                Category = string.IsNullOrWhiteSpace(c.Category) ? "Earnings" : c.Category.Trim(),
                Phase = ParsePhase(c.Phase, c.Category, c.Taxability),
                CalculationType = string.IsNullOrWhiteSpace(c.CalculationType) ? "Fixed" : c.CalculationType.Trim(),
                FixedAmount = c.FixedAmount,
                PercentOfBase = c.PercentOfBase,
                FormulaAst = FormulaNode.Deserialize(c.FormulaAstJson),
                Precision = c.Precision,
                Rounding = string.IsNullOrWhiteSpace(c.Rounding) ? "HalfUp" : c.Rounding,
                Taxability = c.Taxability,
                EligibilityJson = c.EligibilityJson,
                SortOrder = c.SortOrder != 0 ? c.SortOrder : i,
                DependsOn = c.DependsOn ?? [],
            }).ToList();
        }

        var components = new List<GlobalPayrollResolvedComponent>();

        if (employee.SalaryStructureId is long structureId)
        {
            var structure = await GlobalPayrollTenantQuery.SalaryStructures(db, scope)
                .AsNoTracking()
                .Include(s => s.CurrentVersion)!.ThenInclude(v => v!.Lines)
                .FirstOrDefaultAsync(s => s.Id == structureId, ct);

            if (structure?.CurrentVersion is { } version)
            {
                var formulasByCode = await LoadFormulaAstMapAsync(countryCode, ct);
                var order = 0;
                foreach (var line in version.Lines.Where(l => !l.IsDeleted).OrderBy(l => l.SortOrder))
                {
                    FormulaNode? ast = null;
                    if (!string.IsNullOrWhiteSpace(line.FormulaReference)
                        && formulasByCode.TryGetValue(line.FormulaReference.Trim(), out var mapped))
                    {
                        ast = mapped;
                    }

                    var calcType = string.IsNullOrWhiteSpace(line.LineType) ? "Fixed" : line.LineType.Trim();
                    components.Add(new GlobalPayrollResolvedComponent
                    {
                        Code = line.ComponentCode.Trim().ToUpperInvariant(),
                        Name = line.ComponentName ?? line.ComponentCode,
                        Category = InferCategory(line.ComponentCode),
                        Phase = InferPhaseFromCode(line.ComponentCode),
                        CalculationType = calcType,
                        FixedAmount = line.FixedAmount,
                        PercentOfBase = line.PercentOfBase,
                        PercentBase = string.IsNullOrWhiteSpace(line.PercentBase) ? "Salary.Base" : line.PercentBase,
                        FormulaReference = line.FormulaReference,
                        FormulaAst = ast,
                        SortOrder = line.SortOrder != 0 ? line.SortOrder : order++,
                        DependsOn = [],
                    });
                }

                // Shared structure + individual BaseSalary: scale Fixed earning template amounts
                // so each employee keeps personal gross without storing salary on the structure.
                ScaleFixedEarningsToEmployeeBase(components, employee.BaseSalary);
            }
        }

        if (components.Count == 0)
        {
            // Fallback: published global components for the country.
            var published = await GlobalPayrollTenantQuery.PayrollComponents(db, scope)
                .AsNoTracking()
                .Include(c => c.CurrentVersion)
                .Where(c => c.Status == "Active" || c.Status == "Published")
                .ToListAsync(ct);

            var formulasByCode = await LoadFormulaAstMapAsync(countryCode, ct);
            var order = 0;
            foreach (var component in published)
            {
                var v = component.CurrentVersion;
                if (v is null) continue;
                FormulaNode? ast = null;
                if (!string.IsNullOrWhiteSpace(v.FormulaReference)
                    && formulasByCode.TryGetValue(v.FormulaReference.Trim(), out var mapped))
                {
                    ast = mapped;
                }

                components.Add(new GlobalPayrollResolvedComponent
                {
                    Code = component.Code.Trim().ToUpperInvariant(),
                    Name = component.Name,
                    Category = component.Category,
                    Phase = ParsePhase(null, component.Category, v.Taxability),
                    CalculationType = v.CalculationType ?? "Fixed",
                    FormulaReference = v.FormulaReference,
                    FormulaAst = ast,
                    Taxability = v.Taxability,
                    EligibilityJson = v.EligibilityJson,
                    Rounding = v.RoundingRule ?? "HalfUp",
                    SortOrder = order++,
                    DependsOn = [],
                });
            }
        }

        // Structure-only resolution previously dropped override-only deductions (advance/loan/etc.).
        MergeOverrideComponents(components, employee);

        return components;
    }

    /// <summary>
    /// Scales Fixed earning lines so their sum equals the employee's assigned BaseSalary.
    /// Percent/Formula lines are left unchanged (they already use Salary.Base / formulas).
    /// </summary>
    internal static void ScaleFixedEarningsToEmployeeBase(
        List<GlobalPayrollResolvedComponent> components,
        decimal employeeBaseSalary)
    {
        if (employeeBaseSalary <= 0m || components.Count == 0)
            return;

        var fixedEarnings = components
            .Where(c => c.Phase == GlobalPayrollCalculationPhase.Earnings
                        && string.Equals(c.CalculationType, "Fixed", StringComparison.OrdinalIgnoreCase)
                        && (c.FixedAmount ?? 0m) > 0m)
            .ToList();
        if (fixedEarnings.Count == 0)
            return;

        var templateGross = fixedEarnings.Sum(c => c.FixedAmount ?? 0m);
        if (templateGross <= 0m)
            return;
        if (Math.Abs(templateGross - employeeBaseSalary) < 0.02m)
            return;

        var factor = employeeBaseSalary / templateGross;
        foreach (var line in fixedEarnings)
            line.FixedAmount = Math.Round((line.FixedAmount ?? 0m) * factor, 4, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Ensures Active employee component overrides participate in calculation even when
    /// the assigned salary structure does not list those codes.
    /// </summary>
    internal static void MergeOverrideComponents(
        List<GlobalPayrollResolvedComponent> components,
        GlobalPayrollResolvedEmployee employee)
    {
        if (employee.ComponentOverrides.Count == 0)
            return;

        var existing = new HashSet<string>(
            components.Select(c => c.Code),
            StringComparer.OrdinalIgnoreCase);
        var order = 900;
        foreach (var (code, amount) in employee.ComponentOverrides)
        {
            if (string.IsNullOrWhiteSpace(code) || existing.Contains(code))
                continue;

            var normalized = code.Trim().ToUpperInvariant();
            components.Add(new GlobalPayrollResolvedComponent
            {
                Code = normalized,
                Name = normalized,
                Category = InferCategory(normalized),
                Phase = InferPhaseFromCode(normalized),
                CalculationType = "Fixed",
                FixedAmount = amount,
                SortOrder = order++,
                DependsOn = [],
            });
            existing.Add(normalized);
        }
    }

    public async Task<IReadOnlyList<GlobalPayrollResolvedStatutoryRule>> ResolveStatutoryRulesAsync(
        string countryCode,
        CancellationToken ct)
    {
        var code = (countryCode ?? "IN").Trim().ToUpperInvariant();
        var rules = await GlobalPayrollTenantQuery.StatutoryRules(db, scope)
            .AsNoTracking()
            .Include(r => r.CurrentVersion)
            .Where(r => r.CountryCode == code
                && (r.Status == "Published" || r.Status == "Active"))
            .ToListAsync(ct);

        return rules
            .Where(r => r.CurrentVersion is not null)
            .Select(r =>
            {
                var v = r.CurrentVersion!;
                return new GlobalPayrollResolvedStatutoryRule
                {
                    Code = r.Code,
                    Name = r.Name,
                    CountryCode = r.CountryCode,
                    RuleType = r.RuleType,
                    EmployeeRate = v.EmployeeRate,
                    EmployerRate = v.EmployerRate,
                    WageCeiling = v.WageCeiling,
                    ContributionCeiling = v.ContributionCeiling,
                    RatesJson = v.RatesJson,
                    SlabsJson = v.SlabsJson,
                };
            })
            .ToList();
    }

    async Task<Dictionary<string, FormulaNode>> LoadFormulaAstMapAsync(string countryCode, CancellationToken ct)
    {
        var formulas = await GlobalPayrollTenantQuery.Formulas(db, scope)
            .AsNoTracking()
            .Include(f => f.CurrentVersion)
            .Where(f => f.CountryCode == countryCode
                && (f.Status == "Published" || f.Status == "Active"))
            .ToListAsync(ct);

        var map = new Dictionary<string, FormulaNode>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in formulas)
        {
            if (f.CurrentVersion is null) continue;
            var node = FormulaNode.Deserialize(f.CurrentVersion.AstJson);
            if (node is null) continue;
            map[f.Code] = node;
            if (!string.IsNullOrWhiteSpace(f.MappedComponentCode))
                map[f.MappedComponentCode] = node;
        }

        return map;
    }

    internal static GlobalPayrollCalculationPhase ParsePhase(
        string? phase,
        string? category,
        string? taxability)
    {
        if (!string.IsNullOrWhiteSpace(phase)
            && Enum.TryParse<GlobalPayrollCalculationPhase>(phase.Trim(), ignoreCase: true, out var parsed))
        {
            return parsed;
        }

        var cat = (category ?? "").Trim();
        if (string.Equals(cat, "Contribution", StringComparison.OrdinalIgnoreCase)
            || string.Equals(cat, "EmployerContribution", StringComparison.OrdinalIgnoreCase)
            || string.Equals(cat, GlobalPayrollUaeComponentCatalog.CategoryEmployerLiabilities, StringComparison.OrdinalIgnoreCase))
            return GlobalPayrollCalculationPhase.Employer;

        if (string.Equals(cat, "Statutory", StringComparison.OrdinalIgnoreCase))
            return GlobalPayrollCalculationPhase.Statutory;

        if (string.Equals(cat, "Deduction", StringComparison.OrdinalIgnoreCase)
            || string.Equals(cat, GlobalPayrollUaeComponentCatalog.CategoryEmployeeDeductions, StringComparison.OrdinalIgnoreCase))
        {
            if (string.Equals(taxability, "PreTax", StringComparison.OrdinalIgnoreCase)
                || string.Equals(taxability, "Pre-Tax", StringComparison.OrdinalIgnoreCase))
                return GlobalPayrollCalculationPhase.PreTax;
            return GlobalPayrollCalculationPhase.PostTax;
        }

        return GlobalPayrollCalculationPhase.Earnings;
    }

    internal static string InferCategory(string code)
    {
        var c = (code ?? "").Trim().ToUpperInvariant();
        if (c.EndsWith("_ER", StringComparison.Ordinal)
            || c.Contains("GRATUITY", StringComparison.Ordinal)
            || c.Contains("EMPLOYER", StringComparison.Ordinal))
            return "Contribution";

        if (c.Contains("GPSSA", StringComparison.Ordinal)
            || c.Contains("PF", StringComparison.Ordinal)
            || c.Contains("ESI", StringComparison.Ordinal)
            || c.Contains("TAX", StringComparison.Ordinal)
            || c.Contains("PIT", StringComparison.Ordinal))
            return "Statutory";

        if (IsDeductionCode(c))
            return "Deduction";

        return "Earnings";
    }

    internal static GlobalPayrollCalculationPhase InferPhaseFromCode(string code)
    {
        var category = InferCategory(code);
        return ParsePhase(null, category, null);
    }

    static bool IsDeductionCode(string code) =>
        code is "LOP"
            or "SALARY_ADVANCE"
            or "LOAN_RECOVERY"
            or "WITHHELD_SALARY"
            or "FINES_DAMAGES"
            or "NOTICE_PAY"
            or "HEALTH_INS_COPAY"
            or "OTHER_DED"
            or "WPS_FEE"
        || code.Contains("RECOVERY", StringComparison.Ordinal)
        || code.Contains("DED", StringComparison.Ordinal)
        || code.Contains("FINE", StringComparison.Ordinal)
        || code.Contains("COPAY", StringComparison.Ordinal)
        || code.Contains("WITHHELD", StringComparison.Ordinal)
        || code.Contains("NOTICE", StringComparison.Ordinal);
}
