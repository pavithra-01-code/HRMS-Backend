#nullable enable
using System.Text.Json;
using Hrms.DBContext;
using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.DemoPackages;

public interface IGlobalPayrollDemoPackageService
{
    IReadOnlyList<DemoPackageListItemDto> ListPackages();
    Task<DemoPackagePreviewDto> PreviewAsync(DemoPackagePreviewRequest request, CancellationToken ct);
    Task<DemoPackageInstallResultDto> InstallAsync(DemoPackageInstallRequest request, CancellationToken ct);
    Task EnsureInstalledForCompanyAsync(string? countryCode = null, CancellationToken ct = default);
    Task<IReadOnlyList<DemoPackageInstallationListItemDto>> ListInstallationsAsync(CancellationToken ct);
}

public sealed class GlobalPayrollDemoPackageService(
    HrmsDbContext db,
    ICurrentUserCompanyScope scope,
    ICurrentUserService currentUser) : IGlobalPayrollDemoPackageService
{
    static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    public IReadOnlyList<DemoPackageListItemDto> ListPackages() =>
        GlobalPayrollDemoPackageCatalog.All
            .Select(p => new DemoPackageListItemDto(
                p.PackageCode,
                p.PackageVersion,
                p.Name,
                p.CountryCode,
                p.CurrencyCode,
                p.Description,
                GlobalPayrollDemoPackageCatalog.AllModules,
                p.Components.Count,
                p.Formulas.Count,
                p.StatutoryRules.Count,
                p.Policies.Count,
                p.Structures.Count))
            .ToList();

    public async Task<DemoPackagePreviewDto> PreviewAsync(
        DemoPackagePreviewRequest request,
        CancellationToken ct)
    {
        var package = RequirePackage(request.PackageCode);
        var modules = ResolveModules(request.Modules);
        var plan = await BuildPlanAsync(package, modules, request.LegalEntityId, ct);
        return new DemoPackagePreviewDto(
            package.PackageCode,
            package.PackageVersion,
            package.CountryCode,
            modules,
            plan.ToCreate,
            plan.Existing,
            plan.Skip,
            plan.Conflicts,
            plan.MissingDeps);
    }

    public async Task<DemoPackageInstallResultDto> InstallAsync(
        DemoPackageInstallRequest request,
        CancellationToken ct)
    {
        var package = RequirePackage(request.PackageCode);
        var modules = ResolveModules(request.Modules);
        var plan = await BuildPlanAsync(package, modules, request.LegalEntityId, ct);

        var created = new List<string>();
        var skipped = new List<string>(plan.Skip);
        var conflicts = new List<string>(plan.Conflicts);
        var status = "Installed";
        string? notes = null;

        IDbContextTransaction? tx = null;
        try
        {
            if (db.Database.IsRelational())
                tx = await db.Database.BeginTransactionAsync(ct);

            var entityStatus = request.InstallAsDraft ? "Draft" : "Active";
            var publishedStatus = request.InstallAsDraft ? "Draft" : "Published";

            if (modules.Contains(GlobalPayrollDemoPackageCatalog.ModuleComponents, StringComparer.OrdinalIgnoreCase))
            {
                foreach (var component in package.Components)
                {
                    var key = $"Component:{component.Code}";
                    if (plan.ExistingSet.Contains(key))
                    {
                        if (!skipped.Contains(key, StringComparer.OrdinalIgnoreCase))
                            skipped.Add(key);
                        continue;
                    }

                    await CreateComponentAsync(component, entityStatus, ct);
                    created.Add(key);
                }
            }

            if (modules.Contains(GlobalPayrollDemoPackageCatalog.ModuleFormulas, StringComparer.OrdinalIgnoreCase))
            {
                foreach (var formula in package.Formulas)
                {
                    var key = $"Formula:{formula.Code}";
                    if (plan.ExistingSet.Contains(key))
                    {
                        if (!skipped.Contains(key, StringComparer.OrdinalIgnoreCase))
                            skipped.Add(key);
                        continue;
                    }

                    await CreateFormulaAsync(formula, publishedStatus, ct);
                    created.Add(key);
                }
            }

            if (modules.Contains(GlobalPayrollDemoPackageCatalog.ModuleStatutory, StringComparer.OrdinalIgnoreCase))
            {
                foreach (var rule in package.StatutoryRules)
                {
                    var key = $"Statutory:{rule.Code}";
                    if (plan.ExistingSet.Contains(key))
                    {
                        if (!skipped.Contains(key, StringComparer.OrdinalIgnoreCase))
                            skipped.Add(key);
                        continue;
                    }

                    await CreateStatutoryAsync(rule, publishedStatus, ct);
                    created.Add(key);
                }
            }

            if (modules.Contains(GlobalPayrollDemoPackageCatalog.ModulePolicies, StringComparer.OrdinalIgnoreCase))
            {
                foreach (var policy in package.Policies)
                {
                    var key = $"Policy:{policy.Code}";
                    if (plan.ExistingSet.Contains(key))
                    {
                        if (!skipped.Contains(key, StringComparer.OrdinalIgnoreCase))
                            skipped.Add(key);
                        continue;
                    }

                    await CreatePolicyAsync(policy, publishedStatus, ct);
                    created.Add(key);
                }
            }

            if (modules.Contains(GlobalPayrollDemoPackageCatalog.ModuleStructures, StringComparer.OrdinalIgnoreCase))
            {
                foreach (var structure in package.Structures)
                {
                    var key = $"Structure:{structure.Code}";
                    if (plan.ExistingSet.Contains(key))
                    {
                        if (!skipped.Contains(key, StringComparer.OrdinalIgnoreCase))
                            skipped.Add(key);
                        continue;
                    }

                    await CreateStructureAsync(structure, publishedStatus, ct);
                    created.Add(key);
                }
            }

            if (modules.Contains(GlobalPayrollDemoPackageCatalog.ModuleTimeMasters, StringComparer.OrdinalIgnoreCase))
            {
                if (plan.MissingDeps.Count > 0)
                {
                    // Time masters require a legal entity; skip without failing the rest.
                    notes = string.Join("; ", plan.MissingDeps);
                }
                else if (request.LegalEntityId is Guid legalEntityPublicId)
                {
                    var key = $"TimeMasters:{legalEntityPublicId:D}";
                    if (plan.ExistingSet.Contains(key))
                    {
                        if (!skipped.Contains(key, StringComparer.OrdinalIgnoreCase))
                            skipped.Add(key);
                    }
                    else
                    {
                        await CreateTimeMastersAsync(
                            legalEntityPublicId,
                            request.ProfileId,
                            entityStatus,
                            ct);
                        created.Add(key);
                    }
                }
            }

            if (created.Count == 0 && skipped.Count > 0)
                status = "Installed";
            else if (conflicts.Count > 0 || plan.MissingDeps.Count > 0)
                status = created.Count > 0 ? "Partial" : "Partial";

            var installation = new GpDemoPackageInstallation
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                PackageCode = package.PackageCode,
                PackageVersion = package.PackageVersion,
                CountryCode = package.CountryCode,
                OrganizationId = request.OrganizationId,
                LegalEntityId = request.LegalEntityId,
                ProfileId = request.ProfileId,
                Status = status,
                ModulesJson = JsonSerializer.Serialize(modules, JsonOptions),
                CreatedCount = created.Count,
                SkippedCount = skipped.Count,
                ConflictCount = conflicts.Count,
                ReportJson = JsonSerializer.Serialize(new
                {
                    created,
                    skipped,
                    conflicts,
                    missingDeps = plan.MissingDeps,
                }, JsonOptions),
                Notes = notes,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = scope.UserId,
                VersionNo = [],
            };
            db.GpDemoPackageInstallations.Add(installation);
            await db.SaveChangesAsync(ct);

            if (tx is not null)
                await tx.CommitAsync(ct);

            return new DemoPackageInstallResultDto(
                installation.PublicId,
                package.PackageCode,
                package.PackageVersion,
                package.CountryCode,
                status,
                created.Count,
                skipped.Count,
                conflicts.Count,
                created,
                skipped,
                conflicts,
                plan.MissingDeps,
                notes);
        }
        catch (Exception ex)
        {
            if (tx is not null)
                await tx.RollbackAsync(ct);

            var failed = new GpDemoPackageInstallation
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                PackageCode = package.PackageCode,
                PackageVersion = package.PackageVersion,
                CountryCode = package.CountryCode,
                OrganizationId = request.OrganizationId,
                LegalEntityId = request.LegalEntityId,
                ProfileId = request.ProfileId,
                Status = "Failed",
                ModulesJson = JsonSerializer.Serialize(modules, JsonOptions),
                CreatedCount = created.Count,
                SkippedCount = skipped.Count,
                ConflictCount = conflicts.Count,
                ReportJson = JsonSerializer.Serialize(new { error = ex.Message, created, skipped, conflicts }, JsonOptions),
                Notes = ex.Message.Length > 1000 ? ex.Message[..1000] : ex.Message,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = scope.UserId,
                VersionNo = [],
            };
            db.GpDemoPackageInstallations.Add(failed);
            await db.SaveChangesAsync(CancellationToken.None);

            throw;
        }
        finally
        {
            if (tx is not null)
                await tx.DisposeAsync();
        }
    }

    public async Task EnsureInstalledForCompanyAsync(
        string? countryCode = null,
        CancellationToken ct = default)
    {
        var hasComponents = await GlobalPayrollTenantQuery.PayrollComponents(db, scope)
            .AsNoTracking()
            .AnyAsync(ct);
        if (hasComponents)
            return;

        var hasOrgs = await GlobalPayrollTenantQuery.Organizations(db, scope)
            .AsNoTracking()
            .AnyAsync(ct);
        if (!hasOrgs)
            return;

        var packages = GlobalPayrollDemoPackageCatalog.ForCountry(countryCode);
        foreach (var package in packages)
        {
            try
            {
                await InstallAsync(new DemoPackageInstallRequest
                {
                    PackageCode = package.PackageCode,
                    InstallAsDraft = true,
                    Modules =
                    [
                        GlobalPayrollDemoPackageCatalog.ModuleComponents,
                        GlobalPayrollDemoPackageCatalog.ModuleFormulas,
                        GlobalPayrollDemoPackageCatalog.ModuleStatutory,
                        GlobalPayrollDemoPackageCatalog.ModulePolicies,
                        GlobalPayrollDemoPackageCatalog.ModuleStructures,
                    ],
                }, ct);
            }
            catch
            {
                // Best-effort auto-seed; never block hub reads.
            }
        }
    }

    public async Task<IReadOnlyList<DemoPackageInstallationListItemDto>> ListInstallationsAsync(
        CancellationToken ct)
    {
        var rows = await db.GpDemoPackageInstallations.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r => !r.IsDeleted && r.CompanyId == scope.CompanyId)
            .OrderByDescending(r => r.CreatedDate)
            .Take(100)
            .ToListAsync(ct);

        return rows.Select(r => new DemoPackageInstallationListItemDto(
            r.PublicId,
            r.PackageCode,
            r.PackageVersion,
            r.CountryCode,
            r.Status,
            r.CreatedCount,
            r.SkippedCount,
            r.ConflictCount,
            r.OrganizationId,
            r.LegalEntityId,
            r.ProfileId,
            r.CreatedDate,
            r.Notes)).ToList();
    }

    async Task<InstallPlan> BuildPlanAsync(
        DemoPackageDefinition package,
        IReadOnlyList<string> modules,
        Guid? legalEntityId,
        CancellationToken ct)
    {
        var toCreate = new List<string>();
        var existing = new List<string>();
        var skip = new List<string>();
        var conflicts = new List<string>();
        var missingDeps = new List<string>();
        var existingSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (modules.Contains(GlobalPayrollDemoPackageCatalog.ModuleComponents, StringComparer.OrdinalIgnoreCase))
        {
            var codes = package.Components.Select(c => c.Code).ToList();
            var found = await GlobalPayrollTenantQuery.PayrollComponents(db, scope)
                .AsNoTracking()
                .Where(c => codes.Contains(c.Code))
                .Select(c => new { c.Code, c.Category })
                .ToListAsync(ct);
            var byCode = found.ToDictionary(c => c.Code, c => c.Category, StringComparer.OrdinalIgnoreCase);

            foreach (var component in package.Components)
            {
                var key = $"Component:{component.Code}";
                if (byCode.TryGetValue(component.Code, out var category))
                {
                    existing.Add(key);
                    skip.Add(key);
                    existingSet.Add(key);
                    if (!string.Equals(category, component.Category, StringComparison.OrdinalIgnoreCase))
                        conflicts.Add($"{key} exists with category '{category}'");
                }
                else
                {
                    toCreate.Add(key);
                }
            }
        }

        if (modules.Contains(GlobalPayrollDemoPackageCatalog.ModuleFormulas, StringComparer.OrdinalIgnoreCase))
        {
            var codes = package.Formulas.Select(f => f.Code).ToList();
            var found = await GlobalPayrollTenantQuery.Formulas(db, scope)
                .AsNoTracking()
                .Where(f => codes.Contains(f.Code))
                .Select(f => f.Code)
                .ToListAsync(ct);
            var set = found.ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var formula in package.Formulas)
            {
                var key = $"Formula:{formula.Code}";
                if (set.Contains(formula.Code))
                {
                    existing.Add(key);
                    skip.Add(key);
                    existingSet.Add(key);
                }
                else
                {
                    toCreate.Add(key);
                }
            }
        }

        if (modules.Contains(GlobalPayrollDemoPackageCatalog.ModuleStatutory, StringComparer.OrdinalIgnoreCase))
        {
            var codes = package.StatutoryRules.Select(r => r.Code).ToList();
            var found = await GlobalPayrollTenantQuery.StatutoryRules(db, scope)
                .AsNoTracking()
                .Where(r => codes.Contains(r.Code))
                .Select(r => r.Code)
                .ToListAsync(ct);
            var set = found.ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var rule in package.StatutoryRules)
            {
                var key = $"Statutory:{rule.Code}";
                if (set.Contains(rule.Code))
                {
                    existing.Add(key);
                    skip.Add(key);
                    existingSet.Add(key);
                }
                else
                {
                    toCreate.Add(key);
                }
            }
        }

        if (modules.Contains(GlobalPayrollDemoPackageCatalog.ModulePolicies, StringComparer.OrdinalIgnoreCase))
        {
            var codes = package.Policies.Select(p => p.Code).ToList();
            var found = await GlobalPayrollTenantQuery.PayrollPolicies(db, scope)
                .AsNoTracking()
                .Where(p => codes.Contains(p.Code))
                .Select(p => p.Code)
                .ToListAsync(ct);
            var set = found.ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var policy in package.Policies)
            {
                var key = $"Policy:{policy.Code}";
                if (set.Contains(policy.Code))
                {
                    existing.Add(key);
                    skip.Add(key);
                    existingSet.Add(key);
                }
                else
                {
                    toCreate.Add(key);
                }
            }
        }

        if (modules.Contains(GlobalPayrollDemoPackageCatalog.ModuleStructures, StringComparer.OrdinalIgnoreCase))
        {
            var codes = package.Structures.Select(s => s.Code).ToList();
            var found = await GlobalPayrollTenantQuery.SalaryStructures(db, scope)
                .AsNoTracking()
                .Where(s => codes.Contains(s.Code))
                .Select(s => s.Code)
                .ToListAsync(ct);
            var set = found.ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var structure in package.Structures)
            {
                var key = $"Structure:{structure.Code}";
                if (set.Contains(structure.Code))
                {
                    existing.Add(key);
                    skip.Add(key);
                    existingSet.Add(key);
                }
                else
                {
                    toCreate.Add(key);
                }
            }
        }

        if (modules.Contains(GlobalPayrollDemoPackageCatalog.ModuleTimeMasters, StringComparer.OrdinalIgnoreCase))
        {
            if (legalEntityId is null || legalEntityId == Guid.Empty)
            {
                missingDeps.Add("LegalEntityId is required to install TimeMastersMappings.");
            }
            else
            {
                GpLegalEntity? legalEntity = null;
                try
                {
                    legalEntity = await GlobalPayrollTenantQuery.RequireLegalEntityAsync(
                        db, scope, currentUser, legalEntityId.Value, ct);
                }
                catch (UnauthorizedAccessException)
                {
                    missingDeps.Add($"Legal entity '{legalEntityId}' is outside the active entity session.");
                }
                catch (KeyNotFoundException)
                {
                    missingDeps.Add($"Legal entity '{legalEntityId}' was not found for this company.");
                }
                if (legalEntity is not null)
                {
                    var key = $"TimeMasters:{legalEntity.PublicId:D}";
                    var exists = await GlobalPayrollTenantQuery.TimeMastersMappings(db, scope)
                        .AsNoTracking()
                        .AnyAsync(m => m.LegalEntityId == legalEntity.Id, ct);
                    if (exists)
                    {
                        existing.Add(key);
                        skip.Add(key);
                        existingSet.Add(key);
                    }
                    else
                    {
                        toCreate.Add(key);
                    }
                }
            }
        }

        return new InstallPlan(toCreate, existing, skip, conflicts, missingDeps, existingSet);
    }

    async Task CreateComponentAsync(DemoComponentDef def, string status, CancellationToken ct)
    {
        var component = new GpPayrollComponent
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            Code = def.Code,
            Name = def.Name,
            Description =
                $"MappedFrom:DemoPackage:{def.CountryCode}" +
                $" | Country={def.CountryCode}" +
                $" | Calc={def.CalculationType}" +
                (string.IsNullOrWhiteSpace(def.FormulaReference) ? string.Empty : $" | FormulaRef={def.FormulaReference}"),
            Category = def.Category,
            Status = status,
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
            Status = status,
            CalculationType = def.CalculationType,
            FormulaReference = def.FormulaReference,
            CalculationBase = def.CalculationBase,
            CountryApplicabilityJson = JsonSerializer.Serialize(new[] { def.CountryCode }, JsonOptions),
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

    async Task CreateFormulaAsync(DemoFormulaDef def, string status, CancellationToken ct)
    {
        var formula = new GpPayrollFormula
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            Code = def.Code,
            Name = def.Name,
            FormulaType = "Arithmetic",
            MappedComponentCode = def.MappedComponentCode,
            Status = status,
            CountryCode = def.CountryCode,
            CurrencyCode = def.CurrencyCode,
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
            Status = status,
            AstJson = def.AstJson,
            ExpressionPreview = def.ExpressionPreview,
            ReturnType = "Decimal",
            Precision = 2,
            Rounding = "HalfUp",
            EffectiveFrom = new DateOnly(2026, 1, 1),
            Notes = "Demo package formula",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
            PublishedDate = string.Equals(status, "Published", StringComparison.OrdinalIgnoreCase)
                ? DateTime.UtcNow
                : null,
            PublishedBy = string.Equals(status, "Published", StringComparison.OrdinalIgnoreCase)
                ? scope.UserId
                : null,
            VersionNo = [],
        };
        db.GpPayrollFormulaVersions.Add(version);
        await db.SaveChangesAsync(ct);

        formula.CurrentVersionId = version.Id;
        await db.SaveChangesAsync(ct);
    }

    async Task CreateStatutoryAsync(DemoStatutoryDef def, string status, CancellationToken ct)
    {
        var rule = new GpStatutoryRule
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            Code = def.Code,
            Name = def.Name,
            Description = def.Notes,
            CountryCode = def.CountryCode,
            RuleType = def.RuleType,
            Status = status,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
            VersionNo = [],
        };
        db.GpStatutoryRules.Add(rule);
        await db.SaveChangesAsync(ct);

        var rates = new Dictionary<string, object?>
        {
            ["source"] = "DemoPackage",
            ["countryCode"] = def.CountryCode,
            ["legalReviewRequired"] = true,
            ["ratesConfigured"] = def.EmployeeRate is not null || def.EmployerRate is not null,
        };
        if (def.EmployeeRate is decimal ee) rates["employeeRate"] = ee;
        if (def.EmployerRate is decimal er) rates["employerRate"] = er;
        if (def.WageCeiling is decimal ceiling) rates["wageCeiling"] = ceiling;
        if (def.ContributionCeiling is decimal contrib) rates["contributionCeiling"] = contrib;
        // India ESI: contribution-period continuation is configurable via Statutory Rules RatesJson.
        if (string.Equals(def.RuleType, "ESI", StringComparison.OrdinalIgnoreCase)
            || def.Code.Contains("ESI", StringComparison.OrdinalIgnoreCase))
            rates["continueContributionPeriod"] = true;

        // India PT-TN: half-yearly distribution via FLOOR(liability/6); slabs on SlabsJson.
        if (string.Equals(def.RuleType, "PT", StringComparison.OrdinalIgnoreCase)
            || def.Code.Contains("PT", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var kv in JsonSerializer.Deserialize<Dictionary<string, object?>>(
                         GlobalPayrollIndiaPtHalfYearly.DefaultHalfYearlyRatesJson())
                     ?? [])
                rates[kv.Key] = kv.Value;
        }

        // India TDS-IN: progressive Old & New Regime slabs stored in SlabsJson; metadata in RatesJson.
        var isTds = GlobalPayrollIndiaTdsFormula.IsTdsRule(def.Code, def.RuleType);
        if (isTds)
        {
            foreach (var kv in JsonSerializer.Deserialize<Dictionary<string, object?>>(
                         GlobalPayrollIndiaTdsFormula.DefaultRatesJson())
                     ?? [])
                rates[kv.Key] = kv.Value;
        }

        string? slabsJson = null;
        if (isTds)
            slabsJson = GlobalPayrollIndiaTdsFormula.DefaultSlabsJson();
        else if (string.Equals(def.RuleType, "PT", StringComparison.OrdinalIgnoreCase)
                 || def.Code.Contains("PT", StringComparison.OrdinalIgnoreCase))
            slabsJson = GlobalPayrollIndiaPtHalfYearly.DefaultCompanySlabsJson();

        var version = new GpStatutoryRuleVersion
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            RuleId = rule.Id,
            VersionLabel = "v0.1",
            Status = status,
            EmployeeRate = def.EmployeeRate,
            EmployerRate = def.EmployerRate,
            WageCeiling = def.WageCeiling,
            ContributionCeiling = def.ContributionCeiling,
            RatesJson = JsonSerializer.Serialize(rates, JsonOptions),
            SlabsJson = slabsJson,
            Notes = def.Notes,
            EffectiveFrom = isTds ? new DateOnly(2026, 4, 1) : new DateOnly(2026, 1, 1),
            EffectiveTo = isTds ? new DateOnly(2027, 3, 31) : null,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
            PublishedDate = string.Equals(status, "Published", StringComparison.OrdinalIgnoreCase)
                ? DateTime.UtcNow
                : null,
            PublishedBy = string.Equals(status, "Published", StringComparison.OrdinalIgnoreCase)
                ? scope.UserId
                : null,
            VersionNo = [],
        };
        db.GpStatutoryRuleVersions.Add(version);
        await db.SaveChangesAsync(ct);

        rule.CurrentVersionId = version.Id;
        await db.SaveChangesAsync(ct);
    }

    async Task CreatePolicyAsync(DemoPolicyDef def, string status, CancellationToken ct)
    {
        var policy = new GpPayrollPolicy
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            Code = def.Code,
            Name = def.Name,
            Description = def.Notes,
            CountryCode = def.CountryCode,
            Status = status,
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
            Status = status,
            PayrollFrequency = def.PayrollFrequency,
            ProrationRule = "CalendarDays",
            LopRule = "ProratedEarnings",
            RoundingRule = "HalfUp",
            Notes = def.Notes,
            EffectiveFrom = new DateOnly(2026, 1, 1),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
            PublishedDate = string.Equals(status, "Published", StringComparison.OrdinalIgnoreCase)
                ? DateTime.UtcNow
                : null,
            PublishedBy = string.Equals(status, "Published", StringComparison.OrdinalIgnoreCase)
                ? scope.UserId
                : null,
            VersionNo = [],
        };
        db.GpPayrollPolicyVersions.Add(version);
        await db.SaveChangesAsync(ct);

        policy.CurrentVersionId = version.Id;
        await db.SaveChangesAsync(ct);
    }

    async Task CreateStructureAsync(DemoStructureDef def, string status, CancellationToken ct)
    {
        var structure = new GpSalaryStructure
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            Code = def.Code,
            Name = def.Name,
            Description = $"Demo structure reference gross {def.ReferenceGross:0.##}",
            CountryCode = def.CountryCode,
            SalaryBasis = def.SalaryBasis,
            Status = status,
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
            Status = status,
            EffectiveFrom = new DateOnly(2026, 1, 1),
            Notes = $"Demo package structure (gross {def.ReferenceGross:0.##})",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
            PublishedDate = string.Equals(status, "Published", StringComparison.OrdinalIgnoreCase)
                ? DateTime.UtcNow
                : null,
            PublishedBy = string.Equals(status, "Published", StringComparison.OrdinalIgnoreCase)
                ? scope.UserId
                : null,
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
                LineType = line.LineType,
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

    async Task CreateTimeMastersAsync(
        Guid legalEntityPublicId,
        Guid? profilePublicId,
        string status,
        CancellationToken ct)
    {
        var legalEntity = await GlobalPayrollTenantQuery.RequireLegalEntityAsync(
            db, scope, currentUser, legalEntityPublicId, ct);

        long? profileId = null;
        if (profilePublicId is Guid pid && pid != Guid.Empty)
        {
            var profile = await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.PublicId == pid, ct);
            if (profile is not null)
                profileId = profile.Id;
        }

        var map = new TimeMastersFieldMapDto();
        db.GpTimeMastersMappings.Add(new GpTimeMastersMapping
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            LegalEntityId = legalEntity.Id,
            ProfileId = profileId,
            MappingJson = JsonSerializer.Serialize(map, JsonOptions),
            Status = status,
            EffectiveFrom = new DateOnly(2026, 1, 1),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
            VersionNo = [],
        });
        await db.SaveChangesAsync(ct);
    }

    static DemoPackageDefinition RequirePackage(string? packageCode)
    {
        var package = GlobalPayrollDemoPackageCatalog.Find(packageCode);
        if (package is null)
            throw new InvalidOperationException($"Unknown demo package '{packageCode}'.");
        return package;
    }

    static IReadOnlyList<string> ResolveModules(IReadOnlyList<string>? modules)
    {
        if (modules is null || modules.Count == 0)
            return GlobalPayrollDemoPackageCatalog.AllModules
                .Where(m => m != GlobalPayrollDemoPackageCatalog.ModuleTimeMasters)
                .ToList();

        var selected = modules
            .Where(m => !string.IsNullOrWhiteSpace(m))
            .Select(m => m.Trim())
            .Where(m => GlobalPayrollDemoPackageCatalog.AllModules.Contains(m, StringComparer.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (selected.Count == 0)
            throw new InvalidOperationException("No valid demo package modules were specified.");

        return selected;
    }

    sealed record InstallPlan(
        IReadOnlyList<string> ToCreate,
        IReadOnlyList<string> Existing,
        IReadOnlyList<string> Skip,
        IReadOnlyList<string> Conflicts,
        IReadOnlyList<string> MissingDeps,
        HashSet<string> ExistingSet);
}
