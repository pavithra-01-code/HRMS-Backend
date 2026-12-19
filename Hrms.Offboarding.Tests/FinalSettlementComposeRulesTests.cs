using Hrms.Services.Implementation.Offboarding;
using Xunit;

namespace Hrms.Offboarding.Tests;

/// <summary>
/// Verifies F&amp;F composition from source-derived amounts (not hardcoded settlement totals).
/// Scenario: pending salary ₹60,000 + leave encashment ₹5,000 + approved unpaid bonus ₹3,000
/// − employee PF ₹1,800 → net ₹66,200.
/// </summary>
public class FinalSettlementComposeRulesTests
{
    [Fact]
    public void Test_scenario_composes_earnings_deductions_and_net_from_source_amounts()
    {
        // Source: payroll engine pending salary for unpaid period.
        const decimal pendingSalary = 60_000m;

        // Source: leave balance + encashment policy (MASTER 60,000 / 30 × 2.5 days).
        var leave = FinalSettlementEncashmentRules.AssessLeaveType(
            new FinalSettlementEncashmentRules.LeaveBalanceInput(
                Guid.NewGuid(),
                1,
                "EL",
                "Earned Leave",
                IsEncashable: true,
                IsPaid: true,
                EntitledDays: 18,
                CarriedForwardDays: 0,
                UsedDays: 0,
                RemainingDays: 2.5m,
                AlreadyEncashmentDays: 0),
            new FinalSettlementEncashmentRules.EncashmentPolicyInput(
                Guid.NewGuid(),
                LeaveTypeId: 1,
                MaxEncashableDays: 15,
                SalaryBasis: FinalSettlementEncashmentRules.SalaryBasisMaster,
                DayDivisor: 30,
                RoundDecimals: 2),
            masterSalary: 60_000m,
            basicSalary: 30_000m);
        Assert.Equal(FinalSettlementRecoveryRules.Eligible, leave.Eligibility);
        var leaveAmount = FinalSettlementEncashmentRules.SumEligibleEncashment([leave]);
        Assert.Equal(5_000m, leaveAmount);

        // Source: approved unpaid bonus (not linked to a released payroll run).
        var bonus = FinalSettlementRecoveryRules.EvaluateBonus(
            Guid.NewGuid(),
            "Performance incentive",
            status: "Approved",
            amount: 3_000m,
            applyPayrollRunId: null,
            applyRunStatus: null);
        Assert.NotNull(bonus);
        Assert.Equal(FinalSettlementRecoveryRules.Eligible, bonus!.Eligibility);
        Assert.Equal(3_000m, bonus.AppliedAmount);

        // Source: employee PF from payroll engine statutory lines (employer PF excluded).
        var pf = FinalSettlementEncashmentRules.MapStatutoryLine("PF", "Provident Fund", 1_800m, "Deduction");
        Assert.Equal(FinalSettlementRecoveryRules.Eligible, pf.Eligibility);
        var statutory = FinalSettlementEncashmentRules.SumEligibleStatutory([pf]);
        Assert.Equal(1_800m, statutory);

        var totals = FinalSettlementComposeRules.Compose(new FinalSettlementComposeRules.EngineAmounts(
            PendingSalary: pendingSalary,
            LeaveEncashment: leaveAmount,
            Bonus: bonus.AppliedAmount,
            StatutoryDeduction: statutory,
            NoticeRecovery: 0,
            AssetRecovery: 0,
            LoanRecovery: 0,
            OtherDeduction: 0));

        Assert.Equal(68_000m, totals.TotalEarnings);
        Assert.Equal(1_800m, totals.TotalDeductions);
        Assert.Equal(66_200m, totals.NetPayable);
    }

