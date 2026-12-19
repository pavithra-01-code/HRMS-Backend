#nullable enable
using Hrms.Entities;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Xunit;

namespace Hrms.Payroll.Tests;

public class TaxPublishedSnapshotBuilderTests
{
    [Fact]
    public void HashPayload_is_stable_for_same_input()
    {
        var a = TaxPublishedSnapshotBuilder.HashPayload("{\"x\":1}");
        var b = TaxPublishedSnapshotBuilder.HashPayload("{\"x\":1}");
        Assert.Equal(a, b);
        Assert.Equal(64, a.Length);
    }

    [Fact]
    public void BuildBundle_includes_schema_and_record_hashes()
    {
        var version = new TaxRuleVersionRecord
        {
            PublicId = Guid.NewGuid(),
            CountryCode = "IND",
            TemplateCode = "TPL",
            TaxYear = "FY-TEST",
            VersionNumber = "v1.0",
            EffectiveFrom = new DateOnly(2026, 4, 1),
            EffectiveTo = new DateOnly(2027, 3, 31)
        };
        var records = new List<TaxConfigRecord>
        {
            new()
            {
                PublicId = Guid.NewGuid(),
                ScreenKey = "TaxBandsRates",
                Module = "Setup",
                Name = "Band 1",
                Code = "B1",
                Status = "Draft",
                PayloadJson = "{\"fromAmount\":0,\"toAmount\":100,\"ratePercent\":5}"
            }
        };

        var (json, hash) = TaxPublishedSnapshotBuilder.BuildBundle(version, records);
        Assert.Contains("aetram.tax.published-config.v1", json, StringComparison.Ordinal);
        Assert.Contains(version.PublicId.ToString("D"), json, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(TaxPublishedSnapshotBuilder.HashPayload(json), hash);
    }
}
