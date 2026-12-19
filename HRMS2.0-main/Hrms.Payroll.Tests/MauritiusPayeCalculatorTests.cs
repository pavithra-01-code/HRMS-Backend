#nullable enable
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Implementation.Payroll.GlobalTax.Mauritius;
using Xunit;

namespace Hrms.Payroll.Tests;

/// <summary>
/// MRA cumulative PAYE tests for IY 2026/27.
/// Expected values independently computed from official MRA sources recorded in MauritiusMra202627Config.
/// Requires Mauritius payroll/tax specialist review before production.
/// </summary>
public class MauritiusPayeCalculatorTests
{
    static MauritiusPayeRuleSetConfig Rules(string status = GlobalTaxRuleSetStatuses.Approved) =>
        MauritiusMra202627Config.CreateOfficialDraftConfig() with
        {
            ApprovalStatus = status,
            RequiresMraReview = true
        };

    static MauritiusEdfElection ValidEdf(decimal annualReliefs, int deps = 1) =>
        new(Guid.NewGuid(), MauritiusMra202627Config.IncomeYearCode, true, true, true, true, annualReliefs, deps, false);

    static MauritiusEdfElection MissingEdf(bool optional20 = false) =>
        new(null, MauritiusMra202627Config.IncomeYearCode, true, true, false, false, 0, 0, optional20);

    static MauritiusPayeCalculationInput Input(
        MauritiusEdfElection edf,
        decimal salary,
        DateOnly? periodEnd = null,
        decimal priorEmoluments = 0,
        decimal priorPaye = 0,
        bool? resident = true,
        bool daily = false,
        bool directorOnly = false,
        bool bonus = false,
        string treatment = MauritiusPayeTreatmentCodes.TaxableEmolument,
        MauritiusPayeRuleSetConfig? rules = null,
        bool preview = true) =>
        new(
            1, 301,
            new DateOnly(2026, 7, 1),
            periodEnd ?? new DateOnly(2026, 7, 31),
            rules ?? Rules(),
            edf,
            resident,
            daily,
            directorOnly,
            false,
            bonus,
            false,
            [new MauritiusWageComponent("REG", salary, treatment)],
            priorEmoluments,
            priorPaye,
            0,
            preview);

    [Fact]
    public void IncomeYear_July2026_IsIy2026_27()
    {
        var (code, start, end) = MauritiusIncomeYear.Resolve(new DateOnly(2026, 7, 1));
        Assert.Equal("IY2026-27", code);
        Assert.Equal(new DateOnly(2026, 7, 1), start);
        Assert.Equal(new DateOnly(2027, 6, 30), end);
    }

    [Fact]
    public void IncomeYear_June2027_StillIy2026_27()
    {
        var (code, _, _) = MauritiusIncomeYear.Resolve(new DateOnly(2027, 6, 30));
        Assert.Equal("IY2026-27", code);
    }

    [Fact]
    public void IncomeYear_July2027_IsNextYear()
    {
        var (code, _, _) = MauritiusIncomeYear.Resolve(new DateOnly(2027, 7, 1));
        Assert.Equal("IY2027-28", code);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(500_000, 0)]
    [InlineData(500_001, 0.10)] // 1 @ 10% → 0.10 then money round
    [InlineData(750_000, 25_000)]
    [InlineData(1_000_000, 50_000)]
    [InlineData(1_500_000, 150_000)]
    [InlineData(12_000_000, 2_250_000)]
    [InlineData(13_000_000, 2_600_000)] // 2,250,000 + 1,000,000×35%
    public void ProgressiveBands_MatchIndependentCalc(decimal chargeable, decimal expectedTax)
    {
        var tax = MauritiusPayeCalculator.ApplyProgressiveTax(chargeable, Rules().Brackets);
        Assert.Equal(expectedTax, tax);
    }

    [Fact]
    public void MonthlyExemption_AtThreshold_NoPaye()
    {
        var result = MauritiusPayeCalculator.Calculate(Input(ValidEdf(110_000m), 38_462m));
        Assert.False(result.IsBlocked);
        Assert.True(result.IsExemptPeriod);
        Assert.Equal(0m, result.PeriodPaye);
        Assert.Equal("MonthlyExemption", result.MethodCode);
    }

