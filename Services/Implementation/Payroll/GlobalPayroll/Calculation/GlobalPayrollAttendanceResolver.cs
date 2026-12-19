#nullable enable
using System.Text.Json;
using Hrms.DBContext;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation;

public interface IGlobalPayrollAttendanceResolver
{
    /// <summary>
    /// Loads Time Masters mapping for the LE and projects the attendance snapshot into
    /// payroll variables. Does NOT recalculate attendance.
    /// </summary>
    Task<IReadOnlyDictionary<string, decimal>> ResolveAsync(
        long legalEntityId,
        long? configurationProfileId,
        GlobalPayrollAttendanceSnapshotDto? snapshot,
        CancellationToken ct);

    IReadOnlyDictionary<string, decimal> ProjectSnapshot(
        GlobalPayrollAttendanceSnapshotDto? snapshot,
        IReadOnlyDictionary<string, string>? fieldToVariableMap);
}

public sealed class GlobalPayrollAttendanceResolver(
    HrmsDbContext db,
    ICurrentUserCompanyScope scope) : IGlobalPayrollAttendanceResolver
{
    static readonly Dictionary<string, string> DefaultMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["WorkingDays"] = "Attendance.WorkingDays",
        ["PresentDays"] = "Attendance.PresentDays",
        ["PaidLeave"] = "Attendance.PaidLeave",
        ["UnpaidLeave"] = "Attendance.UnpaidLeave",
        ["PayableDays"] = "Attendance.PayableDays",
        ["LopDays"] = "Attendance.LopDays",
        ["OvertimeHours"] = "Attendance.OvertimeHours",
        ["HolidayHours"] = "Attendance.HolidayHours",
    };

    public async Task<IReadOnlyDictionary<string, decimal>> ResolveAsync(
        long legalEntityId,
        long? configurationProfileId,
        GlobalPayrollAttendanceSnapshotDto? snapshot,
        CancellationToken ct)
    {
        if (snapshot is null)
            throw new InvalidOperationException(
                "Approved Time Masters attendance snapshot is required for this employee. "
                + "Global Payroll does not invent working/present days (no 26/30 defaults).");

        var mapping = await GlobalPayrollTenantQuery.TimeMastersMappings(db, scope)
            .AsNoTracking()
            .Where(m => m.LegalEntityId == legalEntityId
                && (configurationProfileId == null
                    || m.ProfileId == null
                    || m.ProfileId == configurationProfileId))
            .OrderByDescending(m => m.ProfileId == configurationProfileId)
            .ThenByDescending(m => m.ModifiedDate ?? m.CreatedDate)
            .FirstOrDefaultAsync(ct);

        IReadOnlyDictionary<string, string>? map = null;
        if (mapping is not null && !string.IsNullOrWhiteSpace(mapping.MappingJson))
        {
            try
            {
                var parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(
                    mapping.MappingJson,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (parsed is { Count: > 0 })
                    map = parsed;
            }
            catch (JsonException)
            {
                // Fall back to defaults.
            }
        }

        return ProjectSnapshot(snapshot, map);
    }

    public IReadOnlyDictionary<string, decimal> ProjectSnapshot(
        GlobalPayrollAttendanceSnapshotDto? snapshot,
        IReadOnlyDictionary<string, string>? fieldToVariableMap)
    {
        var map = fieldToVariableMap ?? DefaultMap;
        var result = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);

        void Put(string field, decimal? value)
        {
            if (value is null) return;
            var variable = map.TryGetValue(field, out var mapped) && !string.IsNullOrWhiteSpace(mapped)
                ? mapped.Trim()
                : DefaultMap.GetValueOrDefault(field, $"Attendance.{field}");
            result[variable] = value.Value;
            // Also keep canonical Attendance.* keys for formulas.
            if (!variable.StartsWith("Attendance.", StringComparison.OrdinalIgnoreCase)
                && DefaultMap.TryGetValue(field, out var canonical))
            {
                result[canonical] = value.Value;
            }
        }

        // Missing snapshot → empty projection (never invent 26/30 day placeholders).
        if (snapshot is null)
            return result;

        Put("WorkingDays", snapshot.WorkingDays);
        Put("PresentDays", snapshot.PresentDays);
        Put("PaidLeave", snapshot.PaidLeave);
        Put("UnpaidLeave", snapshot.UnpaidLeave);
        Put("PayableDays", snapshot.PayableDays);
        Put("LopDays", snapshot.LopDays);
        Put("OvertimeHours", snapshot.OvertimeHours);
        Put("HolidayHours", snapshot.HolidayHours);

        if (snapshot.ExtraVariables is not null)
        {
            foreach (var kv in snapshot.ExtraVariables)
                result[kv.Key] = kv.Value;
        }

        return result;
    }
}
