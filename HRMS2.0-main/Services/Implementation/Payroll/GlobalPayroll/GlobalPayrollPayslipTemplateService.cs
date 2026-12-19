#nullable enable
using Hrms.DBContext;
using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Interface;
using iTextSharp.text;
using iTextSharp.text.pdf;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

public interface IGlobalPayrollPayslipTemplateService
{
    Task<IReadOnlyList<GlobalPayrollPayslipTemplateListItemDto>> ListAsync(
        string? search,
        string? countryCode,
        string? status,
        Guid? organizationId,
        Guid? legalEntityId,
        Guid? configurationProfileId,
        CancellationToken ct);

    Task<GlobalPayrollPayslipTemplateDetailDto> GetAsync(Guid id, CancellationToken ct);

    Task<GlobalPayrollPayslipTemplateDetailDto> SaveDraftAsync(
        SaveGlobalPayrollPayslipTemplateDto dto,
        CancellationToken ct);

    Task<GlobalPayrollPayslipTemplateDetailDto> DuplicateAsync(Guid id, CancellationToken ct);

    Task<GlobalPayrollPayslipTemplateVersionDto> CreateVersionAsync(
        Guid id,
        CreatePayslipTemplateVersionDto dto,
        CancellationToken ct);

    Task<IReadOnlyList<GlobalPayrollPayslipTemplateVersionDto>> ListVersionsAsync(
        Guid id,
        CancellationToken ct);

    Task<GlobalPayrollPayslipTemplateValidationDto> ValidateAsync(
        Guid id,
        PayslipTemplateLifecycleActionDto? dto,
        CancellationToken ct);

    Task<GlobalPayrollPayslipTemplateDetailDto> PublishAsync(
        Guid id,
        PayslipTemplateLifecycleActionDto? dto,
        CancellationToken ct);

    Task<GlobalPayrollPayslipTemplateDetailDto> DeactivateAsync(
        Guid id,
        PayslipTemplateLifecycleActionDto? dto,
        CancellationToken ct);

    Task<IReadOnlyList<GlobalPayrollPayslipFieldBindingDto>> GetFieldBindingsAsync(
        Guid? configurationProfileId,
        string? countryCode,
        CancellationToken ct);

    Task<GlobalPayrollPayslipTemplatePreviewDto> PreviewAsync(
        Guid id,
        PreviewPayslipTemplateDto dto,
        CancellationToken ct);

    Task<GlobalPayrollPayslipTemplateDetailDto?> ResolveForProfileAsync(
        Guid configurationProfileId,
        DateOnly? asOf,
        CancellationToken ct);

    Task<(byte[] Content, string FileName, string ContentType)> PreviewPdfAsync(
        Guid id,
        PreviewPayslipTemplateDto dto,
        CancellationToken ct);

    byte[] RenderPdf(
        GlobalPayrollPayslipTemplateLayoutDto layout,
        IReadOnlyDictionary<string, string> boundValues,
        string currencyCode,
        string? title = null);
}

