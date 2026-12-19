using Hrms.Services.Implementation.Payroll;
using Xunit;

namespace Hrms.Payroll.Tests;

public class SalaryCalculationEngineTests
{
    static readonly StatutorySpec[] Statutes =
    [
        new("PF", "IN", 0.12m, null, null, 15000m, true, 0.12m, null, null, "PF-IN"),
        new("ESI", "IN", 0.0075m, null, null, 21000m, true, 0.0325m, null, null, "ESI-IN"),
        new("PT", "TN", null, 1250m, null, null, true, null, "3,9", null, "PT-TN")
    ];

    [Fact]
    public void Preserves_aetram_formulas_for_september_proration()
    {
        var result = SalaryCalculationEngine.Calculate(
            128200m,
            AetramPack(),
            Statutes,
            new AttendanceInput(30, 24, 0, 0, 0, 0),
            payrollMonth: 9);

        Assert.Equal(51280m, Amount(result, "BASIC"));
        Assert.Equal(25640m, Amount(result, "HRA"));
        Assert.Equal(4272m, Amount(result, "LTA"));
        Assert.Equal(21368m, Amount(result, "SPECIAL"));
        Assert.Equal(102560m, result.GrossEarnings);
        Assert.Equal(1800m, Amount(result, "PF"));
        Assert.Equal(1250m, Amount(result, "PT"));
        Assert.Equal(0m, Amount(result, "ESI"));
        Assert.Equal(3050m, result.TotalDeductions);
        Assert.Equal(99510m, result.NetPay);
    }

    [Fact]
    public void Excludes_an_earning_from_gross_without_removing_it_from_pay()
    {
        var components = AetramPack().Select(row => row.Code == "HRA" ? row with { IncludeInGross = false } : row).ToList();
        var result = SalaryCalculationEngine.Calculate(128200m, components, Statutes, new AttendanceInput(30, 24, 0, 0, 0, 0), payrollMonth: 9);

        Assert.Equal(25640m, Amount(result, "HRA"));
        Assert.Equal(76920m, result.GrossEarnings);
        Assert.Equal(99510m, result.NetPay);
    }

    [Fact]
    public void Paid_leave_does_not_reduce_payable_salary()
    {
        var withoutLeave = SalaryCalculationEngine.Calculate(
            30000m,
            SmallPack(hraPf: false),
            Statutes,
            new AttendanceInput(30, 20, 10, 0, 0, 0),
            payrollMonth: 1);
        var withPaidLeave = SalaryCalculationEngine.Calculate(
            30000m,
            SmallPack(hraPf: false),
            Statutes,
            new AttendanceInput(30, 20, 10, 0, 10, 0),
            payrollMonth: 1);

        Assert.True(withPaidLeave.GrossEarnings > withoutLeave.GrossEarnings);
        Assert.Equal(30m, withPaidLeave.Attendance.DaysWorked + withPaidLeave.Attendance.PaidLeaveDays);
    }

    [Fact]
    public void Missing_statutory_rule_throws_instead_of_silent_fallback()
    {
        Assert.Throws<InvalidOperationException>(() =>
            SalaryCalculationEngine.Calculate(
                20000m,
                SmallPack(hraPf: true),
                [],
                new AttendanceInput(30, 30, 0, 0, 0, 0),
                payrollMonth: 1));
    }

    [Fact]
    public void Uses_pf_eligible_earnings_for_the_pf_wage()
    {
        var fullMonth = new AttendanceInput(30, 30, 0, 0, 0, 0);
        var basicOnly = SalaryCalculationEngine.Calculate(20000m, SmallPack(hraPf: false), Statutes, fullMonth, payrollMonth: 1);
        var both = SalaryCalculationEngine.Calculate(20000m, SmallPack(hraPf: true), Statutes, fullMonth, payrollMonth: 1);

        Assert.Equal(1200m, Amount(basicOnly, "PF"));
        Assert.Equal(1800m, Amount(both, "PF"));
    }

