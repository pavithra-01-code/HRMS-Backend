using System.Diagnostics;
using System.Text.Json;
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

public sealed class EmsBridgeService(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    CurrentEmployeeResolver employees,
    IEmsMasterClient emsMaster,
    IEmsEmployeeAccessService employeeAccess,
    IEmsAgentIngestService agentIngest,
    IActivityLogger activityLogger,
    IOptions<EmsMasterOptions> options,
    IOptions<EmsAgentOptions> agentOptions) : IEmsBridgeService
{
    static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    readonly EmsMasterOptions _options = options.Value;
    readonly EmsAgentOptions _agentOptions = agentOptions.Value;

    public async Task<EmsBridgeDashboardDto> GetDashboardAsync(DateOnly date, CancellationToken cancellationToken)
    {
        EnsureViewDashboard();

        var nativeEnabled = _agentOptions.IsNativeEnabled;
        if (!_options.Enabled && !nativeEnabled)
        {
            return EmptyDashboard(
                date,
                integrationEnabled: false,
                message: "EMS integration is disabled. Enable EmsMaster or set EmsAgent:IngestMode to Dual/Native.");
        }

        var companyId = RequireCompanyId();

        if (_options.Enabled
            && !string.IsNullOrWhiteSpace(_options.BaseUrl)
            && !string.IsNullOrWhiteSpace(_options.AdminApiKey))
        {
            try
            {
                var summary = await emsMaster.GetTrackerSummaryAsync(date, cancellationToken);
                var fleet = await emsMaster.GetFleetHealthAsync(cancellationToken);
                var trackerRows = await emsMaster.GetTrackerEmployeesAsync(date, department: null, cancellationToken);
                await SyncMappingsFromTrackerAsync(trackerRows, companyId, cancellationToken);

                var productivity = await BuildProductivityBreakdownAsync(date, cancellationToken);
                var activeByHour = await BuildActiveByHourAsync(date, trackerRows, cancellationToken);

                var pendingEnrollment = fleet.Devices?.Count(d => !d.IsAuthorized || string.IsNullOrWhiteSpace(d.EmpCode))
                    ?? Math.Max(0, fleet.Total - summary.ActiveTrackedEmployees);

                var kpis = new EmsBridgeDashboardKpisDto(
                    summary.TotalEmployees,
                    summary.ActiveTrackedEmployees,
                    fleet.Online,
                    fleet.Total,
                    summary.SystemUptimePct,
                    summary.UserActivePct,
                    summary.LowActivityCount,
                    pendingEnrollment,
                    summary.TotalTimeSpentFormatted,
                    summary.TotalMachineActiveFormatted,
                    summary.TotalUserActiveFormatted);

                var fleetSummary = new EmsBridgeFleetSummaryDto(
                    fleet.GeneratedUtc,
                    fleet.Total,
                    fleet.Online,
                    fleet.Offline);

                return new EmsBridgeDashboardDto(
                    summary.Date ?? date.ToString("yyyy-MM-dd"),
                    kpis,
                    fleetSummary,
                    productivity,
                    activeByHour,
                    IntegrationEnabled: true);
            }
            catch (EmsMasterHttpException) when (nativeEnabled)
            {
                return await BuildNativeDashboardAsync(date, companyId, cancellationToken);
            }
            catch (HttpRequestException) when (nativeEnabled)
            {
                return await BuildNativeDashboardAsync(date, companyId, cancellationToken);
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested && nativeEnabled)
            {
                return await BuildNativeDashboardAsync(date, companyId, cancellationToken);
            }
            catch (EmsMasterHttpException ex)
            {
                return EmptyDashboard(
                    date,
                    integrationEnabled: true,
                    message: $"EMS Master is unreachable or returned an error: {ex.Message}");
            }
            catch (HttpRequestException ex)
            {
                return EmptyDashboard(
                    date,
                    integrationEnabled: true,
                    message: $"EMS Master connection failed: {ex.Message}");
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return EmptyDashboard(
                    date,
                    integrationEnabled: true,
                    message: "EMS Master request timed out. Check BaseUrl and network connectivity.");
            }
        }

        if (nativeEnabled)
            return await BuildNativeDashboardAsync(date, companyId, cancellationToken);

        return EmptyDashboard(
            date,
            integrationEnabled: false,
            message: "EMS Master is enabled but BaseUrl or AdminApiKey is missing.");
    }

    static EmsBridgeDashboardDto EmptyDashboard(DateOnly date, bool integrationEnabled, string message) =>
        new(
            date.ToString("yyyy-MM-dd"),
            new EmsBridgeDashboardKpisDto(0, 0, 0, 0, 0, 0, 0, 0, null, null, null),
            new EmsBridgeFleetSummaryDto(DateTime.UtcNow, 0, 0, 0),
            [],
            [],
            integrationEnabled,
            message);

    public async Task<IReadOnlyList<EmsBridgeEmployeeRowDto>> GetEmployeesAsync(
        DateOnly date,
        string? department,
        string? search,
        CancellationToken cancellationToken)
    {
        EnsureEnabled();
        EnsureEmployeesListAccess();
        var companyId = RequireCompanyId();

        IReadOnlyList<EmsMasterTrackerEmployeeRow> trackerRows = [];
        try
        {
            trackerRows = await emsMaster.GetTrackerEmployeesAsync(date, department, cancellationToken);
            await SyncMappingsFromTrackerAsync(trackerRows, companyId, cancellationToken);
        }
        catch (EmsMasterHttpException) when (_agentOptions.IsNativeEnabled)
        {
            return await GetEmployeesFromNativeAsync(date, department, search, cancellationToken);
        }
        catch (HttpRequestException) when (_agentOptions.IsNativeEnabled)
        {
            return await GetEmployeesFromNativeAsync(date, department, search, cancellationToken);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested && _agentOptions.IsNativeEnabled)
        {
            return await GetEmployeesFromNativeAsync(date, department, search, cancellationToken);
        }

        if (trackerRows.Count == 0 && _agentOptions.IsNativeEnabled)
            return await GetEmployeesFromNativeAsync(date, department, search, cancellationToken);

        var codes = trackerRows
            .Select(row => row.EmpCode)
            .Where(code => !string.IsNullOrWhiteSpace(code))
            .Select(code => code!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var hrmsByCode = codes.Count == 0
            ? new Dictionary<string, Employee>(StringComparer.OrdinalIgnoreCase)
            : await db.Employees.IgnoreQueryFilters().AsNoTracking()
                .Where(row => row.CompanyId == companyId && !row.IsDeleted && codes.Contains(row.EmployeeCode))
                .ToDictionaryAsync(row => row.EmployeeCode, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var mappings = await db.EmsEmployeeMappings.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.IsActive && !row.IsDeleted)
            .ToDictionaryAsync(row => row.EmsEmployeeId, cancellationToken);

        var result = new List<EmsBridgeEmployeeRowDto>();
        foreach (var row in trackerRows)
        {
            Guid? publicId = null;
            if (!string.IsNullOrWhiteSpace(row.EmpCode)
                && hrmsByCode.TryGetValue(row.EmpCode.Trim(), out var employee))
                publicId = employee.PublicId;
            else if (mappings.TryGetValue(row.EmployeeId, out var mapping))
                publicId = await db.Employees.IgnoreQueryFilters().AsNoTracking()
                    .Where(e => e.Id == mapping.EmployeeId && !e.IsDeleted)
                    .Select(e => (Guid?)e.PublicId)
                    .FirstOrDefaultAsync(cancellationToken);

            var dto = new EmsBridgeEmployeeRowDto(
                publicId ?? Guid.Empty,
                row.EmployeeId,
                row.EmpCode,
                row.FullName,
                row.Department,
                row.Designation,
                row.MachineName,
                row.LocalIp,
                row.CheckIn,
                row.CheckOut,
                row.TotalDurationSeconds,
                row.TotalTimeSpent,
                row.SystemProductivityPct,
                row.UserActiveProductivityPct,
                row.Status);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var needle = search.Trim();
                if (!Contains(dto.FullName, needle)
                    && !Contains(dto.EmpCode, needle)
                    && !Contains(dto.Department, needle))
                    continue;
            }

            if (publicId is null || publicId == Guid.Empty)
            {
                if (CanViewOrganization())
                    result.Add(dto);
                continue;
            }

            if (await CanViewEmployeePublicIdAsync(publicId.Value, cancellationToken))
                result.Add(dto with { PublicId = publicId.Value });
        }

        return result;
    }

    public async Task<object?> GetEmployeeActivityAsync(Guid employeePublicId, DateOnly date, CancellationToken cancellationToken)
    {
        EnsureEnabled();
        var mapping = await ResolveMappingForViewAsync(employeePublicId, cancellationToken);
        return await emsMaster.GetEmployeeDetailAsync(mapping.EmsEmployeeId, date, cancellationToken);
    }

    public async Task<object?> GetEmployeeApplicationsAsync(Guid employeePublicId, DateOnly date, CancellationToken cancellationToken)
    {
        EnsureEnabled();
        var mapping = await ResolveMappingForViewAsync(employeePublicId, cancellationToken);
        return await emsMaster.GetEmployeeApplicationsAsync(mapping.EmsEmployeeId, date, cancellationToken);
    }

    public async Task<object?> GetEmployeeWebsitesAsync(Guid employeePublicId, DateOnly date, CancellationToken cancellationToken)
    {
        EnsureEnabled();
        var mapping = await ResolveMappingForViewAsync(employeePublicId, cancellationToken);
        return await emsMaster.GetEmployeeUrlsAsync(mapping.EmsEmployeeId, date, cancellationToken);
    }

    public async Task<EmsBridgeUsagePayloadDto> GetUsageAsync(
        DateOnly startDate,
        DateOnly endDate,
        string? department,
        string? search,
        string? category,
        string? device,
        CancellationToken cancellationToken)
    {
        EnsureEnabled();
        EnsureEmployeesListAccess();
        if (endDate < startDate)
            endDate = startDate;

        // Dual/Native agents write into HRMS ems.ActivityMetric — read usage from there.
        if (_agentOptions.IsNativeEnabled)
            return await BuildNativeUsageAsync(startDate, endDate, department, search, category, device, cancellationToken);

        // Load mapped employees by department only; application/website search is applied to usage rows below.
        var employees = await GetEmployeesAsync(endDate, department, search: null, cancellationToken);
        var allowedByCode = employees
            .Where(row => !string.IsNullOrWhiteSpace(row.EmpCode) && row.PublicId != Guid.Empty)
            .GroupBy(row => row.EmpCode!.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        var allowedEmsIds = employees
            .Where(row => row.EmsEmployeeId is > 0)
            .Select(row => row.EmsEmployeeId!.Value)
            .ToHashSet();

        var query = new Dictionary<string, string?>
        {
            ["startDate"] = startDate.ToString("yyyy-MM-dd"),
            ["endDate"] = endDate.ToString("yyyy-MM-dd"),
            ["format"] = "json",
        };
        if (!string.IsNullOrWhiteSpace(department))
            query["department"] = department.Trim();
        if (!string.IsNullOrWhiteSpace(category))
            query["category"] = category.Trim();

        List<EmsMasterAppsReportRow> appRows;
        List<EmsMasterUrlsReportRow> urlRows;
        try
        {
            var appsPayload = await emsMaster.GetReportAsync("apps", query, cancellationToken);
            appRows = JsonSerializer.Deserialize<List<EmsMasterAppsReportRow>>(appsPayload.Body, JsonOptions) ?? [];
            var urlsPayload = await emsMaster.GetReportAsync("urls", query, cancellationToken);
            urlRows = JsonSerializer.Deserialize<List<EmsMasterUrlsReportRow>>(urlsPayload.Body, JsonOptions) ?? [];
        }
        catch (EmsMasterHttpException)
        {
            appRows = [];
            urlRows = [];
        }

        bool MatchesEmployee(string? empCode, int emsEmployeeId) =>
            (!string.IsNullOrWhiteSpace(empCode) && allowedByCode.ContainsKey(empCode.Trim()))
            || (emsEmployeeId > 0 && allowedEmsIds.Contains(emsEmployeeId));

        bool MatchesSearch(params string?[] values)
        {
            if (string.IsNullOrWhiteSpace(search))
                return true;
            var needle = search.Trim();
            return values.Any(value => Contains(value, needle));
        }

        bool MatchesDevice(string? deviceName) =>
            string.IsNullOrWhiteSpace(device)
            || Contains(deviceName, device.Trim());

        bool MatchesCategory(string? value) =>
            string.IsNullOrWhiteSpace(category)
            || string.Equals(value?.Trim(), category.Trim(), StringComparison.OrdinalIgnoreCase)
            || ClassifyCategory(value).Equals(ClassifyCategory(category), StringComparison.OrdinalIgnoreCase);

        var applications = appRows
            .Where(row => MatchesEmployee(row.EmployeeId, row.EmsEmployeeId))
            .Where(row => MatchesCategory(row.Category))
            .Where(row => MatchesDevice(row.DeviceName))
            .Where(row => MatchesSearch(row.Application, row.ProcessName, row.EmployeeId, $"{row.FirstName} {row.LastName}".Trim()))
            .GroupBy(row => new
            {
                EmpCode = (row.EmployeeId ?? string.Empty).Trim().ToUpperInvariant(),
                Application = (string.IsNullOrWhiteSpace(row.Application) ? (row.ProcessName ?? "Unknown") : row.Application)
                    .Trim()
                    .ToUpperInvariant(),
                Category = (string.IsNullOrWhiteSpace(row.Category) ? "Neutral" : row.Category).Trim().ToUpperInvariant(),
            })
            .Select(group =>
            {
                allowedByCode.TryGetValue(group.Key.EmpCode, out var employee);
                var sample = group.First();
                var displayApp = string.IsNullOrWhiteSpace(sample.Application) ? (sample.ProcessName ?? "Unknown") : sample.Application.Trim();
                var displayCategory = string.IsNullOrWhiteSpace(sample.Category) ? "Neutral" : sample.Category.Trim();
                var seconds = group.Sum(row => row.TotalSeconds > 0 ? row.TotalSeconds : row.TotalTimeWorkedMinutes * 60L);
                var first = group.Select(row => row.FirstActive).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
                var last = group.Select(row => row.LastActive).LastOrDefault(value => !string.IsNullOrWhiteSpace(value));
                var deviceName = group
                    .Select(row => row.DeviceName)
                    .Where(value => !string.IsNullOrWhiteSpace(value))
                    .GroupBy(value => value!, StringComparer.OrdinalIgnoreCase)
                    .OrderByDescending(item => item.Count())
                    .Select(item => item.Key)
                    .FirstOrDefault();
                var fullName = employee?.FullName
                    ?? $"{sample.FirstName} {sample.LastName}".Trim();
                return new EmsBridgeUsageApplicationRowDto(
                    employee?.PublicId,
                    employee?.EmpCode ?? sample.EmployeeId,
                    string.IsNullOrWhiteSpace(fullName) ? null : fullName,
                    employee?.Department ?? sample.Department,
                    displayApp,
                    group.Select(row => row.ProcessName).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)),
                    displayCategory,
                    deviceName,
                    seconds,
                    first,
                    last,
                    group.Sum(row => row.SampleCount > 0 ? row.SampleCount : 1));
            })
            .OrderByDescending(row => row.TotalSeconds)
            .ThenBy(row => row.Application, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var websites = urlRows
            .Where(row => MatchesEmployee(row.EmployeeId, row.EmsEmployeeId))
            .Where(row => MatchesCategory(row.Category))
            .Where(row => MatchesDevice(row.DeviceName))
            .Where(row => MatchesSearch(row.Domain, row.EmployeeId, $"{row.FirstName} {row.LastName}".Trim()))
            .GroupBy(row => new
            {
                EmpCode = (row.EmployeeId ?? string.Empty).Trim().ToUpperInvariant(),
                Domain = (string.IsNullOrWhiteSpace(row.Domain) ? "direct" : row.Domain).Trim().ToUpperInvariant(),
                Category = (string.IsNullOrWhiteSpace(row.Category) ? "Neutral" : row.Category).Trim().ToUpperInvariant(),
            })
            .Select(group =>
            {
                allowedByCode.TryGetValue(group.Key.EmpCode, out var employee);
                var sample = group.First();
                var displayDomain = string.IsNullOrWhiteSpace(sample.Domain) ? "direct" : sample.Domain.Trim();
                var displayCategory = string.IsNullOrWhiteSpace(sample.Category) ? "Neutral" : sample.Category.Trim();
                var seconds = group.Sum(row => row.TotalSeconds > 0 ? row.TotalSeconds : row.TotalTimeWorkedMinutes * 60L);
                var first = group.Select(row => row.FirstVisited).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
                var last = group.Select(row => row.LastVisited).LastOrDefault(value => !string.IsNullOrWhiteSpace(value));
                var deviceName = group
                    .Select(row => row.DeviceName)
                    .Where(value => !string.IsNullOrWhiteSpace(value))
                    .GroupBy(value => value!, StringComparer.OrdinalIgnoreCase)
                    .OrderByDescending(item => item.Count())
                    .Select(item => item.Key)
                    .FirstOrDefault();
                var fullName = employee?.FullName
                    ?? $"{sample.FirstName} {sample.LastName}".Trim();
                return new EmsBridgeUsageWebsiteRowDto(
                    employee?.PublicId,
                    employee?.EmpCode ?? sample.EmployeeId,
                    string.IsNullOrWhiteSpace(fullName) ? null : fullName,
                    employee?.Department ?? sample.Department,
                    displayDomain,
                    displayCategory,
                    deviceName,
                    seconds,
                    group.Sum(row => row.VisitCount > 0 ? row.VisitCount : 1),
                    first,
                    last);
            })
            .OrderByDescending(row => row.TotalSeconds)
            .ThenBy(row => row.Domain, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var productiveAppSeconds = applications
            .Where(row => ClassifyCategory(row.Category) == "productive")
            .Sum(row => row.TotalSeconds);

        var summary = new EmsBridgeUsageSummaryDto(
            applications.Select(row => row.Application).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            applications.Sum(row => row.TotalSeconds),
            productiveAppSeconds,
            websites.Select(row => row.Domain).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            websites.Sum(row => row.TotalSeconds));

        return new EmsBridgeUsagePayloadDto(
            startDate.ToString("yyyy-MM-dd"),
            endDate.ToString("yyyy-MM-dd"),
            summary,
            applications,
            websites);
    }

    public async Task<EmsBridgeAnalyticsPayloadDto> GetAnalyticsAsync(
        string tab,
        DateOnly startDate,
        DateOnly endDate,
        string? department,
        Guid? employeePublicId,
        string? device,
        string? search,
        CancellationToken cancellationToken)
    {
        EnsureEnabled();
        EnsureViewReports();
        var analyticsFeature = (tab ?? "").Trim().ToLowerInvariant() is "application" or "applications" or "app" or "apps"
            or "website" or "websites" or "url" or "urls"
            ? EmsVisibilityGrant.FeatureAppUsage
            : EmsVisibilityGrant.FeatureReports;
        await EnsureFeatureVisibilityAsync(analyticsFeature, cancellationToken);
        if (endDate < startDate)
            endDate = startDate;

        var normalizedTab = (tab ?? "productivity").Trim().ToLowerInvariant();
        if (normalizedTab is "application" or "applications" or "app" or "apps")
            normalizedTab = "apps";
        else if (normalizedTab is "website" or "websites" or "url" or "urls")
            normalizedTab = "websites";
        else if (normalizedTab is "attendance" or "activity" or "time-activity")
            normalizedTab = "activity";
        else if (normalizedTab is "device" or "devices")
            normalizedTab = "devices";
        else
            normalizedTab = "productivity";

        var empty = new EmsBridgeAnalyticsPayloadDto(
            normalizedTab,
            startDate.ToString("yyyy-MM-dd"),
            endDate.ToString("yyyy-MM-dd"),
            null,
            [],
            [],
            [],
            [],
            null,
            [],
            [],
            [],
            null,
            []);

        var employees = await GetEmployeesAsync(endDate, department, search: null, cancellationToken);
        if (employeePublicId is Guid selected && selected != Guid.Empty)
            employees = employees.Where(row => row.PublicId == selected).ToList();

        var allowedByCode = employees
            .Where(row => !string.IsNullOrWhiteSpace(row.EmpCode) && row.PublicId != Guid.Empty)
            .GroupBy(row => row.EmpCode!.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

        bool MatchesSearch(params string?[] values)
        {
            if (string.IsNullOrWhiteSpace(search))
                return true;
            var needle = search.Trim();
            return values.Any(value => Contains(value, needle));
        }

        bool MatchesDevice(string? deviceName) =>
            string.IsNullOrWhiteSpace(device) || Contains(deviceName, device.Trim());

        if (normalizedTab is "apps" or "websites")
        {
            var usage = await GetUsageAsync(startDate, endDate, department, search, category: null, device, cancellationToken);
            var apps = usage.Applications
                .Where(row => employeePublicId is not Guid selectedEmp
                    || selectedEmp == Guid.Empty
                    || row.EmployeePublicId == selectedEmp)
                .ToList();
            var sites = usage.Websites
                .Where(row => employeePublicId is not Guid selectedEmp
                    || selectedEmp == Guid.Empty
                    || row.EmployeePublicId == selectedEmp)
                .ToList();
            return empty with
            {
                UsageSummary = usage.Summary with
                {
                    TotalApplications = apps.Select(row => row.Application).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                    TotalApplicationSeconds = apps.Sum(row => row.TotalSeconds),
                    ProductiveApplicationSeconds = apps
                        .Where(row => ClassifyCategory(row.Category) == "productive")
                        .Sum(row => row.TotalSeconds),
                    TotalWebsites = sites.Select(row => row.Domain).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                    TotalWebsiteSeconds = sites.Sum(row => row.TotalSeconds),
                },
                Applications = apps,
                Websites = sites,
            };
        }

        if (normalizedTab == "devices")
        {
            var fleet = await GetDevicesAsync(cancellationToken);
            var devices = (fleet.Devices ?? [])
                .Where(row =>
                {
                    if (!string.IsNullOrWhiteSpace(row.EmpCode) && !allowedByCode.ContainsKey(row.EmpCode))
                        return false;
                    if (!string.IsNullOrWhiteSpace(department)
                        && allowedByCode.TryGetValue(row.EmpCode ?? string.Empty, out var mapped)
                        && !string.Equals(mapped.Department, department, StringComparison.OrdinalIgnoreCase))
                        return false;
                    if (employeePublicId is Guid emp && emp != Guid.Empty)
                    {
                        if (string.IsNullOrWhiteSpace(row.EmpCode) || !allowedByCode.TryGetValue(row.EmpCode, out var person))
                            return false;
                        if (person.PublicId != emp)
                            return false;
                    }
                    if (!string.IsNullOrWhiteSpace(device) && !Contains(row.MachineName, device.Trim()))
                        return false;
                    return MatchesSearch(row.MachineName, row.EmpCode, row.FullName, row.AgentVersion);
                })
                .OrderByDescending(row => row.Online)
                .ThenBy(row => row.MachineName)
                .ToList();

            var revoked = devices.Count(row => !row.IsAuthorized);
            return empty with
            {
                DeviceSummary = new EmsBridgeAnalyticsDeviceSummaryDto(
                    devices.Count,
                    devices.Count(row => row.Online && row.IsAuthorized),
                    devices.Count(row => !row.Online && row.IsAuthorized),
                    revoked),
                Devices = devices,
            };
        }

        if (normalizedTab == "activity")
        {
            List<EmsMasterAttendanceReportRow> rows;
            try
            {
                var payload = await emsMaster.GetReportAsync(
                    "attendance",
                    new Dictionary<string, string?>
                    {
                        ["startDate"] = startDate.ToString("yyyy-MM-dd"),
                        ["endDate"] = endDate.ToString("yyyy-MM-dd"),
                        ["format"] = "json",
                        ["department"] = string.IsNullOrWhiteSpace(department) ? null : department.Trim(),
                    },
                    cancellationToken);
                rows = JsonSerializer.Deserialize<List<EmsMasterAttendanceReportRow>>(payload.Body, JsonOptions) ?? [];
            }
            catch (EmsMasterHttpException)
            {
                rows = [];
            }

            var activity = rows
                .Where(row =>
                    (!string.IsNullOrWhiteSpace(row.EmployeeId) && allowedByCode.ContainsKey(row.EmployeeId.Trim()))
                    || (row.EmsEmployeeId > 0 && employees.Any(e => e.EmsEmployeeId == row.EmsEmployeeId)))
                .Where(row => MatchesDevice(row.DeviceName))
                .Where(row => MatchesSearch(row.EmployeeId, $"{row.FirstName} {row.LastName}".Trim(), row.Department))
                .GroupBy(row => new
                {
                    EmpCode = (row.EmployeeId ?? string.Empty).Trim().ToUpperInvariant(),
                    Date = row.ActivityDate ?? string.Empty,
                })
                .Select(group =>
                {
                    allowedByCode.TryGetValue(group.Key.EmpCode, out var employee);
                    var sample = group.First();
                    var active = group.Sum(row => row.TotalUserActiveSeconds);
                    var idle = group.Sum(row => row.IdleSeconds);
                    var total = group.Sum(row => row.TotalSystemUpSeconds > 0
                        ? row.TotalSystemUpSeconds
                        : row.TotalUserActiveSeconds + row.IdleSeconds);
                    var first = group.Select(row => row.CheckinDateTime).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
                    var last = group.Select(row => row.CheckoutDateTime).LastOrDefault(value => !string.IsNullOrWhiteSpace(value));
                    var fullName = employee?.FullName ?? $"{sample.FirstName} {sample.LastName}".Trim();
                    return new EmsBridgeAnalyticsActivityRowDto(
                        employee?.PublicId,
                        employee?.EmpCode ?? sample.EmployeeId,
                        string.IsNullOrWhiteSpace(fullName) ? null : fullName,
                        employee?.Department ?? sample.Department,
                        group.Select(row => row.DeviceName).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)),
                        sample.ActivityDate,
                        active,
                        idle,
                        total,
                        first,
                        last,
                        total > 0 ? Math.Round((decimal)active * 100m / total, 1) : 0m);
                })
                .OrderByDescending(row => row.ActivityDate)
                .ThenBy(row => row.FullName)
                .ToList();

            var trackedSeconds = activity.Sum(row => row.TotalSeconds);
            return empty with
            {
                ProductivityKpis = new EmsBridgeAnalyticsKpiDto(
                    0,
                    0,
                    0,
                    trackedSeconds,
                    activity.Select(row => row.EmpCode).Where(code => !string.IsNullOrWhiteSpace(code)).Distinct(StringComparer.OrdinalIgnoreCase).Count()),
                Activity = activity,
            };
        }

        // Productivity tab — derive from apps categories for mapped employees.
        List<EmsMasterAppsReportRow> appRows;
        try
        {
            var appsPayload = await emsMaster.GetReportAsync(
                "apps",
                new Dictionary<string, string?>
                {
                    ["startDate"] = startDate.ToString("yyyy-MM-dd"),
                    ["endDate"] = endDate.ToString("yyyy-MM-dd"),
                    ["format"] = "json",
                    ["department"] = string.IsNullOrWhiteSpace(department) ? null : department.Trim(),
                },
                cancellationToken);
            appRows = JsonSerializer.Deserialize<List<EmsMasterAppsReportRow>>(appsPayload.Body, JsonOptions) ?? [];
        }
        catch (EmsMasterHttpException)
        {
            appRows = [];
        }

        var scoped = appRows
            .Where(row =>
                (!string.IsNullOrWhiteSpace(row.EmployeeId) && allowedByCode.ContainsKey(row.EmployeeId.Trim()))
                || (row.EmsEmployeeId > 0 && employees.Any(e => e.EmsEmployeeId == row.EmsEmployeeId)))
            .Where(row => MatchesDevice(row.DeviceName))
            .Where(row => MatchesSearch(row.EmployeeId, $"{row.FirstName} {row.LastName}".Trim(), row.Application, row.Department))
            .ToList();

        long BucketSeconds(IEnumerable<EmsMasterAppsReportRow> rows, string bucket) =>
            rows.Where(row => ClassifyCategory(row.Category) == bucket)
                .Sum(row => row.TotalSeconds > 0 ? row.TotalSeconds : row.TotalTimeWorkedMinutes * 60L);

        var productive = BucketSeconds(scoped, "productive");
        var neutral = BucketSeconds(scoped, "neutral");
        var non = BucketSeconds(scoped, "non");
        var total = productive + neutral + non;
        decimal Pct(long part) => total > 0 ? Math.Round((decimal)part * 100m / total, 1) : 0m;

        var employeeProductivity = scoped
            .GroupBy(row => (row.EmployeeId ?? string.Empty).Trim().ToUpperInvariant())
            .Select(group =>
            {
                allowedByCode.TryGetValue(group.Key, out var employee);
                var sample = group.First();
                var p = BucketSeconds(group, "productive");
                var n = BucketSeconds(group, "neutral");
                var x = BucketSeconds(group, "non");
                var t = p + n + x;
                var pct = t > 0 ? Math.Round((decimal)p * 100m / t, 1) : 0m;
                var label = pct >= 70 ? "Productive" : pct >= 40 ? "Neutral" : "Needs attention";
                var fullName = employee?.FullName ?? $"{sample.FirstName} {sample.LastName}".Trim();
                return new EmsBridgeAnalyticsEmployeeProductivityDto(
                    employee?.PublicId,
                    employee?.EmpCode ?? sample.EmployeeId,
                    string.IsNullOrWhiteSpace(fullName) ? null : fullName,
                    employee?.Department ?? sample.Department,
                    group.Select(row => row.DeviceName).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)),
                    p,
                    n,
                    x,
                    t,
                    pct,
                    label);
            })
            .OrderByDescending(row => row.ProductivityPct)
            .ThenBy(row => row.FullName)
            .ToList();

        var departmentProductivity = employeeProductivity
            .GroupBy(row => string.IsNullOrWhiteSpace(row.Department) ? "Unassigned" : row.Department!.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                var p = group.Sum(row => row.ProductiveSeconds);
                var n = group.Sum(row => row.NeutralSeconds);
                var x = group.Sum(row => row.NonProductiveSeconds);
                var t = p + n + x;
                return new EmsBridgeAnalyticsDepartmentProductivityDto(
                    group.Key,
                    group.Select(row => row.EmpCode).Where(code => !string.IsNullOrWhiteSpace(code)).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                    p,
                    n,
                    x,
                    t,
                    t > 0 ? Math.Round((decimal)p * 100m / t, 1) : 0m);
            })
            .OrderByDescending(row => row.TotalSeconds)
            .ToList();

        var trend = scoped
            .GroupBy(row => row.ActivityDate ?? startDate.ToString("yyyy-MM-dd"))
            .OrderBy(group => group.Key)
            .Select(group =>
            {
                var p = BucketSeconds(group, "productive");
                var n = BucketSeconds(group, "neutral");
                var x = BucketSeconds(group, "non");
                var t = p + n + x;
                return new EmsBridgeAnalyticsTrendPointDto(
                    group.Key,
                    t > 0 ? Math.Round((decimal)p * 100m / t, 1) : 0m,
                    t > 0 ? Math.Round((decimal)n * 100m / t, 1) : 0m,
                    t > 0 ? Math.Round((decimal)x * 100m / t, 1) : 0m,
                    t);
            })
            .ToList();

        return empty with
        {
            ProductivityKpis = new EmsBridgeAnalyticsKpiDto(
                Pct(productive),
                Pct(neutral),
                Pct(non),
                total,
                employeeProductivity.Count),
            ProductivityDistribution =
            [
                new EmsBridgeProductivitySliceDto("productive", "Productive", productive),
                new EmsBridgeProductivitySliceDto("neutral", "Neutral", neutral),
                new EmsBridgeProductivitySliceDto("non", "Non-productive", non),
            ],
            ProductivityTrend = trend,
            EmployeeProductivity = employeeProductivity,
            DepartmentProductivity = departmentProductivity,
        };
    }

    public async Task<object?> GetEmployeeScreenshotsAsync(
        Guid employeePublicId,
        DateOnly date,
        int? hour,
        bool allDay,
        CancellationToken cancellationToken)
    {
        EnsureEnabled();
        EnsureViewScreenshots();
        await EnsureFeatureVisibilityAsync(EmsVisibilityGrant.FeatureScreenshots, cancellationToken);

        // Native/Dual ingest stores screenshots in HRMS (served by /api/v1/ems/screenshots). Employees that
        // have no EMS Master mapping — or when Master is off/unreachable — simply have no bridge frames.
        if (_agentOptions.IsNativeEnabled)
        {
            var mappingOrNull = await TryResolveMappingForViewAsync(employeePublicId, cancellationToken);
            if (mappingOrNull is null || !_options.Enabled)
                return EmptyScreenshotsPayload(date, hour, allDay);

            try
            {
                return await emsMaster.GetEmployeeScreenshotsAsync(mappingOrNull.EmsEmployeeId, date, hour, allDay, cancellationToken);
            }
            catch (EmsMasterHttpException)
            {
                return EmptyScreenshotsPayload(date, hour, allDay);
            }
            catch (HttpRequestException)
            {
                return EmptyScreenshotsPayload(date, hour, allDay);
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return EmptyScreenshotsPayload(date, hour, allDay);
            }
        }

        var mapping = await ResolveMappingForViewAsync(employeePublicId, cancellationToken);
        return await emsMaster.GetEmployeeScreenshotsAsync(mapping.EmsEmployeeId, date, hour, allDay, cancellationToken);
    }

    static object EmptyScreenshotsPayload(DateOnly date, int? hour, bool allDay) => new
    {
        employeeId = 0,
        date = date.ToString("yyyy-MM-dd"),
        hour,
        allDay,
        totalHourScreenshots = 0,
        sections = Array.Empty<object>(),
    };

    public async Task<(byte[] Bytes, string ContentType)> GetScreenshotImageAsync(
        Guid screenshotId,
        Guid employeePublicId,
        CancellationToken cancellationToken)
    {
        EnsureEnabled();
        EnsureViewScreenshots();
        await EnsureFeatureVisibilityAsync(EmsVisibilityGrant.FeatureScreenshots, cancellationToken);
        var mapping = await ResolveMappingForViewAsync(employeePublicId, cancellationToken);
        var file = await emsMaster.GetScreenshotImageAsync(screenshotId, mapping.EmsEmployeeId, cancellationToken);
        await activityLogger.LogAsync(
            "EMS",
            "ScreenshotView",
            entityPublicId: screenshotId,
            cancellationToken: cancellationToken);
        return file;
    }

    public async Task<EmsMasterFleetHealthResponse> GetDevicesAsync(CancellationToken cancellationToken)
    {
        EnsureEnabled();
        EnsureDevicesReadAccess();
        return await BuildMergedFleetAsync(cancellationToken);
    }

    public async Task<EmsMasterFleetDevice?> GetDeviceAsync(int deviceId, CancellationToken cancellationToken)
    {
        EnsureEnabled();
        EnsureDevicesReadAccess();
        var fleet = await BuildMergedFleetAsync(cancellationToken);
        return fleet.Devices?.FirstOrDefault(device => device.DeviceId == deviceId);
    }

    async Task<EmsMasterFleetHealthResponse> BuildMergedFleetAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompanyId();
        var devices = await LoadNativeFleetDevicesAsync(companyId, employeeId: null, cancellationToken);

        if (_options.Enabled)
        {
            try
            {
                var master = await emsMaster.GetFleetHealthAsync(cancellationToken);
                MergeMasterDevices(devices, master.Devices);
            }
            catch (EmsMasterHttpException) { }
            catch (HttpRequestException) { }
            catch (TaskCanceledException) { }
        }

        var onlineCount = devices.Count(d => d.Online && d.IsAuthorized);
        var offlineCount = devices.Count(d => !d.Online && d.IsAuthorized);
        return new EmsMasterFleetHealthResponse
        {
            GeneratedUtc = DateTime.UtcNow,
            Total = devices.Count,
            Online = onlineCount,
            Offline = offlineCount,
            Devices = devices,
        };
    }

    async Task<List<EmsMasterFleetDevice>> LoadNativeFleetDevicesAsync(
        long companyId,
        long? employeeId,
        CancellationToken cancellationToken)
    {
        var devices = new List<EmsMasterFleetDevice>();
        var native = await (
            from device in db.EmsDevices.IgnoreQueryFilters().AsNoTracking()
            join emp in db.Employees.IgnoreQueryFilters().AsNoTracking() on device.EmployeeId equals emp.Id
            where device.CompanyId == companyId && !device.IsDeleted && emp.CompanyId == companyId && !emp.IsDeleted
                  && (employeeId == null || device.EmployeeId == employeeId)
            select new { Device = device, Emp = emp }
        ).ToListAsync(cancellationToken);

        foreach (var row in native)
        {
            var online = row.Device.LastHeartbeatUtc is DateTime hb
                && hb >= DateTime.UtcNow.AddMinutes(-5);
            devices.Add(new EmsMasterFleetDevice
            {
                DeviceId = EmsAgentProfileHelper.ToAgentDeviceId(row.Device.Id),
                MachineName = row.Device.MachineName,
                MacAddress = row.Device.MacAddress,
                OsVersion = row.Device.OsVersion,
                LocalIpAddress = row.Device.LocalIp,
                AgentVersion = row.Device.AgentVersion,
                BlurScreenshots = row.Device.BlurScreenshots,
                CaptureProfile = row.Device.CaptureProfile,
                IsActive = row.Device.IsActive,
                IsAuthorized = row.Device.IsAuthorized,
                IsPrimary = row.Device.IsPrimary,
                FirstRegisteredUtc = row.Device.FirstRegisteredUtc,
                LastHeartbeatUtc = row.Device.LastHeartbeatUtc,
                Online = online && row.Device.IsActive && row.Device.IsAuthorized,
                EmpCode = row.Emp.EmployeeCode,
                FullName = $"{row.Emp.FirstName} {row.Emp.LastName}".Trim(),
            });
        }

        return devices;
    }

    static void MergeMasterDevices(List<EmsMasterFleetDevice> devices, IEnumerable<EmsMasterFleetDevice>? master)
    {
        foreach (var device in master ?? [])
        {
            // Native row wins when the same machine is already present.
            if (devices.Any(d =>
                    d.DeviceId == device.DeviceId
                    || (!string.IsNullOrWhiteSpace(d.MachineName)
                        && string.Equals(d.MachineName, device.MachineName, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(d.EmpCode, device.EmpCode, StringComparison.OrdinalIgnoreCase))))
                continue;
            devices.Add(device);
        }
    }

    public async Task RevokeDeviceAsync(int deviceId, CancellationToken cancellationToken)
    {
        EnsureEnabled();
        EnsureManageDevices();
        await emsMaster.RevokeDeviceAsync(deviceId, cancellationToken);
        await activityLogger.LogAsync(
            "EMS",
            "RevokeDevice",
            description: $"deviceId={deviceId}",
            cancellationToken: cancellationToken);
    }

    public async Task<EmsMasterReportPayload> GetReportAsync(
        string reportName,
        IReadOnlyDictionary<string, string?> query,
        CancellationToken cancellationToken)
    {
        EnsureEnabled();
        EnsureViewReports();
        await EnsureFeatureVisibilityAsync(EmsVisibilityGrant.FeatureReports, cancellationToken);
        return await emsMaster.GetReportAsync(reportName, query, cancellationToken);
    }

    public async Task<EmsBridgeSettingsHealthDto> GetSettingsHealthAsync(CancellationToken cancellationToken)
    {
        EnsureConfigureOrView();
        var checkedAt = DateTime.UtcNow;
        var masterProbe = _options.Enabled
            ? await emsMaster.GetHealthAsync(cancellationToken)
            : new EmsMasterHealthProbeDto(false, null, EmsBridgeDisabledException.DefaultMessage, null, checkedAt);

        var nativeEnabled = _agentOptions.IsNativeEnabled;
        var nativeOk = false;
        long? nativeLatencyMs = null;
        string? nativeDetail = null;
        if (nativeEnabled)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                _ = await db.EmsDevices.IgnoreQueryFilters().AsNoTracking()
                    .Where(row => !row.IsDeleted)
                    .Take(1)
                    .CountAsync(cancellationToken);
                nativeOk = true;
                nativeLatencyMs = sw.ElapsedMilliseconds;
                nativeDetail =
                    $"Native agent ingest healthy (mode={_agentOptions.IngestMode}). Agents post activity to HRMS /api/v1/agent.";
            }
            catch (Exception ex)
            {
                nativeDetail = $"Native agent ingest check failed: {ex.Message}";
            }
        }

        var integrationEnabled = _options.Enabled || nativeEnabled;
        var reachable = masterProbe.Reachable || nativeOk;
        string? status;
        string? detail;
        long? latencyMs;
        if (masterProbe.Reachable && nativeOk)
        {
            status = "Healthy";
            detail = $"EMS Master online. {nativeDetail}";
            latencyMs = masterProbe.LatencyMilliseconds ?? nativeLatencyMs;
        }
        else if (nativeOk)
        {
            status = "Native";
            detail = string.IsNullOrWhiteSpace(_options.BaseUrl)
                ? nativeDetail
                : $"{nativeDetail} EMS Master at {_options.BaseUrl.Trim()} is optional and currently offline.";
            latencyMs = nativeLatencyMs;
        }
        else if (masterProbe.Reachable)
        {
            status = masterProbe.Status ?? "Healthy";
            detail = masterProbe.Detail;
            latencyMs = masterProbe.LatencyMilliseconds;
        }
        else
        {
            status = masterProbe.Status;
            detail = nativeEnabled
                ? $"{masterProbe.Detail ?? "EMS Master unreachable."} {nativeDetail}".Trim()
                : masterProbe.Detail;
            latencyMs = masterProbe.LatencyMilliseconds ?? nativeLatencyMs;
        }

        var probe = new EmsMasterHealthProbeDto(reachable, status, detail, latencyMs, checkedAt);

        return new EmsBridgeSettingsHealthDto(
            integrationEnabled,
            string.IsNullOrWhiteSpace(_options.BaseUrl) ? null : _options.BaseUrl.Trim(),
            _options.AgentVersion,
            !string.IsNullOrWhiteSpace(_options.AgentInstallerPath) && File.Exists(_options.AgentInstallerPath),
            probe,
            new EmsBridgeSettingsCapabilitiesDto(
                DefaultEnrollmentTicketTtlMinutes: 60,
                MaxEnrollmentTicketTtlMinutes: 1440,
                EnrollmentTicketsAreSingleUse: true,
                DeviceAuthorizationSupported: true,
                EmsMasterScreenshotRetentionDays: 30,
                EmsMasterActivityRetentionDays: 90,
                AutomaticDeviceRevokeSupported: false,
                AgentUpdatePolicySupported: false,
                CaptureOnLockSleepSupported: false,
                AuditLogRetentionConfigurable: false,
                EffectiveScreenshotIntervalSeconds: EmsEmployeeAccessService.EffectiveScreenshotIntervalSeconds),
            _agentOptions.IngestMode,
            nativeEnabled);
    }

    public async Task<EmsBridgeSettingsHealthDto> TestConnectionAsync(CancellationToken cancellationToken)
    {
        EnsureConfigureOrView();
        var result = await GetSettingsHealthAsync(cancellationToken);
        await activityLogger.LogAsync(
            "EMS",
            "SettingsTestConnection",
            description: result.EmsMasterHealth?.Reachable == true
                ? $"reachable status={result.EmsMasterHealth.Status} latencyMs={result.EmsMasterHealth.LatencyMilliseconds} mode={result.IngestMode}"
                : $"unreachable detail={result.EmsMasterHealth?.Detail}",
            cancellationToken: cancellationToken);
        return result;
    }

    public async Task<EmsBridgeEnrollmentTicketResultDto> MintEnrollmentTicketAsync(
        EmsBridgeEnrollmentTicketRequest request,
        CancellationToken cancellationToken)
    {
        var companyId = RequireCompanyId();
        var self = await employees.TryAsync(cancellationToken);
        var target = await ResolveTargetEmployeeAsync(request.EmployeePublicId, self, cancellationToken);

        var isSelf = self is not null && self.Id == target.Id;
        if (!isSelf && !CanMintForOthers())
            throw new EmsBridgeAccessException("You cannot mint enrollment tickets for other employees.");

        var evaluation = await employeeAccess.EvaluateAccessAsync(
            companyId,
            target.Id,
            target.DepartmentId,
            target.EmploymentStatus,
            target.IsActive,
            cancellationToken);
        if (!evaluation.Allowed)
            throw new EmsBridgeAccessException(evaluation.Reason);

        await db.Entry(target).Reference(row => row.Department).LoadAsync(cancellationToken);
        await db.Entry(target).Reference(row => row.Designation).LoadAsync(cancellationToken);

        var fullName = $"{target.FirstName} {target.LastName}".Trim();
        var ttl = request.TtlMinutes is > 0 and <= 1440 ? request.TtlMinutes.Value : 60;
        var empCode = target.EmployeeCode;

        // HRMS-local ticket is authoritative. EMS Master failure must not block the UI.
        string plainTicket;
        DateTime expiresAtUtc;
        try
        {
            (plainTicket, expiresAtUtc) = await agentIngest.MintLocalTicketAsync(
                companyId,
                target.Id,
                target.EmployeeCode,
                fullName,
                target.Department?.Name,
                target.Designation?.Name,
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
                    target.EmployeeCode,
                    fullName,
                    target.Department?.Name,
                    target.Designation?.Name,
                    location: null,
                    ttl,
                    cancellationToken);
            }
            catch
            {
                // Common local failure: EMS Master DB missing EnrollmentTickets table.
            }
        }

        await UpsertMappingByCodeAsync(companyId, target, empCode, emsEmployeeId: null, cancellationToken);
        await RecordTicketMetadataAsync(companyId, target.Id, plainTicket, expiresAtUtc, cancellationToken);

        await activityLogger.LogAsync(
            "EMS",
            "EnrollmentTicketGenerated",
            description: $"employeeCode={target.EmployeeCode}; expiresAtUtc={expiresAtUtc:O}; self={isSelf}; mode={_agentOptions.IngestMode}",
            entityName: "Employee",
            entityPublicId: target.PublicId,
            cancellationToken: cancellationToken);

        var release = isSelf || CanMintForOthers();
        return new EmsBridgeEnrollmentTicketResultDto(
            release ? plainTicket : null,
            expiresAtUtc,
            empCode,
            release && !string.IsNullOrWhiteSpace(plainTicket));
    }

    public async Task<EmsBridgeEnrollmentStatusDto> GetEnrollmentStatusAsync(
        Guid? employeePublicId,
        CancellationToken cancellationToken)
    {
        EnsureEnabled();
        var companyId = RequireCompanyId();
        var self = await employees.TryAsync(cancellationToken);
        Employee target;
        if (employeePublicId is Guid requested && requested != Guid.Empty)
        {
            target = await RequireEmployeeByPublicIdAsync(requested, companyId, cancellationToken);
            if (!await CanViewEmployeeAsync(target, self, cancellationToken))
                throw new EmsBridgeAccessException("You cannot view enrollment status for that employee.");
        }
        else
        {
            target = self ?? throw new KeyNotFoundException("No employee profile is linked to your user account.");
        }

        var mapping = await db.EmsEmployeeMappings.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(row => row.CompanyId == companyId && row.EmployeeId == target.Id && row.IsActive && !row.IsDeleted, cancellationToken);

        var evaluation = await employeeAccess.EvaluateAccessAsync(
            companyId,
            target.Id,
            target.DepartmentId,
            target.EmploymentStatus,
            target.IsActive,
            cancellationToken);

        var accessRow = await db.EmsEmployeeAccessRows.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(row => row.CompanyId == companyId && row.EmployeeId == target.Id && !row.IsDeleted, cancellationToken);

        var devices = new List<EmsMasterFleetDevice>();
        try
        {
            var fleet = await emsMaster.GetFleetHealthAsync(cancellationToken);
            devices = fleet.Devices?
                .Where(row => string.Equals(row.EmpCode, target.EmployeeCode, StringComparison.OrdinalIgnoreCase))
                .ToList() ?? [];
        }
        catch (EmsMasterHttpException)
        {
            // Fleet unavailable — return mapping/access only.
        }

        var device = devices
            .OrderByDescending(row => row.LastHeartbeatUtc)
            .FirstOrDefault();
        var ticketStatus = devices.Count > 0
            ? "Redeemed"
            : accessRow?.LastTicketGeneratedAtUtc is null
                ? "NotGenerated"
                : accessRow.LastTicketExpiresAtUtc is DateTime expires && expires <= DateTime.UtcNow
                    ? "Expired"
                    : "Generated";
        var agentStatus = ResolveSelfAgentStatus(evaluation.Allowed, ticketStatus, devices);

        return new EmsBridgeEnrollmentStatusDto(
            target.PublicId,
            target.EmployeeCode,
            mapping is not null,
            mapping?.EmsEmployeeId,
            device?.Online ?? false,
            device?.IsAuthorized ?? false,
            device?.MachineName,
            device?.LastHeartbeatUtc,
            device?.AgentVersion,
            evaluation.Allowed,
            evaluation.AccessSource,
            evaluation.Allowed ? null : evaluation.Reason,
            agentStatus,
            ticketStatus,
            accessRow?.LastTicketExpiresAtUtc,
            devices.Count,
            EmsEmployeeAccessService.EffectiveScreenshotIntervalSeconds);
    }

    public async Task<EmsBridgeAgentDownloadDto> GetAgentDownloadAsync(CancellationToken cancellationToken)
    {
        EnsureEnabled();
        var companyId = RequireCompanyId();
        var self = await employees.TryAsync(cancellationToken)
            ?? throw new EmsBridgeAccessException("No employee profile is linked to your user account.");
        var evaluation = await employeeAccess.EvaluateAccessAsync(
            companyId,
            self.Id,
            self.DepartmentId,
            self.EmploymentStatus,
            self.IsActive,
            cancellationToken);
        if (!evaluation.Allowed)
            throw new EmsBridgeAccessException(evaluation.Reason);

        var path = _options.AgentInstallerPath;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            throw new KeyNotFoundException("EMS agent installer is not configured or the file is missing.");

        var fileName = Path.GetFileName(path);
        var contentType = fileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
            ? "application/zip"
            : fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                ? "application/octet-stream"
                : "application/octet-stream";

        await activityLogger.LogAsync(
            "EMS",
            "AgentInstallerDownload",
            description: $"employeeCode={self.EmployeeCode}; file={fileName}",
            entityName: "Employee",
            entityPublicId: self.PublicId,
            cancellationToken: cancellationToken);

        return new EmsBridgeAgentDownloadDto(path, fileName, contentType);
    }

    public async Task<EmsMyAgentOverviewDto> GetMyAgentOverviewAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompanyId();
        var self = await employees.TryAsync(cancellationToken)
            ?? throw new KeyNotFoundException("No employee profile is linked to your user account.");

        var evaluation = await employeeAccess.EvaluateAccessAsync(
            companyId,
            self.Id,
            self.DepartmentId,
            self.EmploymentStatus,
            self.IsActive,
            cancellationToken);

        var accessState = !self.IsActive || !string.Equals(self.EmploymentStatus, "Active", StringComparison.OrdinalIgnoreCase)
            ? "NotEligible"
            : !_options.Enabled
                ? "IntegrationDisabled"
                : evaluation.Allowed
                    ? "Enabled"
                    : evaluation.AccessSource is "None" or "Department" or "Global"
                        ? "Disabled"
                        : "Disabled";

        var accessRow = await db.EmsEmployeeAccessRows.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(row => row.CompanyId == companyId && row.EmployeeId == self.Id && !row.IsDeleted, cancellationToken);

        // Native HRMS devices (Dual/Native ingest) are authoritative for local agent enroll; Master fleet is merged in.
        var devices = (await LoadNativeFleetDevicesAsync(companyId, self.Id, cancellationToken))
            .Where(row => row.IsActive)
            .ToList();
        var fleetAvailable = _agentOptions.IsNativeEnabled || devices.Count > 0;
        string? fleetMessage = null;
        if (_options.Enabled)
        {
            try
            {
                var fleet = await emsMaster.GetFleetHealthAsync(cancellationToken);
                MergeMasterDevices(
                    devices,
                    fleet.Devices?.Where(row => string.Equals(row.EmpCode, self.EmployeeCode, StringComparison.OrdinalIgnoreCase)));
                fleetAvailable = true;
            }
            catch (EmsMasterHttpException ex)
            {
                fleetMessage = ex.Message;
            }
        }
        else
        {
            fleetMessage = EmsBridgeDisabledException.DefaultMessage;
        }

        devices = devices.OrderByDescending(row => row.LastHeartbeatUtc).ToList();
        var deviceDtos = devices.Select(ToMyAgentDevice).ToList();
        var ticketStatus = ResolveTicketStatus(accessRow, devices.Count > 0);
        // Fleet down must not look like "no device" — surface Unavailable for live agent status.
        var overallStatus = !evaluation.Allowed
            ? "NotEnabled"
            : !fleetAvailable
                ? "Unavailable"
                : ResolveSelfAgentStatus(evaluation.Allowed, ticketStatus, devices);

        var activeTickets = ticketStatus == "Generated" ? 1 : 0;
        var interval = EmsEmployeeAccessService.EffectiveScreenshotIntervalSeconds;
        var installerAvailable = !string.IsNullOrWhiteSpace(_options.AgentInstallerPath)
            && File.Exists(_options.AgentInstallerPath);

        var fullName = $"{self.FirstName} {self.LastName}".Trim();
        var accessMessage = evaluation.Allowed
            ? "You are authorized to use the EMS Agent. Download, install and enroll your device to start monitoring."
            : accessState == "NotEligible"
                ? "Your account is not eligible for EMS enrollment."
                : evaluation.Reason;

        return new EmsMyAgentOverviewDto(
            self.PublicId,
            self.EmployeeCode,
            fullName,
            _options.Enabled,
            evaluation.Allowed,
            accessState,
            evaluation.AccessSource,
            accessMessage,
            overallStatus,
            deviceDtos.Count,
            deviceDtos.Count(d => d.AgentStatus.Equals("Active", StringComparison.OrdinalIgnoreCase)),
            activeTickets,
            interval,
            installerAvailable && evaluation.Allowed,
            string.IsNullOrWhiteSpace(_options.AgentVersion) ? null : _options.AgentVersion.Trim(),
            fleetAvailable,
            fleetMessage,
            new EmsMyAgentPolicyDto(
                interval,
                ActivityTracking: true,
                ApplicationUsage: true,
                WebsiteUsage: true,
                ScreenshotIntervalLabel: $"{EmsEmployeeAccessService.EffectiveScreenshotsPerInterval} screenshots every {interval / 60} minutes"),
            new EmsMyAgentEnrollmentDto(
                ticketStatus,
                string.IsNullOrWhiteSpace(accessRow?.LastTicketPrefix) ? null : MaskTicketPrefix(accessRow.LastTicketPrefix),
                accessRow?.LastTicketGeneratedAtUtc,
                accessRow?.LastTicketExpiresAtUtc,
                CanGenerateTicket: evaluation.Allowed && _options.Enabled,
                evaluation.Allowed
                    ? "Generate a short-lived ticket when you are ready to enroll a device."
                    : "Ask your HR administrator to enable EMS access before enrollment."),
            deviceDtos);
    }

    public async Task<IReadOnlyList<EmsMyAgentDeviceDto>> GetMyAgentDevicesAsync(CancellationToken cancellationToken)
    {
        var overview = await GetMyAgentOverviewAsync(cancellationToken);
        return overview.Devices;
    }

    static string ResolveTicketStatus(EmsEmployeeAccess? accessRow, bool hasDevice)
    {
        if (hasDevice)
            return "Redeemed";
        if (accessRow?.LastTicketGeneratedAtUtc is null)
            return "NotGenerated";
        if (accessRow.LastTicketExpiresAtUtc is DateTime expires && expires <= DateTime.UtcNow)
            return "Expired";
        return "Generated";
    }

    static string MaskTicketPrefix(string prefix)
    {
        var value = prefix.Trim();
        if (value.Length <= 4)
            return $"EMT-****-{value}";
        return $"EMT-****-{value[^4..].ToUpperInvariant()}";
    }

    static EmsMyAgentDeviceDto ToMyAgentDevice(EmsMasterFleetDevice device)
    {
        var online = device.Online
            || (device.LastHeartbeatUtc is DateTime hb && hb >= DateTime.UtcNow.AddMinutes(-5));
        string enrollmentStatus;
        string agentStatus;
        if (!device.IsAuthorized)
        {
            enrollmentStatus = "Revoked";
            agentStatus = "Revoked";
        }
        else if (online)
        {
            enrollmentStatus = "Enrolled";
            agentStatus = "Active";
        }
        else if (device.LastHeartbeatUtc.HasValue)
        {
            enrollmentStatus = "Registered";
            agentStatus = "Inactive";
        }
        else if (device.FirstRegisteredUtc.HasValue || device.DeviceId > 0)
        {
            enrollmentStatus = "Registered";
            agentStatus = "Registered";
        }
        else
        {
            enrollmentStatus = "Pending";
            agentStatus = "NotInstalled";
        }

        return new EmsMyAgentDeviceDto(
            device.DeviceId,
            device.MachineName,
            device.OsVersion,
            device.AgentVersion,
            enrollmentStatus,
            agentStatus,
            online,
            device.IsAuthorized,
            device.FirstRegisteredUtc,
            device.LastHeartbeatUtc);
    }

    void EnsureEnabled()
    {
        if (_options.Enabled || _agentOptions.IsNativeEnabled)
            return;
        throw new EmsBridgeDisabledException();
    }

    static string ResolveSelfAgentStatus(
        bool accessEnabled,
        string ticketStatus,
        IReadOnlyList<EmsMasterFleetDevice> devices)
    {
        if (!accessEnabled)
            return "NotEnabled";
        var authorized = devices.Where(d => d.IsAuthorized).ToList();
        if (devices.Count > 0 && authorized.Count == 0)
            return "Revoked";
        if (authorized.Count == 0)
            return ticketStatus is "Generated" or "Expired" ? "EnrollmentPending" : "AwaitingInstallation";
        if (authorized.Any(d => d.Online))
            return "Active";
        return authorized.Any(d => d.LastHeartbeatUtc.HasValue) ? "Inactive" : "Registered";
    }

    async Task RecordTicketMetadataAsync(
        long companyId,
        long employeeId,
        string? ticket,
        DateTime expiresAtUtc,
        CancellationToken cancellationToken)
    {
        var row = await db.EmsEmployeeAccessRows.IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.CompanyId == companyId && item.EmployeeId == employeeId && !item.IsDeleted, cancellationToken);
        if (row is null)
        {
            row = new EmsEmployeeAccess
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                EmployeeId = employeeId,
                AccessMode = EmsEmployeeAccess.AccessInherit,
                CreatedDate = DateTime.UtcNow,
            };
            db.EmsEmployeeAccessRows.Add(row);
        }

        if (!string.IsNullOrWhiteSpace(ticket))
        {
            var value = ticket.Trim();
            row.LastTicketPrefix = value.Length <= 12 ? value : value[..12];
        }

        row.LastTicketExpiresAtUtc = expiresAtUtc;
        row.LastTicketGeneratedAtUtc = DateTime.UtcNow;
        row.LastTicketGeneratedByUserId = currentUser.UserId;
        row.ModifiedByUserId = currentUser.UserId;
        row.ModifiedDate = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    long RequireCompanyId() =>
        currentUser.CompanyId ?? throw new InvalidOperationException("Company context is required.");

    bool HasPermission(string code) =>
        currentUser.IsSystemAdmin
        || currentUser.Permissions.Contains(code, StringComparer.OrdinalIgnoreCase);

    bool CanViewOrganization() =>
        currentUser.IsSystemAdmin
        || HasPermission(Permissions.Ems.ViewOrganization)
        || HasPermission(Permissions.Ems.Configure)
        || IsHrRole();

    bool IsHrRole() =>
        currentUser.Roles.Any(role =>
            AccessRules.PeopleSettingsNavRoles.Contains(role, StringComparer.OrdinalIgnoreCase));

    bool CanMintForOthers() => CanViewOrganization();

    void EnsureViewDashboard()
    {
        if (CanViewOrganization() || HasPermission(Permissions.Ems.ViewDashboard))
            return;
        throw new EmsBridgeAccessException("You do not have permission to view the EMS dashboard.");
    }

    void EnsureEmployeesListAccess()
    {
        if (CanViewOrganization()
            || HasPermission(Permissions.Ems.ViewDashboard)
            || HasPermission(Permissions.Ems.ViewTeam))
            return;
        throw new EmsBridgeAccessException("You do not have permission to view EMS employees.");
    }

    void EnsureViewScreenshots()
    {
        if (CanViewOrganization() || HasPermission(Permissions.Ems.ViewScreenshots))
            return;
        throw new EmsBridgeAccessException("You do not have permission to view EMS screenshots.");
    }

    async Task EnsureFeatureVisibilityAsync(string featureKey, CancellationToken cancellationToken)
    {
        if (currentUser.IsSystemAdmin)
            return;

        var companyId = RequireCompanyId();
        var grants = await db.EmsVisibilityGrants.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted
                && row.FeatureKey == featureKey && row.IsEnabled)
            .Select(row => row.RoleKey)
            .ToListAsync(cancellationToken);

        // No rows yet (pre-seed) → keep legacy permission behaviour.
        var anyForFeature = await db.EmsVisibilityGrants.IgnoreQueryFilters().AsNoTracking()
            .AnyAsync(row => row.CompanyId == companyId && !row.IsDeleted && row.FeatureKey == featureKey, cancellationToken);
        if (!anyForFeature)
            return;

        var roles = new HashSet<string>(currentUser.Roles, StringComparer.OrdinalIgnoreCase);
        if (IsHrRole())
            roles.Add(EmsVisibilityGrant.RoleHr);
        if (roles.Any(r => r.Contains("MANAGER", StringComparison.OrdinalIgnoreCase)
            || r.Contains("TEAM_LEAD", StringComparison.OrdinalIgnoreCase)
            || r.Contains("TEAMLEAD", StringComparison.OrdinalIgnoreCase)))
            roles.Add(EmsVisibilityGrant.RoleManager);
        roles.Add(EmsVisibilityGrant.RoleEmployee);

        var allowed = grants.Any(role =>
            roles.Contains(role)
            || (string.Equals(role, EmsVisibilityGrant.RoleHr, StringComparison.OrdinalIgnoreCase) && IsHrRole())
            || (string.Equals(role, EmsVisibilityGrant.RoleSuperAdmin, StringComparison.OrdinalIgnoreCase)
                && currentUser.IsSystemAdmin));

        if (!allowed)
            throw new EmsBridgeAccessException($"EMS visibility policy blocks access to {featureKey} for your role.");
    }

    void EnsureDevicesReadAccess()
    {
        if (CanViewOrganization()
            || HasPermission(Permissions.Ems.ManageDevices)
            || HasPermission(Permissions.Ems.ViewDashboard))
            return;
        throw new EmsBridgeAccessException("You do not have permission to view EMS devices.");
    }

    void EnsureManageDevices()
    {
        if (currentUser.IsSystemAdmin
            || HasPermission(Permissions.Ems.ManageDevices)
            || IsHrRole())
            return;
        throw new EmsBridgeAccessException("You do not have permission to manage EMS devices.");
    }

    void EnsureViewReports()
    {
        if (CanViewOrganization() || HasPermission(Permissions.Ems.ViewReports))
            return;
        throw new EmsBridgeAccessException("You do not have permission to view EMS reports.");
    }

    void EnsureConfigureOrView()
    {
        if (CanViewOrganization()
            || HasPermission(Permissions.Ems.Configure)
            || HasPermission(Permissions.Ems.ViewDashboard))
            return;
        throw new EmsBridgeAccessException("You do not have permission to view EMS settings.");
    }

    async Task<bool> CanViewEmployeePublicIdAsync(Guid employeePublicId, CancellationToken cancellationToken)
    {
        var companyId = RequireCompanyId();
        var employee = await db.Employees.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(row => row.PublicId == employeePublicId && row.CompanyId == companyId && !row.IsDeleted, cancellationToken);
        if (employee is null)
            return false;
        var self = await employees.TryAsync(cancellationToken);
        return await CanViewEmployeeAsync(employee, self, cancellationToken);
    }

    async Task<bool> CanViewEmployeeAsync(Employee target, Employee? self, CancellationToken cancellationToken)
    {
        if (currentUser.IsSystemAdmin || CanViewOrganization())
            return true;
        if (self is not null && self.Id == target.Id && HasPermission(Permissions.Ems.ViewSelf))
            return true;
        if (HasPermission(Permissions.Ems.ViewTeam) && self is not null && target.ReportingManagerId == self.Id)
            return true;
        return false;
    }

    async Task<EmsEmployeeMapping> ResolveMappingForViewAsync(Guid employeePublicId, CancellationToken cancellationToken) =>
        await TryResolveMappingForViewAsync(employeePublicId, cancellationToken)
        ?? throw new KeyNotFoundException("No EMS mapping exists for this employee. Sync from the tracker or mint an enrollment ticket.");

    /// <summary>Same access checks as <see cref="ResolveMappingForViewAsync"/>, but returns null when no EMS Master mapping exists.</summary>
    async Task<EmsEmployeeMapping?> TryResolveMappingForViewAsync(Guid employeePublicId, CancellationToken cancellationToken)
    {
        var companyId = RequireCompanyId();
        var employee = await RequireEmployeeByPublicIdAsync(employeePublicId, companyId, cancellationToken);
        var self = await employees.TryAsync(cancellationToken);
        if (!await CanViewEmployeeAsync(employee, self, cancellationToken))
            throw new EmsBridgeAccessException("You cannot view EMS activity for that employee.");

        return await db.EmsEmployeeMappings.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.CompanyId == companyId && row.EmployeeId == employee.Id && row.IsActive && !row.IsDeleted, cancellationToken);
    }

    async Task<Employee> ResolveTargetEmployeeAsync(
        Guid? employeePublicId,
        Employee? self,
        CancellationToken cancellationToken)
    {
        var companyId = RequireCompanyId();
        if (employeePublicId is Guid requested && requested != Guid.Empty)
            return await RequireEmployeeByPublicIdAsync(requested, companyId, cancellationToken);
        return self ?? throw new KeyNotFoundException("No employee profile is linked to your user account.");
    }

    async Task<Employee> RequireEmployeeByPublicIdAsync(
        Guid publicId,
        long companyId,
        CancellationToken cancellationToken) =>
        await db.Employees.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.PublicId == publicId && row.CompanyId == companyId && !row.IsDeleted, cancellationToken)
        ?? throw new KeyNotFoundException("Employee was not found.");

    async Task<IReadOnlyList<EmsBridgeHourlyActiveDto>> BuildActiveByHourAsync(
        DateOnly date,
        IReadOnlyList<EmsMasterTrackerEmployeeRow> trackerRows,
        CancellationToken cancellationToken)
    {
        var sampleIds = trackerRows
            .Where(row => row.EmployeeId > 0 && row.TotalDurationSeconds > 0)
            .OrderByDescending(row => row.TotalDurationSeconds)
            .Select(row => row.EmployeeId)
            .Distinct()
            .Take(20)
            .ToList();

        if (sampleIds.Count == 0)
            return [];

        var totals = new Dictionary<string, EmsBridgeHourlyActiveDto>(StringComparer.Ordinal);
        var gate = new object();
        await Parallel.ForEachAsync(
            sampleIds,
            new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = cancellationToken },
            async (employeeId, ct) =>
            {
                try
                {
                    var detail = await emsMaster.GetEmployeeDetailAsync(employeeId, date, ct);
                    lock (gate)
                    {
                        foreach (var point in detail.HourlyCharts ?? [])
                        {
                            var hour = point.HourBlock ?? point.DisplayHour ?? string.Empty;
                            if (string.IsNullOrWhiteSpace(hour))
                                continue;
                            if (!totals.TryGetValue(hour, out var existing))
                            {
                                totals[hour] = new EmsBridgeHourlyActiveDto(
                                    hour,
                                    point.DisplayHour ?? point.HourBlock,
                                    point.TotalSystemMinutes,
                                    point.ActiveUserMinutes,
                                    point.IdleMinutes);
                                continue;
                            }

                            totals[hour] = existing with
                            {
                                TotalSystemMinutes = existing.TotalSystemMinutes + point.TotalSystemMinutes,
                                ActiveUserMinutes = existing.ActiveUserMinutes + point.ActiveUserMinutes,
                                IdleMinutes = existing.IdleMinutes + point.IdleMinutes,
                            };
                        }
                    }
                }
                catch (EmsMasterHttpException)
                {
                    // Skip employees EMS cannot resolve for the day.
                }
            });

        return totals.Values
            .OrderBy(row => row.HourBlock, StringComparer.Ordinal)
            .ToList();
    }

    async Task<IReadOnlyList<EmsBridgeProductivitySliceDto>> BuildProductivityBreakdownAsync(
        DateOnly date,
        CancellationToken cancellationToken)
    {
        try
        {
            var report = await emsMaster.GetReportAsync(
                "apps",
                new Dictionary<string, string?>
                {
                    ["date"] = date.ToString("yyyy-MM-dd"),
                    ["format"] = "json",
                },
                cancellationToken);

            var rows = JsonSerializer.Deserialize<List<EmsMasterAppsReportRow>>(report.Body, JsonOptions) ?? [];
            long productive = 0;
            long neutral = 0;
            long nonProductive = 0;
            foreach (var row in rows)
            {
                var seconds = row.TotalSeconds > 0 ? row.TotalSeconds : row.TotalTimeWorkedMinutes * 60L;
                var bucket = ClassifyCategory(row.Category);
                switch (bucket)
                {
                    case "productive":
                        productive += seconds;
                        break;
                    case "non":
                        nonProductive += seconds;
                        break;
                    default:
                        neutral += seconds;
                        break;
                }
            }

            return
            [
                new EmsBridgeProductivitySliceDto("productive", "Productive", productive),
                new EmsBridgeProductivitySliceDto("neutral", "Neutral", neutral),
                new EmsBridgeProductivitySliceDto("non", "Non-productive", nonProductive),
            ];
        }
        catch (EmsMasterHttpException)
        {
            return [];
        }
    }

    async Task<EmsBridgeDashboardDto> BuildNativeDashboardAsync(
        DateOnly date,
        long companyId,
        CancellationToken cancellationToken)
    {
        var fleetDevices = await LoadNativeFleetDevicesAsync(companyId, employeeId: null, cancellationToken);
        var startUtc = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var endUtc = date.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

        var dayMetrics = await db.EmsActivityMetrics.IgnoreQueryFilters().AsNoTracking()
            .Where(row =>
                row.CompanyId == companyId
                && !row.IsDeleted
                && row.TimestampUtc >= startUtc
                && row.TimestampUtc < endUtc)
            .Select(row => new
            {
                row.EmployeeId,
                row.UserActiveSeconds,
                row.MachineActiveSeconds,
                row.Category,
                row.TimestampUtc,
            })
            .ToListAsync(cancellationToken);

        var activeEmployeeIds = dayMetrics.Select(row => row.EmployeeId).Distinct().ToHashSet();
        var userActive = dayMetrics.Sum(row => (long)row.UserActiveSeconds);
        var machineActive = dayMetrics.Sum(row => (long)row.MachineActiveSeconds);
        var productive = dayMetrics
            .Where(row => ClassifyCategory(row.Category) == "productive")
            .Sum(row => (long)row.UserActiveSeconds);
        var neutral = dayMetrics
            .Where(row => ClassifyCategory(row.Category) == "neutral")
            .Sum(row => (long)row.UserActiveSeconds);
        var non = dayMetrics
            .Where(row => ClassifyCategory(row.Category) == "non")
            .Sum(row => (long)row.UserActiveSeconds);
        var tracked = Math.Max(userActive, 1);
        var pendingEnrollment = fleetDevices.Count(d => !d.IsAuthorized || string.IsNullOrWhiteSpace(d.EmpCode));

        var activeByHour = Enumerable.Range(0, 24)
            .Select(hour =>
            {
                var hourRows = dayMetrics.Where(row => row.TimestampUtc.Hour == hour).ToList();
                var system = (int)Math.Min(int.MaxValue, hourRows.Sum(row => (long)row.MachineActiveSeconds) / 60);
                var active = (int)Math.Min(int.MaxValue, hourRows.Sum(row => (long)row.UserActiveSeconds) / 60);
                return new EmsBridgeHourlyActiveDto(
                    $"{hour:00}:00",
                    $"{hour:00}:00",
                    system,
                    active,
                    Math.Max(0, system - active));
            })
            .ToList();

        return new EmsBridgeDashboardDto(
            date.ToString("yyyy-MM-dd"),
            new EmsBridgeDashboardKpisDto(
                fleetDevices.Select(d => d.EmpCode).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                activeEmployeeIds.Count,
                fleetDevices.Count(d => d.Online),
                fleetDevices.Count,
                machineActive <= 0 ? 0 : Math.Round((decimal)machineActive * 100m / Math.Max(machineActive + Math.Max(0, (24 * 3600L) - machineActive), 1), 1),
                userActive <= 0 ? 0 : Math.Round((decimal)userActive * 100m / tracked, 1),
                0,
                pendingEnrollment,
                FormatDuration(userActive),
                FormatDuration(machineActive),
                FormatDuration(userActive)),
            new EmsBridgeFleetSummaryDto(
                DateTime.UtcNow,
                fleetDevices.Count,
                fleetDevices.Count(d => d.Online),
                fleetDevices.Count(d => !d.Online)),
            [
                new EmsBridgeProductivitySliceDto("productive", "Productive", productive),
                new EmsBridgeProductivitySliceDto("neutral", "Neutral", neutral),
                new EmsBridgeProductivitySliceDto("non", "Non-productive", non),
            ],
            activeByHour,
            IntegrationEnabled: true,
            IntegrationMessage: "Serving native HRMS agent data (EMS Master offline or unused).");
    }

    async Task<IReadOnlyList<EmsBridgeEmployeeRowDto>> GetEmployeesFromNativeAsync(
        DateOnly date,
        string? department,
        string? search,
        CancellationToken cancellationToken)
    {
        var companyId = RequireCompanyId();
        var startUtc = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var endUtc = date.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

        var rows = await (
            from device in db.EmsDevices.IgnoreQueryFilters().AsNoTracking()
            join emp in db.Employees.IgnoreQueryFilters().AsNoTracking() on device.EmployeeId equals emp.Id
            join dept in db.Departments.IgnoreQueryFilters().AsNoTracking() on emp.DepartmentId equals dept.Id into deptJoin
            from dept in deptJoin.DefaultIfEmpty()
            where device.CompanyId == companyId && !device.IsDeleted && emp.CompanyId == companyId && !emp.IsDeleted
            select new
            {
                Emp = emp,
                Device = device,
                DepartmentName = dept != null ? dept.Name : null,
            }).ToListAsync(cancellationToken);

        // Avoid navigating Designation without include — load designations separately if needed.
        var designationIds = rows
            .Select(row => row.Emp.DesignationId)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();
        var designations = designationIds.Count == 0
            ? new Dictionary<long, string>()
            : await db.Designations.IgnoreQueryFilters().AsNoTracking()
                .Where(row => designationIds.Contains(row.Id) && !row.IsDeleted)
                .ToDictionaryAsync(row => row.Id, row => row.Name, cancellationToken);

        var activityByEmployee = await db.EmsActivityMetrics.IgnoreQueryFilters().AsNoTracking()
            .Where(row =>
                row.CompanyId == companyId
                && !row.IsDeleted
                && row.TimestampUtc >= startUtc
                && row.TimestampUtc < endUtc)
            .GroupBy(row => row.EmployeeId)
            .Select(group => new
            {
                EmployeeId = group.Key,
                TotalSeconds = group.Sum(row => (int)row.UserActiveSeconds),
                First = group.Min(row => row.TimestampUtc),
                Last = group.Max(row => row.TimestampUtc),
            })
            .ToDictionaryAsync(row => row.EmployeeId, cancellationToken);

        var result = new List<EmsBridgeEmployeeRowDto>();
        foreach (var group in rows.GroupBy(row => row.Emp.Id))
        {
            var sample = group.First();
            var emp = sample.Emp;
            var primary = group
                .OrderByDescending(row => row.Device.IsPrimary)
                .ThenByDescending(row => row.Device.LastHeartbeatUtc)
                .First()
                .Device;
            activityByEmployee.TryGetValue(emp.Id, out var activity);
            var fullName = $"{emp.FirstName} {emp.LastName}".Trim();
            var departmentName = sample.DepartmentName;
            designations.TryGetValue(emp.DesignationId ?? 0, out var designationName);

            if (!string.IsNullOrWhiteSpace(department)
                && !Contains(departmentName, department.Trim()))
                continue;

            if (!string.IsNullOrWhiteSpace(search))
            {
                var needle = search.Trim();
                if (!Contains(fullName, needle)
                    && !Contains(emp.EmployeeCode, needle)
                    && !Contains(departmentName, needle))
                    continue;
            }

            if (!await CanViewEmployeePublicIdAsync(emp.PublicId, cancellationToken)
                && !CanViewOrganization())
                continue;

            var online = primary.LastHeartbeatUtc is DateTime hb && hb >= DateTime.UtcNow.AddMinutes(-5);
            result.Add(new EmsBridgeEmployeeRowDto(
                emp.PublicId,
                EmsEmployeeId: null,
                emp.EmployeeCode,
                fullName,
                departmentName,
                designationName,
                primary.MachineName,
                primary.LocalIp,
                activity?.First.ToString("HH:mm"),
                activity?.Last.ToString("HH:mm"),
                activity?.TotalSeconds ?? 0,
                activity is null ? null : FormatDuration(activity.TotalSeconds),
                0,
                0,
                online && primary.IsAuthorized ? "Online" : "Offline"));
        }

        return result
            .OrderBy(row => row.FullName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    async Task<EmsBridgeUsagePayloadDto> BuildNativeUsageAsync(
        DateOnly startDate,
        DateOnly endDate,
        string? department,
        string? search,
        string? category,
        string? device,
        CancellationToken cancellationToken)
    {
        var companyId = RequireCompanyId();
        var startUtc = startDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var endUtc = endDate.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

        var raw = await (
            from metric in db.EmsActivityMetrics.IgnoreQueryFilters().AsNoTracking()
            join emp in db.Employees.IgnoreQueryFilters().AsNoTracking() on metric.EmployeeId equals emp.Id
            join dept in db.Departments.IgnoreQueryFilters().AsNoTracking() on emp.DepartmentId equals dept.Id into deptJoin
            from dept in deptJoin.DefaultIfEmpty()
            join deviceRow in db.EmsDevices.IgnoreQueryFilters().AsNoTracking() on metric.DeviceId equals deviceRow.Id into deviceJoin
            from deviceRow in deviceJoin.DefaultIfEmpty()
            where metric.CompanyId == companyId
                  && !metric.IsDeleted
                  && emp.CompanyId == companyId
                  && !emp.IsDeleted
                  && metric.TimestampUtc >= startUtc
                  && metric.TimestampUtc < endUtc
            select new
            {
                emp.PublicId,
                emp.EmployeeCode,
                FullName = (emp.FirstName + " " + emp.LastName).Trim(),
                DepartmentName = dept != null ? dept.Name : null,
                metric.AppName,
                metric.Domain,
                metric.Category,
                metric.UserActiveSeconds,
                metric.TimestampUtc,
                DeviceName = deviceRow != null ? deviceRow.MachineName : null,
            }).ToListAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(department))
        {
            var deptNeedle = department.Trim();
            raw = raw.Where(row => Contains(row.DepartmentName, deptNeedle)).ToList();
        }

        var canViewOrg = CanViewOrganization();
        if (!canViewOrg)
        {
            var allowedPublicIds = new HashSet<Guid>();
            foreach (var publicId in raw.Select(row => row.PublicId).Distinct())
            {
                if (await CanViewEmployeePublicIdAsync(publicId, cancellationToken))
                    allowedPublicIds.Add(publicId);
            }
            raw = raw.Where(row => allowedPublicIds.Contains(row.PublicId)).ToList();
        }

        bool MatchesSearch(params string?[] values)
        {
            if (string.IsNullOrWhiteSpace(search))
                return true;
            var needle = search.Trim();
            return values.Any(value => Contains(value, needle));
        }

        bool MatchesDevice(string? deviceName) =>
            string.IsNullOrWhiteSpace(device)
            || Contains(deviceName, device.Trim());

        bool MatchesCategory(string? value) =>
            string.IsNullOrWhiteSpace(category)
            || string.Equals(value?.Trim(), category.Trim(), StringComparison.OrdinalIgnoreCase)
            || ClassifyCategory(value).Equals(ClassifyCategory(category), StringComparison.OrdinalIgnoreCase);

        var applications = raw
            .Where(row => !string.IsNullOrWhiteSpace(row.AppName))
            .Where(row => MatchesCategory(row.Category))
            .Where(row => MatchesDevice(row.DeviceName))
            .Where(row => MatchesSearch(row.AppName, row.EmployeeCode, row.FullName))
            .GroupBy(row => new
            {
                EmpCode = row.EmployeeCode.Trim().ToUpperInvariant(),
                Application = row.AppName!.Trim().ToUpperInvariant(),
                Category = (string.IsNullOrWhiteSpace(row.Category) ? "Neutral" : row.Category).Trim().ToUpperInvariant(),
            })
            .Select(group =>
            {
                var sample = group.First();
                var seconds = group.Sum(row => (long)Math.Max(1, (int)row.UserActiveSeconds));
                return new EmsBridgeUsageApplicationRowDto(
                    sample.PublicId,
                    sample.EmployeeCode,
                    sample.FullName,
                    sample.DepartmentName,
                    sample.AppName!.Trim(),
                    sample.AppName.Trim(),
                    string.IsNullOrWhiteSpace(sample.Category) ? "Neutral" : sample.Category.Trim(),
                    group.Select(row => row.DeviceName)
                        .Where(value => !string.IsNullOrWhiteSpace(value))
                        .GroupBy(value => value!, StringComparer.OrdinalIgnoreCase)
                        .OrderByDescending(item => item.Count())
                        .Select(item => item.Key)
                        .FirstOrDefault(),
                    seconds,
                    group.Min(row => row.TimestampUtc).ToString("HH:mm"),
                    group.Max(row => row.TimestampUtc).ToString("HH:mm"),
                    group.Count());
            })
            .OrderByDescending(row => row.TotalSeconds)
            .ThenBy(row => row.Application, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var websites = raw
            .Where(row => !string.IsNullOrWhiteSpace(row.Domain))
            .Where(row => MatchesCategory(row.Category))
            .Where(row => MatchesDevice(row.DeviceName))
            .Where(row => MatchesSearch(row.Domain, row.EmployeeCode, row.FullName))
            .GroupBy(row => new
            {
                EmpCode = row.EmployeeCode.Trim().ToUpperInvariant(),
                Domain = row.Domain!.Trim().ToUpperInvariant(),
                Category = (string.IsNullOrWhiteSpace(row.Category) ? "Neutral" : row.Category).Trim().ToUpperInvariant(),
            })
            .Select(group =>
            {
                var sample = group.First();
                var seconds = group.Sum(row => (long)Math.Max(1, (int)row.UserActiveSeconds));
                return new EmsBridgeUsageWebsiteRowDto(
                    sample.PublicId,
                    sample.EmployeeCode,
                    sample.FullName,
                    sample.DepartmentName,
                    sample.Domain!.Trim(),
                    string.IsNullOrWhiteSpace(sample.Category) ? "Neutral" : sample.Category.Trim(),
                    group.Select(row => row.DeviceName)
                        .Where(value => !string.IsNullOrWhiteSpace(value))
                        .GroupBy(value => value!, StringComparer.OrdinalIgnoreCase)
                        .OrderByDescending(item => item.Count())
                        .Select(item => item.Key)
                        .FirstOrDefault(),
                    seconds,
                    group.Count(),
                    group.Min(row => row.TimestampUtc).ToString("HH:mm"),
                    group.Max(row => row.TimestampUtc).ToString("HH:mm"));
            })
            .OrderByDescending(row => row.TotalSeconds)
            .ThenBy(row => row.Domain, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var productiveAppSeconds = applications
            .Where(row => ClassifyCategory(row.Category) == "productive")
            .Sum(row => row.TotalSeconds);

        var summary = new EmsBridgeUsageSummaryDto(
            applications.Select(row => row.Application).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            applications.Sum(row => row.TotalSeconds),
            productiveAppSeconds,
            websites.Select(row => row.Domain).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            websites.Sum(row => row.TotalSeconds));

        return new EmsBridgeUsagePayloadDto(
            startDate.ToString("yyyy-MM-dd"),
            endDate.ToString("yyyy-MM-dd"),
            summary,
            applications,
            websites);
    }

    static string FormatDuration(long totalSeconds)
    {
        if (totalSeconds <= 0)
            return "0m";
        var ts = TimeSpan.FromSeconds(totalSeconds);
        if (ts.TotalHours >= 1)
            return $"{(int)ts.TotalHours}h {ts.Minutes}m";
        return $"{ts.Minutes}m";
    }

    static string ClassifyCategory(string? category)
    {
        if (string.IsNullOrWhiteSpace(category))
            return "neutral";
        if (category.Contains("unproduct", StringComparison.OrdinalIgnoreCase)
            || category.Contains("non-product", StringComparison.OrdinalIgnoreCase))
            return "non";
        if (category.Contains("productive", StringComparison.OrdinalIgnoreCase))
            return "productive";
        return "neutral";
    }

    async Task SyncMappingsFromTrackerAsync(
        IReadOnlyList<EmsMasterTrackerEmployeeRow> trackerRows,
        long companyId,
        CancellationToken cancellationToken)
    {
        var changed = false;
        foreach (var row in trackerRows)
        {
            if (string.IsNullOrWhiteSpace(row.EmpCode) || row.EmployeeId <= 0)
                continue;

            var code = row.EmpCode.Trim();
            var employee = await db.Employees.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    e => e.CompanyId == companyId && !e.IsDeleted && e.EmployeeCode == code,
                    cancellationToken);
            if (employee is null)
            {
                employee = await db.Employees.IgnoreQueryFilters()
                    .FirstOrDefaultAsync(
                        e => e.CompanyId == companyId && !e.IsDeleted
                            && e.EmployeeCode.ToUpper() == code.ToUpperInvariant(),
                        cancellationToken);
            }

            // Never auto-create HRMS employees from EMS tracker rows (access management uses real HRMS roster only).
            if (employee is null)
                continue;

            // Unique index UX_ems_EmployeeMapping_CompanyEmsEmployee is (CompanyId, EmsEmployeeId).
            var byEmsId = await db.EmsEmployeeMappings.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    m => m.CompanyId == companyId && m.EmsEmployeeId == row.EmployeeId,
                    cancellationToken);

            var byEmployeeId = await db.EmsEmployeeMappings.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    m => m.CompanyId == companyId && m.EmployeeId == employee.Id && m.IsActive && !m.IsDeleted,
                    cancellationToken);

            if (byEmsId is not null)
            {
                if (byEmsId.EmployeeId != employee.Id
                    || byEmsId.IsDeleted
                    || !byEmsId.IsActive
                    || !string.Equals(byEmsId.EmployeeCode, employee.EmployeeCode, StringComparison.OrdinalIgnoreCase))
                {
                    byEmsId.EmployeeId = employee.Id;
                    byEmsId.EmployeeCode = employee.EmployeeCode;
                    byEmsId.IsActive = true;
                    byEmsId.IsDeleted = false;
                    byEmsId.ModifiedDate = DateTime.UtcNow;
                    changed = true;
                }

                // Same HRMS employee had a different EMS id mapping — retire the duplicate row.
                if (byEmployeeId is not null && byEmployeeId.Id != byEmsId.Id)
                {
                    byEmployeeId.IsActive = false;
                    byEmployeeId.IsDeleted = true;
                    byEmployeeId.ModifiedDate = DateTime.UtcNow;
                    changed = true;
                }

                continue;
            }

            if (byEmployeeId is null)
            {
                db.EmsEmployeeMappings.Add(new EmsEmployeeMapping
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = companyId,
                    EmployeeId = employee.Id,
                    EmsEmployeeId = row.EmployeeId,
                    EmployeeCode = employee.EmployeeCode,
                    IsActive = true,
                    CreatedDate = DateTime.UtcNow,
                });
                changed = true;
            }
            else if (byEmployeeId.EmsEmployeeId != row.EmployeeId
                     || !string.Equals(byEmployeeId.EmployeeCode, employee.EmployeeCode, StringComparison.OrdinalIgnoreCase))
            {
                byEmployeeId.EmsEmployeeId = row.EmployeeId;
                byEmployeeId.EmployeeCode = employee.EmployeeCode;
                byEmployeeId.ModifiedDate = DateTime.UtcNow;
                changed = true;
            }
        }

        if (!changed)
            return;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Concurrent sync or pre-existing unique conflicts must not 500 Screenshots / Activity.
            foreach (var entry in db.ChangeTracker.Entries<EmsEmployeeMapping>().ToList())
                entry.State = EntityState.Detached;
        }
    }

    static (string FirstName, string LastName) SplitPersonName(string? fullName, string fallbackCode)
    {
        var trimmed = (fullName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
            return (fallbackCode, "EMS");

        var parts = trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 1)
            return (parts[0], "EMS");
        return (parts[0], string.Join(' ', parts.Skip(1)));
    }

    async Task UpsertMappingByCodeAsync(
        long companyId,
        Employee employee,
        string empCode,
        int? emsEmployeeId,
        CancellationToken cancellationToken)
    {
        if (emsEmployeeId is > 0)
        {
            var byEms = await db.EmsEmployeeMappings.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    row => row.CompanyId == companyId && row.EmsEmployeeId == emsEmployeeId.Value,
                    cancellationToken);
            if (byEms is not null)
            {
                byEms.EmployeeId = employee.Id;
                byEms.EmployeeCode = empCode;
                byEms.IsActive = true;
                byEms.IsDeleted = false;
                byEms.ModifiedDate = DateTime.UtcNow;
                await db.SaveChangesAsync(cancellationToken);
                return;
            }
        }

        var mapping = await db.EmsEmployeeMappings.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                row => row.CompanyId == companyId && row.EmployeeId == employee.Id && row.IsActive && !row.IsDeleted,
                cancellationToken);
        if (mapping is null)
        {
            if (emsEmployeeId is null or <= 0)
                return;
            db.EmsEmployeeMappings.Add(new EmsEmployeeMapping
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                EmployeeId = employee.Id,
                EmsEmployeeId = emsEmployeeId.Value,
                EmployeeCode = empCode,
                IsActive = true,
                CreatedDate = DateTime.UtcNow,
            });
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        if (emsEmployeeId is > 0 && mapping.EmsEmployeeId != emsEmployeeId)
        {
            mapping.EmsEmployeeId = emsEmployeeId.Value;
            mapping.ModifiedDate = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    static bool Contains(string? value, string needle) =>
        !string.IsNullOrWhiteSpace(value)
        && value.Contains(needle, StringComparison.OrdinalIgnoreCase);
}