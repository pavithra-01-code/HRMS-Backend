using Hrms.Services.Implementation.Employees;
using Hrms.Services.Implementation.Offboarding;
using Xunit;

namespace Hrms.Offboarding.Tests;

public class OffboardingClosureRulesPhase7Tests
{
    static OffboardingClosureRules.ClosureSnapshot Ready(
        bool deactivated = false,
        string settlement = "Paid",
        DateOnly? lwd = null,
        bool settlementException = false,
        bool accountException = false,
        int openAssets = 0,
        bool assetException = false,
        bool interview = true,
        bool formAssigned = false,
        bool formFinalized = false,
        string caseStatus = "ExitInProgress") =>
        new(
            caseStatus,
            lwd ?? new DateOnly(2026, 10, 30),
            "Confirmed",
            openAssets,
            0,
            interview,
            formAssigned,
            formFinalized,
            settlement,
            true,
            true,
            true,
            true,
            true,
            deactivated,
            settlementException,
            assetException,
            accountException);

    [Fact]
    public void Valid_deactivation_when_all_gates_met()
    {
        var readiness = OffboardingClosureRules.Evaluate(Ready());
        Assert.True(readiness.CanDeactivate);
        Assert.Empty(readiness.DeactivationBlockers);
        OffboardingClosureRules.EnsureCanDeactivate(readiness);
    }

    [Fact]
    public void Missing_lwd_blocks_deactivation()
    {
        var readiness = OffboardingClosureRules.Evaluate(Ready() with { ConfirmedLwd = null });
        Assert.False(readiness.CanDeactivate);
        Assert.Contains(readiness.DeactivationBlockers, item => item.Code == OffboardingClosureRules.BlockerLwd);
    }

    [Fact]
    public void Settlement_only_approved_is_not_enough()
    {
        var readiness = OffboardingClosureRules.Evaluate(Ready(settlement: "Approved"));
        Assert.False(readiness.CanDeactivate);
        Assert.Contains(readiness.DeactivationBlockers, item => item.Code == OffboardingClosureRules.BlockerSettlement);
        Assert.False(ExitSettlementRules.SettlementComplete("Approved"));
    }

    [Theory]
    [InlineData("Paid")]
    [InlineData("Completed")]
    public void Settlement_paid_or_completed_allows_gate(string status)
    {
        var readiness = OffboardingClosureRules.Evaluate(Ready(settlement: status));
        Assert.True(readiness.SettlementSatisfied);
        Assert.True(readiness.CanDeactivate);
    }

    [Fact]
    public void Authorized_settlement_exception_waives_settlement_gate()
    {
        var readiness = OffboardingClosureRules.Evaluate(Ready(settlement: "Approved", settlementException: true));
        Assert.True(readiness.SettlementSatisfied);
        Assert.True(readiness.CanDeactivate);
    }

    [Fact]
    public void Incomplete_asset_handover_blocks_unless_exception()
    {
        var blocked = OffboardingClosureRules.Evaluate(Ready(openAssets: 2));
        Assert.False(blocked.CanDeactivate);
        Assert.Contains(blocked.DeactivationBlockers, item => item.Code == OffboardingClosureRules.BlockerAssets);

        var waived = OffboardingClosureRules.Evaluate(Ready(openAssets: 2, assetException: true));
        Assert.True(waived.AssetsSatisfied);
        Assert.True(waived.CanDeactivate);
    }

    [Fact]
    public void Missing_feedback_blocks_when_form_assigned()
    {
        var readiness = OffboardingClosureRules.Evaluate(
            Ready(interview: true, formAssigned: true, formFinalized: false));
        Assert.False(readiness.FeedbackSatisfied);
        Assert.False(readiness.CanDeactivate);
    }

    [Fact]
    public void No_feedback_form_ok_when_interview_complete()
    {
        Assert.True(OffboardingClosureRules.FeedbackGateSatisfied(true, false, false));
        Assert.False(OffboardingClosureRules.FeedbackGateSatisfied(false, false, false));
    }

    [Fact]
    public void Missing_documents_block()
    {
        var readiness = OffboardingClosureRules.Evaluate(Ready() with { LettersPublished = false });
        Assert.Contains(readiness.DeactivationBlockers, item => item.Code == OffboardingClosureRules.BlockerLetters);
    }

    [Fact]
    public void Already_deactivated_blocks_duplicate_deactivation_but_allows_complete()
    {
        var readiness = OffboardingClosureRules.Evaluate(Ready(deactivated: true));
        Assert.False(readiness.CanDeactivate);
        Assert.Contains(readiness.DeactivationBlockers, item => item.Code == OffboardingClosureRules.BlockerAlreadyDeactivated);
        Assert.True(readiness.CanComplete);
    }

    [Fact]
    public void Complete_requires_deactivation_or_account_exception()
    {
        var without = OffboardingClosureRules.Evaluate(Ready(deactivated: false));
        Assert.False(without.CanComplete);
        Assert.Contains(without.CompletionBlockers, item => item.Code == OffboardingClosureRules.BlockerAccountActive);

        var withException = OffboardingClosureRules.Evaluate(Ready(deactivated: false, accountException: true));
        Assert.True(withException.AccountDeactivationSatisfied);
        Assert.True(withException.CanComplete);

        OffboardingClosureRules.EnsureCanComplete(OffboardingClosureRules.Evaluate(Ready(deactivated: true)));
    }

    [Fact]
    public void Duplicate_closure_blocked()
    {
        var readiness = OffboardingClosureRules.Evaluate(Ready(deactivated: true, caseStatus: "Completed"));
        Assert.False(readiness.CanComplete);
        Assert.Throws<ProfileRuleException>(() => OffboardingClosureRules.EnsureCanComplete(readiness));
    }

    [Fact]
    public void Privileged_exception_categories()
    {
        Assert.True(OffboardingClosureRules.IsPrivilegedExceptionCategory("SettlementException"));
        Assert.True(OffboardingClosureRules.IsPrivilegedExceptionCategory("AccountDeactivationException"));
        Assert.False(OffboardingClosureRules.IsPrivilegedExceptionCategory("Clearance"));
        Assert.False(OffboardingClosureRules.IsPrivilegedExceptionCategory("AssetMissing"));
    }

    [Fact]
    public void Historical_data_retention_is_access_only_contract()
    {
        // Documented contract: Evaluate never implies delete; deactivation flips access flags only.
        var readiness = OffboardingClosureRules.Evaluate(Ready());
        Assert.True(readiness.CanDeactivate);
        Assert.DoesNotContain(readiness.DeactivationBlockers, item => item.Message.Contains("delete", StringComparison.OrdinalIgnoreCase));
    }
}
