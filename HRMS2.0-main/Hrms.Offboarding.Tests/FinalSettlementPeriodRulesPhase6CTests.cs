using Hrms.Models.Offboarding;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Implementation.Offboarding;
using Hrms.Services.Implementation.Payroll;
using Xunit;

namespace Hrms.Offboarding.Tests;

public class FinalSettlementPeriodRulesPhase6CTests
{
    [Fact]
    public void Period_end_is_confirmed_lwd()
    {
        var period = FinalSettlementPeriodRules.Resolve(
            confirmedLwd: new DateOnly(2026, 3, 15),
            joinDate: new DateOnly(2024, 1, 1),
            paidThroughDate: null);
        Assert.Equal(new DateOnly(2026, 3, 15), period.PeriodEnd);
        Assert.Equal(new DateOnly(2026, 3, 1), period.PeriodStart);
        Assert.True(FinalSettlementPeriodRules.HasPayableDays(period));
    }

    [Fact]
    public void Join_date_later_than_month_start_wins()
    {
        var period = FinalSettlementPeriodRules.Resolve(
            confirmedLwd: new DateOnly(2026, 3, 20),
            joinDate: new DateOnly(2026, 3, 10),
            paidThroughDate: null);
        Assert.Equal(new DateOnly(2026, 3, 10), period.PeriodStart);
        Assert.Equal(new DateOnly(2026, 3, 20), period.PeriodEnd);
    }

    [Fact]
    public void Join_and_leave_same_month()
    {
        var period = FinalSettlementPeriodRules.Resolve(
            confirmedLwd: new DateOnly(2026, 2, 28),
            joinDate: new DateOnly(2026, 2, 5),
            paidThroughDate: null);
        Assert.Equal(new DateOnly(2026, 2, 5), period.PeriodStart);
        Assert.Equal(new DateOnly(2026, 2, 28), period.PeriodEnd);
    }

    [Fact]
    public void Leap_year_february_lwd()
    {
        var period = FinalSettlementPeriodRules.Resolve(
            confirmedLwd: new DateOnly(2024, 2, 29),
            joinDate: new DateOnly(2020, 1, 1),
            paidThroughDate: null);
        Assert.Equal(new DateOnly(2024, 2, 1), period.PeriodStart);
        Assert.Equal(new DateOnly(2024, 2, 29), period.PeriodEnd);
    }

    [Fact]
    public void Year_boundary_month_start()
    {
        var period = FinalSettlementPeriodRules.Resolve(
            confirmedLwd: new DateOnly(2027, 1, 5),
            joinDate: new DateOnly(2025, 6, 1),
            paidThroughDate: null);
        Assert.Equal(new DateOnly(2027, 1, 1), period.PeriodStart);
        Assert.Equal(new DateOnly(2027, 1, 5), period.PeriodEnd);
    }

    [Fact]
    public void Paid_through_advances_period_start()
    {
        var period = FinalSettlementPeriodRules.Resolve(
            confirmedLwd: new DateOnly(2026, 3, 20),
            joinDate: new DateOnly(2024, 1, 1),
            paidThroughDate: new DateOnly(2026, 3, 10));
        Assert.Equal(new DateOnly(2026, 3, 11), period.PeriodStart);
        Assert.Equal(new DateOnly(2026, 3, 10), period.PaidThroughDate);
    }

    [Fact]
    public void Paid_through_lwd_yields_no_payable_days()
    {
        var period = FinalSettlementPeriodRules.Resolve(
            confirmedLwd: new DateOnly(2026, 3, 15),
            joinDate: new DateOnly(2024, 1, 1),
            paidThroughDate: new DateOnly(2026, 3, 15));
        Assert.False(FinalSettlementPeriodRules.HasPayableDays(period));
    }

    [Fact]
    public void Missing_lwd_throws()
    {
        Assert.Throws<ProfileRuleException>(() => FinalSettlementPeriodRules.EnsureConfirmedLwd(null));
    }

    [Fact]
    public void Lwd_before_join_throws()
    {
        Assert.Throws<ProfileRuleException>(() =>
            FinalSettlementPeriodRules.Resolve(
                confirmedLwd: new DateOnly(2026, 1, 1),
                joinDate: new DateOnly(2026, 2, 1),
                paidThroughDate: null));
    }

