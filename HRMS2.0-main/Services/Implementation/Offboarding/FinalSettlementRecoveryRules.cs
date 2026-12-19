using Hrms.Services.Implementation.Assets;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Implementation.Payroll;

namespace Hrms.Services.Implementation.Offboarding;

/// <summary>
/// Pure eligibility helpers for Phase 6D automatic F&amp;F recovery / adjustment lines.
/// </summary>
public static class FinalSettlementRecoveryRules
{
    public const string BonusLineKey = "bonus";
    public const string NoticeRecoveryLineKey = "notice_recovery";
    public const string AssetRecoveryLineKey = "asset_recovery";
    public const string LoanRecoveryLineKey = "loan_recovery";
    public const string OtherDeductionLineKey = "other_deduction";
    public const string LeaveEncashmentLineKey = "leave_encashment";

    public const string Eligible = "Eligible";
    public const string Excluded = "Excluded";
    public const string SuggestedRequiresReview = "SuggestedRequiresReview";
    public const string RequiresHrReview = "RequiresHrReview";
    public const string AlreadyPaid = "AlreadyPaid";

    public const string KindEarning = "EARNING";
    public const string KindDeduction = "DEDUCTION";

    /// <summary>Engine-managed line keys that recalculation may overwrite unless manually locked.</summary>
    public static readonly string[] EngineManagedLineKeys =
    [
        FinalSettlementPeriodRules.PendingSalaryLineKey,
        BonusLineKey,
        LeaveEncashmentLineKey,
        FinalSettlementEncashmentRules.StatutoryDeductionLineKey,
        NoticeRecoveryLineKey,
        AssetRecoveryLineKey,
        LoanRecoveryLineKey,
        OtherDeductionLineKey
    ];

    public sealed record RecoveryCandidate(
        string Category,
        string LineKey,
        string Kind,
        Guid SourceId,
        string SourceType,
        string Reference,
        decimal SuggestedAmount,
        decimal AppliedAmount,
        string Eligibility,
        string Explanation);

    public static bool IsEligibleLoanStatus(string? status) =>
        status is "Active" or "Approved" or "PartiallyRepaid" or "DisbursementPending";

    public static bool IsIneligibleLoanStatus(string? status) =>
        status is "Closed" or "Rejected" or "Pending" or "Cancelled" or "Defaulted" or "Settled";

    public static RecoveryCandidate? EvaluateLoan(
        Guid publicId,
        string loanType,
        string status,
        decimal outstandingBalance,
        bool companyLoanSettlementPolicyAllowsFullBalance)
    {
        if (IsIneligibleLoanStatus(status) || outstandingBalance <= 0)
            return null;
        if (!IsEligibleLoanStatus(status))
            return null;

        // Stage 6: still require explicit company settlement policy or HR review — never assume full recovery is legal.
        if (!companyLoanSettlementPolicyAllowsFullBalance)
        {
            return new RecoveryCandidate(
                "Loan",
                LoanRecoveryLineKey,
                KindDeduction,
                publicId,
                "Loan",
                $"{loanType} outstanding {outstandingBalance:0.00}",
                outstandingBalance,
                AppliedAmount: outstandingBalance,
                SuggestedRequiresReview,
                "Outstanding loan balance suggested for review. Reconcile committed payroll EMI / ledger before final recovery; confirm, reduce, or exclude with a reason.");
        }

        return new RecoveryCandidate(
            "Loan",
            LoanRecoveryLineKey,
            KindDeduction,
            publicId,
            "Loan",
            $"{loanType} outstanding {outstandingBalance:0.00}",
            outstandingBalance,
            outstandingBalance,
            Eligible,
            "Outstanding loan balance included per company loan settlement policy.");
    }

    public static bool IsBonusPayable(string? status, long? applyPayrollRunId, string? applyRunStatus)
    {
        if (!string.Equals(status, "Approved", StringComparison.OrdinalIgnoreCase))
            return false;
        if (string.Equals(status, "Paid", StringComparison.OrdinalIgnoreCase)
            || string.Equals(status, "Rejected", StringComparison.OrdinalIgnoreCase)
            || string.Equals(status, "Cancelled", StringComparison.OrdinalIgnoreCase)
            || string.Equals(status, "Pending", StringComparison.OrdinalIgnoreCase))
            return false;
        if (applyPayrollRunId is not null
            && string.Equals(applyRunStatus, PeoplePayrollRules.Released, StringComparison.OrdinalIgnoreCase))
            return false;
        return true;
    }

