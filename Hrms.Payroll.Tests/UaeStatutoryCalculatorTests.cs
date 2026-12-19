#nullable enable
using Hrms.Services.Implementation.Payroll.GlobalTax.Uae;
using Xunit;

namespace Hrms.Payroll.Tests;

/// <summary>
/// UAE statutory calculator tests. Expected values independently computed from
/// GPSSA Law 57/2023, Law 7/1999, Decree-Law 33/2021 Art.51, Cabinet Res. 96/2023.
/// Requires UAE legal/payroll specialist review before production.
/// </summary>
public class UaeStatutoryCalculatorTests
{
    [Fact]
    public void NoPit_ReturnsLegalZero_NoSlabs()
    {
        var result = UaeNoPersonalIncomeTaxCalculator.Calculate();
        Assert.False(result.IsBlocked);
        Assert.Equal(0m, result.EmployeeAmount);
        Assert.Equal(0m, result.EmployerGrossAmount);
        Assert.Equal(UaeProgramCodes.NoPit, result.ProgramCode);
        Assert.Contains(result.Trace, t => t.Contains("does not levy personal income tax", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Law57_Private_Under20k_AppliesGovSupport()
    {
        // Salary 15,000: EE 11%=1,650; ER 15%=2,250; gov 2.5%=375; ER net=1,875
        var result = GpSsaPensionCalculator.CalculateLaw57(
            15_000m, "Private", UaeAuthorityCodes.Gpssa, "AE",
            new DateOnly(2024, 1, 1), UaePensionCohorts.Law57, true,
            UaeOfficialConfig.Law57(), true);
        Assert.False(result.IsBlocked);
        Assert.Equal(1650m, result.EmployeeAmount);
        Assert.Equal(2250m, result.EmployerGrossAmount);
        Assert.Equal(375m, result.GovernmentSupportAmount);
        Assert.Equal(1875m, result.EmployerNetCost);
    }

    [Fact]
    public void Law57_Private_AtOrAbove20k_NoGovSupport()
    {
        var result = GpSsaPensionCalculator.CalculateLaw57(
            20_000m, "Private", UaeAuthorityCodes.Gpssa, "AE",
            new DateOnly(2024, 1, 1), UaePensionCohorts.Law57, true,
            UaeOfficialConfig.Law57(), true);
        Assert.Equal(0m, result.GovernmentSupportAmount);
        Assert.Equal(3000m, result.EmployerGrossAmount); // 15% of 20k
        Assert.Equal(2200m, result.EmployeeAmount); // 11%
    }

    [Fact]
    public void Law57_Private_CapsAt70000()
    {
        var result = GpSsaPensionCalculator.CalculateLaw57(
            80_000m, "Private", UaeAuthorityCodes.Gpssa, "AE",
            new DateOnly(2024, 1, 1), UaePensionCohorts.Law57, true,
            UaeOfficialConfig.Law57(), true);
        Assert.Equal(70_000m, result.ContributionSalaryOrBasicWage);
        Assert.Equal(7700m, result.EmployeeAmount); // 11% of 70k
    }

    [Fact]
    public void Law57_Private_AppliesMin3000()
    {
        var result = GpSsaPensionCalculator.CalculateLaw57(
            2_000m, "Private", UaeAuthorityCodes.Gpssa, "AE",
            new DateOnly(2024, 1, 1), UaePensionCohorts.Law57, true,
            UaeOfficialConfig.Law57(), true);
        Assert.Equal(3_000m, result.ContributionSalaryOrBasicWage);
    }

    [Fact]
    public void Law57_Blocks_LegacyFirstInsuredDate()
    {
        var result = GpSsaPensionCalculator.CalculateLaw57(
            15_000m, "Private", UaeAuthorityCodes.Gpssa, "AE",
            new DateOnly(2023, 10, 1), UaePensionCohorts.Law57, true,
            UaeOfficialConfig.Law57(), true);
        Assert.True(result.IsBlocked);
    }

    [Fact]
    public void Law57_Blocks_UnknownCohort()
    {
        var result = GpSsaPensionCalculator.CalculateLaw57(
            15_000m, "Private", UaeAuthorityCodes.Gpssa, "AE",
            null, UaePensionCohorts.Unknown, true,
            UaeOfficialConfig.Law57(), true);
        Assert.True(result.IsBlocked);
    }

    [Fact]
    public void Law57_Blocks_NonGpssaAuthority()
    {
        var result = GpSsaPensionCalculator.CalculateLaw57(
            15_000m, "Private", UaeAuthorityCodes.AbuDhabiPf, "AE",
            new DateOnly(2024, 1, 1), UaePensionCohorts.Law57, true,
            UaeOfficialConfig.Law57(), true);
        Assert.True(result.IsBlocked);
    }

    [Fact]
    public void Legacy_Uses5PercentEmployee()
    {
        // 10,000: EE 5%=500; ER 15%=1,500; gov 2.5%=250; ER net=1,250
        var result = GpSsaPensionCalculator.CalculateLegacy(
            10_000m, "Private", UaeAuthorityCodes.Gpssa, "AE",
            new DateOnly(2020, 1, 1), UaePensionCohorts.Legacy1999, true,
            UaeOfficialConfig.Legacy1999(), true);
        Assert.False(result.IsBlocked);
        Assert.Equal(500m, result.EmployeeAmount);
        Assert.Equal(1500m, result.EmployerGrossAmount);
        Assert.Equal(250m, result.GovernmentSupportAmount);
        Assert.Equal(1250m, result.EmployerNetCost);
    }

    [Theory]
    [InlineData("SA", 9.75, 11.75)]
    [InlineData("QA", 14, 7)]
    [InlineData("KW", 11, 7.5)]
    [InlineData("OM", 11, 7.5)]
    [InlineData("BH", 15, 7)]
    public void Gcc_HomeCountryRates(string home, decimal er, decimal ee)
    {
        var result = UaeGccSocialInsuranceCalculator.Calculate(
            10_000m, home, UaeAuthorityCodes.Gpssa, true, 15m, UaeOfficialConfig.GccRates(), true);
        Assert.False(result.IsBlocked);
        Assert.Equal(decimal.Round(10_000m * ee / 100m, 2), result.EmployeeAmount);
        Assert.Equal(decimal.Round(10_000m * er / 100m, 2), result.EmployerGrossAmount);
    }

    [Fact]
    public void Gcc_MissingRegistration_Blocks()
    {
        var result = UaeGccSocialInsuranceCalculator.Calculate(
            10_000m, "SA", UaeAuthorityCodes.Gpssa, false, 15m, UaeOfficialConfig.GccRates(), true);
        Assert.True(result.IsBlocked);
    }

    [Fact]
    public void Eosg_UnderOneYear_Zero()
    {
        var result = UaeEndOfServiceGratuityCalculator.Calculate(
            5_000m, new DateOnly(2025, 1, 1), new DateOnly(2025, 6, 30), 0, 0,
            "IN", "TraditionalGratuity", "AE-DXB", 1m, UaeOfficialConfig.Eosg());
        Assert.False(result.IsBlocked);
        Assert.Equal(0m, result.GratuityOrOtherAmount);
    }

    [Fact]
    public void Eosg_ThreeYears_21Days()
    {
        // 3 years ≈ 1096 days (2022-01-01 .. 2024-12-31 inclusive = 1096)
        // years = 1096/365 ≈ 3.0027; first = 3.0027*21*(5000/30) ≈ 10509.59
        var result = UaeEndOfServiceGratuityCalculator.Calculate(
            5_000m, new DateOnly(2022, 1, 1), new DateOnly(2024, 12, 31), 0, 0,
            "IN", "TraditionalGratuity", "AE-DXB", 1m, UaeOfficialConfig.Eosg());
        Assert.False(result.IsBlocked);
        var years = 1096m / 365m;
        var expected = decimal.Round(years * 21m * (5000m / 30m), 2, MidpointRounding.AwayFromZero);
        Assert.Equal(expected, result.GratuityOrOtherAmount);
    }

    [Fact]
    public void Eosg_BeyondFive_Uses30DaysAndCap()
    {
        // 6 years from 2018-01-01 to 2023-12-31 = 2191 days; years=6.0027
        // first5*21 + 1.0027*30  times daily
        var result = UaeEndOfServiceGratuityCalculator.Calculate(
            10_000m, new DateOnly(2018, 1, 1), new DateOnly(2023, 12, 31), 0, 0,
            "IN", "TraditionalGratuity", "AE-DXB", 1m, UaeOfficialConfig.Eosg());
        Assert.False(result.IsBlocked);
        Assert.True(result.GratuityOrOtherAmount > 0);
        Assert.True(result.GratuityOrOtherAmount <= 10_000m * 24m); // 2 years wage cap
    }

    [Fact]
    public void Eosg_Difc_Blocked()
    {
        var result = UaeEndOfServiceGratuityCalculator.Calculate(
            5_000m, new DateOnly(2020, 1, 1), new DateOnly(2024, 1, 1), 0, 0,
            "IN", "TraditionalGratuity", "AE-DIFC", 1m, UaeOfficialConfig.Eosg());
        Assert.True(result.IsBlocked);
    }

    [Fact]
    public void Savings_UnderFiveYears_583()
    {
        // Basic 6,000 × 5.83% = 349.80
        var result = UaeEndOfServiceSavingsCalculator.Calculate(
            6_000m, 10_000m, new DateOnly(2023, 1, 1), new DateOnly(2025, 1, 1),
            true, true, 0, 1m, UaeOfficialConfig.Savings96());
        Assert.False(result.IsBlocked);
        Assert.Equal(349.80m, result.EmployerGrossAmount);
        Assert.Equal(0m, result.EmployeeAmount);
    }

    [Fact]
    public void Savings_OverFiveYears_833()
    {
        // 6+ years: 6,000 × 8.33% = 499.80
        var result = UaeEndOfServiceSavingsCalculator.Calculate(
            6_000m, 10_000m, new DateOnly(2018, 1, 1), new DateOnly(2025, 1, 1),
            true, true, 0, 1m, UaeOfficialConfig.Savings96());
        Assert.False(result.IsBlocked);
        Assert.Equal(499.80m, result.EmployerGrossAmount);
    }

    [Fact]
    public void Savings_VoluntaryCap25()
    {
        var blocked = UaeEndOfServiceSavingsCalculator.Calculate(
            6_000m, 10_000m, new DateOnly(2023, 1, 1), new DateOnly(2025, 1, 1),
            true, true, 30m, 1m, UaeOfficialConfig.Savings96());
        Assert.True(blocked.IsBlocked);

        var ok = UaeEndOfServiceSavingsCalculator.Calculate(
            6_000m, 10_000m, new DateOnly(2023, 1, 1), new DateOnly(2025, 1, 1),
            true, true, 10m, 1m, UaeOfficialConfig.Savings96());
        Assert.False(ok.IsBlocked);
        Assert.Equal(1000m, ok.EmployeeAmount); // 10% of 10,000
    }

    [Fact]
    public void Savings_RequiresEmployerEnrollment()
    {
        var result = UaeEndOfServiceSavingsCalculator.Calculate(
            6_000m, 10_000m, new DateOnly(2023, 1, 1), new DateOnly(2025, 1, 1),
            false, true, 0, 1m, UaeOfficialConfig.Savings96());
        Assert.True(result.IsBlocked);
    }
}
