using Hrms.Services.Implementation.Payroll.CompanyLoan;
using Xunit;

namespace Hrms.Payroll.Tests;

public class CompanyLoanStage6Tests
{
    [Fact]
    public void Scenario_A_full_recovery_capacity()
    {
        var amount = LoanScheduleCalculator.ComputeRecoverableAmount(
            scheduledDue: 25_000m,
            outstandingRecoverable: 500_000m,
            statutoryCapacity: null,
            consentLimit: null,
            policyLimit: null,
            availableNetPay: 75_000m);
        Assert.Equal(25_000m, amount);
    }

    [Fact]
    public void Scenario_B_partial_recovery()
    {
        var amount = LoanScheduleCalculator.ComputeRecoverableAmount(
            25_000m, 500_000m, null, null, null, availableNetPay: 10_000m);
        Assert.Equal(10_000m, amount);
        Assert.Equal(15_000m, 25_000m - amount);
    }

    [Fact]
    public void Scenario_C_zero_available_net_pay()
    {
        var amount = LoanScheduleCalculator.ComputeRecoverableAmount(
            25_000m, 500_000m, null, null, null, availableNetPay: 0m);
        Assert.Equal(0m, amount);
    }

    [Fact]
    public void Flat_interest_is_distinct_and_reconciles_principal()
    {
        var lines = LoanScheduleCalculator.BuildFlatInterest(
            100_000m, 10, 12m, new DateOnly(2026, 1, 1));
        Assert.Equal(10, lines.Count);
        Assert.Equal(100_000m, lines.Sum(row => row.PrincipalDue));
        Assert.Equal(0m, lines[^1].ClosingPrincipal);
        Assert.True(lines.Sum(row => row.InterestDue) > 0);
    }

    [Fact]
    public void BuildByMethod_routes_flat_and_reducing()
    {
        var flat = LoanScheduleCalculator.BuildByMethod(
            LoanScheduleCalculator.FlatInterest, 50_000m, 5, 10m, new DateOnly(2026, 2, 1));
        var reducing = LoanScheduleCalculator.BuildByMethod(
            LoanScheduleCalculator.ReducingBalanceEmi, 50_000m, 5, 10m, new DateOnly(2026, 2, 1));
        Assert.Equal(50_000m, flat.Sum(x => x.PrincipalDue));
        Assert.Equal(50_000m, reducing.Sum(x => x.PrincipalDue));
        Assert.NotEqual(flat.Sum(x => x.InterestDue), reducing.Sum(x => x.InterestDue));
    }

    [Fact]
    public void Idempotency_keys_differ_for_recovery_vs_reversal()
    {
        var recovery = LoanScheduleCalculator.IdempotencyKey(1, 2, 3, "Recovery");
        var reversal = LoanScheduleCalculator.IdempotencyKey(1, 2, 3, "Reversal");
        Assert.NotEqual(recovery, reversal);
    }

    [Fact]
    public void Component_code_remains_loan_emi_for_payslip_other_deductions()
    {
        Assert.Equal("LOAN_EMI", LoanScheduleCalculator.ComponentCode);
        Assert.Equal("Company Loan EMI", LoanScheduleCalculator.ComponentName);
    }
}
