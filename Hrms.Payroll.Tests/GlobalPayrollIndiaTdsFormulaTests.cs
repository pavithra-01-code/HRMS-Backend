#nullable enable
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory;
using Xunit;

namespace Hrms.Payroll.Tests;

public sealed class GlobalPayrollIndiaTdsFormulaTests
{
    [Fact]
    public void NewRegime_Fy2026_27_ExpectedScenario_110kMonthly_MatchesExactNumbers()
    {
        var config = GlobalPayrollIndiaTdsFormula.DefaultConfiguration("FY 2026-27");
        var result = GlobalPayrollIndiaTdsFormula.Calculate(
            config,
            new GlobalPayrollIndiaTdsFormula.TdsCalculationInput(
                MonthlyGross: 110_000m,
                Regime: "New",
                RemainingMonths: 12));

        Assert.Equal("FY 2026-27", result.FinancialYear);
        Assert.Equal("New", result.SelectedRegime);
        Assert.Equal(1_320_000m, result.AnnualGross);
        Assert.Equal(75_000m, result.StandardDeduction);
        Assert.Equal(1_245_000m, result.TaxableAnnualIncome);

        // Slab-wise progressive breakdown: 0 + 20,000 + 40,000 + 6,750 = 66,750
        Assert.Equal(66_750m, result.TaxBeforeRebateAndRelief);
        Assert.Equal(0m, result.Rebate);
        Assert.Equal(21_750m, result.MarginalRelief);
        Assert.Equal(45_000m, result.TaxAfterRelief);
        Assert.Equal(1_800m, result.Cess);
        Assert.Equal(46_800m, result.TotalAnnualTax);
        Assert.Equal(46_800m, result.RemainingAnnualLiability);
        Assert.Equal(3_900m, result.MonthlyTds);

        Assert.Equal(7, result.SlabBreakdown.Count);
        Assert.Equal(0m, result.SlabBreakdown[0].TaxAmount);      // 0 - 4L @ 0%
        Assert.Equal(20_000m, result.SlabBreakdown[1].TaxAmount); // 4L - 8L @ 5%
        Assert.Equal(40_000m, result.SlabBreakdown[2].TaxAmount); // 8L - 12L @ 10%
        Assert.Equal(6_750m, result.SlabBreakdown[3].TaxAmount);  // 12L - 12.45L @ 15%
        Assert.Equal(0m, result.SlabBreakdown[4].TaxAmount);
    }

    [Fact]
    public void NewRegime_TaxableAt12L_GetsFullRebate_ZeroTax()
    {
        var config = GlobalPayrollIndiaTdsFormula.DefaultConfiguration();
        // Annual gross 12,75,000 - 75,000 std ded = 12,00,000 taxable -> full 60,000 rebate -> 0 tax
        var result = GlobalPayrollIndiaTdsFormula.Calculate(
            config,
            new GlobalPayrollIndiaTdsFormula.TdsCalculationInput(
                MonthlyGross: 106_250m,
                AnnualGrossOverride: 1_275_000m,
                Regime: "New",
                RemainingMonths: 12));

        Assert.Equal(1_200_000m, result.TaxableAnnualIncome);
        Assert.Equal(60_000m, result.TaxBeforeRebateAndRelief);
        Assert.Equal(60_000m, result.Rebate);
        Assert.Equal(0m, result.MarginalRelief);
        Assert.Equal(0m, result.Cess);
        Assert.Equal(0m, result.TotalAnnualTax);
        Assert.Equal(0m, result.MonthlyTds);
    }

    [Fact]
    public void NewRegime_Above24L_ProgressiveAcrossAllSevenBands()
    {
        var config = GlobalPayrollIndiaTdsFormula.DefaultConfiguration();
        // Annual gross 26,75,000 - 75,000 = 26,00,000 taxable:
        // 0-4L: 0, 4-8L: 20k, 8-12L: 40k, 12-16L: 60k, 16-20L: 80k, 20-24L: 100k, 24-26L (2L@30%): 60k => 360,000
        // Cess 4%: 14,400 => Annual: 374,400 => Monthly: 31,200
        var result = GlobalPayrollIndiaTdsFormula.Calculate(
            config,
            new GlobalPayrollIndiaTdsFormula.TdsCalculationInput(
                MonthlyGross: 0m,
                AnnualGrossOverride: 2_675_000m,
                Regime: "New",
                RemainingMonths: 12));

        Assert.Equal(2_600_000m, result.TaxableAnnualIncome);
        Assert.Equal(360_000m, result.TaxBeforeRebateAndRelief);
        Assert.Equal(0m, result.Rebate);
        Assert.Equal(0m, result.MarginalRelief);
        Assert.Equal(14_400m, result.Cess);
        Assert.Equal(374_400m, result.TotalAnnualTax);
        Assert.Equal(31_200m, result.MonthlyTds);
    }

