#nullable enable
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace Hrms.Services.Implementation.GlobalOnboarding;

public sealed record CibilExtractionResult(
    string ExtractionStatus, // ExtractionCompleted | ExtractionFailed | ReportInvalid | ManualVerificationRequired
    decimal? Score,
    DateOnly? ReportDate,
    string? CandidateName,
    string? BureauName,
    string? ReportReference,
    decimal Confidence,
    string Remarks);

/// <summary>
/// Extracts CIBIL score and metadata from digital PDFs using PdfPig.
/// Missing/unconfident scores are never coerced to 0.
/// Scanned/image-only PDFs return ManualVerificationRequired (no OCR dependency installed).
/// </summary>
public static partial class CibilReportExtractor
{
    static readonly Regex ScoreLabelRegex = ScoreLabelPattern();
    static readonly Regex ExplicitCreditScoreRegex = ExplicitCreditScorePattern();
    static readonly Regex SampleCreditScoreBannerRegex = SampleCreditScoreBannerPattern();
    static readonly Regex ScoreOverviewRegex = ScoreOverviewPattern();
    static readonly Regex ScoreWithBandRegex = ScoreWithBandPattern();
    static readonly Regex ScoreNearbyRegex = ScoreNearbyPattern();
    static readonly Regex IsolatedScoreRegex = IsolatedScorePattern();
    static readonly Regex DateRegex = DatePattern();
    static readonly Regex RefRegex = RefPattern();

    public static async Task<CibilExtractionResult> ExtractAsync(Stream content, string fileName, CancellationToken cancellationToken = default)
    {
        await Task.Yield();
        cancellationToken.ThrowIfCancellationRequested();

        var ext = Path.GetExtension(fileName).TrimStart('.').ToUpperInvariant();
        if (ext is not ("PDF"))
        {
            return new CibilExtractionResult(
                "ManualVerificationRequired", null, null, null, null, null, 0.2m,
                "Non-PDF CIBIL uploads require manual score entry.");
        }

        try
        {
            using var document = PdfDocument.Open(content);
            var sb = new StringBuilder();
            var wordCount = 0;
            foreach (var page in document.GetPages())
            {
                var words = page.GetWords().ToList();
                wordCount += words.Count;
                foreach (var line in BuildLines(words))
                    sb.AppendLine(line);
                sb.AppendLine(page.Text);
            }

            var text = sb.ToString();
            if (wordCount < 8 && string.IsNullOrWhiteSpace(text))
            {
                return new CibilExtractionResult(
                    "ManualVerificationRequired", null, null, null, null, null, 0.15m,
                    "PDF appears scanned/image-only. OCR is not configured — manual verification required.");
            }

            if (LooksInvalid(text))
            {
                return new CibilExtractionResult(
                    "ReportInvalid", null, null, null, null, null, 0.4m,
                    "Document does not appear to be a credit bureau report.");
            }

            var (score, confidence, scoreRemarks) = FindScore(text);
            var reportDate = FindReportDate(text);
            var bureau = FindBureau(text);
            var reference = FindReference(text);
            var name = FindName(text);

            if (score is null)
            {
                return new CibilExtractionResult(
                    "ExtractionFailed", null, reportDate, name, bureau, reference, Math.Min(confidence, 0.35m),
                    "Could not confidently identify a CIBIL score. Missing score is never treated as 0.");
            }

            var status = confidence >= 0.55m ? "ExtractionCompleted" : "ManualVerificationRequired";
            return new CibilExtractionResult(
                status, score, reportDate, name, bureau, reference, confidence,
                $"{scoreRemarks} Bureau={bureau ?? "—"}; Ref={reference ?? "—"}.");
        }
        catch (Exception ex)
        {
            return new CibilExtractionResult(
                "ExtractionFailed", null, null, null, null, null, 0.1m,
                $"PDF extraction error: {ex.Message}");
        }
    }

