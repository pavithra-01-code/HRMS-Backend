#nullable enable
using System.Globalization;
using Hrms.Models.Onboarding;

namespace Hrms.Services.Implementation.GlobalOnboarding;

public sealed record CibilEligibilityEvaluationResult(
    string EligibilityStatus, // Clear | ReviewRequired | ManualVerificationRequired
    string VerificationStatus, // Cleared | Review | Pending
    bool MdExceptionRequired,
    string? AppliedRuleId,
    string? AppliedRuleName,
    int AppliedRuleVersion,
    decimal? ClearScoreThreshold,
    string Summary);

/// <summary>
/// Centralized CIBIL eligibility evaluation against the configured rule engine
/// (or legacy AutoClearMinScore fallback). Thresholds are never hardcoded here.
/// </summary>
public static class CibilEligibilityRuleEvaluator
{
    public static GobCibilRuleEngineConfigDto DefaultIndiaEngine(decimal clearThreshold = 700m) =>
        new(
            Enabled: true,
            RuleName: "India CIBIL Eligibility",
            Status: "Active",
            RuleVersion: 1,
            EffectiveFrom: DateOnly.FromDateTime(DateTime.UtcNow.Date),
            ClearScoreThreshold: clearThreshold,
            ZeroScoreHandling: "Clear",
            BelowThresholdDecision: "ReviewRequired",
            MdExceptionRequired: true,
            RecruiterNotificationEnabled: true,
            ManualVerificationOnExtractionFailure: true,
            Rules:
            [
                new("rule-gte-clear", $"Score ≥ {clearThreshold:0}", true, "ScoreGte", clearThreshold, null, "Clear", false, 1),
                new("rule-eq-zero", "Score = 0", true, "ScoreEq", 0m, 0m, "Clear", false, 2),
                new("rule-below", $"Score > 0 and < {clearThreshold:0}", true, "ScoreBetween", 1m, clearThreshold - 1m, "ReviewRequired", true, 3),
            ]);

    public static IReadOnlyList<string> Validate(GobCibilRuleEngineConfigDto? engine)
    {
        var errors = new List<string>();
        if (engine is null || !engine.Enabled) return errors;

        if (string.IsNullOrWhiteSpace(engine.RuleName))
            errors.Add("Rule Name is required when the CIBIL Rule Engine is enabled.");
        if (engine.ClearScoreThreshold < 0 || engine.ClearScoreThreshold > 900)
            errors.Add("Clear Score Threshold must be between 0 and 900.");
        if (engine.EffectiveFrom is not null && engine.EffectiveTo is not null && engine.EffectiveTo < engine.EffectiveFrom)
            errors.Add("Effective To cannot be earlier than Effective From.");

        var rules = (engine.Rules ?? []).Where(r => r.Enabled).OrderBy(r => r.SortOrder).ToList();
        if (rules.Count == 0)
            errors.Add("At least one enabled eligibility rule is required when the Rule Engine is enabled.");

        foreach (var rule in rules)
        {
            if (string.IsNullOrWhiteSpace(rule.Name))
                errors.Add("Every rule must have a name.");
            if (string.IsNullOrWhiteSpace(rule.Decision))
                errors.Add($"Rule '{rule.Name}' is missing a decision.");
            if (rule.ConditionType is not ("ScoreGte" or "ScoreEq" or "ScoreBetween" or "ScoreLt"))
                errors.Add($"Rule '{rule.Name}' has an unsupported condition type.");
            if (rule.ConditionType == "ScoreBetween" && (rule.MinScore is null || rule.MaxScore is null || rule.MaxScore < rule.MinScore))
                errors.Add($"Rule '{rule.Name}' has an invalid score range.");
            if (rule.Decision.Equals("ReviewRequired", StringComparison.OrdinalIgnoreCase) && !rule.MdExceptionRequired && engine.MdExceptionRequired)
                errors.Add($"Rule '{rule.Name}' should require MD Exception when Review Required.");
        }

        // Soft overlap check: same exact score matching multiple Clear vs ReviewRequired decisions.
        for (var i = 0; i < rules.Count; i++)
        {
            for (var j = i + 1; j < rules.Count; j++)
            {
                if (!DecisionsConflict(rules[i].Decision, rules[j].Decision)) continue;
                if (RangesOverlap(rules[i], rules[j]))
                    errors.Add($"Rules '{rules[i].Name}' and '{rules[j].Name}' overlap with conflicting decisions.");
            }
        }

        return errors;
    }

