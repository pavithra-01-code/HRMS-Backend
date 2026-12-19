using Hrms.Services.Implementation.Offboarding;
using Xunit;

namespace Hrms.Offboarding.Tests;

/// <summary>Phase 2 resignation / offboarding case status regression smoke checks.</summary>
public class PeopleOffboardingRulesPhase2Tests
{
    [Fact]
    public void Phase2_case_statuses_still_recognized()
    {
        Assert.Contains("Submitted", PeopleOffboardingRules.OpenStatuses);
        Assert.Contains("PendingManagerReview", PeopleOffboardingRules.OpenStatuses);
        Assert.Contains("PendingHrApproval", PeopleOffboardingRules.OpenStatuses);
        Assert.Contains("Approved", PeopleOffboardingRules.OpenStatuses);
        Assert.Contains("Rejected", PeopleOffboardingRules.TerminalStatuses);
    }

    [Fact]
    public void Asset_handover_eligible_only_after_case_approval()
    {
        Assert.True(PeopleOffboardingRules.IsAssetHandoverEligible("Approved"));
        Assert.False(PeopleOffboardingRules.IsAssetHandoverEligible("PendingHrApproval"));
        Assert.False(PeopleOffboardingRules.IsAssetHandoverEligible("Submitted"));
        Assert.False(PeopleOffboardingRules.IsAssetHandoverEligible("Rejected"));
    }

    [Fact]
    public void Approved_package_maps_to_Returned_not_PendingVerification()
    {
        Assert.Equal(
            PeopleOffboardingRules.HandoverCleared,
            PeopleOffboardingRules.MapAssetHandoverStatusLabel("APPROVED", 3, 0));
        Assert.Equal(
            PeopleOffboardingRules.HandoverPendingVerification,
            PeopleOffboardingRules.MapAssetHandoverStatusLabel("PENDING_APPROVAL", 3, 1));
        Assert.Equal(
            PeopleOffboardingRules.HandoverInProgress,
            PeopleOffboardingRules.MapAssetHandoverStatusLabel("REJECTED", 3, 1));
    }

    [Fact]
    public void Letter_generation_statuses_remain_post_hr_approval_only()
    {
        Assert.Contains("Approved", ExitLetterGenerationRules.EligibleCaseStatuses);
        Assert.Contains("ExitInProgress", ExitLetterGenerationRules.EligibleCaseStatuses);
        Assert.DoesNotContain("PendingHrApproval", ExitLetterGenerationRules.EligibleCaseStatuses);
        Assert.DoesNotContain("Submitted", ExitLetterGenerationRules.EligibleCaseStatuses);
    }

    [Fact]
    public void Exit_letter_email_statuses_remain_distinct_from_inbox_confirmation()
    {
        Assert.Equal("SENT", ExitLetterEmailRules.LogSent);
        Assert.Equal("FAILED", ExitLetterEmailRules.LogFailed);
        Assert.Contains(ExitLetterPublicationRules.StatusPublished, ExitLetterPublicationRules.ImmutableStatuses);
    }

    [Fact]
    public void Employee_downloadable_statuses_remain_published_or_sent_only()
    {
        Assert.Contains("Published", ExitLetterEmployeeAccessRules.DownloadableStatuses);
        Assert.Contains("Sent", ExitLetterEmployeeAccessRules.DownloadableStatuses);
        Assert.DoesNotContain("Approved", ExitLetterEmployeeAccessRules.DownloadableStatuses);
        Assert.DoesNotContain("Revoked", ExitLetterEmployeeAccessRules.DownloadableStatuses);
    }
}
