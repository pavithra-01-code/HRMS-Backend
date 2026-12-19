#nullable enable
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Implementation.Payroll.GlobalTax.Us;
using Xunit;

namespace Hrms.Payroll.Tests;

/// <summary>
/// Golden / boundary tests for IRS Pub 15-T (2026) Worksheet 1A Percentage Method.
/// Expected values independently computed from official tables in UsIrs2026Pub15TTables
/// (source: https://www.irs.gov/publications/p15t). Requires US payroll specialist review before production.
/// </summary>
public class UsFederalFitCalculatorTests
{
    static UsFitTableConfig Tables(string status = GlobalTaxRuleSetStatuses.Approved) =>
        UsIrs2026Pub15TTables.CreateOfficialDraftConfig() with
        {
            ApprovalStatus = status,
            RequiresIrsReview = true
        };

    static UsFormW4Election W4(
        string filing = UsFilingStatusCodes.SingleOrMfs,
        bool step2 = false,
        decimal step3 = 0,
        decimal step4a = 0,
        decimal step4b = 0,
        decimal step4c = 0,
        bool exempt = false,
        bool nra = false,
        bool noForm = false,
        bool legacy = false,
        int? allowances = null) =>
        new(
            Guid.NewGuid(),
            legacy ? "2019" : "2026",
            2026,
            filing,
            step2,
            step3,
            step4a,
            step4b,
            step4c,
            exempt,
            exempt ? 2026 : null,
            nra,
            allowances,
            noForm,
            legacy);

