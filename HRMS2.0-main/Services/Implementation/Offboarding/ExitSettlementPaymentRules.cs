using Hrms.Services.Implementation.Employees;

namespace Hrms.Services.Implementation.Offboarding;

/// <summary>
/// Phase 6F: Finance payment recording / completion helpers (unit-testable).
/// Records payment details in HRMS — does not perform bank transfers.
/// </summary>
public static class ExitSettlementPaymentRules
{
    public const string PaymentEvidenceDocumentType = "FINAL_SETTLEMENT_PAYMENT_EVIDENCE";

    public static readonly string[] AllowedPaymentModes =
    [
        "BankTransfer",
        "NEFT",
        "RTGS",
        "IMPS",
        "Cheque",
        "Other"
    ];

    public sealed record PaymentDecision(
        string Outcome,
        string NextStatus,
        decimal AuthoritativeNet,
        decimal PaidAmount,
        string Explanation);

    public const string OutcomePay = "Pay";
    public const string OutcomeZeroComplete = "ZeroBalance";
    public const string OutcomeNegativeHold = "NegativeHold";

    public static bool IsAllowedPaymentMode(string? mode) =>
        !string.IsNullOrWhiteSpace(mode)
        && AllowedPaymentModes.Any(item => item.Equals(mode.Trim(), StringComparison.OrdinalIgnoreCase));

    public static string NormalizePaymentMode(string mode)
    {
        var match = AllowedPaymentModes.FirstOrDefault(item =>
            item.Equals(mode.Trim(), StringComparison.OrdinalIgnoreCase));
        return match ?? throw new ProfileRuleException(
            $"Payment mode must be one of: {string.Join(", ", AllowedPaymentModes)}.");
    }

    public static void EnsurePaymentDate(DateOnly paymentDate, DateOnly todayUtc)
    {
        if (paymentDate > todayUtc.AddDays(1))
            throw new ProfileRuleException("Payment date cannot be more than one day in the future.");
        if (paymentDate < todayUtc.AddYears(-2))
            throw new ProfileRuleException("Payment date is too far in the past.");
    }

    public static void EnsureTransactionReference(string? reference, bool required)
    {
        if (!required) return;
        if (string.IsNullOrWhiteSpace(reference))
            throw new ProfileRuleException("Transaction / payment reference is required.");
        if (reference.Trim().Length > 100)
            throw new ProfileRuleException("Transaction reference must be 100 characters or fewer.");
    }

    public static PaymentDecision Assess(
        decimal approvedNetAmount,
        decimal? clientConfirmedAmount,
        bool confirmZeroBalance)
    {
        var net = decimal.Round(approvedNetAmount, 2, MidpointRounding.AwayFromZero);

        if (net < 0)
        {
            return new PaymentDecision(
                OutcomeNegativeHold,
                ExitSettlementRules.OnHold,
                net,
                0,
                "Net settlement is negative. Employee payment cannot be recorded; Finance recovery / hold is required.");
        }

        if (net == 0)
        {
            if (!confirmZeroBalance)
            {
                throw new ProfileRuleException(
                    "Net settlement is zero. Confirm zero-balance completion explicitly to proceed.");
            }

            return new PaymentDecision(
                OutcomeZeroComplete,
                ExitSettlementRules.Paid,
                0,
                0,
                "Zero-balance settlement confirmed by Finance. No employee disbursement is recorded.");
        }

        if (clientConfirmedAmount is decimal claimed
            && Math.Abs(claimed - net) > 0.009m)
        {
            throw new ProfileRuleException(
                $"Confirmed payment amount {claimed:0.00} does not match approved net payable {net:0.00}.");
        }

        return new PaymentDecision(
            OutcomePay,
            ExitSettlementRules.Paid,
            net,
            net,
            "Payment recorded against approved net payable. This is an HRMS payment record, not a bank transfer confirmation.");
    }

    public static bool IsDuplicatePaymentStatus(string? status) =>
        ExitSettlementRules.EqualsStatus(status, ExitSettlementRules.Paid)
        || ExitSettlementRules.EqualsStatus(status, ExitSettlementRules.Completed)
        || ExitSettlementRules.EqualsStatus(status, ExitSettlementRules.LegacyPaid)
        || ExitSettlementRules.EqualsStatus(status, ExitSettlementRules.LegacyCompleted)
        || ExitSettlementRules.EqualsStatus(status, ExitSettlementRules.LegacyProcessed);

    public static bool SamePaymentIdempotent(
        string? currentStatus,
        string? existingReference,
        string? requestReference,
        decimal? existingPaidAmount,
        decimal requestPaidAmount) =>
        IsDuplicatePaymentStatus(currentStatus)
        && string.Equals(
            (existingReference ?? "").Trim(),
            (requestReference ?? "").Trim(),
            StringComparison.OrdinalIgnoreCase)
        && existingPaidAmount is decimal paid
        && Math.Abs(paid - requestPaidAmount) <= 0.009m;
}
