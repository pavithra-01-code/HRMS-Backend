using Hrms.Services.Implementation.Employees;
using Hrms.Services.Implementation.Offboarding;
using Xunit;

namespace Hrms.Offboarding.Tests;

public class ExitSettlementPaymentRulesPhase6FTests
{
    [Fact]
    public void Payment_only_after_finance_approval()
    {
        Assert.True(ExitSettlementRules.CanMarkPaid(ExitSettlementRules.Approved));
        Assert.False(ExitSettlementRules.CanMarkPaid(ExitSettlementRules.PendingFinanceApproval));
        Assert.False(ExitSettlementRules.CanMarkPaid(ExitSettlementRules.Calculated));
        Assert.Throws<ProfileRuleException>(() => ExitSettlementRules.EnsureCanMarkPaid(ExitSettlementRules.Draft));
        Assert.Throws<ProfileRuleException>(() => ExitSettlementRules.EnsureCanMarkPaid(ExitSettlementRules.Paid));
    }

    [Fact]
    public void Valid_full_payment_uses_approved_net()
    {
        var decision = ExitSettlementPaymentRules.Assess(12500.50m, 12500.50m, confirmZeroBalance: false);
        Assert.Equal(ExitSettlementPaymentRules.OutcomePay, decision.Outcome);
        Assert.Equal(ExitSettlementRules.Paid, decision.NextStatus);
        Assert.Equal(12500.50m, decision.PaidAmount);
        Assert.Equal(ExitSettlementRules.Paid, ExitSettlementRules.StatusAfterPaid());
    }

    [Fact]
    public void Zero_balance_requires_explicit_confirmation()
    {
        Assert.Throws<ProfileRuleException>(() =>
            ExitSettlementPaymentRules.Assess(0m, null, confirmZeroBalance: false));

        var decision = ExitSettlementPaymentRules.Assess(0m, 0m, confirmZeroBalance: true);
        Assert.Equal(ExitSettlementPaymentRules.OutcomeZeroComplete, decision.Outcome);
        Assert.Equal(0m, decision.PaidAmount);
        Assert.Equal(ExitSettlementRules.Paid, decision.NextStatus);
    }

    [Fact]
    public void Negative_net_goes_to_hold_not_paid()
    {
        var decision = ExitSettlementPaymentRules.Assess(-2500m, null, false);
        Assert.Equal(ExitSettlementPaymentRules.OutcomeNegativeHold, decision.Outcome);
        Assert.Equal(ExitSettlementRules.OnHold, decision.NextStatus);
        Assert.Equal(0m, decision.PaidAmount);
        Assert.Equal(ExitSettlementRules.OnHold, ExitSettlementRules.StatusAfterNegativePaymentHold());
    }

    [Fact]
    public void Invalid_confirmed_amount_rejected()
    {
        Assert.Throws<ProfileRuleException>(() =>
            ExitSettlementPaymentRules.Assess(1000m, 999m, false));
    }

    [Fact]
    public void Invalid_payment_date_and_mode()
    {
        var today = new DateOnly(2026, 10, 30);
        Assert.Throws<ProfileRuleException>(() =>
            ExitSettlementPaymentRules.EnsurePaymentDate(today.AddDays(5), today));
        Assert.Throws<ProfileRuleException>(() =>
            ExitSettlementPaymentRules.EnsurePaymentDate(today.AddYears(-3), today));
        Assert.False(ExitSettlementPaymentRules.IsAllowedPaymentMode("Crypto"));
        Assert.Equal("NEFT", ExitSettlementPaymentRules.NormalizePaymentMode("neft"));
    }

    [Fact]
    public void Missing_transaction_reference_required_for_positive_pay()
    {
        Assert.Throws<ProfileRuleException>(() =>
            ExitSettlementPaymentRules.EnsureTransactionReference(null, required: true));
        Assert.Throws<ProfileRuleException>(() =>
            ExitSettlementPaymentRules.EnsureTransactionReference(" ", required: true));
        ExitSettlementPaymentRules.EnsureTransactionReference(null, required: false);
        ExitSettlementPaymentRules.EnsureTransactionReference("UTR123", required: true);
    }