    public static RecoveryCandidate? EvaluateBonus(
        Guid publicId,
        string bonusType,
        string status,
        decimal amount,
        long? applyPayrollRunId,
        string? applyRunStatus)
    {
        if (amount <= 0) return null;
        if (string.Equals(status, "Paid", StringComparison.OrdinalIgnoreCase)
            || (applyPayrollRunId is not null
                && string.Equals(applyRunStatus, PeoplePayrollRules.Released, StringComparison.OrdinalIgnoreCase)))
        {
            return new RecoveryCandidate(
                "Bonus",
                BonusLineKey,
                KindEarning,
                publicId,
                "Bonus",
                bonusType,
                amount,
                0,
                AlreadyPaid,
                "Bonus already marked paid or linked to a Released payroll run.");
        }

        if (!IsBonusPayable(status, applyPayrollRunId, applyRunStatus))
            return null;

        return new RecoveryCandidate(
            "Bonus",
            BonusLineKey,
            KindEarning,
            publicId,
            "Bonus",
            $"{bonusType} {amount:0.00}",
            amount,
            amount,
            Eligible,
            "Approved unpaid bonus payable to the employee (earning).");
    }

    public static (string LineKey, string Kind)? MapAdjustmentType(string? adjustmentType)
    {
        if (string.IsNullOrWhiteSpace(adjustmentType)) return null;
        if (adjustmentType.Equals("Recovery", StringComparison.OrdinalIgnoreCase))
            return (OtherDeductionLineKey, KindDeduction);
        if (adjustmentType.Equals("Arrear", StringComparison.OrdinalIgnoreCase)
            || adjustmentType.Equals("Arrears", StringComparison.OrdinalIgnoreCase)
            || adjustmentType.Equals("Adhoc", StringComparison.OrdinalIgnoreCase)
            || adjustmentType.Equals("Reimbursement", StringComparison.OrdinalIgnoreCase))
            return (BonusLineKey, KindEarning); // payable correction — not a deduction
        return null;
    }

    public static RecoveryCandidate? EvaluateAdjustment(
        Guid publicId,
        string adjustmentType,
        string status,
        decimal amount,
        string reason,
        long? applyPayrollRunId,
        string? applyRunStatus)
    {
        if (amount <= 0) return null;
        if (!string.Equals(status, "Approved", StringComparison.OrdinalIgnoreCase))
            return null;
        if (applyPayrollRunId is not null
            && string.Equals(applyRunStatus, PeoplePayrollRules.Released, StringComparison.OrdinalIgnoreCase))
        {
            var mapPaid = MapAdjustmentType(adjustmentType);
            if (mapPaid is null) return null;
            return new RecoveryCandidate(
                "PayrollAdjustment",
                mapPaid.Value.LineKey,
                mapPaid.Value.Kind,
                publicId,
                "PayrollAdjustment",
                reason,
                amount,
                0,
                AlreadyPaid,
                "Payroll adjustment already linked to a Released payroll run.");
        }

        var map = MapAdjustmentType(adjustmentType);
        if (map is null)
            return new RecoveryCandidate(
                "PayrollAdjustment",
                OtherDeductionLineKey,
                KindDeduction,
                publicId,
                "PayrollAdjustment",
                reason,
                amount,
                0,
                RequiresHrReview,
                $"Unsupported adjustment type '{adjustmentType}' — HR review required.");

        return new RecoveryCandidate(
            "PayrollAdjustment",
            map.Value.LineKey,
            map.Value.Kind,
            publicId,
            "PayrollAdjustment",
            string.IsNullOrWhiteSpace(reason) ? adjustmentType : reason,
            amount,
            amount,
            Eligible,
            map.Value.Kind == KindEarning
                ? "Approved unpaid payroll adjustment payable to the employee."
                : "Approved unpaid payroll recovery deduction.");
    }

    public static bool IsAssetRecoveryEligible(string? allocationStatus, bool isCurrent, decimal? recoveryCost) =>
        recoveryCost is > 0
        && (string.Equals(allocationStatus, AssetRules.Returned, StringComparison.OrdinalIgnoreCase)
            || !isCurrent);

