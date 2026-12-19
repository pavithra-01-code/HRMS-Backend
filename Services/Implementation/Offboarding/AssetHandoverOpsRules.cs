using Hrms.Services.Implementation.Employees;

namespace Hrms.Services.Implementation.Offboarding;

/// <summary>
/// Pure decision helpers for Asset Handover verify / draft / reject (unit-testable).
/// Package DB statuses remain Draft / PENDING_APPROVAL / APPROVED / REJECTED.
/// </summary>
public static class AssetHandoverOpsRules
{
    public static bool IsEditablePackage(string? packageStatus) =>
        packageStatus is "Draft" or "REJECTED";

    public static bool IsPendingVerification(string? packageStatus) =>
        string.Equals(packageStatus, "PENDING_APPROVAL", StringComparison.OrdinalIgnoreCase);

    public static bool IsCleared(string? packageStatus) =>
        string.Equals(packageStatus, "APPROVED", StringComparison.OrdinalIgnoreCase);

    public static bool CanVerifyReturns(string? packageStatus) =>
        !IsCleared(packageStatus);

    public static bool CanRejectPackage(string? packageStatus) =>
        IsPendingVerification(packageStatus);

    public static bool CanApprovePackage(string? packageStatus, int openExceptionCount, bool hasAssets) =>
        IsPendingVerification(packageStatus) && openExceptionCount == 0 && hasAssets;

    public static bool IsAlreadyVerified(string? returnStatus, long? verifiedByUserId) =>
        verifiedByUserId is not null
        || string.Equals(returnStatus, "Returned", StringComparison.OrdinalIgnoreCase);

    public static void EnsureRejectionRemarks(string? remarks)
    {
        if (string.IsNullOrWhiteSpace(remarks))
            throw new ProfileRuleException("Remarks are required to reject asset handover.");
    }

    public static void EnsureCanVerify(string? packageStatus)
    {
        if (IsCleared(packageStatus))
            throw new ProfileRuleException("Cannot record returns after handover clearance.");
    }

    public static void EnsureNotAlreadyVerified(string? returnStatus, long? verifiedByUserId)
    {
        if (IsAlreadyVerified(returnStatus, verifiedByUserId))
            throw new ProfileRuleException("This asset is already verified as returned.");
    }

    public static void EnsureItemBelongsToPackage(long itemPackageId, long expectedPackageId)
    {
        if (itemPackageId != expectedPackageId)
            throw new KeyNotFoundException("Checklist asset was not found.");
    }

    public static void EnsureDraftEditable(string? packageStatus)
    {
        if (IsCleared(packageStatus))
            throw new ProfileRuleException("Approved asset handover cannot be edited.");
        if (!IsEditablePackage(packageStatus) && !IsPendingVerification(packageStatus))
            throw new ProfileRuleException("Checklist item is not editable in the current handover status.");
    }

    /// <summary>Draft line save must never flip ReturnStatus to Returned or set verifier.</summary>
    public static (string? Condition, string? Remarks) NormalizeDraftFields(
        string? conditionAtReturn,
        string? remarks,
        int conditionMax = 50,
        int remarksMax = 250)
    {
        string? condition = string.IsNullOrWhiteSpace(conditionAtReturn) ? null : conditionAtReturn.Trim();
        if (condition is { Length: > 0 } && condition.Length > conditionMax)
            condition = condition[..conditionMax];
        string? note = string.IsNullOrWhiteSpace(remarks) ? null : remarks.Trim();
        if (note is { Length: > 0 } && note.Length > remarksMax)
            note = note[..remarksMax];
        return (condition, note);
    }

    public static string ApplyReject(string currentStatus, string remarks)
    {
        EnsureRejectionRemarks(remarks);
        if (!CanRejectPackage(currentStatus))
            throw new ProfileRuleException("Asset handover must be pending verification before it can be rejected.");
        return "REJECTED";
    }

    /// <summary>Rejected packages recover as In Progress (never Returned/Cleared).</summary>
    public static string RecoveryLabelAfterReject(int assignedCount, int pendingCount) =>
        PeopleOffboardingRules.MapAssetHandoverStatusLabel("REJECTED", assignedCount, pendingCount);

    public static bool IsAuthorizedOperator(
        bool isSystemAdmin,
        IEnumerable<string> permissions,
        IEnumerable<string> roles)
    {
        if (isSystemAdmin) return true;
        foreach (var permission in permissions)
        {
            if (permission.Contains("Offboarding", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        foreach (var role in roles)
        {
            if (role.Contains("HR", StringComparison.OrdinalIgnoreCase)
                || role.Contains("SUPER ADMIN", StringComparison.OrdinalIgnoreCase)
                || role.Contains("TEAM LEAD", StringComparison.OrdinalIgnoreCase)
                || role.Contains("PROJECT MANAGER", StringComparison.OrdinalIgnoreCase)
                || role.Contains("MANAGER", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static void EnsureAuthorizedOperator(
        bool isSystemAdmin,
        IEnumerable<string> permissions,
        IEnumerable<string> roles)
    {
        if (!IsAuthorizedOperator(isSystemAdmin, permissions, roles))
            throw new ProfileRuleException("You are not authorized to manage asset handover.");
    }
}
