using Hrms.Constant;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Implementation.Offboarding;
using Xunit;

namespace Hrms.Offboarding.Tests;

public class OffboardingAuthorizationRulesPhase81Tests
{
    [Fact]
    public void Desk_view_requires_module_permission_not_empty_set()
    {
        var empty = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Assert.False(OffboardingAuthorizationRules.HasDeskViewPermission(empty));

        Assert.True(OffboardingAuthorizationRules.HasDeskViewPermission(
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Permissions.Offboarding.View }));
        Assert.True(OffboardingAuthorizationRules.HasDeskViewPermission(
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Permissions.Offboarding.RecordPayment }));
        Assert.False(OffboardingAuthorizationRules.HasDeskEditPermission(
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Permissions.Offboarding.View }));
    }

    [Fact]
    public void Approve_permission_is_not_desk_edit_alone_for_settlement_manage()
    {
        var approveOnly = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Permissions.Offboarding.Approve
        };
        Assert.True(OffboardingAuthorizationRules.HasDeskApprovePermission(approveOnly));
        Assert.True(OffboardingAuthorizationRules.HasDeskEditPermission(approveOnly));
        Assert.True(OffboardingAuthorizationRules.HasDeskViewPermission(approveOnly));
    }

    [Fact]
    public void ManageSettlement_grants_desk_edit_without_approve()
    {
        var manage = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Permissions.Offboarding.ManageSettlement
        };
        Assert.True(OffboardingAuthorizationRules.HasDeskEditPermission(manage));
        Assert.False(OffboardingAuthorizationRules.HasDeskApprovePermission(manage));
    }

    [Fact]
    public void Finance_role_fallback_does_not_match_hr_or_employee()
    {
        Assert.True(OffboardingAuthorizationRules.IsFinanceRoleFallback("Finance Manager"));
        Assert.True(OffboardingAuthorizationRules.IsHrRoleFallback("HR Admin"));
        Assert.False(OffboardingAuthorizationRules.IsFinanceRoleFallback("HR Admin"));
        Assert.False(OffboardingAuthorizationRules.IsHrRoleFallback("Employee"));
        Assert.True(OffboardingAuthorizationRules.IsManagerRoleFallback("Team Lead"));
    }

    [Theory]
    [InlineData(ExitSettlementRules.PendingFinanceApproval, true)]
    [InlineData(ExitSettlementRules.PendingHrVerify, true)]
    [InlineData(ExitSettlementRules.Approved, true)]
    [InlineData(ExitSettlementRules.Paid, true)]
    [InlineData(ExitSettlementRules.Completed, true)]
    [InlineData(ExitSettlementRules.Draft, false)]
    [InlineData(ExitSettlementRules.Calculated, false)]
    [InlineData(ExitSettlementRules.Rejected, false)]
    [InlineData(null, false)]
    public void Lwd_change_blocked_after_settlement_approval_pipeline(string? status, bool blocked)
    {
        Assert.Equal(blocked, OffboardingAuthorizationRules.BlocksLwdChange(status));
        if (blocked)
        {
            Assert.Throws<ProfileRuleException>(() =>
                OffboardingAuthorizationRules.EnsureLwdChangeAllowed(status));
        }
        else
        {
            OffboardingAuthorizationRules.EnsureLwdChangeAllowed(status);
        }
    }

    [Fact]
    public void History_remarks_strip_raw_personal_email()
    {
        Assert.Equal(
            "[personal email verified]",
            OffboardingAuthorizationRules.SanitizeHistoryRemarks("jane.doe@example.com"));
        Assert.Equal(
            "Last working day and notice dates saved.",
            OffboardingAuthorizationRules.SanitizeHistoryRemarks("Last working day and notice dates saved."));
        Assert.DoesNotContain("@", OffboardingAuthorizationRules.SanitizeHistoryRemarks("user@corp.io"));
    }

    [Fact]
    public void Reporting_manager_match_is_employee_scoped_not_company_wide()
    {
        Assert.True(OffboardingAuthorizationRules.IsReportingManagerOf(10, 10, null));
        Assert.True(OffboardingAuthorizationRules.IsReportingManagerOf(11, 10, 11));
        Assert.False(OffboardingAuthorizationRules.IsReportingManagerOf(99, 10, 11));
        Assert.False(OffboardingAuthorizationRules.IsReportingManagerOf(null, 10, 11));
    }

    [Fact]
    public void Feedback_manager_accepts_ManageFeedback_permission()
    {
        Assert.True(ExitFeedbackFormRules.IsAuthorizedManager(
            false,
            [Permissions.Offboarding.ManageFeedback],
            []));
        Assert.False(ExitFeedbackFormRules.IsAuthorizedManager(
            false,
            [Permissions.Offboarding.View],
            ["Employee"]));
        Assert.False(ExitFeedbackFormRules.IsAuthorizedManager(
            false,
            [Permissions.Offboarding.RecordPayment],
            ["Finance"]));
    }

    [Fact]
    public void RecordPayment_permission_is_not_sufficient_for_feedback_or_letter_approve_set()
    {
        var paymentOnly = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Permissions.Offboarding.RecordPayment
        };
        Assert.True(OffboardingAuthorizationRules.HasDeskViewPermission(paymentOnly));
        Assert.False(OffboardingAuthorizationRules.HasDeskEditPermission(paymentOnly));
        Assert.False(OffboardingAuthorizationRules.HasDeskApprovePermission(paymentOnly));
    }
}
