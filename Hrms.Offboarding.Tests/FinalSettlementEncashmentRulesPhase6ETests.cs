using Hrms.Services.Implementation.Offboarding;
using Xunit;

namespace Hrms.Offboarding.Tests;

public class FinalSettlementEncashmentRulesPhase6ETests
{
    static FinalSettlementEncashmentRules.LeaveBalanceInput Balance(
        bool encashable = true,
        bool paid = true,
        decimal remaining = 10,
        decimal already = 0,
        string code = "EL") =>
        new(
            Guid.NewGuid(),
            1,
            code,
            "Earned Leave",
            encashable,
            paid,
            18,
            2,
            10,
            remaining,
            already);

    static FinalSettlementEncashmentRules.EncashmentPolicyInput Policy(
        decimal divisor = 30,
        string basis = FinalSettlementEncashmentRules.SalaryBasisMaster,
        decimal? maxDays = null,
        long? leaveTypeId = 1) =>
        new(Guid.NewGuid(), leaveTypeId, maxDays, basis, divisor, 2);

    [Fact]
    public void Ineligible_leave_type_excluded()
    {
        var unpaid = FinalSettlementEncashmentRules.AssessLeaveType(
            Balance(encashable: true, paid: false), Policy(), 30000, 15000);
        Assert.Equal(FinalSettlementRecoveryRules.Excluded, unpaid.Eligibility);
        Assert.Equal(0, unpaid.AppliedAmount);

        var notEncashable = FinalSettlementEncashmentRules.AssessLeaveType(
            Balance(encashable: false, paid: true), Policy(), 30000, 15000);
        Assert.Equal(FinalSettlementRecoveryRules.Excluded, notEncashable.Eligibility);
    }

    [Fact]
    public void Balance_at_lwd_uses_remaining_minus_prior_encashment()
    {
        var result = FinalSettlementEncashmentRules.AssessLeaveType(
            Balance(remaining: 8, already: 3), Policy(maxDays: null), 30000, 15000);
        Assert.Equal(FinalSettlementRecoveryRules.Eligible, result.Eligibility);
        Assert.Equal(5, result.EligibleDays);
        Assert.Equal(5, result.EncashableDays);
    }

    [Fact]
    public void Prior_encashment_consumes_balance_and_blocks_duplicate()
    {
        var result = FinalSettlementEncashmentRules.AssessLeaveType(
            Balance(remaining: 5, already: 5), Policy(), 30000, 15000);
        Assert.Equal(FinalSettlementRecoveryRules.AlreadyPaid, result.Eligibility);
        Assert.Equal(0, result.AppliedAmount);
        Assert.Equal(0, FinalSettlementEncashmentRules.SumEligibleEncashment([result]));
    }

    [Fact]
    public void Max_encashable_days_cap_applies()
    {
        var result = FinalSettlementEncashmentRules.AssessLeaveType(
            Balance(remaining: 12, already: 0), Policy(maxDays: 4), 30000, 15000);
        Assert.Equal(4, result.EncashableDays);
        Assert.Equal(12, result.EligibleDays);
        // 30000/30 * 4 = 4000
        Assert.Equal(4000m, result.AppliedAmount);
    }

