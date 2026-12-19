using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Implementation.Payroll.GlobalTax.Adapters;
using Xunit;

namespace Hrms.Payroll.Tests;

public class GlobalTaxRouteResolverTests
{
    static PayrollTaxContext Ctx(
        string country,
        string engine,
        string currency = "INR") =>
        new(
            9, 1, country, null, currency,
            new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30),
            "Monthly", "2026-27", engine, "FW", "rev-1",
            new Dictionary<string, decimal>(), new Dictionary<string, string>(),
            null, "New", 0, 0, 0, 0, true);

    static GlobalPayrollTaxEngine Engine(IGlobalTaxProgramActivationCatalog catalog, params ITaxProgramAdapter[] adapters) =>
        new(adapters, catalog);

    static IGlobalTaxProgramActivationCatalog AllInactiveCatalog() =>
        new StaticGlobalTaxProgramActivationCatalog(
        [
            (("IN", "IN_SALARY_TAX_V2"), StaticGlobalTaxProgramActivationCatalog.DenyNotImplemented()),
            (("US", "US_FIT_FEDERAL"), StaticGlobalTaxProgramActivationCatalog.DenyNotImplemented()),
            (("MU", "MU_PAYE"), StaticGlobalTaxProgramActivationCatalog.DenyNotImplemented()),
            (("AE", "AE_NO_PIT"), StaticGlobalTaxProgramActivationCatalog.DenyCatalogInactive()),
            (("AE", "AE_SOCIAL_INSURANCE"), StaticGlobalTaxProgramActivationCatalog.DenyNotImplemented()),
        ]);

    [Theory]
    [InlineData(2026, 3, 31, "2025-26")]
    [InlineData(2026, 4, 1, "2026-27")]
    [InlineData(2025, 12, 15, "2025-26")]
    public void India_tax_period_labels_respect_april_boundary(int y, int m, int d, string expected) =>
        Assert.Equal(expected, CompanyTaxRouteResolver.InferIndiaTaxPeriod(new DateOnly(y, m, d)));

    [Fact]
    public async Task Global_engine_refuses_india_v1_engine_version()
    {
        var engine = Engine(AllInactiveCatalog(), new IndiaSalaryTaxV2Adapter(), new UaeNoPersonalIncomeTaxAdapter());
        var results = await engine.CalculateAsync(Ctx("IN", TaxEngineVersions.IndiaTdsV1), CancellationToken.None);
        Assert.Contains(results, row => row.Blocker != null && row.Blocker.Contains("legacy", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Uae_pit_adapter_shape_is_legal_no_tax_when_invoked_directly()
    {
        var adapter = new UaeNoPersonalIncomeTaxAdapter();
        Assert.True(adapter.IsImplemented);
        Assert.False(adapter.IsActive);
        var result = await adapter.CalculateAsync(Ctx("AE", TaxEngineVersions.GlobalTaxV2, "AED"), CancellationToken.None);
        Assert.True(result.IsLegalNoTaxResult);
        Assert.Equal(0m, result.WithheldAmount);
        Assert.DoesNotContain(result.Trace, line => line.Contains("slab", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Engine_rejects_uae_pit_when_catalog_inactive()
    {
        var engine = Engine(AllInactiveCatalog(), new UaeNoPersonalIncomeTaxAdapter(), new UaeSocialInsuranceAdapter());
        var results = await engine.CalculateAsync(Ctx("AE", TaxEngineVersions.GlobalTaxV2, "AED"), CancellationToken.None);
        Assert.All(results, row => Assert.NotNull(row.Blocker));
        Assert.DoesNotContain(results, row => row.IsLegalNoTaxResult);
    }

    [Fact]
    public async Task Engine_allows_uae_pit_only_when_catalog_and_company_enable()
    {
        var catalog = new StaticGlobalTaxProgramActivationCatalog(
        [
            (("AE", "AE_NO_PIT"), StaticGlobalTaxProgramActivationCatalog.Allow()),
            (("AE", "AE_SOCIAL_INSURANCE"), StaticGlobalTaxProgramActivationCatalog.DenyNotImplemented()),
        ]);
        var engine = Engine(catalog, new UaeNoPersonalIncomeTaxAdapter(), new UaeSocialInsuranceAdapter());
        var results = await engine.CalculateAsync(Ctx("AE", TaxEngineVersions.GlobalTaxV2, "AED"), CancellationToken.None);
        Assert.Contains(results, row => row.IsLegalNoTaxResult && row.ProgramCode == "AE_NO_PIT");
        Assert.Contains(results, row => row.ProgramCode == "AE_SOCIAL_INSURANCE" && row.Blocker != null);
    }

    [Fact]
    public async Task Unknown_country_fails_safely()
    {
        var engine = Engine(AllInactiveCatalog(), new IndiaSalaryTaxV2Adapter());
        var results = await engine.CalculateAsync(Ctx("ZZ", TaxEngineVersions.GlobalTaxV2), CancellationToken.None);
        Assert.Contains(results, row => row.Blocker != null && row.Blocker.Contains("Unsupported country", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task India_us_mauritius_remain_blocked_without_activation()
    {
        var engine = Engine(
            AllInactiveCatalog(),
            new IndiaSalaryTaxV2Adapter(),
            new UsFederalFitAdapter(),
            new MauritiusPayeAdapter());

        foreach (var country in new[] { "IN", "US", "MU" })
        {
            var results = await engine.CalculateAsync(Ctx(country, TaxEngineVersions.GlobalTaxV2), CancellationToken.None);
            Assert.All(results, row => Assert.False(string.IsNullOrWhiteSpace(row.Blocker)));
        }
    }

    [Fact]
    public void All_registered_adapters_have_class_IsActive_false()
    {
        ITaxProgramAdapter[] adapters =
        [
            new IndiaSalaryTaxV2Adapter(),
            new UsFederalFitAdapter(),
            new MauritiusPayeAdapter(),
            new UaeNoPersonalIncomeTaxAdapter(),
            new UaeSocialInsuranceAdapter(),
            new UaeGpssaPensionAdapter(),
            new UaeLegacyPensionAdapter(),
            new UaeGccSocialInsuranceAdapter(),
            new UaeEosGratuityAdapter(),
            new UaeEosSavingsAdapter()
        ];
        Assert.All(adapters, row => Assert.False(row.IsActive));
    }

    [Fact]
    public void Bracket_overlap_validation_rejects_overlapping_ranges()
    {
        var errors = GlobalTaxBracketIntegrity.Validate(
        [
            new TaxBracketDraft(0, 400000, 0, 1),
            new TaxBracketDraft(300000, 800000, 5, 2)
        ]);
        Assert.Contains(errors, row => row.Contains("overlaps", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Bracket_validation_accepts_contiguous_open_ended_final()
    {
        var errors = GlobalTaxBracketIntegrity.Validate(
        [
            new TaxBracketDraft(0, 400000, 0, 1),
            new TaxBracketDraft(400000.01m, null, 5, 2)
        ]);
        Assert.Empty(errors);
    }
}
