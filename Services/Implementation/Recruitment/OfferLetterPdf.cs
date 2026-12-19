using System.Text.RegularExpressions;
using iTextSharp.text;
using iTextSharp.text.pdf;

namespace Hrms.Services.Implementation.Recruitment;

public sealed record OfferLetterPdfModel(
    string ConfidentialLabel,
    string DocumentTitle,
    string Brand,
    string Place,
    string OfferDate,
    string CandidateName,
    string IntroHtml,
    IReadOnlyList<string> Bullets,
    string BodyHtml,
    string ClosingHtml,
    string HrName,
    string HrTitle,
    bool ShowCandidateSignBlock,
    string CandidateSignLabel,
    string? LogoBase64 = null,
    string Gstin = "",
    string Cin = "",
    string Email = "",
    string Phone = "",
    string Website = "",
    string FooterAddress = "",
    bool ShowConfidential = true,
    bool ShowBullets = true,
    bool ShowTerms = true,
    bool ShowHrSign = true,
    bool ShowFooterBar = true);

public static class OfferLetterPdf
{
    static readonly BaseColor Ink = BaseColor.Black;
    static readonly BaseColor Muted = new(70, 70, 70);
    static readonly BaseColor Gold = new(184, 148, 58);
    static readonly BaseColor FooterBg = new(55, 55, 55);
    static readonly BaseColor White = BaseColor.White;

    static readonly Font ConfidentialFont = FontFactory.GetFont(FontFactory.HELVETICA, 9, Font.ITALIC, Muted);
    static readonly Font TitleFont = FontFactory.GetFont(FontFactory.HELVETICA, 14, Font.BOLD, Ink);
    static readonly Font BrandFont = FontFactory.GetFont(FontFactory.HELVETICA, 11, Font.BOLD, Gold);
    static readonly Font MetaFont = FontFactory.GetFont(FontFactory.HELVETICA, 8, Font.NORMAL, Muted);
    static readonly Font BodyFont = FontFactory.GetFont(FontFactory.HELVETICA, 10, Font.NORMAL, Ink);
    static readonly Font BoldFont = FontFactory.GetFont(FontFactory.HELVETICA, 10, Font.BOLD, Ink);
    static readonly Font FooterFont = FontFactory.GetFont(FontFactory.HELVETICA, 7, Font.NORMAL, White);
    static readonly Font SmallFont = FontFactory.GetFont(FontFactory.HELVETICA, 9, Font.NORMAL, Muted);

    public static byte[] Build(OfferLetterPdfModel model)
    {
        using var output = new MemoryStream();
        using var document = new Document(PageSize.A4, 42f, 42f, 36f, model.ShowFooterBar ? 56f : 42f);
        var writer = PdfWriter.GetInstance(document, output);
        document.Open();

        AddLetterhead(document, model);

        if (model.ShowConfidential && !string.IsNullOrWhiteSpace(model.ConfidentialLabel))
        {
            document.Add(new Paragraph(model.ConfidentialLabel, ConfidentialFont)
            {
                Alignment = Element.ALIGN_CENTER,
                SpacingBefore = 10f,
                SpacingAfter = 6f
            });
        }

        document.Add(new Paragraph(model.DocumentTitle, TitleFont)
        {
            Alignment = Element.ALIGN_CENTER,
            SpacingAfter = 14f
        });

        var meta = new Paragraph { SpacingAfter = 10f };
        meta.Add(new Chunk("Date: ", BoldFont));
        meta.Add(new Chunk($"{model.OfferDate}\n", BodyFont));
        meta.Add(new Chunk("Place: ", BoldFont));
        meta.Add(new Chunk(model.Place, BodyFont));
        document.Add(meta);

        document.Add(new Paragraph($"Dear {model.CandidateName},", BodyFont) { SpacingAfter = 10f });
        AddHtmlLike(document, model.IntroHtml, BodyFont, 8f);

        if (model.ShowBullets && model.Bullets.Count > 0)
        {
            var list = new List(List.UNORDERED, 12f) { IndentationLeft = 12f };
            foreach (var bullet in model.Bullets.Where(row => !string.IsNullOrWhiteSpace(row)))
                list.Add(new ListItem(StripTags(bullet), BodyFont));
            document.Add(list);
            document.Add(new Paragraph(" ") { SpacingAfter = 6f });
        }

        if (model.ShowTerms)
        {
            AddHtmlLike(document, model.BodyHtml, BodyFont, 10f);
            AddHtmlLike(document, model.ClosingHtml, BodyFont, 12f);
        }

        document.Add(new Paragraph("Sincerely,", BodyFont) { SpacingBefore = 4f, SpacingAfter = 22f });

        var signTable = new PdfPTable(2) { WidthPercentage = 100f, SpacingBefore = 4f };
        signTable.SetWidths([1f, 1f]);
        if (model.ShowHrSign)
            signTable.AddCell(SignCell($"{model.HrName}\n{model.HrTitle}", Element.ALIGN_LEFT));
        else
            signTable.AddCell(SignCell("", Element.ALIGN_LEFT));

        if (model.ShowCandidateSignBlock)
        {
            signTable.AddCell(SignCell(
                $"{model.CandidateSignLabel} Name: ____________________\n{model.CandidateSignLabel} Signature: ____________________",
                Element.ALIGN_RIGHT));
        }
        else
        {
            signTable.AddCell(SignCell("", Element.ALIGN_RIGHT));
        }
        document.Add(signTable);

        if (model.ShowFooterBar)
            AddFooter(writer, document, model);

        document.Close();
        return output.ToArray();
    }

