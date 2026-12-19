using Hrms.Services.Implementation.Employees;
using Hrms.Services.Implementation.Offboarding;
using Xunit;

namespace Hrms.Offboarding.Tests;

public class ExitFeedbackAssignmentRulesTests
{
    [Fact]
    public void Published_version_required_for_assignment()
    {
        ExitFeedbackAssignmentRules.EnsurePublishedVersion(ExitFeedbackFormRules.StatusPublished);
        Assert.Throws<ProfileRuleException>(() =>
            ExitFeedbackAssignmentRules.EnsurePublishedVersion(ExitFeedbackFormRules.StatusDraft));
        Assert.Throws<ProfileRuleException>(() =>
            ExitFeedbackAssignmentRules.EnsurePublishedVersion("Preview"));
    }

    [Fact]
    public void Duplicate_assignment_is_rejected()
    {
        ExitFeedbackAssignmentRules.EnsureNoExistingAssignment(null);
        Assert.Throws<ProfileRuleException>(() =>
            ExitFeedbackAssignmentRules.EnsureNoExistingAssignment(42));
    }

    [Fact]
    public void Employee_must_match_case()
    {
        ExitFeedbackAssignmentRules.EnsureEmployeeMatchesCase(10, 10);
        Assert.Throws<ProfileRuleException>(() =>
            ExitFeedbackAssignmentRules.EnsureEmployeeMatchesCase(10, 99));
    }

    [Fact]
    public void Version_must_belong_to_form()
    {
        ExitFeedbackAssignmentRules.EnsureVersionBelongsToForm(5, 5);
        Assert.Throws<ProfileRuleException>(() =>
            ExitFeedbackAssignmentRules.EnsureVersionBelongsToForm(5, 8));
    }

    [Fact]
    public void Company_scope_must_match()
    {
        ExitFeedbackAssignmentRules.EnsureSameCompany(1, 1);
        Assert.Throws<ProfileRuleException>(() =>
            ExitFeedbackAssignmentRules.EnsureSameCompany(1, 2));
    }

    [Fact]
    public void Eligible_case_statuses_exclude_terminal()
    {
        Assert.True(ExitFeedbackAssignmentRules.IsEligibleCaseStatus("Approved"));
        Assert.True(ExitFeedbackAssignmentRules.IsEligibleCaseStatus("ExitInProgress"));
        Assert.False(ExitFeedbackAssignmentRules.IsEligibleCaseStatus("Completed"));
        Assert.False(ExitFeedbackAssignmentRules.IsEligibleCaseStatus("Cancelled"));
        Assert.False(ExitFeedbackAssignmentRules.IsEligibleCaseStatus("Draft"));
    }

    [Fact]
    public void Manager_authorization_matches_form_builder()
    {
        ExitFeedbackAssignmentRules.EnsureAuthorizedManager(
            true, Array.Empty<string>(), Array.Empty<string>());
        ExitFeedbackAssignmentRules.EnsureAuthorizedManager(
            false, ["Offboarding.Edit"], ["Member"]);
        Assert.Throws<ProfileRuleException>(() =>
            ExitFeedbackAssignmentRules.EnsureAuthorizedManager(
                false, ["Offboarding.View"], ["Member"]));
    }

    [Fact]
    public void Notify_and_history_constants_are_stable()
    {
        Assert.Equal("Assigned", ExitFeedbackAssignmentRules.StatusAssigned);
        Assert.Equal("Sent", ExitFeedbackAssignmentRules.NotifySent);
        Assert.Equal("Failed", ExitFeedbackAssignmentRules.NotifyFailed);
        Assert.Equal("Skipped", ExitFeedbackAssignmentRules.NotifySkipped);
        Assert.Equal("FeedbackFormAssigned", ExitFeedbackAssignmentRules.HistoryAssigned);
        Assert.Equal("FeedbackFormNotifyAttempted", ExitFeedbackAssignmentRules.HistoryNotifyAttempted);
    }
}