    [Fact]
    public void Missing_leave_policy_requires_hr_review_and_does_not_inflate_earnings()
    {
        var leave = FinalSettlementEncashmentRules.AssessLeaveType(
            new FinalSettlementEncashmentRules.LeaveBalanceInput(
                Guid.NewGuid(),
                1,
                "EL",
                "Earned Leave",
                true,
                true,
                12,
                0,
                0,
                5,
                0),
            policy: null,
            masterSalary: 60_000m,
            basicSalary: 30_000m);

        Assert.Equal(FinalSettlementRecoveryRules.RequiresHrReview, leave.Eligibility);
        Assert.Equal(0m, leave.AppliedAmount);
        Assert.Equal(0m, FinalSettlementEncashmentRules.SumEligibleEncashment([leave]));
    }

    [Fact]
    public void Paid_bonus_is_excluded_from_settlement_earnings()
    {
        var paid = FinalSettlementRecoveryRules.EvaluateBonus(
            Guid.NewGuid(),
            "Festival",
            status: "Paid",
            amount: 3_000m,
            applyPayrollRunId: null,
            applyRunStatus: null);
        Assert.NotNull(paid);
        Assert.Equal(FinalSettlementRecoveryRules.AlreadyPaid, paid!.Eligibility);
        Assert.Equal(0m, paid.AppliedAmount);
    }

    [Fact]
    public void Dedupe_canonical_lines_prevents_duplicate_keys_on_repeated_calculate()
    {
        var templates = new List<(string Key, string Label, string Kind)>
        {
            (FinalSettlementPeriodRules.PendingSalaryLineKey, "Pending salary", "EARNING"),
            (FinalSettlementRecoveryRules.LeaveEncashmentLineKey, "Leave encashment", "EARNING"),
            (FinalSettlementRecoveryRules.BonusLineKey, "Bonus", "EARNING"),
            (FinalSettlementEncashmentRules.StatutoryDeductionLineKey, "Statutory", "DEDUCTION"),
        };

        var withDupes = new List<(string Key, string Label, string Kind, decimal Amount)>
        {
            (FinalSettlementPeriodRules.PendingSalaryLineKey, "Pending salary", "EARNING", 60_000m),
            (FinalSettlementPeriodRules.PendingSalaryLineKey, "Pending salary (dup)", "EARNING", 1m),
            (FinalSettlementRecoveryRules.LeaveEncashmentLineKey, "Leave encashment", "EARNING", 5_000m),
            (FinalSettlementRecoveryRules.BonusLineKey, "Bonus", "EARNING", 3_000m),
            (FinalSettlementEncashmentRules.StatutoryDeductionLineKey, "Statutory", "DEDUCTION", 1_800m),
            ("manual_hr_adj", "HR goodwill", "EARNING", 100m),
        };

        var result = FinalSettlementComposeRules.DedupeCanonicalLines(withDupes, templates);
        Assert.Equal(5, result.Count); // 4 canonical + 1 manual
        Assert.Equal(1, result.Count(item =>
            string.Equals(item.Key, FinalSettlementPeriodRules.PendingSalaryLineKey, StringComparison.OrdinalIgnoreCase)));
        Assert.Equal(60_000m, result.First(item =>
            string.Equals(item.Key, FinalSettlementPeriodRules.PendingSalaryLineKey, StringComparison.OrdinalIgnoreCase)).Amount);
        Assert.Contains(result, item => item.Key == "manual_hr_adj" && item.Amount == 100m);
    }

    [Fact]
    public void Line_source_marks_manual_keys()
    {
        Assert.Equal("Manual", FinalSettlementComposeRules.LineSource("pending_salary", ["pending_salary"]));
        Assert.Equal("Payroll", FinalSettlementComposeRules.LineSource("bonus", ["pending_salary"]));
    }

    [Fact]
    public void Employer_pf_is_not_double_counted_as_employee_deduction()
    {
        var employer = FinalSettlementEncashmentRules.MapStatutoryLine(
            "PF", "Employer Provident Fund", 1_800m, "Employer");
        Assert.Equal(FinalSettlementRecoveryRules.Excluded, employer.Eligibility);
        Assert.Equal(0m, FinalSettlementEncashmentRules.SumEligibleStatutory([employer]));
    }
}