    static UsFitCalculationInput Input(
        UsFormW4Election w4,
        decimal wages,
        string freq = UsPayFrequencyCodes.Monthly,
        UsFitTableConfig? tables = null,
        bool supplemental = false,
        string? suppMethod = null,
        decimal ytdSupp = 0) =>
        new(
            1, 101,
            new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31),
            freq, w4, tables ?? Tables(),
            [new UsFitWageComponent("REG", wages, "FitTaxable", null)],
            null, supplemental, suppMethod, ytdSupp, IsPreview: true);

    [Fact]
    public void Worksheet1A_Single_Monthly_NoSteps_MatchesIndependentCalc()
    {
        // Annualized 48,000 − 8,600 = 39,400 → 1,240 + (39,400−19,900)×12% = 3,580 → /12 = 298.33
        var result = UsFederalFitCalculator.Calculate(Input(W4(), 4000m));
        Assert.False(result.IsBlocked);
        Assert.Equal(48000m, result.AnnualizedWages);
        Assert.Equal(39400m, result.AdjustedAnnualWage);
        Assert.Equal(3580m, result.TentativeAnnualWithholding);
        Assert.Equal(298.33m, result.PeriodWithholding);
        Assert.Equal("Worksheet1A_PercentageMethod", result.MethodCode);
    }

    [Fact]
    public void Worksheet1A_Single_Step2Checked_UsesStep2Table_AndZeroStdDeduction()
    {
        // 48,000 − 0 = 48,000 → Step2 Single row: 2,900 + (48,000−33,250)×22% = 6,145 → /12 = 512.08
        var result = UsFederalFitCalculator.Calculate(Input(W4(step2: true), 4000m));
        Assert.False(result.IsBlocked);
        Assert.Equal(48000m, result.AdjustedAnnualWage);
        Assert.Equal(6145m, result.TentativeAnnualWithholding);
        Assert.Equal(512.08m, result.PeriodWithholding);
    }

    [Fact]
    public void Worksheet1A_Mfj_Applies12900_Line1g()
    {
        // 60,000 − 12,900 = 47,100 → MFJ std: 2,480 + (47,100−44,100)×12% = 2,840 → /12 = 236.67
        var result = UsFederalFitCalculator.Calculate(
            Input(W4(UsFilingStatusCodes.MarriedFilingJointly), 5000m));
        Assert.Equal(47100m, result.AdjustedAnnualWage);
        Assert.Equal(2840m, result.TentativeAnnualWithholding);
        Assert.Equal(236.67m, result.PeriodWithholding);
    }

    [Fact]
    public void Worksheet1A_HeadOfHousehold_UsesHohTable()
    {
        // 48,000 − 8,600 = 39,400 → HoH: 1,770 + (39,400−33,250)×12% = 2,508 → /12 = 209.00
        var result = UsFederalFitCalculator.Calculate(
            Input(W4(UsFilingStatusCodes.HeadOfHousehold), 4000m));
        Assert.Equal(39400m, result.AdjustedAnnualWage);
        Assert.Equal(2508m, result.TentativeAnnualWithholding);
        Assert.Equal(209.00m, result.PeriodWithholding);
    }

    [Fact]
    public void Step3Credit_ReducesPeriodWithholding()
    {
        var baseResult = UsFederalFitCalculator.Calculate(Input(W4(), 4000m));
        var credited = UsFederalFitCalculator.Calculate(Input(W4(step3: 2400m), 4000m));
        Assert.Equal(200m, credited.Step3CreditPeriod);
        Assert.Equal(baseResult.PeriodWithholding - 200m, credited.PeriodWithholding);
    }

    [Fact]
    public void Step4a_IncreasesAdjustedAnnualWage()
    {
        // 48,000 + 5,000 − 8,600 = 44,400 → 1,240 + (44,400−19,900)×12% = 4,180 → /12 = 348.33
        var result = UsFederalFitCalculator.Calculate(Input(W4(step4a: 5000m), 4000m));
        Assert.Equal(44400m, result.AdjustedAnnualWage);
        Assert.Equal(348.33m, result.PeriodWithholding);
    }

    [Fact]
    public void Step4b_IncreasesDeductionAgainstWage()
    {
        // 48,000 − (2,000 + 8,600) = 37,400 → 1,240 + (37,400−19,900)×12% = 3,340 → /12 = 278.33
        var result = UsFederalFitCalculator.Calculate(Input(W4(step4b: 2000m), 4000m));
        Assert.Equal(37400m, result.AdjustedAnnualWage);
        Assert.Equal(278.33m, result.PeriodWithholding);
    }

    [Fact]
    public void Step4c_AddsExtraPerPeriod()
    {
        var result = UsFederalFitCalculator.Calculate(Input(W4(step4c: 50m), 4000m));
        Assert.Equal(50m, result.ExtraWithholding);
        Assert.Equal(348.33m, result.PeriodWithholding); // 298.33 + 50
    }

    [Fact]
    public void Exemption_ZeroWithholding_ForRegularWages()
    {
        var result = UsFederalFitCalculator.Calculate(Input(W4(exempt: true), 4000m));
        Assert.True(result.IsExempt);
        Assert.Equal(0m, result.PeriodWithholding);
        Assert.Equal("Exempt", result.MethodCode);
    }

    [Fact]
    public void Exemption_WrongYear_Blocks()
    {
        var w4 = W4(exempt: true) with { ExemptionTaxYear = 2025 };
        var result = UsFederalFitCalculator.Calculate(Input(w4, 4000m));
        Assert.True(result.IsBlocked);
    }

    [Theory]
    [InlineData(UsPayFrequencyCodes.Weekly, 52)]
    [InlineData(UsPayFrequencyCodes.Biweekly, 26)]
    [InlineData(UsPayFrequencyCodes.Semimonthly, 24)]
    [InlineData(UsPayFrequencyCodes.Monthly, 12)]
    [InlineData(UsPayFrequencyCodes.Quarterly, 4)]
    [InlineData(UsPayFrequencyCodes.Semiannual, 2)]
    [InlineData(UsPayFrequencyCodes.Annual, 1)]
    [InlineData(UsPayFrequencyCodes.Daily, 260)]
    public void PayFrequencies_ResolvePeriods(string freq, int periods)
    {
        var result = UsFederalFitCalculator.Calculate(Input(W4(), 1000m, freq));
        Assert.False(result.IsBlocked);
        Assert.Equal(periods, result.PayPeriodsPerYear);
    }

    [Fact]
    public void NoFormW4_DefaultsToSingleOrMfs()
    {
        var result = UsFederalFitCalculator.Calculate(Input(W4(noForm: true), 4000m));
        Assert.Equal(UsFilingStatusCodes.SingleOrMfs, result.FilingStatus);
        Assert.Equal(298.33m, result.PeriodWithholding);
        Assert.Contains(result.Trace, t => t.Contains("No Form W-4", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Nra_Table2_AddsFitOnlyAddon_NotCountedAsW2WagesField()
    {
        // wages reported 4000; FIT calc uses 4000+1341.70; PeriodFitTaxableWages returns wages without addon
        var result = UsFederalFitCalculator.Calculate(Input(W4(nra: true), 4000m));
        Assert.False(result.IsBlocked);
        Assert.Equal(1341.70m, result.NraFitOnlyAddOn);
        Assert.Equal(4000m, result.PeriodFitTaxableWages);
        Assert.Equal(64100.40m, result.AnnualizedWages);
        Assert.Contains(result.Trace, t => t.Contains("not W-2", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Supplemental_OptionalFlat_22Percent()
    {
        var result = UsFederalFitCalculator.Calculate(
            Input(W4(), 5000m, supplemental: true, suppMethod: "OptionalFlat"));
        Assert.Equal(1100m, result.PeriodWithholding);
        Assert.Equal("Supplemental_OptionalFlat", result.MethodCode);
    }

    [Fact]
    public void Supplemental_MandatoryFlat_37Percent_WhenYtdAboveThreshold()
    {
        var result = UsFederalFitCalculator.Calculate(
            Input(W4(), 10000m, supplemental: true, suppMethod: "MandatoryFlat", ytdSupp: 1_000_001m));
        Assert.Equal(3700m, result.PeriodWithholding);
        Assert.Equal("Supplemental_MandatoryFlat", result.MethodCode);
    }

    [Fact]
    public void DraftTables_NonPreview_Blocks()
    {
        var input = Input(W4(), 4000m, tables: Tables(GlobalTaxRuleSetStatuses.Draft)) with { IsPreview = false };
        var result = UsFederalFitCalculator.Calculate(input);
        Assert.True(result.IsBlocked);
    }

    [Fact]
    public void DraftTables_Preview_WarnsButCalculates()
    {
        var result = UsFederalFitCalculator.Calculate(
            Input(W4(), 4000m, tables: Tables(GlobalTaxRuleSetStatuses.Draft)));
        Assert.False(result.IsBlocked);
        Assert.Contains(result.Warnings, w => w.Contains("Draft", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(298.33m, result.PeriodWithholding);
    }

    [Fact]
    public void FitExcluded_Component_NotTaxed()
    {
        var input = new UsFitCalculationInput(
            1, 101, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31),
            UsPayFrequencyCodes.Monthly, W4(), Tables(),
            [
                new("REG", 4000m, "FitTaxable", null),
                new("MEDICAL", 200m, "FitExcluded", null)
            ],
            null, false, null, 0, true);
        var result = UsFederalFitCalculator.Calculate(input);
        Assert.Equal(4000m, result.PeriodFitTaxableWages);
    }

    [Fact]
    public void BracketBoundary_ExactlyAtLeast_UsesMatchingRow()
    {
        // Adjusted annual exactly 19,900 (Single std) → 10% row: 0 + (19900−7500)*10% wait —
        // AtLeast 19900 is 12% row start. Wage such that adjusted = 19900:
        // annualized X − 8600 = 19900 → X = 28500 → monthly = 2375
        var result = UsFederalFitCalculator.Calculate(Input(W4(), 2375m));
        Assert.Equal(19900m, result.AdjustedAnnualWage);
        // 1,240 + (19,900−19,900)×12% = 1,240 → /12 = 103.33
        Assert.Equal(1240m, result.TentativeAnnualWithholding);
        Assert.Equal(103.33m, result.PeriodWithholding);
    }

    [Fact]
    public void UnsupportedFrequency_Blocks()
    {
        var result = UsFederalFitCalculator.Calculate(Input(W4(), 1000m, "Hourly"));
        Assert.True(result.IsBlocked);
    }

    [Fact]
    public void MissingWages_Blocks()
    {
        var input = new UsFitCalculationInput(
            1, 101, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31),
            UsPayFrequencyCodes.Monthly, W4(), Tables(),
            [], null, false, null, 0, true);
        var result = UsFederalFitCalculator.Calculate(input);
        Assert.True(result.IsBlocked);
    }

    [Fact]
    public void Legacy2019_UsesAllowanceAmount()
    {
        // annualized 48,000 − 2×4,300 = 39,400 — same number coincidentally; legacy path trace
        var result = UsFederalFitCalculator.Calculate(
            Input(W4(legacy: true, allowances: 2), 4000m));
        Assert.False(result.IsBlocked);
        Assert.Equal(39400m, result.AdjustedAnnualWage);
        Assert.Contains(result.Trace, t => t.Contains("Legacy", StringComparison.OrdinalIgnoreCase));
    }
}
