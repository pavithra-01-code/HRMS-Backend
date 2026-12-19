using Hrms.Services.Implementation.Employees;

namespace Hrms.Services.Implementation.Offboarding;

/// <summary>
/// Phase 7: account deactivation and offboarding case-closure readiness (unit-testable).
/// Deactivates login access — does not delete historical employee/payroll/audit data.
/// </summary>
public static class OffboardingClosureRules
{
    public const string ExceptionSettlement = "SettlementException";
    public const string ExceptionAsset = "AssetHandoverException";
    public const string ExceptionAccountDeactivation = "AccountDeactivationException";

    public const string BlockerLwd = "ConfirmedLwd";
    public const string BlockerHandover = "Handover";
    public const string BlockerAssets = "AssetHandover";
    public const string BlockerExceptions = "OpenExceptions";
    public const string BlockerFeedback = "ExitFeedback";
    public const string BlockerSettlement = "FinalSettlement";
    public const string BlockerLetters = "ExitDocuments";
    public const string BlockerEmail = "PersonalEmail";
    public const string BlockerCaseStatus = "CaseStatus";
    public const string BlockerAlreadyDeactivated = "AlreadyDeactivated";
    public const string BlockerAccountActive = "AccountNotDeactivated";

    public sealed record ClosureSnapshot(
        string CaseStatus,
        DateOnly? ConfirmedLwd,
        string HandoverStatus,
        int OpenAssetCount,
        int OpenExceptionCount,
        bool InterviewCompleted,
        bool FeedbackFormAssigned,
        bool FeedbackFinalized,
        string? SettlementStatus,
        bool RelievingGenerated,
        bool ExperienceGenerated,
        bool LettersPublished,
        bool PersonalEmailVerified,
        bool LettersSent,
        bool AccountDeactivated,
        bool HasResolvedSettlementException,
        bool HasResolvedAssetException,
        bool HasResolvedAccountDeactivationException);

    public sealed record ClosureBlocker(string Code, string Message);

    public sealed record ClosureReadiness(
        bool CanDeactivate,
        bool CanComplete,
        bool SettlementSatisfied,
        bool AssetsSatisfied,
        bool FeedbackSatisfied,
        bool AccountDeactivationSatisfied,
        IReadOnlyList<ClosureBlocker> DeactivationBlockers,
        IReadOnlyList<ClosureBlocker> CompletionBlockers);

    /// <summary>Settlement / account-deactivation waivers require elevated approval (not Offboarding.Approve alone).</summary>
    public static bool IsPrivilegedExceptionCategory(string? category) =>
        EqualsCategory(category, ExceptionSettlement)
        || EqualsCategory(category, ExceptionAccountDeactivation);

    public static bool SettlementGateSatisfied(string? settlementStatus, bool hasResolvedSettlementException) =>
        hasResolvedSettlementException
        || ExitSettlementRules.SettlementComplete(settlementStatus);

    public static bool FeedbackGateSatisfied(bool interviewCompleted, bool formAssigned, bool formFinalized)
    {
        if (!interviewCompleted) return false;
        if (!formAssigned) return true;
        return formFinalized;
    }

