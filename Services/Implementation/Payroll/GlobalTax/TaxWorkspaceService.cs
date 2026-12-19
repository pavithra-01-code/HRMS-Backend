#nullable enable
using System.Text.Json;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Payroll.GlobalTax;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalTax;

public interface ITaxWorkspaceService
{
    Task<TaxConfigPageDto> ListAsync(TaxConfigListQuery query, CancellationToken cancellationToken);
    Task<TaxConfigRecordDto> GetAsync(Guid publicId, CancellationToken cancellationToken);
    Task<TaxConfigRecordDto> CreateAsync(TaxConfigWriteDto dto, CancellationToken cancellationToken);
    Task<TaxConfigRecordDto> UpdateAsync(Guid publicId, TaxConfigWriteDto dto, CancellationToken cancellationToken);
    Task<TaxConfigRecordDto> DuplicateAsync(Guid publicId, CancellationToken cancellationToken);
    Task DeactivateAsync(Guid publicId, CancellationToken cancellationToken);
    Task SoftDeleteAsync(Guid publicId, CancellationToken cancellationToken);
    Task<IReadOnlyList<TaxAuditEventDto>> ListAuditAsync(string? screenKey, string? countryCode, int take, CancellationToken cancellationToken);
    Task<IReadOnlyList<TaxRuleVersionDto>> ListVersionsAsync(string? countryCode, string? templateCode, CancellationToken cancellationToken);
    Task<TaxRuleVersionDto> GetVersionAsync(Guid publicId, CancellationToken cancellationToken);
    Task<TaxRuleVersionDto> CreateVersionAsync(TaxRuleVersionCreateDto draft, CancellationToken cancellationToken);
    Task<TaxRuleVersionDto> CreateRevisionFromPublishedAsync(Guid publishedPublicId, string? newVersionNumber, CancellationToken cancellationToken);
    Task<TaxRuleVersionDto> TransitionVersionAsync(Guid publicId, string action, string? reason, CancellationToken cancellationToken);
    Task<IReadOnlyList<TaxVersionHistoryItemDto>> ListVersionHistoryAsync(Guid publicId, CancellationToken cancellationToken);
    Task<TaxMappingCoverageDto> GetTaxMappingCoverageAsync(string? countryCode, string? templateCode, CancellationToken cancellationToken);
    Task<TaxPublishedConfigurationSnapshotDto?> GetPublishedSnapshotAsync(Guid ruleVersionPublicId, CancellationToken cancellationToken);
}

/// <summary>
/// Configuration/Setup workspace persistence in <c>tax</c> schema.
/// Never writes India TDS V1 statutory tables or switches live payroll routes.
/// </summary>
public sealed class TaxWorkspaceService(HrmsDbContext db, ICurrentUserCompanyScope scope) : ITaxWorkspaceService
{
    static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public async Task<TaxConfigPageDto> ListAsync(TaxConfigListQuery query, CancellationToken cancellationToken)
    {
        if (!TaxWorkspaceScreens.IsKnown(query.ScreenKey))
            throw new InvalidOperationException($"Unknown screen '{query.ScreenKey}'.");

        // AuditTrail is read from tax.AuditEvent, not ConfigRecord.
        if (query.ScreenKey.Equals("AuditTrail", StringComparison.OrdinalIgnoreCase))
        {
            var audits = await ListAuditAsync(null, query.CountryCode, query.PageSize, cancellationToken);
            var mapped = audits.Select(a => new TaxConfigRecordDto(
                a.PublicId, a.Module, a.ScreenKey, a.CountryCode, null, a.TemplateCode,
                $"{a.Action} · {a.ScreenKey}", a.Action, a.ApprovalStatus ?? "Recorded", null, null, null, false,
                new { a.PreviousJson, a.NewJson, a.Notes, a.ChangedBy }, a.ChangedDate, null)).ToList();
            return new TaxConfigPageDto(mapped, mapped.Count, 1, query.PageSize, new Dictionary<string, int>
            {
                ["total"] = mapped.Count
            });
        }

        if (query.ScreenKey.Equals("VersionAudit", StringComparison.OrdinalIgnoreCase))
        {
            var versions = await ListVersionsAsync(query.CountryCode, query.TemplateCode, cancellationToken);
            var mapped = versions.Select(v => new TaxConfigRecordDto(
                v.PublicId, "Setup", "VersionAudit", v.CountryCode, null, v.TemplateCode,
                v.VersionNumber, v.VersionNumber, v.Status, v.VersionNumber, v.EffectiveFrom, v.EffectiveTo, false,
                v, v.CreatedDate, v.PublishedDate)).ToList();
            return new TaxConfigPageDto(mapped, mapped.Count, 1, query.PageSize, BuildSummary(mapped));
        }

        var companyId = scope.CompanyId;
        var q = db.TaxConfigRecords.AsNoTracking()
            .Where(row => !row.IsDeleted && row.ScreenKey == query.ScreenKey
                          && (row.CompanyId == null || row.CompanyId == companyId));

        if (!string.IsNullOrWhiteSpace(query.CountryCode))
            q = q.Where(row => row.CountryCode == query.CountryCode);
        if (!string.IsNullOrWhiteSpace(query.Status))
            q = q.Where(row => row.Status == query.Status);
        if (!string.IsNullOrWhiteSpace(query.TaxSystemCode))
            q = q.Where(row => row.TaxSystemCode == query.TaxSystemCode);
        if (!string.IsNullOrWhiteSpace(query.TemplateCode))
            q = q.Where(row => row.TemplateCode == query.TemplateCode);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            q = q.Where(row => row.Name.Contains(s) || (row.Code != null && row.Code.Contains(s)));
        }

