using Hrms.Entities;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Implementation.Leave;
using Xunit;

namespace Hrms.Leave.Tests;

public class SpecialPermissionLeaveTests
{
    private static SplPolicy DefaultPolicy() => new()
    {
        IsEnabled = true,
        LeaveName = "Special Permission Leave",
        LeaveCode = "SPL",
        Status = "Active",
        LeaveYear = 2026,
        EffectiveFrom = new DateOnly(2026, 1, 1),
        EffectiveTo = new DateOnly(2026, 12, 31),
        EnableSalaryStructureEligibility = true,
        EnableManualLeaderEligibility = true,
        AllowHrEligibilityOverride = true,
        TransfersEnabled = true,
        AllowTransferToAnyActiveEmployee = true,
        AllowMultipleTransfers = true,
        AllowPartialDayTransfer = true,
        MinTransferableUnit = 0.5m,
        RequireTransferReason = true,
        RequireTransferRemarks = false,
        RequireTransferApproval = false,
        AllowTransferCancellation = true,
        AllowTransferReversal = true,
        AllowRecipientRedistribution = false,
        AllowSelfTransfer = false,
        AllowNegativeBalance = false
    };

    [Fact]
    public void Leadership_eligibility_respects_active_status_salary_structure_manual_list_and_override()
    {
        var policy = DefaultPolicy();

        // Inactive employee is never eligible even with override
        Assert.False(SplRules.IsLeaderEligible(false, policy, true, true, true));

        // Active with both salary structure AND manual list enabled: requires both
        Assert.True(SplRules.IsLeaderEligible(true, policy, true, true, false));
        Assert.False(SplRules.IsLeaderEligible(true, policy, true, false, false));
        Assert.False(SplRules.IsLeaderEligible(true, policy, false, true, false));

        // HR override allows active employee even when not matching salary structure
        Assert.True(SplRules.IsLeaderEligible(true, policy, false, true, true));

        // Disabling salary structure check allows manual list alone
        policy.EnableSalaryStructureEligibility = false;
        Assert.True(SplRules.IsLeaderEligible(true, policy, false, true, false));
        Assert.False(SplRules.IsLeaderEligible(true, policy, false, false, false));

        // Disabling manual list allows salary structure alone
        policy.EnableSalaryStructureEligibility = true;
        policy.EnableManualLeaderEligibility = false;
        Assert.True(SplRules.IsLeaderEligible(true, policy, true, false, false));
        Assert.False(SplRules.IsLeaderEligible(true, policy, false, false, false));
    }

    [Fact]
    public void Balance_reconciles_with_ledger_and_prevents_double_deduction()
    {
        // Dharshan receives 10 days, transfers 2 days -> available 8
        Assert.Equal(8m, SplRules.ComputeAvailable(entitled: 10m, received: 0m, transferredOut: 2m, reserved: 0m, consumed: 0m, expired: 0m));

        // Recipient receives 2 days, reserves 1 day (pending) -> available 1
        Assert.Equal(1m, SplRules.ComputeAvailable(entitled: 0m, received: 2m, transferredOut: 0m, reserved: 1m, consumed: 0m, expired: 0m));

        // Approved: reserved moves to consumed (0 reserved, 1 consumed) -> available stays 1 (no double deduction)
        Assert.Equal(1m, SplRules.ComputeAvailable(entitled: 0m, received: 2m, transferredOut: 0m, reserved: 0m, consumed: 1m, expired: 0m));

        // Ledger reconciliation matches
        var ledger = new (decimal Credit, decimal Debit)[]
        {
            (10m, 0m), // ENTITLEMENT_GRANT
            (0m, 2m),  // TRANSFER_OUT
            (1m, 0m),  // TRANSFER_REVERSED
        };
        Assert.Equal(9m, SplRules.ComputeBalanceFromLedger(ledger));
    }