    static void AddLetterhead(Document document, OfferLetterPdfModel model)
    {
        var goldLine = new PdfPTable(1) { WidthPercentage = 100f, SpacingAfter = 8f };
        goldLine.AddCell(new PdfPCell(new Phrase(" "))
        {
            Border = Rectangle.NO_BORDER,
            BackgroundColor = Gold,
            FixedHeight = 3.5f
        });
        document.Add(goldLine);

        var header = new PdfPTable(2) { WidthPercentage = 100f, SpacingAfter = 4f };
        header.SetWidths([1.1f, 1.4f]);

        var left = new PdfPCell { Border = Rectangle.NO_BORDER, VerticalAlignment = Element.ALIGN_MIDDLE };
        if (!string.IsNullOrWhiteSpace(model.LogoBase64))
        {
            try
            {
                var bytes = Convert.FromBase64String(StripDataUrl(model.LogoBase64));
                var img = Image.GetInstance(bytes);
                img.ScaleToFit(110f, 42f);
                left.AddElement(img);
            }
            catch
            {
                left.AddElement(new Paragraph("AETRAM", BrandFont));
            }
        }
        else
        {
            left.AddElement(new Paragraph("AETRAM", BrandFont));
        }
        header.AddCell(left);

        var right = new PdfPCell { Border = Rectangle.NO_BORDER, HorizontalAlignment = Element.ALIGN_RIGHT };
        right.AddElement(new Paragraph(model.Brand, BrandFont) { Alignment = Element.ALIGN_RIGHT });
        if (!string.IsNullOrWhiteSpace(model.Gstin))
            right.AddElement(new Paragraph($"GSTIN: {model.Gstin}", MetaFont) { Alignment = Element.ALIGN_RIGHT });
        if (!string.IsNullOrWhiteSpace(model.Cin))
            right.AddElement(new Paragraph($"CIN: {model.Cin}", MetaFont) { Alignment = Element.ALIGN_RIGHT });
        header.AddCell(right);
        document.Add(header);

        var bottomRule = new PdfPTable(1) { WidthPercentage = 100f, SpacingAfter = 2f };
        bottomRule.AddCell(new PdfPCell(new Phrase(" "))
        {
            Border = Rectangle.NO_BORDER,
            BackgroundColor = Gold,
            FixedHeight = 1.5f
        });
        document.Add(bottomRule);
    }

    static void AddFooter(PdfWriter writer, Document document, OfferLetterPdfModel model)
    {
        var cb = writer.DirectContent;
        var page = document.PageSize;
        const float height = 42f;
        cb.SetColorFill(FooterBg);
        cb.Rectangle(page.Left, page.Bottom, page.Width, height);
        cb.Fill();
        cb.SetColorFill(Gold);
        cb.Rectangle(page.Left, page.Bottom + height - 2f, page.Width, 2f);
        cb.Fill();

        var lines = new System.Collections.Generic.List<string>();
        if (!string.IsNullOrWhiteSpace(model.FooterAddress))
            lines.Add(model.FooterAddress);
        var contact = string.Join("  |  ", new[] { model.Email, model.Website, model.Phone }
            .Where(row => !string.IsNullOrWhiteSpace(row)));
        if (!string.IsNullOrWhiteSpace(contact))
            lines.Add(contact);

        var ct = new ColumnText(cb);
        ct.SetSimpleColumn(page.Left + 18f, page.Bottom + 6f, page.Right - 18f, page.Bottom + height - 6f);
        foreach (var line in lines)
            ct.AddElement(new Paragraph(line, FooterFont) { Alignment = Element.ALIGN_CENTER, SpacingAfter = 1f });
        ct.Go();
    }

    static PdfPCell SignCell(string text, int align) =>
        new(new Phrase(text, BodyFont))
        {
            Border = Rectangle.NO_BORDER,
            HorizontalAlignment = align,
            Padding = 0f
        };

    static void AddHtmlLike(Document document, string html, Font font, float spacingAfter)
    {
        var plain = StripTags(html).Replace("\r\n", "\n");
        foreach (var block in plain.Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            document.Add(new Paragraph(block.Replace('\n', ' '), font)
            {
                SpacingAfter = spacingAfter,
                Alignment = Element.ALIGN_JUSTIFIED
            });
        }
    }

    static string StripTags(string value) =>
        Regex.Replace(value ?? "", "<.*?>", string.Empty).Trim();

    static string StripDataUrl(string value)
    {
        var comma = value.IndexOf(',');
        return comma >= 0 ? value[(comma + 1)..] : value;
    }
}
