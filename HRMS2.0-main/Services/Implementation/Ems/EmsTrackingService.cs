using System.Security.Cryptography;
using System.Text;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Ems;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Ems;

public sealed class EmsAccessException(string message) : Exception(message);

public sealed class EmsTrackingService(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    CurrentEmployeeResolver employees,
    EmsScreenshotFileStore files) : IEmsTrackingService
{
    const string DefaultNotice =
        "This company-owned device records the active application, site, and an occasional screenshot during the work window. Keystrokes are not recorded.";

    static readonly string[] Roles = ["MEMBER", "TEAM_LEAD", "MANAGER", "HR_ADMIN", "SUPER_ADMIN"];

    static readonly (string Key, string Label)[] Menus =
    [
        ("me", "My activity"),
        ("team", "Team activity"),
        ("organization", "Company activity"),
        ("screenshots", "Screenshots"),
        ("devices", "Computers"),
        ("settings", "Tracking setup"),
    ];

    static readonly (string Kind, string Pattern, string Category, decimal Weight)[] DefaultCategories =
    [
        ("App", "excel", "Productive", 1m),
        ("App", "word", "Productive", 1m),
        ("App", "outlook", "Productive", 1m),
        ("App", "teams", "Productive", 1m),
        ("App", "visual studio", "Productive", 1m),
        ("App", "code", "Productive", 1m),
        ("Site", "youtube", "Unproductive", 0m),
        ("Site", "facebook", "Unproductive", 0m),
        ("Site", "instagram", "Unproductive", 0m),
        ("Site", "netflix", "Unproductive", 0m),
    ];

    public async Task<EmsMenuDto> GetMenuAsync(CancellationToken cancellationToken)
    {
        var access = await AccessAsync(cancellationToken);
        var items = Menus
            .Where(menu => access.Menu.Contains(menu.Key))
            .Select(menu => new EmsMenuItemDto(menu.Key, menu.Label))
            .ToList();
        return new EmsMenuDto(access.Policy.Enabled, access.Policy.SelfView, access.Policy.NoticeText, items);
    }

    public async Task<EmsBoardDto> GetBoardAsync(string scope, DateOnly date, int offsetMinutes, CancellationToken cancellationToken)
    {
        var set = await ResolveScopeAsync(scope, cancellationToken);
        var (start, end) = DayRange(date, offsetMinutes, set.Policy);
        var people = await LoadPeopleAsync(set, cancellationToken);
        var ids = people.Select(person => person.Id).ToList();
        var activity = ids.Count == 0
            ? []
            : await db.EmsActivityMinutes.IgnoreQueryFilters().AsNoTracking()
                .Where(row => row.CompanyId == set.CompanyId && !row.IsDeleted
                    && row.TimestampUtc >= start && row.TimestampUtc < end
                    && ids.Contains(row.EmployeeId))
                .Select(row => new ActivitySlice(row.EmployeeId, row.UserActiveSeconds, row.AppName, row.Category))
                .ToListAsync(cancellationToken);
        var shots = ids.Count == 0
            ? []
            : await db.EmsScreenshots.IgnoreQueryFilters().AsNoTracking()
                .Where(row => row.CompanyId == set.CompanyId && !row.IsDeleted
                    && row.CapturedAtUtc >= start && row.CapturedAtUtc < end
                    && ids.Contains(row.EmployeeId))
                .GroupBy(row => row.EmployeeId)
                .Select(group => new CountSlice(group.Key, group.Count()))
                .ToListAsync(cancellationToken);
        var devices = ids.Count == 0
            ? []
            : await db.EmsDevices.IgnoreQueryFilters().AsNoTracking()
                .Where(row => row.CompanyId == set.CompanyId && !row.IsDeleted && ids.Contains(row.EmployeeId))
                .Select(row => new DeviceSlice(row.EmployeeId, row.LastHeartbeatUtc))
                .ToListAsync(cancellationToken);

        var onlineAfter = DateTime.UtcNow.AddMinutes(-5);
        double weightedTotal = 0;
        var rows = people.Select(person =>
        {
            var mine = activity.Where(row => row.EmployeeId == person.Id).ToList();
            var active = mine.Sum(row => row.ActiveSeconds);
            var idle = Math.Max(0, mine.Count * 60 - active);
            var productive = mine.Where(row => IsProductive(row.Category)).Sum(row => row.ActiveSeconds);
            var weighted = mine.Sum(row => row.ActiveSeconds * CategoryWeight(row.Category));
            weightedTotal += weighted;
            var apps = mine.Select(row => row.AppName).Where(name => !string.IsNullOrWhiteSpace(name)).Distinct(StringComparer.OrdinalIgnoreCase).Count();
            var shotCount = shots.FirstOrDefault(row => row.EmployeeId == person.Id)?.Count ?? 0;
            DateTime? lastSeen = null;
            foreach (var device in devices)
            {
                if (device.EmployeeId != person.Id || device.LastSeenUtc is not DateTime seen)
                    continue;
                if (lastSeen is null || seen > lastSeen)
                    lastSeen = seen;
            }
            return new EmsPersonRowDto(
                person.PublicId,
                person.Name,
                person.Code,
                person.Department,
                active,
                idle,
                productive,
                apps,
                shotCount,
                lastSeen is not null && lastSeen >= onlineAfter,
                lastSeen,
                Score(active, weighted));
        }).OrderByDescending(row => row.ActiveSeconds).ThenBy(row => row.Name).ToList();

        string? hint = set.Scope switch
        {
            "team" when set.ReportCount == 0 => "You have no direct or secondary reports. People who report to you will appear here.",
            "me" when rows.Count == 0 => "No employee profile is linked to your user.",
            _ => null,
        };

        return new EmsBoardDto(
            set.Scope,
            date.ToString("yyyy-MM-dd"),
            set.Policy.Enabled,
            set.Policy.NoticeText,
            WorkWindow(set.Policy),
            hint,
            rows.Sum(row => row.ActiveSeconds),
            rows.Sum(row => row.IdleSeconds),
            rows.Sum(row => row.ProductiveSeconds),
            rows.Count(row => row.Online),
            Score(rows.Sum(row => row.ActiveSeconds), weightedTotal),
            rows);
    }

    public async Task<EmsTimelineDto> GetTimelineAsync(
        string scope,
        DateOnly date,
        int offsetMinutes,
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        var set = await ResolveScopeAsync(scope, cancellationToken);
        var person = await RequirePersonAsync(set, employeeId, cancellationToken);
        var (start, end) = DayRange(date, offsetMinutes, set.Policy);
        var samples = await db.EmsActivityMinutes.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.CompanyId == set.CompanyId && !row.IsDeleted
                && row.EmployeeId == person.Id
                && row.TimestampUtc >= start && row.TimestampUtc < end)
            .OrderBy(row => row.TimestampUtc)
            .Take(1440)
            .Select(row => new EmsSampleDto(row.TimestampUtc, row.UserActiveSeconds, row.AppName, row.Domain, row.WindowTitle, row.Category))
            .ToListAsync(cancellationToken);
        var apps = samples
            .GroupBy(row => (Name: row.AppName?.Trim() ?? "", Domain: row.Domain?.Trim() ?? ""))
            .Where(group => group.Key.Name.Length > 0 || group.Key.Domain.Length > 0)
            .Select(group => new EmsAppRowDto(
                group.Key.Name.Length == 0 ? group.Key.Domain : group.Key.Name,
                group.Key.Domain.Length == 0 ? null : group.Key.Domain,
                group.Sum(row => row.ActiveSeconds),
                group.Select(row => row.Category).FirstOrDefault(category => !string.IsNullOrWhiteSpace(category))))
            .OrderByDescending(row => row.Seconds)
            .Take(40)
            .ToList();
        return new EmsTimelineDto(person.PublicId, person.Name, person.Code, samples, apps);
    }

    public async Task<IReadOnlyList<EmsScreenshotDto>> GetScreenshotsAsync(
        string scope,
        DateOnly date,
        int offsetMinutes,
        Guid? employeeId,
        CancellationToken cancellationToken)
    {
        var set = await ResolveScopeAsync(scope, cancellationToken);
        if (!set.Menu.Contains("screenshots"))
            throw new EmsAccessException("Screenshots are turned off for your role.");
        long? onlyId = null;
        if (employeeId is Guid requested)
            onlyId = (await RequirePersonAsync(set, requested, cancellationToken)).Id;
        var (start, end) = DayRange(date, offsetMinutes, set.Policy);
        var allowed = set.AllCompany ? null : set.Ids.ToList();
        var shotQuery = db.EmsScreenshots.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.CompanyId == set.CompanyId && !row.IsDeleted
                && row.CapturedAtUtc >= start && row.CapturedAtUtc < end
                && (onlyId == null || row.EmployeeId == onlyId));
        if (allowed is not null)
            shotQuery = shotQuery.Where(row => allowed.Contains(row.EmployeeId));
        var shots = await shotQuery
            .OrderByDescending(row => row.CapturedAtUtc)
            .Take(200)
            .Select(row => new { row.Id, row.PublicId, row.EmployeeId, row.CapturedAtUtc, row.RelativePath, row.Blurred })
            .ToListAsync(cancellationToken);
        var employeeIds = shots.Select(row => row.EmployeeId).Distinct().ToList();
        var names = await NamesAsync(set.CompanyId, employeeIds, cancellationToken);
        var shotIds = shots.Select(row => row.Id).ToList();
        var views = shotIds.Count == 0
            ? new Dictionary<long, int>()
            : await db.EmsScreenshotViews.IgnoreQueryFilters().AsNoTracking()
                .Where(row => shotIds.Contains(row.ScreenshotId) && !row.IsDeleted)
                .GroupBy(row => row.ScreenshotId)
                .Select(group => new { group.Key, Count = group.Count() })
                .ToDictionaryAsync(row => row.Key, row => row.Count, cancellationToken);
        return shots.Select(row =>
        {
            names.TryGetValue(row.EmployeeId, out var person);
            views.TryGetValue(row.Id, out var viewCount);
            return new EmsScreenshotDto(
                row.PublicId,
                person?.PublicId ?? Guid.Empty,
                person?.Name ?? "Employee",
                person?.Code ?? "",
                row.CapturedAtUtc,
                row.RelativePath,
                row.Blurred,
                viewCount);
        }).ToList();
    }

    public async Task<EmsScreenshotDto> OpenScreenshotAsync(Guid id, CancellationToken cancellationToken)
    {
        var access = await AccessAsync(cancellationToken);
        var shot = await RequireVisibleScreenshotAsync(access, id, cancellationToken);
        if (currentUser.UserId is long viewerId)
        {
            db.EmsScreenshotViews.Add(new EmsScreenshotView
            {
                CompanyId = access.CompanyId,
                ScreenshotId = shot.Id,
                ViewerUserId = viewerId,
                ViewedAtUtc = DateTime.UtcNow,
            });
            await db.SaveChangesAsync(cancellationToken);
        }
        var names = await NamesAsync(access.CompanyId, [shot.EmployeeId], cancellationToken);
        names.TryGetValue(shot.EmployeeId, out var person);
        var viewCount = await db.EmsScreenshotViews.IgnoreQueryFilters().CountAsync(
            row => row.ScreenshotId == shot.Id && !row.IsDeleted, cancellationToken);
        return new EmsScreenshotDto(
            shot.PublicId,
            person?.PublicId ?? Guid.Empty,
            person?.Name ?? "Employee",
            person?.Code ?? "",
            shot.CapturedAtUtc,
            shot.RelativePath,
            shot.Blurred,
            viewCount);
    }

    public async Task<EmsScreenshotFile?> OpenScreenshotFileAsync(Guid id, CancellationToken cancellationToken)
    {
        var access = await AccessAsync(cancellationToken);
        var shot = await RequireVisibleScreenshotAsync(access, id, cancellationToken);
        return files.Open(shot.RelativePath);
    }

    public async Task<EmsDevicesDto> GetDevicesAsync(CancellationToken cancellationToken)
    {
        var access = await AccessAsync(cancellationToken);
        if (!access.Menu.Contains("devices"))
            throw new EmsAccessException("Devices are limited to super admins.");
        var onlineAfter = DateTime.UtcNow.AddMinutes(-5);
        var devices = await db.EmsDevices.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.CompanyId == access.CompanyId && !row.IsDeleted)
            .OrderByDescending(row => row.LastHeartbeatUtc)
            .ToListAsync(cancellationToken);
        var names = await NamesAsync(access.CompanyId, devices.Select(row => row.EmployeeId).Distinct().ToList(), cancellationToken);
        var rows = devices.Select(row =>
        {
            names.TryGetValue(row.EmployeeId, out var person);
            return new EmsDeviceRowDto(
                row.PublicId,
                person?.PublicId ?? Guid.Empty,
                person?.Name ?? "Employee",
                person?.Code ?? "",
                row.MachineName,
                row.AgentVersion,
                row.LastHeartbeatUtc,
                row.LastHeartbeatUtc is not null && row.LastHeartbeatUtc >= onlineAfter,
                row.IsAuthorized,
                row.OsVersion,
                row.LocalIp);
        }).ToList();
        return new EmsDevicesDto(access.IsSuper, rows);
    }

    public async Task<EmsDeviceRowDto> UpdateDeviceAsync(Guid id, EmsDeviceUpdateDto request, CancellationToken cancellationToken)
    {
        var access = await AccessAsync(cancellationToken);
        if (!access.IsSuper)
            throw new EmsAccessException("Only a super admin can change device authorization.");
        var device = await db.EmsDevices.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.PublicId == id && row.CompanyId == access.CompanyId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Device was not found.");
        device.IsAuthorized = request.IsAuthorized;
        await db.SaveChangesAsync(cancellationToken);
        var names = await NamesAsync(access.CompanyId, [device.EmployeeId], cancellationToken);
        names.TryGetValue(device.EmployeeId, out var person);
        var onlineAfter = DateTime.UtcNow.AddMinutes(-5);
        return new EmsDeviceRowDto(
            device.PublicId,
            person?.PublicId ?? Guid.Empty,
            person?.Name ?? "Employee",
            person?.Code ?? "",
            device.MachineName,
            device.AgentVersion,
            device.LastHeartbeatUtc,
            device.LastHeartbeatUtc is not null && device.LastHeartbeatUtc >= onlineAfter,
            device.IsAuthorized,
            device.OsVersion,
            device.LocalIp);
    }

    public async Task<EmsSettingsDto> GetSettingsAsync(CancellationToken cancellationToken)
    {
        var access = await AccessAsync(cancellationToken);
        if (!access.Menu.Contains("settings"))
            throw new EmsAccessException("EMS configuration is limited to HR and super admins.");
        return await SettingsAsync(access, cancellationToken);
    }

    public async Task<EmsSettingsDto> SaveSettingsAsync(EmsSettingsDto request, CancellationToken cancellationToken)
    {
        var access = await AccessAsync(cancellationToken);
        if (!access.IsSuper && !access.IsHr)
            throw new EmsAccessException("Only HR or a super admin can change EMS configuration.");
        var policy = access.Policy;
        var input = request.Policy ?? new EmsPolicyDto();
        policy.Enabled = input.Enabled;
        policy.SelfView = input.SelfView;
        policy.BlurScreenshots = input.BlurScreenshots;
        policy.TrackWeekends = input.TrackWeekends;
        policy.RetentionDays = Math.Clamp(input.RetentionDays, 1, 3650);
        policy.IdleThresholdSeconds = Math.Clamp(input.IdleThresholdSeconds, 30, 3600);
        policy.ScreenshotIntervalSeconds = Math.Clamp(input.ScreenshotIntervalSeconds, 30, 900);
        policy.ScreenshotsPerInterval = Math.Clamp(input.ScreenshotsPerInterval <= 0 ? 5 : input.ScreenshotsPerInterval, 1, 5);
        policy.WorkdayStartMinutes = Math.Clamp(input.WorkdayStartMinutes, 0, 1439);
        policy.WorkdayEndMinutes = Math.Clamp(input.WorkdayEndMinutes, 0, 1439);
        if (policy.WorkdayEndMinutes <= policy.WorkdayStartMinutes)
            throw new InvalidOperationException("The work window must end after it starts.");
        policy.NoticeText = Clip(input.NoticeText, 1000);
        policy.ModifiedDate = DateTime.UtcNow;

        var incomingGrants = request.Grants ?? [];
        var grants = await db.EmsMenuGrants.IgnoreQueryFilters()
            .Where(row => row.CompanyId == access.CompanyId && !row.IsDeleted)
            .ToListAsync(cancellationToken);
        foreach (var grant in grants)
        {
            var match = incomingGrants.FirstOrDefault(row =>
                string.Equals(row.RoleKey, grant.RoleKey, StringComparison.OrdinalIgnoreCase)
                && string.Equals(row.MenuKey, grant.MenuKey, StringComparison.OrdinalIgnoreCase));
            grant.IsEnabled = match?.IsEnabled == true && Ceiling(grant.RoleKey, grant.MenuKey);
        }

        await UpsertVisibilityGrantsAsync(access.CompanyId, request.VisibilityGrants, cancellationToken);

        var existing = await db.EmsCategories.IgnoreQueryFilters()
            .Where(row => row.CompanyId == access.CompanyId && !row.IsDeleted)
            .ToListAsync(cancellationToken);
        foreach (var row in existing)
            row.IsDeleted = true;
        foreach (var category in (request.Categories ?? []).Take(100))
        {
            var kind = category.Kind.Equals("Site", StringComparison.OrdinalIgnoreCase) ? "Site" : "App";
            var name = category.Category.Trim();
            if (name is not ("Productive" or "Neutral" or "Unproductive"))
                name = "Neutral";
            var pattern = Clip(category.Pattern, 200);
            if (string.IsNullOrWhiteSpace(pattern))
                continue;
            db.EmsCategories.Add(new EmsCategory
            {
                PublicId = Guid.NewGuid(),
                CompanyId = access.CompanyId,
                Kind = kind,
                Pattern = pattern,
                Category = name,
                Weight = Math.Clamp(category.Weight, 0m, 1m),
                CreatedDate = DateTime.UtcNow,
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        db.ChangeTracker.Clear();
        return await SettingsAsync(await AccessAsync(cancellationToken), cancellationToken);
    }

    public async Task<EmsSettingsDto> RotateEnrollmentKeyAsync(CancellationToken cancellationToken)
    {
        var access = await AccessAsync(cancellationToken);
        if (!access.IsSuper)
            throw new EmsAccessException("Only a super admin can rotate the enrollment key.");
        access.Policy.EnrollmentKey = Guid.NewGuid().ToString("N");
        access.Policy.ModifiedDate = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return await SettingsAsync(access, cancellationToken);
    }

    public Task<EmsAgentConfigDto> GetAgentConfigAsync(string enrollmentKey, CancellationToken cancellationToken) =>
        WithPolicyAsync(enrollmentKey, policy => Task.FromResult(new EmsAgentConfigDto(
            policy.Enabled,
            policy.BlurScreenshots,
            policy.TrackWeekends,
            policy.RetentionDays,
            policy.IdleThresholdSeconds,
            policy.ScreenshotIntervalSeconds,
            Math.Clamp(policy.ScreenshotsPerInterval <= 0 ? 5 : policy.ScreenshotsPerInterval, 1, 5),
            policy.WorkdayStartMinutes,
            policy.WorkdayEndMinutes,
            policy.NoticeText)), cancellationToken);

    public Task<EmsIngestResultDto> IngestHeartbeatAsync(string enrollmentKey, EmsHeartbeatRequest request, CancellationToken cancellationToken) =>
        WithPolicyAsync(enrollmentKey, async policy =>
        {
            if (!policy.Enabled)
                throw new InvalidOperationException("EMS tracking is turned off for this company.");
            var employee = await RequireEmployeeAsync(policy.CompanyId, request.EmployeeCode, cancellationToken);
            await UpsertDeviceAsync(policy, employee.Id, request.MachineName, request.AgentVersion, request.OsVersion, request.LocalIp, requireAuthorized: false, cancellationToken);
            return new EmsIngestResultDto(1);
        }, cancellationToken);

    public Task<EmsIngestResultDto> IngestActivityAsync(string enrollmentKey, EmsActivityIngestRequest request, CancellationToken cancellationToken) =>
        WithPolicyAsync(enrollmentKey, async policy =>
        {
            if (!policy.Enabled)
                throw new InvalidOperationException("EMS tracking is turned off for this company.");
            if (request.Samples.Count > 500)
                throw new InvalidOperationException("Send at most 500 activity samples at a time.");
            var employee = await RequireEmployeeAsync(policy.CompanyId, request.EmployeeCode, cancellationToken);
            var device = await UpsertDeviceAsync(policy, employee.Id, request.MachineName, request.AgentVersion, null, null, requireAuthorized: true, cancellationToken);
            var categories = await db.EmsCategories.IgnoreQueryFilters().AsNoTracking()
                .Where(row => row.CompanyId == policy.CompanyId && !row.IsDeleted)
                .ToListAsync(cancellationToken);
            var earliest = DateTime.UtcNow.AddDays(-policy.RetentionDays);
            var latest = DateTime.UtcNow.AddMinutes(5);
            var accepted = 0;
            foreach (var sample in request.Samples)
            {
                var timestamp = AsUtc(sample.TimestampUtc);
                if (timestamp < earliest || timestamp > latest || IsWeekend(timestamp, policy.TrackWeekends))
                    continue;
                db.EmsActivityMinutes.Add(new EmsActivityMinute
                {
                    CompanyId = policy.CompanyId,
                    EmployeeId = employee.Id,
                    DeviceId = device.Id,
                    TimestampUtc = timestamp,
                    UserActiveSeconds = Math.Clamp(sample.UserActiveSeconds, 0, 60),
                    MachineActiveSeconds = Math.Clamp(sample.MachineActiveSeconds, 0, 60),
                    AppName = Clip(sample.AppName, 150),
                    Domain = Clip(sample.Domain, 255),
                    WindowTitle = Clip(sample.WindowTitle, 300),
                    Category = Classify(sample.AppName, sample.Domain, categories),
                });
                accepted++;
            }
            await db.SaveChangesAsync(cancellationToken);
            return new EmsIngestResultDto(accepted);
        }, cancellationToken);

    public Task<EmsIngestResultDto> IngestScreenshotAsync(string enrollmentKey, EmsScreenshotIngestRequest request, CancellationToken cancellationToken) =>
        WithPolicyAsync(enrollmentKey, async policy =>
        {
            if (!policy.Enabled)
                throw new InvalidOperationException("EMS tracking is turned off for this company.");
            var employee = await RequireEmployeeAsync(policy.CompanyId, request.EmployeeCode, cancellationToken);
            var device = await UpsertDeviceAsync(policy, employee.Id, request.MachineName, null, null, null, requireAuthorized: true, cancellationToken);
            var captured = AsUtc(request.CapturedAtUtc);
            if (captured < DateTime.UtcNow.AddDays(-policy.RetentionDays) || captured > DateTime.UtcNow.AddMinutes(5))
                throw new InvalidOperationException("Screenshot time is outside the retention window.");
            var relative = string.IsNullOrWhiteSpace(request.RelativePath)
                ? $"ingest/{policy.CompanyId}/{captured:yyyy}/{captured:MM}/{Guid.NewGuid():N}.jpg"
                : RequireRelativePath(request.RelativePath);
            if (!string.IsNullOrWhiteSpace(request.ImageBase64))
            {
                byte[] image;
                try
                {
                    image = Convert.FromBase64String(request.ImageBase64);
                }
                catch (FormatException)
                {
                    throw new InvalidOperationException("Screenshot image is not valid base64.");
                }
                await files.SaveAsync(relative, image, cancellationToken);
            }
            db.EmsScreenshots.Add(new EmsScreenshot
            {
                PublicId = Guid.NewGuid(),
                CompanyId = policy.CompanyId,
                EmployeeId = employee.Id,
                DeviceId = device.Id,
                CapturedAtUtc = captured,
                RelativePath = relative,
                Blurred = policy.BlurScreenshots,
            });
            await db.SaveChangesAsync(cancellationToken);
            return new EmsIngestResultDto(1);
        }, cancellationToken);

    async Task<T> WithPolicyAsync<T>(string enrollmentKey, Func<EmsPolicy, Task<T>> action, CancellationToken cancellationToken)
    {
        var supplied = enrollmentKey.Trim();
        if (supplied.Length < 16)
            throw new InvalidOperationException("Enrollment key was not accepted.");
        var candidates = await db.EmsPolicies.IgnoreQueryFilters()
            .Where(row => !row.IsDeleted && row.EnrollmentKey == supplied)
            .ToListAsync(cancellationToken);
        var policy = candidates.FirstOrDefault(row => KeyMatches(row.EnrollmentKey, supplied))
            ?? throw new InvalidOperationException("Enrollment key was not accepted.");
        return await action(policy);
    }

    async Task<EmsSettingsDto> SettingsAsync(Access access, CancellationToken cancellationToken)
    {
        var grants = await db.EmsMenuGrants.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.CompanyId == access.CompanyId && !row.IsDeleted)
            .OrderBy(row => row.RoleKey).ThenBy(row => row.MenuKey)
            .Select(row => new EmsMenuGrantDto { RoleKey = row.RoleKey, MenuKey = row.MenuKey, IsEnabled = row.IsEnabled })
            .ToListAsync(cancellationToken);
        var categories = await db.EmsCategories.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.CompanyId == access.CompanyId && !row.IsDeleted)
            .OrderBy(row => row.Kind).ThenBy(row => row.Pattern)
            .Select(row => new EmsCategoryDto
            {
                Kind = row.Kind,
                Pattern = row.Pattern,
                Category = row.Category,
                Weight = row.Weight,
            })
            .ToListAsync(cancellationToken);
        var policy = access.Policy;
        var visibility = await EnsureVisibilityGrantsAsync(access.CompanyId, cancellationToken);
        return new EmsSettingsDto
        {
            CanEdit = access.IsSuper || access.IsHr,
            EnrollmentKey = access.IsSuper ? policy.EnrollmentKey : null,
            Policy = new EmsPolicyDto
            {
                Enabled = policy.Enabled,
                SelfView = policy.SelfView,
                BlurScreenshots = policy.BlurScreenshots,
                TrackWeekends = policy.TrackWeekends,
                RetentionDays = policy.RetentionDays,
                IdleThresholdSeconds = policy.IdleThresholdSeconds,
                ScreenshotIntervalSeconds = policy.ScreenshotIntervalSeconds,
                ScreenshotsPerInterval = Math.Clamp(policy.ScreenshotsPerInterval <= 0 ? 5 : policy.ScreenshotsPerInterval, 1, 5),
                WorkdayStartMinutes = policy.WorkdayStartMinutes,
                WorkdayEndMinutes = policy.WorkdayEndMinutes,
                NoticeText = policy.NoticeText,
            },
            Grants = grants,
            VisibilityGrants = visibility,
            Categories = categories,
        };
    }

    async Task<Access> AccessAsync(CancellationToken cancellationToken)
    {
        if (currentUser.CompanyId is not long companyId || companyId <= 0)
            throw new EmsAccessException("Your account is not linked to a company.");
        var policy = await EnsurePolicyAsync(companyId, cancellationToken);
        var self = await employees.TryAsync(cancellationToken);
        if (self is not null && self.CompanyId != companyId)
            self = null;
        var roleKeys = RoleKeys();
        var isSuper = currentUser.IsSystemAdmin || roleKeys.Contains("SUPER_ADMIN");
        var isHr = roleKeys.Contains("HR_ADMIN");
        var reportIds = self is null
            ? new List<long>()
            : await db.Employees.IgnoreQueryFilters().AsNoTracking()
                .Where(row => row.CompanyId == companyId && !row.IsDeleted && row.IsActive
                    && (row.ReportingManagerId == self.Id || row.SecondaryManagerId == self.Id))
                .Select(row => row.Id)
                .ToListAsync(cancellationToken);
        var isLead = roleKeys.Contains("TEAM_LEAD") || roleKeys.Contains("MANAGER") || (self?.IsTeamLead ?? false) || reportIds.Count > 0;
        var grants = await db.EmsMenuGrants.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted && row.IsEnabled && roleKeys.Contains(row.RoleKey))
            .Select(row => row.MenuKey)
            .Distinct()
            .ToListAsync(cancellationToken);
        var enabled = grants.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var menu = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (enabled.Contains("me") && self is not null && (policy.SelfView || isHr || isSuper))
            menu.Add("me");
        if (enabled.Contains("team") && (isLead || isHr || isSuper))
            menu.Add("team");
        if (enabled.Contains("organization") && (isHr || isSuper))
            menu.Add("organization");
        var visibility = await EnsureVisibilityGrantsAsync(companyId, cancellationToken);
        var canSeeScreenshots = VisibilityEnabled(visibility, roleKeys, isSuper, isHr, isLead, EmsVisibilityGrant.FeatureScreenshots);
        if (enabled.Contains("screenshots")
            && canSeeScreenshots
            && (menu.Contains("me") || menu.Contains("team") || menu.Contains("organization")))
            menu.Add("screenshots");
        if (enabled.Contains("devices") && isSuper)
            menu.Add("devices");
        if (enabled.Contains("settings") && (isHr || isSuper))
            menu.Add("settings");
        var teamIds = new HashSet<long>(reportIds);
        if (self is not null)
            teamIds.Add(self.Id);
        return new Access(companyId, policy, self, isSuper, isHr, isLead, menu, teamIds, reportIds.Count);
    }

    async Task<ScopeSet> ResolveScopeAsync(string scope, CancellationToken cancellationToken)
    {
        var access = await AccessAsync(cancellationToken);
        var key = scope.Trim().ToLowerInvariant();
        if (key is not ("me" or "team" or "organization"))
            throw new InvalidOperationException("Scope must be me, team, or organization.");
        if (!access.Menu.Contains(key))
            throw new EmsAccessException("This EMS view is turned off for your role.");
        return key switch
        {
            "me" when access.Self is null => throw new EmsAccessException("No employee profile is linked to your user."),
            "me" => ScopeSet.For(access, "me", [access.Self!.Id], 0),
            "team" => ScopeSet.For(access, "team", access.TeamIds, access.ReportCount),
            _ => ScopeSet.Company(access, "organization"),
        };
    }

    async Task<EmsPolicy> EnsurePolicyAsync(long companyId, CancellationToken cancellationToken)
    {
        var policy = await db.EmsPolicies.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.CompanyId == companyId && !row.IsDeleted, cancellationToken);
        if (policy is null)
        {
            policy = new EmsPolicy
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                Enabled = true,
                SelfView = true,
                BlurScreenshots = true,
                RetentionDays = 30,
                IdleThresholdSeconds = 300,
                ScreenshotIntervalSeconds = 300,
                ScreenshotsPerInterval = 5,
                WorkdayStartMinutes = 540,
                WorkdayEndMinutes = 1080,
                NoticeText = DefaultNotice,
                EnrollmentKey = Guid.NewGuid().ToString("N"),
                CreatedDate = DateTime.UtcNow,
            };
            db.EmsPolicies.Add(policy);
            await db.SaveChangesAsync(cancellationToken);
        }

        var grantCount = await db.EmsMenuGrants.IgnoreQueryFilters()
            .CountAsync(row => row.CompanyId == companyId && !row.IsDeleted, cancellationToken);
        if (grantCount == 0)
        {
            foreach (var role in Roles)
            {
                foreach (var menu in Menus)
                {
                    db.EmsMenuGrants.Add(new EmsMenuGrant
                    {
                        CompanyId = companyId,
                        RoleKey = role,
                        MenuKey = menu.Key,
                        IsEnabled = DefaultOn(role, menu.Key),
                        CreatedDate = DateTime.UtcNow,
                    });
                }
            }
            await db.SaveChangesAsync(cancellationToken);
        }

        var categoryCount = await db.EmsCategories.IgnoreQueryFilters()
            .CountAsync(row => row.CompanyId == companyId && !row.IsDeleted, cancellationToken);
        if (categoryCount == 0)
        {
            foreach (var category in DefaultCategories)
            {
                db.EmsCategories.Add(new EmsCategory
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = companyId,
                    Kind = category.Kind,
                    Pattern = category.Pattern,
                    Category = category.Category,
                    Weight = category.Weight,
                    CreatedDate = DateTime.UtcNow,
                });
            }
            await db.SaveChangesAsync(cancellationToken);
        }

        return policy;
    }

    async Task<List<Person>> LoadPeopleAsync(ScopeSet set, CancellationToken cancellationToken)
    {
        var query = db.Employees.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.CompanyId == set.CompanyId && !row.IsDeleted && row.IsActive);
        if (!set.AllCompany)
        {
            var idList = set.Ids.ToList();
            query = query.Where(row => idList.Contains(row.Id));
        }
        var employees = await query
            .OrderBy(row => row.FirstName).ThenBy(row => row.LastName)
            .Select(row => new { row.Id, row.PublicId, row.EmployeeCode, row.FirstName, row.LastName, row.DepartmentId })
            .ToListAsync(cancellationToken);
        var departmentIds = employees.Where(row => row.DepartmentId != null).Select(row => row.DepartmentId!.Value).Distinct().ToList();
        var departments = departmentIds.Count == 0
            ? new Dictionary<long, string>()
            : await db.Departments.IgnoreQueryFilters().AsNoTracking()
                .Where(row => departmentIds.Contains(row.Id))
                .Select(row => new { row.Id, row.Name })
                .ToDictionaryAsync(row => row.Id, row => row.Name, cancellationToken);
        return employees.Select(row => new Person(
            row.Id,
            row.PublicId,
            Display(row.FirstName, row.LastName),
            row.EmployeeCode,
            row.DepartmentId is long departmentId && departments.TryGetValue(departmentId, out var name) ? name : null)).ToList();
    }

    async Task<Person> RequirePersonAsync(ScopeSet set, Guid publicId, CancellationToken cancellationToken)
    {
        var employee = await db.Employees.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.CompanyId == set.CompanyId && !row.IsDeleted && row.PublicId == publicId)
            .Select(row => new { row.Id, row.PublicId, row.EmployeeCode, row.FirstName, row.LastName })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Employee was not found.");
        if (!set.AllCompany && !set.Ids.Contains(employee.Id))
            throw new EmsAccessException("That employee is outside your EMS scope.");
        return new Person(employee.Id, employee.PublicId, Display(employee.FirstName, employee.LastName), employee.EmployeeCode, null);
    }

    async Task<Dictionary<long, Person>> NamesAsync(long companyId, IReadOnlyCollection<long> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
            return [];
        var rows = await db.Employees.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.CompanyId == companyId && ids.Contains(row.Id))
            .Select(row => new { row.Id, row.PublicId, row.EmployeeCode, row.FirstName, row.LastName })
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(
            row => row.Id,
            row => new Person(row.Id, row.PublicId, Display(row.FirstName, row.LastName), row.EmployeeCode, null));
    }

    async Task<Employee> RequireEmployeeAsync(long companyId, string code, CancellationToken cancellationToken)
    {
        var employeeCode = Clip(code, 30) ?? "";
        if (employeeCode.Length == 0)
            throw new InvalidOperationException("Employee code is required.");
        return await db.Employees.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.CompanyId == companyId && !row.IsDeleted && row.EmployeeCode == employeeCode, cancellationToken)
            ?? throw new InvalidOperationException("Employee code was not found in this company.");
    }

    async Task<EmsScreenshot> RequireVisibleScreenshotAsync(Access access, Guid id, CancellationToken cancellationToken)
    {
        if (!access.Menu.Contains("screenshots"))
            throw new EmsAccessException("Screenshots are turned off for your role.");
        var shot = await db.EmsScreenshots.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.PublicId == id && row.CompanyId == access.CompanyId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Screenshot was not found.");
        if (shot.CapturedAtUtc < DateTime.UtcNow.AddDays(-access.Policy.RetentionDays))
            throw new KeyNotFoundException("Screenshot was not found.");
        var set = access.IsHr || access.IsSuper
            ? ScopeSet.Company(access, "organization")
            : access.IsLead
                ? ScopeSet.For(access, "team", access.TeamIds, access.ReportCount)
                : ScopeSet.For(access, "me", access.Self is null ? [] : [access.Self.Id], 0);
        if (!set.AllCompany && !set.Ids.Contains(shot.EmployeeId))
            throw new EmsAccessException("That screenshot is outside your EMS scope.");
        return shot;
    }

    async Task<EmsDevice> UpsertDeviceAsync(
        EmsPolicy policy,
        long employeeId,
        string machineName,
        string? agentVersion,
        string? osVersion,
        string? localIp,
        bool requireAuthorized,
        CancellationToken cancellationToken)
    {
        var machine = Clip(machineName, 100);
        if (string.IsNullOrWhiteSpace(machine))
            throw new InvalidOperationException("Machine name is required.");
        var device = await db.EmsDevices.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.CompanyId == policy.CompanyId && !row.IsDeleted
                && row.EmployeeId == employeeId && row.MachineName == machine, cancellationToken);
        if (device is null)
        {
            device = new EmsDevice
            {
                PublicId = Guid.NewGuid(),
                CompanyId = policy.CompanyId,
                EmployeeId = employeeId,
                MachineName = machine,
                AgentVersion = Clip(agentVersion, 40),
                OsVersion = Clip(osVersion, 100),
                LocalIp = Clip(localIp, 45),
                LastHeartbeatUtc = DateTime.UtcNow,
                IsAuthorized = true,
                CreatedDate = DateTime.UtcNow,
            };
            db.EmsDevices.Add(device);
        }
        else
        {
            device.LastHeartbeatUtc = DateTime.UtcNow;
            if (!string.IsNullOrWhiteSpace(agentVersion))
                device.AgentVersion = Clip(agentVersion, 40);
            if (!string.IsNullOrWhiteSpace(osVersion))
                device.OsVersion = Clip(osVersion, 100);
            if (!string.IsNullOrWhiteSpace(localIp))
                device.LocalIp = Clip(localIp, 45);
        }
        if (requireAuthorized && !device.IsAuthorized)
            throw new InvalidOperationException("This device is not authorized to send activity.");
        await db.SaveChangesAsync(cancellationToken);
        return device;
    }

    HashSet<string> RoleKeys()
    {
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var role in currentUser.Roles)
        {
            var mapped = MapRole(role);
            if (mapped is not null)
                keys.Add(mapped);
        }
        if (currentUser.IsSystemAdmin)
            keys.Add("SUPER_ADMIN");
        if (keys.Count == 0)
            keys.Add("MEMBER");
        return keys;
    }

    static string? MapRole(string name)
    {
        var key = name.Trim().ToUpperInvariant().Replace(' ', '_').Replace('-', '_');
        return key switch
        {
            "SUPER_ADMIN" or "SUPERADMIN" or "SYSTEM_ADMIN" or "SYSTEM_ADMINISTRATOR" or "ADMINISTRATOR" or "ADMIN" or "LOCAL_ADMIN" => "SUPER_ADMIN",
            "HR_ADMIN" or "HRADMIN" or "HR_ADMINISTRATOR" or "HR_EXECUTIVE" or "DEPARTMENT_HEAD" or "HR" => "HR_ADMIN",
            "MANAGER" or "LINE_MANAGER" or "REPORTING_MANAGER" => "MANAGER",
            "TEAM_LEAD" or "TEAMLEAD" => "TEAM_LEAD",
            "MEMBER" or "EMPLOYEE" => "MEMBER",
            _ => null,
        };
    }

    static bool DefaultOn(string role, string menu) => (role, menu) switch
    {
        ("MEMBER", "me" or "screenshots") => true,
        ("TEAM_LEAD" or "MANAGER", "me" or "team" or "screenshots") => true,
        ("HR_ADMIN", "me" or "team" or "organization" or "screenshots" or "settings") => true,
        ("SUPER_ADMIN", _) => true,
        _ => false,
    };

    static bool Ceiling(string role, string menu) => DefaultOn(role, menu) || role == "SUPER_ADMIN";

    static readonly (string Role, string Feature, bool Enabled)[] DefaultVisibilityMatrix =
    [
        (EmsVisibilityGrant.RoleSuperAdmin, EmsVisibilityGrant.FeatureScreenshots, true),
        (EmsVisibilityGrant.RoleSuperAdmin, EmsVisibilityGrant.FeatureAppUsage, true),
        (EmsVisibilityGrant.RoleSuperAdmin, EmsVisibilityGrant.FeatureReports, true),
        (EmsVisibilityGrant.RoleHr, EmsVisibilityGrant.FeatureScreenshots, true),
        (EmsVisibilityGrant.RoleHr, EmsVisibilityGrant.FeatureAppUsage, true),
        (EmsVisibilityGrant.RoleHr, EmsVisibilityGrant.FeatureReports, true),
        (EmsVisibilityGrant.RoleManager, EmsVisibilityGrant.FeatureScreenshots, true),
        (EmsVisibilityGrant.RoleManager, EmsVisibilityGrant.FeatureAppUsage, true),
        (EmsVisibilityGrant.RoleManager, EmsVisibilityGrant.FeatureReports, true),
        (EmsVisibilityGrant.RoleEmployee, EmsVisibilityGrant.FeatureScreenshots, true),
        (EmsVisibilityGrant.RoleEmployee, EmsVisibilityGrant.FeatureAppUsage, true),
        (EmsVisibilityGrant.RoleEmployee, EmsVisibilityGrant.FeatureReports, false),
    ];

    async Task<List<EmsVisibilityGrantDto>> EnsureVisibilityGrantsAsync(long companyId, CancellationToken cancellationToken)
    {
        var rows = await db.EmsVisibilityGrants.IgnoreQueryFilters()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted)
            .ToListAsync(cancellationToken);
        if (rows.Count == 0)
        {
            var now = DateTime.UtcNow;
            foreach (var (role, feature, enabled) in DefaultVisibilityMatrix)
            {
                rows.Add(new EmsVisibilityGrant
                {
                    CompanyId = companyId,
                    RoleKey = role,
                    FeatureKey = feature,
                    IsEnabled = enabled,
                    CreatedDate = now,
                });
            }
            db.EmsVisibilityGrants.AddRange(rows);
            await db.SaveChangesAsync(cancellationToken);
        }

        return rows
            .OrderBy(row => row.RoleKey)
            .ThenBy(row => row.FeatureKey)
            .Select(row => new EmsVisibilityGrantDto
            {
                RoleKey = row.RoleKey,
                FeatureKey = row.FeatureKey,
                IsEnabled = row.IsEnabled,
            })
            .ToList();
    }

    async Task UpsertVisibilityGrantsAsync(long companyId, List<EmsVisibilityGrantDto>? incoming, CancellationToken cancellationToken)
    {
        var existing = await EnsureVisibilityGrantsAsync(companyId, cancellationToken);
        _ = existing;
        var rows = await db.EmsVisibilityGrants.IgnoreQueryFilters()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted)
            .ToListAsync(cancellationToken);
        var allowedRoles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            EmsVisibilityGrant.RoleSuperAdmin,
            EmsVisibilityGrant.RoleHr,
            EmsVisibilityGrant.RoleManager,
            EmsVisibilityGrant.RoleEmployee,
        };
        var allowedFeatures = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            EmsVisibilityGrant.FeatureScreenshots,
            EmsVisibilityGrant.FeatureAppUsage,
            EmsVisibilityGrant.FeatureReports,
        };

        foreach (var item in incoming ?? [])
        {
            if (!allowedRoles.Contains(item.RoleKey) || !allowedFeatures.Contains(item.FeatureKey))
                continue;
            // Super Admin always retains full visibility — cannot be turned off.
            var enabled = string.Equals(item.RoleKey, EmsVisibilityGrant.RoleSuperAdmin, StringComparison.OrdinalIgnoreCase)
                || item.IsEnabled;
            var row = rows.FirstOrDefault(r =>
                string.Equals(r.RoleKey, item.RoleKey, StringComparison.OrdinalIgnoreCase)
                && string.Equals(r.FeatureKey, item.FeatureKey, StringComparison.OrdinalIgnoreCase));
            if (row is null)
            {
                row = new EmsVisibilityGrant
                {
                    CompanyId = companyId,
                    RoleKey = item.RoleKey.Trim().ToUpperInvariant(),
                    FeatureKey = item.FeatureKey.Trim(),
                    IsEnabled = enabled,
                    CreatedDate = DateTime.UtcNow,
                };
                db.EmsVisibilityGrants.Add(row);
                rows.Add(row);
            }
            else
            {
                row.IsEnabled = enabled;
                row.ModifiedDate = DateTime.UtcNow;
            }
        }
    }

    static bool VisibilityEnabled(
        IReadOnlyList<EmsVisibilityGrantDto> grants,
        HashSet<string> roleKeys,
        bool isSuper,
        bool isHr,
        bool isLead,
        string feature)
    {
        if (isSuper)
            return true;

        var viewerRoles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (isHr || roleKeys.Contains("HR_ADMIN"))
            viewerRoles.Add(EmsVisibilityGrant.RoleHr);
        if (isLead || roleKeys.Contains("MANAGER") || roleKeys.Contains("TEAM_LEAD"))
            viewerRoles.Add(EmsVisibilityGrant.RoleManager);
        viewerRoles.Add(EmsVisibilityGrant.RoleEmployee);

        var featureGrants = grants
            .Where(g => string.Equals(g.FeatureKey, feature, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (featureGrants.Count == 0)
            return true;

        return featureGrants.Any(g => g.IsEnabled && viewerRoles.Contains(g.RoleKey));
    }

    static (DateTime Start, DateTime End) DayRange(DateOnly date, int offsetMinutes, EmsPolicy policy)
    {
        var offset = Math.Clamp(offsetMinutes, -840, 840);
        var start = DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc).AddMinutes(offset);
        var end = start.AddDays(1);
        var earliest = DateTime.UtcNow.AddDays(-Math.Clamp(policy.RetentionDays, 1, 3650));
        if (end <= earliest)
            return (earliest, earliest);
        if (start < earliest)
            start = earliest;
        return (start, end);
    }

    static string WorkWindow(EmsPolicy policy) =>
        $"{Minutes(policy.WorkdayStartMinutes)}–{Minutes(policy.WorkdayEndMinutes)} IST";

    static string Minutes(int minutes) => $"{minutes / 60:00}:{minutes % 60:00}";

    static bool IsWeekend(DateTime utc, bool trackWeekends)
    {
        if (trackWeekends)
            return false;
        var ist = utc.AddMinutes(330);
        return ist.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
    }

    static bool IsProductive(string? category) =>
        string.Equals(category, "Productive", StringComparison.OrdinalIgnoreCase);

    static double CategoryWeight(string? category)
    {
        if (IsProductive(category))
            return 1;
        if (string.Equals(category, "Unproductive", StringComparison.OrdinalIgnoreCase)
            || string.Equals(category, "Non-Productive", StringComparison.OrdinalIgnoreCase))
            return 0;
        return 0.5;
    }

    static int Score(int activeSeconds, double weightedSeconds) =>
        activeSeconds <= 0 ? 0 : (int)Math.Round(weightedSeconds * 100.0 / activeSeconds, MidpointRounding.AwayFromZero);

    static string? Classify(string? app, string? domain, IReadOnlyList<EmsCategory> categories)
    {
        var appText = app?.Trim().ToLowerInvariant() ?? "";
        var siteText = domain?.Trim().ToLowerInvariant() ?? "";
        EmsCategory? best = null;
        var bestLength = -1;
        foreach (var category in categories)
        {
            var pattern = category.Pattern.Trim().ToLowerInvariant();
            if (pattern.Length == 0)
                continue;
            var hit = category.Kind.Equals("Site", StringComparison.OrdinalIgnoreCase)
                ? siteText.Contains(pattern, StringComparison.Ordinal)
                : appText.Contains(pattern, StringComparison.Ordinal);
            if (!hit || pattern.Length <= bestLength)
                continue;
            best = category;
            bestLength = pattern.Length;
        }
        return best is null ? null : Clip(best.Category, 30);
    }

    static DateTime AsUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc),
    };

    static string? Clip(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var trimmed = value.Trim();
        return trimmed.Length <= max ? trimmed : trimmed[..max];
    }

    static string RequireRelativePath(string path)
    {
        var trimmed = (path ?? "").Trim().Replace('\\', '/');
        if (trimmed.Length == 0 || trimmed.Length > 500
            || trimmed.Contains("..", StringComparison.Ordinal)
            || trimmed.StartsWith('/')
            || trimmed.Contains(':'))
            throw new InvalidOperationException("Screenshot path must be a relative path. Image bytes are stored as a file, not in SQL.");
        return trimmed;
    }

    static string Display(string first, string? last) =>
        string.Join(' ', new[] { first, last }.Where(part => !string.IsNullOrWhiteSpace(part)));

    static bool KeyMatches(string stored, string supplied)
    {
        var left = Encoding.UTF8.GetBytes(stored);
        var right = Encoding.UTF8.GetBytes(supplied);
        return left.Length == right.Length && CryptographicOperations.FixedTimeEquals(left, right);
    }

    sealed record ActivitySlice(long EmployeeId, int ActiveSeconds, string? AppName, string? Category);
    sealed record CountSlice(long EmployeeId, int Count);
    sealed record DeviceSlice(long EmployeeId, DateTime? LastSeenUtc);
    sealed record Person(long Id, Guid PublicId, string Name, string Code, string? Department);

    sealed record Access(
        long CompanyId,
        EmsPolicy Policy,
        Employee? Self,
        bool IsSuper,
        bool IsHr,
        bool IsLead,
        HashSet<string> Menu,
        HashSet<long> TeamIds,
        int ReportCount);

    sealed record ScopeSet(
        Access Source,
        string Scope,
        bool AllCompany,
        HashSet<long> Ids,
        int ReportCount)
    {
        public long CompanyId => Source.CompanyId;
        public EmsPolicy Policy => Source.Policy;
        public HashSet<string> Menu => Source.Menu;

        public static ScopeSet Company(Access access, string scope) =>
            new(access, scope, true, [], access.ReportCount);

        public static ScopeSet For(Access access, string scope, IEnumerable<long> ids, int reportCount) =>
            new(access, scope, false, ids.ToHashSet(), reportCount);
    }
}
