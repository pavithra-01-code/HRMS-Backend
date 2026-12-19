namespace Hrms.Access;

/// <summary>Legacy Member / ESS rules: only elevated roles open Team, People, and Settings.</summary>
public static class AccessRules
{
    public static readonly string[] ElevatedRoles =
    [
        "Super Admin",
        "HR Admin",
        "Department Head",
        "Team Lead",
        "Reporting Manager",
        "Manager",
        "Line Manager",
        "Asset Custodian",
        "Infrastructure Team",
        "Asset Admin",
        "Asset Approver",
        "Asset Finance Approver",
        "Asset Auditor",
        "Asset Employee"
    ];

    public static readonly string[] TeamManagementRoles =
    [
        "Team Lead",
        "Reporting Manager",
        "Manager",
        "Line Manager"
    ];

    public static readonly string[] PeopleSettingsNavRoles =
    [
        "Super Admin",
        "HR Admin",
        "Department Head"
    ];

    public static bool IsSelfServiceOnly(bool isSystemAdmin, IEnumerable<string>? roles)
    {
        if (isSystemAdmin) return false;
        var list = Normalize(roles);
        if (list.Any(role => ElevatedRoles.Contains(role, StringComparer.OrdinalIgnoreCase)))
            return false;
        return true;
    }

    public static bool IsLineManagerOnly(bool isSystemAdmin, IEnumerable<string>? roles)
    {
        if (isSystemAdmin || IsSelfServiceOnly(isSystemAdmin, roles)) return false;
        var list = Normalize(roles);
        if (!list.Any(role => TeamManagementRoles.Contains(role, StringComparer.OrdinalIgnoreCase)))
            return false;
        return !list.Any(role => PeopleSettingsNavRoles.Contains(role, StringComparer.OrdinalIgnoreCase));
    }

    public static bool IsReportingManagerOnly(bool isSystemAdmin, IEnumerable<string>? roles) =>
        IsLineManagerOnly(isSystemAdmin, roles);

    public static bool HasTeamManagementRole(IEnumerable<string>? roles) =>
        Normalize(roles).Any(role => TeamManagementRoles.Contains(role, StringComparer.OrdinalIgnoreCase));

    /// <summary>Payroll desk APIs (setup / runs / payslips admin). Employee My Payslips is excluded.</summary>
    public static bool IsPayrollOperationsApi(string? path)
    {
        var value = PathOf(path);
        if (value.StartsWith("/api/v1/me/payslips", StringComparison.Ordinal))
            return false;
        return value.StartsWith("/api/v1/payroll-setup", StringComparison.Ordinal)
            || value.StartsWith("/api/v1/payroll-runs", StringComparison.Ordinal)
            || value.StartsWith("/api/v1/payroll-dashboard", StringComparison.Ordinal)
            || value.StartsWith("/api/v1/payroll-oversight", StringComparison.Ordinal)
            || value.StartsWith("/api/v1/payroll-payslips", StringComparison.Ordinal);
    }