    [Fact]
    public void MonthlyExemption_JustAbove_NotExempt()
    {
        var result = MauritiusPayeCalculator.Calculate(Input(MissingEdf(), 38_463m));
        Assert.False(result.IsExemptPeriod);
        Assert.Equal("MissingEdf_Flat", result.MethodCode);
        Assert.Equal(5769m, result.PeriodPaye); // floor(38463 * 0.15)
    }

    [Fact]
    public void MissingEdf_Flat15Percent()
    {
        var result = MauritiusPayeCalculator.Calculate(Input(MissingEdf(), 50_000m));
        Assert.Equal(7500m, result.PeriodPaye);
        Assert.Equal("MissingEdf_Flat", result.MethodCode);
    }

    [Fact]
    public void MissingEdf_Optional20Percent()
    {
        var result = MauritiusPayeCalculator.Calculate(Input(MissingEdf(optional20: true), 50_000m));
        Assert.Equal(10_000m, result.PeriodPaye);
    }

    [Fact]
    public void DirectorFeesOnly_Flat15_IgnoresThreshold()
    {
        var input = Input(MissingEdf(), 10_000m, directorOnly: true, treatment: MauritiusPayeTreatmentCodes.DirectorFee);
        var result = MauritiusPayeCalculator.Calculate(input);
        Assert.Equal(1500m, result.PeriodPaye);
        Assert.Equal("DirectorFee_Flat", result.MethodCode);
    }

