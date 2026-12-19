using System.Globalization;
using System.IO;
using iTextSharp.text;
using iTextSharp.text.pdf;

namespace Hrms.Services.Implementation.Payroll;

public sealed record PayslipResolvedIdentityField(string Key, string Label, string Value);

public sealed record PayslipIdentity(
    string CompanyName,
    string CompanyAddress,
    string CompanyPhone,
    string Brand,
    string Footer,
    string EmployeeCode,
    string EmployeeName,
    string Designation,
    string Location,
    string Pan,
    string Uan,
    string Esi,
    DateOnly JoinDate,
    int Year,
    int Month,
    byte[]? Logo = null,
    IReadOnlyList<PayslipDetail>? Details = null,
    string? Locale = null,
    string CurrencyCode = "INR",
    string CountryCode = "IN",
    string DocumentTitle = PayslipAppearance.DefaultDocumentTitle,
    string? Department = null,
    string? PayDate = null,
    string? BankName = null,
    string? BankAccountMasked = null,
    IReadOnlyList<PayslipResolvedIdentityField>? IdentityFields = null,
    PayslipSectionFlags? Sections = null);

public sealed record PayslipPdfRequest(
    PayslipIdentity Identity,
    PayLineResult Pay,
    string? UserPassword,
    string LayoutStyle = PayslipLayoutStyles.Classic,
    string? PayslipNumber = null);

public static class PayslipLayoutStyles
{
    public const string Classic = "Classic";
    public const string ProfessionalBlackGold = "ProfessionalBlackGold";

    public static string Normalize(string? value) =>
        string.Equals(value?.Trim(), ProfessionalBlackGold, StringComparison.OrdinalIgnoreCase)
            ? ProfessionalBlackGold
            : Classic;
}

/// <summary>Routes to Classic or Professional Black &amp; Gold presentation templates.</summary>
public static class PayslipPdfBuilder
{
    public static byte[] Build(PayslipPdfRequest request) =>
        PayslipLayoutStyles.Normalize(request.LayoutStyle) == PayslipLayoutStyles.ProfessionalBlackGold
            ? AetramProfessionalPayslipPdf.Build(request)
            : AetramPayslipPdf.Build(request);
}

/// <summary>Configurable multi-country office salary slip: bordered grid, logo, dynamic identity rows, and section toggles.</summary>
public static class AetramPayslipPdf
{
    public static byte[] Build(PayslipPdfRequest request)
    {
        var pdf = Render(request);
        var password = string.IsNullOrWhiteSpace(request.UserPassword) ? null : request.UserPassword.Trim();
        return password is null ? pdf : PdfPassword.Protect(pdf, password);
    }

    static byte[] Render(PayslipPdfRequest request)
    {
        var id = request.Identity;
        var pay = request.Pay;
        var sections = id.Sections ?? new PayslipSectionFlags();
        var culture = ResolveCulture(id.Locale);
        var month = new DateOnly(id.Year, id.Month, 1).ToString("MMMM yyyy", culture);
        var titleTemplate = string.IsNullOrWhiteSpace(id.DocumentTitle)
            ? PayslipAppearance.DefaultDocumentTitle
            : id.DocumentTitle.Trim();
        var resolvedTitle = titleTemplate.Contains("{Month}", StringComparison.OrdinalIgnoreCase)
            ? titleTemplate.Replace("{Month}", month, StringComparison.OrdinalIgnoreCase)
            : $"{titleTemplate} - {month}";

        var regular = FontFactory.GetFont(FontFactory.HELVETICA, 8, Font.NORMAL, BaseColor.Black);
        var bold = FontFactory.GetFont(FontFactory.HELVETICA, 8, Font.BOLD, BaseColor.Black);
        var company = FontFactory.GetFont(FontFactory.HELVETICA, 9, Font.BOLD, BaseColor.Black);
        var title = FontFactory.GetFont(FontFactory.HELVETICA, 11, Font.BOLD, BaseColor.Black);
        var italic = FontFactory.GetFont(FontFactory.HELVETICA, 8, Font.ITALIC, BaseColor.Black);

        using var output = new MemoryStream();
        var document = new Document(PageSize.A4, 28, 28, 28, 28);
        PdfWriter.GetInstance(document, output);
        document.Open();

        var sheet = new PdfPTable(1) { WidthPercentage = 100 };
        sheet.AddCell(Nest(Header(id, company, regular)));
        sheet.AddCell(TextCell(resolvedTitle, title, Element.ALIGN_CENTER, 1, 6));
        sheet.AddCell(Nest(IdentityGrid(id, pay, sections, regular, bold)));
        sheet.AddCell(Nest(PayGrid(id, pay, sections, regular, bold, italic)));
        document.Add(sheet);
        document.Close();
        return output.ToArray();
    }

