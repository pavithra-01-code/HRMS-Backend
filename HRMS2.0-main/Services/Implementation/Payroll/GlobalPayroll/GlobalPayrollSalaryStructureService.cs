#nullable enable
using Hrms.DBContext;
using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

public interface IGlobalPayrollSalaryStructureService
{
    Task<GlobalPayrollSalaryStructureSummaryDto> GetSummaryAsync(CancellationToken ct);
    Task<IReadOnlyList<GlobalPayrollSalaryStructureListItemDto>> ListAsync(
        string? search,
        string? countryCode,
        string? status,
        CancellationToken ct,
        string? employeeCategory = null,
        Guid? legalEntityId = null);
    Task<GlobalPayrollSalaryStructureDetailDto> GetAsync(Guid id, CancellationToken ct);
    Task<GlobalPayrollSalaryStructureDetailDto> SaveAsync(SaveGlobalPayrollSalaryStructureDto dto, CancellationToken ct);
    Task<IReadOnlyList<GlobalPayrollSalaryStructureVersionDto>> ListVersionsAsync(Guid id, CancellationToken ct);
    Task<GlobalPayrollSalaryStructureVersionDto> CreateVersionAsync(
        Guid id,
        CreateSalaryStructureVersionDto dto,
        CancellationToken ct);
    Task<GlobalPayrollSalaryStructureValidationDto> ValidateAsync(ValidateSalaryStructureDto dto, CancellationToken ct);
    Task<GlobalPayrollSalaryStructureDetailDto> PublishAsync(Guid id, CancellationToken ct);
    Task<GlobalPayrollSalaryStructureDetailDto> RetireAsync(Guid id, CancellationToken ct);
    Task<SeedUaeSalaryStructuresResultDto> SeedUaeStructuresAsync(CancellationToken ct);
    Task<GlobalPayrollSalaryStructureSimulationDto> SimulateAsync(SimulateSalaryStructureDto dto, CancellationToken ct);
}

