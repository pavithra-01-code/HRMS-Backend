using Hrms.Services.Implementation.Payroll.GlobalTax;
using Xunit;

namespace Hrms.Payroll.Tests;

/// <summary>Phase B RuleVersion lifecycle matrix and maker-checker rules (no India TDS V1).</summary>
public class GlobalTaxVersionLifecycleTests
{
    [Theory]
    [InlineData("Draft", "submit", "Submitted")]
    [InlineData("Submitted", "review", "UnderReview")]
    [InlineData("Submitted", "approve", "Approved")]
    [InlineData("UnderReview", "approve", "Approved")]
    [InlineData("Submitted", "reject", "Draft")]
    [InlineData("UnderReview", "reject", "Draft")]
    [InlineData("Approved", "reject", "Draft")]
    [InlineData("Approved", "publish", "Published")]
    [InlineData("Published", "withdraw", "Withdrawn")]
    public void Valid_transitions(string from, string action, string expected)
    {
        Assert.Equal(expected, GlobalTaxVersionLifecycle.ResolveNext(from, action));
    }

    [Theory]
    [InlineData("Draft", "approve")]
    [InlineData("Draft", "publish")]
    [InlineData("Published", "submit")]
    [InlineData("Published", "approve")]
    [InlineData("Submitted", "publish")]
    [InlineData("Withdrawn", "submit")]
    public void Invalid_transitions_are_blocked(string from, string action)
    {
        Assert.Throws<InvalidOperationException>(() => GlobalTaxVersionLifecycle.ResolveNext(from, action));
    }

    [Fact]
    public void Only_draft_is_editable_and_published_is_immutable()
    {
        Assert.True(GlobalTaxVersionLifecycle.IsEditable("Draft"));
        Assert.False(GlobalTaxVersionLifecycle.IsEditable("Submitted"));
        Assert.True(GlobalTaxVersionLifecycle.IsImmutable("Published"));
        Assert.False(GlobalTaxVersionLifecycle.IsImmutable("Approved"));
    }

    [Fact]
    public void Reject_requires_reason_flag()
    {
        Assert.True(GlobalTaxVersionLifecycle.RequiresRejectReason("reject"));
        Assert.False(GlobalTaxVersionLifecycle.RequiresRejectReason("approve"));
    }

    [Fact]
    public void Checker_permission_required_for_review_approve_reject_publish()
    {
        Assert.True(GlobalTaxVersionLifecycle.RequiresCheckerPermission("review"));
        Assert.True(GlobalTaxVersionLifecycle.RequiresCheckerPermission("approve"));
        Assert.True(GlobalTaxVersionLifecycle.RequiresCheckerPermission("reject"));
        Assert.True(GlobalTaxVersionLifecycle.RequiresCheckerPermission("publish"));
        Assert.False(GlobalTaxVersionLifecycle.RequiresCheckerPermission("submit"));
    }

    [Fact]
    public void Maker_checker_separation_on_approve_and_reject()
    {
        Assert.True(GlobalTaxVersionLifecycle.RequiresMakerCheckerSeparation("approve"));
        Assert.True(GlobalTaxVersionLifecycle.RequiresMakerCheckerSeparation("reject"));
        Assert.False(GlobalTaxVersionLifecycle.RequiresMakerCheckerSeparation("submit"));
        Assert.False(GlobalTaxVersionLifecycle.RequiresMakerCheckerSeparation("publish"));
    }

    [Fact]
    public void PhaseA_create_status_still_draft()
    {
        Assert.Equal("Draft", GlobalTaxWorkspaceSecurity.ResolveCreateStatus("Published"));
        Assert.False(GlobalTaxWorkspaceSecurity.ResolveCreateIsSystem(true));
    }

    [Fact]
    public void Reject_and_review_are_privileged_actions()
    {
        Assert.True(GlobalTaxWorkspaceSecurity.IsPrivilegedVersionAction("reject"));
        Assert.True(GlobalTaxWorkspaceSecurity.IsPrivilegedVersionAction("review"));
        Assert.Throws<UnauthorizedAccessException>(() =>
            GlobalTaxWorkspaceSecurity.EnsureCanApproveOrPublish(
                "reject", false, ["Employee"], new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
    }
}
