using System.Globalization;
using System.IO;
using iTextSharp.text;
using iTextSharp.text.pdf;

namespace Hrms.Services.Implementation.Payroll;

/// <summary>
/// Professional Black &amp; Gold A4 payslip aligned to aetram_professional_header_payslip.pdf.
/// Presentation only — same PayslipPdfRequest / PayLineResult as Classic.
/// </summary>
public static class AetramProfessionalPayslipPdf
{
    static readonly BaseColor Ink = new(20, 20, 20);
    static readonly BaseColor Gold = new(196, 154, 58);
    static readonly BaseColor GoldSoft = new(246, 237, 214);
    static readonly BaseColor Muted = new(95, 95, 95);
    static readonly BaseColor Line = new(205, 205, 205);
    static readonly BaseColor Panel = new(250, 250, 250);
    static readonly BaseColor White = BaseColor.White;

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
        var monthLong = new DateOnly(id.Year, id.Month, 1).ToString("MMMM yyyy", culture);
        var monthUpper = monthLong.ToUpperInvariant();
        var brand = string.IsNullOrWhiteSpace(id.Brand) ? FirstWord(id.CompanyName) : id.Brand.Trim();
        var currency = string.IsNullOrWhiteSpace(id.CurrencyCode) ? "INR" : id.CurrencyCode.Trim().ToUpperInvariant();