    public static CibilEligibilityEvaluationResult Evaluate(
        GobVerificationCapabilityDto? verification,
        decimal? score,
        bool extractionFailed = false)
    {
        var engine = verification?.CibilRuleEngine;
        var primaryCheck = (verification?.Checks ?? []).FirstOrDefault();
        var version = engine?.RuleVersion ?? 1;
        var threshold = engine?.ClearScoreThreshold
            ?? primaryCheck?.AutoClearMinScore
            ?? 700m;

        if (extractionFailed || score is null)
        {
            var manual = engine?.ManualVerificationOnExtractionFailure ?? true;
            return new CibilEligibilityEvaluationResult(
                manual ? "ManualVerificationRequired" : "ReviewRequired",
                "Pending",
                engine?.MdExceptionRequired ?? true,
                null,
                null,
                version,
                threshold,
                score is null
                    ? "Score missing — manual verification required (missing score is never treated as 0)."
                    : "Extraction failed — manual verification required.");
        }

        if (engine is { Enabled: true } && string.Equals(engine.Status, "Active", StringComparison.OrdinalIgnoreCase))
        {
            if (IsEffective(engine))
            {
                var rules = (engine.Rules ?? []).Where(r => r.Enabled).OrderBy(r => r.SortOrder).ThenBy(r => r.Name).ToList();
                foreach (var rule in rules)
                {
                    if (!Matches(rule, score.Value)) continue;
                    var eligibility = NormalizeDecision(rule.Decision);
                    return new CibilEligibilityEvaluationResult(
                        eligibility,
                        eligibility == "Clear" ? "Cleared" : "Review",
                        rule.MdExceptionRequired || (eligibility != "Clear" && engine.MdExceptionRequired),
                        rule.Id,
                        rule.Name,
                        version,
                        engine.ClearScoreThreshold,
                        $"Applied rule '{rule.Name}' (v{version}).");
                }

                // Explicit zero handling when no ScoreEq rule matched.
                if (score.Value == 0m)
                {
                    var zeroDecision = NormalizeDecision(engine.ZeroScoreHandling);
                    return new CibilEligibilityEvaluationResult(
                        zeroDecision,
                        zeroDecision == "Clear" ? "Cleared" : "Review",
                        zeroDecision != "Clear" && engine.MdExceptionRequired,
                        "zero-score-handling",
                        "Zero Score Handling",
                        version,
                        engine.ClearScoreThreshold,
                        $"Applied Zero Score Handling = {zeroDecision} (v{version}).");
                }

                var below = NormalizeDecision(engine.BelowThresholdDecision);
                return new CibilEligibilityEvaluationResult(
                    below,
                    below == "Clear" ? "Cleared" : "Review",
                    below != "Clear" && engine.MdExceptionRequired,
                    "below-threshold-default",
                    "Below Threshold Decision",
                    version,
                    engine.ClearScoreThreshold,
                    $"No explicit rule matched; applied Below Threshold Decision = {below} (v{version}).");
            }
        }

        // Legacy fallback: AutoClearMinScore / AllowZeroScoreClear on primary check.
        if (primaryCheck?.AutoClearMinScore is decimal min)
        {
            if (score.Value >= min || (primaryCheck.AllowZeroScoreClear && score.Value == 0m))
            {
                return new CibilEligibilityEvaluationResult(
                    "Clear", "Cleared", false, primaryCheck.Id, primaryCheck.Name, version, min,
                    $"Cleared by legacy threshold ≥ {min:0}.");
            }

            return new CibilEligibilityEvaluationResult(
                "ReviewRequired", "Review", primaryCheck.RequireMdApprovalOnException, primaryCheck.Id, primaryCheck.Name, version, min,
                $"Review required by legacy threshold ≥ {min:0}.");
        }

        return new CibilEligibilityEvaluationResult(
            "ManualVerificationRequired", "Pending", true, null, null, version, threshold,
            "No CIBIL rule engine or legacy threshold configured.");
    }

    public static bool TryParseScore(string? raw, out decimal score)
    {
        score = 0;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var cleaned = new string(raw.Where(ch => char.IsDigit(ch) || ch == '.' || ch == '-').ToArray());
        return decimal.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out score);
    }

    static bool IsEffective(GobCibilRuleEngineConfigDto engine)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (engine.EffectiveFrom is DateOnly from && today < from) return false;
        if (engine.EffectiveTo is DateOnly to && today > to) return false;
        return true;
    }

    static bool Matches(GobCibilEligibilityRuleDto rule, decimal score) =>
        rule.ConditionType switch
        {
            "ScoreGte" => rule.MinScore is decimal min && score >= min,
            "ScoreEq" => rule.MinScore is decimal eq && score == eq,
            "ScoreLt" => rule.MaxScore is decimal max && score < max,
            "ScoreBetween" => rule.MinScore is decimal lo && rule.MaxScore is decimal hi && score >= lo && score <= hi,
            _ => false,
        };

    static string NormalizeDecision(string? decision) =>
        string.Equals(decision, "Clear", StringComparison.OrdinalIgnoreCase) ? "Clear" : "ReviewRequired";

    static bool DecisionsConflict(string a, string b) =>
        !string.Equals(NormalizeDecision(a), NormalizeDecision(b), StringComparison.OrdinalIgnoreCase);

    static bool RangesOverlap(GobCibilEligibilityRuleDto a, GobCibilEligibilityRuleDto b)
    {
        var (aLo, aHi) = Bounds(a);
        var (bLo, bHi) = Bounds(b);
        return aLo <= bHi && bLo <= aHi;
    }

    static (decimal Lo, decimal Hi) Bounds(GobCibilEligibilityRuleDto rule) =>
        rule.ConditionType switch
        {
            "ScoreEq" => (rule.MinScore ?? 0, rule.MinScore ?? 0),
            "ScoreGte" => (rule.MinScore ?? 0, 900m),
            "ScoreLt" => (0m, (rule.MaxScore ?? 1) - 0.0001m),
            "ScoreBetween" => (rule.MinScore ?? 0, rule.MaxScore ?? 900),
            _ => (0, -1),
        };
}
