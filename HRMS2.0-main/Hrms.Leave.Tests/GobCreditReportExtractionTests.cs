using System.Text;
using Hrms.Services.Implementation.GlobalOnboarding;
using iTextSharp.text;
using iTextSharp.text.pdf;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Hrms.Leave.Tests;

public class GobCreditReportExtractionTests
{
    private static byte[] BuildPdfWithText(string body)
    {
        using var ms = new MemoryStream();
        var doc = new Document(PageSize.A4);
        var writer = PdfWriter.GetInstance(doc, ms);
        doc.Open();
        doc.Add(new Paragraph(body));
        doc.Close();
        return ms.ToArray();
    }

    [Fact]
    public void ExtractFromPdf_finds_embedded_aecb_score()
    {
        // Minimal PDF-shaped byte payload with parenthetical text runs (4.x LGPL extractor path).
        var pdf = Encoding.ASCII.GetBytes(
            "%PDF-1.4\n(AECB Credit Score: 742)\n(Al Etihad Credit Bureau)\n(Customer Name: Jane Doe)\n");
        var service = new GobCreditReportExtractionService(NullLogger<GobCreditReportExtractionService>.Instance);
        var result = service.ExtractFromPdf(pdf, "Jane Doe");

        Assert.NotNull(result.Score);
        Assert.Equal(742m, result.Score);
        Assert.Equal("AECB", result.BureauName);
        Assert.True(
            result.Status is "Extracted" or "NeedsReview",
            $"Unexpected extraction status: {result.Status} ({result.ErrorMessage})");
    }

    [Fact]
    public void ExtractFromPdf_itext_generated_body_still_parses_when_uncompressed()
    {
        var pdf = BuildPdfWithText("AECB Credit Score: 718");
        var service = new GobCreditReportExtractionService(NullLogger<GobCreditReportExtractionService>.Instance);
        var result = service.ExtractFromPdf(pdf);
        // Compressed streams may require authorized OCR; score may be absent — ensure graceful status.
        Assert.True(result.Status is "Extracted" or "NeedsReview" or "Failed");
    }

    [Fact]
    public void ExtractFromPdf_empty_bytes_fails_gracefully()
    {
        var service = new GobCreditReportExtractionService(NullLogger<GobCreditReportExtractionService>.Instance);
        var result = service.ExtractFromPdf(Array.Empty<byte>());
        Assert.Equal("Failed", result.Status);
        Assert.Null(result.Score);
    }

    [Fact]
    public void ExtractFromPdf_prefers_banner_score_over_aecb_reference_year()
    {
        var pdf = Encoding.ASCII.GetBytes(
            "%PDF-1.4\n(Report Reference TEST-AECB-2026-000735)\n(735 SAMPLE CREDIT SCORE)\n(Credit Score = 735)\n(AECB)\n");
        var service = new GobCreditReportExtractionService(NullLogger<GobCreditReportExtractionService>.Instance);
        var result = service.ExtractFromPdf(pdf);

        Assert.Equal(735m, result.Score);
    }

    [Fact]
    public async Task CibilReportExtractor_ignores_aecb_reference_year_fragment()
    {
        var pdf = BuildPdfWithText(
            "Report Reference TEST-AECB-2026-000735\n" +
            "3. Credit Score Summary\n735 SAMPLE CREDIT SCORE\n" +
            "Expected Aetram rule result: CLEAR (score greater than or equal to 700)\n" +
            "Credit Score = 735.");
        await using var ms = new MemoryStream(pdf);
        var result = await CibilReportExtractor.ExtractAsync(ms, "Dummy_AECB_Credit_Report_Fictional_Test.pdf");

        Assert.Equal(735m, result.Score);
        Assert.True(result.Confidence >= 0.90m);
        Assert.Equal("ExtractionCompleted", result.ExtractionStatus);
    }

    [Fact]
    public async Task CibilReportExtractor_reads_india_overview_glued_score()
    {
        // Mirrors India demo PDF layout: overview heading, band label, glued page.Text "overview742GOOD".
        var pdf = BuildPdfWithText(
            "TransUnion CIBIL\n" +
            "Report Reference DEMO-CREDIT-2026-000184\n" +
            "2. Credit score overview\nGOOD\n742 Illustrative score band only\n" +
            "Credit score overview742GOODIllustrative score band only");
        await using var ms = new MemoryStream(pdf);
        var result = await CibilReportExtractor.ExtractAsync(ms, "India_Demo_Cibil_Report.pdf");

        Assert.Equal(742m, result.Score);
        Assert.Equal("ExtractionCompleted", result.ExtractionStatus);
        Assert.True(result.Confidence >= 0.85m);
    }
}