#nullable enable
using System.Text.Json;
using Hrms.DBContext;
using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

/// <summary>
/// Time Masters → payroll variable mapping. Configuration only —
/// payroll consumes approved attendance snapshots and does NOT recalculate attendance.
/// Does not modify Time Masters / Attendance calculation engines.
/// </summary>
public interface IGlobalPayrollTimeMastersMappingService
{
    Task<GlobalPayrollTimeMastersMappingDto?> GetForLegalEntityAsync(
        Guid legalEntityId,
        Guid? profileId,
        CancellationToken ct);

    Task<GlobalPayrollTimeMastersMappingDto> GetAsync(Guid id, CancellationToken ct);

    Task<GlobalPayrollTimeMastersMappingDto> SaveAsync(
        SaveGlobalPayrollTimeMastersMappingDto dto,
        CancellationToken ct);

    Task<TimeMastersFieldMapDto> GetDefaultMappingAsync(CancellationToken ct);
}

public sealed class GlobalPayrollTimeMastersMappingService(
    HrmsDbContext db,
    ICurrentUserCompanyScope scope,
    ICurrentUserService currentUser) : IGlobalPayrollTimeMastersMappingService
{
    public const string ConsumptionNote =
        "Payroll consumes approved attendance snapshots and does NOT recalculate attendance. "
        + "This mapping only binds snapshot fields to payroll input variables.";

    static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    static readonly string[] PayrollVariables =
    [
        "WorkingDays", "PresentDays", "PaidLeave", "UnpaidLeave",
        "PayableDays", "LopDays", "OvertimeHours", "HolidayHours",
    ];

    public Task<TimeMastersFieldMapDto> GetDefaultMappingAsync(CancellationToken ct) =>
        Task.FromResult(CreateDefaultMap());

    public async Task<GlobalPayrollTimeMastersMappingDto?> GetForLegalEntityAsync(
        Guid legalEntityId,
        Guid? profileId,
        CancellationToken ct)
    {
        var legalEntity = await GlobalPayrollTenantQuery.RequireLegalEntityAsync(
            db, scope, currentUser, legalEntityId, ct);

        var query = QueryMappings()
            .AsNoTracking()
            .Include(m => m.LegalEntity)
            .Include(m => m.Profile)
            .Include(m => m.Activities)
            .Where(m => m.LegalEntityId == legalEntity.Id);

        if (profileId is Guid pid && pid != Guid.Empty)
        {
            var profile = await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.PublicId == pid, ct);
            if (profile is not null)
                query = query.Where(m => m.ProfileId == profile.Id || m.ProfileId == null);
        }

        var mapping = await query
            .OrderByDescending(m => m.ProfileId.HasValue)
            .ThenByDescending(m => m.ModifiedDate ?? m.CreatedDate)
            .FirstOrDefaultAsync(ct);

        return mapping is null ? null : MapDto(mapping);
    }

    public async Task<GlobalPayrollTimeMastersMappingDto> GetAsync(Guid id, CancellationToken ct)
    {
        var mapping = await LoadAsync(id, ct);
        return MapDto(mapping);
    }

    public async Task<GlobalPayrollTimeMastersMappingDto> SaveAsync(
        SaveGlobalPayrollTimeMastersMappingDto dto,
        CancellationToken ct)
    {
        var legalEntity = await GlobalPayrollTenantQuery.RequireLegalEntityAsync(
            db, scope, currentUser, dto.LegalEntityId, ct);

        long? profileInternalId = null;
        if (dto.ProfileId is Guid profilePublicId && profilePublicId != Guid.Empty)
        {
            var profile = await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
                .FirstOrDefaultAsync(p => p.PublicId == profilePublicId, ct)
                ?? throw new KeyNotFoundException("Configuration profile not found.");
            if (profile.LegalEntityId != legalEntity.Id)
                throw new InvalidOperationException(
                    "Configuration profile does not belong to the selected legal entity.");
            profileInternalId = profile.Id;
        }

        var map = dto.Mapping ?? CreateDefaultMap();
        ValidateMap(map);
        var json = JsonSerializer.Serialize(map, JsonOptions);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        GpTimeMastersMapping mapping;
        if (dto.Id is Guid publicId && publicId != Guid.Empty)
        {
            mapping = await LoadAsync(publicId, ct);
            mapping.LegalEntityId = legalEntity.Id;
            mapping.ProfileId = profileInternalId;
            mapping.MappingJson = json;
            mapping.Status = string.IsNullOrWhiteSpace(dto.Status) ? mapping.Status : dto.Status.Trim();
            mapping.EffectiveFrom = dto.EffectiveFrom;
            mapping.EffectiveTo = dto.EffectiveTo;
            mapping.ModifiedDate = DateTime.UtcNow;
            mapping.ModifiedBy = scope.UserId;
            await WriteActivityAsync(
                mapping.Id,
                "Updated",
                $"Time Masters mapping updated for {legalEntity.Code}. {ConsumptionNote}",
                ct);
        }
        else
        {
            // Upsert by LE (+ optional profile): update latest open row if present.
            var existing = await QueryMappings()
                .Include(m => m.LegalEntity)
                .Include(m => m.Activities)
                .Where(m => m.LegalEntityId == legalEntity.Id && m.ProfileId == profileInternalId)
                .OrderByDescending(m => m.ModifiedDate ?? m.CreatedDate)
                .FirstOrDefaultAsync(ct);

            if (existing is not null)
            {
                mapping = existing;
                mapping.MappingJson = json;
                mapping.Status = string.IsNullOrWhiteSpace(dto.Status) ? mapping.Status : dto.Status.Trim();
                mapping.EffectiveFrom = dto.EffectiveFrom;
                mapping.EffectiveTo = dto.EffectiveTo;
                mapping.ModifiedDate = DateTime.UtcNow;
                mapping.ModifiedBy = scope.UserId;
                await WriteActivityAsync(
                    mapping.Id,
                    "Updated",
                    $"Time Masters mapping saved for {legalEntity.Code}. {ConsumptionNote}",
                    ct);
            }
            else
            {
                mapping = new GpTimeMastersMapping
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = scope.CompanyId,
                    LegalEntityId = legalEntity.Id,
                    ProfileId = profileInternalId,
                    MappingJson = json,
                    Status = string.IsNullOrWhiteSpace(dto.Status) ? "Draft" : dto.Status.Trim(),
                    EffectiveFrom = dto.EffectiveFrom,
                    EffectiveTo = dto.EffectiveTo,
                    CreatedDate = DateTime.UtcNow,
                    CreatedBy = scope.UserId,
                };
                db.GpTimeMastersMappings.Add(mapping);
                await db.SaveChangesAsync(ct);
                await WriteActivityAsync(
                    mapping.Id,
                    "Created",
                    $"Time Masters mapping created for {legalEntity.Code}. {ConsumptionNote}",
                    ct);
            }
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(mapping.PublicId, ct);
    }

    IQueryable<GpTimeMastersMapping> QueryMappings() =>
        GlobalPayrollTenantQuery.ForSessionLegalEntity(
            GlobalPayrollTenantQuery.TimeMastersMappings(db, scope),
            currentUser,
            m => m.LegalEntityId);

    async Task<GpTimeMastersMapping> LoadAsync(Guid id, CancellationToken ct)
    {
        var mapping = await QueryMappings()
            .Include(m => m.LegalEntity)
            .Include(m => m.Profile)
            .Include(m => m.Activities)
            .FirstOrDefaultAsync(m => m.PublicId == id, ct)
            ?? throw new KeyNotFoundException("Time Masters mapping not found.");

        GlobalPayrollTenantQuery.EnsureSameCompany(mapping.CompanyId, scope, "time masters mapping");
        LegalEntityScope.EnsureAuthorized(currentUser, mapping.CompanyId, mapping.LegalEntityId);
        return mapping;
    }

    async Task WriteActivityAsync(long mappingId, string action, string summary, CancellationToken ct)
    {
        db.GpTimeMastersMappingActivities.Add(new GpTimeMastersMappingActivity
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            MappingId = mappingId,
            Action = action,
            Summary = summary.Length > 500 ? summary[..500] : summary,
            ActorUserId = scope.UserId,
            CreatedDate = DateTime.UtcNow,
        });
        await Task.CompletedTask;
    }

    static TimeMastersFieldMapDto CreateDefaultMap() => new();

    static void ValidateMap(TimeMastersFieldMapDto map)
    {
        var values = new[]
        {
            map.WorkingDays, map.PresentDays, map.PaidLeave, map.UnpaidLeave,
            map.PayableDays, map.LopDays, map.OvertimeHours, map.HolidayHours,
        };

        for (var i = 0; i < values.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(values[i]))
                throw new InvalidOperationException($"Mapping for '{PayrollVariables[i]}' is required.");
            if (values[i].Trim().Length > 80)
                throw new InvalidOperationException($"Mapping for '{PayrollVariables[i]}' is too long.");
        }
    }

    static GlobalPayrollTimeMastersMappingDto MapDto(GpTimeMastersMapping mapping)
    {
        var fieldMap = ParseMap(mapping.MappingJson);
        var activities = mapping.Activities
            .OrderByDescending(a => a.CreatedDate)
            .Take(50)
            .Select(a => new GlobalPayrollTimeMastersMappingActivityDto(
                a.PublicId, a.Action, a.Summary, a.CreatedDate, a.ActorUserId))
            .ToList();

        return new GlobalPayrollTimeMastersMappingDto(
            mapping.PublicId,
            mapping.LegalEntity.PublicId,
            mapping.LegalEntity.Name,
            mapping.Profile?.PublicId,
            fieldMap,
            mapping.Status,
            mapping.EffectiveFrom,
            mapping.EffectiveTo,
            mapping.CreatedDate,
            mapping.ModifiedDate ?? mapping.CreatedDate,
            ConsumptionNote,
            activities);
    }

    static TimeMastersFieldMapDto ParseMap(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return CreateDefaultMap();
        try
        {
            return JsonSerializer.Deserialize<TimeMastersFieldMapDto>(json, JsonOptions) ?? CreateDefaultMap();
        }
        catch (JsonException)
        {
            return CreateDefaultMap();
        }
    }
}
