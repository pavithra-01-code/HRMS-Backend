using Hrms.Services.Implementation.Employees;

namespace Hrms.Services.Implementation.Offboarding;

/// <summary>
/// Phase 5C letter status transitions and integrity checks.
/// Flow: Uploaded → PendingApproval → Approved → Published (→ Sent in a later phase).
/// Approve may also run directly from Uploaded. Published/Sent artifacts are immutable except via new version.
/// </summary>
public static class ExitLetterPublicationRules
{
    public const string StatusUploaded = "Uploaded";
    public const string StatusPendingApproval = "PendingApproval";
    public const string StatusApproved = "Approved";
    public const string StatusPublished = "Published";
    public const string StatusSent = "Sent";
    public const string StatusRevoked = "Revoked";

    public const string HistorySubmitted = "DocumentSubmittedForApproval";
    public const string HistoryApproved = "DocumentApproved";
    public const string HistoryPublished = "DocumentPublished";
    public const string HistoryRevoked = "DocumentRevoked";
    public const string HistoryVersionReplaced = "DocumentVersionReplaced";

    public static readonly string[] ActiveStatuses =
    [
        StatusUploaded,
        StatusPendingApproval,
        StatusApproved,
        StatusPublished,
        StatusSent
    ];

    public static readonly string[] ImmutableStatuses =
    [
        StatusPublished,
        StatusSent
    ];

    public static readonly string[] ApprovableStatuses =
    [
        StatusUploaded,
        StatusPendingApproval
    ];

    public static bool IsLetterDocumentType(string? documentType) =>
        ExitLetterGenerationRules.IsSupportedDocumentType(documentType);

    public static void EnsureLetterDocumentType(string? documentType)
    {
        if (!IsLetterDocumentType(documentType))
            throw new ProfileRuleException("Only relieving or experience letters support this action.");
    }

    public static void EnsureCanSubmitForApproval(string? status)
    {
        if (!string.Equals(status, StatusUploaded, StringComparison.OrdinalIgnoreCase))
            throw new ProfileRuleException(
                $"Submit for approval is only available for draft letters (current status: {status ?? "unknown"}).");
    }

    public static void EnsureCanApprove(string? status)
    {
        if (status is null || !ApprovableStatuses.Contains(status, StringComparer.OrdinalIgnoreCase))
            throw new ProfileRuleException(
                $"Approve is only available for draft or pending-approval letters (current status: {status ?? "unknown"}).");
    }

    public static void EnsureCanPublish(string? status)
    {
        if (!string.Equals(status, StatusApproved, StringComparison.OrdinalIgnoreCase))
            throw new ProfileRuleException(
                "Publish requires an approved letter. Approve the letter before publishing.");
    }

    public static void EnsureNotRevoked(string? status)
    {
        if (string.Equals(status, StatusRevoked, StringComparison.OrdinalIgnoreCase))
            throw new ProfileRuleException("This letter version has been revoked.");
    }

    public static void EnsureArtifactReadable(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
            throw new ProfileRuleException(
                "Stored letter artifact is missing or unreadable. Regenerate the document before continuing.");
    }

    public static void EnsurePositiveVersion(int documentVersion)
    {
        if (documentVersion < 1)
            throw new ProfileRuleException("Document version is invalid.");
    }

    public static int NextVersion(int? currentMax) =>
        Math.Max(0, currentMax ?? 0) + 1;

    public static string FormatAuditRemark(string documentType, int version, string? reason = null)
    {
        var baseText = $"{documentType} v{version}";
        if (string.IsNullOrWhiteSpace(reason))
            return baseText;
        var trimmed = reason.Trim();
        if (trimmed.Length > 800)
            trimmed = trimmed[..800];
        return $"{baseText}: {trimmed}";
    }
}
