#nullable enable
using System.Text.Json;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Access;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Access;

/// <summary>
/// Modules a company can switch off from Access Control → Modules. Keys match the sidebar
/// group keys in Frontend/src/roles/hrmsOldSidebar.ts and COMPANY_MODULES in companyModules.ts.
/// Locked modules can never be switched off, so nobody loses the menu they need to undo it.
/// </summary>
public static class CompanyModuleCatalog
{
    public static readonly IReadOnlyList<string> Keys =
    [
        // My Space
        "time",
        "pay",
        "workplace-tools",
        "internal-careers",
        "loans",
        "offboard",
        // Team
        "team-attendance",
        "team-approvals",
        // People
        "recruitment",
        "onboard",
        "global-onboarding",
        "workforce",
        "time-ops",
        "payroll",
        "global-payroll",
        "offboarding",
        // Settings
        "organization",
        "access",
        "time-masters",
        "system",
        // EMS
        "ems",
    ];

    public static readonly IReadOnlySet<string> Locked =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "workforce", "global-payroll", "access" };

    public static bool IsKnown(string key) => Keys.Contains(key, StringComparer.OrdinalIgnoreCase);

    /// <summary>Modules whose screens cannot be switched off one by one.</summary>
    static readonly IReadOnlySet<string> ScreensLocked =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "access" };

    static readonly System.Text.RegularExpressions.Regex ScreenSlug =
        new("^[a-z0-9]+(?:-[a-z0-9]+)*$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>
    /// A screen switch inside a module: "&lt;moduleKey&gt;.&lt;screen-slug&gt;", e.g. "time.my-leave".
    /// The slug comes from the screen's menu name (COMPANY_MODULES / moduleScreenGroups on the web app).
    /// </summary>
    public static bool IsScreenKey(string key)
    {
        if (key.Length > 64) return false;
        var dot = key.IndexOf('.');
        if (dot <= 0 || dot == key.Length - 1) return false;
        var module = key[..dot];
        return IsKnown(module) && !ScreensLocked.Contains(module) && ScreenSlug.IsMatch(key[(dot + 1)..]);
    }
}

public sealed class CompanyModuleService(HrmsDbContext db, ICurrentUserService currentUser) : ICompanyModuleService
{
    const string AuditEntity = "CompanyModule";

    long CompanyId => currentUser.CompanyId ?? throw new InvalidOperationException("Company context is missing.");

    public async Task<IReadOnlyList<CompanyModuleStateDto>> ListAsync(CancellationToken cancellationToken)
    {
        var companyId = CompanyId;
        // Explicit company filter: the tenant query filter is bypassed for system admins.
        var rows = await db.CompanyModuleSettings.AsNoTracking()
            .Where(row => row.CompanyId == companyId)
            .ToListAsync(cancellationToken);
        var names = await NamesAsync(rows.Select(row => row.ModifiedBy ?? row.CreatedBy), cancellationToken);

        var modules = CompanyModuleCatalog.Keys
            .Select(key =>
            {
                var row = rows.FirstOrDefault(item => string.Equals(item.ModuleKey, key, StringComparison.OrdinalIgnoreCase));
                return ToDto(key, row, names);
            });
        // Screen switches exist only once someone has changed them; unlisted screens are on.
        var screens = rows
            .Where(row => CompanyModuleCatalog.IsScreenKey(row.ModuleKey))
            .OrderBy(row => row.ModuleKey, StringComparer.Ordinal)
            .Select(row => ToDto(row.ModuleKey, row, names));
        return modules.Concat(screens).ToList();
    }

    public async Task<CompanyModuleStateDto> SaveAsync(string key, bool isEnabled, CancellationToken cancellationToken)
    {
        if (!CanManage())
            throw new UnauthorizedAccessException("Only a Super Admin can turn modules or screens on or off.");
        var normalized = (key ?? "").Trim().ToLowerInvariant();
        if (!CompanyModuleCatalog.IsKnown(normalized) && !CompanyModuleCatalog.IsScreenKey(normalized))
            throw new KeyNotFoundException("Module or screen was not found.");
        if (!isEnabled && CompanyModuleCatalog.Locked.Contains(normalized))
            throw new InvalidOperationException("This module cannot be turned off.");

        var companyId = CompanyId;
        var row = await db.CompanyModuleSettings
            .FirstOrDefaultAsync(item => item.CompanyId == companyId && item.ModuleKey == normalized, cancellationToken);
        var wasEnabled = row?.IsEnabled ?? true;
        var now = DateTime.UtcNow;
        if (row is null)
        {
            row = new CompanyModuleSetting
            {
                CompanyId = companyId,
                ModuleKey = normalized,
                CreatedDate = now,
                CreatedBy = currentUser.UserId,
            };
            db.CompanyModuleSettings.Add(row);
        }
        row.IsEnabled = isEnabled;
        row.ModifiedDate = now;
        row.ModifiedBy = currentUser.UserId;

        if (wasEnabled != isEnabled)
        {
            db.AuditLogs.Add(new AuditLog
            {
                CompanyId = companyId,
                UserId = currentUser.UserId,
                EntityName = AuditEntity,
                EntityKey = normalized,
                // plt.AuditLog only accepts Insert / Update / Delete (CK_plt_AuditLog_Action);
                // the on/off change itself is in OldValues / NewValues.
                Action = "Update",
                OldValues = JsonSerializer.Serialize(new { isEnabled = wasEnabled }),
                NewValues = JsonSerializer.Serialize(new { isEnabled }),
                CreatedDate = now,
                CreatedBy = currentUser.UserId,
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        var names = await NamesAsync([row.ModifiedBy], cancellationToken);
        return ToDto(normalized, row, names);
    }

    bool CanManage() =>
        currentUser.IsSystemAdmin
        || currentUser.Roles.Any(role => string.Equals(role, "Super Admin", StringComparison.OrdinalIgnoreCase));

    async Task<Dictionary<long, string>> NamesAsync(IEnumerable<long?> ids, CancellationToken cancellationToken)
    {
        var wanted = ids.Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
        if (wanted.Count == 0) return [];
        return await db.Users.AsNoTracking().IgnoreQueryFilters()
            .Where(user => wanted.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.FirstName, cancellationToken);
    }

    static CompanyModuleStateDto ToDto(string key, CompanyModuleSetting? row, IReadOnlyDictionary<long, string> names)
    {
        var by = row?.ModifiedBy ?? row?.CreatedBy;
        return new CompanyModuleStateDto(
            key,
            row?.IsEnabled ?? true,
            !CompanyModuleCatalog.Locked.Contains(key),
            by is long id && names.TryGetValue(id, out var name) ? name : null,
            row?.ModifiedDate ?? row?.CreatedDate);
    }
}