    [Fact]
    public void Transfer_validation_enforces_balance_active_recipient_self_transfer_and_redistribution()
    {
        var policy = DefaultPolicy();
        var today = new DateOnly(2026, 11, 24);
        var noDepts = new HashSet<long>();
        var noCats = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Valid 2-day transfer across departments when unrestricted
        SplRules.ValidateTransfer(
            policy, sourceEmployeeId: 1, recipientEmployeeId: 2,
            sourceIsAuthorizedLeader: true, recipientIsActive: true,
            recipientDepartmentId: 5, recipientCategory: "Full-time",
            sourceAvailableBalance: 10m, sourceOwnEntitledAvailable: 10m,
            recipientPriorCumulativeTransferred: 0m, priorTransfersToRecipientCount: 0,
            requestedDays: 2m, effectiveDate: today, expiryDate: null,
            reason: "Emergency family support", remarks: null,
            allowedDepartmentIds: noDepts, allowedCategories: noCats);

        // Insufficient balance blocked
        Assert.Throws<ProfileRuleException>(() => SplRules.ValidateTransfer(
            policy, 1, 2, true, true, 5, "Full-time", 1m, 1m, 0m, 0, 2m,
            today, null, "Emergency", null, noDepts, noCats));

        // Inactive recipient blocked
        Assert.Throws<ProfileRuleException>(() => SplRules.ValidateTransfer(
            policy, 1, 2, true, false, 5, "Full-time", 10m, 10m, 0m, 0, 2m,
            today, null, "Emergency", null, noDepts, noCats));

        // Self-transfer blocked by default
        Assert.Throws<ProfileRuleException>(() => SplRules.ValidateTransfer(
            policy, 1, 1, true, true, 5, "Full-time", 10m, 10m, 0m, 0, 1m,
            today, null, "Self transfer", null, noDepts, noCats));

        // Recipient redistribution blocked by default
        Assert.Throws<ProfileRuleException>(() => SplRules.ValidateTransfer(
            policy, 2, 3, sourceIsAuthorizedLeader: false, recipientIsActive: true,
            5, "Full-time", sourceAvailableBalance: 2m, sourceOwnEntitledAvailable: 0m,
            0m, 0, 1m, today, null, "Onward transfer", null, noDepts, noCats));

        // Even an authorized leader cannot onward-transfer RECEIVED SPL when redistribution is disabled
        Assert.Throws<ProfileRuleException>(() => SplRules.ValidateTransfer(
            policy, 2, 3, sourceIsAuthorizedLeader: true, recipientIsActive: true,
            5, "Full-time", sourceAvailableBalance: 2m, sourceOwnEntitledAvailable: 0m,
            0m, 0, 1m, today, null, "Onward transfer of received SPL", null, noDepts, noCats));

        // When redistribution is enabled by HR, recipient can onward-transfer
        policy.AllowRecipientRedistribution = true;
        SplRules.ValidateTransfer(
            policy, 2, 3, sourceIsAuthorizedLeader: false, recipientIsActive: true,
            5, "Full-time", sourceAvailableBalance: 2m, sourceOwnEntitledAvailable: 0m,
            0m, 0, 1m, today, null, "Approved onward transfer", null, noDepts, noCats);
    }

