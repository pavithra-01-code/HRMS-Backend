using Hrms.Services.Implementation.Payroll.CompanyLoan;
using Xunit;

namespace Hrms.Payroll.Tests;

public class CompanyLoanScheduleTests
{
    [Fact]
    public void Five_lakh_over_twenty_months_sums_exactly_to_principal()
    {
        var lines = LoanScheduleCalculator.BuildInterestFreeEqualPrincipal(
            500_000m, 20, new DateOnly(2026, 12, 1));
        Assert.Equal(20, lines.Count);
        Assert.Equal(500_000m, lines.Sum(row => row.PrincipalDue));
        Assert.All(lines.Take(19), row => Assert.Equal(25_000m, row.PrincipalDue));
        Assert.Equal(0m, lines[^1].ClosingPrincipal);
        Assert.Equal(LoanScheduleCalculator.ComponentCode, "LOAN_EMI");
    }

    [Fact]
    public void Recovery_never_exceeds_available_net_pay()
    {
        var amount = LoanScheduleCalculator.ComputeRecoverableAmount(
            scheduledDue: 25_000m,
            outstandingRecoverable: 500_000m,
            statutoryCapacity: null,
            consentLimit: null,
            policyLimit: null,
            availableNetPay: 8_000m);
        Assert.Equal(8_000m, amount);
    }

    [Fact]
    public void Recovery_respects_all_caps_without_universal_fifty_percent()
    {
        var amount = LoanScheduleCalculator.ComputeRecoverableAmount(
            25_000m, 20_000m, statutoryCapacity: 15_000m, consentLimit: 12_000m, policyLimit: 30_000m, availableNetPay: 50_000m);
        Assert.Equal(12_000m, amount);
    }

    [Fact]
    public void Idempotency_key_is_stable()
    {
        var key = LoanScheduleCalculator.IdempotencyKey(10, 20, 30, "Recovery");
        Assert.Equal("loan:10:line:20:sched:30:type:Recovery", key);
    }

    [Fact]
    public void Reducing_balance_final_installment_clears_principal()
    {
        var lines = LoanScheduleCalculator.BuildReducingBalanceEmi(
            100_000m, 12, 12m, new DateOnly(2026, 4, 1));
        Assert.Equal(12, lines.Count);
        Assert.Equal(0m, lines[^1].ClosingPrincipal);
        Assert.Equal(100_000m, lines.Sum(row => row.PrincipalDue));
    }
}
