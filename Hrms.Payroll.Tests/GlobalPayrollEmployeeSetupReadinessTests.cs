using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll;
using Xunit;

namespace Hrms.Payroll.Tests;

file sealed class TestPaymentProtector : IGlobalPayrollPaymentProtector
{
    public string Protect(string plaintext) => $"enc:{plaintext}";

    public string? Unprotect(string? ciphertext)
    {
        if (string.IsNullOrWhiteSpace(ciphertext)) return null;
        return ciphertext.StartsWith("enc:", StringComparison.Ordinal)
            ? ciphertext["enc:".Length..]
            : ciphertext;
    }

    public string MaskLast4(string? last4) =>
        string.IsNullOrWhiteSpace(last4) ? "****" : $"****{last4}";
}

public sealed class GlobalPayrollEmployeeSetupReadinessTests
{
    [Fact]
    public void Readiness_WithoutProfileAndSalary_IsBlocked()
    {
        var profile = new GpEmployeePayrollProfile
        {
            CountryCode = "IN",
            BaseSalary = 0,
            Status = "Draft",
        };

        var readiness = GlobalPayrollEmployeePayrollReadiness.Evaluate(
            profile,
            configProfile: null,
            hasPublishedProfile: false,
            salaryStructureCompatible: false,
            fieldValues: new Dictionary<string, string?>(),
            fieldSchema: GlobalPayrollEmployeeFieldSchemaCatalog.ForCountry("IN"),
            statutory: [],
            payment: null);

        Assert.Equal("Blocked", readiness.Status);
        Assert.Contains(readiness.Blockers, b => b.Contains("Configuration Profile", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(readiness.Blockers, b => b.Contains("salary", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Readiness_CompleteAssignment_IsReady()
    {
        var profile = new GpEmployeePayrollProfile
        {
            CountryCode = "IN",
            BaseSalary = 50000,
            SalaryStructureId = 1,
            ConfigurationProfileId = 9,
            EffectiveFrom = new DateOnly(2026, 1, 1),
            Status = "Active",
        };

        var fieldValues = new Dictionary<string, string?>
        {
            ["in.pan"] = "ABCDE1234F",
            ["in.pfApplicable"] = "true",
            ["in.esiApplicable"] = "true",
            ["in.ptApplicable"] = "true",
        };

        var statutory = new List<GlobalPayrollStatutoryAssignmentDto>
        {
            new("PF", true, true, false, null, null, null, null),
            new("ESI", true, true, false, null, null, null, null),
            new("PT", true, true, false, null, null, null, null),
        };

        var payment = new GlobalPayrollPaymentDetailsDto(
            "BankTransfer",
            "Test Bank",
            "****1234",
            null,
            null,
            null,
            "INR",
            new DateOnly(2026, 1, 1),
            null,
            HasSensitiveValues: true);

        var readiness = GlobalPayrollEmployeePayrollReadiness.Evaluate(
            profile,
            configProfile: new GpPayrollConfigurationProfile { Status = "Published", VersionLabel = "v1" },
            hasPublishedProfile: true,
            salaryStructureCompatible: true,
            fieldValues,
            GlobalPayrollEmployeeFieldSchemaCatalog.ForCountry("IN"),
            statutory,
            payment);

        Assert.Equal("Ready", readiness.Status);
        Assert.Empty(readiness.Blockers);
    }

    [Fact]
    public void FieldSchema_IsCountrySpecific_NotUniversal()
    {
        var india = GlobalPayrollEmployeeFieldSchemaCatalog.ForCountry("IN");
        var uae = GlobalPayrollEmployeeFieldSchemaCatalog.ForCountry("AE");
        Assert.Contains(india, f => f.Key == "in.pan");
        Assert.DoesNotContain(india, f => f.Key == "ae.iban");
        Assert.Contains(uae, f => f.Key == "ae.iban");
        Assert.DoesNotContain(uae, f => f.Key == "in.pan");
    }

    [Fact]
    public void FieldSchema_ParseOrDefault_UsesPackJsonOverCatalog()
    {
        var custom = new List<GlobalPayrollEmployeeFieldDefinitionDto>
        {
            new("xx.custom", "Custom field", "Text", true, null, false, null, "HR", false, DisplayOrder: 1),
        };
        var json = GlobalPayrollEmployeeFieldSchemaCatalog.Serialize(custom, "v2");
        var parsed = GlobalPayrollEmployeeFieldSchemaCatalog.ParseOrDefault(json, "IN");
        Assert.Single(parsed);
        Assert.Equal("xx.custom", parsed[0].Key);
        Assert.DoesNotContain(parsed, f => f.Key == "in.pan");
    }

    [Fact]
    public void FieldSchema_ValidateAndNormalize_RejectsUnknownType()
    {
        Assert.Throws<InvalidOperationException>(() =>
            GlobalPayrollEmployeeFieldSchemaCatalog.ValidateAndNormalize(
            [
                new("bad.type", "Bad", "Xml", false, null, false, null, "HR", false),
            ]));
    }

    [Fact]
    public void FieldSchema_ValidateFieldValues_EnforcesRegexAndRange()
    {
        var schema = new List<GlobalPayrollEmployeeFieldDefinitionDto>
        {
            new("xx.amt", "Amount", "Decimal", true, null, false, null, "HR", false,
                MinValue: 1, MaxValue: 100),
            new("xx.code", "Code", "Text", true, null, false, null, "HR", false,
                ValidationRegex: "^[A-Z]{3}$"),
        };

        var ok = GlobalPayrollEmployeeFieldSchemaCatalog.ValidateFieldValues(
            schema,
            new Dictionary<string, string?> { ["xx.amt"] = "50", ["xx.code"] = "ABC" });
        Assert.Empty(ok);

        var bad = GlobalPayrollEmployeeFieldSchemaCatalog.ValidateFieldValues(
            schema,
            new Dictionary<string, string?> { ["xx.amt"] = "0", ["xx.code"] = "ab" });
        Assert.Contains(bad, e => e.Contains("xx.amt", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(bad, e => e.Contains("xx.code", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void PaymentDetails_UsesManagedEncryption_AndMasksSensitiveValues()
    {
        var protector = new TestPaymentProtector();
        var json = GlobalPayrollPaymentDetailsSecurity.MergeAndSerialize(
            null,
            new SaveGlobalPayrollPaymentDetailsDto
            {
                PaymentMethod = "BankTransfer",
                BankName = "HDFC",
                AccountReference = "123456789012",
                KeepExistingSensitive = false,
            },
            protector);

        Assert.Contains("enc:123456789012", json!);
        Assert.DoesNotContain("\"accountReference\"", json, StringComparison.OrdinalIgnoreCase);

        var publicDto = GlobalPayrollPaymentDetailsSecurity.ToPublicDto(json);
        Assert.NotNull(publicDto);
        Assert.Equal("****9012", publicDto!.AccountReferenceMasked);
        Assert.True(publicDto.HasSensitiveValues);
        Assert.DoesNotContain("123456789012", publicDto.AccountReferenceMasked!);
    }
}
