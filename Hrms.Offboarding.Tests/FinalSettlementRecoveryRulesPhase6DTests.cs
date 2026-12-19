using Hrms.Services.Implementation.Employees;
using Hrms.Services.Implementation.Offboarding;
using Hrms.Services.Implementation.Payroll;
using Xunit;

namespace Hrms.Offboarding.Tests;

public class FinalSettlementRecoveryRulesPhase6DTests
{
    [Fact]
    public void Eligible_active_loan_with_outstanding_requires_review_without_policy()
    {
        var item = FinalSettlementRecoveryRules.EvaluateLoan(
            Guid.NewGuid(), "SalaryAdvance", "Active", 12000m, companyLoanSettlementPolicyAllowsFullBalance: false);
        Assert.NotNull(item);
        Assert.Equal(FinalSettlementRecoveryRules.SuggestedRequiresReview, item!.Eligibility);
        Assert.Equal(FinalSettlementRecoveryRules.LoanRecoveryLineKey, item.LineKey);
        Assert.Equal(FinalSettlementRecoveryRules.KindDeduction, item.Kind);
        Assert.Equal(12000m, item.SuggestedAmount);
    }

    [Fact]
    public void Closed_or_zero_loan_ineligible()
    {
        Assert.Null(FinalSettlementRecoveryRules.EvaluateLoan(Guid.NewGuid(), "Personal", "Closed", 5000m, false));
        Assert.Null(FinalSettlementRecoveryRules.EvaluateLoan(Guid.NewGuid(), "Personal", "Active", 0m, false));
        Assert.Null(FinalSettlementRecoveryRules.EvaluateLoan(Guid.NewGuid(), "Personal", "Pending", 5000m, false));
        Assert.Null(FinalSettlementRecoveryRules.EvaluateLoan(Guid.NewGuid(), "Personal", "Rejected", 5000m, false));
    }

    [Fact]
    public void Policy_allows_full_loan_balance_as_eligible()
    {
        var item = FinalSettlementRecoveryRules.EvaluateLoan(
            Guid.NewGuid(), "Personal", "Active", 8000m, companyLoanSettlementPolicyAllowsFullBalance: true);
        Assert.Equal(FinalSettlementRecoveryRules.Eligible, item!.Eligibility);
        Assert.Equal(8000m, item.AppliedAmount);
    }

    [Fact]
    public void Approved_unpaid_bonus_is_earning()
    {
        var item = FinalSettlementRecoveryRules.EvaluateBonus(
            Guid.NewGuid(), "Performance", "Approved", 2500m, null, null);
        Assert.NotNull(item);
        Assert.Equal(FinalSettlementRecoveryRules.KindEarning, item!.Kind);
        Assert.Equal(FinalSettlementRecoveryRules.BonusLineKey, item.LineKey);
        Assert.Equal(2500m, item.AppliedAmount);
        Assert.Equal(FinalSettlementRecoveryRules.Eligible, item.Eligibility);
    }

    [Fact]
    public void Paid_or_released_bonus_excluded()
    {
        var paid = FinalSettlementRecoveryRules.EvaluateBonus(
            Guid.NewGuid(), "Festive", "Paid", 1000m, null, null);
        Assert.Equal(FinalSettlementRecoveryRules.AlreadyPaid, paid!.Eligibility);
        Assert.Equal(0m, paid.AppliedAmount);

        var released = FinalSettlementRecoveryRules.EvaluateBonus(
            Guid.NewGuid(), "Festive", "Approved", 1000m, 9, PeoplePayrollRules.Released);
        Assert.Equal(FinalSettlementRecoveryRules.AlreadyPaid, released!.Eligibility);
        Assert.Equal(0m, released.AppliedAmount);
    }

    [Fact]
    public void Pending_rejected_bonus_not_included()
    {
        Assert.Null(FinalSettlementRecoveryRules.EvaluateBonus(Guid.NewGuid(), "X", "Pending", 100m, null, null));
        Assert.Null(FinalSettlementRecoveryRules.EvaluateBonus(Guid.NewGuid(), "X", "Rejected", 100m, null, null));
    }

