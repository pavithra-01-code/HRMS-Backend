using System.Text.Json;
using Hrms.Models.Payroll.GlobalTax;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Xunit;

namespace Hrms.Payroll.Tests;

/// <summary>Phase C screen-specific validation (no tax calculation, no India TDS V1).</summary>
public class TaxWorkspaceScreenValidationTests
{
    [Fact]
    public void Country_identity_requires_authority_currency_and_fiscal_year()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            Invoke(Write("CountryTaxIdentity", new { })));
        Assert.Contains("Tax authority", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Applicability_requires_tax_residency_separate_from_hr_category()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            Invoke(Write("Applicability", new
            {
                employeeCategory = "Permanent",
                employmentType = "Permanent",
                applicabilityScope = "CompanyWide"
            })));
        Assert.Contains("residency", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Calculation_method_requires_method_type_metadata()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            Invoke(Write("CalculationMethod", new { calculationBase = "TaxableIncome" })));
        Assert.Contains("method type", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Tax_band_rejects_to_less_than_from()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            Invoke(Write("TaxBandsRates", new
            {
                bandType = "IncomeTax",
                taxYear = "FY-TEST",
                fromAmount = 100,
                toAmount = 50,
                ratePercent = 10
            })));
        Assert.Contains("To amount", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Tax_band_rejects_rate_outside_0_100()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            Invoke(Write("TaxBandsRates", new
            {
                bandType = "IncomeTax",
                taxYear = "FY-TEST",
                fromAmount = 0,
                toAmount = 100,
                ratePercent = 150
            })));
        Assert.Contains("Rate percent", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Government_update_requires_impact_and_notification()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            Invoke(Write("GovernmentUpdates", new { updateType = "TaxRateChange" })));
        Assert.Contains("Impact", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void PhaseA_create_status_and_is_system_rules_still_hold()
    {
        Assert.Equal("Draft", GlobalTaxWorkspaceSecurity.ResolveCreateStatus("Published"));
        Assert.False(GlobalTaxWorkspaceSecurity.ResolveCreateIsSystem(true));
    }

    [Fact]
    public void PhaseB_reject_still_privileged()
    {
        Assert.True(GlobalTaxWorkspaceSecurity.IsPrivilegedVersionAction("reject"));
    }

    static void Invoke(TaxConfigWriteDto dto) =>
        TaxWorkspaceScreenValidation.ValidateAsync(null!, 1, dto, null, CancellationToken.None)
            .GetAwaiter().GetResult();

    static TaxConfigWriteDto Write(string screen, object payload) =>
        new(screen, "Test record", "TEST", "IND", "SALARY_TDS", "TPL",
            "Draft", "v1", new DateOnly(2026, 4, 1), new DateOnly(2027, 3, 31), false,
            JsonSerializer.SerializeToElement(payload));
}
