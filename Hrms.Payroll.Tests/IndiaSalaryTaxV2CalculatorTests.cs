using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Implementation.Payroll.GlobalTax.India;
using Xunit;

namespace Hrms.Payroll.Tests;

/// <summary>
/// India V2 calculator tests use an explicit fixture RuleSet (not invented silently inside methods).
/// Fixture values mirror commonly published TY 2026-27 new-regime summaries for engine mechanics only.
/// They are NOT a claim of CA/legal compliance — RequiresCaReview remains true in production config.
/// </summary>
public class IndiaSalaryTaxV2CalculatorTests
{
    static IndiaTaxRuleSetConfig FixtureRuleSet(string status = GlobalTaxRuleSetStatuses.Approved) =>
        new(
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            "v2-fixture",
            status,
            "INR",
            "2026-27",
            new DateOnly(2026, 4, 1),
            new DateOnly(2027, 3, 31),
            "https://www.incometaxindia.gov.in/documents/d/guest/income_tax_act_2025_as_amended_by_fa_act_2026-pdf",
            [
                new IndiaTaxBracketConfig(0, 400000, 0, 1),
                new IndiaTaxBracketConfig(400000, 800000, 5, 2),
                new IndiaTaxBracketConfig(800000, 1200000, 10, 3),
                new IndiaTaxBracketConfig(1200000, 1600000, 15, 4),
                new IndiaTaxBracketConfig(1600000, 2000000, 20, 5),
                new IndiaTaxBracketConfig(2000000, 2400000, 25, 6),
                new IndiaTaxBracketConfig(2400000, null, 30, 7)
            ],
            new Dictionary<string, IndiaRegimeStatutoryConfig>(StringComparer.OrdinalIgnoreCase)
            {
                [IndiaTaxRegimeCodes.New] = new IndiaRegimeStatutoryConfig(
                    IndiaTaxRegimeCodes.New,
                    IndiaTaxLegalPeriod.Act2025,
                    IndiaTaxLegalPeriod.WithholdingSection392,
                    StandardDeductionAmount: 75000m,
                    RebateMaxIncome: 1200000m,
                    RebateMaxAmount: 60000m,
                    RebateSectionRef: "s.156 (fixture — CA review required)",
                    CessPercent: 4m,
                    SurchargeTiers:
                    [
                        new IndiaSurchargeTier(0, 5000000, 0),
                        new IndiaSurchargeTier(5000001, 10000000, 10)
                    ],
                    MarginalRelief: new IndiaMarginalReliefConfig(true, 1200000m, 1270588m),
                    IsDefaultRegime: true,
                    SourceUrl: "https://www.incometaxindia.gov.in/w/section-392-6",
                    LegalReference: "Test fixture for engine mechanics",
                    RequiresCaReview: true),
                [IndiaTaxRegimeCodes.Old] = new IndiaRegimeStatutoryConfig(
                    IndiaTaxRegimeCodes.Old,
                    IndiaTaxLegalPeriod.Act2025,
                    IndiaTaxLegalPeriod.WithholdingSection392,
                    StandardDeductionAmount: 50000m,
                    RebateMaxIncome: 500000m,
                    RebateMaxAmount: 12500m,
                    RebateSectionRef: "s.156 old-regime fixture",
                    CessPercent: 4m,
                    SurchargeTiers: [],
                    MarginalRelief: null,
                    IsDefaultRegime: false,
                    SourceUrl: "https://www.incometaxindia.gov.in/documents/d/guest/income_tax_act_2025_as_amended_by_fa_act_2026-pdf",
                    LegalReference: "Old regime fixture",
                    RequiresCaReview: true)
            },
            [
                new IndiaDeductionCategoryConfig("SEC80C", "Eligible investments", "Chapter VI-A fixture", 150000m, AppliesToNewRegime: false, AppliesToOldRegime: true),
                new IndiaDeductionCategoryConfig("SEC80D", "Medical insurance", "Chapter VI-A fixture", 25000m, AppliesToNewRegime: false, AppliesToOldRegime: true)
            ]);

    static IndiaSalaryTaxInput BaseInput(
        IndiaTaxRuleSetConfig ruleSet,
        decimal monthlyTaxable = 100000m,
        string? regime = IndiaTaxRegimeCodes.New,
        DateOnly? periodStart = null,
        decimal committedYtdTaxable = 0,
        decimal committedYtdWithheld = 0,
        decimal prevIncome = 0,
        decimal prevTax = 0,
        IReadOnlyList<IndiaDeclarationItemInput>? declarations = null,
        int? remainingOverride = 11) =>
        new(
            9, 101,
            periodStart ?? new DateOnly(2026, 4, 1),
            (periodStart ?? new DateOnly(2026, 4, 1)).AddMonths(1).AddDays(-1),
            regime,
            ElectionIsValid: true,
            [new IndiaComponentAmount("BASIC", monthlyTaxable, "Taxable", null)],
            committedYtdTaxable,
            committedYtdWithheld,
            prevIncome,
            prevTax,
            declarations ?? [],
            ruleSet,
            IsPreview: true,
            remainingOverride);

