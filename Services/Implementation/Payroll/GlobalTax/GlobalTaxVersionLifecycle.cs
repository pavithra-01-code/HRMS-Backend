#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalTax;

/// <summary>
/// Phase B RuleVersion lifecycle matrix. Server-controlled transitions only.
/// </summary>
public static class GlobalTaxVersionLifecycle
{
    public const string Draft = "Draft";
    public const string Submitted = "Submitted";
    public const string UnderReview = "UnderReview";
    public const string Approved = "Approved";
    public const string Published = "Published";
    public const string Withdrawn = "Withdrawn";

    public static readonly string[] All =
    [
        Draft, Submitted, UnderReview, Approved, Published, Withdrawn
    ];

    /// <summary>
    /// Transition matrix (action → from → to).
    /// Reject always returns to Draft and requires a reason (validated by caller).
    /// </summary>
    public static string ResolveNext(string currentStatus, string action)
    {
        var from = currentStatus.Trim();
        var act = action.Trim().ToLowerInvariant();

        return (act, from) switch
        {
            ("submit", Draft) => Submitted,
            ("review", Submitted) => UnderReview,
            ("approve", Submitted) => Approved,
            ("approve", UnderReview) => Approved,
            ("reject", Submitted) => Draft,
            ("reject", UnderReview) => Draft,
            ("reject", Approved) => Draft,
            ("publish", Approved) => Published,
            ("withdraw", Published) => Withdrawn,
            ("withdraw", Approved) => Withdrawn,
            _ => throw new InvalidOperationException(
                $"Invalid transition: cannot '{action}' a version in status '{currentStatus}'.")
        };
    }

    public static bool IsEditable(string status) =>
        status.Equals(Draft, StringComparison.OrdinalIgnoreCase);

    public static bool IsImmutable(string status) =>
        status.Equals(Published, StringComparison.OrdinalIgnoreCase);

    public static bool RequiresRejectReason(string action) =>
        action.Trim().Equals("reject", StringComparison.OrdinalIgnoreCase);

    public static bool RequiresCheckerPermission(string action)
    {
        var a = action.Trim().ToLowerInvariant();
        return a is "approve" or "publish" or "reject" or "review";
    }

    public static bool RequiresMakerCheckerSeparation(string action) =>
        action.Trim().Equals("approve", StringComparison.OrdinalIgnoreCase)
        || action.Trim().Equals("reject", StringComparison.OrdinalIgnoreCase);
}
