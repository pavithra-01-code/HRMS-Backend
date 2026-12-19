#nullable enable
using System.Text.Json;
using Hrms.DBContext;
using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

public interface IGlobalPayrollFormulaService
{
    Task<IReadOnlyList<GlobalPayrollFormulaListItemDto>> ListAsync(FormulaListParams? query, CancellationToken ct);
    Task<GlobalPayrollFormulaDetailDto> GetAsync(Guid id, CancellationToken ct);
    Task<GlobalPayrollFormulaDetailDto> SaveAsync(SaveGlobalPayrollFormulaDto dto, CancellationToken ct);
    Task<IReadOnlyList<GlobalPayrollFormulaVersionDto>> ListVersionsAsync(Guid id, CancellationToken ct);
    Task<GlobalPayrollFormulaVersionDto> CreateVersionAsync(Guid id, CreateFormulaVersionDto dto, CancellationToken ct);
    Task<GlobalPayrollFormulaValidationDto> ValidateAsync(ValidateFormulaDto dto, CancellationToken ct);
    Task<GlobalPayrollFormulaDetailDto> PublishAsync(Guid id, CancellationToken ct);
    Task<FormulaTestRunResultDto> TestRunAsync(FormulaTestRunDto dto, CancellationToken ct);
    Task<IReadOnlyList<GlobalPayrollFormulaVariableDto>> ListVariablesAsync(string? countryCode, CancellationToken ct);
    Task<IReadOnlyList<GlobalPayrollFormulaFunctionDto>> ListFunctionsAsync(CancellationToken ct);
    Task<(int Created, int Skipped, IReadOnlyList<string> CreatedCodes)> SeedUaeFormulasAsync(CancellationToken ct);
}