    [Fact]
    public void Bonus_earning_increases_net_with_pending_salary()
    {
        var pending = 5000m;
        var bonus = FinalSettlementRecoveryRules.EvaluateBonus(
            Guid.NewGuid(), "Retention", "Approved", 1500m, null, null)!.AppliedAmount;
        var deductions = 200m;
        Assert.Equal(6300m, pending + bonus - deductions);
    }

    [Fact]
    public void Recovery_adjustment_is_deduction_other_line()
    {
        var item = FinalSettlementRecoveryRules.EvaluateAdjustment(
            Guid.NewGuid(), "Recovery", "Approved", 300m, "Notice|OTHER|short notice", null, null);
        Assert.Equal(FinalSettlementRecoveryRules.OtherDeductionLineKey, item!.LineKey);
        Assert.Equal(FinalSettlementRecoveryRules.KindDeduction, item.Kind);
        Assert.Equal(300m, item.AppliedAmount);
    }

    [Fact]
    public void Arrear_adjustment_is_earning_not_deduction()
    {
        var item = FinalSettlementRecoveryRules.EvaluateAdjustment(
            Guid.NewGuid(), "Arrear", "Approved", 400m, "2026-03|BASIC|arrears", null, null);
        Assert.Equal(FinalSettlementRecoveryRules.BonusLineKey, item!.LineKey);
        Assert.Equal(FinalSettlementRecoveryRules.KindEarning, item.Kind);
    }

    [Fact]
    public void Adjustment_on_released_run_already_paid()
    {
        var item = FinalSettlementRecoveryRules.EvaluateAdjustment(
            Guid.NewGuid(), "Recovery", "Approved", 300m, "x", 12, PeoplePayrollRules.Released);
        Assert.Equal(FinalSettlementRecoveryRules.AlreadyPaid, item!.Eligibility);
        Assert.Equal(0m, item.AppliedAmount);
    }

    [Fact]
    public void Verified_returned_asset_with_cost_eligible()
    {
        var item = FinalSettlementRecoveryRules.EvaluateAssetRecovery(
            Guid.NewGuid(), "LAP-01", "Returned", isCurrent: false, recoveryCost: 1500m);
        Assert.NotNull(item);
        Assert.Equal(FinalSettlementRecoveryRules.AssetRecoveryLineKey, item!.LineKey);
        Assert.Equal(1500m, item.AppliedAmount);
    }

    [Fact]
    public void Zero_or_open_asset_not_recovered()
    {
        Assert.Null(FinalSettlementRecoveryRules.EvaluateAssetRecovery(
            Guid.NewGuid(), "LAP-01", "Returned", false, 0m));
        Assert.Null(FinalSettlementRecoveryRules.EvaluateAssetRecovery(
            Guid.NewGuid(), "LAP-01", "Allocated", true, 1500m));
    }

    [Fact]
    public void Notice_shortfall_without_daily_rate_requires_hr_review()
    {
        var notice = FinalSettlementRecoveryRules.EvaluateNotice(
            caseNoticeDays: 30,
            policyNoticeDays: 30,
            noticeStart: new DateOnly(2026, 3, 1),
            confirmedLwd: new DateOnly(2026, 3, 15),
            noticeWaived: false,
            dailyRate: null);
        Assert.True(notice.ShortfallDays > 0);
        Assert.Equal(0m, notice.AppliedAmount);
        Assert.Equal(FinalSettlementRecoveryRules.RequiresHrReview, notice.Eligibility);
    }

