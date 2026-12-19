using Hrms.Models.Onboarding;
using Hrms.Services.Implementation.GlobalOnboarding;
using Xunit;

namespace Hrms.Leave.Tests;

public class GobCreditScoreEligibilityTests
{
    private static GobVerificationCheckConfigDto CreditCheck() =>
        new(
            "chk-credit",
            "CREDIT_REPORT",
            "Credit Report Verification",
            "Credit",
            true,
            ScoreRules: GobCreditScoreEligibilityEvaluator.DefaultUaeCmaRules());

    [Theory]
    [InlineData(750, "CLEAR")]
    [InlineData(700, "CLEAR")]
    [InlineData(699, "REVIEW")]
    [InlineData(500, "REVIEW")]
    [InlineData(1, "REVIEW")]
    [InlineData(0, "CLEAR")]
    public void Evaluate_reliable_scores_match_uae_rules(decimal score, string expectedEligibility)
    {
        var result = GobCreditScoreEligibilityEvaluator.Evaluate(CreditCheck(), score, extractionReliable: true);
        Assert.Equal(expectedEligibility, result.SystemEligibility);
        Assert.True(result.ScoreWasPresent);
        Assert.True(result.ExtractionReliable);
    }

    [Fact]
    public void Evaluate_missing_score_is_manual_review_not_zero_clear()
    {
        var result = GobCreditScoreEligibilityEvaluator.Evaluate(CreditCheck(), null, extractionReliable: false);
        Assert.Equal("MANUAL_REVIEW", result.SystemEligibility);
        Assert.False(result.ScoreWasPresent);
        Assert.False(result.ExtractionReliable);
    }

    [Fact]
    public void Evaluate_low_confidence_is_manual_review()
    {
        var check = CreditCheck() with { MinExtractionConfidence = 0.70m };
        var result = GobCreditScoreEligibilityEvaluator.Evaluate(
            check, 720m, extractionReliable: true, minConfidence: 0.70m, actualConfidence: 0.40m);
        Assert.Equal("MANUAL_REVIEW", result.SystemEligibility);
    }

    [Theory]
    [InlineData("CLEAR", "Cleared")]
    [InlineData("REVIEW", "Review")]
    [InlineData("MANUAL_REVIEW", "Review")]
    public void MapEligibilityToVerificationStatus_maps_correctly(string eligibility, string status)
    {
        Assert.Equal(status, GobCreditScoreEligibilityEvaluator.MapEligibilityToVerificationStatus(eligibility));
    }

    [Fact]
    public void Credit_score_rules_survive_web_json_roundtrip()
    {
        var options = new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)
        {
            PropertyNameCaseInsensitive = true,
        };

        var cfg = GlobalOnboardingStarterData.BuildStarterStageConfig("AE", "AECB_OPTIONAL");
        var json = System.Text.Json.JsonSerializer.Serialize(cfg, options);
        var parsed = System.Text.Json.JsonSerializer.Deserialize<GobStructuredStageConfigDto>(json, options);

        Assert.NotNull(parsed);
        var rules = parsed!.Capabilities?.Verification?.Checks?.FirstOrDefault()?.ScoreRules;
        Assert.NotNull(rules);
        Assert.NotEmpty(rules!);
        Assert.Contains(rules!, r => r.ConditionType == "GreaterOrEqual" && r.EligibilityResult == "CLEAR");
    }

    [Fact]
    public void Credit_check_without_score_rules_merges_starter_rules_on_roundtrip_shape()
    {
        var options = new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)
        {
            PropertyNameCaseInsensitive = true,
        };

        // Simulate older persisted JSON: verification check present, ScoreRules omitted/null.
        const string legacyJson = """
            {
              "schemaVersion": 1,
              "capabilities": {
                "verification": {
                  "enabled": true,
                  "required": true,
                  "order": 1,
                  "providerType": "Manual",
                  "providerName": "AECB",
                  "requireCandidateConsent": true,
                  "allowExceptionOverride": true,
                  "checks": [
                    {
                      "id": "chk-credit",
                      "code": "CREDIT_REPORT",
                      "name": "AECB Credit Report Verification",
                      "category": "Credit",
                      "mandatory": true
                    }
                  ]
                }
              }
            }
            """;

        var parsed = System.Text.Json.JsonSerializer.Deserialize<GobStructuredStageConfigDto>(legacyJson, options);
        Assert.NotNull(parsed);
        Assert.Null(parsed!.Capabilities!.Verification!.Checks![0].ScoreRules);

        var starter = GlobalOnboardingStarterData.BuildStarterStageConfig("AE", "AECB_OPTIONAL");
        var starterRules = starter.Capabilities!.Verification!.Checks!.First(c => c.Code == "CREDIT_REPORT").ScoreRules;
        Assert.NotEmpty(starterRules!);

        var mergedCheck = parsed.Capabilities.Verification.Checks[0] with { ScoreRules = starterRules };
        Assert.Equal(4, mergedCheck.ScoreRules!.Count);
    }
}