    [Fact]
    public void Uses_pt_eligible_wage_base_and_salary_bands()
    {
        var components = new List<PayComponentSpec>
        {
            Spec("BASIC", "PercentOf", 50, null, true, true, 1) with { IsPtEligible = true },
            Spec("HRA", "PercentOf", 25, null, true, false, 2) with { IsPtEligible = false },
            Spec("SPECIAL", "Balance", null, null, true, false, 3) with { IsPtEligible = true },
            Deduction("PF", "Statutory", 6),
            Deduction("PT", "Statutory", 8),
        };
        StatutorySpec[] rules =
        [
            new("PF", "IN", 0.12m, null, null, 15000m, true, 0.12m, null, null, "PF-IN"),
            new("PT", "TN", null, null, null, null, true, null, "3,9", "0:21000:0|21001:30000:180|30001::1250", "PT-TN", null, "PtEligible")
        ];
        var result = SalaryCalculationEngine.Calculate(40000m, components, rules, new AttendanceInput(30, 30, 0, 0, 0, 0), payrollMonth: 3);

        // PT wage = BASIC 20000 + SPECIAL 10000 = 30000 → band 180
        Assert.Equal(180m, Amount(result, "PT"));
        Assert.Contains("PT=180", result.CalculationTrace);
    }

    [Fact]
    public void Posts_lwf_employee_and_employer_fixed_amounts()
    {
        var components = new List<PayComponentSpec>
        {
            Spec("BASIC", "PercentOf", 50, null, true, true, 1) with { IsLwfEligible = true },
            Deduction("PF", "Statutory", 6),
            Deduction("LWF", "Statutory", 9),
        };
        StatutorySpec[] rules =
        [
            new("PF", "IN", 0.12m, null, null, 15000m, true, 0.12m, null, null, "PF-IN"),
            new("LWF", "IN", null, 20m, null, null, true, null, null, null, "LWF-IN", null, "LwfEligible", null, 20m, "Fixed")
        ];
        var result = SalaryCalculationEngine.Calculate(20000m, components, rules, new AttendanceInput(30, 30, 0, 0, 0, 0), payrollMonth: 1);

        Assert.Equal(20m, Amount(result, "LWF"));
        Assert.Equal(20m, result.EmployerLines!.Single(row => row.Code == "EMP_LWF").Amount);
    }

    [Fact]
    public void Prorates_only_components_marked_proratable()
    {
        var components = new List<PayComponentSpec>
        {
            Spec("BASIC", "PercentOf", 50, null, prorate: true, pf: true),
            Spec("FIXED", "FixedAmount", null, 1000m, prorate: false, pf: false)
        };
        var result = SalaryCalculationEngine.Calculate(10000m, components, [], new AttendanceInput(30, 15, 0, 0, 0, 0));

        Assert.Equal(2500m, Amount(result, "BASIC"));
        Assert.Equal(1000m, Amount(result, "FIXED"));
        Assert.Equal(3500m, result.GrossEarnings);
    }

    [Fact]
    public void Proratable_fixed_deduction_is_zero_on_full_lop()
    {
        var components = new List<PayComponentSpec>
        {
            Spec("BASIC", "PercentOf", 50, null, prorate: true, pf: false),
            Spec("HRA", "PercentOf", 20, null, prorate: true, pf: false),
            Spec("SPECIAL", "Balance", null, null, prorate: true, pf: false),
            new("UAT_DED", "UAT Deduction", "Deduction", "FixedAmount", null, null, 100m, null, true, false, false, 90, false)
        };
        var result = SalaryCalculationEngine.Calculate(
            6000m,
            components,
            [],
            new AttendanceInput(21, 0, 0, 0, 0, 0, 0, 21, 21));

        Assert.Equal(0m, result.GrossEarnings);
        Assert.Equal(0m, Amount(result, "UAT_DED"));
        Assert.Equal(0m, result.TotalDeductions);
        Assert.Equal(0m, result.NetPay);
    }

    [Fact]
    public void Keeps_deductions_out_of_gross()
    {
        var result = SalaryCalculationEngine.Calculate(60000m, StaffPack(), Statutes, new AttendanceInput(30, 30, 0, 0, 0, 0), payrollMonth: 1);
        Assert.Equal(60000m, result.GrossEarnings);
        Assert.Equal(1800m, result.TotalDeductions);
        Assert.Equal(58200m, result.NetPay);
    }