    static PdfPTable Header(PayslipIdentity id, Font company, Font regular)
    {
        var table = new PdfPTable(new float[] { 34, 66 }) { WidthPercentage = 100 };
        table.AddCell(LogoCell(id.Logo, HeadingName(id.Brand, id.CompanyName)));
        var text = new Phrase();
        text.Add(new Chunk(HeadingName(id.Brand, id.CompanyName) + "\n", company));
        foreach (var line in AddressLines(id.CompanyAddress))
            text.Add(new Chunk(line + "\n", regular));
        if (!string.IsNullOrWhiteSpace(id.CompanyPhone))
            text.Add(new Chunk("Ph : " + id.CompanyPhone.Trim() + "\n", regular));
        foreach (var detail in id.Details ?? [])
        {
            var line = string.IsNullOrWhiteSpace(detail.Value) ? detail.Label : $"{detail.Label} : {detail.Value}";
            text.Add(new Chunk(line + "\n", regular));
        }
        table.AddCell(new PdfPCell(text)
        {
            BorderWidth = 0.6f,
            BorderColor = BaseColor.Black,
            HorizontalAlignment = Element.ALIGN_LEFT,
            VerticalAlignment = Element.ALIGN_MIDDLE,
            Padding = 6
        });
        return table;
    }

    static PdfPCell LogoCell(byte[]? uploaded, string fallback)
    {
        if (uploaded is { Length: > 0 })
        {
            try
            {
                var image = Image.GetInstance(uploaded);
                image.ScaleToFit(150, 52);
                return new PdfPCell(image)
                {
                    BorderWidth = 0.6f,
                    BorderColor = BaseColor.Black,
                    HorizontalAlignment = Element.ALIGN_CENTER,
                    VerticalAlignment = Element.ALIGN_MIDDLE,
                    Padding = 8,
                    FixedHeight = 72
                };
            }
            catch (Exception)
            {
                // A bad upload falls back to the company name.
            }
        }
        return TextCell(fallback, FontFactory.GetFont(FontFactory.HELVETICA, 9, Font.BOLD, BaseColor.Black), Element.ALIGN_CENTER, 1, 16);
    }

    static PdfPTable IdentityGrid(
        PayslipIdentity id,
        PayLineResult pay,
        PayslipSectionFlags sections,
        Font regular,
        Font bold)
    {
        var culture = ResolveCulture(id.Locale);
        var earnings = Ordered(pay.Lines, "Earning");
        string SalaryLabel(int index) =>
            !sections.ShowMasterSalaryColumn
                ? ""
                : index == 0
                    ? "Master Salary"
                    : index - 1 < earnings.Count
                        ? earnings[index - 1].Name
                        : "";
        string SalaryAmount(int index) =>
            !sections.ShowMasterSalaryColumn
                ? ""
                : index == 0
                    ? Money(pay.MasterSalary)
                    : index - 1 < earnings.Count
                        ? Money(FullAmount(pay, earnings[index - 1].Code))
                        : "";

        var leftPairs = new List<(string Label, string Value)>
        {
            ("Employee Code", Display(id.EmployeeCode)),
            ("Employee Name", Display(id.EmployeeName)),
            ("Designation", Display(id.Designation)),
            ("Location", Display(id.Location))
        };
        if (!string.IsNullOrWhiteSpace(id.Department))
            leftPairs.Add(("Department", Display(id.Department)));

        var dynamicIds = id.IdentityFields is { Count: > 0 }
            ? id.IdentityFields
            :
            [
                new("PAN", "PAN Number", id.Pan),
                new("UAN", "UAN Number", id.Uan),
                new("ESI", "ESI Number", id.Esi)
            ];
        foreach (var field in dynamicIds)
            leftPairs.Add((field.Label, Display(field.Value)));

        if (sections.ShowBankDetails && (!string.IsNullOrWhiteSpace(id.BankName) || !string.IsNullOrWhiteSpace(id.BankAccountMasked)))
        {
            var bankDisplay = string.Join(" · ", new[] { id.BankName, id.BankAccountMasked }.Where(s => !string.IsNullOrWhiteSpace(s)));
            if (!dynamicIds.Any(f => f.Key.Equals("BANK", StringComparison.OrdinalIgnoreCase)))
                leftPairs.Add(("Bank / Account", Display(bankDisplay)));
        }

        var middlePairs = new List<(string Label, string Value)>
        {
            ("Date of Joining", id.JoinDate.ToString("d", culture))
        };
        if (!string.IsNullOrWhiteSpace(id.PayDate))
            middlePairs.Add(("Pay Date", id.PayDate!));

        if (sections.ShowAttendanceBlock)
        {
            middlePairs.Add(("Total Working Days", Days(pay.Attendance.WorkingDays)));
            middlePairs.Add(("No.of Days Worked", Days(pay.Attendance.DaysWorked)));
            middlePairs.Add(("No.of Days Leave", Days(pay.Attendance.LeaveDays)));
            middlePairs.Add(("No.of Days Late", Days(pay.Attendance.LateDays)));
            middlePairs.Add(("No.of Paid Leave", Days(pay.Attendance.PaidLeaveDays)));
        }
        if (sections.ShowLopRow)
        {
            var lopDays = pay.Attendance.ExplicitLopDays > 0
                ? pay.Attendance.ExplicitLopDays
                : Math.Max(
                    0,
                    pay.Attendance.WorkingDays - Math.Min(
                        pay.Attendance.WorkingDays,
                        pay.Attendance.DaysWorked + pay.Attendance.PaidLeaveDays + pay.Attendance.OtherApprovedPaidDays));
            middlePairs.Add(("LOP Days", Days(lopDays)));
            middlePairs.Add(("LOP Deduction", Money(pay.LopDeductionAmount)));
        }

        var rowCount = Math.Max(leftPairs.Count, middlePairs.Count);
        if (sections.ShowMasterSalaryColumn)
            rowCount = Math.Max(rowCount, Math.Min(7, earnings.Count + 1));

        var table = sections.ShowMasterSalaryColumn
            ? new PdfPTable(new float[] { 16, 20, 18, 12, 18, 16 }) { WidthPercentage = 100 }
            : new PdfPTable(new float[] { 22, 28, 25, 25 }) { WidthPercentage = 100 };

        for (var index = 0; index < rowCount; index++)
        {
            var left = index < leftPairs.Count ? leftPairs[index] : ("", "");
            var mid = index < middlePairs.Count ? middlePairs[index] : ("", "");
            table.AddCell(TextCell(left.Item1, bold));
            table.AddCell(TextCell(left.Item2, regular));
            table.AddCell(TextCell(mid.Item1, bold));
            table.AddCell(TextCell(mid.Item2, regular, Element.ALIGN_CENTER));
            if (sections.ShowMasterSalaryColumn)
            {
                table.AddCell(TextCell(SalaryLabel(index), bold));
                table.AddCell(TextCell(SalaryAmount(index), regular, Element.ALIGN_RIGHT));
            }
        }
        return table;
    }

