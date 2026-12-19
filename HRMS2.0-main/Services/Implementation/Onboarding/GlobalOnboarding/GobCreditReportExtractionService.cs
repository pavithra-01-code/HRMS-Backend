#nullable enable
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

namespace Hrms.Services.Implementation.GlobalOnboarding;

public sealed record GobCreditReportExtractionResult(
    string Status, // Extracted | NeedsReview | Failed
    string Method, // PdfText | Ocr | Manual
    decimal? Score,
    decimal Confidence,
    string? BureauName,
    string? CandidateName,
    string? ReportReference,
    DateOnly? ReportDate,
    string? ErrorMessage,
    string? RawTextSnippet);

public interface IGobCreditReportExtractionService
{
    GobCreditReportExtractionResult ExtractFromPdf(byte[] pdfBytes, string? expectedCandidateName = null);
}

/// <summary>
/// Provider-independent AECB/CIBIL PDF text extraction.
/// Uses embedded PDF text first. OCR is intentionally not wired to an external provider
/// unless organization-authorized credentials are configured later.
/// </summary>
public sealed class GobCreditReportExtractionService(ILogger<GobCreditReportExtractionService> logger)
    : IGobCreditReportExtractionService
{
    private static readonly Regex ExplicitCreditScoreRegex = new(
        @"(?i)credit\s*score\s*[=:\-]\s*(\d{1,3})(?!\d)",
        RegexOptions.Compiled);

    private static readonly Regex SampleCreditScoreBannerRegex = new(
        @"(?i)\b(\d{3})\s*SAMPLE\s*CREDIT\s*SCORE\b",
        RegexOptions.Compiled);

    private static readonly Regex ScoreOverviewRegex = new(
        @"(?i)credit\s*score\s*(?:overview|summary|band)[\s\S]{0,80}?(\d{3})(?!\d)",
        RegexOptions.Compiled);

    private static readonly Regex ScoreWithBandRegex = new(
        @"(?i)(?<score>\d{3})\s*(?:GOOD|FAIR|POOR|EXCELLENT|AVERAGE|ILLUSTRATIVE)\b",
        RegexOptions.Compiled);

    private static readonly Regex ScoreLabelRegex = new(
        @"(?i)(?:credit\s*score|aecb\s*score|cibil\s*score|bureau\s*score)\s*[:\-=]?\s*(\d{1,3})(?!\d)",
        RegexOptions.Compiled);

    private static readonly Regex ScoreNearbyRegex = new(
        @"(?i)(?:credit\s*score|bureau\s*score|cibil\s*score|aecb\s*score)[\s\S]{0,80}?(?<score>\d{3})(?!\d)",
        RegexOptions.Compiled);

    private static readonly Regex IsolatedScoreRegex = new(
        @"(?i)(?:score)\s*(?:is|=|:)\s*(\d{1,3})(?!\d)",
        RegexOptions.Compiled);

    private static readonly Regex ReportRefRegex = new(
        @"(?i)(?:report\s*(?:no|number|id|reference)|reference\s*(?:no|number)|enquiry\s*(?:no|number))\s*[:\-]?\s*([A-Z0-9\-\/]{6,40})",
        RegexOptions.Compiled);

    private static readonly Regex DateRegex = new(
        @"(?i)(?:report\s*date|generated\s*on|as\s*of|date)\s*[:\-]?\s*(\d{1,2}[\/\-\.\s]\d{1,2}[\/\-\.\s]\d{2,4}|\d{1,2}\s+[A-Za-z]{3,9}\s+\d{2,4})",
        RegexOptions.Compiled);

    private static readonly Regex NameRegex = new(
        @"(?i)(?:customer\s*name|applicant\s*name|name\s*of\s*(?:the\s*)?consumer|name)\s*[:\-]?\s*([A-Za-z][A-Za-z\.\'\-\s]{2,80})",
        RegexOptions.Compiled);

    public GobCreditReportExtractionResult ExtractFromPdf(byte[] pdfBytes, string? expectedCandidateName = null)
    {
        if (pdfBytes is null || pdfBytes.Length == 0)
        {
            return Failed("Empty PDF payload.");
        }

        string text;
        try
        {
            text = ExtractPdfText(pdfBytes);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "AECB/CIBIL PDF text extraction failed.");
            return new GobCreditReportExtractionResult(
                "Failed", "PdfText", null, 0m, null, null, null, null,
                "PDF text extraction failed. Manual review required.", null);
        }

        if (string.IsNullOrWhiteSpace(text) || text.Trim().Length < 20)
        {
            // OCR fallback is not enabled by default (no external OCR provider authorized).
            return new GobCreditReportExtractionResult(
                "NeedsReview", "PdfText", null, 0.15m, DetectBureau(text), null, null, null,
                "No readable digital text found. Scanned PDFs require authorized OCR or manual review.",
                Snip(text));
        }

        var bureau = DetectBureau(text);
        var scoreHit = FindScore(text);
        var reportRef = FirstGroup(ReportRefRegex, text);
        var reportDate = ParseDate(FirstGroup(DateRegex, text));
        var candidateName = CleanName(FirstGroup(NameRegex, text));

        var confidence = 0.35m;
        if (scoreHit.HasValue) confidence += 0.40m;
        if (!string.IsNullOrWhiteSpace(reportRef)) confidence += 0.10m;
        if (reportDate.HasValue) confidence += 0.05m;
        if (!string.IsNullOrWhiteSpace(candidateName)) confidence += 0.05m;
        if (!string.IsNullOrWhiteSpace(bureau)) confidence += 0.05m;

        if (!string.IsNullOrWhiteSpace(expectedCandidateName)
            && !string.IsNullOrWhiteSpace(candidateName)
            && !NamesRoughlyMatch(expectedCandidateName, candidateName))
        {
            confidence = Math.Min(confidence, 0.55m);
            return new GobCreditReportExtractionResult(
                "NeedsReview", "PdfText", scoreHit, confidence, bureau, candidateName, reportRef, reportDate,
                "Extracted candidate name does not sufficiently match assignment identity. Manual review required.",
                Snip(text));
        }

        if (!scoreHit.HasValue)
        {
            return new GobCreditReportExtractionResult(
                "NeedsReview", "PdfText", null, Math.Min(confidence, 0.45m), bureau, candidateName, reportRef, reportDate,
                "Credit score could not be identified unambiguously from the report.",
                Snip(text));
        }

        // Ambiguous / unsafe score range for bureau scores (typical 0–900)
        if (scoreHit.Value < 0 || scoreHit.Value > 900)
        {
            return new GobCreditReportExtractionResult(
                "NeedsReview", "PdfText", null, 0.20m, bureau, candidateName, reportRef, reportDate,
                $"Extracted numeric value {scoreHit.Value} is outside the expected credit-score range.",
                Snip(text));
        }

        var status = confidence >= 0.70m ? "Extracted" : "NeedsReview";
        return new GobCreditReportExtractionResult(
            status, "PdfText", scoreHit, Math.Min(confidence, 0.99m), bureau, candidateName, reportRef, reportDate,
            status == "NeedsReview" ? "Extraction confidence below threshold." : null,
            Snip(text));
    }

    private static string ExtractPdfText(byte[] pdfBytes)
    {
        // iTextSharp.LGPLv2.Core is 4.x-based and does not include PdfTextExtractor (5.x+ / AGPL).
        // Pull printable strings from PDF content streams for bureau score label matching.
        var latin = Encoding.Latin1.GetString(pdfBytes);
        var sb = new StringBuilder();
        foreach (Match m in Regex.Matches(latin, @"\(([^\\)]{2,240})\)"))
        {
            sb.AppendLine(m.Groups[1].Value);
            if (sb.Length > 120_000) break;
        }

        if (sb.Length < 20)
        {
            foreach (Match m in Regex.Matches(latin, @"<([0-9A-Fa-f]{4,400})>"))
            {
                try
                {
                    var hex = m.Groups[1].Value;
                    var bytes = new byte[hex.Length / 2];
                    for (var i = 0; i < bytes.Length; i++)
                        bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
                    sb.AppendLine(Encoding.Unicode.GetString(bytes));
                }
                catch
                {
                    // ignore malformed hex runs
                }
                if (sb.Length > 120_000) break;
            }
        }

        if (sb.Length < 20)
            sb.Append(latin.Length > 120_000 ? latin[..120_000] : latin);

        return sb.ToString();
    }

    private static decimal? FindScore(string text)
    {
        static bool TryBureau(string raw, out decimal score)
        {
            score = 0;
            if (!decimal.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out score))
                return false;
            if (score == 0m) return true;
            return score is >= 300 and <= 900;
        }

        // Prefer explicit / banner / overview matches over generic "score" hits.
        foreach (Match m in ExplicitCreditScoreRegex.Matches(text))
        {
            if (TryBureau(m.Groups[1].Value, out var s)) return s;
        }

        foreach (Match m in SampleCreditScoreBannerRegex.Matches(text))
        {
            if (TryBureau(m.Groups[1].Value, out var s)) return s;
        }

        foreach (Match m in ScoreOverviewRegex.Matches(text))
        {
            if (TryBureau(m.Groups[1].Value, out var s)) return s;
        }

        foreach (Match m in ScoreWithBandRegex.Matches(text))
        {
            if (TryBureau(m.Groups["score"].Value, out var s)) return s;
        }

        var candidates = new List<decimal>();
        foreach (Match m in ScoreLabelRegex.Matches(text))
        {
            if (TryBureau(m.Groups[1].Value, out var s))
                candidates.Add(s);
        }

        if (candidates.Count == 0)
        {
            foreach (Match m in ScoreNearbyRegex.Matches(text))
            {
                if (TryBureau(m.Groups["score"].Value, out var s))
                    candidates.Add(s);
            }
        }

        if (candidates.Count == 0)
        {
            foreach (Match m in IsolatedScoreRegex.Matches(text))
            {
                if (TryBureau(m.Groups[1].Value, out var s))
                    candidates.Add(s);
            }
        }

        if (candidates.Count == 0) return null;

        var distinct = candidates.Distinct().ToList();
        if (distinct.Count > 1)
            return null;

        return distinct[0];
    }

    private static string? DetectBureau(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        if (text.Contains("AECB", StringComparison.OrdinalIgnoreCase)
            || text.Contains("Al Etihad", StringComparison.OrdinalIgnoreCase))
            return "AECB";
        if (text.Contains("CIBIL", StringComparison.OrdinalIgnoreCase)
            || text.Contains("TransUnion", StringComparison.OrdinalIgnoreCase))
            return "CIBIL";
        return null;
    }

    private static string? FirstGroup(Regex regex, string text)
    {
        var m = regex.Match(text);
        return m.Success ? m.Groups[1].Value.Trim() : null;
    }

    private static string? CleanName(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var cleaned = Regex.Replace(raw, @"\s{2,}", " ").Trim();
        // Avoid swallowing following labels
        var cut = cleaned.IndexOfAny(['\n', '\r', ':']);
        if (cut > 0) cleaned = cleaned[..cut].Trim();
        return cleaned.Length is >= 3 and <= 80 ? cleaned : null;
    }

    private static DateOnly? ParseDate(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var formats = new[]
        {
            "dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "d-M-yyyy", "dd.MM.yyyy",
            "dd MMM yyyy", "d MMM yyyy", "dd MMMM yyyy", "yyyy-MM-dd", "MM/dd/yyyy"
        };
        if (DateOnly.TryParseExact(raw.Trim(), formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            return d;
        if (DateOnly.TryParse(raw.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
            return d;
        return null;
    }

    private static bool NamesRoughlyMatch(string expected, string actual)
    {
        static string Norm(string s) => Regex.Replace(s.Trim().ToLowerInvariant(), @"[^a-z\s]", "");
        var eParts = Norm(expected).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var aParts = Norm(actual).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (eParts.Length == 0 || aParts.Length == 0) return false;
        var overlap = eParts.Count(p => aParts.Any(a => a == p || a.StartsWith(p) || p.StartsWith(a)));
        return overlap >= Math.Min(2, eParts.Length);
    }

    private static string? Snip(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var t = Regex.Replace(text, @"\s+", " ").Trim();
        return t.Length <= 400 ? t : t[..400];
    }

    private static GobCreditReportExtractionResult Failed(string message) =>
        new("Failed", "PdfText", null, 0m, null, null, null, null, message, null);
}
