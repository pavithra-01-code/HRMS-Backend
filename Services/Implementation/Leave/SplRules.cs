#nullable enable
using Hrms.Entities;
using Hrms.Services.Implementation.Employees;

namespace Hrms.Services.Implementation.Leave;

/// <summary>
/// Pure, unit-testable domain rules for Special Permission Leave (SPL).
/// Zero DB dependencies so every business invariant can be verified directly in xUnit.
/// </summary>
public static class SplRules
{
    public static class TxTypes
    {
        public const string EntitlementGrant = "ENTITLEMENT_GRANT";
        public const string TransferOut = "TRANSFER_OUT";
        public const string TransferIn = "TRANSFER_IN";
        public const string LeaveReserved = "LEAVE_RESERVED";
        public const string LeaveConsumed = "LEAVE_CONSUMED";
        public const string LeaveReversed = "LEAVE_REVERSED";
        public const string TransferReversed = "TRANSFER_REVERSED";
        public const string EntitlementAdjustment = "ENTITLEMENT_ADJUSTMENT";
        public const string ExpiryAdjustment = "EXPIRY_ADJUSTMENT";
    }

    public static decimal ComputeAvailable(
        decimal entitled,
        decimal received,
        decimal transferredOut,
        decimal reserved,
        decimal consumed,
        decimal expired) =>
        entitled + received - transferredOut - reserved - consumed - expired;

    public static decimal ComputeBalanceFromLedger(IEnumerable<(decimal Credit, decimal Debit)> entries) =>
        entries.Sum(x => x.Credit - x.Debit);

    public static decimal ReversibleDays(SplTransfer transfer)
    {
        if (transfer.TransferStatus is "Rejected" or "Cancelled" or "Reversed")
            return 0m;
        var remaining = transfer.Days - transfer.ConsumedDays - transfer.ReservedDays - transfer.ReversedDays - transfer.ExpiredDays;
        return remaining > 0m ? remaining : 0m;
    }

    public static bool IsLeaderEligible(
        bool isActiveEmployee,
        SplPolicy policy,
        bool matchesSalaryStructure,
        bool isInManualList,
        bool isHrOverride)
    {
        if (!isActiveEmployee || !policy.IsEnabled || !string.Equals(policy.Status, "Active", StringComparison.OrdinalIgnoreCase))
            return false;

        if (isHrOverride && policy.AllowHrEligibilityOverride)
            return true;

        var salaryEnabled = policy.EnableSalaryStructureEligibility;
        var manualEnabled = policy.EnableManualLeaderEligibility;

        if (!salaryEnabled && !manualEnabled)
            return false;

        if (salaryEnabled && manualEnabled)
            return matchesSalaryStructure && isInManualList;

        return salaryEnabled ? matchesSalaryStructure : isInManualList;
    }

