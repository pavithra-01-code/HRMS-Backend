using Hrms.Services.Implementation.Payroll;
using Xunit;

namespace Hrms.Payroll.Tests;

public class PtHalfYearlyCalculationTests
{
    static readonly string Conditions = PtPolicy.DefaultHalfYearlyConditionsJson();
    static readonly string Bands = PtPolicy.CompanyBandsCsv;

    static StatutorySpec PtRule() =>
        new("PT", "TN", null, 208m, null, null, true, null, null, Bands, "PT-TN", null, "PtEligible", null, null, null, Conditions);

    static List<PayComponentSpec> Pack() =>
    [
        new("BASIC", "Basic", "Earning", "PercentOf", 50m, "MASTER", null, null, true, false, false, 1, true, true),
        new("SPECIAL", "Special", "Earning", "Balance", null, null, null, null, true, false, false, 2, true, true),
        new("PT", "Professional Tax", "Deduction", "Statutory", null, null, null, null, false, false, false, 8),
    ];

    static decimal Amount(PayLineResult result, string code) =>
        result.Lines.First(row => row.Code == code).Amount;

    static PtRuntimeContext Ctx(decimal priorGross, decimal priorPt, int year, DateOnly? join = null) =>
        new(priorGross, priorPt, join, null, false, null, year);

    [Fact]
    public void Full_six_month_employee_reconciles_to_1250()
    {
        var apr = SalaryCalculationEngine.Calculate(80000m, Pack(), [PtRule()], new AttendanceInput(30, 30, 0, 0, 0, 0), payrollMonth: 4, ptContext: Ctx(0, 0, 2025));
        Assert.Equal(208m, Amount(apr, "PT"));

        var sep = SalaryCalculationEngine.Calculate(
            80000m, Pack(), [PtRule()], new AttendanceInput(30, 30, 0, 0, 0, 0),
            payrollMonth: 9,
            ptContext: Ctx(priorGross: 400000m, priorPt: 1040m, year: 2025));

        Assert.Equal(210m, Amount(sep, "PT"));
        Assert.NotNull(sep.Pt);
        Assert.Equal(480000m, sep.Pt!.CumulativeEarnedGross);
        Assert.Equal(1250m, sep.Pt.HalfYearlyLiability);
        Assert.Equal(210m, sep.Pt.FinalAdjustment);
        Assert.Contains("action=Reconciliation", sep.CalculationTrace);
    }

    [Fact]
    public void New_joiner_in_july_reconciles_to_1250()
    {
        var join = new DateOnly(2025, 7, 1);
        var jul = SalaryCalculationEngine.Calculate(
            30000m, Pack(), [PtRule()], new AttendanceInput(30, 30, 0, 0, 0, 0),
            payrollMonth: 7, ptContext: Ctx(0, 0, 2025, join));
        Assert.Equal(208m, Amount(jul, "PT"));

        var aug = SalaryCalculationEngine.Calculate(
            30000m, Pack(), [PtRule()], new AttendanceInput(30, 30, 0, 0, 0, 0),
            payrollMonth: 8, ptContext: Ctx(30000m, 208m, 2025, join));
        Assert.Equal(208m, Amount(aug, "PT"));

        var sep = SalaryCalculationEngine.Calculate(
            30000m, Pack(), [PtRule()], new AttendanceInput(30, 30, 0, 0, 0, 0),
            payrollMonth: 9, ptContext: Ctx(60000m, 416m, 2025, join));
        Assert.Equal(834m, Amount(sep, "PT"));
        Assert.Equal(90000m, sep.Pt!.CumulativeEarnedGross);
        Assert.Equal(1250m, sep.Pt.HalfYearlyLiability);
    }

    [Fact]
    public void Zero_slab_refunds_prior_advances()
    {
        var sep = SalaryCalculationEngine.Calculate(
            3000m, Pack(), [PtRule()], new AttendanceInput(30, 30, 0, 0, 0, 0),
            payrollMonth: 9, ptContext: Ctx(15000m, 416m, 2025));
        Assert.Equal(-416m, Amount(sep, "PT"));
        Assert.Equal(416m, sep.Pt!.CreditRefund);
        Assert.Contains("PT_CREDIT=416", sep.CalculationTrace);
    }

