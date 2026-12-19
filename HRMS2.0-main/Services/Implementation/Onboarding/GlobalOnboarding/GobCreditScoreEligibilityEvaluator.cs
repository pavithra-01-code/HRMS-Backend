#nullable enable
using Hrms.Models.Onboarding;

namespace Hrms.Services.Implementation.GlobalOnboarding;

public sealed record GobCreditScoreEligibilityResult(
    string SystemEligibility, // CLEAR | REVIEW | MANUAL_REVIEW
    string? MatchedRuleId,
    string? MatchedRuleName,
    string MatchedRuleSummary,
    decimal? EvaluatedScore,
    bool ScoreWasPresent,
    bool ExtractionReliable);

/// <summary>
/// Server-side credit score eligibility evaluator.
/// Never treats missing/unreadable scores as zero.
/// </summary>
public static class GobCreditScoreEligibilityEvaluator
{
    public static IReadOnlyList<GobCreditScoreRuleDto> DefaultUaeCmaRules() =>
    [
        new("rule-ge-700", 1, "Score >= 700", "GreaterOrEqual", MinScore: 700m, EligibilityResult: "CLEAR",
            Description: "AECB CMA default: score at or above threshold clears."),
        new("rule-eq-0", 2, "Score = 0", "Equals", MinScore: 0m, MaxScore: 0m, EligibilityResult: "CLEAR",
            Description: "Explicit business rule: score 0 (no credit history) clears."),
        new("rule-1-699", 3, "Score 1–699", "Between", MinScore: 1m, MaxScore: 699m, EligibilityResult: "REVIEW",
            Description: "Scores below threshold require authorized recruiter review."),
        new("rule-missing", 4, "Score unavailable / uncertain", "MissingOrUncertain", EligibilityResult: "MANUAL_REVIEW",
            Description: "Missing or low-confidence extraction never auto-clears."),
    ];

    public static IReadOnlyList<GobCreditScoreRuleDto> DefaultIndiaCibilRules() =>
    [
        new("rule-ge-700", 1, "Score >= 700", "GreaterOrEqual", MinScore: 700m, EligibilityResult: "CLEAR"),
        new("rule-eq-0", 2, "Score = 0", "Equals", MinScore: 0m, MaxScore: 0m, EligibilityResult: "CLEAR"),
        new("rule-1-699", 3, "Score 1–699", "Between", MinScore: 1m, MaxScore: 699m, EligibilityResult: "REVIEW"),
        new("rule-missing", 4, "Score unavailable / uncertain", "MissingOrUncertain", EligibilityResult: "MANUAL_REVIEW"),
    ];

    public static IReadOnlyList<GobCreditScoreRuleDto> ResolveRules(GobVerificationCheckConfigDto check)
    {
        if (check.ScoreRules is { Count: > 0 })
            return check.ScoreRules.Where(r => r.Active).OrderBy(r => r.Priority).ThenBy(r => r.Name).ToList();

        // Backward-compatible synthesis from AutoClearMinScore / AllowZeroScoreClear
        if (check.AutoClearMinScore.HasValue)
        {
            var min = check.AutoClearMinScore.Value;
            var rules = new List<GobCreditScoreRuleDto>
            {
                new("synth-ge", 1, $"Score >= {min}", "GreaterOrEqual", MinScore: min, EligibilityResult: "CLEAR"),
            };
            if (check.AllowZeroScoreClear)
                rules.Add(new("synth-0", 2, "Score = 0", "Equals", MinScore: 0m, MaxScore: 0m, EligibilityResult: "CLEAR"));
            rules.Add(new("synth-below", 3, $"Score 1–{min - 1}", "Between", MinScore: 1m, MaxScore: min - 1, EligibilityResult: "REVIEW"));
            rules.Add(new("synth-missing", 4, "Score unavailable / uncertain", "MissingOrUncertain", EligibilityResult: "MANUAL_REVIEW"));
            return rules;
        }

        return DefaultUaeCmaRules();
    }