    public static ClosureReadiness Evaluate(ClosureSnapshot snap)
    {
        var deactivate = new List<ClosureBlocker>();
        var complete = new List<ClosureBlocker>();

        if (snap.CaseStatus is "Cancelled" or "Withdrawn" or "Rejected" or "Completed")
        {
            deactivate.Add(new ClosureBlocker(BlockerCaseStatus, $"Case status '{snap.CaseStatus}' does not allow deactivation."));
        }
        else if (snap.CaseStatus == "OnHold")
        {
            deactivate.Add(new ClosureBlocker(BlockerCaseStatus, "Case is on hold. Resume before deactivating the account."));
        }

        if (snap.ConfirmedLwd is null)
            deactivate.Add(new ClosureBlocker(BlockerLwd, "Confirmed last working date is required."));

        if (!string.Equals(snap.HandoverStatus, "Confirmed", StringComparison.OrdinalIgnoreCase))
            deactivate.Add(new ClosureBlocker(BlockerHandover, "Work handover must be Confirmed."));

        var assetsOk = snap.OpenAssetCount <= 0 || snap.HasResolvedAssetException;
        if (!assetsOk)
            deactivate.Add(new ClosureBlocker(
                BlockerAssets,
                $"{snap.OpenAssetCount} open asset(s) remain. Complete handover or obtain an authorized asset exception."));

        if (snap.OpenExceptionCount > 0)
            deactivate.Add(new ClosureBlocker(
                BlockerExceptions,
                $"{snap.OpenExceptionCount} open offboarding exception(s) must be resolved."));

        var feedbackOk = FeedbackGateSatisfied(snap.InterviewCompleted, snap.FeedbackFormAssigned, snap.FeedbackFinalized);
        if (!feedbackOk)
        {
            deactivate.Add(new ClosureBlocker(
                BlockerFeedback,
                snap.FeedbackFormAssigned
                    ? "Assigned exit feedback form must be finalized."
                    : "Exit interview / feedback must be completed."));
        }

        var settlementOk = SettlementGateSatisfied(snap.SettlementStatus, snap.HasResolvedSettlementException);
        if (!settlementOk)
        {
            deactivate.Add(new ClosureBlocker(
                BlockerSettlement,
                $"Final settlement must be Paid or Completed (current: '{snap.SettlementStatus ?? "none"}'). Finance approval alone is not enough."));
        }

        if (!snap.RelievingGenerated || !snap.ExperienceGenerated || !snap.LettersPublished)
            deactivate.Add(new ClosureBlocker(BlockerLetters, "Relieving and experience letters must be generated and published."));

        if (!snap.PersonalEmailVerified || !snap.LettersSent)
            deactivate.Add(new ClosureBlocker(BlockerEmail, "Personal email must be verified and exit letters sent."));

        if (snap.AccountDeactivated)
            deactivate.Add(new ClosureBlocker(BlockerAlreadyDeactivated, "Employee account is already deactivated."));

        var canDeactivate = deactivate.Count == 0;

        // Completion uses the same gates except AlreadyDeactivated; account must be deactivated OR exception.
        var completionGates = deactivate
            .Where(item => item.Code != BlockerAlreadyDeactivated)
            .ToList();

        var accountOk = snap.AccountDeactivated || snap.HasResolvedAccountDeactivationException;
        if (!accountOk)
        {
            complete.Add(new ClosureBlocker(
                BlockerAccountActive,
                "Deactivate the employee account first, or obtain an authorized AccountDeactivationException."));
        }

        complete.AddRange(completionGates);

        if (snap.CaseStatus == "Completed")
            complete.Add(new ClosureBlocker(BlockerCaseStatus, "Offboarding case is already completed."));

        var canComplete = complete.Count == 0
                          && snap.CaseStatus is not ("Cancelled" or "Withdrawn" or "Rejected" or "Completed");

        return new ClosureReadiness(
            canDeactivate,
            canComplete,
            settlementOk,
            assetsOk,
            feedbackOk,
            accountOk,
            deactivate,
            complete);
    }

    public static void EnsureCanDeactivate(ClosureReadiness readiness)
    {
        if (readiness.CanDeactivate) return;
        var message = string.Join(" ", readiness.DeactivationBlockers.Select(item => item.Message));
        throw new ProfileRuleException(
            string.IsNullOrWhiteSpace(message)
                ? "Offboarding requirements are incomplete; account cannot be deactivated."
                : message);
    }

    public static void EnsureCanComplete(ClosureReadiness readiness)
    {
        if (readiness.CanComplete) return;
        var message = string.Join(" ", readiness.CompletionBlockers.Select(item => item.Message));
        throw new ProfileRuleException(
            string.IsNullOrWhiteSpace(message)
                ? "Offboarding cannot be completed until account deactivation (or authorized exception) and other gates are satisfied."
                : message);
    }

    static bool EqualsCategory(string? value, string expected) =>
        string.Equals(value?.Trim(), expected, StringComparison.OrdinalIgnoreCase);
}