    [Fact]
    public void Keeps_full_month_earnings_equal_to_the_entered_gross()
    {
        var result = SalaryCalculationEngine.Calculate(
            128200m,
            AetramPack(),
            Statutes,
            new AttendanceInput(30, 30, 0, 0, 0, 0),
            payrollMonth: 1);

        Assert.Equal(64100m, Amount(result, "BASIC"));
        Assert.Equal(32050m, Amount(result, "HRA"));
        Assert.Equal(5340m, Amount(result, "LTA"));
        Assert.Equal(128200m, result.NetPay + result.TotalDeductions);
        Assert.Equal(1800m, Amount(result, "PF"));
        Assert.Equal(0m, Amount(result, "PT"));
    }

    [Fact]
    public void Rebalances_an_earning_override_and_honors_a_balance_override()
    {
        var fullMonth = new AttendanceInput(30, 30, 0, 0, 0, 0);
        var shifted = SalaryCalculationEngine.Calculate(
            128200m,
            AetramPack(),
            Statutes,
            fullMonth,
            new Dictionary<string, decimal> { ["BASIC"] = 40000m },
            payrollMonth: 1);
        Assert.Equal(40000m, Amount(shifted, "BASIC"));
        Assert.Equal(128200m, shifted.NetPay + shifted.TotalDeductions);

        var forced = SalaryCalculationEngine.Calculate(
            128200m,
            AetramPack(),
            Statutes,
            fullMonth,
            new Dictionary<string, decimal> { ["SPECIAL"] = 1000m },
            payrollMonth: 1);
        Assert.Equal(1000m, Amount(forced, "SPECIAL"));
    }

    [Fact]
    public void Charges_nothing_when_the_active_rule_does_not_apply()
    {
        StatutorySpec[] scoped =
        [
            new("PF", "IN", 0.12m, null, null, 15000m, false),
            new("ESI", "IN", 0.0075m, null, null, 21000m),
            new("PT", "TN", null, 1250m, null, null)
        ];
        var result = SalaryCalculationEngine.Calculate(
            128200m,
            AetramPack(),
            scoped,
            new AttendanceInput(30, 24, 0, 0, 0, 0),
            payrollMonth: 9);

        Assert.Equal(0m, Amount(result, "PF"));
        Assert.Equal(1250m, Amount(result, "PT"));
        Assert.Equal(102560m, result.GrossEarnings);
        Assert.Equal(1250m, result.TotalDeductions);
        Assert.Equal(101310m, result.NetPay);
    }

    static List<PayComponentSpec> AetramPack() =>
    [
        Spec("BASIC", "PercentOf", 50, null, true, true, 1),
        Spec("HRA", "PercentOf", 25, null, true, false, 2),
        Spec("LTA", "FixedAmount", null, 5340m, true, false, 3),
        Spec("SPECIAL", "Balance", null, null, true, false, 4),
        Spec("OTHER_EARN", "FixedAmount", null, 0m, true, false, 5),
        Deduction("PF", "Statutory", 6),
        Deduction("ESI", "Statutory", 7),
        Deduction("PT", "Statutory", 8),
        Deduction("VPF", "FixedAmount", 9, 0),
        Deduction("TDS", "Statutory", 10, 0),
        Deduction("OTHER_DED", "FixedAmount", 11, 0)
    ];

    static List<PayComponentSpec> SmallPack(bool hraPf) =>
    [
        Spec("BASIC", "PercentOf", 50, null, true, true, 1),
        Spec("HRA", "PercentOf", 25, null, true, hraPf, 2),
        Deduction("PF", "Statutory", 6)
    ];

    static List<PayComponentSpec> StaffPack() =>
    [
        Spec("BASIC", "PercentOf", 50, null, true, true, 1),
        Spec("HRA", "PercentOf", 25, null, true, false, 2),
        Spec("SPECIAL", "Balance", null, null, true, false, 3),
        Deduction("PF", "Statutory", 6)
    ];

    static PayComponentSpec Spec(string code, string formula, decimal? percent, decimal? amount, bool prorate, bool pf, int order = 1) =>
        new(code, code, "Earning", formula, percent, formula == "PercentOf" ? "MASTER" : null, amount, null, prorate, pf, false, order, true);