    [Theory]
    [InlineData(25000, 180)]
    [InlineData(40000, 425)]
    [InlineData(55000, 930)]
    [InlineData(70000, 1025)]
    [InlineData(108000, 1250)]
    public void Reconciliation_matches_company_slabs(decimal cumulative, decimal liability)
    {
        var current = 10000m;
        var priorGross = cumulative - current;
        var sep = SalaryCalculationEngine.Calculate(
            current, Pack(), [PtRule()], new AttendanceInput(30, 30, 0, 0, 0, 0),
            payrollMonth: 9, ptContext: Ctx(priorGross, 0, 2025));
        Assert.Equal(liability, Amount(sep, "PT"));
        Assert.Equal(liability, sep.Pt!.HalfYearlyLiability);
    }

    [Fact]
    public void March_reconciliation_uses_second_assessment_period()
    {
        var mar = SalaryCalculationEngine.Calculate(
            80000m, Pack(), [PtRule()], new AttendanceInput(30, 30, 0, 0, 0, 0),
            payrollMonth: 3, ptContext: Ctx(400000m, 1040m, 2026));
        Assert.Equal(210m, Amount(mar, "PT"));
        Assert.Equal("2025-H2", mar.Pt!.AssessmentPeriodKey);
    }

    [Fact]
    public void Legacy_fixed_months_still_work_without_half_yearly()
    {
        StatutorySpec[] legacy =
        [
            new("PT", "TN", null, 1250m, null, null, true, null, "3,9", null, "PT-TN")
        ];
        var sep = SalaryCalculationEngine.Calculate(40000m, Pack(), legacy, new AttendanceInput(30, 30, 0, 0, 0, 0), payrollMonth: 9);
        Assert.Equal(1250m, Amount(sep, "PT"));
        var jan = SalaryCalculationEngine.Calculate(40000m, Pack(), legacy, new AttendanceInput(30, 30, 0, 0, 0, 0), payrollMonth: 1);
        Assert.Equal(0m, Amount(jan, "PT"));
    }

    [Fact]
    public void Exempt_employee_is_skipped_when_excludeExempt_enabled()
    {
        var conditions = Conditions.Replace("\"excludeExempt\":false", "\"excludeExempt\":true");
        var rule = new StatutorySpec("PT", "TN", null, 208m, null, null, true, null, null, Bands, "PT-TN", null, "PtEligible", null, null, null, conditions);
        var apr = SalaryCalculationEngine.Calculate(
            80000m, Pack(), [rule], new AttendanceInput(30, 30, 0, 0, 0, 0),
            payrollMonth: 4,
            ptContext: new PtRuntimeContext(0, 0, null, null, true, "Board approved", 2025));
        Assert.Equal(0m, Amount(apr, "PT"));
        Assert.Equal("Exempt", apr.Pt!.Status);
    }

    [Fact]
    public void Policy_parse_reads_configurable_advance_amount()
    {
        var policy = PtPolicy.Parse(Conditions);
        Assert.True(policy.IsHalfYearly);
        Assert.Equal(208m, policy.MonthlyAdvanceAmount);
        Assert.Contains(9, policy.FinalAdjustmentMonths);
        Assert.Contains(3, policy.FinalAdjustmentMonths);
        Assert.DoesNotContain(9, policy.AdvanceDeductionMonths);
        Assert.True(policy.DeferAdvanceWhenZeroEarnedGross);
    }

    [Fact]
    public void Zero_earned_gross_defers_advance_without_negative_net()
    {
        var nov = SalaryCalculationEngine.Calculate(
            18500m, Pack(), [PtRule()], new AttendanceInput(21, 0, 0, 0, 0, 21),
            payrollMonth: 11, ptContext: Ctx(0, 0, 2026));
        Assert.Equal(0m, Amount(nov, "PT"));
        Assert.Equal(0m, nov.NetPay);
        Assert.Equal("Deferred", nov.Pt!.MonthAction);
        Assert.Equal("DeferredZeroPay", nov.Pt.Status);
        Assert.Equal(208m, nov.Pt.MonthlyAdvance);
        Assert.Contains("action=Deferred", nov.CalculationTrace);
    }

    [Fact]
    public void Paid_month_catches_up_deferred_advance()
    {
        var dec = SalaryCalculationEngine.Calculate(
            18500m, Pack(), [PtRule()], new AttendanceInput(21, 21, 0, 0, 0, 0),
            payrollMonth: 12,
            ptContext: new PtRuntimeContext(0, 0, null, null, false, null, 2026, PriorDeferredAdvances: 208m));
        Assert.Equal(416m, Amount(dec, "PT"));
        Assert.Equal("AdvanceWithCatchUp", dec.Pt!.MonthAction);
    }
}