    [Fact]
    public void Transfer_validation_enforces_department_category_caps_and_partial_day_rules()
    {
        var policy = DefaultPolicy();
        policy.AllowTransferToAnyActiveEmployee = false;
        policy.MaxDaysPerTransfer = 3m;
        policy.MaxCumulativeDaysPerRecipient = 5m;
        policy.AllowPartialDayTransfer = false;
        var today = new DateOnly(2026, 11, 24);
        var allowedDepts = new HashSet<long> { 10, 20 };
        var noCats = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Department restriction
        Assert.Throws<ProfileRuleException>(() => SplRules.ValidateTransfer(
            policy, 1, 2, true, true, 99, "Full-time", 10m, 10m, 0m, 0, 2m,
            today, null, "Emergency", null, allowedDepts, noCats));

        // Partial day blocked when AllowPartialDayTransfer = false
        Assert.Throws<ProfileRuleException>(() => SplRules.ValidateTransfer(
            policy, 1, 2, true, true, 10, "Full-time", 10m, 10m, 0m, 0, 0.5m,
            today, null, "Emergency", null, allowedDepts, noCats));

        // Max days per transfer cap
        Assert.Throws<ProfileRuleException>(() => SplRules.ValidateTransfer(
            policy, 1, 2, true, true, 10, "Full-time", 10m, 10m, 0m, 0, 4m,
            today, null, "Emergency", null, allowedDepts, noCats));

        // Cumulative recipient cap
        Assert.Throws<ProfileRuleException>(() => SplRules.ValidateTransfer(
            policy, 1, 2, true, true, 10, "Full-time", 10m, 10m, 3m, 1, 3m,
            today, null, "Emergency", null, allowedDepts, noCats));
    }

    [Fact]
    public void Transfer_reversal_allows_only_unused_days_and_blocks_consumed_or_duplicate_reversals()
    {
        var policy = DefaultPolicy();
        var transfer = new SplTransfer
        {
            Days = 3m,
            ConsumedDays = 1m,
            ReservedDays = 0m,
            ReversedDays = 0m,
            ExpiredDays = 0m,
            TransferStatus = "Completed"
        };

        // Only 2 unused days reversible
        Assert.Equal(2m, SplRules.ReversibleDays(transfer));
        Assert.Equal(2m, SplRules.ValidateReversal(policy, transfer, null, "Unused balance return"));
        Assert.Equal(1m, SplRules.ValidateReversal(policy, transfer, 1m, "Partial return"));

        // Attempting to reverse consumed day (3 > 2 unused) is blocked
        Assert.Throws<ProfileRuleException>(() => SplRules.ValidateReversal(policy, transfer, 3m, "Too many days"));

        // After full unused reversal, duplicate reversal is blocked
        transfer.ReversedDays = 2m;
        transfer.TransferStatus = "PartiallyReversed";
        Assert.Equal(0m, SplRules.ReversibleDays(transfer));
        Assert.Throws<ProfileRuleException>(() => SplRules.ValidateReversal(policy, transfer, null, "Duplicate reversal"));

        // Fully reversed status cannot be reversed again
        transfer.TransferStatus = "Reversed";
        Assert.Throws<ProfileRuleException>(() => SplRules.ValidateReversal(policy, transfer, 1m, "Already reversed"));
    }

    [Fact]
    public void Leave_application_validation_enforces_policy_validity_expiry_and_balance()
    {
        var policy = DefaultPolicy();

        // Valid request
        SplRules.ValidateLeaveApplication(policy, 1m, 2m, new DateOnly(2026, 11, 25), new DateOnly(2026, 11, 25), false);

        // Expired/outside policy window blocked
        Assert.Throws<ProfileRuleException>(() =>
            SplRules.ValidateLeaveApplication(policy, 1m, 2m, new DateOnly(2027, 1, 5), new DateOnly(2027, 1, 5), false));

        // Overlapping request blocked
        Assert.Throws<ProfileRuleException>(() =>
            SplRules.ValidateLeaveApplication(policy, 1m, 2m, new DateOnly(2026, 11, 25), new DateOnly(2026, 11, 25), true));

        // Insufficient unexpired balance blocked
        Assert.Throws<ProfileRuleException>(() =>
            SplRules.ValidateLeaveApplication(policy, 1m, 0.5m, new DateOnly(2026, 11, 25), new DateOnly(2026, 11, 25), false));

        // Disabled policy blocked
        policy.IsEnabled = false;
        Assert.Throws<ProfileRuleException>(() =>
            SplRules.ValidateLeaveApplication(policy, 1m, 2m, new DateOnly(2026, 11, 25), new DateOnly(2026, 11, 25), false));
    }
}