    static PayComponentSpec Deduction(string code, string formula, int order, decimal amount = 0) =>
        new(code, code, "Deduction", formula, null, null, amount, null, false, false, false, order, false);

    static decimal Amount(PayLineResult result, string code) =>
        result.Lines.Single(row => row.Code == code).Amount;

    [Fact]
    public void Separate_lop_deduction_matches_acceptance_case_24_19_3_2()
    {
        // 24 scheduled / 19 present / 3 paid leave / 2 LOP → 22 paid days; LOP = 30000/24*2 = 2500 once.
        var attendance = new AttendanceInput(24, 19, 5, 0, 3, 0, 0, 2, 2);
        var full = SalaryCalculationEngine.Calculate(
            30000m,
            SmallPack(hraPf: false),
            Statutes,
            new AttendanceInput(24, 24, 0, 0, 0, 0),
            payrollMonth: 1,
            lopPolicy: new LopPolicy("SeparateLOPDeduction", 24m, "Master"));
        var result = SalaryCalculationEngine.Calculate(
            30000m,
            SmallPack(hraPf: false),
            Statutes,
            attendance,
            payrollMonth: 1,
            lopPolicy: new LopPolicy("SeparateLOPDeduction", 24m, "Master"));

        Assert.Equal(22m, result.Attendance.DaysWorked + result.Attendance.PaidLeaveDays);
        Assert.Equal(2m, result.Attendance.ExplicitLopDays);
        Assert.Equal(2500m, result.LopDeductionAmount);
        Assert.Equal(2500m, Amount(result, "LOP"));
        Assert.Equal(full.GrossEarnings, result.GrossEarnings); // earnings not prorated; LOP deducted once
        Assert.Equal("SeparateLOPDeduction", result.LopMode);
    }