    static PdfPTable PayGrid(
        PayslipIdentity id,
        PayLineResult pay,
        PayslipSectionFlags sections,
        Font regular,
        Font bold,
        Font italic)
    {
        var currency = string.IsNullOrWhiteSpace(id.CurrencyCode) ? "INR" : id.CurrencyCode.Trim().ToUpperInvariant();
        var amountHeader = $"AMOUNT ({currency})";
        var earnings = Ordered(pay.Lines, "Earning");
        var deductions = Ordered(pay.Lines, "Deduction");
        var count = Math.Max(earnings.Count, deductions.Count);
        var table = new PdfPTable(new float[] { 32, 18, 32, 18 }) { WidthPercentage = 100 };
        table.AddCell(TextCell("EARNINGS", bold, Element.ALIGN_CENTER, 2, 5));
        table.AddCell(TextCell("DEDUCTIONS", bold, Element.ALIGN_CENTER, 2, 5));
        foreach (var heading in new[] { "PARTICULARS", amountHeader, "PARTICULARS", amountHeader })
            table.AddCell(TextCell(heading, bold, Element.ALIGN_CENTER));
        for (var index = 0; index < count; index++)
        {
            var earning = index < earnings.Count ? earnings[index] : null;
            var deduction = index < deductions.Count ? deductions[index] : null;
            table.AddCell(TextCell(earning?.Name ?? "", regular));
            table.AddCell(TextCell(earning is null ? "" : Money(earning.Amount), regular, Element.ALIGN_RIGHT));
            table.AddCell(TextCell(deduction?.Name ?? "", regular));
            table.AddCell(TextCell(deduction is null ? "" : Money(deduction.Amount), regular, Element.ALIGN_RIGHT));
        }
        table.AddCell(TextCell("Total Earnings", bold));
        table.AddCell(TextCell(Money(pay.GrossEarnings), bold, Element.ALIGN_RIGHT));
        table.AddCell(TextCell("Total Deductions", bold));
        table.AddCell(TextCell(Money(pay.TotalDeductions), bold, Element.ALIGN_RIGHT));
        table.AddCell(TextCell($"Net Pay ({currency})", bold));
        table.AddCell(TextCell(Money(pay.NetPay), bold, Element.ALIGN_RIGHT));
        table.AddCell(TextCell("", regular));
        table.AddCell(TextCell("", regular));

        if (sections.ShowAmountInWords)
        {
            var words = PayslipAppearance.FormatAmountInWords(pay.NetPay, id.CurrencyCode, id.CountryCode);
            table.AddCell(TextCell($"Amount in Words: {words}", regular, Element.ALIGN_LEFT, 4, 4));
        }

        var employer = (pay.EmployerLines ?? []).OrderBy(row => row.DisplayOrder).ThenBy(row => row.Code).ToList();
        if (sections.ShowEmployerContributions && employer.Count > 0)
        {
            table.AddCell(TextCell("EMPLOYER CONTRIBUTIONS (not deducted from net pay)", bold, Element.ALIGN_LEFT, 4, 5));
            foreach (var row in employer)
            {
                table.AddCell(TextCell(row.Name, regular, Element.ALIGN_LEFT, 3));
                table.AddCell(TextCell(Money(row.Amount), regular, Element.ALIGN_RIGHT));
            }
        }
        if (sections.ShowRuleVersions && pay.RuleVersions is { Count: > 0 })
        {
            table.AddCell(TextCell("Rule versions: " + string.Join(", ", pay.RuleVersions), italic, Element.ALIGN_LEFT, 4, 4));
        }
        if (sections.ShowSignatureBlock)
        {
            table.AddCell(TextCell("Employee Signature", regular, Element.ALIGN_LEFT, 2, 14));
            table.AddCell(TextCell("Authorized Signatory", regular, Element.ALIGN_RIGHT, 2, 14));
        }

        table.AddCell(TextCell(
            string.IsNullOrWhiteSpace(id.Footer) ? PayslipAppearance.DefaultFooter : id.Footer.Trim(),
            italic,
            Element.ALIGN_CENTER,
            4,
            5));
        return table;
    }

