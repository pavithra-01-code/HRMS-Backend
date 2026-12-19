using Hrms.Constant;

namespace Hrms.Services.Implementation.Payroll;

public static class PeoplePayrollRules
{
    public const string Draft = "Draft";
    public const string Processing = "Processing";
    public const string Processed = "Processed";
    public const string Approved = "Approved";
    public const string Locked = "Locked";
    public const string Released = "Released";
    public const string Cancelled = "Cancelled";

    /// <summary>HR Admin / Super Admin own the full payroll desk even when role packs still use legacy payroll.* codes.</summary>
    public static bool IsPayrollAdminRole(string role) =>
        role.Contains("SUPER ADMIN", StringComparison.OrdinalIgnoreCase)
        || role.Contains("HR ADMIN", StringComparison.OrdinalIgnoreCase)
        || role.Contains("HR ADMINISTRATOR", StringComparison.OrdinalIgnoreCase);

    public static bool HasPayrollAdminRole(IEnumerable<string>? roles) =>
        roles?.Any(IsPayrollAdminRole) == true;

    static bool Has(IReadOnlySet<string> permissions, params string[] codes) =>
        codes.Any(code => permissions.Contains(code)
            || permissions.Contains(code.ToLowerInvariant())
            || permissions.Any(item => item.Equals(code, StringComparison.OrdinalIgnoreCase)));

    public static bool CanCreate(bool isSystemAdmin, IEnumerable<string>? roles, IReadOnlySet<string> permissions) =>
        isSystemAdmin
        || HasPayrollAdminRole(roles)
        || Has(permissions, Permissions.Payroll.Create, "payroll.process", "payroll.access");

    public static bool CanProcess(bool isSystemAdmin, IEnumerable<string>? roles, IReadOnlySet<string> permissions) =>
        isSystemAdmin
        || HasPayrollAdminRole(roles)
        || Has(permissions, Permissions.Payroll.Edit, "payroll.process", "payroll.access", "payroll.unlock");

    public static bool CanApprove(bool isSystemAdmin, IEnumerable<string>? roles, IReadOnlySet<string> permissions) =>
        isSystemAdmin
        || HasPayrollAdminRole(roles)
        || Has(permissions, Permissions.Payroll.Approve, Permissions.Payroll.Edit, "payroll.approve", "payroll.process");

    public static bool CanExport(bool isSystemAdmin, IEnumerable<string>? roles, IReadOnlySet<string> permissions) =>
        isSystemAdmin
        || HasPayrollAdminRole(roles)
        || Has(permissions, Permissions.Payroll.Export, "payroll.export", "payroll.access");

    public static bool CanViewAmounts(bool isSystemAdmin, IEnumerable<string>? roles, IReadOnlySet<string> permissions) =>
        isSystemAdmin
        || HasPayrollAdminRole(roles)
        || Has(permissions, Permissions.Payroll.View, "payroll.view_full", "payroll.read", "payroll.access", "payroll.view_dashboard");

    public static bool CanWrite(bool isSystemAdmin, IEnumerable<string>? roles, IReadOnlySet<string> permissions) =>
        CanCreate(isSystemAdmin, roles, permissions) || CanProcess(isSystemAdmin, roles, permissions);

    /// <summary>True when the caller may use payroll operations APIs (view, write, approve, or export).</summary>
    public static bool HasOperationalPermission(IReadOnlySet<string> permissions) =>
        HasOperationalPermission(false, null, permissions);

    public static bool HasOperationalPermission(
        bool isSystemAdmin,
        IEnumerable<string>? roles,
        IReadOnlySet<string> permissions) =>
        CanViewAmounts(isSystemAdmin, roles, permissions)
        || CanWrite(isSystemAdmin, roles, permissions)
        || CanApprove(isSystemAdmin, roles, permissions)
        || CanExport(isSystemAdmin, roles, permissions);

    public static readonly string[] Workflow =
    [
        Draft, Processing, Processed, Approved, Locked, Released, Cancelled
    ];

    public static readonly string[] FilterStatuses =
    [
        Draft, Processing, Processed, Approved, Locked, Released, "Completed", Cancelled
    ];

    public static readonly string[] PayslipStatuses = ["Draft", "Published"];

    public static readonly string[] Currencies = ["INR", "USD", "AED", "LKR", "EUR", "GBP"];

    public static readonly string[] ProcessingBucket = [Processing];
    public static readonly string[] ProcessedBucket = [Processed, Approved, Locked, Released, "Completed"];
    public static readonly string[] PendingApproval = [Processing, Processed, Approved, Locked];

    public static string NormalizeCurrency(string? value)
    {
        var code = string.IsNullOrWhiteSpace(value) ? "INR" : value.Trim().ToUpperInvariant();
        return Currencies.Contains(code)
            ? code
            : throw new InvalidOperationException($"Currency '{value}' is not allowed.");
    }

    public static string NormalizeRunCode(string? value)
    {
        var code = (value ?? "").Trim().ToUpperInvariant();
        if (code.Length > 50) throw new InvalidOperationException("Run code cannot exceed 50 characters.");
        return code;
    }

    public static void ValidatePeriod(DateOnly start, DateOnly end, DateOnly payDate)
    {
        if (end < start) throw new InvalidOperationException("Period end cannot be before period start.");
        if (payDate < start) throw new InvalidOperationException("Pay date cannot be before period start.");
    }

    public static bool MatchesStatusFilter(string status, string? filter)
    {
        if (string.IsNullOrWhiteSpace(filter)) return true;
        if (filter.Equals("Pending", StringComparison.OrdinalIgnoreCase))
            return status.Equals(Processing, StringComparison.OrdinalIgnoreCase) || status.Equals(Processed, StringComparison.OrdinalIgnoreCase);
        if (status.Equals(filter, StringComparison.OrdinalIgnoreCase)) return true;
        if (filter.Equals("Processing", StringComparison.OrdinalIgnoreCase))
            return status.Equals(Processing, StringComparison.OrdinalIgnoreCase);
        if (filter.Equals("Processed", StringComparison.OrdinalIgnoreCase))
            return ProcessedBucket.Contains(status, StringComparer.OrdinalIgnoreCase);
        if (filter.Equals("Completed", StringComparison.OrdinalIgnoreCase))
            return status.Equals(Released, StringComparison.OrdinalIgnoreCase);
        if (filter.Equals("Validated", StringComparison.OrdinalIgnoreCase) || filter.Equals("HrVerified", StringComparison.OrdinalIgnoreCase))
            return status.Equals(Processing, StringComparison.OrdinalIgnoreCase) || status.Equals(Processed, StringComparison.OrdinalIgnoreCase);
        if (filter.Equals("FinanceApproved", StringComparison.OrdinalIgnoreCase))
            return status.Equals(Approved, StringComparison.OrdinalIgnoreCase) || status.Equals(Locked, StringComparison.OrdinalIgnoreCase);
        if (filter.Equals("Locked", StringComparison.OrdinalIgnoreCase))
            return status.Equals(Locked, StringComparison.OrdinalIgnoreCase);
        return false;
    }

    public static (decimal Gross, decimal Deduct, decimal Net) Packet(long employeeId)
    {
        var gross = 45000m + employeeId % 20 * 1500m;
        var deduct = Math.Round(gross * 0.14m, 2);
        return (gross, deduct, gross - deduct);
    }
}
