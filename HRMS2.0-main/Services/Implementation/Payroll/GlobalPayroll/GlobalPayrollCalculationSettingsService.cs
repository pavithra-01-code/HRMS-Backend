#nullable enable
using System.Text.Json;
using Hrms.DBContext;
using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

public interface IGlobalPayrollCalculationSettingsService
{
    Task<IReadOnlyList<GlobalPayrollCalculationSettingsListItemDto>> ListAsync(
        Guid? configurationProfileId,
        Guid? legalEntityId,
        CancellationToken ct);

    Task<GlobalPayrollCalculationSettingsDetailDto> GetAsync(Guid id, CancellationToken ct);

    Task<GlobalPayrollCalculationSettingsDetailDto> GetByProfileAsync(
        Guid configurationProfileId,
        CancellationToken ct);

    Task<GlobalPayrollCalculationSettingsDetailDto> SaveDraftAsync(
        SaveGlobalPayrollCalculationSettingsDto dto,
        CancellationToken ct);

    Task<GlobalPayrollCalculationSettingsVersionDto> CreateVersionAsync(
        Guid id,
        CreateCalculationSettingsVersionDto dto,
        CancellationToken ct);

    Task<IReadOnlyList<GlobalPayrollCalculationSettingsVersionDto>> ListVersionsAsync(
        Guid id,
        CancellationToken ct);

    Task<GlobalPayrollCalculationSettingsValidationDto> ValidateAsync(
        Guid id,
        CalculationSettingsLifecycleActionDto? dto,
        CancellationToken ct);

    Task<GlobalPayrollCalculationSettingsDetailDto> PublishAsync(
        Guid id,
        CalculationSettingsLifecycleActionDto? dto,
        CancellationToken ct);

    Task<GlobalPayrollCalculationSettingsBagDto?> ResolveForProfileAsync(
        Guid configurationProfileId,
        DateOnly? asOf,
        CancellationToken ct);

    Task<GlobalPayrollCalculationSettingsSimulationDto> SimulateAsync(
        SimulateCalculationSettingsDto dto,
        CancellationToken ct);
}