public sealed class GlobalPayrollPayslipTemplateService(
    HrmsDbContext db,
    ICurrentUserCompanyScope scope,
    ICurrentUserService currentUser) : IGlobalPayrollPayslipTemplateService
{
    public async Task<IReadOnlyList<GlobalPayrollPayslipTemplateListItemDto>> ListAsync(
        string? search,
        string? countryCode,
        string? status,
        Guid? organizationId,
        Guid? legalEntityId,
        Guid? configurationProfileId,
        CancellationToken ct)
    {
        var query = GlobalPayrollTenantQuery.PayslipTemplates(db, scope)
            .AsNoTracking()
            .Include(t => t.Organization)
            .Include(t => t.LegalEntity)
            .Include(t => t.ConfigurationProfile)
            .Include(t => t.CurrentVersion)
            .AsQueryable();

        // Nullable LegalEntityId: entity-bound sessions see company templates + own LE only.
        if (!currentUser.IsSystemAdmin)
        {
            if (currentUser.LegalEntityId is long sessionLe)
                query = query.Where(t => t.LegalEntityId == null || t.LegalEntityId == sessionLe);
            else
                query = query.Where(_ => false);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim().ToLowerInvariant();
            query = query.Where(t =>
                t.Code.ToLower().Contains(q)
                || t.Name.ToLower().Contains(q));
        }

        if (!string.IsNullOrWhiteSpace(countryCode) && countryCode != "all")
            query = query.Where(t => t.CountryCode == countryCode.Trim().ToUpperInvariant());

        if (!string.IsNullOrWhiteSpace(status) && status != "all")
        {
            if (string.Equals(status, "Inactive", StringComparison.OrdinalIgnoreCase))
                query = query.Where(t => !t.IsActive || t.Status == "Inactive");
            else
                query = query.Where(t => t.Status == status.Trim());
        }

        if (organizationId is Guid oid && oid != Guid.Empty)
            query = query.Where(t => t.Organization != null && t.Organization.PublicId == oid);

        if (legalEntityId is Guid leid && leid != Guid.Empty)
            query = query.Where(t => t.LegalEntity != null && t.LegalEntity.PublicId == leid);

        if (configurationProfileId is Guid pid && pid != Guid.Empty)
            query = query.Where(t =>
                t.ConfigurationProfile != null && t.ConfigurationProfile.PublicId == pid);

        var rows = await query
            .OrderByDescending(t => t.ModifiedDate ?? t.CreatedDate)
            .Take(500)
            .ToListAsync(ct);

        return rows.Select(MapListItem).ToList();
    }

    public async Task<GlobalPayrollPayslipTemplateDetailDto> GetAsync(Guid id, CancellationToken ct)
    {
        var template = await LoadAsync(id, ct);
        return MapDetail(template);
    }

    public async Task<GlobalPayrollPayslipTemplateDetailDto> SaveDraftAsync(
        SaveGlobalPayrollPayslipTemplateDto dto,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(dto.Code))
            throw new InvalidOperationException("Template code is required.");
        if (string.IsNullOrWhiteSpace(dto.Name))
            throw new InvalidOperationException("Template name is required.");

        var layout = dto.Layout ?? GlobalPayrollPayslipTemplateDefaults.Create();
        var schemaErrors = GlobalPayrollPayslipTemplateLayoutSerializer.Validate(layout);
        if (schemaErrors.Count > 0)
            throw new InvalidOperationException(string.Join(" ", schemaErrors));

        long? orgId = null;
        long? leId = null;
        long? profileId = null;
        var country = (dto.CountryCode ?? "IN").Trim().ToUpperInvariant();
        string? currency = string.IsNullOrWhiteSpace(dto.CurrencyCode)
            ? null
            : dto.CurrencyCode.Trim().ToUpperInvariant();

        if (dto.ConfigurationProfileId is Guid cpid && cpid != Guid.Empty)
        {
            var profile = await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
                .Include(p => p.Organization)
                .Include(p => p.LegalEntity)
                .Include(p => p.CountryPack)
                .FirstOrDefaultAsync(p => p.PublicId == cpid, ct)
                ?? throw new KeyNotFoundException("Configuration profile was not found.");
            GlobalPayrollTenantQuery.EnsureSameCompany(profile.CompanyId, scope, "configuration profile");
            profileId = profile.Id;
            orgId = profile.OrganizationId;
            leId = profile.LegalEntityId;
            country = profile.CountryPack?.CountryCode ?? profile.LegalEntity.CountryCode ?? country;
            currency ??= profile.CurrencyCode;
        }
        else
        {
            if (dto.OrganizationId is Guid oid && oid != Guid.Empty)
            {
                var org = await GlobalPayrollTenantQuery.Organizations(db, scope)
                    .FirstOrDefaultAsync(o => o.PublicId == oid, ct)
                    ?? throw new KeyNotFoundException("Organization was not found.");
                orgId = org.Id;
            }

            if (dto.LegalEntityId is Guid leid && leid != Guid.Empty)
            {
                var le = await GlobalPayrollTenantQuery.LegalEntities(db, scope)
                    .FirstOrDefaultAsync(e => e.PublicId == leid, ct)
                    ?? throw new KeyNotFoundException("Legal entity was not found.");
                leId = le.Id;
                country = le.CountryCode ?? country;
                currency ??= le.CurrencyCode;
            }
        }

        GpPayslipTemplate template;
        if (dto.Id is Guid tid && tid != Guid.Empty)
        {
            template = await LoadAsync(tid, ct);
        }
        else
        {
            var code = dto.Code.Trim().ToUpperInvariant();
            var exists = await GlobalPayrollTenantQuery.PayslipTemplates(db, scope)
                .AnyAsync(t => t.Code == code, ct);
            if (exists)
                throw new InvalidOperationException($"Template code '{code}' already exists.");

            template = new GpPayslipTemplate
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                Code = code,
                Name = dto.Name.Trim(),
                CountryCode = country,
                CurrencyCode = currency,
                OrganizationId = orgId,
                LegalEntityId = leId,
                ConfigurationProfileId = profileId,
                Status = "Draft",
                IsActive = true,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = scope.UserId,
            };
            db.GpPayslipTemplates.Add(template);
        }

        if (template.CurrentVersion is { IsImmutable: true }
            || string.Equals(template.CurrentVersion?.Status, "Published", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Published payslip templates are immutable. Create a new draft version first.");
        }

        template.Name = dto.Name.Trim();
        template.CountryCode = country;
        template.CurrencyCode = currency;
        template.OrganizationId = orgId ?? template.OrganizationId;
        template.LegalEntityId = leId ?? template.LegalEntityId;
        template.ConfigurationProfileId = profileId ?? template.ConfigurationProfileId;
        template.Status = "Draft";
        template.IsActive = true;
        template.ModifiedDate = DateTime.UtcNow;
        template.ModifiedBy = scope.UserId;

        if (template.Id == 0 && string.IsNullOrWhiteSpace(template.Code))
            template.Code = dto.Code.Trim().ToUpperInvariant();

        GpPayslipTemplateVersion version;
        if (template.CurrentVersion is null || template.CurrentVersion.IsImmutable)
        {
            version = new GpPayslipTemplateVersion
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                Template = template,
                VersionLabel = NextVersionLabel(template),
                Status = "Draft",
                EffectiveFrom = dto.EffectiveFrom,
                EffectiveTo = dto.EffectiveTo,
                Notes = dto.Notes,
                LayoutJson = GlobalPayrollPayslipTemplateLayoutSerializer.Serialize(layout),
                CreatedDate = DateTime.UtcNow,
                CreatedBy = scope.UserId,
            };
            db.GpPayslipTemplateVersions.Add(version);
            await db.SaveChangesAsync(ct);
            template.CurrentVersionId = version.Id;
        }
        else
        {
            version = template.CurrentVersion;
            version.EffectiveFrom = dto.EffectiveFrom ?? version.EffectiveFrom;
            version.EffectiveTo = dto.EffectiveTo ?? version.EffectiveTo;
            version.Notes = string.IsNullOrWhiteSpace(dto.Notes) ? version.Notes : dto.Notes.Trim();
            version.LayoutJson = GlobalPayrollPayslipTemplateLayoutSerializer.Serialize(layout);
            version.Status = "Draft";
            version.ModifiedDate = DateTime.UtcNow;
            version.ModifiedBy = scope.UserId;
        }

        await WriteActivityAsync(template.Id == 0 ? 0 : template.Id, version.Id, "DraftSaved",
            $"Draft {version.VersionLabel} saved.", ct);
        await db.SaveChangesAsync(ct);

        // Activity may have been queued before template Id existed.
        if (template.Activities.All(a => a.TemplateId != template.Id))
        {
            await WriteActivityAsync(template.Id, version.Id, "DraftSaved",
                $"Draft {version.VersionLabel} saved.", ct);
            await db.SaveChangesAsync(ct);
        }

        return await GetAsync(template.PublicId, ct);
    }

    public async Task<GlobalPayrollPayslipTemplateDetailDto> DuplicateAsync(
        Guid id,
        CancellationToken ct)
    {
        var source = await LoadAsync(id, ct);
        var layout = GlobalPayrollPayslipTemplateLayoutSerializer.ParseOrDefault(
            source.CurrentVersion?.LayoutJson);
        var code = $"{source.Code}-COPY";
        var suffix = 1;
        while (await GlobalPayrollTenantQuery.PayslipTemplates(db, scope).AnyAsync(t => t.Code == code, ct))
        {
            suffix++;
            code = $"{source.Code}-COPY{suffix}";
        }

        return await SaveDraftAsync(
            new SaveGlobalPayrollPayslipTemplateDto
            {
                Code = code,
                Name = $"{source.Name} (Copy)",
                CountryCode = source.CountryCode,
                CurrencyCode = source.CurrencyCode,
                OrganizationId = source.Organization?.PublicId,
                LegalEntityId = source.LegalEntity?.PublicId,
                ConfigurationProfileId = source.ConfigurationProfile?.PublicId,
                Layout = layout,
                Notes = $"Duplicated from {source.Code}",
            },
            ct);
    }

    public async Task<GlobalPayrollPayslipTemplateVersionDto> CreateVersionAsync(
        Guid id,
        CreatePayslipTemplateVersionDto dto,
        CancellationToken ct)
    {
        var template = await LoadAsync(id, ct);
        var source = dto.SourceVersionId is Guid srcId && srcId != Guid.Empty
            ? template.Versions.FirstOrDefault(v => v.PublicId == srcId && !v.IsDeleted)
            : template.CurrentVersion;

        var layout = GlobalPayrollPayslipTemplateLayoutSerializer.ParseOrDefault(source?.LayoutJson);
        var version = new GpPayslipTemplateVersion
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            TemplateId = template.Id,
            VersionLabel = string.IsNullOrWhiteSpace(dto.VersionLabel)
                ? NextVersionLabel(template)
                : dto.VersionLabel.Trim(),
            Status = "Draft",
            EffectiveFrom = dto.EffectiveFrom ?? source?.EffectiveFrom,
            EffectiveTo = dto.EffectiveTo ?? source?.EffectiveTo,
            Notes = dto.Notes ?? source?.Notes,
            LayoutJson = GlobalPayrollPayslipTemplateLayoutSerializer.Serialize(layout),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
        };
        db.GpPayslipTemplateVersions.Add(version);
        await db.SaveChangesAsync(ct);

        template.CurrentVersionId = version.Id;
        template.Status = "Draft";
        template.IsActive = true;
        template.ModifiedDate = DateTime.UtcNow;
        template.ModifiedBy = scope.UserId;
        await WriteActivityAsync(template.Id, version.Id, "VersionCreated",
            $"Draft version {version.VersionLabel} created.", ct);
        await db.SaveChangesAsync(ct);
        return MapVersion(version);
    }

    public async Task<IReadOnlyList<GlobalPayrollPayslipTemplateVersionDto>> ListVersionsAsync(
        Guid id,
        CancellationToken ct)
    {
        var template = await LoadAsync(id, ct);
        return template.Versions
            .Where(v => !v.IsDeleted)
            .OrderByDescending(v => v.CreatedDate)
            .Select(MapVersion)
            .ToList();
    }

    public async Task<GlobalPayrollPayslipTemplateValidationDto> ValidateAsync(
        Guid id,
        PayslipTemplateLifecycleActionDto? dto,
        CancellationToken ct)
    {
        var template = await LoadAsync(id, ct);
        var version = ResolveVersion(template, dto?.VersionId);
        if (version.IsImmutable)
            throw new InvalidOperationException("Cannot validate an immutable published version in place.");

        var layout = GlobalPayrollPayslipTemplateLayoutSerializer.ParseOrDefault(version.LayoutJson);
        var errors = GlobalPayrollPayslipTemplateLayoutSerializer.Validate(layout).ToList();
        var warnings = new List<string>();

        var bindings = await GlobalPayrollPayslipFieldRegistry.BuildAsync(
            db, scope, template.ConfigurationProfile?.PublicId, template.CountryCode, ct);
        var allowed = bindings
            .Where(b => b.AllowedOnPayslip)
            .Select(b => b.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var known = bindings
            .Select(b => b.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var sensitive = bindings
            .Where(b => b.Sensitive)
            .Select(b => b.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var section in layout.Sections.Where(s => s.Visible))
        {
            foreach (var field in section.Fields.Where(f => f.Visible))
            {
                if (string.IsNullOrWhiteSpace(field.BindingKey))
                {
                    errors.Add($"Field '{field.Label}' has no binding.");
                    continue;
                }

                if (!known.Contains(field.BindingKey))
                    errors.Add($"Binding '{field.BindingKey}' is not in the approved field registry.");
                else if (sensitive.Contains(field.BindingKey) && !allowed.Contains(field.BindingKey))
                    errors.Add($"Sensitive binding '{field.BindingKey}' is not authorized for payslip display.");

                if (field.Required && !known.Contains(field.BindingKey))
                    errors.Add($"Required field '{field.Label}' binding is unavailable.");
            }
        }

        if (!layout.Sections.Any(s =>
                s.Visible && string.Equals(s.Type, "Summary", StringComparison.OrdinalIgnoreCase)))
            warnings.Add("Summary section is missing.");

        if (template.ConfigurationProfileId is null)
            warnings.Add("Template is not linked to a Configuration Profile.");

        if (errors.Count == 0)
        {
            version.Status = "Validated";
            version.ValidatedDate = DateTime.UtcNow;
            version.ValidatedBy = scope.UserId;
            template.Status = "Validated";
            template.ModifiedDate = DateTime.UtcNow;
            template.ModifiedBy = scope.UserId;
            await WriteActivityAsync(template.Id, version.Id, "Validated",
                $"Version {version.VersionLabel} validated.", ct);
            await db.SaveChangesAsync(ct);
        }

        return new GlobalPayrollPayslipTemplateValidationDto(
            errors.Count == 0 ? "Validated" : "Invalid",
            errors,
            warnings);
    }

    public async Task<GlobalPayrollPayslipTemplateDetailDto> PublishAsync(
        Guid id,
        PayslipTemplateLifecycleActionDto? dto,
        CancellationToken ct)
    {
        var validation = await ValidateAsync(id, dto, ct);
        if (validation.Errors.Count > 0)
            throw new InvalidOperationException(
                "Cannot publish invalid payslip template: " + string.Join(" ", validation.Errors));

        var template = await LoadAsync(id, ct);
        var version = ResolveVersion(template, dto?.VersionId);

        version.Status = "Published";
        version.IsImmutable = true;
        version.PublishedDate = DateTime.UtcNow;
        version.PublishedBy = scope.UserId;
        version.EffectiveFrom = dto?.EffectiveFrom ?? version.EffectiveFrom
            ?? DateOnly.FromDateTime(DateTime.UtcNow);
        version.EffectiveTo = dto?.EffectiveTo ?? version.EffectiveTo;
        version.Notes = string.IsNullOrWhiteSpace(dto?.Notes) ? version.Notes : dto!.Notes!.Trim();

        template.Status = "Published";
        template.CurrentVersionId = version.Id;
        template.IsActive = true;
        template.ModifiedDate = DateTime.UtcNow;
        template.ModifiedBy = scope.UserId;

        if (dto?.PinToConfigurationProfile != false && template.ConfigurationProfileId is long profileId)
        {
            var profile = await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
                .FirstAsync(p => p.Id == profileId, ct);
            if (!string.Equals(profile.CountryPack?.CountryCode ?? template.CountryCode,
                    template.CountryCode, StringComparison.OrdinalIgnoreCase))
            {
                // Soft check — load country pack if needed
            }

            profile.PayslipTemplateVersionId = version.Id;
            profile.ModifiedDate = DateTime.UtcNow;
            profile.ModifiedBy = scope.UserId;
        }

        await WriteActivityAsync(template.Id, version.Id, "Published",
            $"Version {version.VersionLabel} published.", ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(template.PublicId, ct);
    }

    public async Task<GlobalPayrollPayslipTemplateDetailDto> DeactivateAsync(
        Guid id,
        PayslipTemplateLifecycleActionDto? dto,
        CancellationToken ct)
    {
        var template = await LoadAsync(id, ct);
        template.IsActive = false;
        template.Status = "Inactive";
        template.ModifiedDate = DateTime.UtcNow;
        template.ModifiedBy = scope.UserId;
        await WriteActivityAsync(template.Id, template.CurrentVersionId, "Deactivated",
            string.IsNullOrWhiteSpace(dto?.Notes) ? "Template deactivated." : dto!.Notes!.Trim(), ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(template.PublicId, ct);
    }

    public Task<IReadOnlyList<GlobalPayrollPayslipFieldBindingDto>> GetFieldBindingsAsync(
        Guid? configurationProfileId,
        string? countryCode,
        CancellationToken ct) =>
        GlobalPayrollPayslipFieldRegistry.BuildAsync(db, scope, configurationProfileId, countryCode, ct);

    public async Task<GlobalPayrollPayslipTemplatePreviewDto> PreviewAsync(
        Guid id,
        PreviewPayslipTemplateDto dto,
        CancellationToken ct)
    {
        var template = await LoadAsync(id, ct);
        var version = ResolveVersion(template, dto.VersionId);
        var layout = GlobalPayrollPayslipTemplateLayoutSerializer.ParseOrDefault(version.LayoutJson);
        var bindings = await GlobalPayrollPayslipFieldRegistry.BuildAsync(
            db, scope, template.ConfigurationProfile?.PublicId, template.CountryCode, ct);
        var currency = template.CurrencyCode ?? "AED";
        var values = GlobalPayrollPayslipFieldRegistry.BuildSyntheticValues(
            dto.Scenario, currency, bindings);
        var validation = GlobalPayrollPayslipTemplateLayoutSerializer.Validate(layout);

        return new GlobalPayrollPayslipTemplatePreviewDto(
            template.PublicId,
            version.PublicId,
            version.VersionLabel,
            dto.Scenario,
            true,
            currency,
            values,
            layout,
            ["Synthetic preview — not a real payroll result."],
            validation.ToList());
    }

    public async Task<GlobalPayrollPayslipTemplateDetailDto?> ResolveForProfileAsync(
        Guid configurationProfileId,
        DateOnly? asOf,
        CancellationToken ct)
    {
        var profile = await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
            .AsNoTracking()
            .Include(p => p.PayslipTemplateVersion)
            .FirstOrDefaultAsync(p => p.PublicId == configurationProfileId, ct);
        if (profile is null) return null;

        // Exact pinned published version — never auto-latest.
        if (profile.PayslipTemplateVersion is { IsDeleted: false } pinned
            && (string.Equals(pinned.Status, "Published", StringComparison.OrdinalIgnoreCase)
                || string.Equals(pinned.Status, "Inactive", StringComparison.OrdinalIgnoreCase)))
        {
            if (IsEffective(pinned, asOf))
            {
                var template = await GlobalPayrollTenantQuery.PayslipTemplates(db, scope)
                    .AsNoTracking()
                    .Include(t => t.Organization)
                    .Include(t => t.LegalEntity)
                    .Include(t => t.ConfigurationProfile)
                    .Include(t => t.CurrentVersion)
                    .Include(t => t.Versions.Where(v => !v.IsDeleted))
                    .Include(t => t.Activities)
                    .FirstOrDefaultAsync(t => t.Id == pinned.TemplateId, ct);
                if (template is not null)
                {
                    // Present pinned version as current for resolve consumers.
                    template.CurrentVersion = pinned;
                    return MapDetail(template);
                }
            }
        }

        return null;
    }

    public async Task<(byte[] Content, string FileName, string ContentType)> PreviewPdfAsync(
        Guid id,
        PreviewPayslipTemplateDto dto,
        CancellationToken ct)
    {
        var preview = await PreviewAsync(id, dto, ct);
        var bytes = RenderPdf(preview.Layout, preview.BoundValues, preview.CurrencyCode, "Synthetic Preview");
        return (bytes, $"payslip-template-preview-{id:N}.pdf", "application/pdf");
    }

    public byte[] RenderPdf(
        GlobalPayrollPayslipTemplateLayoutDto layout,
        IReadOnlyDictionary<string, string> boundValues,
        string currencyCode,
        string? title = null)
    {
        using var ms = new MemoryStream();
        var pageSize = string.Equals(layout.Orientation, "Landscape", StringComparison.OrdinalIgnoreCase)
            ? PageSize.A4.Rotate()
            : PageSize.A4;
        using var doc = new Document(pageSize, 36, 36, 36, 36);
        PdfWriter.GetInstance(doc, ms);
        doc.Open();
        var titleFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 12);
        var sectionFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 10);
        var body = FontFactory.GetFont(FontFactory.HELVETICA, 9);
        var muted = FontFactory.GetFont(FontFactory.HELVETICA, 8, BaseColor.Gray);

        if (!string.IsNullOrWhiteSpace(title))
            doc.Add(new Paragraph(title, titleFont));
        doc.Add(new Paragraph($"Currency: {currencyCode}", muted));
        doc.Add(new Paragraph(" ", body));

        foreach (var section in layout.Sections.Where(s => s.Visible).OrderBy(s => s.Order))
        {
            if (section.PageBreakBefore)
                doc.NewPage();

            doc.Add(new Paragraph(section.Title, sectionFont));
            foreach (var field in section.Fields.Where(f => f.Visible).OrderBy(f => f.Order))
            {
                boundValues.TryGetValue(field.BindingKey, out var value);
                doc.Add(new Paragraph($"{field.Label}: {value ?? ""}", body));
            }

            if (section.ShowTotal && !string.IsNullOrWhiteSpace(section.TotalLabel))
                doc.Add(new Paragraph(section.TotalLabel, sectionFont));

            doc.Add(new Paragraph(" ", body));
        }

        doc.Close();
        return ms.ToArray();
    }

    async Task<GpPayslipTemplate> LoadAsync(Guid id, CancellationToken ct)
    {
        var template = await GlobalPayrollTenantQuery.PayslipTemplates(db, scope)
            .Include(t => t.Organization)
            .Include(t => t.LegalEntity)
            .Include(t => t.ConfigurationProfile)
            .Include(t => t.CurrentVersion)
            .Include(t => t.Versions.Where(v => !v.IsDeleted))
            .Include(t => t.Activities)
            .FirstOrDefaultAsync(t => t.PublicId == id, ct)
            ?? throw new KeyNotFoundException("Payslip template was not found.");
        GlobalPayrollTenantQuery.EnsureSameCompany(template.CompanyId, scope, "payslip template");
        return template;
    }

    static GpPayslipTemplateVersion ResolveVersion(GpPayslipTemplate template, Guid? versionId)
    {
        if (versionId is Guid id && id != Guid.Empty)
        {
            return template.Versions.FirstOrDefault(v => v.PublicId == id && !v.IsDeleted)
                ?? throw new KeyNotFoundException("Payslip template version was not found.");
        }

        return template.CurrentVersion
            ?? throw new InvalidOperationException("Payslip template has no current version.");
    }

    static bool IsEffective(GpPayslipTemplateVersion version, DateOnly? asOf)
    {
        if (asOf is null) return true;
        if (version.EffectiveFrom is DateOnly from && asOf < from) return false;
        if (version.EffectiveTo is DateOnly to && asOf > to) return false;
        return true;
    }

    static string NextVersionLabel(GpPayslipTemplate template)
    {
        var count = template.Versions?.Count(v => !v.IsDeleted) ?? 0;
        return $"v1.{count}";
    }

    async Task WriteActivityAsync(
        long templateId,
        long? versionId,
        string action,
        string summary,
        CancellationToken ct)
    {
        if (templateId <= 0) return;
        db.GpPayslipTemplateActivities.Add(new GpPayslipTemplateActivity
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            TemplateId = templateId,
            VersionId = versionId,
            Action = action,
            Summary = summary.Length > 500 ? summary[..500] : summary,
            ActorUserId = scope.UserId,
            CreatedDate = DateTime.UtcNow,
        });
        await Task.CompletedTask;
    }

    static GlobalPayrollPayslipTemplateListItemDto MapListItem(GpPayslipTemplate t) =>
        new(
            t.PublicId,
            t.Code,
            t.Name,
            t.CountryCode,
            t.CurrencyCode,
            t.Organization?.PublicId,
            t.Organization?.Name,
            t.LegalEntity?.PublicId,
            t.LegalEntity?.Name,
            t.ConfigurationProfile?.PublicId,
            t.ConfigurationProfile is null
                ? null
                : $"{t.ConfigurationProfile.VersionLabel}",
            t.Status,
            t.CurrentVersion?.VersionLabel ?? "v0.1",
            t.CurrentVersion?.PublicId,
            t.CurrentVersion?.EffectiveFrom,
            t.IsActive,
            t.ModifiedDate ?? t.CreatedDate);

    static GlobalPayrollPayslipTemplateDetailDto MapDetail(GpPayslipTemplate t)
    {
        var current = t.CurrentVersion;
        var layout = GlobalPayrollPayslipTemplateLayoutSerializer.ParseOrDefault(current?.LayoutJson);
        return new(
            t.PublicId,
            t.Code,
            t.Name,
            t.CountryCode,
            t.CurrencyCode,
            t.Organization?.PublicId,
            t.Organization?.Name,
            t.LegalEntity?.PublicId,
            t.LegalEntity?.Name,
            t.ConfigurationProfile?.PublicId,
            t.ConfigurationProfile?.VersionLabel,
            t.ConfigurationProfile?.Status,
            t.Status,
            current?.VersionLabel ?? "v0.1",
            current?.PublicId,
            current?.EffectiveFrom,
            current?.EffectiveTo,
            t.IsActive,
            layout,
            t.Versions.Where(v => !v.IsDeleted).OrderByDescending(v => v.CreatedDate).Select(MapVersion).ToList(),
            t.Activities.OrderByDescending(a => a.CreatedDate).Take(50)
                .Select(a => new GlobalPayrollPayslipTemplateActivityDto(
                    a.PublicId, a.Action, a.Summary, a.CreatedDate, a.ActorUserId))
                .ToList(),
            t.CreatedDate,
            t.ModifiedDate ?? t.CreatedDate);
    }

    static GlobalPayrollPayslipTemplateVersionDto MapVersion(GpPayslipTemplateVersion version) =>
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
            GlobalPayrollPayslipTemplateLayoutSerializer.ParseOrDefault(version.LayoutJson));
}