public sealed class GlobalPayrollFormulaService(
    HrmsDbContext db,
    ICurrentUserCompanyScope scope,
    ICurrentUserService currentUser) : IGlobalPayrollFormulaService
{
    static readonly JsonSerializerOptions InputJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public async Task<IReadOnlyList<GlobalPayrollFormulaListItemDto>> ListAsync(
        FormulaListParams? query,
        CancellationToken ct)
    {
        // Avoid Include(CurrentVersion) join failures when version FK is unset on empty catalogs.
        var rows = await QueryFormulas().AsNoTracking().ToListAsync(ct);
        var versionIds = rows.Where(r => r.CurrentVersionId is not null).Select(r => r.CurrentVersionId!.Value).Distinct().ToList();
        var versions = versionIds.Count == 0
            ? new Dictionary<long, GpPayrollFormulaVersion>()
            : await GlobalPayrollTenantQuery.FormulaVersions(db, scope)
                .AsNoTracking()
                .Where(v => versionIds.Contains(v.Id))
                .ToDictionaryAsync(v => v.Id, ct);

        var effectiveCountry = LegalEntityScope.ResolveListCountryCode(currentUser, query?.CountryCode);
        if (effectiveCountry is not null)
            rows = rows.Where(f =>
                string.Equals(f.CountryCode, effectiveCountry, StringComparison.OrdinalIgnoreCase)).ToList();

        if (!string.IsNullOrWhiteSpace(query?.Search))
        {
            var term = query.Search.Trim();
            rows = rows.Where(f =>
                f.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || f.Code.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (f.MappedComponentCode?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
        }

        if (!string.IsNullOrWhiteSpace(query?.Status)
            && !string.Equals(query.Status, "all", StringComparison.OrdinalIgnoreCase))
            rows = rows.Where(f =>
                string.Equals(f.Status, query.Status.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        if (!string.IsNullOrWhiteSpace(query?.FormulaType)
            && !string.Equals(query.FormulaType, "all", StringComparison.OrdinalIgnoreCase))
            rows = rows.Where(f =>
                string.Equals(f.FormulaType, query.FormulaType.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        if (!string.IsNullOrWhiteSpace(query?.MappedComponentCode)
            && !string.Equals(query.MappedComponentCode, "all", StringComparison.OrdinalIgnoreCase))
        {
            var mapped = query.MappedComponentCode.Trim();
            rows = rows.Where(f =>
                string.Equals(f.MappedComponentCode, mapped, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        return rows
            .OrderBy(f => f.CountryCode)
            .ThenBy(f => f.Code)
            .Select(f =>
            {
                GpPayrollFormulaVersion? version = null;
                if (f.CurrentVersionId is long vid)
                    versions.TryGetValue(vid, out version);
                return new GlobalPayrollFormulaListItemDto(
                    f.PublicId,
                    f.Code,
                    f.Name,
                    f.FormulaType,
                    f.MappedComponentCode,
                    f.Status,
                    f.CountryCode,
                    f.CurrencyCode,
                    version?.PublicId,
                    version?.VersionLabel,
                    version?.ExpressionPreview,
                    f.CreatedDate,
                    f.ModifiedDate);
            })
            .ToList();
    }

    public async Task<GlobalPayrollFormulaDetailDto> GetAsync(Guid id, CancellationToken ct)
    {
        var formula = await LoadFormulaAsync(id, ct);
        LegalEntityScope.EnsureCountryInSession(currentUser, formula.CountryCode);
        return MapDetail(formula);
    }

    public async Task<GlobalPayrollFormulaDetailDto> SaveAsync(
        SaveGlobalPayrollFormulaDto dto,
        CancellationToken ct)
    {
        var code = (dto.Code ?? "").Trim().ToUpperInvariant();
        var name = (dto.Name ?? "").Trim();
        var country = (dto.CountryCode ?? "IN").Trim().ToUpperInvariant();
        var currency = (dto.CurrencyCode ?? "INR").Trim().ToUpperInvariant();
        var formulaType = string.IsNullOrWhiteSpace(dto.FormulaType) ? "Arithmetic" : dto.FormulaType.Trim();

        if (string.IsNullOrWhiteSpace(code))
            throw new InvalidOperationException("Formula code is required.");
        if (string.IsNullOrWhiteSpace(name))
            throw new InvalidOperationException("Formula name is required.");
        if (country.Length != 2)
            throw new InvalidOperationException("A valid 2-letter country code is required.");
        LegalEntityScope.EnsureCountryInSession(currentUser, country);
        if (!GlobalPayrollFormulaValidator.IsKnownFormulaType(formulaType))
            throw new InvalidOperationException(
                "Formula type must be Fixed, Percentage, DirectInput, Balance, Arithmetic, Conditional, or CapFloor.");

        var mappedIsStatutoryRule = await IsStatutoryRuleCodeAsync(dto.MappedComponentCode, ct);
        GlobalPayrollStatutoryOwnedFormulas.EnsureMappedTargetAllowed(
            dto.MappedComponentCode, mappedIsStatutoryRule);

        var ast = FormulaNode.Deserialize(dto.AstJson);
        var preview = string.IsNullOrWhiteSpace(dto.ExpressionPreview)
            ? ast?.ToPreview()
            : dto.ExpressionPreview.Trim();

        var available = await GetAvailableVariableCodesAsync(country, ct);
        var validation = GlobalPayrollFormulaValidator.Validate(ast, available, formulaType);
        if (!validation.IsValid)
            throw new InvalidOperationException(
                "Cannot save: " + string.Join(" ", validation.Errors.Select(e => e.Message)));

        var resolvedDeps = ResolveDependencies(ast, dto.Dependencies);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        GpPayrollFormula formula;
        GpPayrollFormulaVersion version;

        if (dto.Id is Guid publicId && publicId != Guid.Empty)
        {
            formula = await LoadFormulaAsync(publicId, ct);
            if (string.Equals(formula.Status, "Published", StringComparison.OrdinalIgnoreCase)
                && formula.CurrentVersion?.IsImmutable == true)
            {
                throw new InvalidOperationException(
                    "Published formulas are immutable. Create a new version to edit.");
            }

            if (await QueryFormulas().AnyAsync(f => f.Id != formula.Id && f.Code == code, ct))
                throw new InvalidOperationException($"Formula code '{code}' already exists.");

            formula.Code = code;
            formula.Name = name;
            formula.FormulaType = formulaType;
            formula.MappedComponentCode = NullIfBlank(dto.MappedComponentCode);
            formula.CountryCode = country;
            formula.CurrencyCode = currency;
            formula.ModifiedDate = DateTime.UtcNow;
            formula.ModifiedBy = scope.UserId;

            version = formula.Versions.FirstOrDefault(v =>
                !v.IsDeleted && !v.IsImmutable
                && string.Equals(v.Status, "Draft", StringComparison.OrdinalIgnoreCase))
                ?? formula.CurrentVersion
                ?? throw new InvalidOperationException("No editable formula version found.");

            if (version.IsImmutable)
                throw new InvalidOperationException("Current version is immutable. Create a new version.");

            ApplyVersionFields(version, dto.AstJson, preview, dto.ReturnType, dto.Precision, dto.Rounding,
                dto.EffectiveFrom, dto.EffectiveTo, dto.Notes);
            version.ModifiedDate = DateTime.UtcNow;
            version.ModifiedBy = scope.UserId;

            ReplaceDependencies(version, resolvedDeps);
            AddActivity(formula, version.Id, "Updated", $"Formula {code} updated.");
        }
        else
        {
            if (await QueryFormulas().AnyAsync(f => f.Code == code, ct))
                throw new InvalidOperationException($"Formula code '{code}' already exists.");

            formula = new GpPayrollFormula
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                Code = code,
                Name = name,
                FormulaType = formulaType,
                MappedComponentCode = NullIfBlank(dto.MappedComponentCode),
                Status = "Draft",
                CountryCode = country,
                CurrencyCode = currency,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = scope.UserId,
                IsActive = true,
            };
            db.GpPayrollFormulas.Add(formula);
            await db.SaveChangesAsync(ct);

            version = new GpPayrollFormulaVersion
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                FormulaId = formula.Id,
                VersionLabel = "v0.1",
                Status = "Draft",
                IsImmutable = false,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = scope.UserId,
            };
            ApplyVersionFields(version, dto.AstJson, preview, dto.ReturnType, dto.Precision, dto.Rounding,
                dto.EffectiveFrom, dto.EffectiveTo, dto.Notes);
            db.GpPayrollFormulaVersions.Add(version);
            await db.SaveChangesAsync(ct);

            formula.CurrentVersionId = version.Id;
            ReplaceDependencies(version, resolvedDeps);
            AddActivity(formula, version.Id, "Created", $"Formula {code} created.");
        }

        await SyncMappedComponentFormulaReferenceAsync(
            formula.MappedComponentCode, formula.Code, formula.FormulaType, formula.CountryCode, activateOnPublish: false, ct);

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(formula.PublicId, ct);
    }

    public async Task<IReadOnlyList<GlobalPayrollFormulaVersionDto>> ListVersionsAsync(
        Guid id,
        CancellationToken ct)
    {
        var formula = await LoadFormulaAsync(id, ct);
        return formula.Versions
            .Where(v => !v.IsDeleted)
            .OrderByDescending(v => v.CreatedDate)
            .Select(MapVersion)
            .ToList();
    }

    public async Task<GlobalPayrollFormulaVersionDto> CreateVersionAsync(
        Guid id,
        CreateFormulaVersionDto dto,
        CancellationToken ct)
    {
        var formula = await LoadFormulaAsync(id, ct);
        var source = formula.CurrentVersion
            ?? formula.Versions.Where(v => !v.IsDeleted).OrderByDescending(v => v.CreatedDate).FirstOrDefault()
            ?? throw new InvalidOperationException("Formula has no versions to clone.");

        var nextLabel = string.IsNullOrWhiteSpace(dto.VersionLabel)
            ? NextVersionLabel(formula)
            : dto.VersionLabel.Trim();

        var version = new GpPayrollFormulaVersion
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            FormulaId = formula.Id,
            VersionLabel = nextLabel,
            Status = "Draft",
            IsImmutable = false,
            AstJson = string.IsNullOrWhiteSpace(dto.AstJson) ? source.AstJson : dto.AstJson!,
            ExpressionPreview = string.IsNullOrWhiteSpace(dto.ExpressionPreview)
                ? source.ExpressionPreview
                : dto.ExpressionPreview,
            ReturnType = string.IsNullOrWhiteSpace(dto.ReturnType) ? source.ReturnType : dto.ReturnType!,
            Precision = dto.Precision ?? source.Precision,
            Rounding = string.IsNullOrWhiteSpace(dto.Rounding) ? source.Rounding : dto.Rounding!,
            EffectiveFrom = dto.EffectiveFrom ?? source.EffectiveFrom,
            EffectiveTo = dto.EffectiveTo ?? source.EffectiveTo,
            Notes = dto.Notes ?? source.Notes,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
        };

        if (string.IsNullOrWhiteSpace(version.ExpressionPreview))
        {
            var ast = FormulaNode.Deserialize(version.AstJson);
            version.ExpressionPreview = ast?.ToPreview();
        }

        db.GpPayrollFormulaVersions.Add(version);
        await db.SaveChangesAsync(ct);

        formula.CurrentVersionId = version.Id;
        formula.Status = "Draft";
        formula.ModifiedDate = DateTime.UtcNow;
        formula.ModifiedBy = scope.UserId;

        var clientDeps = dto.Dependencies
            ?? source.Dependencies.Where(d => !d.IsDeleted).Select(d => new SaveFormulaDependencyDto
            {
                DependsOnFormulaCode = d.DependsOnFormulaCode,
                DependsOnComponentCode = d.DependsOnComponentCode,
            }).ToList();
        var versionAst = FormulaNode.Deserialize(version.AstJson);
        ReplaceDependencies(version, ResolveDependencies(versionAst, clientDeps));
        AddActivity(formula, version.Id, "VersionCreated", $"Version {nextLabel} created.");
        await db.SaveChangesAsync(ct);

        return MapVersion(version);
    }

    public async Task<GlobalPayrollFormulaValidationDto> ValidateAsync(
        ValidateFormulaDto dto,
        CancellationToken ct)
    {
        var country = dto.CountryCode ?? "IN";
        var available = await GetAvailableVariableCodesAsync(country, ct);
        var ast = FormulaNode.Deserialize(dto.AstJson);

        var errors = new List<string>();
        var warnings = new List<string>();

        var mappedIsStatutoryRule = await IsStatutoryRuleCodeAsync(dto.MappedComponentCode, ct);
        if (GlobalPayrollStatutoryOwnedFormulas.IsOwnedComponent(dto.MappedComponentCode)
            && !mappedIsStatutoryRule)
        {
            errors.Add(
                $"Component '{dto.MappedComponentCode!.Trim().ToUpperInvariant()}' is calculated by Statutory Rules. " +
                "Open Formula Builder from Statutory Rules instead of the Global Component.");
        }

        var graph = await BuildDependencyGraphAsync(ct);
        if (!string.IsNullOrWhiteSpace(dto.FormulaCode) && dto.Dependencies is { Count: > 0 })
        {
            var code = dto.FormulaCode.Trim().ToUpperInvariant();
            var deps = dto.Dependencies
                .Select(d => d.DependsOnFormulaCode?.Trim().ToUpperInvariant())
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Cast<string>()
                .ToList();
            graph[code] = deps;
        }
        else if (!string.IsNullOrWhiteSpace(dto.FormulaCode))
        {
            // Keep AST Component.* deps in the graph preview for consistency with Save.
            var resolved = ResolveDependencies(ast, dto.Dependencies);
            var code = dto.FormulaCode.Trim().ToUpperInvariant();
            var formulaDeps = resolved
                .Select(d => d.DependsOnFormulaCode?.Trim().ToUpperInvariant())
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Cast<string>()
                .ToList();
            if (formulaDeps.Count > 0)
                graph[code] = formulaDeps;
        }

        var result = GlobalPayrollFormulaValidator.Validate(
            ast,
            available,
            dto.FormulaType,
            graph,
            dto.FormulaCode);

        errors.AddRange(result.Errors.Select(e => e.Message));
        warnings.AddRange(result.Warnings.Select(w => w.Message));

        return new GlobalPayrollFormulaValidationDto(
            errors.Count == 0,
            errors,
            warnings,
            result.Variables,
            result.Depth,
            result.ExpressionPreview);
    }

    public async Task<GlobalPayrollFormulaDetailDto> PublishAsync(Guid id, CancellationToken ct)
    {
        var formula = await LoadFormulaAsync(id, ct);
        var version = formula.CurrentVersion
            ?? throw new InvalidOperationException("Formula has no current version to publish.");

        if (version.IsImmutable
            && string.Equals(version.Status, "Published", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Version is already published.");

        var publishMappedIsRule = await IsStatutoryRuleCodeAsync(formula.MappedComponentCode, ct);
        GlobalPayrollStatutoryOwnedFormulas.EnsureMappedTargetAllowed(
            formula.MappedComponentCode, publishMappedIsRule);

        var available = await GetAvailableVariableCodesAsync(formula.CountryCode, ct);
        var ast = FormulaNode.Deserialize(version.AstJson);
        var graph = await BuildDependencyGraphAsync(ct);
        var validation = GlobalPayrollFormulaValidator.Validate(
            ast,
            available,
            formula.FormulaType,
            graph,
            formula.Code);

        if (!validation.IsValid)
            throw new InvalidOperationException(
                "Cannot publish: " + string.Join(" ", validation.Errors.Select(e => e.Message)));

        // Persist Component.* deps resolved from AST so published formulas stay consistent.
        ReplaceDependencies(version, ResolveDependencies(ast, null));

        version.Status = "Published";
        version.IsImmutable = true;
        version.PublishedDate = DateTime.UtcNow;
        version.PublishedBy = scope.UserId;
        version.ExpressionPreview ??= validation.ExpressionPreview;
        version.ModifiedDate = DateTime.UtcNow;
        version.ModifiedBy = scope.UserId;

        formula.Status = "Published";
        formula.ModifiedDate = DateTime.UtcNow;
        formula.ModifiedBy = scope.UserId;

        AddActivity(formula, version.Id, "Published",
            $"Formula {formula.Code} version {version.VersionLabel} published (immutable).");

        await SyncMappedComponentFormulaReferenceAsync(
            formula.MappedComponentCode, formula.Code, formula.FormulaType, formula.CountryCode, activateOnPublish: true, ct);

        await db.SaveChangesAsync(ct);
        return await GetAsync(formula.PublicId, ct);
    }

    public async Task<FormulaTestRunResultDto> TestRunAsync(FormulaTestRunDto dto, CancellationToken ct)
    {
        string? astJson = dto.AstJson;
        int precision = dto.Precision ?? 2;
        string rounding = dto.Rounding ?? "HalfUp";
        string? preview = null;
        GpPayrollFormulaVersion? version = null;

        if (dto.VersionId is Guid versionId && versionId != Guid.Empty)
        {
            version = await db.GpPayrollFormulaVersions.IgnoreQueryFilters()
                .Include(v => v.Formula)
                .FirstOrDefaultAsync(v =>
                    !v.IsDeleted && v.PublicId == versionId && v.CompanyId == scope.CompanyId, ct)
                ?? throw new KeyNotFoundException("Formula version was not found.");
            GlobalPayrollTenantQuery.EnsureSameCompany(version.CompanyId, scope, "formula version");
            astJson = version.AstJson;
            precision = version.Precision;
            rounding = version.Rounding;
            preview = version.ExpressionPreview;
        }
        else if (dto.FormulaId is Guid formulaId && formulaId != Guid.Empty)
        {
            var formula = await LoadFormulaAsync(formulaId, ct);
            version = formula.CurrentVersion
                ?? throw new InvalidOperationException("Formula has no current version.");
            astJson = version.AstJson;
            precision = version.Precision;
            rounding = version.Rounding;
            preview = version.ExpressionPreview;
        }

        var ast = FormulaNode.Deserialize(astJson);
        preview ??= ast?.ToPreview();

        // Normalize ESI wage aliases / continuation default for Test Run parity with payroll calc.
        var evalInputs = new Dictionary<string, decimal>(dto.Inputs, StringComparer.OrdinalIgnoreCase);
        if (!evalInputs.ContainsKey(GlobalPayrollIndiaEsiFormula.ContinueCoverageVar))
            evalInputs[GlobalPayrollIndiaEsiFormula.ContinueCoverageVar] = 0m;
        GlobalPayrollIndiaEsiFormula.SeedRuntimeWageAliases(evalInputs);

        FormulaTestRunBreakdownDto? breakdown = null;
        var vars = FormulaAstWalker.CollectVariables(ast);
        if (vars.Any(v => string.Equals(v, "Salary.MonthlyStipend", StringComparison.OrdinalIgnoreCase)))
        {
            if (!evalInputs.TryGetValue("Salary.MonthlyStipend", out var stipendVal))
            {
                return new FormulaTestRunResultDto(
                    Success: false,
                    Result: null,
                    Error: "Salary.MonthlyStipend is required and cannot be missing.",
                    Steps: 0,
                    Depth: 0,
                    Passed: false,
                    ExpressionPreview: preview);
            }

            if (stipendVal <= 0m)
            {
                return new FormulaTestRunResultDto(
                    Success: false,
                    Result: null,
                    Error: "Salary.MonthlyStipend must be greater than zero (negative or zero stipend is invalid).",
                    Steps: 0,
                    Depth: 0,
                    Passed: false,
                    ExpressionPreview: preview);
            }
        }

        var mappedCode = version?.Formula?.MappedComponentCode;
        var usesEsiConfig = vars.Any(v => v.StartsWith("Config.ESI.", StringComparison.OrdinalIgnoreCase));
        var usesPtConfig = vars.Any(v => v.StartsWith("Config.PT.", StringComparison.OrdinalIgnoreCase))
            || GlobalPayrollIndiaPtHalfYearly.IsPtRule(mappedCode, null);
        var usesTdsConfig = vars.Any(v => v.StartsWith("Config.TDS.", StringComparison.OrdinalIgnoreCase))
            || GlobalPayrollIndiaTdsFormula.IsTdsRule(mappedCode, null);

        if (usesTdsConfig)
        {
            // Load live TDS-IN statutory rule config if present, falling back to default FY 2026-27 slabs.
            var tdsRule = await GlobalPayrollTenantQuery.StatutoryRules(db, scope)
                .AsNoTracking()
                .Include(r => r.CurrentVersion)
                .Where(r => r.CountryCode == "IN"
                    && (r.RuleType == "TDS" || r.Code == (mappedCode ?? "TDS-IN") || r.Code == "TDS-IN"))
                .OrderByDescending(r => r.Code == (mappedCode ?? "TDS-IN"))
                .ThenByDescending(r => r.Status == "Published")
                .FirstOrDefaultAsync(ct);

            var tdsConfig = GlobalPayrollIndiaTdsFormula.ParseConfiguration(
                tdsRule?.CurrentVersion?.SlabsJson,
                tdsRule?.CurrentVersion?.RatesJson);

            decimal monthlyGross = 0m;
            if (evalInputs.TryGetValue("Salary.Gross", out var grossVal) && grossVal > 0m)
            {
                monthlyGross = grossVal;
            }
            else
            {
                var basic = evalInputs.TryGetValue("Salary.Basic", out var b) ? b : 0m;
                var hra = evalInputs.TryGetValue("Component.HRA", out var h) ? h : 0m;
                var special = evalInputs.TryGetValue("Component.SPECIAL", out var s) ? s : 0m;
                var other = evalInputs.TryGetValue("Component.OTHER_EARN", out var o) ? o : 0m;
                monthlyGross = basic + hra + special + other;
            }

            var regime = evalInputs.TryGetValue(GlobalPayrollIndiaTdsFormula.RegimeCodeVar, out var regCode)
                ? (regCode == 2m ? "Old" : "New")
                : null;
            var ageProfile = evalInputs.TryGetValue(GlobalPayrollIndiaTdsFormula.AgeProfileCodeVar, out var ageCode)
                ? ageCode switch
                {
                    2m => "SuperSenior",
                    1m => "Senior",
                    _ => "Below60",
                }
                : null;
            var exemptions = (evalInputs.TryGetValue(GlobalPayrollIndiaTdsFormula.EligibleDeductionsVar, out var ex) ? ex : 0m)
                + (evalInputs.TryGetValue(GlobalPayrollIndiaTdsFormula.HraExemptionVar, out var hraEx) ? hraEx : 0m);
            var prevEmpIncome = evalInputs.TryGetValue(GlobalPayrollIndiaTdsFormula.PreviousEmployerIncomeVar, out var pei) ? pei : 0m;
            var prevTds = evalInputs.TryGetValue(GlobalPayrollIndiaTdsFormula.PreviousTdsVar, out var ptds) ? ptds : 0m;
            var priorTds = evalInputs.TryGetValue(GlobalPayrollIndiaTdsFormula.PriorTdsVar, out var pt) ? pt : 0m;
            var remainingMonths = evalInputs.TryGetValue(GlobalPayrollIndiaTdsFormula.RemainingMonthsVar, out var rm) && rm >= 1m
                ? (int)rm
                : 12;
            var annualBonus = evalInputs.TryGetValue(GlobalPayrollIndiaTdsFormula.AnnualBonusVar, out var ab) ? ab : 0m;
            var annualVariable = evalInputs.TryGetValue(GlobalPayrollIndiaTdsFormula.AnnualVariablePayVar, out var av) ? av : 0m;
            decimal? annualOverride = evalInputs.TryGetValue(GlobalPayrollIndiaTdsFormula.AnnualGrossOverrideVar, out var ago) && ago > 0m
                ? ago
                : (annualBonus > 0m || annualVariable > 0m ? (monthlyGross * 12m) + annualBonus + annualVariable : null);

            var tdsInput = new GlobalPayrollIndiaTdsFormula.TdsCalculationInput(
                    MonthlyGross: monthlyGross,
                AnnualGrossOverride: annualOverride,
                    Regime: regime,
                AgeProfile: ageProfile,
                    ExemptionsAndDeductions: exemptions,
                PreviousEmployerIncome: prevEmpIncome,
                PreviousTds: prevTds,
                    TdsAlreadyDeducted: priorTds,
                RemainingMonths: remainingMonths);

            var tdsResult = GlobalPayrollIndiaTdsFormula.Calculate(tdsConfig, tdsInput);
            var tdsComparison = GlobalPayrollIndiaTdsFormula.CompareRegimes(tdsConfig, tdsInput);

            GlobalPayrollIndiaTdsFormula.SeedContextFromResult(evalInputs, tdsResult);
            breakdown = GlobalPayrollIndiaTdsFormula.ToFormulaTestRunBreakdown(tdsResult, tdsComparison);
        }
        else if (usesPtConfig || GlobalPayrollIndiaPtHalfYearly.IsPtRule(mappedCode, "PT"))
        {
            var month = evalInputs.TryGetValue("Period.Month", out var m) && m is >= 1 and <= 12
                ? (int)m
                : 4;
            var year = evalInputs.TryGetValue("Period.Year", out var y) && y >= 2000
                ? (int)y
                : DateTime.UtcNow.Year;
            var payrollDate = new DateOnly(year, month, 1);
            var wage = GlobalPayrollIndiaPtHalfYearly.MonthlyPtWageFromContext(evalInputs);
            var hasPrior = evalInputs.ContainsKey("Config.PT.PriorAccumulatedWage")
                || evalInputs.ContainsKey("Config.PT.PriorDeducted");
            GlobalPayrollIndiaPtHalfYearly.PtPeriodState? prior = hasPrior
                ? new GlobalPayrollIndiaPtHalfYearly.PtPeriodState(
                    "",
                    evalInputs.TryGetValue("Config.PT.PriorAccumulatedWage", out var pc) ? pc : 0m,
                    evalInputs.TryGetValue("Config.PT.PriorDeducted", out var pd) ? pd : 0m,
                    evalInputs.TryGetValue("Config.PT.HalfYearlyLiability", out var pl) ? pl : 0m,
                    evalInputs.TryGetValue("Config.PT.HalfYearlyLiability", out var ps) ? ps : 0m,
                    Array.Empty<string>())
                : null;
            var slabs = GlobalPayrollIndiaPtHalfYearly.ParseSlabs(
                null,
                GlobalPayrollIndiaPtHalfYearly.DefaultHalfYearlyRatesJson());
            var ptResult = GlobalPayrollIndiaPtHalfYearly.Calculate(
                payrollDate,
                wage,
                prior,
                slabs,
                fallbackFixed: null,
                ratesJson: GlobalPayrollIndiaPtHalfYearly.DefaultHalfYearlyRatesJson());
            breakdown = GlobalPayrollIndiaPtHalfYearly.BuildTestRunBreakdown(ptResult);
            evalInputs["Config.PT.HalfYearlyLiability"] = ptResult.HalfYearlyLiability;
            evalInputs["Config.PT.MonthlyInstallment"] = ptResult.MonthlyInstallmentBase;
            evalInputs["Config.PT.RemainingLiability"] = Math.Max(
                0m, ptResult.HalfYearlyLiability - ptResult.AlreadyDeductedBefore);
            evalInputs["Config.PT.IsReconciliationMonth"] =
                ptResult.MonthsRemainingIncludingCurrent <= 1 ? 1m : 0m;
            evalInputs["Config.PT.AccumulatedWage"] = ptResult.HalfYearlyAccumulatedWage;
            evalInputs["Statutory.PT.MonthlyWage"] = ptResult.MonthlyPtWage;
        }
        else if (usesEsiConfig || GlobalPayrollIndiaEsiFormula.IsEsiRule(mappedCode, null))
        {
            var esiRule = await GlobalPayrollTenantQuery.StatutoryRules(db, scope)
                .AsNoTracking()
                .Include(r => r.CurrentVersion)
                .Where(r => r.CountryCode == "IN"
                    && (r.RuleType == "ESI" || r.Code == (mappedCode ?? GlobalPayrollIndiaEsiFormula.MappedStatutoryRuleCode) || r.Code == GlobalPayrollIndiaEsiFormula.MappedStatutoryRuleCode))
                .OrderByDescending(r => r.Code == (mappedCode ?? GlobalPayrollIndiaEsiFormula.MappedStatutoryRuleCode))
                .ThenByDescending(r => r.Status == "Published")
                .FirstOrDefaultAsync(ct);

            var esiConfig = GlobalPayrollIndiaEsiFormula.ParseConfiguration(
                esiRule?.CurrentVersion?.WageCeiling,
                esiRule?.CurrentVersion?.EmployeeRate,
                esiRule?.CurrentVersion?.EmployerRate,
                esiRule?.CurrentVersion?.RatesJson);

            if (!evalInputs.ContainsKey(GlobalPayrollIndiaEsiFormula.WageCeilingVar))
                evalInputs[GlobalPayrollIndiaEsiFormula.WageCeilingVar] = esiConfig.WageThreshold;
            if (!evalInputs.ContainsKey(GlobalPayrollIndiaEsiFormula.EmployeeRateVar))
                evalInputs[GlobalPayrollIndiaEsiFormula.EmployeeRateVar] = esiConfig.EmployeeRatePercent;
            if (!evalInputs.ContainsKey(GlobalPayrollIndiaEsiFormula.EmployerRateVar))
                evalInputs[GlobalPayrollIndiaEsiFormula.EmployerRateVar] = esiConfig.EmployerRatePercent;

            breakdown = GlobalPayrollIndiaEsiFormula.BuildTestRunBreakdown(evalInputs, esiConfig);
            if (breakdown.EsiBreakdown is not null)
            {
                evalInputs[GlobalPayrollIndiaEsiFormula.EligibleWageVar] = breakdown.EsiBreakdown.EsiWageBase;
                evalInputs[GlobalPayrollIndiaEsiFormula.EligibleFlagVar] = breakdown.EsiBreakdown.IsEligible ? 1m : 0m;
            }
        }

        var usesEosbConfig = vars.Any(v =>
                v.StartsWith("Config.EOSB.", StringComparison.OrdinalIgnoreCase)
                || string.Equals(v, GlobalPayrollUaeEosbFormula.VarEligibleServiceYears, StringComparison.OrdinalIgnoreCase)
                || string.Equals(v, "Input.EligibleServiceYears", StringComparison.OrdinalIgnoreCase))
            || GlobalPayrollUaeEosbFormula.IsEosbRule(mappedCode, null);

        GlobalPayrollUaeEosbFormula.EosbConfiguration? eosbEffectiveConfig = null;
        decimal eosbEligibleYears = 0m;
        if (usesEosbConfig)
        {
            var eosbRule = await GlobalPayrollTenantQuery.StatutoryRules(db, scope)
                .AsNoTracking()
                .Include(r => r.CurrentVersion)
                .Where(r => r.CountryCode == "AE"
                    && (r.RuleType == "EOSB_GRATUITY" || r.Code == (mappedCode ?? GlobalPayrollUaeEosbFormula.DefaultRuleCode) || r.Code == GlobalPayrollUaeEosbFormula.DefaultRuleCode))
                .OrderByDescending(r => r.Code == (mappedCode ?? GlobalPayrollUaeEosbFormula.DefaultRuleCode))
                .ThenByDescending(r => r.Status == "Published")
                .FirstOrDefaultAsync(ct);

            var baseCfg = GlobalPayrollUaeEosbFormula.ParseConfiguration(eosbRule?.CurrentVersion?.RatesJson);
            eosbEffectiveConfig = GlobalPayrollUaeEosbFormula.ResolveEffectiveConfig(baseCfg, evalInputs);
            GlobalPayrollUaeEosbFormula.SeedConfigContext(evalInputs, eosbEffectiveConfig, overwriteExisting: false);

            // Validate negative service inputs explicitly
            if ((evalInputs.TryGetValue(GlobalPayrollUaeEosbFormula.VarServiceYearsInput, out var sy) && sy < 0m)
                || (evalInputs.TryGetValue(GlobalPayrollUaeEosbFormula.VarServiceMonthsInput, out var sm) && (sm < 0m || sm >= 12m))
                || (evalInputs.TryGetValue(GlobalPayrollUaeEosbFormula.VarEligibleServiceYears, out var esy) && esy < 0m))
            {
                return new FormulaTestRunResultDto(
                    Success: false,
                    Result: null,
                    Error: "The eligible service value is not valid for the configured calculation method.",
                    Steps: 0,
                    Depth: 0,
                    Passed: false,
                    ExpressionPreview: preview);
            }

            eosbEligibleYears = GlobalPayrollUaeEosbFormula.ResolveEligibleServiceYears(evalInputs, eosbEffectiveConfig);
        }

        var usesGpssaConfig = vars.Any(v =>
                v.StartsWith("Config.GPSSA.", StringComparison.OrdinalIgnoreCase))
            || GlobalPayrollUaeGpssaFormula.IsGpssaRule(mappedCode, null);

        GlobalPayrollGpssaSimulationBreakdownDto? gpssaBreakdown = null;
        if (usesGpssaConfig)
        {
            var gpssaRule = await GlobalPayrollTenantQuery.StatutoryRules(db, scope)
                .AsNoTracking()
                .Include(r => r.CurrentVersion)
                .Where(r => r.CountryCode == "AE"
                    && (r.RuleType == "GPSSA" || r.Code == (mappedCode ?? GlobalPayrollUaeGpssaFormula.DefaultRuleCode) || r.Code == GlobalPayrollUaeGpssaFormula.DefaultRuleCode))
                .OrderByDescending(r => r.Code == (mappedCode ?? GlobalPayrollUaeGpssaFormula.DefaultRuleCode))
                .ThenByDescending(r => r.Status == "Published")
                .FirstOrDefaultAsync(ct);

            var baseGpssa = GlobalPayrollUaeGpssaFormula.ParseConfiguration(gpssaRule?.CurrentVersion?.RatesJson);
            var effectiveScheme = GlobalPayrollUaeGpssaFormula.ResolveEffectiveScheme(baseGpssa, evalInputs);
            gpssaBreakdown = GlobalPayrollUaeGpssaFormula.SeedAndComputeBreakdown(evalInputs, effectiveScheme);
        }

        var usesEmployerPensionConfig = vars.Any(v =>
                v.StartsWith("Config.Pension.", StringComparison.OrdinalIgnoreCase))
            || GlobalPayrollUaeEmployerPensionFormula.IsEmployerPensionRule(mappedCode, null);

        GlobalPayrollUaeEmployerPensionFormula.EmployerPensionConfiguration? employerPensionEffectiveConfig = null;
        if (usesEmployerPensionConfig)
        {
            var epRule = await GlobalPayrollTenantQuery.StatutoryRules(db, scope)
                .AsNoTracking()
                .Include(r => r.CurrentVersion)
                .Where(r => r.CountryCode == "AE"
                    && (r.RuleType == "EMPLOYER_PENSION" || r.Code == (mappedCode ?? GlobalPayrollUaeEmployerPensionFormula.DefaultRuleCode) || r.Code == GlobalPayrollUaeEmployerPensionFormula.DefaultRuleCode))
                .OrderByDescending(r => r.Code == (mappedCode ?? GlobalPayrollUaeEmployerPensionFormula.DefaultRuleCode))
                .ThenByDescending(r => r.Status == "Published")
                .FirstOrDefaultAsync(ct);

            var baseEp = GlobalPayrollUaeEmployerPensionFormula.ParseConfiguration(epRule?.CurrentVersion?.RatesJson);
            employerPensionEffectiveConfig = GlobalPayrollUaeEmployerPensionFormula.ResolveEffectiveConfig(baseEp, evalInputs);
            var epValidationError = GlobalPayrollUaeEmployerPensionFormula.ValidateEffectiveConfig(employerPensionEffectiveConfig);
            if (!string.IsNullOrWhiteSpace(epValidationError))
            {
                return new FormulaTestRunResultDto(
                    Success: false,
                    Result: null,
                    Error: epValidationError,
                    Steps: 0,
                    Depth: 0,
                    Passed: false,
                    ExpressionPreview: preview);
            }

            GlobalPayrollUaeEmployerPensionFormula.SeedConfigContext(evalInputs, employerPensionEffectiveConfig, overwriteExisting: false);
            if (!evalInputs.ContainsKey("Salary.ContributionAccountSalary") && evalInputs.TryGetValue("Salary.Basic", out var basicForEp))
                evalInputs["Salary.ContributionAccountSalary"] = basicForEp;
            if (!evalInputs.ContainsKey("Salary.Basic") && evalInputs.TryGetValue("Salary.ContributionAccountSalary", out var csForEp))
                evalInputs["Salary.Basic"] = csForEp;
        }

        var usesDamageRecovery = GlobalPayrollUaeDamageRecoveryFormula.IsDamageRecoveryFormula(
            mappedCode, version?.Formula?.Code, vars);
        var usesVariableEarning = !usesDamageRecovery &&
            GlobalPayrollUaeVariableEarningsFormula.IsVariableEarningFormula(
                mappedCode, version?.Formula?.Code, vars);
        var usesLeaveEncashment = !usesDamageRecovery && !usesVariableEarning &&
            GlobalPayrollUaeLeaveEncashmentFormula.IsLeaveEncashmentFormula(
                mappedCode, version?.Formula?.Code, vars);
        var usesUaeOvertime = !usesDamageRecovery && !usesVariableEarning && !usesLeaveEncashment &&
            GlobalPayrollUaeOvertimeFormula.IsUaeOvertimeFormula(
                mappedCode, version?.Formula?.Code, vars);
        var uaeDeductionKind = !usesDamageRecovery && !usesVariableEarning && !usesLeaveEncashment && !usesUaeOvertime
            ? GlobalPayrollUaeDeductionFormula.ResolveKind(mappedCode, version?.Formula?.Code, vars)
            : null;

        if (usesDamageRecovery)
        {
            var drErr = GlobalPayrollUaeDamageRecoveryFormula.ValidateInputs(evalInputs);
            if (!string.IsNullOrWhiteSpace(drErr))
            {
                return new FormulaTestRunResultDto(
                    Success: false,
                    Result: null,
                    Error: drErr,
                    Steps: 0,
                    Depth: 0,
                    Passed: false,
                    ExpressionPreview: preview);
            }
            GlobalPayrollUaeDamageRecoveryFormula.SeedSafeDefaults(evalInputs);
        }
        else if (usesVariableEarning)
        {
            var veErr = GlobalPayrollUaeVariableEarningsFormula.ValidateInputs(evalInputs);
            if (!string.IsNullOrWhiteSpace(veErr))
            {
                return new FormulaTestRunResultDto(
                    Success: false,
                    Result: null,
                    Error: veErr,
                    Steps: 0,
                    Depth: 0,
                    Passed: false,
                    ExpressionPreview: preview);
            }
            GlobalPayrollUaeVariableEarningsFormula.SeedSafeDefaults(evalInputs);
        }
        else if (usesLeaveEncashment)
        {
            var leErr = GlobalPayrollUaeLeaveEncashmentFormula.ValidateInputs(evalInputs);
            if (!string.IsNullOrWhiteSpace(leErr))
            {
                return new FormulaTestRunResultDto(
                    Success: false,
                    Result: null,
                    Error: leErr,
                    Steps: 0,
                    Depth: 0,
                    Passed: false,
                    ExpressionPreview: preview);
            }
            GlobalPayrollUaeLeaveEncashmentFormula.SeedSafeDefaults(evalInputs);
        }
        else if (usesUaeOvertime)
        {
            var otErr = GlobalPayrollUaeOvertimeFormula.ValidateInputs(evalInputs);
            if (!string.IsNullOrWhiteSpace(otErr))
            {
                return new FormulaTestRunResultDto(
                    Success: false,
                    Result: null,
                    Error: otErr,
                    Steps: 0,
                    Depth: 0,
                    Passed: false,
                    ExpressionPreview: preview);
            }
            GlobalPayrollUaeOvertimeFormula.SeedSafeDefaults(evalInputs);
        }
        else if (uaeDeductionKind.HasValue)
        {
            var dedErr = GlobalPayrollUaeDeductionFormula.ValidateInputs(uaeDeductionKind.Value, evalInputs);
            if (!string.IsNullOrWhiteSpace(dedErr))
            {
                return new FormulaTestRunResultDto(
                    Success: false,
                    Result: null,
                    Error: dedErr,
                    Steps: 0,
                    Depth: 0,
                    Passed: false,
                    ExpressionPreview: preview);
            }
            GlobalPayrollUaeDeductionFormula.SeedSafeDefaults(uaeDeductionKind.Value, evalInputs);
        }

        var result = GlobalPayrollFormulaEvaluator.Evaluate(ast, evalInputs, precision, rounding);
        if (usesDamageRecovery && result.Success && result.Value is not null)
        {
            var astVal = result.Value.Value.AsDecimal();
            var drBreakdown = GlobalPayrollUaeDamageRecoveryFormula.ComputeBreakdown(
                evalInputs, astVal, version?.Formula?.FormulaType ?? "Installment");
            breakdown = new FormulaTestRunBreakdownDto(
                EligibleWage: drBreakdown.ApprovedRecoveryAmount,
                Eligible: drBreakdown.IsApproved && !drBreakdown.DuplicateBlocked ? 1m : 0m,
                EmployeeContribution: drBreakdown.CalculatedDeduction,
                EmployerContribution: 0m,
                Notes: drBreakdown.Notes,
                MonthlyDeduction: drBreakdown.CalculatedDeduction,
                RemainingLiability: drBreakdown.RemainingBalance,
                DamageRecoveryBreakdown: drBreakdown);
        }
        else if (usesVariableEarning && result.Success && result.Value is not null)
        {
            var astVal = result.Value.Value.AsDecimal();
            var isSales = GlobalPayrollUaeVariableEarningsFormula.IsSalesIncentive(
                mappedCode, version?.Formula?.Code, vars);
            var veBreakdown = GlobalPayrollUaeVariableEarningsFormula.ComputeBreakdown(
                evalInputs, astVal, isSales, version?.Formula?.FormulaType);
            breakdown = new FormulaTestRunBreakdownDto(
                EligibleWage: veBreakdown.ApprovedInputAmount,
                Eligible: veBreakdown.IsApproved && !veBreakdown.DuplicateBlocked ? 1m : 0m,
                EmployeeContribution: 0m,
                EmployerContribution: 0m,
                Notes: veBreakdown.Notes,
                VariableEarningBreakdown: veBreakdown);
        }
        else if (usesLeaveEncashment && result.Success && result.Value is not null)
        {
            var astVal = result.Value.Value.AsDecimal();
            var leBreakdown = GlobalPayrollUaeLeaveEncashmentFormula.ComputeBreakdown(
                evalInputs, astVal, precision, rounding);
            breakdown = new FormulaTestRunBreakdownDto(
                EligibleWage: leBreakdown.BasicSalary,
                Eligible: leBreakdown.FinalEligibleDays > 0m && !leBreakdown.DuplicateBlocked ? 1m : 0m,
                EmployeeContribution: 0m,
                EmployerContribution: 0m,
                Notes: leBreakdown.Explanation,
                LeaveEncashmentBreakdown: leBreakdown);
        }
        else if (usesUaeOvertime && result.Success && result.Value is not null)
        {
            var astVal = result.Value.Value.AsDecimal();
            var otBreakdown = GlobalPayrollUaeOvertimeFormula.ComputeBreakdown(
                evalInputs, astVal, precision, rounding);
            breakdown = new FormulaTestRunBreakdownDto(
                EligibleWage: otBreakdown.BasicSalary,
                Eligible: (otBreakdown.NormalOtEligible || otBreakdown.NightOtEligible || otBreakdown.RestDayEligible) && !otBreakdown.DuplicateBlocked ? 1m : 0m,
                EmployeeContribution: 0m,
                EmployerContribution: 0m,
                Notes: otBreakdown.Explanation,
                UaeOvertimeBreakdown: otBreakdown);
        }
        else if (uaeDeductionKind.HasValue && result.Success && result.Value is not null)
        {
            var astVal = result.Value.Value.AsDecimal();
            var dedBreakdown = GlobalPayrollUaeDeductionFormula.ComputeBreakdown(
                uaeDeductionKind.Value,
                evalInputs,
                astVal,
                version?.Formula?.FormulaType,
                precision,
                rounding);
            breakdown = new FormulaTestRunBreakdownDto(
                EligibleWage: dedBreakdown.SalaryBase,
                Eligible: dedBreakdown.IsEligible ? 1m : 0m,
                EmployeeContribution: dedBreakdown.FinalDeduction,
                EmployerContribution: 0m,
                Notes: dedBreakdown.Explanation,
                MonthlyDeduction: dedBreakdown.FinalDeduction,
                RemainingLiability: dedBreakdown.RemainingBalance,
                UaeDeductionBreakdown: dedBreakdown);
        }
        else if (usesEmployerPensionConfig && employerPensionEffectiveConfig is not null && result.Success && result.Value is not null)
        {
            var astVal = result.Value.Value.AsDecimal();
            var epBreakdown = GlobalPayrollUaeEmployerPensionFormula.ComputeBreakdown(
                evalInputs, employerPensionEffectiveConfig, astVal);
            breakdown = new FormulaTestRunBreakdownDto(
                EligibleWage: epBreakdown.UsedContributionSalary,
                Eligible: epBreakdown.ExcludedByGpssa ? 0m : 1m,
                EmployeeContribution: 0m,
                EmployerContribution: epBreakdown.EmployerContribution,
                Notes: epBreakdown.Notes,
                EmployerPensionBreakdown: epBreakdown);
        }
        else if (usesGpssaConfig && gpssaBreakdown is not null && result.Success && result.Value is not null)
        {
            breakdown = new FormulaTestRunBreakdownDto(
                EligibleWage: gpssaBreakdown.ActualContributionSalary,
                Eligible: 1m,
                EmployeeContribution: gpssaBreakdown.EmployeeContribution,
                EmployerContribution: gpssaBreakdown.EmployerContribution,
                Notes: gpssaBreakdown.Notes,
                GpssaBreakdown: gpssaBreakdown);
        }
        else if (usesEosbConfig && eosbEffectiveConfig is not null && result.Success && result.Value is not null)
        {
            var astVal = result.Value.Value.AsDecimal();
            var eosbBreakdown = GlobalPayrollUaeEosbFormula.ComputeBreakdown(
                evalInputs, eosbEffectiveConfig, eosbEligibleYears, astVal);
            breakdown = new FormulaTestRunBreakdownDto(
                EligibleWage: eosbBreakdown.EligibleSalaryBase,
                Eligible: eosbBreakdown.EligibleServiceYears >= eosbBreakdown.MinEligibleServiceYears ? 1m : 0m,
                EmployeeContribution: 0m,
                EmployerContribution: eosbBreakdown.FinalGratuityAmount,
                Notes: eosbBreakdown.Notes,
                EosbBreakdown: eosbBreakdown);
        }
        else if (breakdown is not null && usesPtConfig && result.Success && result.Value is not null)
        {
            breakdown = breakdown with
            {
                EmployeeContribution = result.Value.Value.AsDecimal(),
                MonthlyDeduction = result.Value.Value.AsDecimal(),
            };
        }

        bool? passed = null;
        if (result.Success && dto.ExpectedResult is decimal expected && result.Value is FormulaValue value)
            passed = value.AsDecimal() == expected;

        if (version is not null && result.Success && result.Value is FormulaValue actual)
        {
            // Persist last run on an ephemeral test case if one exists for this version name "Sandbox"
            var sandbox = await db.GpPayrollFormulaTestCases.IgnoreQueryFilters()
                .FirstOrDefaultAsync(t =>
                    !t.IsDeleted
                    && t.FormulaVersionId == version.Id
                    && t.Name == "Sandbox"
                    && t.CompanyId == scope.CompanyId, ct);

            if (sandbox is null)
            {
                sandbox = new GpPayrollFormulaTestCase
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = scope.CompanyId,
                    FormulaVersionId = version.Id,
                    Name = "Sandbox",
                    InputsJson = JsonSerializer.Serialize(dto.Inputs, InputJsonOptions),
                    ExpectedResult = dto.ExpectedResult ?? actual.AsDecimal(),
                    CreatedDate = DateTime.UtcNow,
                    CreatedBy = scope.UserId,
                };
                db.GpPayrollFormulaTestCases.Add(sandbox);
            }
            else
            {
                sandbox.InputsJson = JsonSerializer.Serialize(dto.Inputs, InputJsonOptions);
                if (dto.ExpectedResult is decimal exp)
                    sandbox.ExpectedResult = exp;
            }

            sandbox.LastActualResult = actual.AsDecimal();
            sandbox.LastPassed = passed ?? true;
            sandbox.LastRunDate = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
        }

        return new FormulaTestRunResultDto(
            result.Success,
            result.Success ? result.Value?.AsDecimal() : null,
            result.Error,
            result.Steps,
            result.Depth,
            passed,
            preview,
            breakdown);
    }

    public async Task<IReadOnlyList<GlobalPayrollFormulaVariableDto>> ListVariablesAsync(
        string? countryCode,
        CancellationToken ct)
    {
        var list = GlobalPayrollFormulaVariableCatalog
            .GetVariables(countryCode)
            .Select(v => new GlobalPayrollFormulaVariableDto(
                v.Code, v.Label, v.Group, v.DataType, v.Description))
            .ToList();

        var componentVars = await LoadComponentVariableDefsAsync(countryCode, ct);
        list.AddRange(componentVars.Select(v =>
            new GlobalPayrollFormulaVariableDto(v.Code, v.Label, v.Group, v.DataType, v.Description)));

        return list;
    }

    public Task<IReadOnlyList<GlobalPayrollFormulaFunctionDto>> ListFunctionsAsync(CancellationToken ct)
    {
        IReadOnlyList<GlobalPayrollFormulaFunctionDto> list =
        [
            new("Min", "Min(a, b, …)", "Smallest of the arguments", "Math"),
            new("Max", "Max(a, b, …)", "Largest of the arguments", "Math"),
            new("Round", "Round(value, digits?)", "Round to N decimal places", "Math"),
            new("Abs", "Abs(value)", "Absolute value", "Math"),
        ];
        return Task.FromResult(list);
    }

    private static readonly string[] ExcludedLegacyComponentCodes =
    {
        "GEN_BASIC",
        "GEN_HRA",
        "GEN_SPECIAL",
        "INTERN_BASIC",
        "INTERN_HRA",
        "INTERN_SPECIAL",
    };

    IQueryable<GpPayrollFormula> QueryFormulas() =>
        db.GpPayrollFormulas.IgnoreQueryFilters()
            .Where(f => !f.IsDeleted
                && f.CompanyId == scope.CompanyId
                && !GlobalPayrollTenantQuery.ExcludedLegacyComponentCodes.Contains(f.Code)
                && (f.MappedComponentCode == null
                    || !GlobalPayrollTenantQuery.ExcludedLegacyComponentCodes.Contains(f.MappedComponentCode)));

    async Task<GpPayrollFormula> LoadFormulaAsync(Guid id, CancellationToken ct)
    {
        var formula = await QueryFormulas()
            .Include(f => f.CurrentVersion)
            .Include(f => f.Versions.Where(v => !v.IsDeleted))
                .ThenInclude(v => v.Dependencies.Where(d => !d.IsDeleted))
            .Include(f => f.Versions.Where(v => !v.IsDeleted))
                .ThenInclude(v => v.TestCases.Where(t => !t.IsDeleted))
            .Include(f => f.Activities)
            .FirstOrDefaultAsync(f => f.PublicId == id, ct)
            ?? throw new KeyNotFoundException("Formula was not found.");

        GlobalPayrollTenantQuery.EnsureSameCompany(formula.CompanyId, scope, "formula");
        return formula;
    }

    async Task<Dictionary<string, IReadOnlyList<string>>> BuildDependencyGraphAsync(CancellationToken ct)
    {
        var formulas = await QueryFormulas()
            .AsNoTracking()
            .Include(f => f.CurrentVersion)!.ThenInclude(v => v!.Dependencies)
            .ToListAsync(ct);

        var graph = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in formulas)
        {
            var deps = (f.CurrentVersion?.Dependencies ?? [])
                .Where(d => !d.IsDeleted && !string.IsNullOrWhiteSpace(d.DependsOnFormulaCode))
                .Select(d => d.DependsOnFormulaCode!.Trim().ToUpperInvariant())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            graph[f.Code] = deps;
        }
        return graph;
    }

    async Task<bool> IsStatutoryRuleCodeAsync(string? code, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(code))
            return false;
        var target = code.Trim().ToUpperInvariant();
        return await GlobalPayrollTenantQuery.StatutoryRules(db, scope)
            .AsNoTracking()
            .AnyAsync(r => r.Code.ToUpper() == target, ct);
    }

    /// <summary>
    /// Keeps country-scoped component.CurrentVersion.FormulaReference in sync with the mapped formula.
    /// When publishing a formula, activates its Draft component so Global Components reflects the published state
    /// for both India (IN) and UAE (AE) without cross-country interference.
    /// </summary>
    async Task SyncMappedComponentFormulaReferenceAsync(
        string? mappedComponentCode,
        string formulaCode,
        string formulaType,
        string countryCode,
        bool activateOnPublish,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(mappedComponentCode))
            return;

        var target = mappedComponentCode.Trim().ToUpperInvariant();
        var country = (countryCode ?? "").Trim().ToUpperInvariant();

        // When a formula targets a Statutory Rule (e.g. UAE_EOSB -> UAE-EOSB), preserve the component's
        // Statutory CalculationType & FormulaReference, and auto-activate any country-matched Draft component
        // linked to that Statutory Rule when the formula is Published.
        if (await IsStatutoryRuleCodeAsync(mappedComponentCode, ct))
        {
            if (!activateOnPublish)
            return;

            var statCandidates = await GlobalPayrollTenantQuery.PayrollComponents(db, scope)
                .Include(c => c.CurrentVersion)
                .Where(c => c.CurrentVersion != null
                    && c.CurrentVersion.FormulaReference != null
                    && c.CurrentVersion.FormulaReference.ToUpper() == target)
                .ToListAsync(ct);

            var statComponent = statCandidates.FirstOrDefault(c =>
                !string.IsNullOrEmpty(country)
                && ParseCountryApplicability(c.CurrentVersion?.CountryApplicabilityJson)
                    .Contains(country, StringComparer.OrdinalIgnoreCase))
                ?? statCandidates.FirstOrDefault(c =>
                    ParseCountryApplicability(c.CurrentVersion?.CountryApplicabilityJson).Count == 0);

            if (statComponent is not null
                && string.Equals(statComponent.Status, "Draft", StringComparison.OrdinalIgnoreCase))
            {
                statComponent.Status = "Active";
                statComponent.ModifiedDate = DateTime.UtcNow;
                statComponent.ModifiedBy = scope.UserId;
                if (statComponent.CurrentVersion is not null)
                {
                    statComponent.CurrentVersion.Status = "Active";
                    statComponent.CurrentVersion.ModifiedDate = DateTime.UtcNow;
                    statComponent.CurrentVersion.ModifiedBy = scope.UserId;
                }
                await db.SaveChangesAsync(ct);
            }
            return;
        }

        if (GlobalPayrollStatutoryOwnedFormulas.IsOwnedComponent(mappedComponentCode))
            return;

        var candidates = await GlobalPayrollTenantQuery.PayrollComponents(db, scope)
            .Include(c => c.CurrentVersion)
            .Where(c => c.Code.ToUpper() == target)
            .ToListAsync(ct);

        var component = candidates.FirstOrDefault(c =>
            !string.IsNullOrEmpty(country)
            && ParseCountryApplicability(c.CurrentVersion?.CountryApplicabilityJson)
                .Contains(country, StringComparer.OrdinalIgnoreCase))
            ?? candidates.FirstOrDefault(c =>
                ParseCountryApplicability(c.CurrentVersion?.CountryApplicabilityJson).Count == 0);
        if (component?.CurrentVersion is null)
            return;

        var version = component.CurrentVersion;
        version.FormulaReference = formulaCode.Trim().ToUpperInvariant();
        version.CalculationType = formulaType switch
        {
            _ when formulaType.Equals("Fixed", StringComparison.OrdinalIgnoreCase) => "Fixed",
            _ when formulaType.Equals("Percentage", StringComparison.OrdinalIgnoreCase) => "Percent",
            _ when formulaType.Equals("DirectInput", StringComparison.OrdinalIgnoreCase) => "Input",
            _ when formulaType.Equals("Balance", StringComparison.OrdinalIgnoreCase) => "Formula",
            _ when formulaType.Equals("CapFloor", StringComparison.OrdinalIgnoreCase) => "Formula",
            _ => "Formula",
        };
        version.ModifiedDate = DateTime.UtcNow;
        version.ModifiedBy = scope.UserId;

        if (activateOnPublish
            && string.Equals(component.Status, "Draft", StringComparison.OrdinalIgnoreCase))
        {
            component.Status = "Active";
            component.ModifiedDate = DateTime.UtcNow;
            component.ModifiedBy = scope.UserId;
            if (!version.IsImmutable)
                version.Status = "Active";
        }
    }

    async Task<IReadOnlySet<string>> GetAvailableVariableCodesAsync(string? countryCode, CancellationToken ct)
    {
        var codes = GlobalPayrollFormulaVariableCatalog.GetVariableCodes(countryCode)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var component in await LoadComponentVariableDefsAsync(countryCode, ct))
            codes.Add(component.Code);
        return codes;
    }

    async Task<IReadOnlyList<GlobalPayrollFormulaVariableCatalog.VariableDef>> LoadComponentVariableDefsAsync(
        string? countryCode,
        CancellationToken ct)
    {
        var country = (countryCode ?? "").Trim().ToUpperInvariant();
        if (country == "UK")
            country = "GB";

        var components = await GlobalPayrollTenantQuery.PayrollComponents(db, scope)
            .AsNoTracking()
            .Include(c => c.CurrentVersion)
            .OrderBy(c => c.Code)
            .ToListAsync(ct);

        var defs = new List<GlobalPayrollFormulaVariableCatalog.VariableDef>();
        foreach (var component in components)
        {
            if (!string.IsNullOrEmpty(country))
            {
                var countries = ParseCountryApplicability(component.CurrentVersion?.CountryApplicabilityJson);
                // Empty applicability = global; otherwise require country match.
                if (countries.Count > 0
                    && !countries.Contains(country, StringComparer.OrdinalIgnoreCase))
                    continue;
            }

            var code = component.Code.Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(code))
                continue;

            defs.Add(new GlobalPayrollFormulaVariableCatalog.VariableDef(
                $"Component.{code}",
                component.Name,
                "Components",
                "Number",
                $"{component.Category} component"));
        }

        return defs;
    }

    /// <summary>
    /// Component.* refs from the AST are the source of truth; client formula-deps are preserved.
    /// </summary>
    static List<SaveFormulaDependencyDto> ResolveDependencies(
        FormulaNode? ast,
        List<SaveFormulaDependencyDto>? clientDeps)
    {
        var componentCodes = FormulaAstWalker.CollectVariables(ast)
            .Where(v => v.StartsWith("Component.", StringComparison.OrdinalIgnoreCase))
            .Select(v => v["Component.".Length..].Trim().ToUpperInvariant())
            .Where(c => !string.IsNullOrEmpty(c))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(c => new SaveFormulaDependencyDto { DependsOnComponentCode = c })
            .ToList();

        var formulaDeps = (clientDeps ?? [])
            .Where(d => !string.IsNullOrWhiteSpace(d.DependsOnFormulaCode))
            .Select(d => new SaveFormulaDependencyDto
            {
                DependsOnFormulaCode = d.DependsOnFormulaCode!.Trim().ToUpperInvariant(),
            })
            .GroupBy(d => d.DependsOnFormulaCode!, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();

        // Also keep any client Component.* deps that aren't already in the AST (manual overrides).
        var known = componentCodes
            .Select(d => d.DependsOnComponentCode!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var d in clientDeps ?? [])
        {
            var code = NullIfBlank(d.DependsOnComponentCode)?.ToUpperInvariant();
            if (code is null || known.Contains(code))
                continue;
            known.Add(code);
            componentCodes.Add(new SaveFormulaDependencyDto { DependsOnComponentCode = code });
        }

        return componentCodes.Concat(formulaDeps).ToList();
    }

    static IReadOnlyList<string> ParseCountryApplicability(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];
        try
        {
            var list = JsonSerializer.Deserialize<List<string>>(json) ?? [];
            return list
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Select(c => c.Trim().ToUpperInvariant())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch
        {
            return [];
        }
    }

    void ReplaceDependencies(GpPayrollFormulaVersion version, List<SaveFormulaDependencyDto>? deps)
    {
        foreach (var existing in version.Dependencies.Where(d => !d.IsDeleted).ToList())
            existing.IsDeleted = true;

        if (deps is null) return;
        foreach (var d in deps)
        {
            var formulaCode = NullIfBlank(d.DependsOnFormulaCode)?.ToUpperInvariant();
            var componentCode = NullIfBlank(d.DependsOnComponentCode)?.ToUpperInvariant();
            if (formulaCode is null && componentCode is null) continue;

            version.Dependencies.Add(new GpPayrollFormulaDependency
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                FromFormulaVersionId = version.Id,
                DependsOnFormulaCode = formulaCode,
                DependsOnComponentCode = componentCode,
                CreatedDate = DateTime.UtcNow,
            });
        }
    }

    void AddActivity(GpPayrollFormula formula, long? versionId, string action, string summary)
    {
        formula.Activities.Add(new GpPayrollFormulaActivity
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            FormulaId = formula.Id,
            FormulaVersionId = versionId,
            Action = action,
            Summary = summary,
            ActorUserId = scope.UserId,
            CreatedDate = DateTime.UtcNow,
        });
    }

    static void ApplyVersionFields(
        GpPayrollFormulaVersion version,
        string? astJson,
        string? preview,
        string? returnType,
        int precision,
        string? rounding,
        DateOnly? effectiveFrom,
        DateOnly? effectiveTo,
        string? notes)
    {
        version.AstJson = string.IsNullOrWhiteSpace(astJson) ? "{}" : astJson;
        version.ExpressionPreview = preview;
        version.ReturnType = string.IsNullOrWhiteSpace(returnType) ? "Decimal" : returnType.Trim();
        version.Precision = Math.Clamp(precision, 0, 8);
        version.Rounding = string.IsNullOrWhiteSpace(rounding) ? "HalfUp" : rounding.Trim();
        version.EffectiveFrom = effectiveFrom;
        version.EffectiveTo = effectiveTo;
        version.Notes = NullIfBlank(notes);
    }

    static string NextVersionLabel(GpPayrollFormula formula)
    {
        var max = formula.Versions
            .Where(v => !v.IsDeleted)
            .Select(v => ParseVersionNumber(v.VersionLabel))
            .DefaultIfEmpty(0)
            .Max();
        var next = max + 1;
        return $"v{(next / 10)}.{(next % 10)}";
    }

    static int ParseVersionNumber(string? label)
    {
        if (string.IsNullOrWhiteSpace(label)) return 0;
        var trimmed = label.Trim().TrimStart('v', 'V');
        if (decimal.TryParse(trimmed, System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out var d))
            return (int)(d * 10);
        return 0;
    }

    GlobalPayrollFormulaDetailDto MapDetail(GpPayrollFormula formula)
    {
        var current = formula.CurrentVersion;
        var versions = formula.Versions.Where(v => !v.IsDeleted).OrderByDescending(v => v.CreatedDate).ToList();
        var testCases = (current?.TestCases ?? [])
            .Where(t => !t.IsDeleted)
            .Select(t => new GlobalPayrollFormulaTestCaseDto(
                t.PublicId, t.Name, t.InputsJson, t.ExpectedResult,
                t.LastActualResult, t.LastPassed, t.LastRunDate))
            .ToList();
        var deps = (current?.Dependencies ?? [])
            .Where(d => !d.IsDeleted)
            .Select(d => new GlobalPayrollFormulaDependencyDto(
                d.PublicId, d.DependsOnFormulaCode, d.DependsOnComponentCode))
            .ToList();
        var activities = formula.Activities
            .OrderByDescending(a => a.CreatedDate)
            .Take(40)
            .Select(a => new GlobalPayrollFormulaActivityDto(
                a.PublicId, a.Action, a.Summary, a.CreatedDate, a.ActorUserId))
            .ToList();

        return new GlobalPayrollFormulaDetailDto(
            formula.PublicId,
            formula.Code,
            formula.Name,
            formula.FormulaType,
            formula.MappedComponentCode,
            formula.Status,
            formula.CountryCode,
            formula.CurrencyCode,
            current?.PublicId,
            current is null ? null : MapVersion(current),
            versions.Select(MapVersion).ToList(),
            testCases,
            deps,
            activities,
            formula.CreatedDate,
            formula.ModifiedDate);
    }

    static GlobalPayrollFormulaVersionDto MapVersion(GpPayrollFormulaVersion v) =>
        new(
            v.PublicId,
            v.VersionLabel,
            v.Status,
            v.IsImmutable,
            v.AstJson,
            v.ExpressionPreview,
            v.ReturnType,
            v.Precision,
            v.Rounding,
            v.EffectiveFrom,
            v.EffectiveTo,
            v.Notes,
            v.CreatedDate,
            v.PublishedDate);

    public async Task<(int Created, int Skipped, IReadOnlyList<string> CreatedCodes)> SeedUaeFormulasAsync(
        CancellationToken ct)
    {
        LegalEntityScope.EnsureCountryInSession(currentUser, "AE");
        var createdCodes = new List<string>();
        var skipped = 0;
        var effectiveFrom = new DateOnly(DateTime.UtcNow.Year, 1, 1);

        var allSpecs = GlobalPayrollUaeFormulaCatalog.Formulas
            .Concat(GlobalPayrollUaeFormulaCatalog.StatutoryFormulas)
            .Concat(GlobalPayrollUaeFormulaCatalog.PayBasisFormulas);

        foreach (var spec in allSpecs)
        {
            var exists = await QueryFormulas()
                .AsNoTracking()
                .AnyAsync(f => f.Code == spec.Code, ct);
            if (exists)
            {
                skipped++;
                continue;
            }

            var ast = spec.BuildAst();
            await SaveAsync(new SaveGlobalPayrollFormulaDto
            {
                Code = spec.Code,
                Name = spec.Name,
                FormulaType = spec.FormulaType,
                MappedComponentCode = spec.TargetComponentCode,
                CountryCode = GlobalPayrollUaeFormulaCatalog.CountryCode,
                CurrencyCode = GlobalPayrollUaeFormulaCatalog.CurrencyCode,
                AstJson = FormulaNode.Serialize(ast),
                ExpressionPreview = spec.ExpressionPreview,
                ReturnType = spec.ReturnType,
                Precision = 2,
                Rounding = "HalfUp",
                EffectiveFrom = effectiveFrom,
                Notes = spec.Notes,
            }, ct);
            createdCodes.Add(spec.Code);
        }

        return (createdCodes.Count, skipped, createdCodes);
    }

    static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