    [Fact]
    public void DailyPaid_Blocked()
    {
        var result = MauritiusPayeCalculator.Calculate(Input(ValidEdf(110_000m), 50_000m, daily: true));
        Assert.True(result.IsBlocked);
        Assert.Contains(result.ValidationErrors, e => e.Contains("Daily-paid", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void NonResident_NoReliefs_CumulativeGrossIsChargeable()
    {
        // July 80,000 non-resident — chargeable 80,000 → still 0% band → PAYE 0
        var edf = new MauritiusEdfElection(null, MauritiusMra202627Config.IncomeYearCode, false, true, false, false, 0, 0, false);
        var result = MauritiusPayeCalculator.Calculate(Input(edf, 80_000m, resident: false));
        Assert.False(result.IsBlocked);
        Assert.Equal(0m, result.CumulativeReliefs);
        Assert.Equal(80_000m, result.CumulativeChargeableIncome);
        Assert.Equal(0m, result.PeriodPaye);
        Assert.Equal("CumulativePaye_1_13", result.MethodCode);
    }

    [Fact]
    public void ValidEdf_OneThirteenth_July()
    {
        // Relief 110,000 → 1/13 = 8461.538… → 8461.54; chargeable 50,000−8461.54=41538.46 → tax 0
        var result = MauritiusPayeCalculator.Calculate(Input(ValidEdf(110_000m), 50_000m));
        Assert.False(result.IsBlocked);
        Assert.Equal("CumulativePaye_1_13", result.MethodCode);
        Assert.Equal(8461.54m, result.MonthlyReliefEntitlement);
        Assert.Equal(8461.54m, result.CumulativeReliefs);
        Assert.Equal(41538.46m, result.CumulativeChargeableIncome);
        Assert.Equal(0m, result.PeriodPaye);
        Assert.Equal(1, result.MonthsFromJulyInclusive);
    }

    [Fact]
    public void Cumulative_HitsTenPercentBand()
    {
        // Prior 11 months × 100k = 1,100,000; July–May = 11 months already; current June = month 12
        // With relief 110k: monthly 8461.54 × 12 = 101538.48
        // Cumulative emoluments 1,200,000; chargeable 1,098,461.52
        // Tax: 0 + 50,000 + (98,461.52×20%) = 50,000 + 19,692.30 = 69,692.30
        // Prior PAYE assumed 60,000 → period = floor(69692.30 − 60000) = 9692
        var result = MauritiusPayeCalculator.Calculate(
            Input(ValidEdf(110_000m), 100_000m,
                periodEnd: new DateOnly(2027, 6, 30),
                priorEmoluments: 1_100_000m,
                priorPaye: 60_000m));
        Assert.Equal(12, result.MonthsFromJulyInclusive);
        Assert.Equal(1_098_461.52m, result.CumulativeChargeableIncome);
        Assert.Equal(69_692.30m, result.CumulativeTaxLiability);
        Assert.Equal(9692m, result.PeriodPaye);
    }

    [Fact]
    public void PrescribedBonus_CountsAsThirteenthMonth()
    {
        var components = new List<MauritiusWageComponent>
        {
            new("REG", 50_000m, MauritiusPayeTreatmentCodes.TaxableEmolument),
            new("EOY", 50_000m, MauritiusPayeTreatmentCodes.PrescribedBonus)
        };
        var input = Input(ValidEdf(130_000m), 50_000m, periodEnd: new DateOnly(2026, 12, 31), priorEmoluments: 250_000m) with
        {
            PeriodComponents = components,
            IncludesPrescribedBonus = true
        };
        // months Jul–Dec = 6; +1 for bonus = 7; monthly relief = 130000/13 = 10000; cum relief = 70000
        var result = MauritiusPayeCalculator.Calculate(input);
        Assert.True(result.CountsAsThirteenthMonth);
        Assert.Equal(6, result.MonthsFromJulyInclusive);
        Assert.Equal(10_000m, result.MonthlyReliefEntitlement);
        Assert.Equal(70_000m, result.CumulativeReliefs);
    }

    [Fact]
    public void FairShare_MonthlyWithholding_AboveThreshold()
    {
        var result = MauritiusPayeCalculator.Calculate(Input(ValidEdf(110_000m), 1_000_000m));
        // excess 1,000,000 − 923,077 = 76,923 × 15% = 11,538.45 → floor 11538
        Assert.Equal(11_538m, result.PeriodFairShareWithholding);
    }

    [Fact]
    public void FairShare_OutsideStatutoryPeriod_Zero()
    {
        var rules = Rules() with
        {
            FairShareEffectiveFrom = new DateOnly(2025, 7, 1),
            FairShareEffectiveTo = new DateOnly(2028, 6, 30)
        };
        // Period in 2030 — outside
        var input = Input(ValidEdf(110_000m), 1_000_000m, periodEnd: new DateOnly(2030, 1, 31), rules: rules) with
        {
            PeriodStart = new DateOnly(2030, 1, 1)
        };
        // Period outside income year will also error — use period inside IY but force FS dates expired relative to period
        var rules2 = Rules() with
        {
            FairShareEffectiveFrom = new DateOnly(2025, 7, 1),
            FairShareEffectiveTo = new DateOnly(2025, 6, 30) // expired before IY
        };
        var result = MauritiusPayeCalculator.Calculate(Input(ValidEdf(110_000m), 1_000_000m, rules: rules2));
        Assert.Equal(0m, result.PeriodFairShareWithholding);
    }

    [Fact]
    public void RoundDown_TruncatesToRupee()
    {
        Assert.Equal(100m, MauritiusPayeCalculator.RoundDown(100.99m));
        Assert.Equal(0m, MauritiusPayeCalculator.RoundDown(0.99m));
    }

    [Fact]
    public void DraftRules_NonPreview_Blocks()
    {
        var input = Input(ValidEdf(110_000m), 50_000m, rules: Rules(GlobalTaxRuleSetStatuses.Draft), preview: false);
        var result = MauritiusPayeCalculator.Calculate(input);
        Assert.True(result.IsBlocked);
    }

    [Fact]
    public void UnknownResidency_Blocks()
    {
        var input = Input(MissingEdf(), 50_000m, resident: null);
        var result = MauritiusPayeCalculator.Calculate(input);
        Assert.True(result.IsBlocked);
        Assert.Contains(result.ValidationErrors, e => e.Contains("residency", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void TravellingExcluded_NotInTaxableEmoluments()
    {
        var input = new MauritiusPayeCalculationInput(
            1, 301, new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 31), Rules(), ValidEdf(110_000m), true,
            false, false, false, false, false,
            [
                new("REG", 50_000m, MauritiusPayeTreatmentCodes.TaxableEmolument),
                new("TRAVEL", 5_000m, MauritiusPayeTreatmentCodes.TravellingExcluded)
            ],
            0, 0, 0, true);
        var result = MauritiusPayeCalculator.Calculate(input);
        Assert.Equal(50_000m, result.PeriodTaxableEmoluments);
    }

    [Fact]
    public void DependentSchedule_FourOrMore()
    {
        Assert.Equal(355_000m, MauritiusMra202627Config.DependentDeductionForCount(
            MauritiusMra202627Config.CreateOfficialDraftConfig().DependentDeductions, 4));
        Assert.Equal(190_000m, MauritiusMra202627Config.DependentDeductionForCount(
            MauritiusMra202627Config.CreateOfficialDraftConfig().DependentDeductions, 2));
    }
}
