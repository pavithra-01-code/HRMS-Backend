using Hrms.Services.Implementation.Payroll;
using Xunit;

namespace Hrms.Payroll.Tests;

public class AetramPayslipPdfTests
{
    [Fact]
    public void Uses_stored_component_names_and_skips_missing_rows()
    {
        var lines = new List<PayComponentResult>
        {
            new("HRA", "House Rent Allowance", "Earning", 505, 2),
            new("BASIC", "Basic Salary", "Earning", 14200, 1),
            new("BONUS", "Statutory Bonus", "Earning", 1183, 3),
            new("PF", "Provident Fund", "Deduction", 1800, 6)
        };

        var earnings = AetramPayslipPdf.Ordered(lines, "Earning");
        var deductions = AetramPayslipPdf.Ordered(lines, "Deduction");

        Assert.Equal(["Basic Salary", "House Rent Allowance", "Statutory Bonus"], earnings.Select(row => row.Name).ToArray());
        Assert.Equal(["Provident Fund"], deductions.Select(row => row.Name).ToArray());
    }

    [Fact]
    public void Round_trips_extra_payslip_details()
    {
        var look = new PayslipLook(
            "Acme Pvt Ltd",
            "Line 1",
            "999",
            "Thanks",
            null,
            [new PayslipDetail("CIN", "U123")],
            "AE",
            "AED",
            "en-AE",
            "WPS Salary Slip for {Month}",
            [new PayslipIdentityField("NATIONAL_ID", "Emirates ID", true)],
            new PayslipSectionFlags(ShowMasterSalaryColumn: false));
        var parsed = PayslipAppearance.Parse(PayslipAppearance.Serialize(look), "Ignored", "", "");
        Assert.Equal("Acme Pvt Ltd", parsed.Brand);
        Assert.Equal("CIN", Assert.Single(parsed.Details!).Label);
        Assert.Equal("U123", parsed.Details![0].Value);
        Assert.Equal("AE", parsed.CountryCode);
        Assert.Equal("AED", parsed.CurrencyCode);
        Assert.Equal("en-AE", parsed.Locale);
        Assert.Equal("WPS Salary Slip for {Month}", parsed.DocumentTitle);
        Assert.Equal("Emirates ID", Assert.Single(parsed.IdentityFields!).Label);
        Assert.False(parsed.Sections!.ShowMasterSalaryColumn);
    }

    [Fact]
    public void Formats_amount_in_words_for_india_and_international_currencies()
    {
        Assert.Equal("Indian Rupee One Lakh Fifty Thousand Only", PayslipAppearance.FormatAmountInWords(150000m, "INR", "IN"));
        Assert.Equal("UAE Dirham Eighteen Thousand Five Hundred and Fifty Fils Only", PayslipAppearance.FormatAmountInWords(18500.50m, "AED", "AE"));
        Assert.Equal("US Dollar One HundredFifty Thousand Only".Replace("HundredFifty", "Hundred Fifty"), PayslipAppearance.FormatAmountInWords(150000m, "USD", "US"));
    }

    [Fact]
    public void Builds_a_pdf_for_the_company_grid()
    {
        var lines = new List<PayComponentResult>
        {
            new("BASIC", "Basic Salary", "Earning", 14200, 1),
            new("HRA", "HRA", "Earning", 505, 2),
            new("BONUS", "Statutory Bonus", "Earning", 1183, 3),
            new("SPECIAL", "Special Allowance", "Earning", 0, 4),
            new("OTHER_EARN", "Other Allowance", "Earning", 0, 5),
            new("PF", "Provident Fund", "Deduction", 1800, 6),
            new("ESI", "ESI", "Deduction", 120, 7),
            new("PT", "Professional Tax", "Deduction", 208, 8),
            new("VPF", "VPF", "Deduction", 0, 9),
            new("TDS", "TDS", "Deduction", 0, 10),
            new("OTHER_DED", "Other Deductions", "Deduction", 0, 11)
        };
        var pay = new PayLineResult(15888, new AttendanceInput(31, 31, 1, 0, 1, 0), lines, 15888, 2128, 13760);
        var identity = new PayslipIdentity(
            "Aetram Infotech Pvt Ltd",
            "Awfis Aristo, Guindy, Chennai",
            "+91 8680000846, 7448888451",
            "Aetram Infotech Pvt Ltd",
            "*This is auto Generated Payslip, No Signature is required",
            "SAMPLE",
            "Sample Employee",
            "Junior Software Engineer",
            "Chennai",
            "",
            "",
            "",
            new DateOnly(2026, 7, 20),
            2026,
            8);
        var pdf = AetramPayslipPdf.Build(new PayslipPdfRequest(identity, pay, null));
        Assert.True(pdf.Length > 1000);
        Assert.Equal((byte)'%', pdf[0]);
        Assert.Equal((byte)'P', pdf[1]);
        Assert.Equal((byte)'D', pdf[2]);
        Assert.Equal((byte)'F', pdf[3]);
    }

    [Fact]
    public void Builds_professional_black_and_gold_pdf()
    {
        var lines = new List<PayComponentResult>
        {
            new("BASIC", "Basic Salary", "Earning", 14200, 1),
            new("HRA", "House Rent Allowance (HRA)", "Earning", 505, 2),
            new("BONUS", "Statutory Bonus", "Earning", 1183, 3),
            new("PF", "Provident Fund (PF)", "Deduction", 1846, 6),
            new("ESI", "Employee State Insurance (ESI)", "Deduction", 120, 7),
            new("PT", "Professional Tax", "Deduction", 208, 8),
        };
        var employer = new List<PayComponentResult>
        {
            new("EPF_ER", "Employer Provident Fund", "Employer", 1846, 1),
            new("ESI_ER", "Employer ESI", "Employer", 473, 2),
        };
        var attendance = new AttendanceInput(31, 29, 2, 0, 1, 0, UnpaidDays: 1, ExplicitLopDays: 1);
        var pay = new PayLineResult(15888, attendance, lines, 15888, 2174, 13714, employer);
        var identity = new PayslipIdentity(
            "AETRAM INFOTECH PVT LTD",
            "Awfis Aristo, Guindy, Chennai – 600032",
            "+91 8680000846 | hr@aetram.com",
            "AETRAM",
            "This is a computer-generated payslip and does not require a signature.",
            "ATM-IT083",
            "Pavithra T",
            "Junior Software Engineer",
            "Chennai",
            "IGUPP8228R",
            "102260419461",
            "5138728916",
            new DateOnly(2026, 7, 20),
            2026,
            8,
            Department: "IT – GENERAL",
            PayDate: "05 Aug 2026",
            BankName: "HDFC Bank",
            BankAccountMasked: "**** 4821",
            Sections: new PayslipSectionFlags());
        var pdf = PayslipPdfBuilder.Build(new PayslipPdfRequest(
            identity,
            pay,
            null,
            PayslipLayoutStyles.ProfessionalBlackGold,
            "PS-2026-08-001"));
        Assert.True(pdf.Length > 1000);
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));
    }
}
