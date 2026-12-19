#nullable enable
using Hrms.Access;
using Hrms.Constant;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Ems;
using Hrms.Options;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Hrms.Services.Implementation.Ems;

public sealed class EmsEmployeeAccessService(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    CurrentEmployeeResolver employees,
    IEmsMasterClient emsMaster,
    IEmsAgentIngestService agentIngest,
    IActivityLogger activityLogger,
    IOptions<EmsMasterOptions> options,
    IOptions<EmsAgentOptions> agentOptions) : IEmsEmployeeAccessService
{
    public const int EffectiveScreenshotIntervalSeconds = 300;

    public const int EffectiveScreenshotsPerInterval = 5;
    const int OnlineHeartbeatMinutes = 5;

    readonly EmsMasterOptions _options = options.Value;
    readonly EmsAgentOptions _agentOptions = agentOptions.Value;

    public async Task<EmsEmployeeAccessStatsDto> GetStatsAsync(CancellationToken cancellationToken)
    {
        EnsureManageAccess();
        var companyId = RequireCompanyId();
        var rows = await BuildRowsAsync(companyId, cancellationToken);
        return BuildStats(rows, await IsGlobalEnabledAsync(companyId, cancellationToken));
    }

    public async Task<EmsEmployeeAccessListResultDto> GetListAsync(
        string? search,
        long? departmentId,
        string? emsAccess,
        string? agentStatus,
        string? sortBy,
        bool sortDesc,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        EnsureManageAccess();
        var companyId = RequireCompanyId();
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var rows = await BuildRowsAsync(companyId, cancellationToken);
        var globalEnabled = await IsGlobalEnabledAsync(companyId, cancellationToken);
        var stats = BuildStats(rows, globalEnabled);

        IEnumerable<EmsEmployeeAccessListItemDto> query = rows;
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(row =>
                row.EmployeeCode.Contains(term, StringComparison.OrdinalIgnoreCase)
                || row.FullName.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        if (departmentId is > 0)
            query = query.Where(row => row.DepartmentId == departmentId);

        if (!string.IsNullOrWhiteSpace(emsAccess))
        {
            var access = emsAccess.Trim();
            if (access.Equals("enabled", StringComparison.OrdinalIgnoreCase))
                query = query.Where(row => row.EmsAccessEnabled);
            else if (access.Equals("disabled", StringComparison.OrdinalIgnoreCase))
                query = query.Where(row => !row.EmsAccessEnabled);
        }

        if (!string.IsNullOrWhiteSpace(agentStatus))
        {
            var status = agentStatus.Trim();
            query = query.Where(row => row.AgentStatus.Equals(status, StringComparison.OrdinalIgnoreCase));
        }

        query = (sortBy?.Trim().ToLowerInvariant()) switch
        {
            "code" => sortDesc ? query.OrderByDescending(r => r.EmployeeCode) : query.OrderBy(r => r.EmployeeCode),
            "department" => sortDesc ? query.OrderByDescending(r => r.Department) : query.OrderBy(r => r.Department),
            "agentstatus" => sortDesc ? query.OrderByDescending(r => r.AgentStatus) : query.OrderBy(r => r.AgentStatus),
            "heartbeat" => sortDesc
                ? query.OrderByDescending(r => r.LastHeartbeatUtc)
                : query.OrderBy(r => r.LastHeartbeatUtc),
            "access" => sortDesc
                ? query.OrderByDescending(r => r.EmsAccessEnabled)
                : query.OrderBy(r => r.EmsAccessEnabled),
            _ => sortDesc
                ? query.OrderByDescending(r => r.FullName)
                : query.OrderBy(r => r.FullName),
        };

        var filtered = query.ToList();
        var pageItems = filtered.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return new EmsEmployeeAccessListResultDto(pageItems, filtered.Count, page, pageSize, stats);
    }

    public async Task<EmsEmployeeAccessDetailDto> GetDetailAsync(Guid employeePublicId, CancellationToken cancellationToken)
    {
        EnsureManageAccess();
        var companyId = RequireCompanyId();
        var employee = await RequireCompanyEmployeeAsync(employeePublicId, companyId, cancellationToken);
        await EnsureCanManageEmployeeAsync(employee, cancellationToken);
        var rows = await BuildRowsAsync(companyId, cancellationToken);
        var summary = rows.FirstOrDefault(row => row.EmployeePublicId == employee.PublicId)
            ?? throw new KeyNotFoundException("Employee was not found in the access roster.");

        var devices = await LoadDevicesForEmpCodeAsync(employee.EmployeeCode, cancellationToken);
        var accessRow = await db.EmsEmployeeAccessRows.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(
                row => row.CompanyId == companyId && row.EmployeeId == employee.Id && !row.IsDeleted,
                cancellationToken);

        var timeline = BuildTimeline(summary, accessRow, devices);
        return new EmsEmployeeAccessDetailDto(
            summary,
            devices,
            timeline,
            EffectiveScreenshotIntervalSeconds,
            "Agent screenshot interval is applied by EMS Master (300 seconds / 5 minutes).");
    }

    public Task EnableAsync(Guid employeePublicId, CancellationToken cancellationToken) =>
        SetIndividualAccessAsync(employeePublicId, enabled: true, cancellationToken);

    public Task DisableAsync(Guid employeePublicId, CancellationToken cancellationToken) =>
        SetIndividualAccessAsync(employeePublicId, enabled: false, cancellationToken);

    public async Task<EmsEmployeeAccessBulkResultDto> BulkEnableAsync(
        IReadOnlyList<Guid> employeePublicIds,
        CancellationToken cancellationToken) =>
        await BulkSetAsync(employeePublicIds, enabled: true, cancellationToken);

    public async Task<EmsEmployeeAccessBulkResultDto> BulkDisableAsync(
        IReadOnlyList<Guid> employeePublicIds,
        CancellationToken cancellationToken) =>
        await BulkSetAsync(employeePublicIds, enabled: false, cancellationToken);

    public async Task SetGlobalEnabledAsync(bool enabled, CancellationToken cancellationToken)
    {
        EnsureCompanyWideManageAccess();
        var companyId = RequireCompanyId();
        var policy = await EnsurePolicyAsync(companyId, cancellationToken);
        policy.Enabled = enabled;
        policy.ModifiedDate = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await activityLogger.LogAsync(
            "EMS",
            enabled ? "GlobalAccessEnabled" : "GlobalAccessDisabled",
            description: $"companyId={companyId}",
            cancellationToken: cancellationToken);
    }

    public async Task<IReadOnlyList<EmsDepartmentAccessRowDto>> GetDepartmentsAsync(CancellationToken cancellationToken)
    {
        EnsureCompanyWideManageAccess();
        var companyId = RequireCompanyId();
        var departments = await db.Departments.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted)
            .OrderBy(row => row.Name)
            .Select(row => new { row.Id, row.Name })
            .ToListAsync(cancellationToken);

        var deptAccess = await db.EmsDepartmentAccessRows.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted)
            .ToDictionaryAsync(row => row.DepartmentId, cancellationToken);

        var employees = await db.Employees.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted && row.IsActive
                && row.EmploymentStatus == "Active" && row.DepartmentId != null)
            .GroupBy(row => row.DepartmentId!.Value)
            .Select(group => new { DepartmentId = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);
        var counts = employees.ToDictionary(row => row.DepartmentId, row => row.Count);

        return departments.Select(dept => new EmsDepartmentAccessRowDto(
            dept.Id,
            dept.Name,
            deptAccess.TryGetValue(dept.Id, out var access) && access.IsEnabled,
            counts.GetValueOrDefault(dept.Id))).ToList();
    }

    public async Task<EmsDepartmentAccessPreviewDto> PreviewDepartmentAsync(
        long departmentId,
        bool enabled,
        CancellationToken cancellationToken)
    {
        EnsureCompanyWideManageAccess();
        var companyId = RequireCompanyId();
        var department = await db.Departments.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == departmentId && row.CompanyId == companyId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Department was not found for this company.");

        var rows = await BuildRowsAsync(companyId, cancellationToken);
        var affected = rows
            .Where(row => row.DepartmentId == departmentId)
            .Where(row => row.IsActive && string.Equals(row.EmploymentStatus, "Active", StringComparison.OrdinalIgnoreCase))
            .Where(row =>
            {
                // Individual overrides remain after department change; preview only non-overridden inherit rows + those already matching.
                // Show all eligible in department for confirmation clarity.
                return true;
            })
            .ToList();

        var willEnable = enabled ? affected.Count(row => !row.EmsAccessEnabled || row.AccessSource != "Individual") : 0;
        var willDisable = !enabled ? affected.Count(row => row.EmsAccessEnabled && row.AccessSource != "Individual") : 0;

        return new EmsDepartmentAccessPreviewDto(
            department.Id,
            department.Name,
            enabled,
            affected.Count,
            willEnable,
            willDisable,
            affected.Take(50).ToList());
    }

    public async Task ConfigureDepartmentAsync(long departmentId, bool enabled, CancellationToken cancellationToken)
    {
        EnsureCompanyWideManageAccess();
        var companyId = RequireCompanyId();
        var department = await db.Departments.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == departmentId && row.CompanyId == companyId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Department was not found for this company.");

        var row = await db.EmsDepartmentAccessRows.IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.CompanyId == companyId && item.DepartmentId == departmentId && !item.IsDeleted, cancellationToken);
        if (row is null)
        {
            row = new EmsDepartmentAccess
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                DepartmentId = departmentId,
                IsEnabled = enabled,
                ModifiedByUserId = currentUser.UserId,
                CreatedDate = DateTime.UtcNow,
            };
            db.EmsDepartmentAccessRows.Add(row);
        }
        else
        {
            row.IsEnabled = enabled;
            row.ModifiedByUserId = currentUser.UserId;
            row.ModifiedDate = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(cancellationToken);
        await activityLogger.LogAsync(
            "EMS",
            enabled ? "DepartmentAccessEnabled" : "DepartmentAccessDisabled",
            description: $"departmentId={departmentId}; name={department.Name}",
            entityName: "Department",
            cancellationToken: cancellationToken);
    }

    public async Task<EmsEmployeeAccessTicketResultDto> GenerateTicketAsync(
        Guid employeePublicId,
        int? ttlMinutes,
        CancellationToken cancellationToken)
    {
        EnsureManageAccess();

        var companyId = RequireCompanyId();
        var employee = await RequireCompanyEmployeeAsync(employeePublicId, companyId, cancellationToken);
        await EnsureCanManageEmployeeAsync(employee, cancellationToken);

        var evaluation = await EvaluateAccessAsync(
            companyId,
            employee.Id,
            employee.DepartmentId,
            employee.EmploymentStatus,
            employee.IsActive,
            cancellationToken);
        if (!evaluation.Allowed)
            throw new EmsBridgeAccessException(evaluation.Reason);

        await db.Entry(employee).Reference(row => row.Department).LoadAsync(cancellationToken);
        await db.Entry(employee).Reference(row => row.Designation).LoadAsync(cancellationToken);

        var fullName = $"{employee.FirstName} {employee.LastName}".Trim();
        var ttl = ttlMinutes is > 0 and <= 1440 ? ttlMinutes.Value : 60;
        var empCode = employee.EmployeeCode;

        // Always mint in HRMS DB (CompanyId + EmployeeId). EMS Master is optional and must not block enrollment.
        string plainTicket;
        DateTime expiresAtUtc;
        try
        {
            (plainTicket, expiresAtUtc) = await agentIngest.MintLocalTicketAsync(
                companyId,
                employee.Id,
                employee.EmployeeCode,
                fullName,
                employee.Department?.Name,
                employee.Designation?.Name,
                location: null,
                ttl,
                currentUser.UserId,
                cancellationToken);
        }
        catch (Exception ex)
        {
            throw new EmsBridgeAccessException(
                $"Could not create enrollment ticket in HRMS: {ex.Message}. Restart the API so ems.EnrollmentTicket schema patch can apply.");
        }

        if (_options.Enabled)
        {
            try
            {
                await emsMaster.MintEnrollmentTicketAsync(
                    employee.EmployeeCode,
                    fullName,
                    employee.Department?.Name,
                    employee.Designation?.Name,
                    location: null,
                    ttl,
                    cancellationToken);
            }
            catch
            {
                // EMS Master DB may be missing EnrollmentTickets — ignore; agent should use HRMS BaseUrl.
            }
        }

        var access = await EnsureEmployeeAccessRowAsync(companyId, employee.Id, cancellationToken);
        access.LastTicketPrefix = TruncatePrefix(plainTicket);
        access.LastTicketExpiresAtUtc = expiresAtUtc;
        access.LastTicketGeneratedAtUtc = DateTime.UtcNow;
        access.LastTicketGeneratedByUserId = currentUser.UserId;
        access.ModifiedByUserId = currentUser.UserId;
        access.ModifiedDate = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        await activityLogger.LogAsync(
            "EMS",
            "EnrollmentTicketGenerated",
            description: $"employeeCode={employee.EmployeeCode}; expiresAtUtc={expiresAtUtc:O}; prefix={access.LastTicketPrefix}; mode={_agentOptions.IngestMode}",
            entityName: "Employee",
            entityPublicId: employee.PublicId,
            cancellationToken: cancellationToken);

        return new EmsEmployeeAccessTicketResultDto(
            employee.PublicId,
            empCode,
            plainTicket,
            !string.IsNullOrWhiteSpace(plainTicket),
            expiresAtUtc,
            "Generated");
    }

    public async Task<(bool Allowed, string Reason, string AccessSource)> EvaluateAccessAsync(
        long companyId,
        long employeeId,
        long? departmentId,
        string employmentStatus,
        bool isActive,
        CancellationToken cancellationToken)
    {
        if (!await IsGlobalEnabledAsync(companyId, cancellationToken))
            return (false, "Global EMS access is disabled for this company.", "Global");

        if (!isActive || !string.Equals(employmentStatus, "Active", StringComparison.OrdinalIgnoreCase))
            return (false, "Inactive or terminated employees cannot enroll in EMS.", "Employment");

        var individual = await db.EmsEmployeeAccessRows.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(
                row => row.CompanyId == companyId && row.EmployeeId == employeeId && !row.IsDeleted,
                cancellationToken);

        if (individual is not null)
        {
            if (individual.AccessMode == EmsEmployeeAccess.AccessDisabled)
                return (false, "EMS access is explicitly disabled for this employee.", "Individual");
            if (individual.AccessMode == EmsEmployeeAccess.AccessEnabled)
                return (true, "Enabled", "Individual");
        }

        if (departmentId is > 0)
        {
            var dept = await db.EmsDepartmentAccessRows.IgnoreQueryFilters().AsNoTracking()
                .FirstOrDefaultAsync(
                    row => row.CompanyId == companyId && row.DepartmentId == departmentId.Value && !row.IsDeleted,
                    cancellationToken);
            if (dept is not null)
            {
                return dept.IsEnabled
                    ? (true, "Enabled", "Department")
                    : (false, "EMS access is disabled for this department.", "Department");
            }
        }

        return (false, "EMS access has not been granted for this employee.", "None");
    }

    async Task SetIndividualAccessAsync(Guid employeePublicId, bool enabled, CancellationToken cancellationToken)
    {
        EnsureManageAccess();
        var companyId = RequireCompanyId();
        var employee = await RequireCompanyEmployeeAsync(employeePublicId, companyId, cancellationToken);
        await EnsureCanManageEmployeeAsync(employee, cancellationToken);
        if (enabled && (!employee.IsActive || !string.Equals(employee.EmploymentStatus, "Active", StringComparison.OrdinalIgnoreCase)))
            throw new EmsBridgeAccessException("Inactive or terminated employees cannot be enabled for EMS.");

        var access = await EnsureEmployeeAccessRowAsync(companyId, employee.Id, cancellationToken);
        access.AccessMode = enabled ? EmsEmployeeAccess.AccessEnabled : EmsEmployeeAccess.AccessDisabled;
        access.ModifiedByUserId = currentUser.UserId;
        access.ModifiedDate = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        await activityLogger.LogAsync(
            "EMS",
            enabled ? "EmployeeAccessEnabled" : "EmployeeAccessDisabled",
            description: $"employeeCode={employee.EmployeeCode}; mode={access.AccessMode}",
            entityName: "Employee",
            entityPublicId: employee.PublicId,
            cancellationToken: cancellationToken);
    }

    async Task<EmsEmployeeAccessBulkResultDto> BulkSetAsync(
        IReadOnlyList<Guid> employeePublicIds,
        bool enabled,
        CancellationToken cancellationToken)
    {
        EnsureManageAccess();
        var ids = employeePublicIds.Where(id => id != Guid.Empty).Distinct().Take(500).ToList();
        var succeeded = 0;
        var skipped = 0;
        var messages = new List<string>();

        foreach (var id in ids)
        {
            try
            {
                await SetIndividualAccessAsync(id, enabled, cancellationToken);
                succeeded++;
            }
            catch (Exception ex) when (ex is EmsBridgeAccessException or KeyNotFoundException)
            {
                skipped++;
                messages.Add($"{id}: {ex.Message}");
            }
        }

        await activityLogger.LogAsync(
            "EMS",
            enabled ? "EmployeeAccessBulkEnabled" : "EmployeeAccessBulkDisabled",
            description: $"requested={ids.Count}; succeeded={succeeded}; skipped={skipped}",
            cancellationToken: cancellationToken);

        return new EmsEmployeeAccessBulkResultDto(ids.Count, succeeded, skipped, messages);
    }

    async Task<List<EmsEmployeeAccessListItemDto>> BuildRowsAsync(long companyId, CancellationToken cancellationToken)
    {
        var scopeIds = await ResolveVisibleEmployeeIdsAsync(companyId, cancellationToken);

        var employeesQuery = db.Employees.IgnoreQueryFilters().AsNoTracking()
            .Include(row => row.Department)
            .Include(row => row.Designation)
            .Where(row => row.CompanyId == companyId && !row.IsDeleted);

        if (scopeIds is not null)
            employeesQuery = employeesQuery.Where(row => scopeIds.Contains(row.Id));

        var employees = await employeesQuery
            .OrderBy(row => row.FirstName).ThenBy(row => row.LastName)
            .ToListAsync(cancellationToken);

        var accessRows = await db.EmsEmployeeAccessRows.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted)
            .ToDictionaryAsync(row => row.EmployeeId, cancellationToken);

        var deptAccess = await db.EmsDepartmentAccessRows.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted)
            .ToDictionaryAsync(row => row.DepartmentId, cancellationToken);

        var mappings = await db.EmsEmployeeMappings.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.IsActive && !row.IsDeleted)
            .ToDictionaryAsync(row => row.EmployeeId, cancellationToken);

        var globalEnabled = await IsGlobalEnabledAsync(companyId, cancellationToken);
        var fleetByCode = await LoadFleetByEmpCodeAsync(cancellationToken);

        var result = new List<EmsEmployeeAccessListItemDto>(employees.Count);
        foreach (var employee in employees)
        {
            accessRows.TryGetValue(employee.Id, out var access);
            EmsDepartmentAccess? department = null;
            if (employee.DepartmentId is long deptId)
                deptAccess.TryGetValue(deptId, out department);

            var (enabled, source) = ResolveAccess(globalEnabled, employee, access, department);
            mappings.TryGetValue(employee.Id, out var mapping);
            fleetByCode.TryGetValue(employee.EmployeeCode.Trim().ToUpperInvariant(), out var devices);
            devices ??= [];

            var ticketStatus = ResolveTicketStatus(access, devices.Count > 0);
            var agentStatus = ResolveAgentStatus(enabled, ticketStatus, devices);
            var latestHeartbeat = devices
                .Where(d => d.LastHeartbeatUtc.HasValue)
                .Select(d => d.LastHeartbeatUtc!.Value)
                .DefaultIfEmpty()
                .Max();
            DateTime? lastHeartbeat = latestHeartbeat == default ? null : latestHeartbeat;

            result.Add(new EmsEmployeeAccessListItemDto(
                employee.PublicId,
                employee.EmployeeCode,
                $"{employee.FirstName} {employee.LastName}".Trim(),
                employee.Department?.Name,
                employee.DepartmentId,
                employee.Designation?.Name,
                employee.EmploymentStatus,
                employee.IsActive,
                enabled,
                source,
                agentStatus,
                ticketStatus,
                access?.LastTicketExpiresAtUtc,
                devices.Count(d => d.IsAuthorized || d.Online || d.DeviceId > 0),
                lastHeartbeat,
                lastHeartbeat,
                mapping?.EmsEmployeeId,
                mapping is not null));
        }

        return result;
    }

    static (bool Enabled, string Source) ResolveAccess(
        bool globalEnabled,
        Employee employee,
        EmsEmployeeAccess? access,
        EmsDepartmentAccess? department)
    {
        if (!globalEnabled)
            return (false, "Global");
        if (!employee.IsActive || !string.Equals(employee.EmploymentStatus, "Active", StringComparison.OrdinalIgnoreCase))
            return (false, "Employment");
        if (access is not null)
        {
            if (access.AccessMode == EmsEmployeeAccess.AccessDisabled)
                return (false, "Individual");
            if (access.AccessMode == EmsEmployeeAccess.AccessEnabled)
                return (true, "Individual");
        }

        if (department is not null)
            return (department.IsEnabled, "Department");

        return (false, "None");
    }

    static string ResolveTicketStatus(EmsEmployeeAccess? access, bool hasDevice)
    {
        if (hasDevice)
            return "Redeemed";
        if (access?.LastTicketGeneratedAtUtc is null)
            return "NotGenerated";
        if (access.LastTicketExpiresAtUtc is DateTime expires && expires <= DateTime.UtcNow)
            return "Expired";
        return "Generated";
    }

    static string ResolveAgentStatus(bool accessEnabled, string ticketStatus, IReadOnlyList<EmsEmployeeAccessDeviceDto> devices)
    {
        if (!accessEnabled)
            return "NotEnabled";

        var authorized = devices.Where(d => d.IsAuthorized).ToList();
        var revokedOnly = devices.Count > 0 && authorized.Count == 0;
        if (revokedOnly)
            return "Revoked";

        if (authorized.Count == 0)
        {
            return ticketStatus is "Generated" or "Expired"
                ? "EnrollmentPending"
                : "AwaitingInstallation";
        }

        if (authorized.Any(d => d.Online))
            return "Active";

        return authorized.Any(d => d.LastHeartbeatUtc.HasValue) ? "Inactive" : "Registered";
    }

    static IReadOnlyList<EmsEmployeeAccessTimelineStepDto> BuildTimeline(
        EmsEmployeeAccessListItemDto summary,
        EmsEmployeeAccess? access,
        IReadOnlyList<EmsEmployeeAccessDeviceDto> devices)
    {
        var accessDone = summary.EmsAccessEnabled;
        var ticketDone = access?.LastTicketGeneratedAtUtc is not null || summary.TicketStatus is "Redeemed" or "Generated" or "Expired";
        var installed = devices.Count > 0;
        var heartbeat = devices.Any(d => d.LastHeartbeatUtc.HasValue);
        DateTime? firstRegistered = devices
            .Where(d => d.FirstRegisteredUtc.HasValue)
            .Select(d => d.FirstRegisteredUtc!.Value)
            .OrderBy(d => d)
            .Cast<DateTime?>()
            .FirstOrDefault();

        return
        [
            new("access", "EMS access enabled", accessDone,
                accessDone ? $"Access source: {summary.AccessSource}" : "Access has not been granted.",
                access?.ModifiedDate ?? access?.CreatedDate),
            new("ticket", "Enrollment ticket generated", ticketDone,
                ticketDone
                    ? $"Status: {summary.TicketStatus}; expires {summary.TicketExpiresAtUtc?.ToString("u") ?? "—"}"
                    : "No ticket generated yet.",
                access?.LastTicketGeneratedAtUtc),
            new("install", "Agent installation", installed,
                installed
                    ? $"{devices.Count} device(s) registered."
                    : "Waiting for agent installation and device registration.",
                firstRegistered),
            new("heartbeat", "First heartbeat", heartbeat,
                heartbeat
                    ? $"Last heartbeat {summary.LastHeartbeatUtc?.ToString("u") ?? "—"}"
                    : "Will update once the agent starts reporting.",
                summary.LastHeartbeatUtc),
        ];
    }

    async Task<Dictionary<string, List<EmsEmployeeAccessDeviceDto>>> LoadFleetByEmpCodeAsync(CancellationToken cancellationToken)
    {
        var map = new Dictionary<string, List<EmsEmployeeAccessDeviceDto>>(StringComparer.OrdinalIgnoreCase);

        // Native HRMS devices (Dual/Native ingest) — source of truth for local agent enroll.
        var companyId = currentUser.CompanyId;
        if (companyId is long cid)
        {
            var native = await (
                from device in db.EmsDevices.IgnoreQueryFilters().AsNoTracking()
                join emp in db.Employees.IgnoreQueryFilters().AsNoTracking() on device.EmployeeId equals emp.Id
                where device.CompanyId == cid
                      && !device.IsDeleted
                      && device.IsActive
                      && emp.CompanyId == cid
                      && !emp.IsDeleted
                select new { emp.EmployeeCode, Device = device }
            ).ToListAsync(cancellationToken);

            foreach (var row in native)
            {
                if (string.IsNullOrWhiteSpace(row.EmployeeCode))
                    continue;
                var key = row.EmployeeCode.Trim().ToUpperInvariant();
                if (!map.TryGetValue(key, out var list))
                {
                    list = [];
                    map[key] = list;
                }

                list.Add(ToNativeDeviceDto(row.Device));
            }
        }

        if (!_options.Enabled)
            return map;

        try
        {
            var fleet = await emsMaster.GetFleetHealthAsync(cancellationToken);
            foreach (var device in fleet.Devices ?? [])
            {
                if (string.IsNullOrWhiteSpace(device.EmpCode))
                    continue;
                var key = device.EmpCode.Trim().ToUpperInvariant();
                if (!map.TryGetValue(key, out var list))
                {
                    list = [];
                    map[key] = list;
                }

                // Prefer native row when the same machine is already present.
                if (list.Any(d => string.Equals(d.MachineName, device.MachineName, StringComparison.OrdinalIgnoreCase)))
                    continue;

                list.Add(ToDeviceDto(device));
            }
        }
        catch (EmsMasterHttpException)
        {
            // Stats/list still work from HRMS access tables when fleet is unreachable.
        }
        catch (HttpRequestException)
        {
            // Defense in depth if client does not wrap connection failures.
        }
        catch (TaskCanceledException)
        {
            // Timeout talking to EMS Master — return HRMS-only access rows.
        }

        return map;
    }

    static EmsEmployeeAccessDeviceDto ToNativeDeviceDto(EmsDevice device)
    {
        var online = device.LastHeartbeatUtc is DateTime hb
            && hb >= DateTime.UtcNow.AddMinutes(-OnlineHeartbeatMinutes);
        return new EmsEmployeeAccessDeviceDto(
            EmsAgentProfileHelper.ToAgentDeviceId(device.Id),
            device.MachineName,
            device.OsVersion,
            device.AgentVersion,
            online,
            device.IsAuthorized,
            device.FirstRegisteredUtc,
            device.LastHeartbeatUtc);
    }

    async Task<IReadOnlyList<EmsEmployeeAccessDeviceDto>> LoadDevicesForEmpCodeAsync(
        string empCode,
        CancellationToken cancellationToken)
    {
        var map = await LoadFleetByEmpCodeAsync(cancellationToken);
        return map.TryGetValue(empCode.Trim().ToUpperInvariant(), out var list) ? list : [];
    }

    static EmsEmployeeAccessDeviceDto ToDeviceDto(EmsMasterFleetDevice device)
    {
        var online = device.Online
            || (device.LastHeartbeatUtc is DateTime hb
                && hb >= DateTime.UtcNow.AddMinutes(-OnlineHeartbeatMinutes));
        return new EmsEmployeeAccessDeviceDto(
            device.DeviceId,
            device.MachineName,
            device.OsVersion,
            device.AgentVersion,
            online,
            device.IsAuthorized,
            device.FirstRegisteredUtc,
            device.LastHeartbeatUtc);
    }

    static EmsEmployeeAccessStatsDto BuildStats(IReadOnlyList<EmsEmployeeAccessListItemDto> rows, bool globalEnabled)
    {
        var eligible = rows.Count(row =>
            row.IsActive && string.Equals(row.EmploymentStatus, "Active", StringComparison.OrdinalIgnoreCase));
        var enabled = rows.Count(row => row.EmsAccessEnabled);
        var registered = rows.Count(row => row.RegisteredDeviceCount > 0);
        var active = rows.Count(row => row.AgentStatus.Equals("Active", StringComparison.OrdinalIgnoreCase));
        var pending = rows.Count(row =>
            row.EmsAccessEnabled
            && row.AgentStatus is "AwaitingInstallation" or "EnrollmentPending");
        var disabled = rows.Count(row =>
            row.IsActive
            && string.Equals(row.EmploymentStatus, "Active", StringComparison.OrdinalIgnoreCase)
            && !row.EmsAccessEnabled);

        return new EmsEmployeeAccessStatsDto(
            eligible,
            enabled,
            registered,
            active,
            pending,
            disabled,
            globalEnabled,
            EffectiveScreenshotIntervalSeconds);
    }

    async Task<bool> IsGlobalEnabledAsync(long companyId, CancellationToken cancellationToken)
    {
        var policy = await db.EmsPolicies.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(row => row.CompanyId == companyId && !row.IsDeleted, cancellationToken);
        return policy?.Enabled ?? true;
    }

    async Task<EmsPolicy> EnsurePolicyAsync(long companyId, CancellationToken cancellationToken)
    {
        var policy = await db.EmsPolicies.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.CompanyId == companyId && !row.IsDeleted, cancellationToken);
        if (policy is not null)
            return policy;

        policy = new EmsPolicy
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            Enabled = true,
            SelfView = true,
            BlurScreenshots = true,
            RetentionDays = 30,
            IdleThresholdSeconds = 300,
            ScreenshotIntervalSeconds = EffectiveScreenshotIntervalSeconds,
            ScreenshotsPerInterval = 5,
            WorkdayStartMinutes = 540,
            WorkdayEndMinutes = 1080,
            NoticeText = "Company-owned devices may record application usage and periodic screenshots during work hours.",
            EnrollmentKey = Guid.NewGuid().ToString("N"),
            CreatedDate = DateTime.UtcNow,
        };
        db.EmsPolicies.Add(policy);
        await db.SaveChangesAsync(cancellationToken);
        return policy;
    }

    async Task<EmsEmployeeAccess> EnsureEmployeeAccessRowAsync(long companyId, long employeeId, CancellationToken cancellationToken)
    {
        var row = await db.EmsEmployeeAccessRows.IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.CompanyId == companyId && item.EmployeeId == employeeId && !item.IsDeleted, cancellationToken);
        if (row is not null)
            return row;

        row = new EmsEmployeeAccess
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            EmployeeId = employeeId,
            AccessMode = EmsEmployeeAccess.AccessInherit,
            CreatedDate = DateTime.UtcNow,
            ModifiedByUserId = currentUser.UserId,
        };
        db.EmsEmployeeAccessRows.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return row;
    }

    async Task<Employee> RequireCompanyEmployeeAsync(Guid publicId, long companyId, CancellationToken cancellationToken)
    {
        var employee = await db.Employees.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.PublicId == publicId && row.CompanyId == companyId && !row.IsDeleted, cancellationToken);
        return employee ?? throw new KeyNotFoundException("Employee was not found in your company.");
    }

    static string? TruncatePrefix(string? ticket)
    {
        if (string.IsNullOrWhiteSpace(ticket))
            return null;
        var value = ticket.Trim();
        return value.Length <= 12 ? value : value[..12];
    }

    long RequireCompanyId() =>
        currentUser.CompanyId ?? throw new InvalidOperationException("Company context is required.");

    void EnsureBridgeEnabled()
    {
        if (!_options.Enabled)
            throw new EmsBridgeDisabledException();
    }

    bool HasPermission(string code) =>
        currentUser.IsSystemAdmin
        || currentUser.Permissions.Contains(code, StringComparer.OrdinalIgnoreCase);

    bool IsHrRole() =>
        currentUser.Roles.Any(role =>
            AccessRules.PeopleSettingsNavRoles.Contains(role, StringComparer.OrdinalIgnoreCase));

    bool IsTeamLeadRole() =>
        AccessRules.HasTeamManagementRole(currentUser.Roles);

    bool CanManageCompanyWide() =>
        currentUser.IsSystemAdmin
        || HasPermission(Permissions.Ems.Configure)
        || HasPermission(Permissions.Ems.ManageDevices)
        || HasPermission(Permissions.Ems.ViewOrganization)
        || IsHrRole();

    void EnsureManageAccess()
    {
        if (CanManageCompanyWide() || IsTeamLeadRole())
            return;
        throw new EmsBridgeAccessException("You do not have permission to manage EMS employee access.");
    }

    void EnsureCompanyWideManageAccess()
    {
        if (CanManageCompanyWide())
            return;
        throw new EmsBridgeAccessException("Only HR or Super Admin can change company-wide EMS access settings.");
    }

    /// <summary>
    /// null = company-wide (Super Admin / HR).
    /// Non-null = Team Lead / Manager roster (direct + secondary reportees, including self).
    /// </summary>
    async Task<HashSet<long>?> ResolveVisibleEmployeeIdsAsync(long companyId, CancellationToken cancellationToken)
    {
        if (CanManageCompanyWide())
            return null;

        if (!IsTeamLeadRole())
            return [];

        var self = await employees.TryAsync(cancellationToken);
        if (self is null || self.CompanyId != companyId)
            return [];

        var ids = await db.Employees.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.CompanyId == companyId
                && !row.IsDeleted
                && (row.Id == self.Id
                    || row.ReportingManagerId == self.Id
                    || row.SecondaryManagerId == self.Id))
            .Select(row => row.Id)
            .ToListAsync(cancellationToken);

        return ids.ToHashSet();
    }

    async Task EnsureCanManageEmployeeAsync(Employee target, CancellationToken cancellationToken)
    {
        if (CanManageCompanyWide())
            return;

        var visible = await ResolveVisibleEmployeeIdsAsync(target.CompanyId, cancellationToken);
        if (visible is not null && visible.Contains(target.Id))
            return;

        throw new EmsBridgeAccessException("You can only manage EMS access for your team members.");
    }
}