    public static bool IsAllowedSelfServiceApi(string? path, string? method)
    {
        var verb = (method ?? "GET").Trim();
        var value = PathOf(path);

        if (value.StartsWith("/health", StringComparison.Ordinal)
            || value.StartsWith("/openapi", StringComparison.Ordinal)
            || value.StartsWith("/swagger", StringComparison.Ordinal)
            || value.Contains("candidate-onboarding-portal", StringComparison.Ordinal)
            || value.StartsWith("/api/v1/auth", StringComparison.Ordinal)
            || value.StartsWith("/api/v1/meta", StringComparison.Ordinal)
            || value.StartsWith("/api/v1/me/profile", StringComparison.Ordinal)
            || value.StartsWith("/api/v1/me/leave", StringComparison.Ordinal)
            || value.StartsWith("/api/v1/spl/me", StringComparison.Ordinal)
            || value.StartsWith("/api/v1/spl/leadership", StringComparison.Ordinal)
            || value.StartsWith("/api/v1/me/payslips", StringComparison.Ordinal)
            || value.StartsWith("/api/v1/me/induction", StringComparison.Ordinal)
            || value.StartsWith("/api/v1/me/careers", StringComparison.Ordinal)
            || value.StartsWith("/api/v1/growth", StringComparison.Ordinal)
            || value.Equals("/api/v1/dashboard/workspace", StringComparison.Ordinal)
            || value.StartsWith("/api/v1/dashboard/celebrations", StringComparison.Ordinal)
            || value.StartsWith("/api/v1/dashboard/recent-activity", StringComparison.Ordinal)
            || value.StartsWith("/api/v1/company-loans/employee", StringComparison.Ordinal)
            || value.StartsWith("/api/v1/company-loans/schedule/preview", StringComparison.Ordinal)
            || (value.StartsWith("/api/v1/company-loans/", StringComparison.Ordinal) && value.EndsWith("/statement", StringComparison.Ordinal))
            || (value.StartsWith("/api/v1/company-loans/", StringComparison.Ordinal) && value.EndsWith("/early-settlement", StringComparison.Ordinal))
            || value.Equals("/api/v1/assets/access-context", StringComparison.Ordinal)
            || value.Equals("/api/v1/assets/lookups", StringComparison.Ordinal)
            || (value.Equals("/api/v1/assets/allocations/filter", StringComparison.Ordinal)
                && verb.Equals("GET", StringComparison.OrdinalIgnoreCase))
            || value.Equals("/api/v1/ems-bridge/enrollment-status", StringComparison.Ordinal)
            || value.StartsWith("/api/v1/ems-bridge/enrollment-status/", StringComparison.Ordinal)
            || (value.Equals("/api/v1/ems-bridge/enrollment-tickets", StringComparison.Ordinal)
                && verb.Equals("POST", StringComparison.OrdinalIgnoreCase))
            || value.Equals("/api/v1/ems-bridge/agent/download", StringComparison.Ordinal)
            || value.Equals("/api/v1/ems-bridge/me/agent", StringComparison.Ordinal)
            || value.StartsWith("/api/v1/ems-bridge/me/agent/", StringComparison.Ordinal))
            return true;

        if (value.StartsWith("/api/v1/me/attendance/team", StringComparison.Ordinal))
            return false;
        if (value.StartsWith("/api/v1/me/attendance", StringComparison.Ordinal))
            return true;

        if (value.Contains("/approve", StringComparison.Ordinal) || value.Contains("/reject", StringComparison.Ordinal))
            return false;
        if (value.StartsWith("/api/v1/assets/requests", StringComparison.Ordinal))
            return true;
        if (value.StartsWith("/api/v1/workplace", StringComparison.Ordinal))
            return true;

        return false;
    }

    public static bool IsAllowedLineManagerApi(string? path, string? method)
    {
        var value = PathOf(path);
        if (value.StartsWith("/api/v1/team", StringComparison.Ordinal))
            return true;
        if (value.StartsWith("/api/v1/me/attendance/team", StringComparison.Ordinal))
            return true;
        // Team Lead / Manager: EMS Employee Access for reportees only (service enforces scope).
        if (value.StartsWith("/api/v1/ems-bridge/employee-access", StringComparison.Ordinal))
            return true;
        if (value.StartsWith("/api/v1/ems", StringComparison.Ordinal)
            && (value.Contains("/menu", StringComparison.Ordinal)
                || value.EndsWith("/menu", StringComparison.Ordinal)))
            return true;
        if (value.StartsWith("/api/v1/assets/requests", StringComparison.Ordinal)
            && (value.Contains("/approve", StringComparison.Ordinal) || value.Contains("/reject", StringComparison.Ordinal)))
            return true;
        if (value.StartsWith("/api/v1/workplace", StringComparison.Ordinal)
            && (value.Contains("/approve", StringComparison.Ordinal)
                || value.Contains("/reject", StringComparison.Ordinal)
                || value.Contains("/assign", StringComparison.Ordinal)))
            return true;
        return IsAllowedSelfServiceApi(path, method);
    }

    static string PathOf(string? path)
    {
        var value = (path ?? string.Empty).Trim().ToLowerInvariant();
        var q = value.IndexOf('?', StringComparison.Ordinal);
        return q >= 0 ? value[..q] : value;
    }

    static string[] Normalize(IEnumerable<string>? roles) =>
        (roles ?? []).Where(role => !string.IsNullOrWhiteSpace(role)).ToArray();
}
