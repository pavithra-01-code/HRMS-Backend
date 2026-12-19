using Hrms.Services.Implementation.Employees;

namespace Hrms.Services.Implementation.Offboarding;

/// <summary>
/// Phase 6B canonical Full &amp; Final settlement lifecycle helpers (unit-testable).
/// Legacy statuses remain readable; writes use canonical names where transitions apply.
/// </summary>
public static class ExitSettlementRules
{
    public const string Draft = "Draft";
    public const string Calculated = "Calculated";
    public const string PendingHrVerify = "PendingHrVerify";
    public const string PendingFinanceApproval = "PendingFinanceApproval";
    public const string Approved = "Approved";
    public const string Paid = "Paid";
    public const string Completed = "Completed";
    public const string Rejected = "Rejected";
    public const string OnHold = "OnHold";
    public const string ExceptionApproved = "ExceptionApproved";

    /// <summary>Legacy confirmation-document marker — not a calculated/approved settlement.</summary>
    public const string LegacyUploaded = "UPLOADED";
    public const string LegacyPendingApproval = "PENDING_APPROVAL";
    public const string LegacyApproved = "APPROVED";
    public const string LegacyRejected = "REJECTED";
    public const string LegacyVerified = "VERIFIED";
    public const string LegacyCompleted = "COMPLETED";
    public const string LegacyNotRequired = "NOT_REQUIRED";
    public const string LegacyProcessed = "PROCESSED";
    public const string LegacyPaid = "PAID";

    public const string ConfirmationDocumentType = "FINAL_SETTLEMENT_CONFIRMATION";
    public const long MaxConfirmationBytes = 10 * 1024 * 1024;

    public static readonly string[] CanonicalStatuses =
    [
        Draft, Calculated, PendingHrVerify, PendingFinanceApproval,
        Approved, Paid, Completed, Rejected, OnHold, ExceptionApproved
    ];

    /// <summary>
    /// Statuses that unblock ResolveStep past settlement.
    /// Phase 6F: bare Finance <see cref="Approved"/> is not payment — only Paid/Completed/exception paths.
    /// Legacy APPROVED remains readable for historical cases but no longer advances the wizard as paid.
    /// </summary>
    public static bool SettlementComplete(string? status)
    {
        if (string.IsNullOrWhiteSpace(status)) return false;
        var value = status.Trim();
        if (EqualsAny(value, Paid, Completed, ExceptionApproved,
                LegacyPaid, LegacyProcessed, LegacyCompleted, LegacyVerified, LegacyNotRequired))
            return true;
        // Explicit: confirmation upload / finance approval alone never completes settlement.
        if (EqualsAny(value, LegacyUploaded, Approved, LegacyApproved)) return false;
        return false;
    }

    /// <summary>Finance may record payment only after approval (not after Paid/Completed).</summary>
    public static bool CanMarkPaid(string? status) =>
        EqualsAny(status, Approved, LegacyApproved);

    public static bool CanCompleteSettlement(string? status) =>
        EqualsAny(status, Paid, LegacyPaid, LegacyProcessed);

    public static bool IsPaidOrCompleted(string? status) =>
        EqualsAny(status, Paid, Completed, LegacyPaid, LegacyCompleted, LegacyProcessed, ExceptionApproved);

    public static bool IsEditable(string? status) =>
        EqualsAny(status, Draft, Calculated, Rejected, OnHold, LegacyUploaded, LegacyRejected);

    public static bool IsPendingApproval(string? status) =>
        EqualsAny(status, PendingFinanceApproval, PendingHrVerify, LegacyPendingApproval);

    public static bool IsTerminalApproved(string? status) =>
        EqualsAny(status, Approved, Paid, Completed, ExceptionApproved,
            LegacyApproved, LegacyPaid, LegacyProcessed, LegacyCompleted);

    public static bool CanSubmit(string? status) =>
        EqualsAny(status, Draft, Calculated, Rejected, OnHold, LegacyUploaded, LegacyRejected);

    public static bool CanApprove(string? status) => IsPendingApproval(status);

    public static bool CanReject(string? status) => IsPendingApproval(status);

    /// <summary>Phase 6C: payroll recalculation allowed only while settlement is still editable.</summary>
    public static bool CanCalculate(string? status) =>
        IsEditable(status) || EqualsAny(status, Calculated);

    public static void EnsureCanCalculate(string? status)
    {
        if (IsTerminalApproved(status)
            || EqualsAny(status, Paid, Completed, LegacyPaid, LegacyCompleted, LegacyProcessed))
            throw new ProfileRuleException("Settlement is already approved or completed and cannot be recalculated.");
        if (IsPendingApproval(status))
            throw new ProfileRuleException(
                "Settlement is pending finance approval. Reject it first before recalculating.");
        if (!CanCalculate(status))
            throw new ProfileRuleException($"Settlement status '{status}' does not allow payroll calculation.");
    }

