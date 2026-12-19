#nullable enable
using Hrms.DBContext;
using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

public interface IGlobalPayrollCountryPackService
{
    Task<GlobalPayrollCountryPackSummaryDto> GetSummaryAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<GlobalPayrollCountryPackListItemDto>> ListAsync(
        string? search,
        string? region,
        string? status,
        CancellationToken cancellationToken);
    Task<GlobalPayrollCountryPackDetailDto> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<GlobalPayrollCountryPackDetailDto> SaveAsync(
        SaveGlobalPayrollCountryPackDto dto,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<GlobalPayrollCountryPackVersionDto>> ListVersionsAsync(
        Guid packId,
        CancellationToken cancellationToken);
    Task<GlobalPayrollCountryPackVersionDto> CreateVersionAsync(
        Guid packId,
        CreateCountryPackVersionDto dto,
        CancellationToken cancellationToken);
    Task ValidateAsync(Guid packId, CountryPackLifecycleActionDto dto, CancellationToken cancellationToken);
    Task ApproveAsync(Guid packId, CountryPackLifecycleActionDto dto, CancellationToken cancellationToken);
    Task PublishAsync(Guid packId, CountryPackLifecycleActionDto dto, CancellationToken cancellationToken);
    Task<IReadOnlyList<GlobalPayrollLegalEntityListItemDto>> ListAssignedLegalEntitiesAsync(
        Guid packId,
        CancellationToken cancellationToken);
    Task AssignAsync(Guid packId, AssignCountryPackDto dto, CancellationToken cancellationToken);
    Task EnsureLibraryAsync(CancellationToken cancellationToken);
    Task<GlobalPayrollCountryPackVersionDto> SaveEmployeeFieldSchemaAsync(
        Guid packId,
        SaveCountryPackEmployeeFieldSchemaDto dto,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<GlobalPayrollEmployeeFieldDefinitionDto>> GetEmployeeFieldSchemaAsync(
        Guid packId,
        Guid? versionId,
        CancellationToken cancellationToken);
}

public sealed class GlobalPayrollCountryPackService(
    HrmsDbContext db,
    ICurrentUserCompanyScope scope,
    ICurrentUserService currentUser) : IGlobalPayrollCountryPackService
{
    public async Task<GlobalPayrollCountryPackSummaryDto> GetSummaryAsync(CancellationToken cancellationToken)
    {
        await EnsureLibraryAsync(cancellationToken);
        var packs = PreferTenantPacks(await QueryPacks().AsNoTracking().ToListAsync(cancellationToken));
        var sessionCountry = LegalEntityScope.SessionCountryFilter(currentUser);
        if (sessionCountry is not null)
            packs = packs.Where(p => p.CountryCode.Equals(sessionCountry, StringComparison.OrdinalIgnoreCase)).ToList();
        var packIds = packs.Select(p => p.Id).ToList();
        var versions = await db.GpCountryPackVersions.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(v => !v.IsDeleted && packIds.Contains(v.CountryPackId))
            .ToListAsync(cancellationToken);

        return new GlobalPayrollCountryPackSummaryDto(
            packs.Select(p => p.CountryCode).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            packs.Count(p => GlobalPayrollCountryPackRules.IsPublishedLike(p.Status) || string.Equals(p.Status, "Active", StringComparison.OrdinalIgnoreCase)),
            packs.Count(p => string.Equals(p.Status, "Draft", StringComparison.OrdinalIgnoreCase)),
            versions.Count(v => string.Equals(v.Status, "Published", StringComparison.OrdinalIgnoreCase)));
    }

    public async Task<IReadOnlyList<GlobalPayrollCountryPackListItemDto>> ListAsync(
        string? search,
        string? region,
        string? status,
        CancellationToken cancellationToken)
    {
        await EnsureLibraryAsync(cancellationToken);
        var packs = PreferTenantPacks(await QueryPacks()
            .AsNoTracking()
            .Include(p => p.CurrentVersion)
            .ToListAsync(cancellationToken));

        var sessionCountry = LegalEntityScope.SessionCountryFilter(currentUser);
        if (sessionCountry is not null)
            packs = packs.Where(p => p.CountryCode.Equals(sessionCountry, StringComparison.OrdinalIgnoreCase)).ToList();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            packs = packs.Where(p =>
                p.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || p.Code.Contains(term, StringComparison.OrdinalIgnoreCase)
                || p.CountryCode.Contains(term, StringComparison.OrdinalIgnoreCase)
                || p.CurrencyCode.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        if (!string.IsNullOrWhiteSpace(region) && !string.Equals(region, "all", StringComparison.OrdinalIgnoreCase))
            packs = packs.Where(p => string.Equals(p.Region, region, StringComparison.OrdinalIgnoreCase)).ToList();

        if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "all", StringComparison.OrdinalIgnoreCase))
            packs = packs.Where(p => string.Equals(p.Status, status, StringComparison.OrdinalIgnoreCase)).ToList();

        var packIds = packs.Select(p => p.Id).ToList();
        var countMap = await db.GpLegalEntities.AsNoTracking()
            .Where(e => e.CountryPackId != null && packIds.Contains(e.CountryPackId.Value))
            .GroupBy(e => e.CountryPackId!.Value)
            .Select(g => new { PackId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.PackId, x => x.Count, cancellationToken);

        var assignmentRows = await (
            from a in db.GpCountryPackAssignments.AsNoTracking()
            join v in db.GpCountryPackVersions.IgnoreQueryFilters().AsNoTracking() on a.CountryPackVersionId equals v.Id
            where !a.IsDeleted && a.Status == "Active" && !v.IsDeleted && packIds.Contains(v.CountryPackId)
            group a by v.CountryPackId into g
            select new { PackId = g.Key, Count = g.Count() }
        ).ToListAsync(cancellationToken);
        foreach (var row in assignmentRows)
            countMap[row.PackId] = Math.Max(countMap.GetValueOrDefault(row.PackId), row.Count);

        return packs
            .OrderBy(p => p.CountryCode)
            .Select(p => new GlobalPayrollCountryPackListItemDto(
                p.PublicId,
                p.Code,
                p.Name,
                p.CountryCode,
                GlobalPayrollHubRules.CountryName(p.CountryCode),
                p.Region,
                p.CurrencyCode,
                ResolvePayrollFrequency(p),
                p.CurrentVersion?.VersionLabel ?? p.VersionLabel,
                countMap.GetValueOrDefault(p.Id),
                p.Status,
                p.ModifiedDate ?? p.CreatedDate))
            .ToList();
    }

    public async Task<GlobalPayrollCountryPackDetailDto> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        await EnsureLibraryAsync(cancellationToken);
        var pack = await LoadPackAsync(id, cancellationToken);
        LegalEntityScope.EnsureCountryInSession(currentUser, pack.CountryCode);
        return await MapDetailAsync(pack, cancellationToken);
    }

    public async Task<GlobalPayrollCountryPackDetailDto> SaveAsync(
        SaveGlobalPayrollCountryPackDto dto,
        CancellationToken cancellationToken)
    {
        await EnsureLibraryAsync(cancellationToken);
        var country = dto.CountryCode.Trim().ToUpperInvariant();
        if (country.Length != 2)
            throw new InvalidOperationException("A valid 2-letter country code is required.");
        LegalEntityScope.EnsureCountryInSession(currentUser, country);

        GlobalPayrollCountryPackRules.Catalog.TryGetValue(country, out var defaults);
        var code = string.IsNullOrWhiteSpace(dto.Code)
            ? $"{country}_CORE"
            : dto.Code.Trim().ToUpperInvariant();
        var name = string.IsNullOrWhiteSpace(dto.Name)
            ? $"{defaults.CountryName} - Country Pack"
            : dto.Name.Trim();

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        GpCountryPack pack;
        if (dto.Id is Guid publicId && publicId != Guid.Empty)
        {
            pack = await LoadPackAsync(publicId, cancellationToken);
            var editable = pack.Versions.FirstOrDefault(v =>
                !v.IsDeleted && GlobalPayrollCountryPackRules.IsEditableVersion(v.Status));
            if (editable is null)
                throw new InvalidOperationException("Only draft/review versions can be edited. Create a new version to change a published pack.");

            // Only collide when the code is actually changing. Duplicate historical rows
            // (e.g. two platform UAE_STAT packs) must not block saving the pack being edited.
            if (!string.Equals(pack.Code, code, StringComparison.OrdinalIgnoreCase)
                && await QueryPacks().AnyAsync(p => p.Id != pack.Id && p.Code == code, cancellationToken))
                throw new InvalidOperationException($"Country pack code '{code}' already exists.");

            ApplyPackFields(pack, dto, country, code, name, defaults);
            pack.ModifiedDate = DateTime.UtcNow;
            pack.ModifiedBy = scope.UserId;
            await WriteActivityAsync(pack.Id, editable.Id, "Updated", $"Country pack '{pack.Name}' draft updated.", cancellationToken);
        }
        else
        {
            if (await QueryPacks().AnyAsync(p => p.Code == code || p.CountryCode == country, cancellationToken))
                throw new InvalidOperationException($"A country pack for {country} already exists.");

            pack = new GpCountryPack
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = scope.UserId,
                IsActive = true,
                VersionLabel = "v0.1",
                Status = "Draft",
            };
            ApplyPackFields(pack, dto, country, code, name, defaults);
            db.GpCountryPacks.Add(pack);
            await db.SaveChangesAsync(cancellationToken);

            var version = await CreateVersionInternalAsync(
                pack,
                "v0.1",
                DateOnly.FromDateTime(DateTime.UtcNow.Date),
                null,
                "Initial draft template — not a legally certified configuration.",
                seedConfigured: false,
                cancellationToken);
            pack.CurrentVersionId = version.Id;
            pack.VersionLabel = version.VersionLabel;
            await WriteActivityAsync(pack.Id, version.Id, "Created", $"Country pack '{pack.Name}' created as Draft.", cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return await GetAsync(pack.PublicId, cancellationToken);
    }

    public async Task<IReadOnlyList<GlobalPayrollCountryPackVersionDto>> ListVersionsAsync(
        Guid packId,
        CancellationToken cancellationToken)
    {
        var pack = await LoadPackAsync(packId, cancellationToken);
        return pack.Versions
            .Where(v => !v.IsDeleted)
            .OrderByDescending(v => v.CreatedDate)
            .Select(MapVersion)
            .ToList();
    }

    public async Task<GlobalPayrollCountryPackVersionDto> CreateVersionAsync(
        Guid packId,
        CreateCountryPackVersionDto dto,
        CancellationToken cancellationToken)
    {
        var pack = await LoadPackAsync(packId, cancellationToken);
        if (pack.Versions.Any(v => !v.IsDeleted && GlobalPayrollCountryPackRules.IsEditableVersion(v.Status)))
            throw new InvalidOperationException("Finish or publish the existing draft/review version before creating another.");

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var label = string.IsNullOrWhiteSpace(dto.VersionLabel)
            ? GlobalPayrollCountryPackRules.NextVersionLabel(pack.Versions.Where(v => !v.IsDeleted).Select(v => v.VersionLabel))
            : dto.VersionLabel.Trim();

        GpCountryPackVersion? source = null;
        if (dto.SourceVersionId is Guid sourceId && sourceId != Guid.Empty)
            source = pack.Versions.FirstOrDefault(v => v.PublicId == sourceId);
        source ??= pack.Versions
            .Where(v => !v.IsDeleted && string.Equals(v.Status, "Published", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(v => v.PublishedDate)
            .FirstOrDefault();

        var version = await CreateVersionInternalAsync(
            pack,
            label,
            dto.EffectiveFrom,
            dto.EffectiveTo,
            dto.Notes,
            seedConfigured: false,
            cancellationToken,
            source);
        pack.Status = "Draft";
        pack.VersionLabel = version.VersionLabel;
        pack.CurrentVersionId = version.Id;
        pack.ModifiedDate = DateTime.UtcNow;
        await WriteActivityAsync(pack.Id, version.Id, "VersionCreated", $"Version {label} created.", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return MapVersion(version);
    }

    public async Task ValidateAsync(Guid packId, CountryPackLifecycleActionDto dto, CancellationToken cancellationToken)
    {
        var (pack, version) = await ResolveEditableVersionAsync(packId, dto.VersionId, cancellationToken);
        var pending = version.ConfigurationSections.Count(s => !s.IsDeleted && !GlobalPayrollCountryPackRules.IsConfigured(s.Status));
        if (pending > 0)
            throw new InvalidOperationException($"{pending} configuration section(s) are still incomplete. Templates must be marked configured before validation.");

        version.Status = "Validation";
        version.ModifiedDate = DateTime.UtcNow;
        version.ModifiedBy = scope.UserId;
        pack.Status = "Validation";
        await WriteActivityAsync(pack.Id, version.Id, "Validated", dto.Notes ?? $"Version {version.VersionLabel} moved to Validation.", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task ApproveAsync(Guid packId, CountryPackLifecycleActionDto dto, CancellationToken cancellationToken)
    {
        var (pack, version) = await ResolveEditableVersionAsync(packId, dto.VersionId, cancellationToken);
        if (!string.Equals(version.Status, "Validation", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(version.Status, "Review", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(version.Status, "Draft", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only Draft/Validation/Review versions can be approved.");

        version.Status = "Approved";
        version.ApprovedBy = scope.UserId;
        version.ApprovedDate = DateTime.UtcNow;
        version.ModifiedDate = DateTime.UtcNow;
        pack.Status = "Approved";
        await WriteActivityAsync(pack.Id, version.Id, "Approved", dto.Notes ?? $"Version {version.VersionLabel} approved.", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task PublishAsync(Guid packId, CountryPackLifecycleActionDto dto, CancellationToken cancellationToken)
    {
        var pack = await LoadPackAsync(packId, cancellationToken);
        var version = ResolveVersion(pack, dto.VersionId);
        if (!string.Equals(version.Status, "Approved", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(version.Status, "Validation", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Publish requires an Approved (or Validation-complete) version.");

        var effectiveFrom = dto.EffectiveFrom ?? version.EffectiveFrom ?? DateOnly.FromDateTime(DateTime.UtcNow.Date);
        var effectiveTo = dto.EffectiveTo ?? version.EffectiveTo;
        if (effectiveTo is not null && effectiveTo < effectiveFrom)
            throw new InvalidOperationException("Effective To must be on or after Effective From.");

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        // Publishing a new version supersedes prior published versions (immutably retained).
        // Overlap is resolved by closing prior EffectiveTo rather than rejecting the publish.
        foreach (var published in pack.Versions.Where(v =>
                     !v.IsDeleted
                     && v.Id != version.Id
                     && string.Equals(v.Status, "Published", StringComparison.OrdinalIgnoreCase)))
        {
            if (DatesOverlap(published.EffectiveFrom, published.EffectiveTo, effectiveFrom, effectiveTo))
                published.EffectiveTo = effectiveFrom.AddDays(-1);

            published.Status = "Superseded";
            published.IsImmutable = true;
            published.ModifiedDate = DateTime.UtcNow;
        }

        version.Status = "Published";
        version.IsImmutable = true;
        version.EffectiveFrom = effectiveFrom;
        version.EffectiveTo = effectiveTo;
        version.PublishedBy = scope.UserId;
        version.PublishedDate = DateTime.UtcNow;
        version.ModifiedDate = DateTime.UtcNow;
        pack.Status = "Published";
        pack.VersionLabel = version.VersionLabel;
        pack.CurrentVersionId = version.Id;
        pack.ModifiedDate = DateTime.UtcNow;
        await WriteActivityAsync(pack.Id, version.Id, "Published", dto.Notes ?? $"Version {version.VersionLabel} published.", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<GlobalPayrollLegalEntityListItemDto>> ListAssignedLegalEntitiesAsync(
        Guid packId,
        CancellationToken cancellationToken)
    {
        var pack = await LoadPackAsync(packId, cancellationToken);
        var versionIds = pack.Versions.Select(v => v.Id).ToList();
        var assignedIds = await db.GpCountryPackAssignments.AsNoTracking()
            .Where(a => !a.IsDeleted && a.Status == "Active" && versionIds.Contains(a.CountryPackVersionId))
            .Select(a => a.LegalEntityId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var entities = await GlobalPayrollTenantQuery.LegalEntitiesForSession(db, scope, currentUser)
            .AsNoTracking()
            .Include(e => e.Organization)
            .Where(e => e.CountryPackId == pack.Id || assignedIds.Contains(e.Id))
            .OrderBy(e => e.Name)
            .ToListAsync(cancellationToken);

        return entities.Select(e => new GlobalPayrollLegalEntityListItemDto(
            e.PublicId,
            e.Code,
            e.Name,
            e.Organization.PublicId,
            e.Organization.Name,
            e.CountryCode,
            GlobalPayrollHubRules.CountryName(e.CountryCode),
            e.CurrencyCode,
            e.ConfigurationStatus,
            e.Status,
            e.CreatedDate,
            e.ModifiedDate ?? e.CreatedDate)).ToList();
    }

    public async Task AssignAsync(Guid packId, AssignCountryPackDto dto, CancellationToken cancellationToken)
    {
        var pack = await LoadPackAsync(packId, cancellationToken);
        var version = ResolveVersion(pack, dto.VersionId);
        // Allow Draft/Review assignment at create time; Published/Approved remain valid for production use.
        var canAssign =
            GlobalPayrollCountryPackRules.IsEditableVersion(version.Status)
            || GlobalPayrollCountryPackRules.IsPublishedLike(version.Status)
            || string.Equals(version.Status, "Approved", StringComparison.OrdinalIgnoreCase);
        if (!canAssign)
            throw new InvalidOperationException(
                "Only draft, approved, or published country pack versions can be assigned.");

        var entity = await GlobalPayrollTenantQuery.RequireLegalEntityAsync(
            db, scope, currentUser, dto.LegalEntityId, cancellationToken);
        entity = await GlobalPayrollTenantQuery.LegalEntities(db, scope)
            .Include(e => e.Organization)
            .FirstAsync(e => e.Id == entity.Id, cancellationToken);

        if (!string.Equals(entity.CountryCode, pack.CountryCode, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                $"Country mismatch: legal entity is {entity.CountryCode}, pack is {pack.CountryCode}.");

        if (!string.Equals(entity.CurrencyCode, pack.CurrencyCode, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                $"Currency mismatch: legal entity uses {entity.CurrencyCode}, pack uses {pack.CurrencyCode}.");

        var existingActive = await db.GpCountryPackAssignments
            .Where(a => !a.IsDeleted && a.Status == "Active" && a.LegalEntityId == entity.Id)
            .ToListAsync(cancellationToken);

        if (existingActive.Count > 0 && !dto.ConfirmReplaceExisting)
            throw new InvalidOperationException(
                "Legal entity already has an assigned country pack. Pass confirmReplaceExisting=true to create a reviewed update assignment.");

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        long? previousVersionId = existingActive.FirstOrDefault()?.CountryPackVersionId;
        foreach (var prior in existingActive)
            prior.Status = "Superseded";

        db.GpCountryPackAssignments.Add(new GpCountryPackAssignment
        {
            PublicId = Guid.NewGuid(),
            CompanyId = entity.CompanyId,
            CountryPackVersionId = version.Id,
            LegalEntityId = entity.Id,
            PreviousCountryPackVersionId = previousVersionId,
            Status = "Active",
            AssignedDate = DateTime.UtcNow,
            AssignedBy = scope.UserId,
            Notes = dto.Notes ?? "Reviewed country pack assignment.",
        });

        // Preserve prior config: only update CountryPackId pointer; do not wipe section statuses.
        entity.CountryPackId = pack.Id;
        entity.ModifiedDate = DateTime.UtcNow;
        entity.ModifiedBy = scope.UserId;

        await WriteActivityAsync(
            pack.Id,
            version.Id,
            "Assigned",
            $"Assigned version {version.VersionLabel} to legal entity '{entity.Name}'.",
            cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
    }

    public async Task EnsureLibraryAsync(CancellationToken cancellationToken)
    {
        var existing = await QueryPacks().AsNoTracking().Select(p => p.CountryCode).ToListAsync(cancellationToken);
        var missing = GlobalPayrollCountryPackRules.Catalog.Keys
            .Where(code => !existing.Contains(code, StringComparer.OrdinalIgnoreCase))
            .ToList();

        if (missing.Count > 0)
        {
            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
            foreach (var country in missing)
            {
                var defaults = GlobalPayrollCountryPackRules.Catalog[country];
                var isDraft = string.Equals(country, "AU", StringComparison.OrdinalIgnoreCase);
                var pack = new GpCountryPack
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = scope.CompanyId,
                    Code = $"{country}_CORE",
                    Name = $"{defaults.CountryName} - Country Pack",
                    CountryCode = country,
                    CurrencyCode = defaults.Currency,
                    Region = defaults.Region,
                    DefaultPayrollFrequency = defaults.Frequency,
                    DefaultTimeZoneId = defaults.TimeZone,
                    DefaultFinancialYear = defaults.FinancialYear,
                    DefaultWeekStart = defaults.WeekStart,
                    CurrencyPrecision = defaults.Precision,
                    VersionLabel = isDraft ? "v0.1" : "v1.0",
                    Status = isDraft ? "Draft" : "Published",
                    CreatedDate = DateTime.UtcNow.AddDays(-10),
                    CreatedBy = scope.UserId,
                    ModifiedDate = DateTime.UtcNow.AddDays(-1),
                    IsActive = true,
                };
                db.GpCountryPacks.Add(pack);
                await db.SaveChangesAsync(cancellationToken);

                var version = await CreateVersionInternalAsync(
                    pack,
                    pack.VersionLabel,
                    new DateOnly(2026, 1, 1),
                    null,
                    "Development template — not legally certified.",
                    seedConfigured: !isDraft,
                    cancellationToken);
                if (!isDraft)
                {
                    version.Status = "Published";
                    version.IsImmutable = true;
                    version.PublishedDate = DateTime.UtcNow.AddDays(-6);
                    version.PublishedBy = scope.UserId;
                    version.ApprovedDate = DateTime.UtcNow.AddDays(-7);
                    version.ApprovedBy = scope.UserId;
                }

                pack.CurrentVersionId = version.Id;
                await WriteActivityAsync(
                    pack.Id,
                    version.Id,
                    isDraft ? "Created" : "Published",
                    isDraft
                        ? $"Draft template for {defaults.CountryName} created."
                        : $"Version {version.VersionLabel} published.",
                    cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
            }

            await tx.CommitAsync(cancellationToken);
        }

        await RepairExistingPacksAsync(cancellationToken);
        await EnsureVersionsForExistingPacksAsync(cancellationToken);
    }

    /// <summary>
    /// Soft-deletes duplicate pack codes and backfills null payroll defaults from the catalog
    /// so list cells (e.g. UAE frequency) are not blank and edits are not blocked by twin rows.
    /// </summary>
    async Task RepairExistingPacksAsync(CancellationToken cancellationToken)
    {
        var packs = await QueryPacks().ToListAsync(cancellationToken);
        var changed = false;

        foreach (var group in packs.GroupBy(p => p.Code, StringComparer.OrdinalIgnoreCase))
        {
            if (group.Count() <= 1) continue;
            var keep = group
                .OrderByDescending(p => p.CompanyId == null)
                .ThenByDescending(p => p.ModifiedDate ?? p.CreatedDate)
                .First();
            foreach (var dup in group.Where(p => p.Id != keep.Id))
            {
                dup.IsDeleted = true;
                dup.IsActive = false;
                dup.ModifiedDate = DateTime.UtcNow;
                dup.ModifiedBy = scope.UserId;
                changed = true;
            }
        }

        foreach (var pack in packs.Where(p => !p.IsDeleted))
        {
            if (!TryResolveCatalogDefaults(pack.CountryCode, out var defaults))
                continue;

            var touched = false;
            if (string.IsNullOrWhiteSpace(pack.DefaultPayrollFrequency))
            {
                pack.DefaultPayrollFrequency = defaults.Frequency;
                touched = true;
            }
            if (string.IsNullOrWhiteSpace(pack.Region))
            {
                pack.Region = defaults.Region;
                touched = true;
            }
            if (string.IsNullOrWhiteSpace(pack.DefaultTimeZoneId))
            {
                pack.DefaultTimeZoneId = defaults.TimeZone;
                touched = true;
            }
            if (string.IsNullOrWhiteSpace(pack.DefaultFinancialYear))
            {
                pack.DefaultFinancialYear = defaults.FinancialYear;
                touched = true;
            }
            if (string.IsNullOrWhiteSpace(pack.DefaultWeekStart))
            {
                pack.DefaultWeekStart = defaults.WeekStart;
                touched = true;
            }

            if (touched)
            {
                pack.ModifiedDate = DateTime.UtcNow;
                pack.ModifiedBy = scope.UserId;
                changed = true;
            }
        }

        if (changed)
            await db.SaveChangesAsync(cancellationToken);
    }

    static string? ResolvePayrollFrequency(GpCountryPack pack)
    {
        if (!string.IsNullOrWhiteSpace(pack.DefaultPayrollFrequency))
            return pack.DefaultPayrollFrequency;
        return TryResolveCatalogDefaults(pack.CountryCode, out var defaults)
            ? defaults.Frequency
            : "Monthly";
    }

    static bool TryResolveCatalogDefaults(
        string countryCode,
        out GlobalPayrollCountryPackRules.CountryPackDefaults defaults)
    {
        if (GlobalPayrollCountryPackRules.Catalog.TryGetValue(countryCode, out defaults))
            return true;
        // Legacy UK packs used "UK" while the catalog key is "GB".
        if (countryCode.Equals("UK", StringComparison.OrdinalIgnoreCase)
            && GlobalPayrollCountryPackRules.Catalog.TryGetValue("GB", out defaults))
            return true;
        defaults = default!;
        return false;
    }

    async Task EnsureVersionsForExistingPacksAsync(CancellationToken cancellationToken)
    {
        var packs = await QueryPacks()
            .Include(p => p.Versions)
            .Where(p => p.CurrentVersionId == null)
            .ToListAsync(cancellationToken);
        foreach (var pack in packs)
        {
            if (pack.Versions.Any(v => !v.IsDeleted))
            {
                var current = pack.Versions
                    .Where(v => !v.IsDeleted)
                    .OrderByDescending(v => v.PublishedDate ?? v.CreatedDate)
                    .First();
                pack.CurrentVersionId = current.Id;
                continue;
            }

            var published = GlobalPayrollCountryPackRules.IsPublishedLike(pack.Status);
            var version = await CreateVersionInternalAsync(
                pack,
                string.IsNullOrWhiteSpace(pack.VersionLabel) ? "v1.0" : pack.VersionLabel,
                new DateOnly(2026, 1, 1),
                null,
                "Backfilled from Phase 1 country pack.",
                seedConfigured: published,
                cancellationToken);
            if (published)
            {
                version.Status = "Published";
                version.IsImmutable = true;
                version.PublishedDate = pack.ModifiedDate ?? pack.CreatedDate;
            }

            pack.CurrentVersionId = version.Id;
        }

        if (packs.Count > 0)
            await db.SaveChangesAsync(cancellationToken);
    }

    IQueryable<GpCountryPack> QueryPacks() =>
        db.GpCountryPacks.IgnoreQueryFilters()
            .Where(p => !p.IsDeleted && (p.CompanyId == null || p.CompanyId == scope.CompanyId));

    /// <summary>
    /// One pack per country. Prefer platform library packs (CompanyId null) that Phase 1
    /// legal entities already reference; otherwise the newest tenant pack.
    /// </summary>
    List<GpCountryPack> PreferTenantPacks(IEnumerable<GpCountryPack> packs) =>
        packs
            .GroupBy(p => p.CountryCode, StringComparer.OrdinalIgnoreCase)
            .Select(g => g
                .OrderByDescending(p => p.CompanyId == null)
                .ThenByDescending(p => p.ModifiedDate ?? p.CreatedDate)
                .First())
            .ToList();

    async Task<GpCountryPack> LoadPackAsync(Guid id, CancellationToken cancellationToken) =>
        await QueryPacks()
            .Include(p => p.CurrentVersion)
            .Include(p => p.Versions).ThenInclude(v => v.ConfigurationSections)
            .Include(p => p.Activities)
            .FirstOrDefaultAsync(p => p.PublicId == id, cancellationToken)
        ?? throw new KeyNotFoundException("Country pack was not found.");

    async Task<(GpCountryPack Pack, GpCountryPackVersion Version)> ResolveEditableVersionAsync(
        Guid packId,
        Guid? versionId,
        CancellationToken cancellationToken)
    {
        var pack = await LoadPackAsync(packId, cancellationToken);
        var version = ResolveVersion(pack, versionId);
        if (version.IsImmutable)
            throw new InvalidOperationException("Published versions are immutable. Create a new version to make changes.");
        return (pack, version);
    }

    static GpCountryPackVersion ResolveVersion(GpCountryPack pack, Guid? versionId)
    {
        if (versionId is Guid id && id != Guid.Empty)
            return pack.Versions.FirstOrDefault(v => !v.IsDeleted && v.PublicId == id)
                ?? throw new KeyNotFoundException("Country pack version was not found.");
        if (pack.CurrentVersion is not null)
            return pack.CurrentVersion;
        return pack.Versions.Where(v => !v.IsDeleted).OrderByDescending(v => v.CreatedDate).FirstOrDefault()
            ?? throw new InvalidOperationException("Country pack has no versions.");
    }

    async Task<GpCountryPackVersion> CreateVersionInternalAsync(
        GpCountryPack pack,
        string label,
        DateOnly? effectiveFrom,
        DateOnly? effectiveTo,
        string? notes,
        bool seedConfigured,
        CancellationToken cancellationToken,
        GpCountryPackVersion? source = null)
    {
        var version = new GpCountryPackVersion
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            CountryPackId = pack.Id,
            VersionLabel = label,
            Status = "Draft",
            EffectiveFrom = effectiveFrom,
            EffectiveTo = effectiveTo,
            Notes = notes,
            EmployeeFieldSchemaJson = source?.EmployeeFieldSchemaJson
                ?? GlobalPayrollEmployeeFieldSchemaCatalog.SerializeForCountry(pack.CountryCode),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
        };
        db.GpCountryPackVersions.Add(version);
        await db.SaveChangesAsync(cancellationToken);

        foreach (var key in GlobalPayrollCountryPackRules.ConfigSections)
        {
            var sourceSection = source?.ConfigurationSections.FirstOrDefault(s =>
                !s.IsDeleted && string.Equals(s.SectionKey, key, StringComparison.OrdinalIgnoreCase));
            var status = sourceSection?.Status
                ?? (seedConfigured ? "Configured" : "NotConfigured");
            var summary = sourceSection?.Summary
                ?? (seedConfigured
                    ? "Template ready (not a legal compliance certification)"
                    : "Template not configured");
            db.GpCountryPackConfigurationSections.Add(new GpCountryPackConfigurationSection
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                CountryPackVersionId = version.Id,
                SectionKey = key,
                Status = status,
                Summary = summary,
                IsMandatory = true,
                CreatedDate = DateTime.UtcNow,
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        await db.Entry(version).Collection(v => v.ConfigurationSections).LoadAsync(cancellationToken);
        return version;
    }

    async Task WriteActivityAsync(
        long packId,
        long? versionId,
        string action,
        string summary,
        CancellationToken cancellationToken)
    {
        db.GpCountryPackActivities.Add(new GpCountryPackActivity
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            CountryPackId = packId,
            CountryPackVersionId = versionId,
            Action = action,
            Summary = summary,
            ActorUserId = scope.UserId,
            CreatedDate = DateTime.UtcNow,
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    async Task<GlobalPayrollCountryPackDetailDto> MapDetailAsync(
        GpCountryPack pack,
        CancellationToken cancellationToken)
    {
        var version = pack.CurrentVersion
            ?? pack.Versions.Where(v => !v.IsDeleted).OrderByDescending(v => v.CreatedDate).FirstOrDefault();
        var sections = (version?.ConfigurationSections ?? [])
            .Where(s => !s.IsDeleted)
            .Select(s =>
            {
                GlobalPayrollCountryPackRules.SectionMeta.TryGetValue(s.SectionKey, out var meta);
                return new GlobalPayrollCountryPackConfigSectionDto(
                    s.SectionKey,
                    meta.Title ?? s.SectionKey,
                    s.Summary ?? meta.Description ?? s.SectionKey,
                    s.Status,
                    s.Summary,
                    s.IsMandatory);
            })
            .ToList();

        var configured = sections.Count(s => GlobalPayrollCountryPackRules.IsConfigured(s.Status));
        var pending = sections.Count - configured;
        var percent = sections.Count == 0 ? 0 : (int)Math.Round(100d * configured / sections.Count);
        var message = pending == 0 && sections.Count > 0
            ? "All mandatory configurations are completed for this country pack."
            : $"{pending} template section{(pending == 1 ? "" : "s")} still pending. Templates are not legal certification.";

        var legalEntities = await ListAssignedLegalEntitiesAsync(pack.PublicId, cancellationToken);
        var activities = pack.Activities
            .OrderByDescending(a => a.CreatedDate)
            .Take(20)
            .Select(a => new GlobalPayrollCountryPackActivityDto(
                a.PublicId,
                a.Action,
                a.Summary,
                a.CreatedDate,
                a.ActorUserId))
            .ToList();

        return new GlobalPayrollCountryPackDetailDto(
            pack.PublicId,
            pack.Code,
            pack.Name,
            pack.CountryCode,
            GlobalPayrollHubRules.CountryName(pack.CountryCode),
            pack.Region,
            pack.CurrencyCode,
            pack.CurrencyPrecision,
            ResolvePayrollFrequency(pack),
            pack.DefaultTimeZoneId,
            pack.DefaultFinancialYear,
            pack.DefaultWeekStart,
            pack.Status,
            version?.VersionLabel ?? pack.VersionLabel,
            version?.PublicId,
            pack.CreatedDate,
            pack.ModifiedDate ?? pack.CreatedDate,
            configured,
            pending,
            sections.Count,
            percent,
            message,
            sections,
            legalEntities,
            pack.Versions.Where(v => !v.IsDeleted).OrderByDescending(v => v.CreatedDate).Select(MapVersion).ToList(),
            activities);
    }

    public async Task<GlobalPayrollCountryPackVersionDto> SaveEmployeeFieldSchemaAsync(
        Guid packId,
        SaveCountryPackEmployeeFieldSchemaDto dto,
        CancellationToken cancellationToken)
    {
        var pack = await LoadPackAsync(packId, cancellationToken);
        var version = ResolveVersion(pack, dto.VersionId);
        if (version.IsImmutable
            || string.Equals(version.Status, "Published", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                "Cannot edit field schema on an immutable/published version. Create a new draft version first.");

        var validated = GlobalPayrollEmployeeFieldSchemaCatalog.ValidateAndNormalize(dto.Fields);
        version.EmployeeFieldSchemaJson = GlobalPayrollEmployeeFieldSchemaCatalog.Serialize(validated, dto.SchemaVersion);
        version.ModifiedDate = DateTime.UtcNow;
        version.ModifiedBy = scope.UserId;
        await WriteActivityAsync(
            pack.Id,
            version.Id,
            "FieldSchemaUpdated",
            $"Employee field schema updated ({validated.Count} field(s)).",
            cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return MapVersion(version);
    }

    public async Task<IReadOnlyList<GlobalPayrollEmployeeFieldDefinitionDto>> GetEmployeeFieldSchemaAsync(
        Guid packId,
        Guid? versionId,
        CancellationToken cancellationToken)
    {
        var pack = await LoadPackAsync(packId, cancellationToken);
        var version = ResolveVersion(pack, versionId);
        return GlobalPayrollEmployeeFieldSchemaCatalog.ParseOrDefault(
            version.EmployeeFieldSchemaJson,
            pack.CountryCode);
    }

    static GlobalPayrollCountryPackVersionDto MapVersion(GpCountryPackVersion version)
    {
        var fields = GlobalPayrollEmployeeFieldSchemaCatalog.ParseOrDefault(
            version.EmployeeFieldSchemaJson,
            countryCode: null);
        return new(
            version.PublicId,
            version.VersionLabel,
            version.Status,
            version.EffectiveFrom,
            version.EffectiveTo,
            version.IsImmutable,
            version.CreatedDate,
            version.CreatedBy,
            version.ApprovedDate,
            version.ApprovedBy,
            version.PublishedDate,
            version.PublishedBy,
            version.Notes,
            version.EmployeeFieldSchemaJson,
            fields.Count);
    }

    static void ApplyPackFields(
        GpCountryPack pack,
        SaveGlobalPayrollCountryPackDto dto,
        string country,
        string code,
        string name,
        GlobalPayrollCountryPackRules.CountryPackDefaults defaults)
    {
        pack.CountryCode = country;
        pack.Code = code;
        pack.Name = name;
        pack.Region = string.IsNullOrWhiteSpace(dto.Region) ? defaults.Region : dto.Region.Trim();
        pack.CurrencyCode = string.IsNullOrWhiteSpace(dto.CurrencyCode)
            ? defaults.Currency
            : dto.CurrencyCode.Trim().ToUpperInvariant();
        pack.CurrencyPrecision = dto.CurrencyPrecision ?? defaults.Precision;
        pack.DefaultTimeZoneId = string.IsNullOrWhiteSpace(dto.DefaultTimeZoneId)
            ? defaults.TimeZone
            : dto.DefaultTimeZoneId.Trim();
        pack.DefaultFinancialYear = string.IsNullOrWhiteSpace(dto.DefaultFinancialYear)
            ? defaults.FinancialYear
            : dto.DefaultFinancialYear.Trim();
        pack.DefaultPayrollFrequency = string.IsNullOrWhiteSpace(dto.DefaultPayrollFrequency)
            ? defaults.Frequency
            : dto.DefaultPayrollFrequency.Trim();
        pack.DefaultWeekStart = string.IsNullOrWhiteSpace(dto.DefaultWeekStart)
            ? defaults.WeekStart
            : dto.DefaultWeekStart.Trim();
        if (!string.IsNullOrWhiteSpace(dto.Status)
            && GlobalPayrollCountryPackRules.IsEditableVersion(dto.Status))
            pack.Status = dto.Status.Trim();
    }

    static bool DatesOverlap(DateOnly? aFrom, DateOnly? aTo, DateOnly bFrom, DateOnly? bTo)
    {
        var startA = aFrom ?? DateOnly.MinValue;
        var endA = aTo ?? DateOnly.MaxValue;
        var startB = bFrom;
        var endB = bTo ?? DateOnly.MaxValue;
        return startA <= endB && startB <= endA;
    }
}
