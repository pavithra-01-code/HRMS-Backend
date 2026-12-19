using System.Globalization;
using System.Text.Json;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Platform.Auth;
using Hrms.Services.Implementation.Attendance;
using Hrms.Services.Implementation.SystemDesk;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Biometric;

public sealed class BiometricIngestService(
    HrmsDbContext db,
    IIntegrationConfigResolver resolver,
    IntegrationConfigResolver configCrypto) : IBiometricIngestService
{
    static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public async Task<long?> ResolveVendorCompanyIdAsync(CancellationToken cancellationToken)
    {
        var fallback = await resolver.GetBiometricAsync(null, cancellationToken);
        if (fallback.VendorCompanyId is Guid publicId && publicId != Guid.Empty)
        {
            var id = await ResolveCompanyByPublicIdAsync(publicId, cancellationToken);
            if (id is not null) return id;
        }

        var configs = await db.Integrations.AsNoTracking()
            .Where(row => !row.IsDeleted && row.IsActive && row.IntegrationType == IntegrationCatalog.Attendance)
            .Select(row => row.ConfigEncrypted)
            .ToListAsync(cancellationToken);
        foreach (var encrypted in configs)
        {
            var json = configCrypto.UnprotectConfig(encrypted);
            if (string.IsNullOrWhiteSpace(json)) continue;
            IntegrationConfigResolver.BiometricStoredConfig? stored;
            try
            {
                stored = JsonSerializer.Deserialize<IntegrationConfigResolver.BiometricStoredConfig>(json, JsonOptions);
            }
            catch
            {
                continue;
            }

            if (stored?.VendorCompanyId is Guid vendorId && vendorId != Guid.Empty)
            {
                var id = await ResolveCompanyByPublicIdAsync(vendorId, cancellationToken);
                if (id is not null) return id;
            }
        }

        // Fallback: company that already has biometric maps (typical single-tenant UAT).
        return await db.BiometricUserMaps.AsNoTracking()
            .Where(row => !row.IsDeleted)
            .GroupBy(row => row.CompanyId)
            .OrderByDescending(group => group.Count())
            .Select(group => (long?)group.Key)
            .FirstOrDefaultAsync(cancellationToken);
    }

    async Task<long?> ResolveCompanyByPublicIdAsync(Guid publicId, CancellationToken cancellationToken) =>
        await db.Companies.AsNoTracking()
            .Where(row => row.PublicId == publicId && row.IsActive)
            .Select(row => (long?)row.Id)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<BiometricBulkResultDto> IngestBulkAsync(
        IReadOnlyList<BiometricPunchRequest> requests,
        BiometricDeviceAuthContext? device,
        long companyId,
        string source,
        CancellationToken cancellationToken)
    {
        var results = new List<BiometricPunchResultDto>(requests.Count);
        var processed = 0;
        var failed = 0;
        foreach (var request in requests)
        {
            var result = await IngestAsync(request, device, companyId, source, cancellationToken);
            results.Add(result);
            if (result.Status == "Processed") processed++;
            else failed++;
        }

        return new BiometricBulkResultDto(
            requests.Count,
            processed,
            failed,
            failed == 0 ? $"{processed} punches stored." : $"{processed} processed, {failed} failed.",
            results);
    }

    public async Task<BiometricPunchResultDto> IngestAsync(
        BiometricPunchRequest request,
        BiometricDeviceAuthContext? device,
        long companyId,
        string source,
        CancellationToken cancellationToken)
    {
        var deviceCode = device?.DeviceCode ?? request.DeviceId;
        if (string.IsNullOrWhiteSpace(request.EmployeeCode))
            return Fail(request, deviceCode, "Employee code is required.");

        var punchType = request.PunchType.Equals("OUT", StringComparison.OrdinalIgnoreCase) ? "OUT" : "IN";
        var employee = await ResolveEmployeeAsync(request.EmployeeCode.Trim(), companyId, cancellationToken);
        if (employee is null)
            return Fail(request, deviceCode,
                $"No biometric user mapping for '{request.EmployeeCode}'. Use EmployeeCode or BiometricUserId that exists in att.BiometricUserMap.");

        var options = await resolver.GetBiometricAsync(companyId, cancellationToken);
        var timeZoneId = device?.TimeZoneId
            ?? await db.Companies.AsNoTracking()
                .Where(row => row.Id == companyId)
                .Select(row => row.TimeZoneId)
                .FirstOrDefaultAsync(cancellationToken)
            ?? options.DefaultTimeZoneId;

        DateTime punchUtc;
        try
        {
            punchUtc = ToUtc(request.PunchTime, timeZoneId);
        }
        catch (Exception ex)
        {
            return Fail(request, deviceCode, ex.Message);
        }

        var window = Math.Clamp(options.DuplicateWindowSeconds, 0, 300);
        if (window > 0)
        {
            var from = punchUtc.AddSeconds(-window);
            var to = punchUtc.AddSeconds(window);
            var duplicate = await db.AttendanceRawPunches.AsNoTracking().AnyAsync(
                row => row.CompanyId == companyId
                    && row.EmployeeId == employee.Id
                    && row.PunchType == punchType
                    && !row.IsDeleted
                    && row.PunchTime >= from
                    && row.PunchTime <= to,
                cancellationToken);
            if (duplicate)
                return new BiometricPunchResultDto(
                    employee.EmployeeCode,
                    deviceCode,
                    punchType,
                    request.PunchTimeRaw ?? punchUtc.ToString("o"),
                    "Duplicate",
                    $"Ignored duplicate within {window}s.");
        }

        var punch = new AttendanceRawPunch
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            EmployeeId = employee.Id,
            AttendanceDate = DateOnly.FromDateTime(AttendanceLocalCalendar.ToCompanyLocal(punchUtc, timeZoneId)),
            PunchTime = punchUtc,
            PunchType = punchType,
            Source = string.IsNullOrWhiteSpace(source) ? "Vendor Biometric" : source,
            ProcessStatus = "Received",
            CreatedDate = DateTime.UtcNow
        };
        db.AttendanceRawPunches.Add(punch);

        var queueItem = new VendorPunchQueueItem
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            EmployeeCode = employee.EmployeeCode.Length <= 40 ? employee.EmployeeCode : employee.EmployeeCode[..40],
            PunchTime = punchUtc,
            PunchType = punchType,
            Status = "Received",
            CreatedDate = DateTime.UtcNow
        };
        db.VendorPunchQueue.Add(queueItem);

        try
        {
            await AttendancePunchApplicator.ApplyAsync(db, employee, punch, timeZoneId, cancellationToken);
            queueItem.Status = "Processed";
            queueItem.ProcessedDate = DateTime.UtcNow;

            if (device is not null)
            {
                var tracked = await db.BiometricDevices.FirstOrDefaultAsync(row => row.Id == device.DeviceId, cancellationToken);
                if (tracked is not null)
                {
                    tracked.LastSeenAt = DateTime.UtcNow;
                    tracked.LastSyncAt = DateTime.UtcNow;
                    tracked.ModifiedDate = DateTime.UtcNow;
                }
            }

            await db.SaveChangesAsync(cancellationToken);
            return new BiometricPunchResultDto(
                employee.EmployeeCode,
                deviceCode,
                punchType,
                request.PunchTimeRaw ?? punchUtc.ToString("o"),
                "Processed",
                "Punch applied.");
        }
        catch (Exception ex)
        {
            punch.ProcessStatus = "Failed";
            punch.ProcessMessage = Truncate(ex.Message, 500);
            queueItem.Status = "Failed";
            queueItem.Error = Truncate(ex.Message, 400);
            queueItem.ProcessedDate = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            return Fail(request, deviceCode, ex.Message, employee.EmployeeCode);
        }
    }

    async Task<Employee?> ResolveEmployeeAsync(string key, long companyId, CancellationToken cancellationToken)
    {
        var variants = Variants(key).ToList();
        var map = await db.BiometricUserMaps.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted && variants.Contains(row.BiometricUserId))
            .Select(row => new { row.EmployeeId })
            .FirstOrDefaultAsync(cancellationToken);
        if (map is not null)
            return await db.Employees.FirstOrDefaultAsync(
                row => row.Id == map.EmployeeId && row.CompanyId == companyId && !row.IsDeleted && row.IsActive,
                cancellationToken);

        return await db.Employees.FirstOrDefaultAsync(
            row => row.CompanyId == companyId
                && !row.IsDeleted
                && row.IsActive
                && variants.Contains(row.EmployeeCode),
            cancellationToken);
    }

    static IEnumerable<string> Variants(string key)
    {
        var trimmed = key.Trim();
        yield return trimmed;
        if (trimmed.Contains('_')) yield return trimmed.Replace('_', '-');
        if (trimmed.Contains('-')) yield return trimmed.Replace('-', '_');
    }

    static DateTime ToUtc(DateTime punchTime, string? timeZoneId)
    {
        if (punchTime.Kind == DateTimeKind.Utc) return punchTime;
        if (punchTime.Kind == DateTimeKind.Local) return punchTime.ToUniversalTime();
        var tz = ResolveTimeZone(timeZoneId);
        return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(punchTime, DateTimeKind.Unspecified), tz);
    }

    static TimeZoneInfo ResolveTimeZone(string? timeZoneId)
    {
        var id = string.IsNullOrWhiteSpace(timeZoneId) ? AttendanceLocalCalendar.DefaultTimeZoneId : timeZoneId.Trim();
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(AttendanceLocalCalendar.DefaultTimeZoneId); }
            catch { return TimeZoneInfo.Utc; }
        }
    }

    static BiometricPunchResultDto Fail(
        BiometricPunchRequest request,
        string? deviceCode,
        string message,
        string? employeeCode = null) =>
        new(
            employeeCode ?? request.EmployeeCode,
            deviceCode,
            request.PunchType,
            request.PunchTimeRaw ?? (request.PunchTime == default
                ? null
                : request.PunchTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)),
            "Rejected",
            message);

    static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..max];
}