public sealed class GlobalPayrollCalculationSettingsService(
    HrmsDbContext db,
    ICurrentUserCompanyScope scope,
    ICurrentUserService currentUser,
    IGlobalPayrollCalculationCoordinator coordinator) : IGlobalPayrollCalculationSettingsService
{
    public async Task<IReadOnlyList<GlobalPayrollCalculationSettingsListItemDto>> ListAsync(
        Guid? configurationProfileId,
        Guid? legalEntityId,
        CancellationToken ct)
    {
        var query = GlobalPayrollTenantQuery.ForSessionLegalEntity(
                GlobalPayrollTenantQuery.CalculationSettings(db, scope),
                currentUser,
                s => s.LegalEntityId)
            .AsNoTracking()
            .Include(s => s.Organization)
            .Include(s => s.LegalEntity)
            .Include(s => s.ConfigurationProfile)
            .Include(s => s.CurrentVersion)
            .AsQueryable();

        if (configurationProfileId is Guid pid && pid != Guid.Empty)
        {
            query = query.Where(s => s.ConfigurationProfile.PublicId == pid);
        }

        if (legalEntityId is Guid leid && leid != Guid.Empty)
        {
            var le = await GlobalPayrollTenantQuery.RequireLegalEntityAsync(db, scope, currentUser, leid, ct);
            query = query.Where(s => s.LegalEntityId == le.Id);
        }

        var rows = await query.OrderByDescending(s => s.ModifiedDate ?? s.CreatedDate).ToListAsync(ct);
        return rows.Select(s => new GlobalPayrollCalculationSettingsListItemDto(
            s.PublicId,
            s.ConfigurationProfile.PublicId,
            s.ConfigurationProfile.VersionLabel,
            s.Organization.Name,
            s.LegalEntity.Name,
            s.CountryCode,
            s.Jurisdiction,
            s.Status,
            s.CurrentVersion?.VersionLabel ?? "v0.1",
            s.CurrentVersion?.PublicId,
            s.CurrentVersion?.EffectiveFrom,
            s.ModifiedDate ?? s.CreatedDate)).ToList();
    }

    public async Task<GlobalPayrollCalculationSettingsDetailDto> GetAsync(Guid id, CancellationToken ct)
    {
        var settings = await LoadAsync(id, ct);
        return MapDetail(settings);
    }

    public async Task<GlobalPayrollCalculationSettingsDetailDto> GetByProfileAsync(
        Guid configurationProfileId,
        CancellationToken ct)
    {
        var profile = await GlobalPayrollTenantQuery.ForSessionLegalEntity(
                GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope),
                currentUser,
                p => p.LegalEntityId)
            .AsNoTracking()
            .Include(p => p.Organization)
            .Include(p => p.LegalEntity)
            .FirstOrDefaultAsync(p => p.PublicId == configurationProfileId, ct)
            ?? throw new KeyNotFoundException("Configuration profile was not found.");
        LegalEntityScope.EnsureAuthorized(currentUser, profile.CompanyId, profile.LegalEntityId);

        var existing = await GlobalPayrollTenantQuery.ForSessionLegalEntity(
                GlobalPayrollTenantQuery.CalculationSettings(db, scope),
                currentUser,
                s => s.LegalEntityId)
            .Include(s => s.Organization)
            .Include(s => s.LegalEntity)
            .Include(s => s.ConfigurationProfile)
            .Include(s => s.CurrentVersion)
            .Include(s => s.Versions.Where(v => !v.IsDeleted))
            .Include(s => s.Activities)
            .FirstOrDefaultAsync(s => s.ConfigurationProfileId == profile.Id, ct);

        if (existing is not null)
            return MapDetail(existing);

        // Auto-create draft shell for the profile (does not publish).
        var created = await SaveDraftAsync(
            new SaveGlobalPayrollCalculationSettingsDto
            {
                ConfigurationProfileId = profile.PublicId,
                EffectiveFrom = profile.EffectiveFrom ?? DateOnly.FromDateTime(DateTime.UtcNow),
                Settings = GlobalPayrollCalculationSettingsDefaults.Create(),
            },
            ct);
        return created;
    }

    public async Task<GlobalPayrollCalculationSettingsDetailDto> SaveDraftAsync(
        SaveGlobalPayrollCalculationSettingsDto dto,
        CancellationToken ct)
    {
        var profile = await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
            .Include(p => p.Organization)
            .Include(p => p.LegalEntity)
            .Include(p => p.CountryPack)
            .FirstOrDefaultAsync(p => p.PublicId == dto.ConfigurationProfileId, ct)
            ?? throw new KeyNotFoundException("Configuration profile was not found.");

        GlobalPayrollTenantQuery.EnsureSameCompany(profile.CompanyId, scope, "configuration profile");

        var bag = dto.Settings ?? GlobalPayrollCalculationSettingsDefaults.Create();
        var schemaErrors = GlobalPayrollCalculationSettingsSerializer.Validate(bag);
        if (schemaErrors.Count > 0)
            throw new InvalidOperationException(string.Join(" ", schemaErrors));

        GpCalculationSettings settings;
        if (dto.Id is Guid sid && sid != Guid.Empty)
        {
            settings = await LoadAsync(sid, ct);
            if (settings.ConfigurationProfileId != profile.Id)
                throw new InvalidOperationException("Cannot move Calculation Settings to another profile.");
        }
        else
        {
            settings = await GlobalPayrollTenantQuery.CalculationSettings(db, scope)
                .Include(s => s.CurrentVersion)
                .Include(s => s.Versions)
                .Include(s => s.Activities)
                .Include(s => s.Organization)
                .Include(s => s.LegalEntity)
                .Include(s => s.ConfigurationProfile)
                .FirstOrDefaultAsync(s => s.ConfigurationProfileId == profile.Id, ct)
                ?? new GpCalculationSettings
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = scope.CompanyId,
                    OrganizationId = profile.OrganizationId,
                    LegalEntityId = profile.LegalEntityId,
                    ConfigurationProfileId = profile.Id,
                    CountryCode = profile.CountryPack?.CountryCode ?? profile.LegalEntity.CountryCode,
                    CreatedDate = DateTime.UtcNow,
                    CreatedBy = scope.UserId,
                };

            if (settings.Id == 0)
                db.GpCalculationSettings.Add(settings);
        }

        if (settings.CurrentVersion is { IsImmutable: true }
            || string.Equals(settings.CurrentVersion?.Status, "Published", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Published Calculation Settings are immutable. Create a new draft version first.");
        }

        settings.Jurisdiction = string.IsNullOrWhiteSpace(dto.Jurisdiction)
            ? settings.Jurisdiction
            : dto.Jurisdiction.Trim();
        settings.Status = "Draft";
        settings.ModifiedDate = DateTime.UtcNow;
        settings.ModifiedBy = scope.UserId;

        GpCalculationSettingsVersion version;
        if (settings.CurrentVersion is null || settings.CurrentVersion.IsImmutable)
        {
            version = new GpCalculationSettingsVersion
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                Settings = settings,
                VersionLabel = NextVersionLabel(settings),
                Status = "Draft",
                EffectiveFrom = dto.EffectiveFrom,
                EffectiveTo = dto.EffectiveTo,
                Notes = dto.Notes,
                SettingsJson = GlobalPayrollCalculationSettingsSerializer.Serialize(bag),
                CreatedDate = DateTime.UtcNow,
                CreatedBy = scope.UserId,
            };
            db.GpCalculationSettingsVersions.Add(version);
            await db.SaveChangesAsync(ct);
            settings.CurrentVersionId = version.Id;
        }
        else
        {
            version = settings.CurrentVersion;
            version.EffectiveFrom = dto.EffectiveFrom ?? version.EffectiveFrom;
            version.EffectiveTo = dto.EffectiveTo ?? version.EffectiveTo;
            version.Notes = string.IsNullOrWhiteSpace(dto.Notes) ? version.Notes : dto.Notes.Trim();
            version.SettingsJson = GlobalPayrollCalculationSettingsSerializer.Serialize(bag);
            version.Status = "Draft";
            version.ModifiedDate = DateTime.UtcNow;
            version.ModifiedBy = scope.UserId;
        }

        await WriteActivityAsync(settings.Id, version.Id, "DraftSaved",
            $"Draft {version.VersionLabel} saved.", ct);
        await db.SaveChangesAsync(ct);

        return await GetAsync(settings.PublicId, ct);
    }

    public async Task<GlobalPayrollCalculationSettingsVersionDto> CreateVersionAsync(
        Guid id,
        CreateCalculationSettingsVersionDto dto,
        CancellationToken ct)
    {
        var settings = await LoadAsync(id, ct);
        var source = dto.SourceVersionId is Guid srcId && srcId != Guid.Empty
            ? settings.Versions.FirstOrDefault(v => v.PublicId == srcId && !v.IsDeleted)
            : settings.CurrentVersion;

        var bag = GlobalPayrollCalculationSettingsSerializer.ParseOrDefault(source?.SettingsJson);
        var version = new GpCalculationSettingsVersion
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            SettingsId = settings.Id,
            VersionLabel = string.IsNullOrWhiteSpace(dto.VersionLabel)
                ? NextVersionLabel(settings)
                : dto.VersionLabel.Trim(),
            Status = "Draft",
            EffectiveFrom = dto.EffectiveFrom ?? source?.EffectiveFrom,
            EffectiveTo = dto.EffectiveTo ?? source?.EffectiveTo,
            Notes = dto.Notes ?? source?.Notes,
            SettingsJson = GlobalPayrollCalculationSettingsSerializer.Serialize(bag),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
        };
        db.GpCalculationSettingsVersions.Add(version);
        await db.SaveChangesAsync(ct);

        settings.CurrentVersionId = version.Id;
        settings.Status = "Draft";
        settings.ModifiedDate = DateTime.UtcNow;
        settings.ModifiedBy = scope.UserId;
        await WriteActivityAsync(settings.Id, version.Id, "VersionCreated",
            $"Draft version {version.VersionLabel} created.", ct);
        await db.SaveChangesAsync(ct);

        return MapVersion(version);
    }

    public async Task<IReadOnlyList<GlobalPayrollCalculationSettingsVersionDto>> ListVersionsAsync(
        Guid id,
        CancellationToken ct)
    {
        var settings = await LoadAsync(id, ct);
        return settings.Versions
            .Where(v => !v.IsDeleted)
            .OrderByDescending(v => v.CreatedDate)
            .Select(MapVersion)
            .ToList();
    }

    public async Task<GlobalPayrollCalculationSettingsValidationDto> ValidateAsync(
        Guid id,
        CalculationSettingsLifecycleActionDto? dto,
        CancellationToken ct)
    {
        var settings = await LoadAsync(id, ct);
        var version = ResolveVersion(settings, dto?.VersionId);
        if (version.IsImmutable)
            throw new InvalidOperationException("Cannot validate an immutable published version in place.");

        var bag = GlobalPayrollCalculationSettingsSerializer.ParseOrDefault(version.SettingsJson);
        var errors = GlobalPayrollCalculationSettingsSerializer.Validate(bag).ToList();
        var warnings = new List<string>();

        // Compatibility with payroll policy proration/rounding (soft).
        var policy = await GlobalPayrollTenantQuery.PayrollPolicies(db, scope)
            .AsNoTracking()
            .Include(p => p.CurrentVersion)
            .FirstOrDefaultAsync(p =>
                p.CountryCode == settings.CountryCode
                && (p.Status == "Published" || p.Status == "Active"), ct);
        if (policy?.CurrentVersion?.ProrationRule is string pr
            && !string.IsNullOrWhiteSpace(pr)
            && !string.Equals(pr, bag.Proration.Basis, StringComparison.OrdinalIgnoreCase)
            && !pr.Contains(bag.Proration.Basis, StringComparison.OrdinalIgnoreCase))
        {
            warnings.Add(
                $"Proration basis '{bag.Proration.Basis}' differs from payroll policy proration rule '{pr}'.");
        }

        if (bag.CalculationOrder.All(g =>
                !string.Equals(g.GroupKey, "EmployerContributions", StringComparison.OrdinalIgnoreCase)))
            warnings.Add("Employer Contributions group is missing from calculation order.");

        if (errors.Count == 0)
        {
            version.Status = "Validated";
            version.ValidatedDate = DateTime.UtcNow;
            version.ValidatedBy = scope.UserId;
            settings.Status = "Validated";
            settings.ModifiedDate = DateTime.UtcNow;
            settings.ModifiedBy = scope.UserId;
            await WriteActivityAsync(settings.Id, version.Id, "Validated",
                $"Version {version.VersionLabel} validated.", ct);
            await db.SaveChangesAsync(ct);
        }

        return new GlobalPayrollCalculationSettingsValidationDto(
            errors.Count == 0 ? "Validated" : "Invalid",
            errors,
            warnings);
    }

    public async Task<GlobalPayrollCalculationSettingsDetailDto> PublishAsync(
        Guid id,
        CalculationSettingsLifecycleActionDto? dto,
        CancellationToken ct)
    {
        var settings = await LoadAsync(id, ct);
        var version = ResolveVersion(settings, dto?.VersionId);

        var validation = await ValidateAsync(id, dto, ct);
        if (validation.Errors.Count > 0)
            throw new InvalidOperationException(
                "Cannot publish invalid Calculation Settings: " + string.Join(" ", validation.Errors));

        // Reload after validate
        settings = await LoadAsync(id, ct);
        version = ResolveVersion(settings, dto?.VersionId);

        version.Status = "Published";
        version.IsImmutable = true;
        version.PublishedDate = DateTime.UtcNow;
        version.PublishedBy = scope.UserId;
        version.EffectiveFrom = dto?.EffectiveFrom ?? version.EffectiveFrom
            ?? DateOnly.FromDateTime(DateTime.UtcNow);
        version.EffectiveTo = dto?.EffectiveTo ?? version.EffectiveTo;
        version.Notes = string.IsNullOrWhiteSpace(dto?.Notes) ? version.Notes : dto!.Notes!.Trim();

        settings.Status = "Published";
        settings.CurrentVersionId = version.Id;
        settings.ModifiedDate = DateTime.UtcNow;
        settings.ModifiedBy = scope.UserId;

        if (dto?.PinToConfigurationProfile != false)
        {
            var profile = await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
                .FirstAsync(p => p.Id == settings.ConfigurationProfileId, ct);
            profile.CalculationSettingsVersionId = version.Id;
            profile.ModifiedDate = DateTime.UtcNow;
            profile.ModifiedBy = scope.UserId;
        }

        await WriteActivityAsync(settings.Id, version.Id, "Published",
            $"Version {version.VersionLabel} published and pinned to configuration profile.", ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(settings.PublicId, ct);
    }

    public async Task<GlobalPayrollCalculationSettingsBagDto?> ResolveForProfileAsync(
        Guid configurationProfileId,
        DateOnly? asOf,
        CancellationToken ct)
    {
        var profile = await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
            .AsNoTracking()
            .Include(p => p.CalculationSettingsVersion)
            .FirstOrDefaultAsync(p => p.PublicId == configurationProfileId, ct);
        if (profile is null) return null;

        // Exact pinned published version first — never country-only latest.
        if (profile.CalculationSettingsVersion is { IsDeleted: false } pinned
            && (string.Equals(pinned.Status, "Published", StringComparison.OrdinalIgnoreCase)
                || string.Equals(pinned.Status, "Inactive", StringComparison.OrdinalIgnoreCase)))
        {
            if (IsEffective(pinned, asOf))
                return GlobalPayrollCalculationSettingsSerializer.ParseOrDefault(pinned.SettingsJson);
        }

        var settings = await GlobalPayrollTenantQuery.CalculationSettings(db, scope)
            .AsNoTracking()
            .Include(s => s.Versions.Where(v => !v.IsDeleted))
            .FirstOrDefaultAsync(s => s.ConfigurationProfileId == profile.Id, ct);
        if (settings is null) return null;

        var published = settings.Versions
            .Where(v => string.Equals(v.Status, "Published", StringComparison.OrdinalIgnoreCase))
            .Where(v => IsEffective(v, asOf))
            .OrderByDescending(v => v.PublishedDate ?? v.CreatedDate)
            .FirstOrDefault();

        return published is null
            ? null
            : GlobalPayrollCalculationSettingsSerializer.ParseOrDefault(published.SettingsJson);
    }

    public async Task<GlobalPayrollCalculationSettingsSimulationDto> SimulateAsync(
        SimulateCalculationSettingsDto dto,
        CancellationToken ct)
    {
        var profile = await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
            .AsNoTracking()
            .Include(p => p.LegalEntity)
            .FirstOrDefaultAsync(p => p.PublicId == dto.ConfigurationProfileId, ct)
            ?? throw new KeyNotFoundException("Configuration profile was not found.");

        var settingsHeader = await GlobalPayrollTenantQuery.CalculationSettings(db, scope)
            .AsNoTracking()
            .Include(s => s.Versions.Where(v => !v.IsDeleted))
            .Include(s => s.CurrentVersion)
            .FirstOrDefaultAsync(s => s.ConfigurationProfileId == profile.Id, ct);

        GpCalculationSettingsVersion? version = null;
        if (dto.SettingsVersionId is Guid vid && vid != Guid.Empty)
            version = settingsHeader?.Versions.FirstOrDefault(v => v.PublicId == vid);
        version ??= settingsHeader?.CurrentVersion;

        var bag = GlobalPayrollCalculationSettingsSerializer.ParseOrDefault(version?.SettingsJson);
        var currency = dto.CurrencyCode ?? profile.CurrencyCode ?? profile.LegalEntity.CurrencyCode;

        var periodStart = dto.PeriodStart ?? new DateOnly(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1);
        var periodEnd = dto.PeriodEnd
            ?? periodStart.AddMonths(1).AddDays(-1);

        var working = dto.WorkingDays ?? 26m;
        var payable = dto.PayableDays ?? working;
        var present = dto.PresentDays ?? payable;
        var lop = dto.LopDays ?? 0m;

        // Synthetic-only path — never persists payroll or mutates employee salary.
        var employeeId = dto.SampleEmployeeId is Guid eid && eid != Guid.Empty
            ? eid
            : Guid.Parse("00000000-0000-0000-0000-000000000001");

        var attendance = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["Attendance.WorkingDays"] = working,
            ["Attendance.PresentDays"] = present,
            ["Attendance.PayableDays"] = payable,
            ["Attendance.LopDays"] = lop,
            ["Attendance.CalendarDays"] = periodEnd.DayNumber - periodStart.DayNumber + 1,
        };

        var prorationFactor = GlobalPayrollCalculationProration.ComputeFactor(
            bag.Proration, attendance, out var prorationNote);
        var components = await BuildSyntheticComponentsAsync(
            dto.SalaryStructureId, profile.LegalEntity.CountryCode, ct);

        var input = new GlobalPayrollResolvedCalculationInput
        {
            Configuration = new GlobalPayrollResolvedConfiguration
            {
                CompanyId = scope.CompanyId,
                LegalEntityId = profile.LegalEntityId,
                LegalEntityPublicId = profile.LegalEntity.PublicId,
                OrganizationId = profile.OrganizationId,
                CountryCode = profile.LegalEntity.CountryCode,
                CurrencyCode = currency,
                ConfigurationProfileId = profile.Id,
                ConfigurationProfilePublicId = profile.PublicId,
                ProfileVersionsJson = JsonSerializer.Serialize(new
                {
                    configurationProfileId = profile.PublicId,
                    calculationSettingsVersionId = version?.PublicId,
                    calculationSettingsVersionLabel = version?.VersionLabel,
                }),
                CalculationSettings = bag,
                CalculationSettingsVersionId = version?.PublicId,
                CalculationSettingsVersionLabel = version?.VersionLabel,
            },
            Employee = new GlobalPayrollResolvedEmployee
            {
                EmployeeId = 0,
                EmployeePublicId = employeeId,
                EmployeeCode = dto.SampleEmployeeCode ?? "SIM001",
                BaseSalary = dto.BaseSalary,
                CountryCode = profile.LegalEntity.CountryCode,
                CurrencyCode = currency,
                ConfigurationProfileId = profile.Id,
                ConfigurationProfilePublicId = profile.PublicId,
            },
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            AttendanceVariables = attendance,
            Components = components,
            StatutoryRules = [],
            Policy = null,
        };

        var result = coordinator.CalculateCore(input);

        var order = bag.CalculationOrder
            .OrderBy(g => g.Sequence)
            .ThenBy(g => g.Priority)
            .Select(g => $"{g.Sequence}. {g.Label}")
            .ToList();

        var roundingNotes = new List<string>
        {
            $"Method={bag.Rounding.Method}; Internal={bag.Rounding.InternalPrecision}; Currency={bag.Rounding.CurrencyPrecision}; Stage={bag.Rounding.Stage}",
        };
        if (!string.IsNullOrWhiteSpace(prorationNote))
            roundingNotes.Add(prorationNote);

        return new GlobalPayrollCalculationSettingsSimulationDto(
            version?.PublicId,
            version?.VersionLabel ?? "draft",
            result.Status,
            result.CurrencyCode,
            result.Gross,
            result.TotalDeductions,
            result.NetPay,
            result.EmployerCost,
            prorationFactor,
            result.Components,
            result.Trace,
            order,
            result.Warnings,
            result.Errors,
            roundingNotes);
    }

    async Task<IReadOnlyList<GlobalPayrollResolvedComponent>> BuildSyntheticComponentsAsync(
        Guid? salaryStructureId,
        string countryCode,
        CancellationToken ct)
    {
        if (salaryStructureId is Guid sid && sid != Guid.Empty)
        {
            var structure = await GlobalPayrollTenantQuery.SalaryStructures(db, scope)
                .AsNoTracking()
                .Include(s => s.Versions.Where(v => !v.IsDeleted))
                .ThenInclude(v => v.Lines.Where(l => !l.IsDeleted))
                .FirstOrDefaultAsync(s => s.PublicId == sid, ct);
            var version = structure?.Versions
                .Where(v => string.Equals(v.Status, "Published", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(v.Status, "Active", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(v => v.PublishedDate ?? v.CreatedDate)
                .FirstOrDefault()
                ?? structure?.Versions.OrderByDescending(v => v.CreatedDate).FirstOrDefault();

            if (version is not null)
            {
                return version.Lines
                    .OrderBy(l => l.SortOrder)
                    .Select((l, i) => new GlobalPayrollResolvedComponent
                    {
                        Code = l.ComponentCode.Trim().ToUpperInvariant(),
                        Name = l.ComponentName ?? l.ComponentCode,
                        Category = InferCategory(l.ComponentCode),
                        Phase = InferPhase(l.ComponentCode),
                        CalculationType = string.IsNullOrWhiteSpace(l.LineType) ? "Fixed" : l.LineType.Trim(),
                        FixedAmount = l.FixedAmount,
                        PercentOfBase = l.PercentOfBase,
                        FormulaReference = l.FormulaReference,
                        SortOrder = l.SortOrder != 0 ? l.SortOrder : i,
                        Precision = 2,
                        Rounding = "HalfUp",
                    })
                    .ToList();
            }
        }

        _ = countryCode;
        return
        [
            new GlobalPayrollResolvedComponent
            {
                Code = "BASIC",
                Name = "Basic Salary",
                Category = "Earnings",
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Percent",
                PercentOfBase = 100m,
                SortOrder = 1,
            },
            new GlobalPayrollResolvedComponent
            {
                Code = "HRA",
                Name = "House Allowance",
                Category = "Earnings",
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Percent",
                PercentOfBase = 25m,
                SortOrder = 2,
            },
            new GlobalPayrollResolvedComponent
            {
                Code = "TRANSPORT",
                Name = "Transport Allowance",
                Category = "Earnings",
                Phase = GlobalPayrollCalculationPhase.Earnings,
                CalculationType = "Fixed",
                FixedAmount = 300m,
                SortOrder = 3,
            },
        ];
    }

    static string InferCategory(string code)
    {
        var c = code.ToUpperInvariant();
        if (c.Contains("ER") || c.Contains("EMPLOYER")) return "Contribution";
        if (c.Contains("PF") || c.Contains("ESI") || c.Contains("PENSION") || c.Contains("STAT")) return "Statutory";
        if (c.Contains("DED")) return "Deduction";
        return "Earnings";
    }

    static GlobalPayrollCalculationPhase InferPhase(string code)
    {
        var c = code.ToUpperInvariant();
        if (c.Contains("ER") || c.Contains("EMPLOYER")) return GlobalPayrollCalculationPhase.Employer;
        if (c.Contains("PF") || c.Contains("ESI") || c.Contains("PENSION") || c.Contains("STAT"))
            return GlobalPayrollCalculationPhase.Statutory;
        if (c.Contains("DED") || c.Contains("LOAN")) return GlobalPayrollCalculationPhase.PostTax;
        return GlobalPayrollCalculationPhase.Earnings;
    }

    async Task<GpCalculationSettings> LoadAsync(Guid id, CancellationToken ct)
    {
        var settings = await GlobalPayrollTenantQuery.ForSessionLegalEntity(
                GlobalPayrollTenantQuery.CalculationSettings(db, scope),
                currentUser,
                s => s.LegalEntityId)
            .Include(s => s.Organization)
            .Include(s => s.LegalEntity)
            .Include(s => s.ConfigurationProfile)
            .Include(s => s.CurrentVersion)
            .Include(s => s.Versions.Where(v => !v.IsDeleted))
            .Include(s => s.Activities)
            .FirstOrDefaultAsync(s => s.PublicId == id, ct)
            ?? throw new KeyNotFoundException("Calculation Settings were not found.");

        GlobalPayrollTenantQuery.EnsureSameCompany(settings.CompanyId, scope, "calculation settings");
        LegalEntityScope.EnsureAuthorized(currentUser, settings.CompanyId, settings.LegalEntityId);
        return settings;
    }

    static GpCalculationSettingsVersion ResolveVersion(GpCalculationSettings settings, Guid? versionId)
    {
        if (versionId is Guid id && id != Guid.Empty)
        {
            return settings.Versions.FirstOrDefault(v => v.PublicId == id && !v.IsDeleted)
                ?? throw new KeyNotFoundException("Calculation Settings version was not found.");
        }

        return settings.CurrentVersion
            ?? throw new InvalidOperationException("Calculation Settings have no current version.");
    }

    static bool IsEffective(GpCalculationSettingsVersion version, DateOnly? asOf)
    {
        if (asOf is null) return true;
        if (version.EffectiveFrom is DateOnly from && asOf < from) return false;
        if (version.EffectiveTo is DateOnly to && asOf > to) return false;
        return true;
    }

    static string NextVersionLabel(GpCalculationSettings settings)
    {
        var count = settings.Versions?.Count(v => !v.IsDeleted) ?? 0;
        return $"v1.{count}";
    }

    async Task WriteActivityAsync(
        long settingsId,
        long? versionId,
        string action,
        string summary,
        CancellationToken ct)
    {
        db.GpCalculationSettingsActivities.Add(new GpCalculationSettingsActivity
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            SettingsId = settingsId,
            VersionId = versionId,
            Action = action,
            Summary = summary.Length > 500 ? summary[..500] : summary,
            ActorUserId = scope.UserId,
            CreatedDate = DateTime.UtcNow,
        });
        await Task.CompletedTask;
    }

    static GlobalPayrollCalculationSettingsDetailDto MapDetail(GpCalculationSettings settings)
    {
        var current = settings.CurrentVersion;
        var bag = GlobalPayrollCalculationSettingsSerializer.ParseOrDefault(current?.SettingsJson);
        return new(
            settings.PublicId,
            settings.Organization.PublicId,
            settings.Organization.Name,
            settings.LegalEntity.PublicId,
            settings.LegalEntity.Name,
            settings.ConfigurationProfile.PublicId,
            settings.ConfigurationProfile.VersionLabel,
            settings.ConfigurationProfile.Status,
            settings.CountryCode,
            settings.Jurisdiction,
            settings.Status,
            current?.VersionLabel ?? "v0.1",
            current?.PublicId,
            current?.EffectiveFrom,
            current?.EffectiveTo,
            bag,
            settings.Versions.Where(v => !v.IsDeleted).OrderByDescending(v => v.CreatedDate).Select(MapVersion).ToList(),
            settings.Activities.OrderByDescending(a => a.CreatedDate).Take(50)
                .Select(a => new GlobalPayrollCalculationSettingsActivityDto(
                    a.PublicId, a.Action, a.Summary, a.CreatedDate, a.ActorUserId))
                .ToList(),
            settings.CreatedDate,
            settings.ModifiedDate ?? settings.CreatedDate);
    }

    static GlobalPayrollCalculationSettingsVersionDto MapVersion(GpCalculationSettingsVersion version) =>
        new(
            version.PublicId,
            version.VersionLabel,
            version.Status,
            version.IsImmutable,
            version.EffectiveFrom,
            version.EffectiveTo,
            version.Notes,
            version.CreatedDate,
            version.ValidatedDate,
            version.PublishedDate,
            GlobalPayrollCalculationSettingsSerializer.ParseOrDefault(version.SettingsJson));
}