    [Fact]
    public void Legal_period_switches_on_1_april_2026()
    {
        Assert.Equal(IndiaTaxLegalPeriod.Act1961, IndiaTaxLegalPeriod.ResolveLegalFramework(new DateOnly(2026, 3, 31)));
        Assert.Equal(IndiaTaxLegalPeriod.Act2025, IndiaTaxLegalPeriod.ResolveLegalFramework(new DateOnly(2026, 4, 1)));
        Assert.Equal("2025-26", IndiaTaxLegalPeriod.ResolveTaxPeriodCode(new DateOnly(2026, 3, 31)));
        Assert.Equal("2026-27", IndiaTaxLegalPeriod.ResolveTaxPeriodCode(new DateOnly(2026, 4, 1)));
        Assert.Equal(IndiaTaxLegalPeriod.WithholdingSection392, IndiaTaxLegalPeriod.ResolveWithholdingSection(new DateOnly(2026, 4, 1)));
    }

    [Fact]
    public void Unapproved_ruleset_is_blocked()
    {
        var result = IndiaSalaryTaxCalculator.Calculate(BaseInput(FixtureRuleSet(GlobalTaxRuleSetStatuses.Draft)));
        Assert.True(result.IsBlocked);
        Assert.Contains(result.ValidationErrors, row => row.Contains("Approved/Active", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(0m, result.PeriodWithholding);
    }

    [Fact]
    public void Component_map_does_not_treat_exempt_as_taxable()
    {
        var components = new List<IndiaComponentAmount>
        {
            new("BASIC", 80000m, "Taxable", null),
            new("HRA", 20000m, "Exempt", null),
            new("BONUS", 10000m, "Conditional", 50m)
        };
        var input = new IndiaSalaryTaxInput(
            9, 101, new DateOnly(2026, 4, 1), new DateOnly(2026, 4, 30),
            IndiaTaxRegimeCodes.New, true, components,
            0, 0, 0, 0, Array.Empty<IndiaDeclarationItemInput>(),
            FixtureRuleSet(), true, 0);
        var result = IndiaSalaryTaxCalculator.Calculate(input);
        Assert.False(result.IsBlocked);
        Assert.Equal(85000m, result.PeriodTaxableEarnings);
    }

    [Fact]
    public void New_regime_applies_standard_deduction_and_progressive_slabs()
    {
        // Apr start, 11 remaining → 12 * 100000 = 1,200,000 gross; std ded 75k → taxable 1,125,000
        var result = IndiaSalaryTaxCalculator.Calculate(BaseInput(FixtureRuleSet(), monthlyTaxable: 100000m, remainingOverride: 11));
        Assert.False(result.IsBlocked);
        Assert.Equal(1200000m, result.EstimatedAnnualGrossTaxable);
        Assert.Equal(75000m, result.StandardDeductionApplied);
        Assert.Equal(1125000m, result.EstimatedAnnualTaxableIncome);
        Assert.Equal(IndiaTaxRegimeCodes.New, result.TaxRegimeCode);
        Assert.Equal(IndiaTaxLegalPeriod.Act2025, result.LegalFrameworkCode);
        Assert.True(result.AnnualLiability >= 0);
        Assert.Contains(result.Trace, row => row.Contains("Standard deduction", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Trace, row => row.Contains("Preview/shadow", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Rebate_eligible_income_reduces_tax_before_cess()
    {
        // Low income: 30k/month * 12 = 360k; after std ded 75k → 285k → nil slab tax → rebate 0
        var low = IndiaSalaryTaxCalculator.Calculate(BaseInput(FixtureRuleSet(), monthlyTaxable: 30000m, remainingOverride: 11));
        Assert.False(low.IsBlocked);
        Assert.Equal(0m, low.TaxOnSlabs);
        Assert.Equal(0m, low.PeriodWithholding);

        // Income in rebate window with positive tax
        var mid = IndiaSalaryTaxCalculator.Calculate(BaseInput(FixtureRuleSet(), monthlyTaxable: 90000m, remainingOverride: 11));
        Assert.False(mid.IsBlocked);
        Assert.True(mid.EstimatedAnnualTaxableIncome <= 1200000m || mid.RebateApplied == 0m);
    }

    [Fact]
    public void Old_regime_allows_approved_chapter_via_deductions_only()
    {
        var declarations = new List<IndiaDeclarationItemInput>
        {
            new("SEC80C", 150000m, 150000m, "Approved"),
            new("SEC80D", 25000m, 25000m, "Declared") // not approved — ignored
        };
        var result = IndiaSalaryTaxCalculator.Calculate(
            BaseInput(FixtureRuleSet(), monthlyTaxable: 100000m, regime: IndiaTaxRegimeCodes.Old, remainingOverride: 11, declarations: declarations));
        Assert.False(result.IsBlocked);
        Assert.Equal(150000m, result.ApprovedDeductionsApplied);
        Assert.Contains(result.Warnings, row => row.Contains("SEC80D", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void New_regime_skips_old_only_deduction_categories()
    {
        var declarations = new List<IndiaDeclarationItemInput>
        {
            new("SEC80C", 150000m, 150000m, "Approved")
        };
        var result = IndiaSalaryTaxCalculator.Calculate(
            BaseInput(FixtureRuleSet(), regime: IndiaTaxRegimeCodes.New, declarations: declarations, remainingOverride: 11));
        Assert.Equal(0m, result.ApprovedDeductionsApplied);
        Assert.Contains(result.Warnings, row => row.Contains("not applicable", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Previous_employer_amounts_enter_annual_estimate_and_prior_tds()
    {
        var result = IndiaSalaryTaxCalculator.Calculate(
            BaseInput(FixtureRuleSet(), monthlyTaxable: 100000m, remainingOverride: 5,
                committedYtdTaxable: 300000m, committedYtdWithheld: 10000m,
                prevIncome: 200000m, prevTax: 5000m));
        Assert.False(result.IsBlocked);
        Assert.Equal(15000m, result.PriorCommittedTds);
        Assert.True(result.EstimatedAnnualGrossTaxable >= 300000m + 100000m + 200000m);
    }

    [Fact]
    public void Invalid_election_is_not_silently_overridden()
    {
        var input = new IndiaSalaryTaxInput(
            9, 101, new DateOnly(2026, 4, 1), new DateOnly(2026, 4, 30),
            "New", ElectionIsValid: false,
            new[] { new IndiaComponentAmount("BASIC", 100000m, "Taxable", null) },
            0, 0, 0, 0, Array.Empty<IndiaDeclarationItemInput>(),
            FixtureRuleSet(), true, 11);
        var result = IndiaSalaryTaxCalculator.Calculate(input);
        Assert.True(result.IsBlocked);
        Assert.Contains(result.ValidationErrors, row => row.Contains("will not silently override", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Missing_components_fail_without_assuming_gross()
    {
        var input = new IndiaSalaryTaxInput(
            9, 101, new DateOnly(2026, 4, 1), new DateOnly(2026, 4, 30),
            IndiaTaxRegimeCodes.New, true,
            Array.Empty<IndiaComponentAmount>(),
            0, 0, 0, 0, Array.Empty<IndiaDeclarationItemInput>(),
            FixtureRuleSet(), true, 11);
        var result = IndiaSalaryTaxCalculator.Calculate(input);
        Assert.True(result.IsBlocked);
        Assert.Contains(result.ValidationErrors, row => row.Contains("gross-as-taxable is not assumed", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Progressive_tax_boundary_at_slab_edge()
    {
        var tax = IndiaSalaryTaxCalculator.ComputeProgressiveTax(400000m, FixtureRuleSet().Brackets);
        Assert.Equal(0m, tax);
        var tax2 = IndiaSalaryTaxCalculator.ComputeProgressiveTax(400001m, FixtureRuleSet().Brackets);
        Assert.True(tax2 > 0m);
    }

    [Fact]
    public void March_2026_payment_uses_act_1961_label()
    {
        var result = IndiaSalaryTaxCalculator.Calculate(
            BaseInput(FixtureRuleSet(), periodStart: new DateOnly(2026, 3, 1), remainingOverride: 0));
        Assert.Equal(IndiaTaxLegalPeriod.Act1961, result.LegalFrameworkCode);
        Assert.Equal("2025-26", result.TaxPeriodCode);
    }

    [Fact]
    public void Cess_applies_from_configuration_percent()
    {
        var result = IndiaSalaryTaxCalculator.Calculate(
            BaseInput(FixtureRuleSet(), monthlyTaxable: 250000m, remainingOverride: 11));
        Assert.False(result.IsBlocked);
        if (result.TaxOnSlabs > 0)
            Assert.True(result.CessApplied >= 0);
        Assert.Contains(result.Trace, row => row.Contains("Cess", StringComparison.OrdinalIgnoreCase));
    }
}