    public static RecoveryCandidate? EvaluateAssetRecovery(
        Guid allocationPublicId,
        string? assetCode,
        string? allocationStatus,
        bool isCurrent,
        decimal? recoveryCost)
    {
        if (!IsAssetRecoveryEligible(allocationStatus, isCurrent, recoveryCost))
            return null;
        var amount = recoveryCost!.Value;
        var reference = string.IsNullOrWhiteSpace(assetCode) ? allocationPublicId.ToString("N")[..8] : assetCode!;
        return new RecoveryCandidate(
            "Asset",
            AssetRecoveryLineKey,
            KindDeduction,
            allocationPublicId,
            "AssetAllocation",
            $"{reference} recovery {amount:0.00}",
            amount,
            amount,
            Eligible,
            "Asset recovery cost recorded on returned / closed allocation.");
    }

    public sealed record NoticeAssessment(
        int RequiredNoticeDays,
        int DaysServed,
        int ShortfallDays,
        decimal SuggestedAmount,
        decimal AppliedAmount,
        string Eligibility,
        string Explanation);

    /// <summary>
    /// Computes notice shortfall days. Monetary amount is applied only when
    /// <paramref name="dailyRate"/> is provided by a configured company policy path — never a hardcoded /30.
    /// </summary>
    public static NoticeAssessment EvaluateNotice(
        int? caseNoticeDays,
        int? policyNoticeDays,
        DateOnly? noticeStart,
        DateOnly confirmedLwd,
        bool noticeWaived,
        decimal? dailyRate)
    {
        if (noticeWaived)
        {
            return new NoticeAssessment(0, 0, 0, 0, 0, Excluded,
                "Notice recovery waived / exception recorded — no automatic deduction.");
        }

        var required = caseNoticeDays ?? policyNoticeDays;
        if (required is null or <= 0)
        {
            return new NoticeAssessment(0, 0, 0, 0, 0, RequiresHrReview,
                "No configured notice period (case or company policy). Notice recovery requires HR review.");
        }

        if (noticeStart is null)
        {
            return new NoticeAssessment(required.Value, 0, required.Value, 0, 0, RequiresHrReview,
                "Notice period start date is missing. Cannot compute days served — HR review required.");
        }

        if (confirmedLwd < noticeStart.Value)
        {
            return new NoticeAssessment(required.Value, 0, required.Value, 0, 0, RequiresHrReview,
                "Confirmed LWD is before notice start. Notice recovery requires HR review.");
        }

        var served = confirmedLwd.DayNumber - noticeStart.Value.DayNumber + 1;
        if (served < 0) served = 0;
        var shortfall = Math.Max(0, required.Value - served);
        if (shortfall == 0)
        {
            return new NoticeAssessment(required.Value, served, 0, 0, 0, Eligible,
                "Required notice days served — no notice recovery.");
        }

        if (dailyRate is null or <= 0)
        {
            return new NoticeAssessment(required.Value, served, shortfall, 0, 0, RequiresHrReview,
                $"Notice shortfall {shortfall} day(s) (required {required}, served {served}). No configured daily rate policy — amount requires HR review.");
        }

        var amount = Math.Round(dailyRate.Value * shortfall, 2);
        return new NoticeAssessment(required.Value, served, shortfall, amount, amount, Eligible,
            $"Notice shortfall {shortfall} day(s) × configured daily rate {dailyRate:0.00}.");
    }

    public static HashSet<string> DetectManualLineKeys(
        IReadOnlyDictionary<string, decimal>? previousEngineAmounts,
        IReadOnlyList<(string Key, decimal Amount)> currentLines,
        IReadOnlyCollection<string>? previouslyManual)
    {
        var manual = new HashSet<string>(previouslyManual ?? [], StringComparer.OrdinalIgnoreCase);
        if (previousEngineAmounts is null) return manual;
        foreach (var (key, amount) in currentLines)
        {
            if (!EngineManagedLineKeys.Contains(key, StringComparer.OrdinalIgnoreCase))
                continue;
            if (!previousEngineAmounts.TryGetValue(key, out var engine))
                continue;
            if (Math.Abs(engine - amount) > 0.009m)
                manual.Add(key);
        }
        return manual;
    }

    public static void EnsureExclusionReason(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ProfileRuleException("A reason is required to exclude a recovery item.");
    }

    public static decimal SumApplied(IEnumerable<RecoveryCandidate> items, string lineKey, string kind) =>
        items.Where(item =>
                string.Equals(item.LineKey, lineKey, StringComparison.OrdinalIgnoreCase)
                && string.Equals(item.Kind, kind, StringComparison.OrdinalIgnoreCase)
                && item.Eligibility is Eligible or SuggestedRequiresReview)
            .Sum(item => item.AppliedAmount);
}
