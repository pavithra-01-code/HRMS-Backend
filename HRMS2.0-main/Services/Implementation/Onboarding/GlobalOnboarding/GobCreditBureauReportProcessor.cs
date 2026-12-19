#nullable enable
using System.Text.Json;
using Hrms.Models.Onboarding;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Hrms.Services.Implementation.GlobalOnboarding;

/// <summary>
/// Shared AECB / CIBIL credit-report extraction + eligibility application
/// used by candidate portal uploads, HR uploads, and workspace heal.
/// </summary>
public static class GobCreditBureauReportProcessor
{
    private static readonly JsonSerializerOptions JsonOpts = GlobalOnboardingRuntimeHelpers.JsonOpts;

    public static bool IsCreditBureauReportCode(string? documentCode)
    {
        if (string.IsNullOrWhiteSpace(documentCode)) return false;
        var code = documentCode.Trim().ToUpperInvariant();
        if (code is "CIBIL_REPORT" or "AECB_REPORT" or "CREDIT_REPORT")
            return true;
        return (code.Contains("CIBIL") || code.Contains("AECB") || code.Contains("CREDIT"))
               && code.Contains("REPORT");
    }

    public static bool IsCreditVerificationStage(string? stageCode)
    {
        if (string.IsNullOrWhiteSpace(stageCode)) return false;
        var code = stageCode.Trim().ToUpperInvariant();
        return code is "CREDIT_CHECK_CIBIL" or "AECB_OPTIONAL"
               || code.Contains("CIBIL")
               || code.Contains("AECB")
               || code.Contains("CREDIT");
    }

    public static async Task<CibilExtractionResult> ExtractFromFileAsync(
        string fullPath,
        string fileName,
        string? expectedCandidateName,
        ILogger? logger,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!File.Exists(fullPath))
        {
            logger?.LogWarning("Credit report file missing for extraction: {Path}", fullPath);
            return new CibilExtractionResult(
                "ExtractionFailed", null, null, null, null, null, 0.1m,
                $"Credit report file was not found at '{fullPath}'.");
        }

        // 1) PdfPig (handles compressed PDF content streams — preferred for real bureau PDFs)
        CibilExtractionResult pig;
        await using (var stream = File.OpenRead(fullPath))
        {
            pig = await CibilReportExtractor.ExtractAsync(stream, fileName, cancellationToken);
        }

        if (pig.Score is not null && pig.Confidence >= 0.50m)
        {
            logger?.LogInformation(
                "PdfPig extracted credit score {Score} (conf={Confidence}) from {File}",
                pig.Score, pig.Confidence, fileName);
            return pig;
        }

        // 2) Fallback byte-scrape extractor (lightweight / AECB-labeled samples)
        var bytes = await File.ReadAllBytesAsync(fullPath, cancellationToken);
        var extractor = new GobCreditReportExtractionService(
            logger as ILogger<GobCreditReportExtractionService>
            ?? NullLogger<GobCreditReportExtractionService>.Instance);
        var scraped = Map(extractor.ExtractFromPdf(bytes, expectedCandidateName));

        if (scraped.Score is not null
            && (pig.Score is null || scraped.Confidence >= pig.Confidence))
        {
            logger?.LogInformation(
                "Byte-scrape extracted credit score {Score} (conf={Confidence}) from {File}",
                scraped.Score, scraped.Confidence, fileName);
            return scraped;
        }

        if (pig.Score is not null)
            return pig;

        // Keep the most informative failure remarks for HR Review.
        if (!string.IsNullOrWhiteSpace(scraped.Remarks)
            && (string.IsNullOrWhiteSpace(pig.Remarks)
                || scraped.Confidence > pig.Confidence))
        {
            return scraped;
        }

        return pig;
    }

    public static CibilExtractionResult Map(GobCreditReportExtractionResult result)
    {
        var status = result.Status switch
        {
            "Extracted" => "ExtractionCompleted",
            "NeedsReview" when result.Score is not null => "ManualVerificationRequired",
            "NeedsReview" => "ManualVerificationRequired",
            "Failed" => "ExtractionFailed",
            _ => "ExtractionFailed",
        };

        return new CibilExtractionResult(
            status,
            result.Score,
            result.ReportDate,
            result.CandidateName,
            result.BureauName,
            result.ReportReference,
            result.Confidence,
            result.ErrorMessage
            ?? (status == "ExtractionCompleted"
                ? $"Score extracted via {result.Method}."
                : "Credit report requires manual verification."));
    }

    public static void ApplyToCapabilityState(
        GobStageCapabilityRuntimeState state,
        GobVerificationCapabilityDto? verification,
        CibilExtractionResult extraction,
        DateTime nowUtc)
    {
        state.Verification ??= new GobVerificationRuntimeState();
        CibilVerificationProcessor.ApplyExtraction(state.Verification, verification, extraction, nowUtc);

        var item = CibilVerificationProcessor.EnsurePrimaryCheck(state.Verification, verification);
        item.RequestStatus = extraction.ExtractionStatus switch
        {
            "ExtractionCompleted" => "ExtractionCompleted",
            "ReportInvalid" => "ReportInvalid",
            "ManualVerificationRequired" => "ManualVerificationRequired",
            _ => "ExtractionFailed",
        };
        CibilVerificationProcessor.SyncSummary(state.Verification, item);
    }

    public static string SerializeCapabilityState(GobStageCapabilityRuntimeState state) =>
        JsonSerializer.Serialize(state, JsonOpts);
}