        var titleFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 20, Ink);
        var companyFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 11, Ink);
        var sectionFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 9, Ink);
        var labelFont = FontFactory.GetFont(FontFactory.HELVETICA, 7, Muted);
        var valueFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 9, Ink);
        var bodyFont = FontFactory.GetFont(FontFactory.HELVETICA, 8, Ink);
        var smallFont = FontFactory.GetFont(FontFactory.HELVETICA, 7, Muted);
        var goldFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 9, Gold);
        var netFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 16, Ink);
        var whiteBold = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 8, White);

        using var output = new MemoryStream();
        var document = new Document(PageSize.A4, 30, 30, 26, 26);
        PdfWriter.GetInstance(document, output);
        document.Open();

        // 1) Top strip
        var top = new PdfPTable(2) { WidthPercentage = 100 };
        top.SetWidths([62f, 38f]);
        top.AddCell(Text(brand.ToUpperInvariant() + "  |  Confidential payroll document", smallFont, Element.ALIGN_LEFT));
        top.AddCell(Text(monthLong, smallFont, Element.ALIGN_RIGHT));
        document.Add(top);
        document.Add(GoldRule(2.2f));

        // 2) Company + PAYSLIP header (logo only when real image exists — no fallback brand tile)
        var header = new PdfPTable(2) { WidthPercentage = 100, SpacingBefore = 10, SpacingAfter = 4 };
        header.SetWidths([64f, 36f]);

        var companyText = new Phrase();
        companyText.Add(new Chunk((id.CompanyName ?? "").Trim() + "\n", companyFont));
        foreach (var line in AddressLines(id.CompanyAddress))
            companyText.Add(new Chunk(line + "\n", smallFont));
        if (!string.IsNullOrWhiteSpace(id.CompanyPhone))
            companyText.Add(new Chunk(id.CompanyPhone.Trim() + "\n", smallFont));

        PdfPCell companyCell;
        if (TryCreateLogo(id.Logo, out var logoImage))
        {
            var companyBlock = new PdfPTable(new float[] { 14f, 86f }) { WidthPercentage = 100 };
            companyBlock.AddCell(new PdfPCell(logoImage)
            {
                Border = Rectangle.NO_BORDER,
                HorizontalAlignment = Element.ALIGN_LEFT,
                VerticalAlignment = Element.ALIGN_MIDDLE,
                Padding = 0,
                PaddingRight = 8
            });
            companyBlock.AddCell(new PdfPCell(companyText)
            {
                Border = Rectangle.NO_BORDER,
                Padding = 0,
                VerticalAlignment = Element.ALIGN_MIDDLE
            });
            companyCell = new PdfPCell(companyBlock) { Border = Rectangle.NO_BORDER, Padding = 0 };
        }
        else
        {
            companyCell = new PdfPCell(companyText)
            {
                Border = Rectangle.NO_BORDER,
                Padding = 0,
                VerticalAlignment = Element.ALIGN_MIDDLE
            };
        }

        header.AddCell(companyCell);

        var right = new PdfPTable(1) { WidthPercentage = 100 };
        right.AddCell(new PdfPCell(new Phrase("PAYSLIP", titleFont))
        {
            BackgroundColor = GoldSoft,
            BorderColor = Gold,
            BorderWidth = 1.1f,
            HorizontalAlignment = Element.ALIGN_CENTER,
            PaddingTop = 8,
            PaddingBottom = 8
        });
        right.AddCell(Text(monthUpper, goldFont, Element.ALIGN_RIGHT, 3));
        if (!string.IsNullOrWhiteSpace(id.PayDate))
            right.AddCell(Text("Pay Date " + id.PayDate, smallFont, Element.ALIGN_RIGHT, 1));
        if (!string.IsNullOrWhiteSpace(request.PayslipNumber))
            right.AddCell(Text("Payslip No. " + request.PayslipNumber, smallFont, Element.ALIGN_RIGHT, 1));
        header.AddCell(new PdfPCell(right) { Border = Rectangle.NO_BORDER, Padding = 0, PaddingLeft = 10 });
        document.Add(header);

        // 3) Employee details
        document.Add(SectionTitle("EMPLOYEE DETAILS", sectionFont));
        var bank = FormatBank(id.BankName, id.BankAccountMasked);
        var employeePairs = new List<(string, string)>
        {
            ("EMPLOYEE NAME", Display(id.EmployeeName)),
            ("EMPLOYEE CODE", Display(id.EmployeeCode)),
            ("DESIGNATION", Display(id.Designation)),
            ("DEPARTMENT", Display(id.Department)),
            ("DATE OF JOINING", id.JoinDate == default ? "—" : id.JoinDate.ToString("dd MMM yyyy", culture)),
            ("LOCATION", Display(id.Location)),
            ("PAN NUMBER", FirstIdentity(id, "PAN", id.Pan)),
            ("UAN NUMBER", FirstIdentity(id, "UAN", id.Uan)),
            ("ESI NUMBER", FirstIdentity(id, "ESI", id.Esi)),
            ("BANK / ACCOUNT", bank),
        };
        document.Add(KeyValueGrid(employeePairs, 3, labelFont, valueFont));

        // 4) Attendance
        if (sections.ShowAttendanceBlock)
        {
            document.Add(SectionTitle("ATTENDANCE SUMMARY", sectionFont));
            var att = pay.Attendance;
            var lop = att.ExplicitLopDays > 0
                ? att.ExplicitLopDays
                : Math.Max(0, att.WorkingDays - Math.Min(att.WorkingDays, att.DaysWorked + att.PaidLeaveDays + att.OtherApprovedPaidDays));
            var payable = Math.Min(att.WorkingDays, att.DaysWorked + att.PaidLeaveDays + att.OtherApprovedPaidDays);
            var unpaid = att.UnpaidDays > 0 ? att.UnpaidDays : Math.Max(0, att.LeaveDays - att.PaidLeaveDays);
            var attendancePairs = new List<(string, string)>
            {
                ("Working Days", Days(att.WorkingDays)),
                ("Days Worked", Days(att.DaysWorked)),
                ("Days Leave", Days(att.LeaveDays)),
                ("Paid Leave", Days(att.PaidLeaveDays)),
                ("Unpaid Leave", Days(unpaid)),
                ("LOP Days", Days(lop)),
                ("Payable Days", Days(payable)),
                ("Night Shift", Days(att.NightShiftDays)),
            };
            document.Add(KeyValueGrid(attendancePairs, 4, labelFont, valueFont));
        }

        // 5) Pay components
        document.Add(SectionTitle("PAY COMPONENTS", sectionFont));
        var earnings = AetramPayslipPdf.Ordered(pay.Lines, "Earning");
        var deductions = AetramPayslipPdf.Ordered(pay.Lines, "Deduction");
        document.Add(PayComponentsTable(earnings, deductions, pay, currency, whiteBold, bodyFont, valueFont));

        // 6) Gross / deductions / employer strip
        var employerTotal = (pay.EmployerLines ?? []).Sum(row => row.Amount);
        var strip = new PdfPTable(3) { WidthPercentage = 100, SpacingBefore = 8, SpacingAfter = 6 };
        strip.SetWidths([34f, 33f, 33f]);
        strip.AddCell(MetricCard("GROSS EARNINGS", $"{currency} {Money(pay.GrossEarnings)}", labelFont, valueFont));
        strip.AddCell(MetricCard("EMPLOYEE DEDUCTIONS", $"{currency} {Money(pay.TotalDeductions)}", labelFont, valueFont));
        strip.AddCell(MetricCard("EMPLOYER CONTRIBUTIONS", $"{currency} {Money(employerTotal)}", labelFont, valueFont));
        document.Add(strip);

        // 7) Net payable
        var net = new PdfPTable(2) { WidthPercentage = 100, SpacingBefore = 4, SpacingAfter = 8 };
        net.SetWidths([40f, 60f]);
        net.AddCell(new PdfPCell(new Phrase("NET PAYABLE", goldFont))
        {
            BackgroundColor = GoldSoft,
            BorderColor = Gold,
            BorderWidth = 1.2f,
            Padding = 10,
            VerticalAlignment = Element.ALIGN_MIDDLE
        });
        net.AddCell(new PdfPCell(new Phrase($"{currency} {Money(pay.NetPay)}", netFont))
        {
            BackgroundColor = GoldSoft,
            BorderColor = Gold,
            BorderWidth = 1.2f,
            Padding = 10,
            HorizontalAlignment = Element.ALIGN_RIGHT,
            VerticalAlignment = Element.ALIGN_MIDDLE
        });
        document.Add(net);

        // 8) Salary structure + master CTC + words
        var bottom = new PdfPTable(2) { WidthPercentage = 100, SpacingAfter = 6 };
        bottom.SetWidths([50f, 50f]);
        var structureLabel = !string.IsNullOrWhiteSpace(id.Department) ? id.Department!.Trim() : Display(id.Designation);
        bottom.AddCell(MetricCard("SALARY STRUCTURE", structureLabel, labelFont, valueFont));
        bottom.AddCell(MetricCard("MASTER SALARY (CTC)", $"{currency} {Money(pay.MasterSalary)}", labelFont, valueFont));
        document.Add(bottom);

        if (sections.ShowAmountInWords)
        {
            var words = PayslipAppearance.FormatAmountInWords(pay.NetPay, id.CurrencyCode, id.CountryCode);
            var wordsTable = new PdfPTable(1) { WidthPercentage = 100, SpacingAfter = 8 };
            wordsTable.AddCell(MetricCard("NET PAY IN WORDS", words, labelFont, valueFont));
            document.Add(wordsTable);
        }

        var footer = string.IsNullOrWhiteSpace(id.Footer)
            ? "This is a computer-generated payslip and does not require a signature."
            : id.Footer.Trim();
        document.Add(new Paragraph(footer, smallFont) { Alignment = Element.ALIGN_CENTER, SpacingBefore = 4 });

        document.Close();
        return output.ToArray();
    }

    static PdfPTable PayComponentsTable(
        IReadOnlyList<PayComponentResult> earnings,
        IReadOnlyList<PayComponentResult> deductions,
        PayLineResult pay,
        string currency,
        Font whiteBold,
        Font body,
        Font value)
    {
        var table = new PdfPTable(4) { WidthPercentage = 100 };
        table.SetWidths([32f, 18f, 32f, 18f]);
        table.AddCell(DarkHeader("EARNINGS", whiteBold));
        table.AddCell(DarkHeader($"AMOUNT ({currency})", whiteBold));
        table.AddCell(DarkHeader("DEDUCTIONS", whiteBold));
        table.AddCell(DarkHeader($"AMOUNT ({currency})", whiteBold));

        var rows = Math.Max(Math.Max(earnings.Count, deductions.Count), 1);
        for (var i = 0; i < rows; i++)
        {
            var e = i < earnings.Count ? earnings[i] : null;
            var d = i < deductions.Count ? deductions[i] : null;
            table.AddCell(Body(e?.Name ?? "", body, Element.ALIGN_LEFT));
            table.AddCell(Body(e is null ? "" : Money(e.Amount), body, Element.ALIGN_RIGHT));
            table.AddCell(Body(d?.Name ?? "", body, Element.ALIGN_LEFT));
            table.AddCell(Body(d is null ? "" : Money(d.Amount), body, Element.ALIGN_RIGHT));
        }

        table.AddCell(Total("TOTAL EARNINGS", value, Element.ALIGN_LEFT));
        table.AddCell(Total(Money(pay.GrossEarnings), value, Element.ALIGN_RIGHT));
        table.AddCell(Total("TOTAL DEDUCTIONS", value, Element.ALIGN_LEFT));
        table.AddCell(Total(Money(pay.TotalDeductions), value, Element.ALIGN_RIGHT));
        return table;
    }

    static PdfPTable KeyValueGrid(IReadOnlyList<(string Label, string Value)> pairs, int columns, Font label, Font value)
    {
        columns = Math.Max(1, columns);
        var table = new PdfPTable(columns) { WidthPercentage = 100, SpacingAfter = 4 };
        foreach (var pair in pairs)
        {
            var inner = new PdfPTable(1);
            inner.AddCell(Text(pair.Label, label, Element.ALIGN_LEFT, 1));
            inner.AddCell(Text(pair.Value, value, Element.ALIGN_LEFT, 1));
            table.AddCell(new PdfPCell(inner)
            {
                BorderColor = Line,
                BorderWidth = 0.5f,
                BackgroundColor = Panel,
                Padding = 5
            });
        }

        var rem = pairs.Count % columns;
        if (rem != 0)
        {
            for (var i = 0; i < columns - rem; i++)
                table.AddCell(new PdfPCell(new Phrase("")) { Border = Rectangle.NO_BORDER });
        }

        return table;
    }

    static PdfPCell MetricCard(string title, string amount, Font label, Font value)
    {
        var inner = new PdfPTable(1);
        inner.AddCell(Text(title, label, Element.ALIGN_LEFT, 1));
        inner.AddCell(Text(amount, value, Element.ALIGN_LEFT, 2));
        return new PdfPCell(inner)
        {
            BorderColor = Line,
            BorderWidth = 0.6f,
            BackgroundColor = Panel,
            Padding = 7
        };
    }

    static bool TryCreateLogo(byte[]? logo, out Image image)
    {
        image = null!;
        if (logo is not { Length: > 0 }) return false;
        try
        {
            image = Image.GetInstance(logo);
            image.ScaleToFit(40f, 40f);
            return true;
        }
        catch
        {
            return false;
        }
    }

    static Paragraph SectionTitle(string text, Font font) =>
        new(text, font) { SpacingBefore = 8, SpacingAfter = 3 };

    static PdfPTable GoldRule(float width)
    {
        var table = new PdfPTable(1) { WidthPercentage = 100, SpacingBefore = 2, SpacingAfter = 2 };
        table.AddCell(new PdfPCell(new Phrase(" "))
        {
            Border = Rectangle.BOTTOM_BORDER,
            BorderColor = Gold,
            BorderWidthBottom = width,
            FixedHeight = 3f
        });
        return table;
    }

    static PdfPCell DarkHeader(string text, Font font) =>
        new(new Phrase(text, font))
        {
            BackgroundColor = Ink,
            BorderColor = Ink,
            HorizontalAlignment = Element.ALIGN_CENTER,
            Padding = 5
        };

    static PdfPCell Body(string text, Font font, int align) =>
        new(new Phrase(text ?? "", font))
        {
            BorderColor = Line,
            BorderWidth = 0.45f,
            HorizontalAlignment = align,
            Padding = 4
        };

    static PdfPCell Total(string text, Font font, int align) =>
        new(new Phrase(text ?? "", font))
        {
            BackgroundColor = GoldSoft,
            BorderColor = Gold,
            BorderWidth = 0.8f,
            HorizontalAlignment = align,
            Padding = 5
        };

    static PdfPCell Text(string text, Font font, int align, float padding = 2) =>
        new(new Phrase(text ?? "", font))
        {
            Border = Rectangle.NO_BORDER,
            HorizontalAlignment = align,
            Padding = padding
        };

    static string FormatBank(string? bankName, string? masked)
    {
        if (string.IsNullOrWhiteSpace(bankName) && string.IsNullOrWhiteSpace(masked))
            return "—";
        if (string.IsNullOrWhiteSpace(bankName))
            return masked!.Trim();
        if (string.IsNullOrWhiteSpace(masked))
            return bankName.Trim();
        return $"{bankName.Trim()} – {masked.Trim()}";
    }

    static string FirstIdentity(PayslipIdentity id, string key, string fallback)
    {
        var match = (id.IdentityFields ?? [])
            .FirstOrDefault(field => field.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (match is not null && !string.IsNullOrWhiteSpace(match.Value) && match.Value != "—")
            return match.Value.Trim();
        return Display(fallback);
    }

    static IEnumerable<string> AddressLines(string address)
    {
        if (string.IsNullOrWhiteSpace(address)) yield break;
        var normalized = address.Replace("\r", "").Trim();
        if (normalized.Contains('\n'))
        {
            foreach (var line in normalized.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var trimmed = line.Trim();
                if (trimmed.Length > 0) yield return trimmed;
            }
            yield break;
        }

        var parts = normalized.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length <= 1)
        {
            yield return normalized;
            yield break;
        }

        for (var i = 0; i < parts.Length; i += 2)
            yield return i + 1 < parts.Length ? $"{parts[i]}, {parts[i + 1]}" : parts[i];
    }

    static string FirstWord(string company)
    {
        if (string.IsNullOrWhiteSpace(company)) return "AETRAM";
        return company.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries)[0].ToUpperInvariant();
    }

    static string Money(decimal value) => value.ToString("#,##0.00", CultureInfo.InvariantCulture);
    static string Days(decimal value) => value % 1 == 0
        ? ((int)value).ToString(CultureInfo.InvariantCulture)
        : value.ToString("0.#", CultureInfo.InvariantCulture);
    static string Display(string? value) => string.IsNullOrWhiteSpace(value) ? "—" : value.Trim();

    static CultureInfo ResolveCulture(string? locale)
    {
        if (string.IsNullOrWhiteSpace(locale)) return CultureInfo.GetCultureInfo("en-IN");
        try { return CultureInfo.GetCultureInfo(locale.Trim()); }
        catch (CultureNotFoundException) { return CultureInfo.GetCultureInfo("en-IN"); }
    }
}