    [Fact]
    public void Prorated_lop_does_not_emit_separate_lop_line()
    {
        var attendance = new AttendanceInput(24, 19, 5, 0, 3, 0, 0, 2, 2);
        var full = SalaryCalculationEngine.Calculate(
            30000m,
            SmallPack(hraPf: false),
            Statutes,
            new AttendanceInput(24, 24, 0, 0, 0, 0),
            payrollMonth: 1);
        var result = SalaryCalculationEngine.Calculate(
            30000m,
            SmallPack(hraPf: false),
            Statutes,
            attendance,
            payrollMonth: 1,
            lopPolicy: new LopPolicy("ProratedEarnings", 24m, "Master"));

        Assert.Equal(22m / 24m, result.GrossEarnings / full.GrossEarnings, 4);
        Assert.DoesNotContain(result.Lines, row => row.Code.Equals("LOP", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(2m, result.Attendance.ExplicitLopDays);
        Assert.True(result.LopDeductionAmount > 0);
        Assert.Equal("ProratedEarnings", result.LopMode);
    }

    [Fact]
    public void Monthly_percentage_tds_uses_taxable_wage_not_annual_projection()
    {
        var statutes = Statutes.Concat(
        [
            new StatutorySpec(
                "TDS", "IN", 0.10m, null, null, null, true, null, null, null, "TDS-IN",
                Guid.NewGuid(), "Taxable", null, null, "Percent",
                """{"calculationMode":"Monthly","monthlyCalculationType":"Percentage","useAnnualSlabs":false}""")
        ]).ToArray();
        var result = SalaryCalculationEngine.Calculate(
            100000m,
            AetramPack(),
            statutes,
            new AttendanceInput(30, 30, 0, 0, 0, 0),
            payrollMonth: 4);

        Assert.Equal(0.10m * result.GrossEarnings, Amount(result, "TDS"));
        Assert.Equal("Monthly", result.Tds?.CalculationMode);
    }

    [Fact]
    public void Monthly_fixed_tds_and_zero_salary_skip()
    {
        var statutes = Statutes.Concat(
        [
            new StatutorySpec(
                "TDS", "IN", null, 2500m, null, null, true, null, null, null, "TDS-FIX",
                Guid.NewGuid(), "Gross", null, null, "Fixed",
                """{"calculationMode":"Monthly","monthlyCalculationType":"Fixed","useAnnualSlabs":false}""")
        ]).ToArray();
        var paid = SalaryCalculationEngine.Calculate(
            50000m,
            AetramPack(),
            statutes,
            new AttendanceInput(30, 30, 0, 0, 0, 0),
            payrollMonth: 5);
        Assert.Equal(2500m, Amount(paid, "TDS"));

        var unpaid = SalaryCalculationEngine.Calculate(
            50000m,
            AetramPack(),
            statutes,
            new AttendanceInput(30, 0, 0, 0, 0, 0, 0, 30, 30),
            payrollMonth: 5);
        Assert.Equal(0m, Amount(unpaid, "TDS"));
        Assert.Equal("ZeroSalary", unpaid.Tds?.Status);
    }

    [Fact]
    public void Yearly_tds_uses_ytd_plus_projected_remaining_not_gross_times_twelve_alone()
    {
        var slabs = "0:400000:0|400000:800000:5|800000::10";
        var statutes = Statutes.Concat(
        [
            new StatutorySpec(
                "TDS", "IN", null, null, null, null, true, null, null, slabs, "TDS-YR",
                Guid.NewGuid(), "Taxable", null, null, "Slab",
                """{"calculationMode":"Yearly","useAnnualSlabs":true,"healthEducationCess":false,"considerDeclarations":false,"standardDeduction":75000,"projectionMethod":"YtdPlusProjectedRemaining"}""",
                "New", "FY 2025-26")
        ]).ToArray();

        var ctx = new TdsRuntimeContext(
            YtdTaxableIncomePrior: 200000m,
            YtdTdsDeductedPrior: 5000m,
            RemainingSalaryPaymentsAfterCurrent: 5,
            IsOnHold: false);

        var result = SalaryCalculationEngine.Calculate(
            100000m,
            AetramPack(),
            statutes,
            new AttendanceInput(30, 30, 0, 0, 0, 0),
            payrollMonth: 10,
            tdsContext: ctx);

        Assert.Equal("Yearly", result.Tds?.CalculationMode);
        Assert.True(result.Tds!.EstimatedAnnualTaxableIncome > 0);
        Assert.Contains("projection=YtdPlusProjectedRemaining", result.CalculationTrace);
        Assert.True(Amount(result, "TDS") <= result.Tds.RemainingTax + Amount(result, "TDS"));
        Assert.True(result.Tds.YtdTdsDeducted == 5000m);
    }

    [Fact]
    public void Yearly_tds_hold_and_completed_recovery_yield_zero()
    {
        var slabs = "0:400000:0|400000::10";
        var statutes = Statutes.Concat(
        [
            new StatutorySpec(
                "TDS", "IN", null, null, null, null, true, null, null, slabs, "TDS-YR",
                Guid.NewGuid(), "Taxable", null, null, "Slab",
                """{"calculationMode":"Yearly","useAnnualSlabs":true,"healthEducationCess":false,"considerDeclarations":false,"standardDeduction":0}""",
                "New", "FY 2025-26")
        ]).ToArray();

        var held = SalaryCalculationEngine.Calculate(
            100000m,
            AetramPack(),
            statutes,
            new AttendanceInput(30, 30, 0, 0, 0, 0),
            payrollMonth: 6,
            tdsContext: new TdsRuntimeContext(0, 0, 6, IsOnHold: true, HoldReason: "Medical leave"));
        Assert.Equal(0m, Amount(held, "TDS"));
        Assert.Equal("OnHold", held.Tds?.Status);

        var completed = SalaryCalculationEngine.Calculate(
            100000m,
            AetramPack(),
            statutes,
            new AttendanceInput(30, 30, 0, 0, 0, 0),
            payrollMonth: 6,
            tdsContext: new TdsRuntimeContext(500000m, 999999m, 3));
        Assert.Equal(0m, Amount(completed, "TDS"));
        Assert.Equal("Completed", completed.Tds?.Status);
    }

    static StatutorySpec DharshanYearlyTdsRule(bool considerDeclarations = true) =>
        new(
            "TDS", "IN", null, null, null, null, true, null, null,
            "0:400000:0|400001:800000:5|800001:1200000:10|1200001:1600000:15|1600001:2000000:20|2000001:2400000:25|2400000::30",
            "TDS-IN",
            Guid.NewGuid(), "Taxable", null, null, "Slab",
            """{"calculationMode":"Yearly","useAnnualSlabs":true,"considerDeclarations":true,"includePreviousEmployer":true,"applyRebate87A":true,"healthEducationCess":true,"healthEducationCessPercent":4,"considerSurcharge":false,"standardDeduction":75000,"projectionMethod":"YtdPlusProjectedRemaining","noMaxAnnualTaxable":true,"minAnnualTaxableIncome":400000}"""
                .Replace("\"considerDeclarations\":true", considerDeclarations ? "\"considerDeclarations\":true" : "\"considerDeclarations\":false"),
            "New", "2026-27");

    [Fact]
    public void Dharshan_2lakh_nov_yearly_tds_projects_remaining_fy_months()
    {
        // Nov FY2026-27: remaining after current = Dec–Mar (4). Master 2L, approved declarations 1.5L.
        var statutes = Statutes.Concat([DharshanYearlyTdsRule()]).ToArray();
        var result = SalaryCalculationEngine.Calculate(
            200000m,
            AetramPack(),
            statutes,
            new AttendanceInput(30, 30, 0, 0, 0, 0),
            payrollMonth: 11,
            approvedTaxDeductionAnnual: 150000m,
            taxRegime: "New",
            tdsContext: new TdsRuntimeContext(0, 0, 4));

        Assert.Equal(200000m, result.GrossEarnings);
        Assert.Equal(100000m, Amount(result, "BASIC"));
        Assert.Equal(50000m, Amount(result, "HRA"));
        Assert.Equal(5340m, Amount(result, "LTA"));
        Assert.Equal(44660m, Amount(result, "SPECIAL"));
        Assert.Equal("Yearly", result.Tds?.CalculationMode);
        Assert.Equal(200000m, result.Tds!.MonthlyTaxableIncome);
        Assert.Equal(4, result.Tds.RemainingSalaryPayments);
        var expectedAnnualTaxable =
            result.Tds.MonthlyTaxableIncome * (1 + result.Tds.RemainingSalaryPayments) - 75000m - 150000m;
        Assert.Equal(expectedAnnualTaxable, result.Tds.EstimatedAnnualTaxableIncome);
        Assert.True(Amount(result, "TDS") > 0);
        Assert.Equal(Amount(result, "TDS"), result.Tds.CurrentTds);
        Assert.Contains("rebate87A=unsupported", result.CalculationTrace);
        Assert.Contains($"TDS={Amount(result, "TDS").ToString(System.Globalization.CultureInfo.InvariantCulture)}", result.CalculationTrace);
    }

    [Fact]
    public void Dharshan_2lakh_prior_tds_reduces_monthly_withholding()
    {
        var statutes = Statutes.Concat([DharshanYearlyTdsRule()]).ToArray();
        var none = SalaryCalculationEngine.Calculate(
            200000m, AetramPack(), statutes, new AttendanceInput(30, 30, 0, 0, 0, 0),
            payrollMonth: 11, approvedTaxDeductionAnnual: 150000m, taxRegime: "New",
            tdsContext: new TdsRuntimeContext(0, 0, 4));
        var prior = SalaryCalculationEngine.Calculate(
            200000m, AetramPack(), statutes, new AttendanceInput(30, 30, 0, 0, 0, 0),
            payrollMonth: 11, approvedTaxDeductionAnnual: 150000m, taxRegime: "New",
            tdsContext: new TdsRuntimeContext(200000m, 25000m, 4));

        Assert.True(Amount(none, "TDS") > Amount(prior, "TDS"));
        Assert.Equal(25000m, prior.Tds!.YtdTdsDeducted);
        Assert.True(prior.Tds.AnnualTaxLiability - prior.Tds.YtdTdsDeducted >= prior.Tds.RemainingTax);
    }

    [Fact]
    public void Dharshan_2lakh_full_lop_zeroes_tds()
    {
        var statutes = Statutes.Concat([DharshanYearlyTdsRule()]).ToArray();
        var result = SalaryCalculationEngine.Calculate(
            200000m, AetramPack(), statutes,
            new AttendanceInput(21, 0, 0, 0, 0, 0, 0, 21, 21),
            payrollMonth: 11, approvedTaxDeductionAnnual: 150000m, taxRegime: "New",
            tdsContext: new TdsRuntimeContext(0, 0, 4));
        Assert.Equal(0m, result.GrossEarnings);
        Assert.Equal(0m, Amount(result, "TDS"));
        Assert.Equal("ZeroSalary", result.Tds?.Status);
    }

    [Fact]
    public void Dharshan_2lakh_missing_declarations_uses_standard_deduction_only()
    {
        var statutes = Statutes.Concat([DharshanYearlyTdsRule(considerDeclarations: true)]).ToArray();
        var withDecl = SalaryCalculationEngine.Calculate(
            200000m, AetramPack(), statutes, new AttendanceInput(30, 30, 0, 0, 0, 0),
            payrollMonth: 11, approvedTaxDeductionAnnual: 150000m, taxRegime: "New",
            tdsContext: new TdsRuntimeContext(0, 0, 4));
        var noDecl = SalaryCalculationEngine.Calculate(
            200000m, AetramPack(), statutes, new AttendanceInput(30, 30, 0, 0, 0, 0),
            payrollMonth: 11, approvedTaxDeductionAnnual: null, taxRegime: "New",
            tdsContext: new TdsRuntimeContext(0, 0, 4));
        Assert.True(noDecl.Tds!.EstimatedAnnualTaxableIncome > withDecl.Tds!.EstimatedAnnualTaxableIncome);
        Assert.True(Amount(noDecl, "TDS") >= Amount(withDecl, "TDS"));
    }

    [Fact]
    public void Yearly_tds_does_not_mix_old_and_new_regime_slabs()
    {
        var newRule = new StatutorySpec(
            "TDS", "IN", null, null, null, null, true, null, null,
            "0:400000:0|400001:800000:5|800001::10", "TDS-NEW",
            Guid.NewGuid(), "Taxable", null, null, "Slab",
            """{"calculationMode":"Yearly","useAnnualSlabs":true,"considerDeclarations":false,"healthEducationCess":false,"standardDeduction":0}""",
            "New", "2026-27");
        var oldSlabs = new List<TaxSlabBand>
        {
            new(0, 250000m, 0),
            new(250001m, 500000m, 5),
            new(500001m, null, 20)
        };
        var result = SalaryCalculationEngine.Calculate(
            200000m, AetramPack(), Statutes.Concat([newRule]).ToArray(),
            new AttendanceInput(30, 30, 0, 0, 0, 0),
            payrollMonth: 11, taxRegime: "Old", taxSlabs: oldSlabs,
            tdsContext: new TdsRuntimeContext(0, 0, 4));
        // Rule bands (New) win over table Old slabs when BandsCsv is present.
        Assert.Equal("New", result.Tds?.TaxRegime);
        Assert.Contains("slabs=", result.CalculationTrace);
    }
}

public class ComponentApplicabilityTests
{
    [Theory]
    [InlineData("All", true)]
    [InlineData("Employees", true)]
    [InlineData("Departments", false)]
    [InlineData("Structures", true)]
    [InlineData("Groups", false)]
    public void Filters_components_for_the_employee(string mode, bool expected)
    {
        var targets = new long[] { 10, 20 };
        var groups = new HashSet<long> { 3 };
        var applies = ComponentApplicability.Applies(mode, targets, employeeId: 10, departmentId: 4, structureId: 20, groups);
        Assert.Equal(expected, applies);
    }

    [Fact]
    public void Rejects_targets_from_another_organization()
    {
        var error = Assert.Throws<InvalidOperationException>(() => ComponentApplicability.EnsureResolved(2, 1));
        Assert.Contains("organization", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Rejects_include_in_gross_for_deductions()
    {
        Assert.Throws<InvalidOperationException>(() => ComponentApplicability.EnsureGrossFlag("Deduction", true));
        ComponentApplicability.EnsureGrossFlag("Earning", true);
        ComponentApplicability.EnsureGrossFlag("Deduction", false);
    }

    [Fact]
    public void Requires_a_known_applicability_mode()
    {
        Assert.Equal("All", ComponentApplicability.Normalize(null));
        Assert.Equal("Departments", ComponentApplicability.Normalize("departments"));
        Assert.Throws<InvalidOperationException>(() => ComponentApplicability.Normalize("Company"));
    }

    [Fact]
    public void Category_filter_blocks_ineligible_employees()
    {
        var groups = new HashSet<long>();
        var applies = ComponentApplicability.Applies(
            "All",
            [],
            employeeId: 1,
            departmentId: null,
            structureId: null,
            groups,
            categoryKeys: ["INTERN"],
            employeeCategories: ["PERMANENT"]);
        Assert.False(applies);
    }

    [Fact]
    public void Empty_category_keys_mean_all_employees()
    {
        var groups = new HashSet<long>();
        var applies = ComponentApplicability.Applies(
            "All",
            [],
            employeeId: 1,
            departmentId: null,
            structureId: null,
            groups,
            categoryKeys: [],
            employeeCategories: ["CONTRACT"]);
        Assert.True(applies);
    }
}

public class EmployeeCategoryCatalogTests
{
    [Theory]
    [InlineData("Full-time", "Active", "PERMANENT")]
    [InlineData("FullTime", "Confirmed", "PERMANENT")]
    [InlineData("Contract", "Active", "CONTRACT")]
    [InlineData("Intern", "Active", "INTERN")]
    [InlineData("Full-time", "Probation", "PROBATION")]
    public void Resolves_employee_categories_from_employment_fields(string type, string status, string expected)
    {
        var codes = EmployeeCategoryCatalog.ResolveForEmployee(type, status);
        Assert.Contains(expected, codes);
    }

    [Fact]
    public void Resolves_custom_catalog_category_from_employment_type()
    {
        var catalog = EmployeeCategoryCatalog.Defaults
            .Select(row => (row.Code, row.Name))
            .Append(("CONSULTANT", "Consultant"))
            .ToList();
        var codes = EmployeeCategoryCatalog.ResolveForEmployee("Consultant", "Active", catalog);
        Assert.Contains("CONSULTANT", codes);
    }

    [Fact]
    public void Explicit_employee_category_code_classifies_junior_without_permanent()
    {
        var catalog = EmployeeCategoryCatalog.Defaults.Select(row => (row.Code, row.Name)).ToList();
        var codes = EmployeeCategoryCatalog.ResolveForEmployee("FullTime", "Active", catalog, "JUNIOR");
        Assert.Contains("JUNIOR", codes);
        Assert.DoesNotContain("PERMANENT", codes);
        Assert.DoesNotContain("INTERN", codes);
    }

    [Fact]
    public void Explicit_employee_category_code_classifies_developer_without_permanent()
    {
        var catalog = EmployeeCategoryCatalog.Defaults.Select(row => (row.Code, row.Name)).ToList();
        var codes = EmployeeCategoryCatalog.ResolveForEmployee("FullTime", "Active", catalog, "DEVELOPER");
        Assert.Contains("DEVELOPER", codes);
        Assert.DoesNotContain("PERMANENT", codes);
        Assert.DoesNotContain("JUNIOR", codes);
    }

    [Fact]
    public void NormalizeSelection_treats_all_catalog_codes_as_unrestricted()
    {
        var catalog = EmployeeCategoryCatalog.Defaults.Select(row => (row.Code, row.Name)).ToList();
        var all = catalog.Select(row => row.Code).ToList();
        Assert.Empty(EmployeeCategoryCatalog.NormalizeSelection(all, catalog));
        Assert.Empty(EmployeeCategoryCatalog.NormalizeSelection(["ALL"], catalog));
        Assert.Equal(["CONTRACT", "INTERN"], EmployeeCategoryCatalog.NormalizeSelection(["contract", "intern"], catalog));
    }

    [Fact]
    public void Mismatch_message_names_eligible_categories()
    {
        var catalog = EmployeeCategoryCatalog.Defaults.Select(row => (row.Code, row.Name)).ToList();
        var message = EmployeeCategoryCatalog.MismatchMessage(
            "Internship Stipend",
            ["INTERN"],
            ["PERMANENT"],
            catalog);
        Assert.Contains("Internship Stipend", message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Intern", message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Permanent", message, StringComparison.OrdinalIgnoreCase);
    }
}
