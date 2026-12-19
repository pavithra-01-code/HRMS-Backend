using Hrms.Services.Implementation.Employees;
using Hrms.Services.Implementation.Offboarding;
using Xunit;

namespace Hrms.Offboarding.Tests;

public class AssetHandoverOpsRulesTests
{
    [Fact]
    public void Valid_line_level_verification_is_allowed_before_clearance()
    {
        AssetHandoverOpsRules.EnsureCanVerify("PENDING_APPROVAL");
        AssetHandoverOpsRules.EnsureCanVerify("Draft");
        AssetHandoverOpsRules.EnsureNotAlreadyVerified("Pending", null);
        Assert.True(AssetHandoverOpsRules.CanVerifyReturns("PENDING_APPROVAL"));
    }

    [Fact]
    public void Invalid_package_mismatch_throws()
    {
        Assert.Throws<KeyNotFoundException>(() =>
            AssetHandoverOpsRules.EnsureItemBelongsToPackage(itemPackageId: 10, expectedPackageId: 99));
    }

    [Fact]
    public void Duplicate_verification_is_blocked()
    {
        Assert.Throws<ProfileRuleException>(() =>
            AssetHandoverOpsRules.EnsureNotAlreadyVerified("Returned", verifiedByUserId: 7));
        Assert.Throws<ProfileRuleException>(() =>
            AssetHandoverOpsRules.EnsureNotAlreadyVerified("Pending", verifiedByUserId: 7));
        Assert.True(AssetHandoverOpsRules.IsAlreadyVerified("Returned", null));
    }

    [Fact]
    public void Cleared_package_blocks_further_verification()
    {
        Assert.Throws<ProfileRuleException>(() => AssetHandoverOpsRules.EnsureCanVerify("APPROVED"));
        Assert.False(AssetHandoverOpsRules.CanVerifyReturns("APPROVED"));
    }

    [Fact]
    public void Draft_save_normalizes_fields_without_marking_returned()
    {
        var (condition, remarks) = AssetHandoverOpsRules.NormalizeDraftFields(" Good ", " note ");
        Assert.Equal("Good", condition);
        Assert.Equal("note", remarks);
        // Draft path never returns a Returned status — only field normalization.
        Assert.False(AssetHandoverOpsRules.IsAlreadyVerified(condition, null));
    }

    [Fact]
    public void Draft_edit_blocked_after_clearance()
    {
        Assert.Throws<ProfileRuleException>(() => AssetHandoverOpsRules.EnsureDraftEditable("APPROVED"));
    }

    [Fact]
    public void Rejection_without_remarks_fails()
    {
        Assert.Throws<ProfileRuleException>(() => AssetHandoverOpsRules.ApplyReject("PENDING_APPROVAL", "  "));
        Assert.Throws<ProfileRuleException>(() => AssetHandoverOpsRules.EnsureRejectionRemarks(null));
    }

    [Fact]
    public void Authorized_rejection_transitions_to_REJECTED()
    {
        var next = AssetHandoverOpsRules.ApplyReject("PENDING_APPROVAL", "Missing laptop charger evidence");
        Assert.Equal("REJECTED", next);
        Assert.True(AssetHandoverOpsRules.CanRejectPackage("PENDING_APPROVAL"));
        Assert.False(AssetHandoverOpsRules.CanRejectPackage("APPROVED"));
        Assert.False(AssetHandoverOpsRules.CanRejectPackage("Draft"));
    }

    [Fact]
    public void Rejected_handover_recovery_is_in_progress_not_returned()
    {
        var label = AssetHandoverOpsRules.RecoveryLabelAfterReject(assignedCount: 3, pendingCount: 2);
        Assert.Equal(PeopleOffboardingRules.HandoverInProgress, label);
        Assert.NotEqual(PeopleOffboardingRules.HandoverCleared, label);
        Assert.True(AssetHandoverOpsRules.IsEditablePackage("REJECTED"));
        Assert.False(AssetHandoverOpsRules.IsCleared("REJECTED"));
    }

    [Fact]
    public void Exception_gating_blocks_approve()
    {
        Assert.False(AssetHandoverOpsRules.CanApprovePackage("PENDING_APPROVAL", openExceptionCount: 2, hasAssets: true));
        Assert.True(AssetHandoverOpsRules.CanApprovePackage("PENDING_APPROVAL", openExceptionCount: 0, hasAssets: true));
        Assert.False(AssetHandoverOpsRules.CanApprovePackage("PENDING_APPROVAL", openExceptionCount: 0, hasAssets: false));
    }

    [Fact]
    public void Concurrent_style_duplicate_check_remains_idempotent()
    {
        // Simulate two operators: first verify stamps verifier; second call must fail.
        AssetHandoverOpsRules.EnsureNotAlreadyVerified("Pending", null);
        Assert.Throws<ProfileRuleException>(() =>
            AssetHandoverOpsRules.EnsureNotAlreadyVerified("Returned", verifiedByUserId: 42));
    }

    [Fact]
    public void Unauthorized_verification_is_blocked()
    {
        Assert.Throws<ProfileRuleException>(() =>
            AssetHandoverOpsRules.EnsureAuthorizedOperator(
                isSystemAdmin: false,
                permissions: [],
                roles: ["Employee"]));
        Assert.True(AssetHandoverOpsRules.IsAuthorizedOperator(
            isSystemAdmin: false,
            permissions: ["Offboarding.Approve"],
            roles: []));
    }
}