    [Fact]
    public void Notice_with_configured_daily_rate_applies_amount()
    {
        var notice = FinalSettlementRecoveryRules.EvaluateNotice(
            30, 30, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 15), false, dailyRate: 1000m);
        Assert.Equal(15, notice.DaysServed); // 1 Mar .. 15 Mar inclusive
        Assert.Equal(15, notice.ShortfallDays);
        Assert.Equal(15000m, notice.AppliedAmount);
        Assert.Equal(FinalSettlementRecoveryRules.Eligible, notice.Eligibility);
    }

    [Fact]
    public void Notice_waiver_excludes_recovery()
    {
        var notice = FinalSettlementRecoveryRules.EvaluateNotice(
            30, 30, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 10), noticeWaived: true, dailyRate: 500m);
        Assert.Equal(FinalSettlementRecoveryRules.Excluded, notice.Eligibility);
        Assert.Equal(0m, notice.AppliedAmount);
    }

    [Fact]
    public void Missing_notice_configuration_requires_review()
    {
        var notice = FinalSettlementRecoveryRules.EvaluateNotice(
            null, null, null, new DateOnly(2026, 3, 15), false, null);
        Assert.Equal(FinalSettlementRecoveryRules.RequiresHrReview, notice.Eligibility);
    }

    [Fact]
    public void Manual_line_keys_detected_when_amount_differs_from_engine()
    {
        var engine = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["pending_salary"] = 1000m,
            ["bonus"] = 200m
        };
        var manual = FinalSettlementRecoveryRules.DetectManualLineKeys(
            engine,
            [("pending_salary", 900m), ("bonus", 200m)],
            previouslyManual: null);
        Assert.Contains("pending_salary", manual);
        Assert.DoesNotContain("bonus", manual);
    }

    [Fact]
    public void Exclusion_requires_reason()
    {
        Assert.Throws<ProfileRuleException>(() => FinalSettlementRecoveryRules.EnsureExclusionReason(" "));
        FinalSettlementRecoveryRules.EnsureExclusionReason("Already recovered offline");
    }

    [Fact]
    public void Sum_applied_ignores_already_paid_and_requires_review_zero()
    {
        var id = Guid.NewGuid();
        var items = new[]
        {
            new FinalSettlementRecoveryRules.RecoveryCandidate(
                "Bonus", "bonus", "EARNING", id, "Bonus", "x", 100, 100, FinalSettlementRecoveryRules.Eligible, "ok"),
            new FinalSettlementRecoveryRules.RecoveryCandidate(
                "Bonus", "bonus", "EARNING", Guid.NewGuid(), "Bonus", "y", 50, 0, FinalSettlementRecoveryRules.AlreadyPaid, "paid"),
            new FinalSettlementRecoveryRules.RecoveryCandidate(
                "Notice", "notice_recovery", "DEDUCTION", Guid.NewGuid(), "OffboardingNotice", "z", 0, 0,
                FinalSettlementRecoveryRules.RequiresHrReview, "review")
        };
        Assert.Equal(100m, FinalSettlementRecoveryRules.SumApplied(items, "bonus", "EARNING"));
        Assert.Equal(0m, FinalSettlementRecoveryRules.SumApplied(items, "notice_recovery", "DEDUCTION"));
    }

    [Fact]
    public void Phase6c_period_and_pending_salary_regression()
    {
        var period = FinalSettlementPeriodRules.Resolve(
            new DateOnly(2026, 3, 15), new DateOnly(2024, 1, 1), null);
        Assert.Equal(new DateOnly(2026, 3, 1), period.PeriodStart);
        Assert.False(PeopleOffboardingRules.SettlementComplete("UPLOADED"));
        Assert.True(ExitSettlementRules.CanCalculate("Calculated"));
        Assert.False(ExitSettlementRules.CanCalculate("Approved"));
    }

    [Fact]
    public void Leave_encashment_and_statutory_are_engine_managed_in_6e()
    {
        Assert.Contains(
            FinalSettlementRecoveryRules.LeaveEncashmentLineKey,
            FinalSettlementRecoveryRules.EngineManagedLineKeys);
        Assert.Contains(
            FinalSettlementEncashmentRules.StatutoryDeductionLineKey,
            FinalSettlementRecoveryRules.EngineManagedLineKeys);
    }
}
