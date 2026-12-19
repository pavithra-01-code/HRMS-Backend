using Hrms.Constant;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Xunit;

namespace Hrms.Payroll.Tests;

/// <summary>
/// Phase A security remediation — GT-UAT-01/02/03 regression tests.
/// Does not touch India TDS V1 calculation paths.
/// </summary>
public class GlobalTaxWorkspaceSecurityTests
{
    // --- Issue 1: Status on create ---

    [Theory]
    [InlineData("Published")]
    [InlineData("Approved")]
    [InlineData("Submitted")]
    [InlineData("UnderReview")]
    [InlineData("Active")]
    [InlineData("Draft")]
    [InlineData(null)]
    [InlineData("")]
    public void Create_status_is_always_draft_regardless_of_client(string? clientStatus)
    {
        Assert.Equal("Draft", GlobalTaxWorkspaceSecurity.ResolveCreateStatus(clientStatus));
    }

    [Theory]
    [InlineData("Published")]
    [InlineData("Approved")]
    [InlineData("Submitted")]
    [InlineData("ValidationPassed")]
    [InlineData("Withdrawn")]
    public void Update_rejects_lifecycle_statuses(string status)
    {
        var ex = Assert.Throws<InvalidOperationException>(
            () => GlobalTaxWorkspaceSecurity.ResolveUpdateStatus(status, "Draft"));
        Assert.Contains("cannot be set directly", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("Draft")]
    [InlineData("Active")]
    [InlineData("Inactive")]
    public void Update_allows_tenant_writable_statuses(string status)
    {
        Assert.Equal(status, GlobalTaxWorkspaceSecurity.ResolveUpdateStatus(status, "Draft"));
    }

    [Fact]
    public void Update_omitted_status_retains_current()
    {
        Assert.Equal("Active", GlobalTaxWorkspaceSecurity.ResolveUpdateStatus(null, "Active"));
        Assert.Equal("Active", GlobalTaxWorkspaceSecurity.ResolveUpdateStatus("  ", "Active"));
    }

    // --- Issue 2: IsSystem ---

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public void Create_is_system_always_false(bool? client)
    {
        Assert.False(GlobalTaxWorkspaceSecurity.ResolveCreateIsSystem(client));
    }

    [Fact]
    public void Update_cannot_elevate_normal_record_to_system()
    {
        Assert.False(GlobalTaxWorkspaceSecurity.ResolveUpdateIsSystem(persistedIsSystem: false, clientIsSystem: true));
    }

    [Fact]
    public void Update_cannot_demote_system_record()
    {
        Assert.True(GlobalTaxWorkspaceSecurity.ResolveUpdateIsSystem(persistedIsSystem: true, clientIsSystem: false));
    }

    [Fact]
    public void Update_retains_system_flag_when_client_omits_or_matches()
    {
        Assert.True(GlobalTaxWorkspaceSecurity.ResolveUpdateIsSystem(true, true));
        Assert.False(GlobalTaxWorkspaceSecurity.ResolveUpdateIsSystem(false, false));
        Assert.True(GlobalTaxWorkspaceSecurity.ResolveUpdateIsSystem(true, null));
    }

    // --- Issue 3: Approve/Publish authorization ---

    [Fact]
    public void Unprivileged_user_cannot_approve_or_publish()
    {
        var perms = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Permissions.Payroll.View };
        Assert.False(GlobalTaxWorkspaceSecurity.CanApproveOrPublish(false, ["Employee"], perms));
        Assert.Throws<UnauthorizedAccessException>(() =>
            GlobalTaxWorkspaceSecurity.EnsureCanApproveOrPublish("approve", false, ["Employee"], perms));
        Assert.Throws<UnauthorizedAccessException>(() =>
            GlobalTaxWorkspaceSecurity.EnsureCanApproveOrPublish("publish", false, ["Employee"], perms));
    }

    [Fact]
    public void Payroll_approve_permission_allows_approve_publish()
    {
        var perms = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Permissions.Payroll.Approve };
        Assert.True(GlobalTaxWorkspaceSecurity.CanApproveOrPublish(false, ["HR User"], perms));
        GlobalTaxWorkspaceSecurity.EnsureCanApproveOrPublish("approve", false, ["HR User"], perms);
        GlobalTaxWorkspaceSecurity.EnsureCanApproveOrPublish("publish", false, ["HR User"], perms);
    }

    [Fact]
    public void Payroll_admin_role_allows_approve_publish()
    {
        Assert.True(GlobalTaxWorkspaceSecurity.CanApproveOrPublish(
            false, ["HR Admin"], new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
    }

    [Fact]
    public void System_admin_allows_approve_publish()
    {
        Assert.True(GlobalTaxWorkspaceSecurity.CanApproveOrPublish(
            true, Array.Empty<string>(), new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
    }

    [Fact]
    public void Submit_does_not_require_approve_permission_but_review_does()
    {
        var perms = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Permissions.Payroll.View };
        GlobalTaxWorkspaceSecurity.EnsureCanApproveOrPublish("submit", false, ["Employee"], perms);
        GlobalTaxWorkspaceSecurity.EnsureCanApproveOrPublish("validate", false, ["Employee"], perms);
        // Phase B: review is a checker action.
        Assert.Throws<UnauthorizedAccessException>(() =>
            GlobalTaxWorkspaceSecurity.EnsureCanApproveOrPublish("review", false, ["Employee"], perms));
    }

    [Fact]
    public void Policy_name_and_permission_constants_are_stable()
    {
        Assert.Equal("GlobalTax.ApprovePublish", GlobalTaxWorkspaceSecurity.PolicyName);
        Assert.Equal(Permissions.Payroll.Approve, GlobalTaxWorkspaceSecurity.ApprovePublishPermission);
    }

    [Fact]
    public void Privileged_actions_are_approve_and_publish_only()
    {
        Assert.True(GlobalTaxWorkspaceSecurity.IsPrivilegedVersionAction("Approve"));
        Assert.True(GlobalTaxWorkspaceSecurity.IsPrivilegedVersionAction("publish"));
        Assert.False(GlobalTaxWorkspaceSecurity.IsPrivilegedVersionAction("submit"));
        Assert.False(GlobalTaxWorkspaceSecurity.IsPrivilegedVersionAction("validate"));
    }
}
