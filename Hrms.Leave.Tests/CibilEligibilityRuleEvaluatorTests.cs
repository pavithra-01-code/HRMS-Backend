#nullable enable
using Hrms.Models.Onboarding;
using Hrms.Services.Implementation.GlobalOnboarding;
using Xunit;

namespace Hrms.Leave.Tests;

public sealed class CibilEligibilityRuleEvaluatorTests
{
    static GobVerificationCapabilityDto EngineAt(decimal threshold) =>
        new(
            Enabled: true,
            Checks:
            [
                new(
                    Id: "chk-cibil",
                    Code: "CIBIL",
                    Name: "CIBIL Score Verification",
                    Category: "Credit",
                    Mandatory: true,
                    AutoClearMinScore: threshold,
                    AllowZeroScoreClear: true,
                    RequireMdApprovalOnException: true,
                    BlockEmployeeConversion: true),
            ],
            CibilRuleEngine: CibilEligibilityRuleEvaluator.DefaultIndiaEngine(threshold));

    [Theory]
    [InlineData(750, 700, "Clear")]
    [InlineData(700, 700, "Clear")]
    [InlineData(0, 700, "Clear")]
    [InlineData(699, 700, "ReviewRequired")]
    [InlineData(650, 700, "ReviewRequired")]
    [InlineData(750, 720, "Clear")]
    [InlineData(720, 720, "Clear")]
    [InlineData(710, 720, "ReviewRequired")]
    [InlineData(650, 720, "ReviewRequired")]
    public void Evaluate_UsesConfiguredThreshold(decimal score, decimal threshold, string expected)
    {
        var result = CibilEligibilityRuleEvaluator.Evaluate(EngineAt(threshold), score);
        Assert.Equal(expected, result.EligibilityStatus);
        Assert.Equal(threshold, result.ClearScoreThreshold);
    }

    [Fact]
    public void Evaluate_MissingScore_IsNeverTreatedAsZero()
    {
        var result = CibilEligibilityRuleEvaluator.Evaluate(EngineAt(700), score: null);
        Assert.Equal("ManualVerificationRequired", result.EligibilityStatus);
        Assert.Contains("never treated as 0", result.Summary, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Evaluate_ExtractionFailure_RequiresManualVerification()
    {
        var result = CibilEligibilityRuleEvaluator.Evaluate(EngineAt(700), score: 750, extractionFailed: true);
        Assert.Equal("ManualVerificationRequired", result.EligibilityStatus);
    }

    [Fact]
    public void Validate_RejectsOverlappingConflictingRules()
    {
        var engine = CibilEligibilityRuleEvaluator.DefaultIndiaEngine(700) with
        {
            Rules =
            [
                new("a", "Clear high", true, "ScoreGte", 600m, null, "Clear", false, 1),
                new("b", "Review high", true, "ScoreGte", 650m, null, "ReviewRequired", true, 2),
            ],
        };

        var errors = CibilEligibilityRuleEvaluator.Validate(engine);
        Assert.Contains(errors, e => e.Contains("overlap", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Validate_RejectsEmptyRulesWhenEnabled()
    {
        var engine = CibilEligibilityRuleEvaluator.DefaultIndiaEngine(700) with { Rules = [] };
        var errors = CibilEligibilityRuleEvaluator.Validate(engine);
        Assert.Contains(errors, e => e.Contains("At least one enabled", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void TryParseScore_RejectsBlank()
    {
        Assert.False(CibilEligibilityRuleEvaluator.TryParseScore(null, out _));
        Assert.False(CibilEligibilityRuleEvaluator.TryParseScore("   ", out _));
        Assert.True(CibilEligibilityRuleEvaluator.TryParseScore("742", out var score));
        Assert.Equal(742m, score);
    }
}