    static (decimal? Score, decimal Confidence, string Remarks) FindScore(string text)
    {
        var ranked = new List<(decimal Score, decimal Confidence, string Remarks)>();

        // Highest confidence: explicit "Credit Score = 735" / "Credit Score: 735"
        foreach (Match match in ExplicitCreditScoreRegex.Matches(text))
        {
            if (TryParseBureauScore(match.Groups[1].Value, allowZero: true, out var score))
                ranked.Add((score, 0.96m, $"Score extracted from explicit Credit Score label ({score:0})."));
        }

        // Sample/banner layout used by AECB test packs: "735 SAMPLE CREDIT SCORE"
        foreach (Match match in SampleCreditScoreBannerRegex.Matches(text))
        {
            if (TryParseBureauScore(match.Groups[1].Value, allowZero: false, out var score))
                ranked.Add((score, 0.95m, $"Score extracted from SAMPLE CREDIT SCORE banner ({score:0})."));
        }

        // India demo / TransUnion layout: "Credit score overview" then 742 (often glued as overview742GOOD).
        foreach (Match match in ScoreOverviewRegex.Matches(text))
        {
            if (TryParseBureauScore(match.Groups[1].Value, allowZero: false, out var overview))
                ranked.Add((overview, 0.93m, $"Score extracted from credit score overview ({overview:0})."));
        }

        // Score next to band labels: "742 GOOD" / "742Illustrative"
        foreach (Match match in ScoreWithBandRegex.Matches(text))
        {
            if (TryParseBureauScore(match.Groups["score"].Value, allowZero: false, out var banded))
                ranked.Add((banded, 0.88m, $"Score extracted beside score-band label ({banded:0})."));
        }

        // Labeled contexts that require a score/rating keyword — never bare "AECB-2026..." refs.
        foreach (Match match in ScoreLabelRegex.Matches(text))
        {
            if (TryParseBureauScore(match.Groups[1].Value, allowZero: true, out var labeled))
                ranked.Add((labeled, 0.92m, $"Score extracted from labeled bureau context ({labeled:0})."));
        }

        foreach (Match match in ScoreNearbyRegex.Matches(text))
        {
            if (TryParseBureauScore(match.Groups["score"].Value, allowZero: true, out var nearby))
                ranked.Add((nearby, 0.75m, $"Score extracted near bureau keywords ({nearby:0})."));
        }

        if (ranked.Count > 0)
        {
            var best = ranked
                .OrderByDescending(r => r.Confidence)
                .ThenByDescending(r => r.Score is >= 300 and <= 900 ? 1 : 0)
                .ThenByDescending(r => r.Score)
                .First();
            return (best.Score, best.Confidence, best.Remarks);
        }

        // Last resort: standalone plausible bureau score — lower confidence.
        var candidates = IsolatedScoreRegex.Matches(text)
            .Select(m => decimal.Parse(m.Value, CultureInfo.InvariantCulture))
            .Where(v => v is >= 300 and <= 900)
            .Distinct()
            .ToList();
        if (candidates.Count == 1)
            return (candidates[0], 0.5m, $"Single plausible bureau score candidate ({candidates[0]:0}).");

        return (null, 0.2m, "No confident CIBIL score pattern found.");
    }