    public static void ValidateTransfer(
        SplPolicy policy,
        long sourceEmployeeId,
        long recipientEmployeeId,
        bool sourceIsAuthorizedLeader,
        bool recipientIsActive,
        long? recipientDepartmentId,
        string? recipientCategory,
        decimal sourceAvailableBalance,
        decimal sourceOwnEntitledAvailable,
        decimal recipientPriorCumulativeTransferred,
        int priorTransfersToRecipientCount,
        decimal requestedDays,
        DateOnly effectiveDate,
        DateOnly? expiryDate,
        string? reason,
        string? remarks,
        IReadOnlySet<long> allowedDepartmentIds,
        IReadOnlySet<string> allowedCategories)
    {
        if (!policy.IsEnabled || !string.Equals(policy.Status, "Active", StringComparison.OrdinalIgnoreCase))
            throw new ProfileRuleException("Special Permission Leave policy is not active.");

        if (!policy.TransfersEnabled)
            throw new ProfileRuleException("Special Permission Leave transfers are disabled by policy.");

        if (!sourceIsAuthorizedLeader && !policy.AllowRecipientRedistribution)
            throw new ProfileRuleException("You are not authorized to transfer Special Permission Leave.");

        if (sourceEmployeeId == recipientEmployeeId && !policy.AllowSelfTransfer)
            throw new ProfileRuleException("You cannot transfer Special Permission Leave to yourself.");

        if (!recipientIsActive)
            throw new ProfileRuleException("Inactive employees cannot receive Special Permission Leave.");

        if (!policy.AllowTransferToAnyActiveEmployee)
        {
            if (allowedDepartmentIds.Count > 0 && (recipientDepartmentId is null || !allowedDepartmentIds.Contains(recipientDepartmentId.Value)))
                throw new ProfileRuleException("Recipient department is not eligible under the configured SPL transfer policy.");

            if (allowedCategories.Count > 0 && (string.IsNullOrWhiteSpace(recipientCategory) || !allowedCategories.Contains(recipientCategory.Trim())))
                throw new ProfileRuleException("Recipient employee category is not eligible under the configured SPL transfer policy.");
        }

        if (requestedDays <= 0m)
            throw new ProfileRuleException("Transfer days must be greater than zero.");

        var minUnit = policy.AllowPartialDayTransfer ? Math.Max(0.25m, policy.MinTransferableUnit) : 1m;
        if (!policy.AllowPartialDayTransfer && requestedDays % 1m != 0m)
            throw new ProfileRuleException("Partial-day SPL transfers are disabled by policy.");

        if (requestedDays < minUnit)
            throw new ProfileRuleException($"Minimum transferable unit is {minUnit:0.##} day(s).");

        if (policy.AllowPartialDayTransfer && minUnit > 0m && (requestedDays * 100m) % (minUnit * 100m) != 0m)
            throw new ProfileRuleException($"Transfer days must be a multiple of {minUnit:0.##} day(s).");

        if (!policy.AllowMultipleTransfers && priorTransfersToRecipientCount > 0)
            throw new ProfileRuleException("Multiple SPL transfers to the same recipient are disabled by policy.");

        if (policy.MaxDaysPerTransfer is decimal maxPerTransfer && maxPerTransfer > 0m && requestedDays > maxPerTransfer)
            throw new ProfileRuleException($"Maximum {maxPerTransfer:0.##} day(s) allowed per transfer.");

        if (policy.MaxCumulativeDaysPerRecipient is decimal maxCumulative && maxCumulative > 0m
            && recipientPriorCumulativeTransferred + requestedDays > maxCumulative)
            throw new ProfileRuleException($"Recipient cumulative SPL limit of {maxCumulative:0.##} day(s) would be exceeded.");

        if (expiryDate is DateOnly exp && exp < effectiveDate)
            throw new ProfileRuleException("Expiry date cannot be earlier than effective date.");

        if (policy.RequireTransferReason && string.IsNullOrWhiteSpace(reason))
            throw new ProfileRuleException("Transfer reason is required.");

        if (policy.RequireTransferRemarks && string.IsNullOrWhiteSpace(remarks))
            throw new ProfileRuleException("Transfer remarks are required.");

        var transferablePool = policy.AllowRecipientRedistribution
            ? sourceAvailableBalance
            : Math.Min(sourceAvailableBalance, sourceOwnEntitledAvailable);

        if (!policy.AllowNegativeBalance && requestedDays > transferablePool)
            throw new ProfileRuleException($"Insufficient available SPL balance. Available to transfer: {transferablePool:0.##} day(s).");
    }

    public static decimal ValidateReversal(SplPolicy policy, SplTransfer transfer, decimal? requestedReverseDays, string? reason)
    {
        if (!policy.AllowTransferReversal)
            throw new ProfileRuleException("SPL transfer reversal is disabled by policy.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ProfileRuleException("A reversal reason is required.");

        if (transfer.TransferStatus is "Rejected" or "Cancelled")
            throw new ProfileRuleException("Cannot reverse a rejected or cancelled transfer.");

        if (transfer.TransferStatus == "Reversed")
            throw new ProfileRuleException("This transfer has already been fully reversed.");

        var reversible = ReversibleDays(transfer);
        if (reversible <= 0m)
            throw new ProfileRuleException("No unused eligible days remain to reverse (already consumed, reserved, expired, or reversed).");

        var amount = requestedReverseDays ?? reversible;
        if (amount <= 0m)
            throw new ProfileRuleException("Reversal days must be greater than zero.");

        if (amount > reversible)
            throw new ProfileRuleException($"Only {reversible:0.##} unused day(s) are eligible for reversal.");

        return amount;
    }

    public static void ValidateLeaveApplication(
        SplPolicy policy,
        decimal requestedDays,
        decimal availableUnexpiredBalance,
        DateOnly startDate,
        DateOnly endDate,
        bool hasOverlap)
    {
        if (!policy.IsEnabled || !string.Equals(policy.Status, "Active", StringComparison.OrdinalIgnoreCase))
            throw new ProfileRuleException("Special Permission Leave policy is currently disabled.");

        if (startDate < policy.EffectiveFrom || (policy.EffectiveTo is DateOnly effTo && endDate > effTo))
            throw new ProfileRuleException("Requested dates fall outside the active SPL policy period.");

        if (hasOverlap)
            throw new ProfileRuleException("Requested dates overlap with an existing pending or approved leave request.");

        if (requestedDays <= 0m)
            throw new ProfileRuleException("Requested SPL days must be greater than zero.");

        if (!policy.AllowNegativeBalance && requestedDays > availableUnexpiredBalance)
            throw new ProfileRuleException($"Insufficient available Special Permission Leave balance ({availableUnexpiredBalance:0.##} day(s) available).");
    }
}
