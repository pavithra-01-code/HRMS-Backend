#nullable enable
using Hrms.Constant;

namespace Hrms.Services.Implementation.Payroll.GlobalTax;

/// <summary>
/// Server-side security rules for Global Tax Configuration workspace.
/// Does not touch India TDS V1 or live payroll calculation.
/// </summary>
public static class GlobalTaxWorkspaceSecurity
{
    /// <summary>
    /// Logical permission for RuleVersion approve/publish.
    /// Reuses existing <see cref="Permissions.Payroll.Approve"/> (and payroll admin roles)
    /// until a dedicated GlobalTax seed permission is introduced.
    /// </summary>
    public const string ApprovePublishPermission = Permissions.Payroll.Approve;

    public const string PolicyName = "GlobalTax.ApprovePublish";

    /// <summary>Statuses clients may set on update (never Published / workflow states).</summary>
    public static readonly HashSet<string> TenantWritableStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Draft", "Active", "Inactive"
    };

    /// <summary>Version actions that require checker authorization (Payroll.Approve / payroll admin).</summary>
    public static readonly HashSet<string> PrivilegedVersionActions = new(StringComparer.OrdinalIgnoreCase)
    {
        "approve", "publish", "reject", "review"
    };

    /// <summary>Create always starts as Draft — client Status is ignored.</summary>
    public static string ResolveCreateStatus(string? clientStatus) => "Draft";

    /// <summary>
    /// Update may only set Draft/Active/Inactive. Published and workflow statuses are rejected.
    /// </summary>
    public static string ResolveUpdateStatus(string? clientStatus, string currentStatus)
    {
        if (string.IsNullOrWhiteSpace(clientStatus))
            return currentStatus;

        var next = clientStatus.Trim();
        if (!TenantWritableStatuses.Contains(next))
            throw new InvalidOperationException(
                $"Status '{next}' cannot be set directly. Use the authorized version workflow to publish.");

        return next;
    }

    /// <summary>Tenant writes never designate system library rows.</summary>
    public static bool ResolveCreateIsSystem(bool? clientIsSystem) => false;

    /// <summary>IsSystem is immutable for tenants — retain persisted value.</summary>
    public static bool ResolveUpdateIsSystem(bool persistedIsSystem, bool? clientIsSystem) => persistedIsSystem;

    public static bool CanApproveOrPublish(
        bool isSystemAdmin,
        IEnumerable<string>? roles,
        IReadOnlySet<string>? permissions)
    {
        permissions ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return PeoplePayrollRules.CanApprove(isSystemAdmin, roles, permissions);
    }

    public static void EnsureCanApproveOrPublish(
        string action,
        bool isSystemAdmin,
        IEnumerable<string>? roles,
        IReadOnlySet<string>? permissions)
    {
        if (!PrivilegedVersionActions.Contains(action.Trim()))
            return;

        if (!CanApproveOrPublish(isSystemAdmin, roles, permissions))
            throw new UnauthorizedAccessException(
                "Review/Approve/Reject/Publish requires Payroll.Approve permission (or payroll admin / system admin).");
    }

    public static bool IsPrivilegedVersionAction(string action) =>
        PrivilegedVersionActions.Contains(action.Trim());
}