public sealed class GlobalPayrollSalaryStructureService(
    HrmsDbContext db,
    ICurrentUserCompanyScope scope,
    ICurrentUserService currentUser) : IGlobalPayrollSalaryStructureService
{
    public async Task<GlobalPayrollSalaryStructureSummaryDto> GetSummaryAsync(CancellationToken ct)
    {
        var structures = await QueryStructures().AsNoTracking().ToListAsync(ct);
        var sessionCountry = LegalEntityScope.SessionCountryFilter(currentUser);
        if (sessionCountry is not null)
            structures = structures.Where(s => s.CountryCode.Equals(sessionCountry, StringComparison.OrdinalIgnoreCase)).ToList();
        return new GlobalPayrollSalaryStructureSummaryDto(
            structures.Count,
            structures.Count(s => string.Equals(s.Status, "Draft", StringComparison.OrdinalIgnoreCase)),
            structures.Count(s => string.Equals(s.Status, "Published", StringComparison.OrdinalIgnoreCase)),
            structures.Count(s => string.Equals(s.Status, "Active", StringComparison.OrdinalIgnoreCase)));
    }

    public async Task<IReadOnlyList<GlobalPayrollSalaryStructureListItemDto>> ListAsync(
        string? search,
        string? countryCode,
        string? status,
        CancellationToken ct,
        string? employeeCategory = null,
        Guid? legalEntityId = null)
    {
        countryCode = LegalEntityScope.ResolveListCountryCode(currentUser, countryCode);

        // Soft company-scoped LE resolve for list display (name/employee counts).
        // Avoid RequireLegalEntityAsync here — Finance/HR workspace LE switches within the
        // same company must not 401/stall the Salary Structures desk.
        GpLegalEntity? scopedLegalEntity = null;
        if (legalEntityId is Guid lePublicId && lePublicId != Guid.Empty)
        {
            scopedLegalEntity = await GlobalPayrollTenantQuery.LegalEntities(db, scope)
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.PublicId == lePublicId, ct);
            if (scopedLegalEntity is not null && string.IsNullOrWhiteSpace(countryCode))
                countryCode = scopedLegalEntity.CountryCode;
        }

        if (scopedLegalEntity is not null
            && !string.IsNullOrWhiteSpace(scopedLegalEntity.CountryCode)
            && (string.IsNullOrWhiteSpace(countryCode)
                || !countryCode.Equals(scopedLegalEntity.CountryCode, StringComparison.OrdinalIgnoreCase)))
        {
            countryCode = scopedLegalEntity.CountryCode;
        }

        // Filter in SQL before Include so Remote UAT does not load every country's lines.
        var structureQuery = QueryStructures().AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(countryCode))
        {
            var cc = countryCode.Trim().ToUpperInvariant();
            structureQuery = structureQuery.Where(s => s.CountryCode == cc);
        }

        if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "all", StringComparison.OrdinalIgnoreCase))
        {
            var st = status.Trim();
            structureQuery = structureQuery.Where(s => s.Status == st);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            structureQuery = structureQuery.Where(s =>
                s.Name.Contains(term)
                || s.Code.Contains(term)
                || (s.Description != null && s.Description.Contains(term)));
        }

        var structures = await structureQuery
            .Include(s => s.CurrentVersion)!.ThenInclude(v => v!.Lines)
            .ToListAsync(ct);

        if (!string.IsNullOrWhiteSpace(employeeCategory))
        {
            var category = employeeCategory.Trim();
            structures = structures.Where(s =>
            {
                var cats = GlobalPayrollEmployeeCategoryCatalog.Deserialize(
                    s.EligibleEmployeeCategoriesJson, s.EmployeeCategory);
                // Unmapped structures remain visible with warning (legacy), not hard-hidden.
                return cats.Count == 0
                    || cats.Any(c => string.Equals(c, category, StringComparison.OrdinalIgnoreCase));
            }).ToList();
        }

        var structureIds = structures.Select(s => s.Id).ToList();
        var scopedLeId = scopedLegalEntity?.Id;
        var employeeCounts = structureIds.Count == 0
            ? new Dictionary<long, int>()
            : await GlobalPayrollTenantQuery.EmployeePayrollProfiles(db, scope)
                .AsNoTracking()
                .Where(p => p.SalaryStructureId.HasValue
                    && structureIds.Contains(p.SalaryStructureId.Value)
                    && p.Status != "Superseded"
                    && p.Status != "Inactive"
                    && (scopedLeId == null || p.LegalEntityId == scopedLeId))
                .GroupBy(p => p.SalaryStructureId!.Value)
                .Select(g => new { StructureId = g.Key, Count = g.Select(x => x.EmployeeId).Distinct().Count() })
                .ToDictionaryAsync(x => x.StructureId, x => x.Count, ct);

        // Prefer the session-bound legal entity for Country/Entity display when available;
        // otherwise fall back to the first active entity for that country.
        var activeLegalEntities = await GlobalPayrollTenantQuery.LegalEntities(db, scope)
            .AsNoTracking()
            .Where(le => le.Status == "Active")
            .Select(le => new { le.Id, le.CountryCode, le.Name, le.CurrencyCode })
            .ToListAsync(ct);
        var sessionLeId = currentUser.LegalEntityId;
        var legalEntitiesByCountry = activeLegalEntities
            .GroupBy(le => le.CountryCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g =>
                {
                    var preferred = sessionLeId is long id
                        ? g.FirstOrDefault(x => x.Id == id)
                        : null;
                    var pick = preferred ?? g.OrderBy(x => x.Id).First();
                    return new { pick.Name, Currency = pick.CurrencyCode };
                },
                StringComparer.OrdinalIgnoreCase);

        return structures
            .OrderBy(s => s.CountryCode)
            .ThenBy(s => s.Code)
            .Select(s =>
            {
                var v = s.CurrentVersion;
                var activeLines = v?.Lines
                    .Where(l => !l.IsDeleted)
                    .OrderBy(l => l.SortOrder)
                    .ToList() ?? [];
                var lineCount = activeLines.Count;
                var componentNames = activeLines
                    .Select(l => !string.IsNullOrWhiteSpace(l.ComponentName) ? l.ComponentName! : l.ComponentCode)
                    .ToList();
                var cats = GlobalPayrollEmployeeCategoryCatalog.Deserialize(
                    s.EligibleEmployeeCategoriesJson, s.EmployeeCategory);
                employeeCounts.TryGetValue(s.Id, out var empCount);
                legalEntitiesByCountry.TryGetValue(s.CountryCode, out var leInfo);
                var currency = scopedLegalEntity?.CurrencyCode
                    ?? leInfo?.Currency
                    ?? (string.Equals(s.CountryCode, "AE", StringComparison.OrdinalIgnoreCase) ? "AED"
                        : string.Equals(s.CountryCode, "IN", StringComparison.OrdinalIgnoreCase) ? "INR"
                        : null);
                // Prefer the workspace-selected legal entity over the country fallback (first AE LE).
                var entityName = scopedLegalEntity?.Name ?? leInfo?.Name;
                return new GlobalPayrollSalaryStructureListItemDto(
                    s.PublicId,
                    s.Code,
                    s.Name,
                    s.Description,
                    s.CountryCode,
                    s.EmployeeCategory,
                    cats,
                    s.SalaryBasis,
                    s.Status,
                    v?.VersionLabel ?? "v0.1",
                    v?.PublicId,
                    lineCount,
                    v?.EffectiveFrom,
                    s.ModifiedDate ?? s.CreatedDate,
                    HasCategoryMappingWarning: cats.Count == 0,
                    ComponentNames: componentNames,
                    EmployeeCount: empCount,
                    EffectiveTo: v?.EffectiveTo,
                    CurrencyCode: currency,
                    LegalEntityName: entityName);
            })
            .ToList();
    }

    public async Task<GlobalPayrollSalaryStructureDetailDto> GetAsync(Guid id, CancellationToken ct)
    {
        // Read path: no-tracking + split queries avoids cartesian explosion on
        // versions × lines × activities (Remote UAT was timing out at 90s+).
        var structure = await QueryStructures()
            .AsNoTracking()
            .AsSplitQuery()
            .Include(s => s.CurrentVersion)!.ThenInclude(v => v!.Lines)
            .Include(s => s.Versions).ThenInclude(v => v.Lines)
            .Include(s => s.Activities.OrderByDescending(a => a.CreatedDate).Take(40))
            .FirstOrDefaultAsync(s => s.PublicId == id, ct)
            ?? throw new KeyNotFoundException("Salary structure was not found.");
        GlobalPayrollTenantQuery.EnsureSameCompany(structure.CompanyId, scope, "salary structure");
        LegalEntityScope.EnsureCountryInSession(currentUser, structure.CountryCode);
        return MapDetail(structure);
    }

    public async Task<GlobalPayrollSalaryStructureDetailDto> SaveAsync(
        SaveGlobalPayrollSalaryStructureDto dto,
        CancellationToken ct)
    {
        var code = string.IsNullOrWhiteSpace(dto.Code)
            ? throw new InvalidOperationException("Salary structure code is required.")
            : dto.Code.Trim().ToUpperInvariant();
        var name = string.IsNullOrWhiteSpace(dto.Name)
            ? throw new InvalidOperationException("Salary structure name is required.")
            : dto.Name.Trim();
        var country = NormalizeCountryCode(dto.CountryCode);
        LegalEntityScope.EnsureCountryInSession(currentUser, country);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        GpSalaryStructure structure;
        GpSalaryStructureVersion version;

        if (dto.Id is Guid publicId && publicId != Guid.Empty)
        {
            structure = await LoadStructureAsync(publicId, ct);
            version = structure.Versions.FirstOrDefault(v =>
                !v.IsDeleted && !v.IsImmutable
                && (string.Equals(v.Status, "Draft", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(v.Status, "Active", StringComparison.OrdinalIgnoreCase)))
                ?? throw new InvalidOperationException(
                    "Only draft/active versions can be edited. Create a new version to change an immutable structure.");

            if (await QueryStructures().AnyAsync(s => s.Id != structure.Id && s.Code == code, ct))
                throw new InvalidOperationException($"Salary structure code '{code}' already exists.");

            structure.Code = code;
            structure.Name = name;
            structure.Description = TrimOrNull(dto.Description);
            structure.CountryCode = country;
            ApplyCategoryFields(structure, dto);
            structure.SalaryBasis = TrimOrNull(dto.SalaryBasis);
            if (!string.IsNullOrWhiteSpace(dto.Status))
                structure.Status = NormalizeMasterStatus(dto.Status);
            structure.ModifiedDate = DateTime.UtcNow;
            structure.ModifiedBy = scope.UserId;

            version.EffectiveFrom = dto.EffectiveFrom ?? version.EffectiveFrom;
            version.EffectiveTo = dto.EffectiveTo ?? version.EffectiveTo;
            if (dto.Notes is not null)
                version.Notes = TrimOrNull(dto.Notes);
            version.ModifiedDate = DateTime.UtcNow;
            version.ModifiedBy = scope.UserId;

            ReplaceLines(version, dto.Lines);
            WriteActivity(
                structure.Id,
                version.Id,
                "Updated",
                $"Salary structure '{structure.Name}' updated.");
        }
        else
        {
            if (await QueryStructures().AnyAsync(s => s.Code == code, ct))
                throw new InvalidOperationException($"Salary structure code '{code}' already exists.");

            structure = new GpSalaryStructure
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                Code = code,
                Name = name,
                Description = TrimOrNull(dto.Description),
                CountryCode = country,
                SalaryBasis = TrimOrNull(dto.SalaryBasis),
                Status = NormalizeMasterStatus(dto.Status),
                CreatedDate = DateTime.UtcNow,
                CreatedBy = scope.UserId,
            };
            ApplyCategoryFields(structure, dto);
            db.GpSalaryStructures.Add(structure);
            await db.SaveChangesAsync(ct);

            version = new GpSalaryStructureVersion
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                StructureId = structure.Id,
                VersionLabel = "v0.1",
                Status = string.Equals(structure.Status, "Published", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(structure.Status, "Active", StringComparison.OrdinalIgnoreCase)
                    ? structure.Status
                    : "Draft",
                IsImmutable = false,
                EffectiveFrom = dto.EffectiveFrom,
                EffectiveTo = dto.EffectiveTo,
                Notes = TrimOrNull(dto.Notes),
                CreatedDate = DateTime.UtcNow,
                CreatedBy = scope.UserId,
            };
            db.GpSalaryStructureVersions.Add(version);
            await db.SaveChangesAsync(ct);

            structure.CurrentVersionId = version.Id;
            ReplaceLines(version, dto.Lines);
            WriteActivity(
                structure.Id,
                version.Id,
                "Created",
                $"Salary structure '{structure.Name}' created as {structure.Status}.");
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(structure.PublicId, ct);
    }

    public async Task<IReadOnlyList<GlobalPayrollSalaryStructureVersionDto>> ListVersionsAsync(
        Guid id,
        CancellationToken ct)
    {
        var structure = await LoadStructureAsync(id, ct);
        return structure.Versions
            .Where(v => !v.IsDeleted)
            .OrderByDescending(v => v.CreatedDate)
            .Select(MapVersion)
            .ToList();
    }

    public async Task<GlobalPayrollSalaryStructureVersionDto> CreateVersionAsync(
        Guid id,
        CreateSalaryStructureVersionDto dto,
        CancellationToken ct)
    {
        var structure = await LoadStructureAsync(id, ct);
        if (structure.Versions.Any(v =>
                !v.IsDeleted
                && !v.IsImmutable
                && string.Equals(v.Status, "Draft", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException(
                "Finish or publish the existing draft version before creating another.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var label = string.IsNullOrWhiteSpace(dto.VersionLabel)
            ? GlobalPayrollConfigurationTemplateRules.NextVersionLabel(
                structure.Versions.Where(v => !v.IsDeleted).Select(v => v.VersionLabel))
            : dto.VersionLabel.Trim();

        if (structure.Versions.Any(v =>
                !v.IsDeleted && string.Equals(v.VersionLabel, label, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"Version label '{label}' already exists.");

        GpSalaryStructureVersion? source = null;
        if (dto.SourceVersionId is Guid sourceId && sourceId != Guid.Empty)
            source = structure.Versions.FirstOrDefault(v => !v.IsDeleted && v.PublicId == sourceId);
        source ??= ResolveVersion(structure, null);

        foreach (var prior in structure.Versions.Where(v =>
                     !v.IsDeleted
                     && v.Id != source.Id
                     && (string.Equals(v.Status, "Active", StringComparison.OrdinalIgnoreCase)
                         || string.Equals(v.Status, "Published", StringComparison.OrdinalIgnoreCase))))
        {
            prior.Status = "Superseded";
            prior.IsImmutable = true;
            prior.ModifiedDate = DateTime.UtcNow;
        }

        var version = new GpSalaryStructureVersion
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            StructureId = structure.Id,
            VersionLabel = label,
            Status = "Draft",
            IsImmutable = false,
            EffectiveFrom = dto.EffectiveFrom ?? source.EffectiveFrom,
            EffectiveTo = dto.EffectiveTo ?? source.EffectiveTo,
            Notes = source.Notes,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
        };
        db.GpSalaryStructureVersions.Add(version);
        await db.SaveChangesAsync(ct);

        var sourceLines = source.Lines
            .Where(l => !l.IsDeleted)
            .OrderBy(l => l.SortOrder)
            .Select(l => new SaveSalaryStructureLineDto
            {
                ComponentCode = l.ComponentCode,
                ComponentName = l.ComponentName,
                LineType = l.LineType,
                FormulaReference = l.FormulaReference,
                FixedAmount = l.FixedAmount,
                PercentOfBase = l.PercentOfBase,
                PercentBase = l.PercentBase,
                SortOrder = l.SortOrder,
            })
            .ToList();
        ReplaceLines(version, sourceLines);

        structure.CurrentVersionId = version.Id;
        structure.Status = "Draft";
        structure.ModifiedDate = DateTime.UtcNow;
        structure.ModifiedBy = scope.UserId;
        WriteActivity(structure.Id, version.Id, "VersionCreated", $"Version {label} created.");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return MapVersion(version);
    }

    private static readonly HashSet<string> EmployerLiabilityComponentCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        "EMPLOYER_PENSION",
        "EOSB_GRATUITY",
        "EPF_ER",
        "ESI_ER"
    };

    public async Task<GlobalPayrollSalaryStructureValidationDto> ValidateAsync(
        ValidateSalaryStructureDto dto,
        CancellationToken ct)
    {
        var errors = new List<string>();
        var warnings = new List<string>();
        IReadOnlyList<SaveSalaryStructureLineDto> lines;

        if (dto.Lines is { Count: > 0 })
        {
            lines = dto.Lines;
        }
        else if (dto.Id is Guid id && id != Guid.Empty)
        {
            var structure = await LoadStructureAsync(id, ct);
            var version = ResolveVersion(structure, null);
            if (version.EffectiveFrom.HasValue && version.EffectiveTo.HasValue && version.EffectiveTo < version.EffectiveFrom)
                errors.Add($"EffectiveTo ({version.EffectiveTo:yyyy-MM-dd}) cannot be earlier than EffectiveFrom ({version.EffectiveFrom:yyyy-MM-dd}).");
            lines = version.Lines
                .Where(l => !l.IsDeleted)
                .OrderBy(l => l.SortOrder)
                .Select(ToSaveLine)
                .ToList();
        }
        else
        {
            lines = [];
        }

        if (lines.Count == 0)
            errors.Add("At least one salary structure line is required.");

        var formulaEntries = await GlobalPayrollTenantQuery.Formulas(db, scope)
            .AsNoTracking()
            .Select(f => new { f.Code, f.MappedComponentCode })
            .ToListAsync(ct);
        var formulaByCode = formulaEntries
            .GroupBy(f => f.Code, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().MappedComponentCode, StringComparer.OrdinalIgnoreCase);

        var statutoryCodes = await GlobalPayrollTenantQuery.StatutoryRules(db, scope)
            .AsNoTracking()
            .Select(r => r.Code)
            .ToListAsync(ct);
        var statutoryCodeSet = new HashSet<string>(statutoryCodes, StringComparer.OrdinalIgnoreCase);

        var employerComponentCodes = await GlobalPayrollTenantQuery.PayrollComponents(db, scope)
            .AsNoTracking()
            .Where(c => c.Category == "Employer Liabilities" || c.Category == "EmployerContribution" || c.Category == "Employer")
            .Select(c => c.Code)
            .ToListAsync(ct);
        var employerLiabilitySet = new HashSet<string>(EmployerLiabilityComponentCodes, StringComparer.OrdinalIgnoreCase);
        foreach (var ec in employerComponentCodes)
            employerLiabilitySet.Add(ec);

        var formulaRefs = new List<string>();
        var seenComponents = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            var prefix = $"Line {i + 1}";
            var compCode = (line.ComponentCode ?? "").Trim().ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(compCode))
            {
                errors.Add($"{prefix}: ComponentCode is required.");
            }
            else if (!seenComponents.Add(compCode))
            {
                errors.Add($"{prefix}: Duplicate component mapping '{compCode}'.");
            }

            var lineType = (line.LineType ?? "Fixed").Trim();
            var isStatutoryLine =
                string.Equals(lineType, "Statutory", StringComparison.OrdinalIgnoreCase)
                || string.Equals(lineType, "Deduction", StringComparison.OrdinalIgnoreCase)
                || string.Equals(lineType, "Contribution", StringComparison.OrdinalIgnoreCase)
                || string.Equals(lineType, "EmployerContribution", StringComparison.OrdinalIgnoreCase);

            // Safeguard: employer liability components must NEVER be employee net-pay deductions.
            if (!string.IsNullOrWhiteSpace(compCode)
                && employerLiabilitySet.Contains(compCode)
                && string.Equals(lineType, "Deduction", StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"{prefix}: Employer liability component '{compCode}' cannot be configured as an employee net-pay Deduction.");
            }

            if (string.Equals(lineType, "Formula", StringComparison.OrdinalIgnoreCase)
                && string.IsNullOrWhiteSpace(line.FormulaReference))
                errors.Add($"{prefix}: Formula line type requires FormulaReference.");

            if (string.Equals(lineType, "Percent", StringComparison.OrdinalIgnoreCase)
                && line.PercentOfBase is null)
                errors.Add($"{prefix}: Percent line type requires PercentOfBase.");

            if (string.Equals(lineType, "Statutory", StringComparison.OrdinalIgnoreCase)
                && string.IsNullOrWhiteSpace(line.FormulaReference))
                errors.Add($"{prefix}: Statutory line '{line.ComponentCode}' requires a linked statutory rule code.");

            if (!string.IsNullOrWhiteSpace(line.FormulaReference))
            {
                var refCode = line.FormulaReference.Trim().ToUpperInvariant();
                if (isStatutoryLine)
                {
                    if (formulaByCode.TryGetValue(refCode, out var mappedTarget))
                    {
                        formulaRefs.Add(refCode);
                        if (!string.IsNullOrWhiteSpace(mappedTarget)
                            && !string.IsNullOrWhiteSpace(compCode)
                            && !string.Equals(mappedTarget, compCode, StringComparison.OrdinalIgnoreCase))
                        {
                            errors.Add($"{prefix}: Formula '{refCode}' targets component '{mappedTarget}', not '{compCode}'.");
                        }
                    }
                    else if (!statutoryCodeSet.Contains(refCode))
                    {
                        errors.Add($"{prefix}: Statutory rule or formula '{refCode}' was not found.");
                    }
                }
                else
                {
                    formulaRefs.Add(refCode);
                    if (!formulaByCode.TryGetValue(refCode, out var mappedTarget))
                    {
                        errors.Add($"{prefix}: Formula '{refCode}' was not found in payroll formulas.");
                    }
                    else if (!string.IsNullOrWhiteSpace(mappedTarget)
                             && !string.IsNullOrWhiteSpace(compCode)
                             && !string.Equals(mappedTarget, compCode, StringComparison.OrdinalIgnoreCase))
                    {
                        errors.Add($"{prefix}: Formula '{refCode}' targets component '{mappedTarget}', not '{compCode}'.");
                    }
                }
            }
        }

        // Only load the full formula dependency graph when publish/validate needs cycle checks.
        if (formulaRefs.Count > 0)
        {
            var graph = await BuildFormulaDependencyGraphAsync(ct);
            foreach (var refCode in formulaRefs.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var cycle = GlobalPayrollFormulaValidator.DetectCycle(refCode, graph);
                if (cycle is not null)
                    errors.Add($"Circular formula dependency detected: {cycle}.");
            }
        }

        return new GlobalPayrollSalaryStructureValidationDto(errors.Count == 0, errors, warnings);
    }

    public async Task<GlobalPayrollSalaryStructureDetailDto> PublishAsync(Guid id, CancellationToken ct)
    {
        // Ignore request abort: Remote UAT + validate can outlive the browser timeout;
        // aborting mid-mutate left publish hanging / half-applied.
        _ = ct;
        var structure = await LoadStructureAsync(id, CancellationToken.None);
        var version = ResolveVersion(structure, null);
        if (version.IsImmutable
            && string.Equals(version.Status, "Published", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Version is already published.");

        if (version.EffectiveFrom.HasValue
            && version.EffectiveTo.HasValue
            && version.EffectiveTo < version.EffectiveFrom)
        {
            throw new InvalidOperationException(
                $"EffectiveTo ({version.EffectiveTo:yyyy-MM-dd}) cannot be earlier than EffectiveFrom ({version.EffectiveFrom:yyyy-MM-dd}).");
        }

        // Validate from already-loaded lines — do not call Validate(Id) which reloads the graph.
        var lines = version.Lines
            .Where(l => !l.IsDeleted)
            .OrderBy(l => l.SortOrder)
            .Select(ToSaveLine)
            .ToList();
        var validation = await ValidateAsync(
            new ValidateSalaryStructureDto { Lines = lines },
            CancellationToken.None);
        if (!validation.IsValid)
            throw new InvalidOperationException(
                "Cannot publish: " + string.Join(" ", validation.Errors));

        foreach (var prior in structure.Versions.Where(v =>
                     !v.IsDeleted
                     && v.Id != version.Id
                     && (string.Equals(v.Status, "Active", StringComparison.OrdinalIgnoreCase)
                         || string.Equals(v.Status, "Published", StringComparison.OrdinalIgnoreCase))))
        {
            prior.Status = "Superseded";
            prior.IsImmutable = true;
            prior.ModifiedDate = DateTime.UtcNow;
        }

        version.Status = "Published";
        version.IsImmutable = true;
        version.PublishedDate = DateTime.UtcNow;
        version.PublishedBy = scope.UserId;
        version.ModifiedDate = DateTime.UtcNow;
        version.ModifiedBy = scope.UserId;

        structure.Status = "Published";
        structure.ModifiedDate = DateTime.UtcNow;
        structure.ModifiedBy = scope.UserId;

        WriteActivity(
            structure.Id,
            version.Id,
            "Published",
            $"Salary structure '{structure.Name}' version {version.VersionLabel} published (immutable).");
        await db.SaveChangesAsync(CancellationToken.None);
        return await GetAsync(structure.PublicId, CancellationToken.None);
    }

    public async Task<GlobalPayrollSalaryStructureDetailDto> RetireAsync(Guid id, CancellationToken ct)
    {
        var structure = await LoadStructureAsync(id, ct);
        if (string.Equals(structure.Status, "Retired", StringComparison.OrdinalIgnoreCase))
            return await GetAsync(structure.PublicId, ct);

        var activeAssignmentCount = await GlobalPayrollTenantQuery.EmployeePayrollProfiles(db, scope)
            .AsNoTracking()
            .CountAsync(p => p.SalaryStructureId == structure.Id && p.Status != "Superseded" && p.Status != "Inactive", ct);

        if (activeAssignmentCount > 0)
            throw new InvalidOperationException(
                $"Cannot retire salary structure '{structure.Code}' because {activeAssignmentCount} active employee assignment(s) reference it. Reassign employees first.");

        structure.Status = "Retired";
        structure.ModifiedDate = DateTime.UtcNow;
        structure.ModifiedBy = scope.UserId;

        WriteActivity(
            structure.Id,
            structure.CurrentVersionId,
            "Retired",
            $"Salary structure '{structure.Name}' ({structure.Code}) retired safely without deleting historical versions.");
        await db.SaveChangesAsync(CancellationToken.None);
        return await GetAsync(structure.PublicId, CancellationToken.None);
    }

    public async Task<SeedUaeSalaryStructuresResultDto> SeedUaeStructuresAsync(CancellationToken ct)
    {
        LegalEntityScope.EnsureCountryInSession(currentUser, "AE");
        var uaeEntity = await GlobalPayrollTenantQuery.LegalEntities(db, scope)
            .AsNoTracking()
            .Where(le => le.CountryCode == "AE" && le.Status == "Active")
            .OrderBy(le => le.Id)
            .FirstOrDefaultAsync(ct);

        var existingStructures = await QueryStructures()
            .Include(s => s.CurrentVersion)!.ThenInclude(v => v!.Lines)
            .Where(s => s.CountryCode == "AE")
            .ToListAsync(ct);
        var byCode = existingStructures
            .GroupBy(s => s.Code, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var effectiveFrom = new DateOnly(DateTime.UtcNow.Year, 1, 1);
        var now = DateTime.UtcNow;
        var createdCodes = new List<string>();
        var updatedCodes = new List<string>();
        var skippedCodes = new List<string>();

        foreach (var def in GlobalPayrollUaeSalaryStructureCatalog.Structures)
        {
            if (byCode.TryGetValue(def.Code, out var existing))
            {
                var currentVer = existing.CurrentVersion;
                var isPublished = string.Equals(existing.Status, "Published", StringComparison.OrdinalIgnoreCase)
                    || (currentVer is not null && (currentVer.IsImmutable || string.Equals(currentVer.Status, "Published", StringComparison.OrdinalIgnoreCase)));

                if (isPublished)
                {
                    // Never overwrite published or immutable structures.
                    skippedCodes.Add(def.Code);
                    continue;
                }

                // Check if Draft already matches canonical definition.
                var existingLines = currentVer?.Lines
                    .Where(l => !l.IsDeleted)
                    .OrderBy(l => l.SortOrder)
                    .ToList() ?? [];

                var matchesCanonical =
                    string.Equals(existing.Name, def.Name, StringComparison.Ordinal)
                    && string.Equals(existing.SalaryBasis, def.SalaryBasis, StringComparison.OrdinalIgnoreCase)
                    && existingLines.Count == def.Lines.Count
                    && existingLines.Select(l => (l.ComponentCode.ToUpperInvariant(), l.LineType, (l.FormulaReference ?? "").ToUpperInvariant()))
                        .SequenceEqual(def.Lines.Select(l => (l.ComponentCode.ToUpperInvariant(), l.LineType, (l.FormulaReference ?? "").ToUpperInvariant())));

                if (matchesCanonical)
                {
                    skippedCodes.Add(def.Code);
                    continue;
                }

                // Update Draft safely in place.
                existing.Name = def.Name;
                existing.Description = def.Description;
                existing.SalaryBasis = def.SalaryBasis;
                existing.EmployeeCategory = def.EmployeeCategory;
                existing.EligibleEmployeeCategoriesJson = GlobalPayrollEmployeeCategoryCatalog.Serialize(def.EligibleCategories);
                existing.ModifiedDate = now;
                existing.ModifiedBy = scope.UserId;

                if (currentVer is null)
                {
                    currentVer = new GpSalaryStructureVersion
                    {
                        PublicId = Guid.NewGuid(),
                        CompanyId = scope.CompanyId,
                        StructureId = existing.Id,
                        VersionLabel = "v0.1",
                        Status = "Draft",
                        IsImmutable = false,
                        EffectiveFrom = effectiveFrom,
                        Notes = "Canonical UAE Global Payroll salary structure.",
                        CreatedDate = now,
                        CreatedBy = scope.UserId
                    };
                    db.GpSalaryStructureVersions.Add(currentVer);
                    await db.SaveChangesAsync(ct);
                    existing.CurrentVersionId = currentVer.Id;
                }
                else
                {
                    currentVer.EffectiveFrom ??= effectiveFrom;
                    currentVer.Notes = "Updated Draft to canonical UAE Global Payroll salary structure.";
                    currentVer.ModifiedDate = now;
                    currentVer.ModifiedBy = scope.UserId;
                    foreach (var oldLine in currentVer.Lines.Where(l => !l.IsDeleted))
                    {
                        oldLine.IsDeleted = true;
                    }
                }

                var sort = 0;
                foreach (var lineDef in def.Lines)
                {
                    db.GpSalaryStructureLines.Add(new GpSalaryStructureLine
                    {
                        PublicId = Guid.NewGuid(),
                        CompanyId = scope.CompanyId,
                        StructureVersionId = currentVer.Id,
                        ComponentCode = lineDef.ComponentCode,
                        ComponentName = lineDef.ComponentName,
                        LineType = ResolvePersistedLineType(lineDef.Category, lineDef.LineType),
                        FormulaReference = lineDef.FormulaReference,
                        FixedAmount = null,
                        SortOrder = ++sort,
                        IsDeleted = false
                    });
                }

                WriteActivity(
                    existing.Id,
                    currentVer.Id,
                    "Updated",
                    $"Updated Draft UAE salary structure '{def.Code}' ({def.Name}) to canonical {def.Lines.Count}-component mapping.");
                updatedCodes.Add(def.Code);
                continue;
            }

            // Create new Draft structure.
            var structure = new GpSalaryStructure
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                Code = def.Code,
                Name = def.Name,
                Description = def.Description,
                CountryCode = "AE",
                EmployeeCategory = def.EmployeeCategory,
                EligibleEmployeeCategoriesJson = GlobalPayrollEmployeeCategoryCatalog.Serialize(def.EligibleCategories),
                SalaryBasis = def.SalaryBasis,
                Status = "Draft",
                CreatedDate = now,
                CreatedBy = scope.UserId
            };
            db.GpSalaryStructures.Add(structure);
            await db.SaveChangesAsync(ct);

            var version = new GpSalaryStructureVersion
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                StructureId = structure.Id,
                VersionLabel = "v0.1",
                Status = "Draft",
                IsImmutable = false,
                EffectiveFrom = effectiveFrom,
                Notes = "Canonical UAE Global Payroll salary structure (Draft).",
                CreatedDate = now,
                CreatedBy = scope.UserId
            };
            db.GpSalaryStructureVersions.Add(version);
            await db.SaveChangesAsync(ct);

            var lineSort = 0;
            foreach (var lineDef in def.Lines)
            {
                db.GpSalaryStructureLines.Add(new GpSalaryStructureLine
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = scope.CompanyId,
                    StructureVersionId = version.Id,
                    ComponentCode = lineDef.ComponentCode,
                    ComponentName = lineDef.ComponentName,
                    LineType = ResolvePersistedLineType(lineDef.Category, lineDef.LineType),
                    FormulaReference = lineDef.FormulaReference,
                    FixedAmount = null,
                    SortOrder = ++lineSort,
                    IsDeleted = false
                });
            }

            structure.CurrentVersionId = version.Id;
            WriteActivity(
                structure.Id,
                version.Id,
                "Created",
                $"Seeded canonical UAE salary structure '{def.Code}' ({def.Name}) with {def.Lines.Count} components in Draft.");
            createdCodes.Add(def.Code);
        }

        await db.SaveChangesAsync(ct);

        return new SeedUaeSalaryStructuresResultDto(
            GlobalPayrollUaeSalaryStructureCatalog.Structures.Count,
            createdCodes.Count,
            updatedCodes.Count,
            skippedCodes.Count,
            createdCodes,
            updatedCodes,
            skippedCodes,
            uaeEntity?.Name);
    }

    public async Task<GlobalPayrollSalaryStructureSimulationDto> SimulateAsync(
        SimulateSalaryStructureDto dto,
        CancellationToken ct)
    {
        IReadOnlyList<SaveSalaryStructureLineDto> lines;
        var countryCode = "AE";
        if (dto.Lines is { Count: > 0 })
        {
            lines = dto.Lines;
        }
        else if (dto.Id is Guid id && id != Guid.Empty)
        {
            var structure = await LoadStructureAsync(id, ct);
            countryCode = structure.CountryCode;
            var version = ResolveVersion(structure, null);
            lines = version.Lines
                .Where(l => !l.IsDeleted)
                .OrderBy(l => l.SortOrder)
                .Select(ToSaveLine)
                .ToList();
        }
        else
        {
            lines = [];
        }

        var gross = Math.Max(0, dto.GrossSalary);
        var simLines = new List<GlobalPayrollSalaryStructureSimulationLineDto>();
        decimal totalFixed = 0;
        decimal totalPercent = 0;
        var warnings = new List<string>();

        // Preload Formula Builder ASTs for Formula-type lines so simulation evaluates real ASTs!
        var formulaRefsNeeded = lines
            .Where(l => !string.IsNullOrWhiteSpace(l.FormulaReference))
            .Select(l => l.FormulaReference!.Trim().ToUpperInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var formulaAstByCode = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (formulaRefsNeeded.Count > 0)
        {
            var formulaModels = await GlobalPayrollTenantQuery.Formulas(db, scope)
                .Include(f => f.CurrentVersion)
                .AsNoTracking()
                .Where(f => formulaRefsNeeded.Contains(f.Code))
                .ToListAsync(ct);
            foreach (var f in formulaModels)
            {
                if (!string.IsNullOrWhiteSpace(f.CurrentVersion?.AstJson))
                    formulaAstByCode[f.Code] = f.CurrentVersion.AstJson;
            }
        }

        // Seed evaluation context with gross salary and any explicit fixed amounts on lines (e.g., TRANSPORT).
        var transportLine = lines.FirstOrDefault(l =>
            string.Equals(l.ComponentCode, "TRANSPORT", StringComparison.OrdinalIgnoreCase));
        var transportAmount = transportLine?.FixedAmount ?? 0m;

        var evalContext = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["GrossSalary"] = gross,
            ["MonthlyGross"] = gross,
            ["MonthlySalary"] = gross,
            ["Salary.Gross"] = gross,
            ["Salary.MonthlyGross"] = gross,
            ["Salary.MonthlySalary"] = gross,
            ["Salary.Basic"] = 0m,
            ["Salary.Housing"] = 0m,
            ["Salary.TransportAllowance"] = transportAmount,
            ["Salary.PartTimeSalary"] = gross,
            ["Salary.InternshipStipend"] = gross,
            ["Basic"] = 0m,
            ["BASIC"] = 0m,
            ["HOUSING"] = 0m,
            ["TRANSPORT"] = transportAmount,
            ["Component.BASIC"] = 0m,
            ["Component.HOUSING"] = 0m,
            ["Component.TRANSPORT"] = transportAmount,
            ["Config.BasicPercentage"] = 50m,
            ["Config.HousingPercentage"] = 25m,
            ["Config.PayrollDivisor"] = 30m,
            ["Input.HourlyRate"] = gross > 0 && gross < 1000 ? gross : 0m,
            ["Input.ApprovedWorkingHours"] = 160m,
            ["Input.AgreedPartTimeHours"] = 80m,
            ["Input.FullTimeReferenceHours"] = 160m
        };

        // Evaluate non-balance lines first so OTHER (UAE_OTHER_BALANCE) sees computed BASIC, HOUSING, TRANSPORT.
        var orderedLines = lines
            .Select((line, index) => (line, index))
            .OrderBy(x => string.Equals(x.line.ComponentCode, "OTHER", StringComparison.OrdinalIgnoreCase) ? 1 : 0)
            .ThenBy(x => x.index)
            .ToList();

        var evaluatedByIndex = new Dictionary<int, GlobalPayrollSalaryStructureSimulationLineDto>();

        foreach (var (line, idx) in orderedLines)
        {
            var lineType = (line.LineType ?? "Fixed").Trim();
            var compCode = (line.ComponentCode ?? "").Trim().ToUpperInvariant();
            decimal amount = 0;
            string? note = null;

            if (string.Equals(lineType, "Fixed", StringComparison.OrdinalIgnoreCase)
                || string.Equals(lineType, "Earning", StringComparison.OrdinalIgnoreCase))
            {
                amount = line.FixedAmount ?? 0;
                if (!EmployerLiabilityComponentCodes.Contains(compCode))
                    totalFixed += amount;
            }
            else if (string.Equals(lineType, "Percent", StringComparison.OrdinalIgnoreCase))
            {
                amount = Math.Round(gross * ((line.PercentOfBase ?? 0) / 100m), 2, MidpointRounding.AwayFromZero);
                totalPercent += amount;
            }
            else if (string.Equals(lineType, "Formula", StringComparison.OrdinalIgnoreCase))
            {
                var refCode = (line.FormulaReference ?? "").Trim().ToUpperInvariant();
                if (!string.IsNullOrWhiteSpace(refCode) && formulaAstByCode.TryGetValue(refCode, out var astJson))
                {
                    try
                    {
                        var node = FormulaNode.Deserialize(astJson);
                        var eval = GlobalPayrollFormulaEvaluator.Evaluate(node, evalContext);
                        if (eval.Success && eval.Value is FormulaValue fv)
                        {
                            amount = Math.Round(fv.AsDecimal(), 2, MidpointRounding.AwayFromZero);
                            if (amount < 0 && string.Equals(compCode, "OTHER", StringComparison.OrdinalIgnoreCase))
                            {
                                warnings.Add($"OTHER balance evaluated negative ({amount:0.##}); clamped to 0. Review fixed earnings vs monthly gross.");
                                amount = 0m;
                            }
                            note = $"Evaluated via formula {refCode}";
                            if (!EmployerLiabilityComponentCodes.Contains(compCode))
                                totalPercent += amount;
                        }
                        else
                        {
                            amount = 0;
                            note = $"Formula {refCode} evaluation error: {eval.Error}";
                            warnings.Add($"{compCode}: {note}");
                        }
                    }
                    catch (Exception ex)
                    {
                        amount = 0;
                        note = $"Formula {refCode} failed: {ex.Message}";
                        warnings.Add($"{compCode}: {note}");
                    }
                }
                else
                {
                    amount = 0;
                    note = "formula not evaluated in structure simulation";
                    warnings.Add($"{line.ComponentCode}: formula not evaluated in structure simulation.");
                }
            }
            else if (string.Equals(lineType, "EmployerContribution", StringComparison.OrdinalIgnoreCase)
                     || EmployerLiabilityComponentCodes.Contains(compCode))
            {
                // Employer liability — never reduces employee net pay or inflates employee gross.
                amount = 0;
                note = "Employer liability — tracked separately from employee gross and net-pay deductions.";
            }
            else if (string.Equals(lineType, "Statutory", StringComparison.OrdinalIgnoreCase)
                     || string.Equals(lineType, "Deduction", StringComparison.OrdinalIgnoreCase)
                     || string.Equals(lineType, "Contribution", StringComparison.OrdinalIgnoreCase))
            {
                // Do not invent statutory rates — surface as known, eligibility-driven lines.
                amount = 0;
                note = $"{lineType} resolved dynamically via effective-dated statutory/deduction engine.";
                warnings.Add($"{line.ComponentCode}: {note}");
            }
            else
            {
                amount = line.FixedAmount ?? 0;
                note = $"Unknown line type '{lineType}'; treated as Fixed.";
                warnings.Add(note);
                totalFixed += amount;
            }

            // Feed computed component back into context for downstream formulas (e.g., UAE_OTHER_BALANCE).
            evalContext[compCode] = amount;
            evalContext[$"Component.{compCode}"] = amount;
            if (string.Equals(compCode, "BASIC", StringComparison.OrdinalIgnoreCase))
            {
                evalContext["Basic"] = amount;
                evalContext["Salary.Basic"] = amount;
            }
            else if (string.Equals(compCode, "HOUSING", StringComparison.OrdinalIgnoreCase))
            {
                evalContext["Salary.Housing"] = amount;
            }
            else if (string.Equals(compCode, "TRANSPORT", StringComparison.OrdinalIgnoreCase))
            {
                evalContext["Salary.TransportAllowance"] = amount;
            }

            evaluatedByIndex[idx] = new GlobalPayrollSalaryStructureSimulationLineDto(
                line.ComponentCode ?? compCode,
                line.ComponentName,
                lineType,
                amount,
                note);
        }

        for (var i = 0; i < lines.Count; i++)
            simLines.Add(evaluatedByIndex[i]);

        var computedGross = totalFixed + totalPercent;
        return new GlobalPayrollSalaryStructureSimulationDto(
            gross,
            computedGross,
            totalFixed,
            totalPercent,
            simLines,
            warnings);
    }

    IQueryable<GpSalaryStructure> QueryStructures() =>
        GlobalPayrollTenantQuery.SalaryStructures(db, scope);

    async Task<GpSalaryStructure> LoadStructureAsync(Guid id, CancellationToken ct)
    {
        // AsSplitQuery: Include(versions→lines) + currentVersion→lines + activities
        // otherwise produces a huge cartesian product on Remote SQL Server.
        var structure = await QueryStructures()
            .AsSplitQuery()
            .Include(s => s.CurrentVersion)!.ThenInclude(v => v!.Lines)
            .Include(s => s.Versions).ThenInclude(v => v.Lines)
            .Include(s => s.Activities.OrderByDescending(a => a.CreatedDate).Take(40))
            .FirstOrDefaultAsync(s => s.PublicId == id, ct)
            ?? throw new KeyNotFoundException("Salary structure was not found.");
        GlobalPayrollTenantQuery.EnsureSameCompany(structure.CompanyId, scope, "salary structure");
        return structure;
    }

    static GpSalaryStructureVersion ResolveVersion(GpSalaryStructure structure, Guid? versionId)
    {
        if (versionId is Guid id && id != Guid.Empty)
            return structure.Versions.FirstOrDefault(v => !v.IsDeleted && v.PublicId == id)
                ?? throw new KeyNotFoundException("Salary structure version was not found.");
        if (structure.CurrentVersion is not null)
            return structure.CurrentVersion;
        return structure.Versions.Where(v => !v.IsDeleted).OrderByDescending(v => v.CreatedDate).FirstOrDefault()
            ?? throw new InvalidOperationException("Salary structure has no versions.");
    }

    void ReplaceLines(GpSalaryStructureVersion version, List<SaveSalaryStructureLineDto>? lines)
    {
        foreach (var existing in version.Lines.Where(l => !l.IsDeleted).ToList())
            existing.IsDeleted = true;

        if (lines is null) return;
        var order = 0;
        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line.ComponentCode)) continue;
            version.Lines.Add(new GpSalaryStructureLine
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                StructureVersionId = version.Id,
                ComponentCode = line.ComponentCode.Trim().ToUpperInvariant(),
                ComponentName = TrimOrNull(line.ComponentName),
                LineType = string.IsNullOrWhiteSpace(line.LineType) ? "Fixed" : line.LineType.Trim(),
                FormulaReference = TrimOrNull(line.FormulaReference)?.ToUpperInvariant(),
                FixedAmount = line.FixedAmount,
                PercentOfBase = line.PercentOfBase,
                PercentBase = TrimOrNull(line.PercentBase),
                SortOrder = line.SortOrder != 0 ? line.SortOrder : order,
                IsDeleted = false,
            });
            order++;
        }
    }

    async Task<Dictionary<string, IReadOnlyList<string>>> BuildFormulaDependencyGraphAsync(CancellationToken ct)
    {
        var formulas = await GlobalPayrollTenantQuery.Formulas(db, scope)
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

    void WriteActivity(
        long structureId,
        long? versionId,
        string action,
        string summary)
    {
        db.GpSalaryStructureActivities.Add(new GpSalaryStructureActivity
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            StructureId = structureId,
            StructureVersionId = versionId,
            Action = action,
            Summary = summary,
            ActorUserId = scope.UserId,
            CreatedDate = DateTime.UtcNow,
        });
    }

    GlobalPayrollSalaryStructureDetailDto MapDetail(GpSalaryStructure structure)
    {
        var current = structure.CurrentVersion
                      ?? structure.Versions.Where(v => !v.IsDeleted)
                          .OrderByDescending(v => v.CreatedDate)
                          .FirstOrDefault();
        var versions = structure.Versions
            .Where(v => !v.IsDeleted)
            .OrderByDescending(v => v.CreatedDate)
            .Select(MapVersion)
            .ToList();
        var activities = structure.Activities
            .OrderByDescending(a => a.CreatedDate)
            .Take(20)
            .Select(a => new GlobalPayrollSalaryStructureActivityDto(
                a.PublicId,
                a.Action,
                a.Summary,
                a.CreatedDate,
                a.ActorUserId))
            .ToList();

        var cats = GlobalPayrollEmployeeCategoryCatalog.Deserialize(
            structure.EligibleEmployeeCategoriesJson, structure.EmployeeCategory);
        return new GlobalPayrollSalaryStructureDetailDto(
            structure.PublicId,
            structure.Code,
            structure.Name,
            structure.Description,
            structure.CountryCode,
            structure.EmployeeCategory,
            cats,
            structure.SalaryBasis,
            structure.Status,
            current?.VersionLabel ?? "v0.1",
            current?.PublicId,
            structure.CreatedDate,
            structure.ModifiedDate ?? structure.CreatedDate,
            current is null ? null : MapVersion(current),
            versions,
            activities,
            HasCategoryMappingWarning: cats.Count == 0);
    }

    static void ApplyCategoryFields(GpSalaryStructure structure, SaveGlobalPayrollSalaryStructureDto dto)
    {
        var categories = GlobalPayrollEmployeeCategoryCatalog.NormalizeList(dto.EligibleEmployeeCategories);
        if (categories.Count == 0 && !string.IsNullOrWhiteSpace(dto.EmployeeCategory))
            categories = GlobalPayrollEmployeeCategoryCatalog.NormalizeList([dto.EmployeeCategory]);

        structure.EligibleEmployeeCategoriesJson = GlobalPayrollEmployeeCategoryCatalog.Serialize(categories);
        structure.EmployeeCategory = categories.Count > 0
            ? categories[0]
            : TrimOrNull(dto.EmployeeCategory);
    }

    static GlobalPayrollSalaryStructureVersionDto MapVersion(GpSalaryStructureVersion version) =>
        new(
            version.PublicId,
            version.VersionLabel,
            version.Status,
            version.IsImmutable,
            version.EffectiveFrom,
            version.EffectiveTo,
            version.Notes,
            version.Lines
                .Where(l => !l.IsDeleted)
                .OrderBy(l => l.SortOrder)
                .Select(l => new GlobalPayrollSalaryStructureLineDto(
                    l.PublicId,
                    l.ComponentCode,
                    l.ComponentName,
                    l.LineType,
                    l.FormulaReference,
                    l.FixedAmount,
                    l.PercentOfBase,
                    l.PercentBase,
                    l.SortOrder))
                .ToList(),
            version.CreatedDate,
            version.CreatedBy,
            version.ModifiedDate,
            version.ModifiedBy,
            version.PublishedDate,
            version.PublishedBy);

    static SaveSalaryStructureLineDto ToSaveLine(GpSalaryStructureLine l) =>
        new()
        {
            ComponentCode = l.ComponentCode,
            ComponentName = l.ComponentName,
            LineType = l.LineType,
            FormulaReference = l.FormulaReference,
            FixedAmount = l.FixedAmount,
            PercentOfBase = l.PercentOfBase,
            PercentBase = l.PercentBase,
            SortOrder = l.SortOrder,
        };

    static string NormalizeCountryCode(string? countryCode)
    {
        var value = string.IsNullOrWhiteSpace(countryCode) ? "IN" : countryCode.Trim().ToUpperInvariant();
        if (value.Length != 2)
            throw new InvalidOperationException("A valid 2-letter country code is required.");
        return value;
    }

    static string NormalizeMasterStatus(string? status)
    {
        var value = string.IsNullOrWhiteSpace(status) ? "Draft" : status.Trim();
        return value.ToLowerInvariant() switch
        {
            "published" => "Published",
            "active" => "Active",
            "inactive" => "Inactive",
            "draft" => "Draft",
            _ => "Draft",
        };
    }

    static string? TrimOrNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>
    /// Persist classification category for deduction/statutory lines so employee salary preview
    /// does not treat Loan Recovery / EMI as earnings when calculation type is Fixed/Formula.
    /// </summary>
    static string ResolvePersistedLineType(string? category, string? lineType)
    {
        var cat = (category ?? "").Trim();
        if (cat.Equals("Deduction", StringComparison.OrdinalIgnoreCase)
            || cat.Equals("Employee Deductions", StringComparison.OrdinalIgnoreCase)
            || cat.Equals("Statutory", StringComparison.OrdinalIgnoreCase)
            || cat.Equals("PreTax", StringComparison.OrdinalIgnoreCase)
            || cat.Equals("PostTax", StringComparison.OrdinalIgnoreCase)
            || cat.Equals("VoluntaryDeduction", StringComparison.OrdinalIgnoreCase))
        {
            return cat.Equals("Deduction", StringComparison.OrdinalIgnoreCase) ? "Deduction" : cat;
        }

        return string.IsNullOrWhiteSpace(lineType) ? "Fixed" : lineType.Trim();
    }
}