    /// <summary>
    /// Bureau scores are typically 300–900. Allow explicit 0 (zero-score handling).
    /// Reject 1–299 so year fragments like AECB-2026 never become the credit score.
    /// </summary>
    static bool TryParseBureauScore(string raw, bool allowZero, out decimal score)
    {
        score = 0;
        if (!decimal.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out score))
            return false;
        if (score == 0m) return allowZero;
        return score is >= 300 and <= 900;
    }

    static DateOnly? FindReportDate(string text)
    {
        foreach (Match match in DateRegex.Matches(text))
        {
            if (DateOnly.TryParse(match.Value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
                return d;
            if (DateOnly.TryParseExact(match.Value, ["dd-MM-yyyy", "dd/MM/yyyy", "yyyy-MM-dd", "dd MMM yyyy", "dd-MMM-yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
                return d;
        }
        return null;
    }

    static string? FindBureau(string text)
    {
        if (text.Contains("AECB", StringComparison.OrdinalIgnoreCase)
            || text.Contains("Al Etihad", StringComparison.OrdinalIgnoreCase))
            return "AECB";
        if (text.Contains("TransUnion", StringComparison.OrdinalIgnoreCase) || text.Contains("CIBIL", StringComparison.OrdinalIgnoreCase))
            return "TransUnion CIBIL";
        if (text.Contains("Experian", StringComparison.OrdinalIgnoreCase)) return "Experian";
        if (text.Contains("Equifax", StringComparison.OrdinalIgnoreCase)) return "Equifax";
        if (text.Contains("CRIF", StringComparison.OrdinalIgnoreCase)) return "CRIF High Mark";
        return null;
    }

    static string? FindReference(string text)
    {
        var match = RefRegex.Match(text);
        return match.Success ? match.Groups[1].Value.Trim() : null;
    }

    static string? FindName(string text)
    {
        var match = Regex.Match(text, @"(?i)(?:consumer\s*name|name\s*of\s*(?:the\s*)?consumer|applicant\s*name)\s*[:\-]?\s*([A-Za-z][A-Za-z .'/-]{2,80})");
        return match.Success ? match.Groups[1].Value.Trim() : null;
    }

    static bool LooksInvalid(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length < 40) return false;
        var lower = text.ToLowerInvariant();
        var creditHints = new[] { "cibil", "aecb", "al etihad", "credit score", "credit report", "transunion", "bureau", "score" };
        return creditHints.Count(h => lower.Contains(h)) == 0 && lower.Contains("resume");
    }

    static IEnumerable<string> BuildLines(List<Word> words)
    {
        if (words.Count == 0) yield break;
        var lines = new List<(double Baseline, double Height, List<Word> Words)>();
        foreach (var word in words.OrderByDescending(w => w.BoundingBox.Bottom).ThenBy(w => w.BoundingBox.Left))
        {
            var baseline = word.BoundingBox.Bottom;
            var height = Math.Max(1, word.BoundingBox.Height);
            var existing = lines.FirstOrDefault(l => Math.Abs(l.Baseline - baseline) <= Math.Max(2, height * 0.35));
            if (existing.Words is null)
                lines.Add((baseline, height, [word]));
            else
                existing.Words.Add(word);
        }

        foreach (var line in lines.OrderByDescending(l => l.Baseline))
            yield return string.Join(' ', line.Words.OrderBy(w => w.BoundingBox.Left).Select(w => w.Text));
    }

    // Require "score"/"rating" after bureau names so report refs like TEST-AECB-2026-000735 never match.
    // Allow glued tails like "742GOOD" (no word-boundary after digits).
    [GeneratedRegex(@"(?i)(?:cibil(?:\s*transunion)?\s*score|aecb\s*(?:cma\s*)?score|al\s*etihad(?:\s*credit)?(?:\s*bureau)?\s*score|credit\s*(?:score|rating)|bureau\s*score|your\s*score|cma\s*score|score\s*value)\s*[:\-=]?\s*(\d{1,3})(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex ScoreLabelPattern();

    [GeneratedRegex(@"(?i)credit\s*score\s*[=:\-]\s*(\d{1,3})(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex ExplicitCreditScorePattern();

    [GeneratedRegex(@"(?i)\b(\d{3})\s*SAMPLE\s*CREDIT\s*SCORE\b", RegexOptions.CultureInvariant)]
    private static partial Regex SampleCreditScoreBannerPattern();

    // India demo PDFs: "Credit score overview" + score on following line / glued "overview742GOOD".
    [GeneratedRegex(@"(?i)credit\s*score\s*(?:overview|summary|band)[\s\S]{0,80}?(\d{3})(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex ScoreOverviewPattern();

    [GeneratedRegex(@"(?i)(?<score>\d{3})\s*(?:GOOD|FAIR|POOR|EXCELLENT|AVERAGE|ILLUSTRATIVE)\b", RegexOptions.CultureInvariant)]
    private static partial Regex ScoreWithBandPattern();

    // Nearby: [\s\S] crosses line breaks from PdfPig BuildLines; avoid bare AECB refs.
    [GeneratedRegex(@"(?i)(?:credit\s*score|bureau\s*score|cibil\s*score|aecb\s*score|cma\s*score|rating)[\s\S]{0,80}?(?<score>\d{3})(?!\d)|(?<score>\d{3})[\s\S]{0,24}?(?:credit\s*score|sample\s*credit\s*score|cibil\s*score|aecb\s*score)", RegexOptions.CultureInvariant)]
    private static partial Regex ScoreNearbyPattern();

    [GeneratedRegex(@"\b([0-9]{3})\b", RegexOptions.CultureInvariant)]
    private static partial Regex IsolatedScorePattern();

    [GeneratedRegex(@"\b(\d{2}[-/]\d{2}[-/]\d{4}|\d{4}-\d{2}-\d{2}|\d{2}\s[A-Za-z]{3}\s\d{4}|\d{2}-[A-Za-z]{3}-\d{4})\b", RegexOptions.CultureInvariant)]
    private static partial Regex DatePattern();

    [GeneratedRegex(@"(?i)(?:report\s*(?:no|number|id|reference)|reference\s*(?:no|number|id))\s*[:\-]?\s*([A-Z0-9\-/]{6,40})")]
    private static partial Regex RefPattern();
}
