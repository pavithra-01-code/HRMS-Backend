using Hrms.Constant;
using Hrms.Services.Implementation.Employees;

namespace Hrms.Services.Implementation.Offboarding;

/// <summary>
/// Phase 8.1: module permission evaluation and settlement/LWD consistency helpers (unit-testable).
/// </summary>
public static class OffboardingAuthorizationRules
{
    public static readonly string[] DeskViewPermissions =
    [
        Permissions.Offboarding.View,
        Permissions.Offboarding.Edit,
        Permissions.Offboarding.Create,
        Permissions.Offboarding.Approve,
        Permissions.Offboarding.RecordPayment,
        Permissions.Offboarding.ViewDeactivationReadiness,
        Permissions.Offboarding.DeactivateAccount,
        Permissions.Offboarding.Complete,
        Permissions.Offboarding.ApproveException,
        Permissions.Offboarding.ManageSettlement,
        Permissions.Offboarding.ManageAssets,
        Permissions.Offboarding.ManageFeedback,
        Permissions.Offboarding.GenerateLetter,
        Permissions.Offboarding.ApproveLetter
    ];

    public static bool HasAnyPermission(IReadOnlySet<string> permissions, params string[] required) =>
        required.Any(permissions.Contains);

    public static bool HasDeskViewPermission(IReadOnlySet<string> permissions) =>
        HasAnyPermission(permissions, DeskViewPermissions);

    public static bool HasDeskEditPermission(IReadOnlySet<string> permissions) =>
        HasAnyPermission(
            permissions,
            Permissions.Offboarding.Edit,
            Permissions.Offboarding.Create,
            Permissions.Offboarding.Approve,
            Permissions.Offboarding.ManageFeedback,
            Permissions.Offboarding.ManageAssets,
            Permissions.Offboarding.ManageSettlement,
            Permissions.Offboarding.GenerateLetter);

    public static bool HasDeskApprovePermission(IReadOnlySet<string> permissions) =>
        permissions.Contains(Permissions.Offboarding.Approve)
        || permissions.Contains(Permissions.Offboarding.ApproveLetter);

    public static bool IsHrRoleFallback(string role) =>
        role.Contains("HR", StringComparison.OrdinalIgnoreCase)
        || role.Contains("SUPER ADMIN", StringComparison.OrdinalIgnoreCase);

    public static bool IsManagerRoleFallback(string role) =>
        role.Contains("MANAGER", StringComparison.OrdinalIgnoreCase)
        || role.Contains("TEAM LEAD", StringComparison.OrdinalIgnoreCase);

    public static bool IsFinanceRoleFallback(string role) =>
        role.Contains("FINANCE", StringComparison.OrdinalIgnoreCase)
        || role.Contains("PAYROLL", StringComparison.OrdinalIgnoreCase)
        || role.Contains("SUPER ADMIN", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Finance-approved / paid settlements must not have LWD silently changed.
    /// </summary>
    public static bool BlocksLwdChange(string? settlementStatus)
    {
        if (string.IsNullOrWhiteSpace(settlementStatus)) return false;
        return ExitSettlementRules.IsPendingApproval(settlementStatus)
               || ExitSettlementRules.IsTerminalApproved(settlementStatus)
               || ExitSettlementRules.IsPaidOrCompleted(settlementStatus);
    }

    public static void EnsureLwdChangeAllowed(string? settlementStatus)
    {
        if (!BlocksLwdChange(settlementStatus)) return;
        throw new ProfileRuleException(
            $"Confirmed last working date cannot be changed while settlement status is '{settlementStatus}'. " +
            "Reject or reopen the settlement with an authorized workflow before changing LWD.");
    }

    public static string SanitizeHistoryRemarks(string? remarks)
    {
        if (string.IsNullOrWhiteSpace(remarks)) return remarks ?? "";
        var text = remarks.Trim();
        // Do not persist raw email addresses in offboarding history.
        if (text.Contains('@') && text.Contains('.') && !text.Contains(' '))
            return "[personal email verified]";
        return text.Length <= 1000 ? text : text[..1000];
    }

    public static bool IsReportingManagerOf(
        long? viewerEmployeeId,
        long? reportingManagerId,
        long? secondaryManagerId) =>
        viewerEmployeeId is long id
        && (reportingManagerId == id || secondaryManagerId == id);
}