        var total = await q.CountAsync(cancellationToken);
        var page = Math.Max(1, query.Page);
        var size = Math.Clamp(query.PageSize, 1, 100);
        var rows = await q.OrderByDescending(row => row.ModifiedDate ?? row.CreatedDate)
            .Skip((page - 1) * size).Take(size).ToListAsync(cancellationToken);
        var items = rows.Select(Map).ToList();
        return new TaxConfigPageDto(items, total, page, size, BuildSummary(
            await db.TaxConfigRecords.AsNoTracking()
                .Where(row => !row.IsDeleted && row.ScreenKey == query.ScreenKey
                              && (row.CompanyId == null || row.CompanyId == companyId))
                .Select(row => new TaxConfigRecordDto(row.PublicId, row.Module, row.ScreenKey, row.CountryCode,
                    row.TaxSystemCode, row.TemplateCode, row.Name, row.Code, row.Status, row.VersionLabel,
                    row.EffectiveFrom, row.EffectiveTo, row.IsSystem, null, row.CreatedDate, row.ModifiedDate))
                .ToListAsync(cancellationToken)));
    }

    public async Task<TaxConfigRecordDto> GetAsync(Guid publicId, CancellationToken cancellationToken)
    {
        var row = await RequireOwnedAsync(publicId, cancellationToken);
        return Map(row);
    }

    public async Task<TaxConfigRecordDto> CreateAsync(TaxConfigWriteDto dto, CancellationToken cancellationToken)
    {
        ValidateWrite(dto);
        await TaxWorkspaceScreenValidation.ValidateAsync(db, scope.CompanyId, dto, null, cancellationToken);
        // GT-UAT-01 / GT-UAT-02: Status and IsSystem are server-controlled (ignore client).
        var status = GlobalTaxWorkspaceSecurity.ResolveCreateStatus(dto.Status);
        var isSystem = GlobalTaxWorkspaceSecurity.ResolveCreateIsSystem(dto.IsSystem);

        var row = new TaxConfigRecord
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            Module = TaxWorkspaceScreens.ModuleOf(dto.ScreenKey),
            ScreenKey = dto.ScreenKey,
            CountryCode = NormalizeCode(dto.CountryCode),
            TaxSystemCode = NullIfEmpty(dto.TaxSystemCode),
            TemplateCode = NullIfEmpty(dto.TemplateCode),
            Name = dto.Name.Trim(),
            Code = NullIfEmpty(dto.Code),
            Status = status,
            VersionLabel = NullIfEmpty(dto.VersionLabel),
            EffectiveFrom = dto.EffectiveFrom,
            EffectiveTo = dto.EffectiveTo,
            PayloadJson = Serialize(dto.Payload),
            IsSystem = isSystem,
            RuleVersionPublicId = dto.RuleVersionPublicId,
            ContentHash = TaxPublishedSnapshotBuilder.HashPayload(Serialize(dto.Payload)),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId
        };
        db.TaxConfigRecords.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync(row, "Create", null, row.PayloadJson, cancellationToken);
        return Map(row);
    }

    public async Task<TaxConfigRecordDto> UpdateAsync(Guid publicId, TaxConfigWriteDto dto, CancellationToken cancellationToken)
    {
        ValidateWrite(dto);
        var row = await RequireOwnedTrackedAsync(publicId, cancellationToken);
        if (row.Status.Equals("Published", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Published configurations are immutable. Create a new draft version instead.");
        if (row.IsSystem)
            throw new InvalidOperationException("AETRAM system templates cannot be modified by tenants. Duplicate to a company template first.");

        await TaxWorkspaceScreenValidation.ValidateAsync(db, scope.CompanyId, dto, publicId, cancellationToken);

        var previous = row.PayloadJson;
        row.Name = dto.Name.Trim();
        row.Code = NullIfEmpty(dto.Code);
        row.CountryCode = NormalizeCode(dto.CountryCode);
        row.TaxSystemCode = NullIfEmpty(dto.TaxSystemCode);
        row.TemplateCode = NullIfEmpty(dto.TemplateCode);
        // GT-UAT-01: cannot PUT Status=Published (or other workflow states).
        row.Status = GlobalTaxWorkspaceSecurity.ResolveUpdateStatus(dto.Status, row.Status);
        // GT-UAT-02: IsSystem is immutable — never take client value.
        row.IsSystem = GlobalTaxWorkspaceSecurity.ResolveUpdateIsSystem(row.IsSystem, dto.IsSystem);
        row.VersionLabel = NullIfEmpty(dto.VersionLabel);
        row.EffectiveFrom = dto.EffectiveFrom;
        row.EffectiveTo = dto.EffectiveTo;
        row.PayloadJson = Serialize(dto.Payload);
        row.ContentHash = TaxPublishedSnapshotBuilder.HashPayload(row.PayloadJson);
        if (dto.RuleVersionPublicId is Guid linkedVersion)
            row.RuleVersionPublicId = linkedVersion;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = scope.UserId;
        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync(row, "Update", previous, row.PayloadJson, cancellationToken);
        return Map(row);
    }

    public async Task<TaxConfigRecordDto> DuplicateAsync(Guid publicId, CancellationToken cancellationToken)
    {
        var source = await RequireOwnedAsync(publicId, cancellationToken);
        var copy = new TaxConfigWriteDto(
            source.ScreenKey,
            $"{source.Name} (Copy)",
            source.Code is null ? null : $"{source.Code}_COPY",
            source.CountryCode,
            source.TaxSystemCode,
            source.TemplateCode,
            "Draft",
            source.VersionLabel,
            source.EffectiveFrom,
            source.EffectiveTo,
            IsSystem: false,
            Deserialize(source.PayloadJson));
        return await CreateAsync(copy, cancellationToken);
    }

    public async Task DeactivateAsync(Guid publicId, CancellationToken cancellationToken)
    {
        var row = await RequireOwnedTrackedAsync(publicId, cancellationToken);
        if (row.IsSystem) throw new InvalidOperationException("System records cannot be deactivated here.");
        var previous = row.Status;
        row.Status = "Inactive";
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = scope.UserId;
        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync(row, "Deactivate", previous, row.Status, cancellationToken);
    }

    public async Task SoftDeleteAsync(Guid publicId, CancellationToken cancellationToken)
    {
        var row = await RequireOwnedTrackedAsync(publicId, cancellationToken);
        if (row.IsSystem) throw new InvalidOperationException("System records cannot be deleted.");
        if (row.Status.Equals("Published", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Published records cannot be deleted. Withdraw via version workflow.");
        row.IsDeleted = true;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = scope.UserId;
        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync(row, "Delete", row.PayloadJson, null, cancellationToken);
    }

    public async Task<IReadOnlyList<TaxAuditEventDto>> ListAuditAsync(
        string? screenKey, string? countryCode, int take, CancellationToken cancellationToken)
    {
        var q = db.TaxAuditEvents.AsNoTracking().AsQueryable();
        if (scope.CompanyId is long cid)
            q = q.Where(row => row.CompanyId == null || row.CompanyId == cid);
        if (!string.IsNullOrWhiteSpace(screenKey))
            q = q.Where(row => row.ScreenKey == screenKey);
        if (!string.IsNullOrWhiteSpace(countryCode))
            q = q.Where(row => row.CountryCode == countryCode);
        var rows = await q.OrderByDescending(row => row.ChangedDate).Take(Math.Clamp(take, 1, 200)).ToListAsync(cancellationToken);
        return rows.Select(row => new TaxAuditEventDto(
            row.PublicId, row.Module, row.ScreenKey, row.RecordPublicId, row.Action, row.CountryCode, row.TemplateCode,
            row.PreviousJson, row.NewJson, row.ChangedBy, row.ChangedDate, row.ApprovalStatus, row.Notes)).ToList();
    }

    public async Task<IReadOnlyList<TaxRuleVersionDto>> ListVersionsAsync(
        string? countryCode, string? templateCode, CancellationToken cancellationToken)
    {
        var q = db.TaxRuleVersionRecords.AsNoTracking().Where(row => !row.IsDeleted
            && (row.CompanyId == null || row.CompanyId == scope.CompanyId));
        if (!string.IsNullOrWhiteSpace(countryCode)) q = q.Where(row => row.CountryCode == countryCode);
        if (!string.IsNullOrWhiteSpace(templateCode)) q = q.Where(row => row.TemplateCode == templateCode);
        var rows = await q.OrderByDescending(row => row.CreatedDate).Take(100).ToListAsync(cancellationToken);
        return rows.Select(MapVersion).ToList();
    }

    public async Task<TaxRuleVersionDto> GetVersionAsync(Guid publicId, CancellationToken cancellationToken)
    {
        var row = await RequireVersionOwnedAsync(publicId, tracked: false, cancellationToken);
        return MapVersion(row);
    }

    public async Task<TaxRuleVersionDto> CreateVersionAsync(TaxRuleVersionCreateDto draft, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(draft.CountryCode) || string.IsNullOrWhiteSpace(draft.TemplateCode) || string.IsNullOrWhiteSpace(draft.VersionNumber))
            throw new InvalidOperationException("Country, template and version number are required.");
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var row = new TaxRuleVersionRecord
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            CountryCode = draft.CountryCode.Trim().ToUpperInvariant(),
            TemplateCode = draft.TemplateCode.Trim(),
            TaxYear = draft.TaxYear,
            VersionNumber = draft.VersionNumber.Trim(),
            Status = GlobalTaxVersionLifecycle.Draft,
            CreatedBy = scope.UserId,
            CreatedDate = DateTime.UtcNow,
            EffectiveFrom = draft.EffectiveFrom,
            EffectiveTo = draft.EffectiveTo,
            ChangeSummary = draft.ChangeSummary,
            ParentVersionPublicId = draft.ParentVersionPublicId
        };
        db.TaxRuleVersionRecords.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await AuditVersionTransitionAsync(row, "create", "", GlobalTaxVersionLifecycle.Draft, null, cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return MapVersion(row);
    }

    public async Task<TaxRuleVersionDto> CreateRevisionFromPublishedAsync(
        Guid publishedPublicId, string? newVersionNumber, CancellationToken cancellationToken)
    {
        var source = await RequireVersionOwnedAsync(publishedPublicId, tracked: false, cancellationToken);
        if (!GlobalTaxVersionLifecycle.IsImmutable(source.Status))
            throw new InvalidOperationException("Only a Published version can spawn a new draft revision.");

        var nextNumber = string.IsNullOrWhiteSpace(newVersionNumber)
            ? NextVersionLabel(source.VersionNumber)
            : newVersionNumber.Trim();

        return await CreateVersionAsync(new TaxRuleVersionCreateDto(
            source.CountryCode,
            source.TemplateCode,
            nextNumber,
            source.TaxYear,
            source.EffectiveFrom,
            source.EffectiveTo,
            $"Revision of {source.VersionNumber}",
            source.PublicId), cancellationToken);
    }

    public async Task<TaxRuleVersionDto> TransitionVersionAsync(
        Guid publicId, string action, string? reason, CancellationToken cancellationToken)
    {
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var row = await RequireVersionOwnedAsync(publicId, tracked: true, cancellationToken);
        var actionKey = action.Trim().ToLowerInvariant();

        if (GlobalTaxVersionLifecycle.RequiresCheckerPermission(actionKey))
        {
            GlobalTaxWorkspaceSecurity.EnsureCanApproveOrPublish(
                actionKey, scope.IsSystemAdmin, scope.Roles, scope.Permissions);
        }

        if (GlobalTaxVersionLifecycle.RequiresRejectReason(actionKey))
        {
            if (string.IsNullOrWhiteSpace(reason))
                throw new InvalidOperationException("Rejection reason is required.");
        }

        var previousStatus = row.Status;
        var next = GlobalTaxVersionLifecycle.ResolveNext(previousStatus, actionKey);

        if (GlobalTaxVersionLifecycle.RequiresMakerCheckerSeparation(actionKey))
        {
            if (row.CreatedBy is long maker && scope.UserId is long actor && maker == actor)
                throw new InvalidOperationException("Maker-checker: the author cannot approve or reject their own version.");
            if (row.SubmittedBy is long submitter && scope.UserId is long actor2 && submitter == actor2
                && actionKey == "approve")
                throw new InvalidOperationException("Maker-checker: the submitter cannot approve this version.");
        }

        ApplyActorFields(row, actionKey, next, reason);
        row.Status = next;

        if (next.Equals(GlobalTaxVersionLifecycle.Published, StringComparison.OrdinalIgnoreCase))
            await FreezePublishedSnapshotAsync(row, cancellationToken);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new InvalidOperationException("This version was modified by another user. Refresh and try again.");
        }

        await AuditVersionTransitionAsync(row, actionKey, previousStatus, next, reason, cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return MapVersion(row);
    }

    public async Task<TaxPublishedConfigurationSnapshotDto?> GetPublishedSnapshotAsync(
        Guid ruleVersionPublicId, CancellationToken cancellationToken)
    {
        _ = await RequireVersionOwnedAsync(ruleVersionPublicId, tracked: false, cancellationToken);
        var snap = await db.TaxPublishedConfigurationSnapshots.AsNoTracking()
            .FirstOrDefaultAsync(s => !s.IsDeleted && s.RuleVersionPublicId == ruleVersionPublicId
                && (s.CompanyId == null || s.CompanyId == scope.CompanyId), cancellationToken);
        if (snap is null) return null;
        return new TaxPublishedConfigurationSnapshotDto(
            snap.PublicId, snap.RuleVersionPublicId, snap.CountryCode, snap.TemplateCode, snap.TaxYear,
            snap.EffectiveFrom, snap.EffectiveTo, snap.BundleHash, snap.PublishedDate, snap.PublishedBy,
            Deserialize(snap.BundleJson));
    }

    async Task FreezePublishedSnapshotAsync(TaxRuleVersionRecord version, CancellationToken cancellationToken)
    {
        if (version.SnapshotPublicId is not null)
            throw new InvalidOperationException("This version already has a published configuration snapshot.");

        var linked = await db.TaxConfigRecords
            .Where(r => !r.IsDeleted
                        && r.CompanyId == scope.CompanyId
                        && (r.RuleVersionPublicId == version.PublicId
                            || (r.RuleVersionPublicId == null
                                && r.CountryCode == version.CountryCode
                                && r.TemplateCode == version.TemplateCode
                                && (r.Status == "Draft" || r.Status == "Active"))))
            .ToListAsync(cancellationToken);

        var (bundleJson, bundleHash) = TaxPublishedSnapshotBuilder.BuildBundle(version, linked);
        var snap = new TaxPublishedConfigurationSnapshot
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            RuleVersionPublicId = version.PublicId,
            CountryCode = version.CountryCode,
            TemplateCode = version.TemplateCode,
            TaxYear = version.TaxYear,
            EffectiveFrom = version.EffectiveFrom,
            EffectiveTo = version.EffectiveTo,
            BundleJson = bundleJson,
            BundleHash = bundleHash,
            PublishedBy = scope.UserId,
            PublishedDate = DateTime.UtcNow,
            IsImmutable = true,
            CreatedDate = DateTime.UtcNow
        };
        db.TaxPublishedConfigurationSnapshots.Add(snap);
        version.SnapshotPublicId = snap.PublicId;
        version.SnapshotHash = bundleHash;

        foreach (var cfg in linked)
        {
            cfg.RuleVersionPublicId = version.PublicId;
            cfg.ContentHash = TaxPublishedSnapshotBuilder.HashPayload(cfg.PayloadJson);
            cfg.ModifiedDate = DateTime.UtcNow;
            cfg.ModifiedBy = scope.UserId;
        }
    }

    public async Task<IReadOnlyList<TaxVersionHistoryItemDto>> ListVersionHistoryAsync(
        Guid publicId, CancellationToken cancellationToken)
    {
        _ = await RequireVersionOwnedAsync(publicId, tracked: false, cancellationToken);
        var rows = await db.TaxAuditEvents.AsNoTracking()
            .Where(e => e.RecordPublicId == publicId
                        && (e.CompanyId == null || e.CompanyId == scope.CompanyId))
            .OrderByDescending(e => e.ChangedDate)
            .Take(100)
            .ToListAsync(cancellationToken);
        return rows.Select(e => new TaxVersionHistoryItemDto(
            e.PublicId, e.Action, e.PreviousJson, e.NewJson, e.ChangedBy, e.ChangedDate, e.Notes, e.ApprovalStatus)).ToList();
    }

    public Task<TaxMappingCoverageDto> GetTaxMappingCoverageAsync(
        string? countryCode, string? templateCode, CancellationToken cancellationToken) =>
        TaxWorkspaceScreenValidation.BuildMappingCoverageAsync(db, scope.CompanyId, countryCode, templateCode, cancellationToken);

    void ApplyActorFields(TaxRuleVersionRecord row, string actionKey, string next, string? reason)
    {
        var now = DateTime.UtcNow;
        var userId = scope.UserId;
        switch (actionKey)
        {
            case "submit":
                row.SubmittedBy = userId;
                row.SubmittedDate = now;
                row.RejectionReason = null;
                row.RejectedBy = null;
                row.RejectedDate = null;
                break;
            case "review":
                row.ReviewedBy = userId;
                row.ReviewedDate = now;
                break;
            case "approve":
                row.ApprovedBy = userId;
                row.ApprovedDate = now;
                if (row.ReviewedBy is null)
                {
                    row.ReviewedBy = userId;
                    row.ReviewedDate = now;
                }
                break;
            case "publish":
                row.PublishedBy = userId;
                row.PublishedDate = now;
                break;
            case "reject":
                row.RejectedBy = userId;
                row.RejectedDate = now;
                row.RejectionReason = reason!.Trim();
                row.ApprovedBy = null;
                row.ApprovedDate = null;
                row.PublishedBy = null;
                row.PublishedDate = null;
                break;
            case "withdraw":
                break;
        }

        _ = next;
    }

    async Task<TaxRuleVersionRecord> RequireVersionOwnedAsync(Guid publicId, bool tracked, CancellationToken cancellationToken)
    {
        var q = tracked ? db.TaxRuleVersionRecords.AsQueryable() : db.TaxRuleVersionRecords.AsNoTracking();
        var row = await q.FirstOrDefaultAsync(x => x.PublicId == publicId && !x.IsDeleted
            && (x.CompanyId == null || x.CompanyId == scope.CompanyId), cancellationToken);
        return row ?? throw new KeyNotFoundException("Version was not found.");
    }

    static string NextVersionLabel(string current)
    {
        var trimmed = current.Trim();
        if (trimmed.StartsWith('v') && decimal.TryParse(trimmed[1..], out var n))
            return $"v{n + 0.1m:0.0}";
        return $"{trimmed}-r{DateTime.UtcNow:yyyyMMddHHmm}";
    }

    async Task<TaxConfigRecord> RequireOwnedAsync(Guid publicId, CancellationToken cancellationToken)
    {
        var row = await db.TaxConfigRecords.AsNoTracking()
            .FirstOrDefaultAsync(x => x.PublicId == publicId && !x.IsDeleted
                && (x.CompanyId == null || x.CompanyId == scope.CompanyId), cancellationToken);
        return row ?? throw new KeyNotFoundException("Record was not found.");
    }

    async Task<TaxConfigRecord> RequireOwnedTrackedAsync(Guid publicId, CancellationToken cancellationToken)
    {
        var row = await db.TaxConfigRecords
            .FirstOrDefaultAsync(x => x.PublicId == publicId && !x.IsDeleted
                && (x.CompanyId == null || x.CompanyId == scope.CompanyId), cancellationToken);
        return row ?? throw new KeyNotFoundException("Record was not found.");
    }

    async Task AuditAsync(TaxConfigRecord row, string action, string? previous, string? next, CancellationToken cancellationToken)
    {
        db.TaxAuditEvents.Add(new TaxAuditEvent
        {
            PublicId = Guid.NewGuid(),
            CompanyId = row.CompanyId ?? scope.CompanyId,
            Module = row.Module,
            ScreenKey = row.ScreenKey,
            RecordPublicId = row.PublicId,
            Action = action,
            CountryCode = row.CountryCode,
            TemplateCode = row.TemplateCode,
            PreviousJson = previous,
            NewJson = next,
            ChangedBy = scope.UserId,
            ChangedDate = DateTime.UtcNow,
            ApprovalStatus = row.Status
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    async Task AuditVersionTransitionAsync(
        TaxRuleVersionRecord row,
        string action,
        string previous,
        string next,
        string? reason,
        CancellationToken cancellationToken)
    {
        var notes = $"RuleVersion {row.VersionNumber}: {previous} → {next}";
        if (!string.IsNullOrWhiteSpace(reason))
            notes += $" | Reason: {reason.Trim()}";

        db.TaxAuditEvents.Add(new TaxAuditEvent
        {
            PublicId = Guid.NewGuid(),
            CompanyId = row.CompanyId ?? scope.CompanyId,
            Module = "Setup",
            ScreenKey = "VersionAudit",
            RecordPublicId = row.PublicId,
            Action = action,
            CountryCode = row.CountryCode,
            TemplateCode = row.TemplateCode,
            PreviousJson = previous,
            NewJson = next,
            ChangedBy = scope.UserId,
            ChangedDate = DateTime.UtcNow,
            ApprovalStatus = next,
            Notes = notes
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    static void ValidateWrite(TaxConfigWriteDto dto)
    {
        if (!TaxWorkspaceScreens.IsKnown(dto.ScreenKey))
            throw new InvalidOperationException($"Unknown screen '{dto.ScreenKey}'.");
        if (string.IsNullOrWhiteSpace(dto.Name))
            throw new InvalidOperationException("Name is required.");
        if (dto.EffectiveFrom is DateOnly from && dto.EffectiveTo is DateOnly to && to < from)
            throw new InvalidOperationException("Effective To cannot be before Effective From.");
    }

    static TaxConfigRecordDto Map(TaxConfigRecord row) =>
        new(row.PublicId, row.Module, row.ScreenKey, row.CountryCode, row.TaxSystemCode, row.TemplateCode,
            row.Name, row.Code, row.Status, row.VersionLabel, row.EffectiveFrom, row.EffectiveTo, row.IsSystem,
            Deserialize(row.PayloadJson), row.CreatedDate, row.ModifiedDate,
            row.RuleVersionPublicId, row.ContentHash);

    static TaxRuleVersionDto MapVersion(TaxRuleVersionRecord row) =>
        new(row.PublicId, row.CountryCode, row.TemplateCode, row.TaxYear, row.VersionNumber, row.Status,
            row.CreatedDate, row.CreatedBy,
            row.SubmittedBy, row.SubmittedDate,
            row.ReviewedBy, row.ReviewedDate,
            row.ApprovedBy, row.ApprovedDate,
            row.PublishedBy, row.PublishedDate,
            row.RejectedBy, row.RejectedDate, row.RejectionReason,
            row.ParentVersionPublicId,
            row.EffectiveFrom, row.EffectiveTo, row.ChangeSummary,
            row.SnapshotPublicId, row.SnapshotHash);

    static IReadOnlyDictionary<string, int> BuildSummary(IReadOnlyList<TaxConfigRecordDto> items)
    {
        return new Dictionary<string, int>
        {
            ["total"] = items.Count,
            ["active"] = items.Count(x => x.Status.Equals("Active", StringComparison.OrdinalIgnoreCase)
                                       || x.Status.Equals("Published", StringComparison.OrdinalIgnoreCase)),
            ["draft"] = items.Count(x => x.Status.Equals("Draft", StringComparison.OrdinalIgnoreCase)),
            ["inactive"] = items.Count(x => x.Status.Equals("Inactive", StringComparison.OrdinalIgnoreCase)),
            ["system"] = items.Count(x => x.IsSystem)
        };
    }

    static string Serialize(object? payload) =>
        JsonSerializer.Serialize(payload ?? new { }, JsonOpts);

    static object? Deserialize(string json)
    {
        try { return JsonSerializer.Deserialize<JsonElement>(json); }
        catch { return json; }
    }

    static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    static string? NormalizeCode(string? value) => NullIfEmpty(value)?.ToUpperInvariant();
}