    public static GobCreditScoreEligibilityResult Evaluate(
        GobVerificationCheckConfigDto check,
        decimal? extractedScore,
        bool extractionReliable,
        decimal? minConfidence = null,
        decimal? actualConfidence = null)
    {
        var confidenceOk = !minConfidence.HasValue
            || !actualConfidence.HasValue
            || actualConfidence.Value >= minConfidence.Value;

        var scorePresent = extractedScore.HasValue;
        var reliable = extractionReliable && confidenceOk && scorePresent;

        // Missing / uncertain must NEVER become CLEAR via a zero match
        if (!reliable || !scorePresent)
        {
            var missingRule = ResolveRules(check)
                .FirstOrDefault(r => r.ConditionType.Equals("MissingOrUncertain", StringComparison.OrdinalIgnoreCase))
                ?? DefaultUaeCmaRules().Last();
            return new GobCreditScoreEligibilityResult(
                NormalizeEligibility(missingRule.EligibilityResult),
                missingRule.Id,
                missingRule.Name,
                "Score is NULL OR extraction confidence is insufficient → MANUAL_REVIEW / configured missing rule.",
                EvaluatedScore: null,
                ScoreWasPresent: false,
                ExtractionReliable: false);
        }

        var score = extractedScore!.Value;
        foreach (var rule in ResolveRules(check))
        {
            if (!RuleMatches(rule, score))
                continue;

            return new GobCreditScoreEligibilityResult(
                NormalizeEligibility(rule.EligibilityResult),
                rule.Id,
                rule.Name,
                BuildRuleSummary(rule, score),
                score,
                ScoreWasPresent: true,
                ExtractionReliable: true);
        }

        return new GobCreditScoreEligibilityResult(
            "MANUAL_REVIEW",
            null,
            null,
            $"No active eligibility rule matched score {score}.",
            score,
            ScoreWasPresent: true,
            ExtractionReliable: true);
    }

    public static string MapEligibilityToVerificationStatus(string systemEligibility) =>
        NormalizeEligibility(systemEligibility) switch
        {
            "CLEAR" => "Cleared",
            "REVIEW" => "Review",
            _ => "Review",
        };

    private static bool RuleMatches(GobCreditScoreRuleDto rule, decimal score) =>
        rule.ConditionType.Trim().ToLowerInvariant() switch
        {
            "greaterorequal" or "gte" or ">=" =>
                rule.MinScore.HasValue && score >= rule.MinScore.Value,
            "equals" or "eq" or "==" =>
                rule.MinScore.HasValue && score == rule.MinScore.Value,
            "between" =>
                rule.MinScore.HasValue && rule.MaxScore.HasValue
                && score >= rule.MinScore.Value && score <= rule.MaxScore.Value,
            "missingoruncertain" => false, // handled before loop when unreliable
            _ => false,
        };

    private static string BuildRuleSummary(GobCreditScoreRuleDto rule, decimal score) =>
        rule.ConditionType.Trim().ToLowerInvariant() switch
        {
            "greaterorequal" or "gte" or ">=" =>
                $"Score: {score} · Rule: Score >= {rule.MinScore} · Result: {NormalizeEligibility(rule.EligibilityResult)}",
            "equals" or "eq" or "==" =>
                $"Score: {score} · Rule: Score = {rule.MinScore} · Result: {NormalizeEligibility(rule.EligibilityResult)}",
            "between" =>
                $"Score: {score} · Rule: Score >= {rule.MinScore} AND Score <= {rule.MaxScore} · Result: {NormalizeEligibility(rule.EligibilityResult)}",
            _ => $"Score: {score} · Rule: {rule.Name} · Result: {NormalizeEligibility(rule.EligibilityResult)}",
        };

    private static string NormalizeEligibility(string? value)
    {
        var v = (value ?? string.Empty).Trim().ToUpperInvariant().Replace(' ', '_');
        return v switch
        {
            "CLEAR" or "CLEARED" => "CLEAR",
            "REVIEW" => "REVIEW",
            "MANUAL_REVIEW" or "MANUALREVIEW" or "NEEDS_REVIEW" => "MANUAL_REVIEW",
            _ => "MANUAL_REVIEW",
        };
    }
}
