using Hrms.Services.Implementation.Employees;

namespace Hrms.Services.Implementation.Offboarding;

/// <summary>
/// Letter-generation eligibility defaults.
/// Required: HR-approved case + confirmed LWD, no open exceptions,
/// and feedback Finalized when a form is assigned.
/// Work handover / asset clearance / settlement are not required to generate letters
/// (they remain separate exit desk steps). Helpers for those gates are kept for optional use/tests.
/// </summary>
public static class ExitLetterGenerationRules
{
    public const string RelievingLetter = "RELIEVING_LETTER";
    public const string ExperienceLetter = "EXPERIENCE_LETTER";

    /// <summary>Case statuses after HR approval where exit letters may be generated.</summary>
    public static readonly string[] EligibleCaseStatuses =
    [
        "Approved",
        "NoticePeriod",
        "ExitInProgress",
        "SettlementInProgress",
        "DocumentsReady",
        "OnHold"
    ];

    public static bool IsSupportedDocumentType(string? documentType)
    {
        var type = NormalizeDocumentType(documentType);
        return type is RelievingLetter or ExperienceLetter;
    }

    public static string NormalizeDocumentType(string? documentType) =>
        (documentType ?? "").Trim().ToUpperInvariant();

    public static string DocumentTitle(string documentType) =>
        NormalizeDocumentType(documentType) == ExperienceLetter
            ? "Experience Certificate"
            : "Relieving Letter";

    public static void EnsureSupportedDocumentType(string? documentType)
    {
        if (!IsSupportedDocumentType(documentType))
            throw new ProfileRuleException("Document type is not valid.");
    }

    public static void EnsureCaseEligible(string? status, DateOnly? lastWorkingDate)
    {
        if (status is null || !EligibleCaseStatuses.Contains(status))
            throw new ProfileRuleException(
                "Exit letters require an HR-approved offboarding case. Approve the case and confirm the last working day first.");

        if (lastWorkingDate is null)
            throw new ProfileRuleException(
                "Confirm the last working day before generating exit letters.");
    }

    public static void EnsureWorkHandoverConfirmed(string? handoverStatus)
    {
        if (!string.Equals(handoverStatus, "Confirmed", StringComparison.OrdinalIgnoreCase))
            throw new ProfileRuleException(
                "Confirm work handover before generating exit letters.");
    }

    public static void EnsureNoOpenExceptions(int openExceptionCount)
    {
        if (openExceptionCount > 0)
            throw new ProfileRuleException(
                $"Resolve {openExceptionCount} open clearance exception(s) before generating exit letters.");
    }

    /// <summary>
    /// Asset clearance: APPROVED package is always sufficient.
    /// No package and no current allocations = nothing to clear.
    /// Otherwise require an APPROVED asset-handover package.
    /// </summary>
    public static void EnsureAssetClearance(bool hasCurrentAssetAllocations, string? assetHandoverPackageStatus)
    {
        if (string.Equals(assetHandoverPackageStatus, "APPROVED", StringComparison.OrdinalIgnoreCase))
            return;

        if (!hasCurrentAssetAllocations && string.IsNullOrWhiteSpace(assetHandoverPackageStatus))
            return;

        throw new ProfileRuleException(
            "Complete asset handover clearance (package approved) before generating exit letters.");
    }

    /// <summary>
    /// Feedback finalization is required only when a form version is assigned.
    /// No assignment ⇒ no feedback gate (unless a future company policy says otherwise).
    /// </summary>
    public static void EnsureFeedbackFinalizedIfAssigned(long? feedbackFormVersionId, string? feedbackAssignmentStatus)
    {
        if (feedbackFormVersionId is null)
            return;

        if (!string.Equals(
                feedbackAssignmentStatus,
                ExitFeedbackResponseRules.StatusFinalized,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new ProfileRuleException(
                "Finalize the assigned exit feedback form before generating exit letters.");
        }
    }

    public static void EnsureDocumentBelongsToCase(long documentCompanyId, long caseCompanyId, long documentOffboardingId, long caseId)
    {
        if (documentCompanyId != caseCompanyId || documentOffboardingId != caseId)
            throw new KeyNotFoundException("Document was not found.");
    }
}
