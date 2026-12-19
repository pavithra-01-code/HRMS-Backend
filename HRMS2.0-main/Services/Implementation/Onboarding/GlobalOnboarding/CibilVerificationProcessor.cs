#nullable enable
using Hrms.Models.Onboarding;

namespace Hrms.Services.Implementation.GlobalOnboarding;

/// <summary>Applies extraction + eligibility evaluation onto verification capability state.</summary>
public static class CibilVerificationProcessor
{
    public static GobVerificationCheckResultState EnsurePrimaryCheck(
        GobVerificationRuntimeState state,
        GobVerificationCapabilityDto? verification)
    {
        var check = (verification?.Checks ?? []).FirstOrDefault()
            ?? new GobVerificationCheckConfigDto("chk-credit", "CREDIT_REPORT", "CIBIL Score Verification");
        var item = state.Checks.FirstOrDefault(c => c.CheckId.Equals(check.Id, StringComparison.OrdinalIgnoreCase));
        if (item is null)
        {
            item = new GobVerificationCheckResultState { CheckId = check.Id, CheckCode = check.Code };
            state.Checks.Add(item);
        }
        return item;
    }

    public static void ApplyExtraction(
        GobVerificationRuntimeState state,
        GobVerificationCapabilityDto? verification,
        CibilExtractionResult extraction,
        DateTime nowUtc)
    {
        var item = EnsurePrimaryCheck(state, verification);
        item.ExtractionStatus = extraction.ExtractionStatus;
        item.ExtractionConfidence = extraction.Confidence;
        item.ExtractionRemarks = extraction.Remarks;
        item.ReportDate = extraction.ReportDate;
        item.BureauName = extraction.BureauName;
        item.ReportReference = extraction.ReportReference;
        item.ReportUploadedAtUtc = nowUtc;
        item.RequestStatus = "ReportUploaded";

        var extractionFailed = extraction.ExtractionStatus is not "ExtractionCompleted"
            || extraction.Score is null;

        // Always persist a confidently extracted score so HR Review can show Result / Score.
        if (extraction.Score is decimal extractedScore)
            item.ScoreOrValue = extractedScore.ToString("0");

        var checkCfg = (verification?.Checks ?? []).FirstOrDefault(c =>
            c.Id.Equals(item.CheckId, StringComparison.OrdinalIgnoreCase))
            ?? (verification?.Checks ?? []).FirstOrDefault()
            ?? new GobVerificationCheckConfigDto(item.CheckId, item.CheckCode, "Credit Report Verification");

        // India packs with an active CIBIL rule engine keep that path.
        // UAE AECB (and any pack without an active engine) uses ScoreRules / CMA defaults.
        var engine = verification?.CibilRuleEngine;
        var useCibilEngine = engine is { Enabled: true }
            && string.Equals(engine.Status, "Active", StringComparison.OrdinalIgnoreCase);

        if (!useCibilEngine)
        {
            var reliable = !extractionFailed && extraction.Confidence >= 0.55m;
            var scoreEval = GobCreditScoreEligibilityEvaluator.Evaluate(
                checkCfg,
                extraction.Score,
                extractionReliable: reliable,
                minConfidence: 0.55m,
                actualConfidence: extraction.Confidence);

            item.EligibilityStatus = scoreEval.SystemEligibility switch
            {
                "CLEAR" => "Clear",
                "REVIEW" => "ReviewRequired",
                _ => "ManualVerificationRequired",
            };
            item.AppliedRuleId = scoreEval.MatchedRuleId;
            item.AppliedRuleName = scoreEval.MatchedRuleName;
            item.ClearScoreThreshold = checkCfg.AutoClearMinScore
                ?? GobCreditScoreEligibilityEvaluator.ResolveRules(checkCfg)
                    .FirstOrDefault(r => r.ConditionType.Equals("GreaterOrEqual", StringComparison.OrdinalIgnoreCase))
                    ?.MinScore
                ?? 700m;
            item.ScreeningSummary = scoreEval.MatchedRuleSummary;
            item.ReviewedAtUtc = nowUtc;
            item.Status = GobCreditScoreEligibilityEvaluator.MapEligibilityToVerificationStatus(
                scoreEval.SystemEligibility);
            if (item.EligibilityStatus == "Clear")
                item.ExceptionStatus ??= "ExceptionNotRequested";
            else if (checkCfg.RequireMdApprovalOnException)
                item.ExceptionStatus ??= "ExceptionNotRequested";
        }
        else
        {
            var eval = CibilEligibilityRuleEvaluator.Evaluate(
                verification,
                extractionFailed ? null : extraction.Score,
                extractionFailed: extractionFailed);

            ApplyEvaluation(item, eval, nowUtc, overwriteStatus: true);
        }

        SyncSummary(state, item);
    }

    public static void ApplyEvaluation(
        GobVerificationCheckResultState item,
        CibilEligibilityEvaluationResult eval,
        DateTime nowUtc,
        bool overwriteStatus)
    {
        item.EligibilityStatus = eval.EligibilityStatus;
        item.AppliedRuleId = eval.AppliedRuleId;
        item.AppliedRuleName = eval.AppliedRuleName;
        item.AppliedRuleVersion = eval.AppliedRuleVersion;
        item.ClearScoreThreshold = eval.ClearScoreThreshold;
        item.ScreeningSummary = eval.Summary;
        item.ReviewedAtUtc = nowUtc;

        if (overwriteStatus)
        {
            item.Status = eval.VerificationStatus;
            if (eval.EligibilityStatus == "Clear")
            {
                item.ExceptionStatus ??= "ExceptionNotRequested";
            }
            else if (eval.MdExceptionRequired)
            {
                item.ExceptionStatus ??= "ExceptionNotRequested";
            }
        }

        item.RequestStatus = eval.EligibilityStatus switch
        {
            "Clear" => item.ExtractionStatus == "ExtractionCompleted" ? "ExtractionCompleted" : item.RequestStatus,
            "ManualVerificationRequired" => "ManualVerificationRequired",
            _ => item.ExtractionStatus == "ExtractionFailed" ? "ExtractionFailed" : item.RequestStatus ?? "ExtractionCompleted",
        };
    }

    public static void SyncSummary(GobVerificationRuntimeState state, GobVerificationCheckResultState item)
    {
        state.Cibil = new GobCibilRuntimeSummaryState
        {
            RequestStatus = item.RequestStatus,
            ExtractionStatus = item.ExtractionStatus,
            EligibilityStatus = item.EligibilityStatus,
            ExceptionStatus = item.ExceptionStatus,
            ScoreOrValue = item.ScoreOrValue,
            ReportDate = item.ReportDate,
            BureauName = item.BureauName,
            ReportReference = item.ReportReference,
            ExtractionConfidence = item.ExtractionConfidence,
            AppliedRuleVersion = item.AppliedRuleVersion,
            ClearScoreThreshold = item.ClearScoreThreshold,
            AppliedRuleName = item.AppliedRuleName,
            HasReportDocument = item.ReportUploadedAtUtc is not null,
            HasMdApprovalDocument = item.ExceptionApprovalDocumentId is not null,
        };
    }
}