    [Fact]
    public void OldRegime_AgeProfiles_AreIndependentAndRespectDeductions()
    {
        var config = GlobalPayrollIndiaTdsFormula.DefaultConfiguration();
        // Annual gross 12,00,000 - 50,000 std ded - 1,50,000 Sec 80C = 10,00,000 taxable
        // Below60: 0-2.5L(0) + 2.5-5L(12,500) + 5-10L(1,00,000) = 1,12,500 + 4% cess(4,500) = 1,17,000
        // Senior:  0-3L(0) + 3-5L(10,000) + 5-10L(1,00,000) = 1,10,000 + 4% cess(4,400) = 1,14,400
        // SuperSenior: 0-5L(0) + 5-10L(1,00,000) = 1,00,000 + 4% cess(4,000) = 1,04,000
        var below60 = GlobalPayrollIndiaTdsFormula.Calculate(
            config,
            new GlobalPayrollIndiaTdsFormula.TdsCalculationInput(
                MonthlyGross: 100_000m,
                Regime: "Old",
                AgeProfile: "Below60",
                ExemptionsAndDeductions: 150_000m,
                RemainingMonths: 12));

        var senior = GlobalPayrollIndiaTdsFormula.Calculate(
            config,
            new GlobalPayrollIndiaTdsFormula.TdsCalculationInput(
                MonthlyGross: 100_000m,
                Regime: "Old",
                AgeProfile: "Senior",
                ExemptionsAndDeductions: 150_000m,
                RemainingMonths: 12));

        var superSenior = GlobalPayrollIndiaTdsFormula.Calculate(
            config,
            new GlobalPayrollIndiaTdsFormula.TdsCalculationInput(
                MonthlyGross: 100_000m,
                Regime: "Old",
                AgeProfile: "SuperSenior",
                ExemptionsAndDeductions: 150_000m,
                RemainingMonths: 12));

        Assert.Equal(1_000_000m, below60.TaxableAnnualIncome);
        Assert.Equal(150_000m, below60.EligibleDeductions);
        Assert.Equal(112_500m, below60.TaxBeforeRebateAndRelief);
        Assert.Equal(117_000m, below60.TotalAnnualTax);

        Assert.Equal(110_000m, senior.TaxBeforeRebateAndRelief);
        Assert.Equal(114_400m, senior.TotalAnnualTax);

        Assert.Equal(100_000m, superSenior.TaxBeforeRebateAndRelief);
        Assert.Equal(104_000m, superSenior.TotalAnnualTax);
    }

    [Fact]
    public void PreviousEmployerIncomeAndPriorTds_ReconcileOverRemainingMonths()
    {
        var config = GlobalPayrollIndiaTdsFormula.DefaultConfiguration();
        // Mid-year joiner: 6 months remaining at 1,10,000/mo = 6,60,000 + previous employer 6,60,000 = 13,20,000 annual gross
        // Annual tax = 46,800; previous TDS = 22,800; YTD deducted = 6,000 => prior = 28,800
        // Remaining liability = 46,800 - 28,800 = 18,000 over 6 months = 3,000/mo
        var result = GlobalPayrollIndiaTdsFormula.Calculate(
            config,
            new GlobalPayrollIndiaTdsFormula.TdsCalculationInput(
                MonthlyGross: 110_000m,
                Regime: "New",
                PreviousEmployerIncome: 660_000m,
                PreviousTds: 22_800m,
                TdsAlreadyDeducted: 6_000m,
                RemainingMonths: 6));

        Assert.Equal(1_320_000m, result.AnnualGross);
        Assert.Equal(46_800m, result.TotalAnnualTax);
        Assert.Equal(28_800m, result.TdsAlreadyDeducted);
        Assert.Equal(18_000m, result.RemainingAnnualLiability);
        Assert.Equal(3_000m, result.MonthlyTds);
    }

