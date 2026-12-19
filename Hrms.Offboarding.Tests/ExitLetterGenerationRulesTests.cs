using Hrms.Services.Implementation.Employees;
using Hrms.Services.Implementation.Offboarding;
using Xunit;

namespace Hrms.Offboarding.Tests;

public class ExitLetterGenerationRulesTests
{
    [Fact]
    public void Supports_relieving_and_experience_types_only()
    {
        ExitLetterGenerationRules.EnsureSupportedDocumentType("RELIEVING_LETTER");
        ExitLetterGenerationRules.EnsureSupportedDocumentType("experience_letter");
        Assert.Throws<ProfileRuleException>(() =>
            ExitLetterGenerationRules.EnsureSupportedDocumentType("FINAL_SETTLEMENT_CONFIRMATION"));
    }

    [Theory]
    [InlineData("PendingHrApproval", true)]
    [InlineData("Submitted", true)]
    [InlineData("Rejected", true)]
    [InlineData("ExitInProgress", false)]
    [InlineData("Approved", false)]
    public void Blocks_generation_without_hr_approved_case(string status, bool shouldThrow)
    {
        var lwd = new DateOnly(2026, 11, 30);
        if (shouldThrow)
        {
            Assert.Throws<ProfileRuleException>(() =>
                ExitLetterGenerationRules.EnsureCaseEligible(status, lwd));
        }
        else
        {
            ExitLetterGenerationRules.EnsureCaseEligible(status, lwd);
        }
    }

    [Fact]
    public void Requires_confirmed_last_working_date()
    {
        Assert.Throws<ProfileRuleException>(() =>
            ExitLetterGenerationRules.EnsureCaseEligible("ExitInProgress", null));
        ExitLetterGenerationRules.EnsureCaseEligible("ExitInProgress", new DateOnly(2026, 11, 30));
    }

    [Fact]
    public void Requires_work_handover_confirmed()
    {
        Assert.Throws<ProfileRuleException>(() =>
            ExitLetterGenerationRules.EnsureWorkHandoverConfirmed("PlanSubmitted"));
        ExitLetterGenerationRules.EnsureWorkHandoverConfirmed("Confirmed");
    }

    [Fact]
    public void Blocks_when_open_exceptions_exist()
    {
        Assert.Throws<ProfileRuleException>(() =>
            ExitLetterGenerationRules.EnsureNoOpenExceptions(2));
        ExitLetterGenerationRules.EnsureNoOpenExceptions(0);
    }

    [Fact]
    public void Asset_clearance_allows_no_assets_and_no_package()
    {
        ExitLetterGenerationRules.EnsureAssetClearance(hasCurrentAssetAllocations: false, assetHandoverPackageStatus: null);
    }

    [Fact]
    public void Asset_clearance_requires_approved_package_when_assets_or_package_exist()
    {
        Assert.Throws<ProfileRuleException>(() =>
            ExitLetterGenerationRules.EnsureAssetClearance(true, null));
        Assert.Throws<ProfileRuleException>(() =>
            ExitLetterGenerationRules.EnsureAssetClearance(false, "PENDING_APPROVAL"));
        Assert.Throws<ProfileRuleException>(() =>
            ExitLetterGenerationRules.EnsureAssetClearance(true, "Draft"));
        ExitLetterGenerationRules.EnsureAssetClearance(true, "APPROVED");
        ExitLetterGenerationRules.EnsureAssetClearance(false, "APPROVED");
    }

    [Fact]
    public void Feedback_finalization_required_only_when_form_assigned()
    {
        ExitLetterGenerationRules.EnsureFeedbackFinalizedIfAssigned(null, null);
        ExitLetterGenerationRules.EnsureFeedbackFinalizedIfAssigned(null, "Assigned");

        Assert.Throws<ProfileRuleException>(() =>
            ExitLetterGenerationRules.EnsureFeedbackFinalizedIfAssigned(99, "Submitted"));
        Assert.Throws<ProfileRuleException>(() =>
            ExitLetterGenerationRules.EnsureFeedbackFinalizedIfAssigned(99, "Reviewed"));

        ExitLetterGenerationRules.EnsureFeedbackFinalizedIfAssigned(
            99,
            ExitFeedbackResponseRules.StatusFinalized);
    }

    [Fact]
    public void Document_scope_mismatch_is_not_found()
    {
        Assert.Throws<KeyNotFoundException>(() =>
            ExitLetterGenerationRules.EnsureDocumentBelongsToCase(1, 2, 10, 10));
        Assert.Throws<KeyNotFoundException>(() =>
            ExitLetterGenerationRules.EnsureDocumentBelongsToCase(1, 1, 10, 11));
        ExitLetterGenerationRules.EnsureDocumentBelongsToCase(1, 1, 10, 10);
    }
}
