using Hrms.Services.Implementation.Employees;

namespace Hrms.Services.Implementation.Offboarding;

public static class ExitFeedbackAssignmentRules
{
    public const string StatusAssigned = "Assigned";

    public const string NotifyQueued = "Queued";
    public const string NotifySent = "Sent";
    public const string NotifySkipped = "Skipped";
    public const string NotifyFailed = "Failed";

    public const string HistoryAssigned = "FeedbackFormAssigned";
    public const string HistoryNotifyAttempted = "FeedbackFormNotifyAttempted";

    /// <summary>Cases that may receive an exit feedback form assignment.</summary>
    public static readonly string[] EligibleCaseStatuses = PeopleOffboardingRules.AssetHandoverEligibleStatuses;

    public static bool IsEligibleCaseStatus(string? status) =>
        status is not null && EligibleCaseStatuses.Contains(status);

    public static void EnsureAuthorizedManager(
        bool isSystemAdmin,
        IEnumerable<string> permissions,
        IEnumerable<string> roles) =>
        ExitFeedbackFormRules.EnsureAuthorizedManager(isSystemAdmin, permissions, roles);

    public static void EnsurePublishedVersion(string? versionStatus)
    {
        if (!string.Equals(versionStatus, ExitFeedbackFormRules.StatusPublished, StringComparison.OrdinalIgnoreCase))
            throw new ProfileRuleException("Only a published form version can be assigned. Draft or unpublished versions are not allowed.");
    }

    public static void EnsureNoExistingAssignment(long? existingVersionId)
    {
        if (existingVersionId is not null)
            throw new ProfileRuleException("This offboarding case already has an exit feedback form assigned.");
    }

    public static void EnsureEmployeeMatchesCase(long caseEmployeeId, long selectedEmployeeId)
    {
        if (caseEmployeeId != selectedEmployeeId)
            throw new ProfileRuleException("Selected employee does not belong to the selected offboarding case.");
    }

    public static void EnsureVersionBelongsToForm(long versionFormId, long formId)
    {
        if (versionFormId != formId)
            throw new ProfileRuleException("Selected form version does not belong to the selected form.");
    }

    public static void EnsureSameCompany(long left, long right)
    {
        if (left != right)
            throw new ProfileRuleException("Company scope mismatch for exit feedback assignment.");
    }
}
