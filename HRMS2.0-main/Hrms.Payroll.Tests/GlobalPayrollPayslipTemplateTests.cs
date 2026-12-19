using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll;
using Xunit;

namespace Hrms.Payroll.Tests;

public class GlobalPayrollPayslipTemplateTests
{
    [Fact]
    public void Default_layout_validates()
    {
        var layout = GlobalPayrollPayslipTemplateDefaults.Create();
        var errors = GlobalPayrollPayslipTemplateLayoutSerializer.Validate(layout);
        Assert.Empty(errors);
        Assert.True(layout.Sections.Count >= 5);
        Assert.Contains(layout.Sections, s => s.Type == "Earnings");
        Assert.Contains(layout.Sections, s => s.Type == "Summary");
    }

    [Fact]
    public void Layout_roundtrip_preserves_sections()
    {
        var layout = GlobalPayrollPayslipTemplateDefaults.Create();
        var json = GlobalPayrollPayslipTemplateLayoutSerializer.Serialize(layout);
        var parsed = GlobalPayrollPayslipTemplateLayoutSerializer.ParseOrDefault(json);
        Assert.Equal(layout.Sections.Count, parsed.Sections.Count);
        Assert.Equal("A4", parsed.PageSize);
        Assert.All(parsed.Sections, s => Assert.False(string.IsNullOrWhiteSpace(s.Id)));
    }

    [Fact]
    public void Layout_rejects_unknown_section_type()
    {
        var layout = GlobalPayrollPayslipTemplateDefaults.Create();
        layout.Sections[0].Type = "NotARealType";
        var errors = GlobalPayrollPayslipTemplateLayoutSerializer.Validate(layout);
        Assert.Contains(errors, e => e.Contains("section type", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Layout_rejects_empty_binding()
    {
        var layout = GlobalPayrollPayslipTemplateDefaults.Create();
        layout.Sections[0].Fields[0].BindingKey = " ";
        var errors = GlobalPayrollPayslipTemplateLayoutSerializer.Validate(layout);
        Assert.Contains(errors, e => e.Contains("binding key", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Synthetic_values_include_core_totals()
    {
        var bindings = new List<GlobalPayrollPayslipFieldBindingDto>
        {
            new("PayrollTotals.NetPay", "PayrollTotals", "Net Pay", "Currency", false, false, null, true),
            new("CountrySpecificFields.in.pan", "CountrySpecificFields", "PAN", "Text", true, true, null, false),
        };
        var values = GlobalPayrollPayslipFieldRegistry.BuildSyntheticValues("WithOvertime", "AED", bindings);
        Assert.True(values.ContainsKey("PayrollTotals.NetPay"));
        Assert.Equal("8", values["AttendanceSnapshot.OvertimeHours"]);
        Assert.Equal("••••••••", values["CountrySpecificFields.in.pan"]);
        Assert.Contains("synthetic", values["Company.FooterNote"], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void RenderPdf_produces_bytes()
    {
        var layout = GlobalPayrollPayslipTemplateDefaults.Create();
        var service = new GlobalPayrollPayslipTemplateService(null!, null!, null!);
        var bytes = service.RenderPdf(
            layout,
            new Dictionary<string, string> { ["Employee.Name"] = "Sample" },
            "AED",
            "Unit Test");
        Assert.NotNull(bytes);
        Assert.True(bytes.Length > 100);
        Assert.Equal(0x25, bytes[0]); // %PDF
    }
}