    public static bool EqualsStatus(string? value, string option) => EqualsAny(value, option);

    public static void EnsureEditable(string? status)
    {
        if (IsTerminalApproved(status))
            throw new ProfileRuleException("Approved settlement cannot be edited.");
        if (IsPendingApproval(status))
            throw new ProfileRuleException("Settlement is pending approval and cannot be edited. Reject it first to revise.");
        if (!IsEditable(status))
            throw new ProfileRuleException($"Settlement status '{status}' does not allow editing.");
    }

    public static void EnsureCanSubmit(string? status)
    {
        if (IsTerminalApproved(status))
            throw new ProfileRuleException("Settlement is already approved.");
        if (IsPendingApproval(status))
            throw new ProfileRuleException("Settlement is already submitted for approval.");
        if (!CanSubmit(status))
            throw new ProfileRuleException($"Settlement status '{status}' cannot be submitted.");
    }

    public static void EnsureCanApprove(string? status)
    {
        if (!CanApprove(status))
            throw new ProfileRuleException("Settlement is not waiting for finance approval.");
    }

    public static void EnsureCanReject(string? status)
    {
        if (!CanReject(status))
            throw new ProfileRuleException("Settlement is not waiting for finance approval.");
    }

    public static void EnsureSeparationOfDuties(long? submittedByUserId, long? approverUserId, bool isSystemAdmin)
    {
        if (isSystemAdmin) return;
        if (submittedByUserId is null || approverUserId is null) return;
        if (submittedByUserId == approverUserId)
            throw new ProfileRuleException("Separation of duties: the user who submitted settlement cannot approve it.");
    }

    public static void EnsureRejectionRemarks(string? remarks)
    {
        if (string.IsNullOrWhiteSpace(remarks))
            throw new ProfileRuleException("Remarks are required to reject settlement.");
    }

    public static void EnsureHasLinesForSubmit(decimal gross, decimal deduction, decimal net, bool hasLineAmounts)
    {
        if (gross == 0 && deduction == 0 && net == 0 && !hasLineAmounts)
            throw new ProfileRuleException("Add settlement lines before submitting for approval.");
    }

    /// <summary>Status after HR saves draft lines (does not silently rewrite legacy UPLOADED until save).</summary>
    public static string StatusAfterEdit(string? previousStatus, bool hasNonZeroLines)
    {
        _ = previousStatus;
        return hasNonZeroLines ? Calculated : Draft;
    }

    public static string StatusAfterSubmit() => PendingFinanceApproval;

    public static string StatusAfterApprove() => Approved;

    public static string StatusAfterReject() => Rejected;

    public static string StatusAfterPaid() => Paid;

    public static string StatusAfterCompleted() => Completed;

    public static string StatusAfterNegativePaymentHold() => OnHold;

    public static void EnsureCanMarkPaid(string? status)
    {
        if (IsPaidOrCompleted(status))
            throw new ProfileRuleException("Settlement payment has already been recorded.");
        if (!CanMarkPaid(status))
            throw new ProfileRuleException("Settlement must be Finance-approved before payment can be recorded.");
    }

    public static void EnsureCanCompleteSettlement(string? status)
    {
        if (EqualsAny(status, Completed, LegacyCompleted))
            throw new ProfileRuleException("Settlement is already completed.");
        if (!CanCompleteSettlement(status))
            throw new ProfileRuleException(
                "Settlement can be completed only after payment is recorded as Paid (or an authorized exception).");
    }

    public static void EnsureNotModifiableAfterPayment(string? status)
    {
        if (IsPaidOrCompleted(status) || EqualsAny(status, Completed, LegacyCompleted))
            throw new ProfileRuleException("Paid or completed settlement cannot be modified.");
    }

    public static void EnsureConfirmationFile(string? fileName, long length)
    {
        if (length <= 0 || string.IsNullOrWhiteSpace(fileName))
            throw new ProfileRuleException("Choose a settlement confirmation file to upload.");
        if (length > MaxConfirmationBytes)
            throw new ProfileRuleException("Settlement confirmation must be 10 MB or smaller.");
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (extension is not (".pdf" or ".jpg" or ".jpeg" or ".png" or ".doc" or ".docx"))
            throw new ProfileRuleException("Settlement confirmation must be a PDF, Word, JPG, or PNG file.");
    }

    static bool EqualsAny(string? value, params string[] options)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        foreach (var option in options)
        {
            if (string.Equals(value.Trim(), option, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}