    [Theory]
    [InlineData("Draft")]
    [InlineData("Calculated")]
    [InlineData("Rejected")]
    [InlineData("UPLOADED")]
    public void Editable_statuses_allow_calculate(string status) =>
        Assert.True(ExitSettlementRules.CanCalculate(status));

    [Theory]
    [InlineData("PendingFinanceApproval")]
    [InlineData("PENDING_APPROVAL")]
    [InlineData("Approved")]
    [InlineData("APPROVED")]
    [InlineData("Paid")]
    [InlineData("Completed")]
    public void Locked_statuses_block_calculate(string status)
    {
        Assert.False(ExitSettlementRules.CanCalculate(status));
        Assert.Throws<ProfileRuleException>(() => ExitSettlementRules.EnsureCanCalculate(status));
    }

    [Fact]
    public void Pending_salary_line_key_is_stable() =>
        Assert.Equal("pending_salary", FinalSettlementPeriodRules.PendingSalaryLineKey);

    [Fact]
    public void Payroll_engine_is_reused_for_mid_month_factor()
    {
        // Smoke: same SalaryCalculationEngine used by monthly payroll; mid-month attendance proration.
        var components = new List<PayComponentSpec>
        {
            new("BASIC", "Basic", "Earning", "PercentOf", 50, "MASTER", null, null, true, true, true, 1, true),
            new("HRA", "HRA", "Earning", "PercentOf", 50, "BASIC", null, null, true, false, false, 2, true),
        };
        var full = SalaryCalculationEngine.Calculate(10000, components, [], new AttendanceInput(30, 30, 0, 0, 0, 0));
        var half = SalaryCalculationEngine.Calculate(10000, components, [], new AttendanceInput(30, 15, 0, 0, 0, 0));
        Assert.True(full.GrossEarnings > half.GrossEarnings);
        Assert.True(half.GrossEarnings > 0);
        // Engine proration is attendance DaysWorked/WorkingDays (not a hardcoded /30 estimate).
        Assert.Equal(15m, half.Attendance.DaysWorked);
        Assert.Equal(30m, half.Attendance.WorkingDays);
    }

    [Fact]
    public void Snapshot_mapper_flags_manual_pending_adjustment()
    {
        var settlement = new Hrms.Entities.FullAndFinalSettlement
        {
            CalculationSnapshotJson = """
                {"offboardingId":"00000000-0000-0000-0000-000000000001","employeeId":"00000000-0000-0000-0000-000000000002","periodStart":"2026-03-01","periodEnd":"2026-03-15","confirmedLwd":"2026-03-15","joinDate":"2024-01-01","periodBasisNote":"test","masterSalary":10000,"grossEarnings":5000,"totalDeductions":0,"netPay":5000,"pendingSalaryAmount":5000,"calculatedAt":"2026-03-16T00:00:00Z","attendance":{"workingDays":15,"daysWorked":15,"leaveDays":0,"lateDays":0,"paidLeaveDays":0,"nightShiftDays":0,"attendanceRowCount":15},"earningsBreakdown":[],"deductionBreakdown":[],"engine":"SalaryCalculationEngine","mappingNote":"x"}
                """,
            CalculatedAt = DateTime.UtcNow
        };
        var lines = new List<PeopleSettlementLineDto>
        {
            new("pending_salary", "Pending / notice-period salary", "EARNING", 4800)
        };
        var dto = SettlementCalculationSnapshotMapper.ToDto(settlement, lines, "HR User");
        Assert.NotNull(dto);
        Assert.True(dto!.PendingSalaryManuallyAdjusted);
        Assert.Equal(4800m, dto.PendingSalaryAmount);
        Assert.Equal(5000m, dto.GrossEarnings);
    }

    [Fact]
    public void Phase2_to_6b_regression_hooks_remain()
    {
        Assert.False(PeopleOffboardingRules.SettlementComplete("UPLOADED"));
        Assert.False(PeopleOffboardingRules.SettlementComplete("Approved"));
        Assert.True(PeopleOffboardingRules.SettlementComplete("Paid"));
        Assert.True(PeopleOffboardingRules.IsAssetHandoverEligible("Approved"));
        Assert.Equal(PeoplePayrollRules.Released, "Released");
    }
}