    [Fact]
    public void Validation_DetectsGapsOverlapsInvalidRatesAndEffectiveDates()
    {
        var valid = GlobalPayrollIndiaTdsFormula.ValidateConfiguration(
            GlobalPayrollIndiaTdsFormula.DefaultSlabsJson(),
            GlobalPayrollIndiaTdsFormula.DefaultRatesJson(),
            new DateOnly(2026, 4, 1),
            new DateOnly(2027, 3, 31));
        Assert.Empty(valid);

        var badDates = GlobalPayrollIndiaTdsFormula.ValidateConfiguration(
            GlobalPayrollIndiaTdsFormula.DefaultSlabsJson(),
            null,
            new DateOnly(2027, 4, 1),
            new DateOnly(2026, 3, 31));
        Assert.Contains(badDates, e => e.Contains("EffectiveTo", StringComparison.OrdinalIgnoreCase));

        var baseDoc = GlobalPayrollIndiaTdsFormula.DefaultConfiguration();
        var brokenNew = baseDoc.NewRegime with
        {
            Slabs =
            [
                new(0m, 400_000m, 0m),
                new(350_000m, 800_000m, 5m),   // overlap
                new(900_000m, 1_200_000m, 150m), // gap + invalid rate
            ],
        };
        var brokenJson = System.Text.Json.JsonSerializer.Serialize(
            baseDoc with { NewRegime = brokenNew },
            new System.Text.Json.JsonSerializerOptions { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase });

        var errors = GlobalPayrollIndiaTdsFormula.ValidateConfiguration(brokenJson, null, null, null);
        Assert.Contains(errors, e => e.Contains("Overlaps", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(errors, e => e.Contains("Gap", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(errors, e => e.Contains("0% and 100%", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void IndiaStatutoryAdapter_SimulateAndAstEvaluation_MatchExpectedMonthlyTds()
    {
        var adapter = new IndiaStatutoryAdapter();
        var sim = adapter.Simulate(new SimulateStatutoryRuleDto
        {
            CountryCode = "IN",
            RuleCode = "TDS-IN",
            GrossWage = 110_000m,
            SlabsJson = GlobalPayrollIndiaTdsFormula.DefaultSlabsJson(),
            RatesJson = GlobalPayrollIndiaTdsFormula.DefaultRatesJson(),
            TdsRegime = "New",
            TdsRemainingMonths = 12,
        });

        Assert.Equal(3_900m, sim.EmployeeContribution);
        Assert.Equal(0m, sim.EmployerContribution);
        Assert.NotNull(sim.TdsBreakdown);
        Assert.Equal(46_800m, sim.TdsBreakdown!.TotalAnnualTax);
        Assert.Equal(1_800m, sim.TdsBreakdown.Cess);

        // Sandboxed Formula Builder AST evaluation with no hardcoded rates
        var ctx = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        var calc = GlobalPayrollIndiaTdsFormula.Calculate(
            GlobalPayrollIndiaTdsFormula.DefaultConfiguration(),
            new GlobalPayrollIndiaTdsFormula.TdsCalculationInput(MonthlyGross: 110_000m));
        GlobalPayrollIndiaTdsFormula.SeedContextFromResult(ctx, calc);

        var eval = GlobalPayrollFormulaEvaluator.Evaluate(
            GlobalPayrollIndiaTdsFormula.BuildEmployeeTdsAst(),
            ctx,
            precision: 2,
            rounding: "HalfUp");

        Assert.True(eval.Success);
        Assert.Equal(3_900m, eval.Value!.Value.AsDecimal());
    }

    [Fact]
    public void CompareRegimes_EvaluatesOldAndNewSideBySide_RespectingChapterViaRules()
    {
        var config = GlobalPayrollIndiaTdsFormula.DefaultConfiguration("FY 2026-27");
        // Monthly ₹1,10,000 => ₹13,20,000 annual gross; ₹1,50,000 Old Regime deductions (80C)
        var comparison = GlobalPayrollIndiaTdsFormula.CompareRegimes(
            config,
            new GlobalPayrollIndiaTdsFormula.TdsCalculationInput(
                MonthlyGross: 110_000m,
                AgeProfile: "Below60",
                ExemptionsAndDeductions: 150_000m,
                RemainingMonths: 12));

        // New Regime ignores Chapter VI-A deductions (AllowChapterViaDeductions = false)
        Assert.Equal("New", comparison.NewRegime.SelectedRegime);
        Assert.Equal(0m, comparison.NewRegime.EligibleDeductions);
        Assert.Equal(1_245_000m, comparison.NewRegime.TaxableAnnualIncome);
        Assert.Equal(46_800m, comparison.NewRegime.TotalAnnualTax);
        Assert.Equal(3_900m, comparison.NewRegime.MonthlyTds);

        // Old Regime applies ₹50,000 std ded + ₹1,50,000 Chapter VI-A => ₹11,20,000 taxable
        // 0-2.5L(0) + 2.5-5L(12,500) + 5-10L(1,00,000) + 10-11.2L(36,000) = 1,48,500 + 4% cess(5,940) = 1,54,440
        Assert.Equal("Old", comparison.OldRegime.SelectedRegime);
        Assert.Equal(150_000m, comparison.OldRegime.EligibleDeductions);
        Assert.Equal(1_120_000m, comparison.OldRegime.TaxableAnnualIncome);
        Assert.Equal(148_500m, comparison.OldRegime.TaxBeforeRebateAndRelief);
        Assert.Equal(154_440m, comparison.OldRegime.TotalAnnualTax);

        Assert.Equal("New", comparison.LowerTaxRegime);
        Assert.Equal(107_640m, comparison.AnnualTaxDifference);
        Assert.Contains("Advisory only", comparison.AdvisoryNote, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CompareRegimes_HighExemptionsAndDeductions_OldRegimeCanBeLower()
    {
        var config = GlobalPayrollIndiaTdsFormula.DefaultConfiguration("FY 2026-27");
        // Annual gross ₹24,00,000 with ₹9,00,000 Old Regime exemptions/deductions (HRA + 80C + 80D + 24b)
        var comparison = GlobalPayrollIndiaTdsFormula.CompareRegimes(
            config,
            new GlobalPayrollIndiaTdsFormula.TdsCalculationInput(
                MonthlyGross: 200_000m,
                AgeProfile: "Below60",
                ExemptionsAndDeductions: 900_000m,
                RemainingMonths: 12));

        // Old: 24L - 50k - 9L = 14.5L taxable => 12,500 + 1,00,000 + 1,35,000 = 2,47,500 + 4% = 2,57,400
        // New: 24L - 75k = 23.25L taxable => 20k + 40k + 60k + 80k + 81.25k = 2,81,250 + 4% = 2,92,500
        Assert.Equal(257_400m, comparison.OldRegime.TotalAnnualTax);
        Assert.Equal(292_500m, comparison.NewRegime.TotalAnnualTax);
        Assert.Equal("Old", comparison.LowerTaxRegime);
        Assert.True(comparison.AnnualTaxDifference < 0m);
    }

    [Fact]
    public void ZeroOrOverDeductedPriorTds_ClampsRemainingAndMonthlyToZero()
    {
        var config = GlobalPayrollIndiaTdsFormula.DefaultConfiguration("FY 2026-27");
        var result = GlobalPayrollIndiaTdsFormula.Calculate(
            config,
            new GlobalPayrollIndiaTdsFormula.TdsCalculationInput(
                MonthlyGross: 110_000m,
                AnnualGrossOverride: 1_320_000m,
                Regime: "New",
                TdsAlreadyDeducted: 55_000m, // exceeds ₹46,800 annual liability
                RemainingMonths: 3));

        Assert.Equal(46_800m, result.TotalAnnualTax);
        Assert.Equal(0m, result.RemainingAnnualLiability);
        Assert.Equal(0m, result.MonthlyTds);
    }

    [Fact]
    public void FinalMonthAdjustment_RemainingMonthOne_DeductsFullRemainingBalance()
    {
        var config = GlobalPayrollIndiaTdsFormula.DefaultConfiguration("FY 2026-27");
        // Annual tax ₹46,800; ₹41,000 already deducted across 11 months; 1 month left => ₹5,800 final adjustment
        var result = GlobalPayrollIndiaTdsFormula.Calculate(
            config,
            new GlobalPayrollIndiaTdsFormula.TdsCalculationInput(
                MonthlyGross: 110_000m,
                AnnualGrossOverride: 1_320_000m,
                Regime: "New",
                TdsAlreadyDeducted: 41_000m,
                RemainingMonths: 1));

        Assert.Equal(5_800m, result.RemainingAnnualLiability);
        Assert.Equal(5_800m, result.MonthlyTds);
    }

    [Fact]
    public void IndiaStatutoryAdapter_Simulate_IncludesSideBySideRegimeComparison()
    {
        var adapter = new IndiaStatutoryAdapter();
        var sim = adapter.Simulate(new SimulateStatutoryRuleDto
        {
            CountryCode = "IN",
            RuleCode = "TDS-IN",
            GrossWage = 110_000m,
            SlabsJson = GlobalPayrollIndiaTdsFormula.DefaultSlabsJson(),
            RatesJson = GlobalPayrollIndiaTdsFormula.DefaultRatesJson(),
            TdsRegime = "New",
            TdsAgeProfile = "Below60",
            TdsExemptionsDeductions = 150_000m,
            TdsRemainingMonths = 12,
        });

        Assert.NotNull(sim.TdsBreakdown?.RegimeComparison);
        Assert.Equal("Old", sim.TdsBreakdown!.RegimeComparison!.OldRegime.Regime);
        Assert.Equal("New", sim.TdsBreakdown.RegimeComparison.NewRegime.Regime);
        Assert.Equal(46_800m, sim.TdsBreakdown.RegimeComparison.NewRegime.TotalAnnualTax);
        Assert.Equal(154_440m, sim.TdsBreakdown.RegimeComparison.OldRegime.TotalAnnualTax);
    }
}