    static PdfPCell Nest(PdfPTable inner) => new(inner) { Padding = 0, Border = Rectangle.NO_BORDER };

    static PdfPCell TextCell(string text, Font font, int align = Element.ALIGN_LEFT, int colspan = 1, float padding = 3) =>
        new(new Phrase(text ?? "", font))
        {
            Colspan = colspan,
            HorizontalAlignment = align,
            VerticalAlignment = Element.ALIGN_MIDDLE,
            Padding = padding,
            BorderWidth = 0.6f,
            BorderColor = BaseColor.Black
        };

    public static IReadOnlyList<PayComponentResult> Ordered(IReadOnlyList<PayComponentResult> lines, string type) =>
        lines.Where(row => row.ComponentType.Equals(type, StringComparison.OrdinalIgnoreCase))
            .OrderBy(row => row.DisplayOrder)
            .ThenBy(row => row.Code, StringComparer.OrdinalIgnoreCase)
            .Select(row => row with { Name = string.IsNullOrWhiteSpace(row.Name) ? row.Code : row.Name.Trim() })
            .ToList();

    static decimal FullAmount(PayLineResult pay, string code)
    {
        var line = pay.Lines.FirstOrDefault(row => row.Code.Equals(code, StringComparison.OrdinalIgnoreCase));
        if (line is null) return 0;
        var payable = Math.Min(pay.Attendance.WorkingDays, pay.Attendance.DaysWorked + pay.Attendance.PaidLeaveDays);
        var factor = pay.Attendance.WorkingDays <= 0 ? 1m : payable / pay.Attendance.WorkingDays;
        if (factor <= 0) return line.Amount;
        return Math.Round(line.Amount / factor, 2, MidpointRounding.AwayFromZero);
    }

    static string HeadingName(string brand, string company)
    {
        if (string.IsNullOrWhiteSpace(brand) || brand.Equals("PAYSLIP", StringComparison.OrdinalIgnoreCase))
            return string.IsNullOrWhiteSpace(company) ? "Company" : company.Trim();
        if (!brand.Contains(' ') && company.StartsWith(brand, StringComparison.OrdinalIgnoreCase))
            return company.Trim();
        return brand.Trim();
    }

    static IEnumerable<string> AddressLines(string address)
    {
        if (string.IsNullOrWhiteSpace(address)) yield break;
        foreach (var line in address.Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = line.Trim();
            if (trimmed.Length > 0) yield return trimmed;
        }
    }

    static string Money(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    static string Days(decimal value) => value % 1 == 0
        ? ((int)value).ToString(CultureInfo.InvariantCulture)
        : value.ToString("0.#", CultureInfo.InvariantCulture);

    static string Display(string? value) => string.IsNullOrWhiteSpace(value) ? "" : value.Trim();

    static CultureInfo ResolveCulture(string? locale)
    {
        if (string.IsNullOrWhiteSpace(locale)) return CultureInfo.InvariantCulture;
        try { return CultureInfo.GetCultureInfo(locale.Trim()); }
        catch (CultureNotFoundException) { return CultureInfo.InvariantCulture; }
    }
}