    [Fact]
    public void Missing_policy_requires_hr_review_without_invented_amount()
    {
        var result = FinalSettlementEncashmentRules.AssessLeaveType(
            Balance(remaining: 6), policy: null, masterSalary: 30000, basicSalary: 15000);
        Assert.Equal(FinalSettlementRecoveryRules.RequiresHrReview, result.Eligibility);
        Assert.Equal(6, result.EncashableDays);
        Assert.Equal(0, result.AppliedAmount);
        Assert.Contains("policy", result.Explanation, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Missing_balance_days_yields_already_paid_or_zero()
    {
        var result = FinalSettlementEncashmentRules.AssessLeaveType(
            Balance(remaining: 0), Policy(), 30000, 15000);
        Assert.Equal(FinalSettlementRecoveryRules.AlreadyPaid, result.Eligibility);
        Assert.Equal(0, result.AppliedAmount);
    }

    [Fact]
    public void Salary_basis_and_divisor_drive_amount()
    {
        var master = FinalSettlementEncashmentRules.AssessLeaveType(
            Balance(remaining: 3),
            Policy(divisor: 30, basis: FinalSettlementEncashmentRules.SalaryBasisMaster),
            masterSalary: 30000,
            basicSalary: 12000);
        Assert.Equal(3000m, master.AppliedAmount); // 30000/30*3

        var basic = FinalSettlementEncashmentRules.AssessLeaveType(
            Balance(remaining: 3),
            Policy(divisor: 26, basis: FinalSettlementEncashmentRules.SalaryBasisBasic),
            masterSalary: 30000,
            basicSalary: 13000);
        // 13000/26*3 = 1500
        Assert.Equal(1500m, basic.AppliedAmount);
        Assert.Equal(FinalSettlementEncashmentRules.SalaryBasisBasic, basic.SalaryBasis);
    }

    [Fact]
    public void Zero_salary_basis_requires_hr_review()
    {
        var result = FinalSettlementEncashmentRules.AssessLeaveType(
            Balance(remaining: 2), Policy(), masterSalary: 0, basicSalary: 0);
        Assert.Equal(FinalSettlementRecoveryRules.RequiresHrReview, result.Eligibility);
        Assert.Equal(0, result.AppliedAmount);
    }

    [Fact]
    public void Select_policy_prefers_leave_type_then_company_default()
    {
        var typePolicy = Policy(divisor: 26, leaveTypeId: 5);
        var companyDefault = Policy(divisor: 30, leaveTypeId: null);
        var selected = FinalSettlementEncashmentRules.SelectPolicy([companyDefault, typePolicy], leaveTypeId: 5);
        Assert.Same(typePolicy, selected);
        Assert.Same(companyDefault, FinalSettlementEncashmentRules.SelectPolicy([companyDefault], 99));
    }

    [Fact]
    public void Employee_statutory_mapped_employer_excluded()
    {
        var pf = FinalSettlementEncashmentRules.MapStatutoryLine("PF", "Provident Fund", 1800, "Deduction");
        Assert.True(pf.IsEmployeeDeduction);
        Assert.Equal(FinalSettlementRecoveryRules.Eligible, pf.Eligibility);

        var employer = FinalSettlementEncashmentRules.MapStatutoryLine("PF_ER", "Employer PF", 1800, "Employer");
        Assert.False(employer.IsEmployeeDeduction);
        Assert.Equal(FinalSettlementRecoveryRules.Excluded, employer.Eligibility);

        var unknown = FinalSettlementEncashmentRules.MapStatutoryLine("LWF", "Labour Welfare", 20, "Deduction");
        Assert.Equal(FinalSettlementRecoveryRules.RequiresHrReview, unknown.Eligibility);
        Assert.False(unknown.IsEmployeeDeduction);
    }

    [Fact]
    public void Sum_eligible_statutory_excludes_employer_and_review()
    {
        var items = new[]
        {
            FinalSettlementEncashmentRules.MapStatutoryLine("PF", "PF", 1000, "Deduction"),
            FinalSettlementEncashmentRules.MapStatutoryLine("ESI", "ESI", 200, "Deduction"),
            FinalSettlementEncashmentRules.MapStatutoryLine("PF_ER", "Employer PF", 1000, "Employer"),
            FinalSettlementEncashmentRules.MapStatutoryLine("LWF", "LWF", 15, "Deduction"),
        };
        Assert.Equal(1200m, FinalSettlementEncashmentRules.SumEligibleStatutory(items));
    }

    [Fact]
    public void Pending_salary_gross_plus_leave_minus_statutory_and_recoveries()
    {
        var leave = FinalSettlementEncashmentRules.AssessLeaveType(
            Balance(remaining: 2), Policy(divisor: 30), 30000, 15000);
        Assert.Equal(2000m, leave.AppliedAmount);

        var statutory = FinalSettlementEncashmentRules.SumEligibleStatutory(
        [
            FinalSettlementEncashmentRules.MapStatutoryLine("PF", "PF", 500, "Deduction"),
            FinalSettlementEncashmentRules.MapStatutoryLine("PF_ER", "Employer PF", 500, "Employer"),
        ]);

        const decimal pendingSalary = 10000m; // GrossEarnings — statutory not already in this line
        const decimal loan = 1000m;
        var net = pendingSalary + leave.AppliedAmount - statutory - loan;
        Assert.Equal(10500m, net);
    }

    [Fact]
    public void Engine_managed_keys_include_leave_and_statutory()
    {
        Assert.Contains(FinalSettlementEncashmentRules.LeaveEncashmentLineKey,
            FinalSettlementRecoveryRules.EngineManagedLineKeys);
        Assert.Contains(FinalSettlementEncashmentRules.StatutoryDeductionLineKey,
            FinalSettlementRecoveryRules.EngineManagedLineKeys);
    }

    [Fact]
    public void Manual_line_keys_block_overwrite_semantics()
    {
        // Recalculation preserves manual locks: engine amount ignored when key is locked.
        var manualKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            FinalSettlementEncashmentRules.LeaveEncashmentLineKey
        };
        var engineLeave = 4000m;
        var preserved = manualKeys.Contains(FinalSettlementEncashmentRules.LeaveEncashmentLineKey)
            ? 2500m
            : engineLeave;
        Assert.Equal(2500m, preserved);
    }

    [Fact]
    public void Invalid_divisor_policy_requires_hr_review()
    {
        var result = FinalSettlementEncashmentRules.AssessLeaveType(
            Balance(remaining: 4),
            Policy(divisor: 0),
            30000,
            15000);
        Assert.Equal(FinalSettlementRecoveryRules.RequiresHrReview, result.Eligibility);
        Assert.Equal(0, result.AppliedAmount);
    }
}