    [Fact]
    public void Duplicate_payment_status_and_idempotent_match()
    {
        Assert.True(ExitSettlementPaymentRules.IsDuplicatePaymentStatus(ExitSettlementRules.Paid));
        Assert.True(ExitSettlementPaymentRules.IsDuplicatePaymentStatus(ExitSettlementRules.Completed));
        Assert.False(ExitSettlementPaymentRules.IsDuplicatePaymentStatus(ExitSettlementRules.Approved));

        Assert.True(ExitSettlementPaymentRules.SamePaymentIdempotent(
            ExitSettlementRules.Paid, "UTR-1", "utr-1", 500m, 500m));
        Assert.False(ExitSettlementPaymentRules.SamePaymentIdempotent(
            ExitSettlementRules.Paid, "UTR-1", "UTR-2", 500m, 500m));
        Assert.False(ExitSettlementPaymentRules.SamePaymentIdempotent(
            ExitSettlementRules.Approved, "UTR-1", "UTR-1", null, 500m));
    }

    [Fact]
    public void Completion_only_from_paid()
    {
        Assert.True(ExitSettlementRules.CanCompleteSettlement(ExitSettlementRules.Paid));
        Assert.False(ExitSettlementRules.CanCompleteSettlement(ExitSettlementRules.Approved));
        Assert.Throws<ProfileRuleException>(() =>
            ExitSettlementRules.EnsureCanCompleteSettlement(ExitSettlementRules.Approved));
        Assert.Equal(ExitSettlementRules.Completed, ExitSettlementRules.StatusAfterCompleted());
    }

    [Fact]
    public void Paid_and_completed_block_recalculation_and_edit()
    {
        Assert.Throws<ProfileRuleException>(() => ExitSettlementRules.EnsureCanCalculate(ExitSettlementRules.Paid));
        Assert.Throws<ProfileRuleException>(() => ExitSettlementRules.EnsureCanCalculate(ExitSettlementRules.Completed));
        Assert.Throws<ProfileRuleException>(() => ExitSettlementRules.EnsureEditable(ExitSettlementRules.Paid));
        Assert.Throws<ProfileRuleException>(() =>
            ExitSettlementRules.EnsureNotModifiableAfterPayment(ExitSettlementRules.Completed));
    }

    [Fact]
    public void Settlement_complete_excludes_bare_approved_and_uploaded()
    {
        Assert.False(ExitSettlementRules.SettlementComplete(ExitSettlementRules.Approved));
        Assert.False(ExitSettlementRules.SettlementComplete(ExitSettlementRules.LegacyApproved));
        Assert.False(ExitSettlementRules.SettlementComplete(ExitSettlementRules.LegacyUploaded));
        Assert.True(ExitSettlementRules.SettlementComplete(ExitSettlementRules.Paid));
        Assert.True(ExitSettlementRules.SettlementComplete(ExitSettlementRules.Completed));
        Assert.True(ExitSettlementRules.SettlementComplete(ExitSettlementRules.ExceptionApproved));
        Assert.False(PeopleOffboardingRules.SettlementComplete("Approved"));
        Assert.True(PeopleOffboardingRules.SettlementComplete("Paid"));
    }

    [Fact]
    public void Legacy_uploaded_never_treated_as_paid()
    {
        Assert.False(ExitSettlementRules.CanMarkPaid(ExitSettlementRules.LegacyUploaded));
        Assert.False(ExitSettlementRules.SettlementComplete(ExitSettlementRules.LegacyUploaded));
        Assert.False(ExitSettlementPaymentRules.IsDuplicatePaymentStatus(ExitSettlementRules.LegacyUploaded));
    }

    [Fact]
    public void Allowed_payment_modes_cover_hrms_modes()
    {
        foreach (var mode in new[] { "BankTransfer", "NEFT", "RTGS", "IMPS", "Cheque", "Other" })
            Assert.True(ExitSettlementPaymentRules.IsAllowedPaymentMode(mode));
    }
}
