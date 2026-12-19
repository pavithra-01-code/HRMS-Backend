using Hrms.Services.Implementation.Employees;

namespace Hrms.Services.Implementation.Offboarding;

/// <summary>
/// Pure leave-encashment and employee-statutory mapping helpers for Phase 6E.
/// </summary>
public static class FinalSettlementEncashmentRules
{
    public const string LeaveEncashmentLineKey = FinalSettlementRecoveryRules.LeaveEncashmentLineKey;
    public const string StatutoryDeductionLineKey = "statutory_deduction";

    public const string SalaryBasisMaster = "MASTER";
    public const string SalaryBasisBasic = "BASIC";

    public static readonly string[] EmployeeStatutoryCodes = ["PF", "ESI", "PT", "TDS"];

    public static readonly string[] ConsumedEncashmentStatuses =
        ["Pending", "Approved", "Paid", "Processed", "Settled"];

    public sealed record EncashmentPolicyInput(
        Guid PolicyId,
        long? LeaveTypeId,
        decimal? MaxEncashableDays,
        string SalaryBasis,
        decimal DayDivisor,
        int RoundDecimals);

    public sealed record LeaveBalanceInput(
        Guid LeaveTypePublicId,
        long LeaveTypeId,
        string LeaveTypeCode,
        string LeaveTypeName,
        bool IsEncashable,
        bool IsPaid,
        decimal EntitledDays,
        decimal CarriedForwardDays,
        decimal UsedDays,
        decimal RemainingDays,
        decimal AlreadyEncashmentDays);

    public sealed record EncashmentAssessment(
        Guid LeaveTypePublicId,
        long LeaveTypeId,
        string LeaveTypeCode,
        string LeaveTypeName,
        decimal BalanceDays,
        decimal AlreadyEncachedDays,
        decimal EligibleDays,
        decimal EncashableDays,
        string? SalaryBasis,
        decimal? DayDivisor,
        decimal? DailyRate,
        decimal SuggestedAmount,
        decimal AppliedAmount,
        string Eligibility,
        string Explanation,
        string Formula);

    public sealed record StatutoryAssessment(
        string Code,
        string Name,
        decimal Amount,
        bool IsEmployeeDeduction,
        string Eligibility,
        string Explanation);

    public static bool IsEmployeeStatutoryCode(string? code) =>
        !string.IsNullOrWhiteSpace(code)
        && EmployeeStatutoryCodes.Any(item => item.Equals(code, StringComparison.OrdinalIgnoreCase));

    public static EncashmentPolicyInput? SelectPolicy(
        IEnumerable<EncashmentPolicyInput> policies,
        long leaveTypeId)
    {
        var list = policies.ToList();
        return list.FirstOrDefault(item => item.LeaveTypeId == leaveTypeId)
               ?? list.FirstOrDefault(item => item.LeaveTypeId is null);
    }

    public static EncashmentAssessment AssessLeaveType(
        LeaveBalanceInput balance,
        EncashmentPolicyInput? policy,
        decimal masterSalary,
        decimal basicSalary)
    {
        if (!balance.IsEncashable || !balance.IsPaid)
        {
            return new EncashmentAssessment(
                balance.LeaveTypePublicId, balance.LeaveTypeId, balance.LeaveTypeCode, balance.LeaveTypeName,
                balance.RemainingDays, balance.AlreadyEncashmentDays, 0, 0, null, null, null, 0, 0,
                FinalSettlementRecoveryRules.Excluded,
                "Leave type is not encashable or not paid.",
                "n/a");
        }

        var remaining = Math.Max(0, balance.RemainingDays);
        var afterPrior = Math.Max(0, remaining - Math.Max(0, balance.AlreadyEncashmentDays));
        if (afterPrior <= 0)
        {
            return new EncashmentAssessment(
                balance.LeaveTypePublicId, balance.LeaveTypeId, balance.LeaveTypeCode, balance.LeaveTypeName,
                remaining, balance.AlreadyEncashmentDays, 0, 0, null, null, null, 0, 0,
                FinalSettlementRecoveryRules.AlreadyPaid,
                "No encashable days remain after prior LeaveEncashment records (Pending/Approved/Paid).",
                "remaining - priorEncashment <= 0");
        }

        var capped = afterPrior;
        if (policy?.MaxEncashableDays is decimal maxDays && maxDays >= 0)
            capped = Math.Min(capped, maxDays);

        if (policy is null || policy.DayDivisor <= 0)
        {
            return new EncashmentAssessment(
                balance.LeaveTypePublicId, balance.LeaveTypeId, balance.LeaveTypeCode, balance.LeaveTypeName,
                remaining, balance.AlreadyEncashmentDays, afterPrior, capped, null, null, null, 0, 0,
                FinalSettlementRecoveryRules.RequiresHrReview,
                "Encashable days assessed from LeaveBalance, but no active LeaveEncashmentSettlementPolicy (salary basis / day divisor) is configured. Amount requires HR review.",
                $"encashableDays={capped}; policy missing");
        }

        var basisLabel = NormalizeSalaryBasis(policy.SalaryBasis);
        var basisAmount = basisLabel == SalaryBasisBasic ? basicSalary : masterSalary;
        if (basisAmount <= 0)
        {
            return new EncashmentAssessment(
                balance.LeaveTypePublicId, balance.LeaveTypeId, balance.LeaveTypeCode, balance.LeaveTypeName,
                remaining, balance.AlreadyEncashmentDays, afterPrior, capped,
                basisLabel, policy.DayDivisor, null, 0, 0,
                FinalSettlementRecoveryRules.RequiresHrReview,
                $"Policy salary basis '{basisLabel}' resolved to zero. Encashment amount requires HR review.",
                $"{basisLabel} / {policy.DayDivisor} × {capped}");
        }

        var daily = RoundMoney(basisAmount / policy.DayDivisor, policy.RoundDecimals + 4);
        var amount = RoundMoney(daily * capped, policy.RoundDecimals);
        var formula = $"{basisLabel}({basisAmount:0.##}) / {policy.DayDivisor:0.####} × {capped:0.##} = {amount:0.##}";

        return new EncashmentAssessment(
            balance.LeaveTypePublicId, balance.LeaveTypeId, balance.LeaveTypeCode, balance.LeaveTypeName,
            remaining, balance.AlreadyEncashmentDays, afterPrior, capped,
            basisLabel, policy.DayDivisor, daily, amount, amount,
            FinalSettlementRecoveryRules.Eligible,
            "Leave encashment calculated from LeaveBalance and company encashment settlement policy.",
            formula);
    }

    public static StatutoryAssessment MapStatutoryLine(string code, string name, decimal amount, string componentType)
    {
        if (amount <= 0)
        {
            return new StatutoryAssessment(code, name, 0, false, FinalSettlementRecoveryRules.Excluded, "Zero statutory amount.");
        }

        if (componentType.Equals("Employer", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Employer", StringComparison.OrdinalIgnoreCase))
        {
            return new StatutoryAssessment(
                code, name, amount, false, FinalSettlementRecoveryRules.Excluded,
                "Employer contribution excluded from employee settlement deductions.");
        }

        if (!IsEmployeeStatutoryCode(code))
        {
            return new StatutoryAssessment(
                code, name, amount, false, FinalSettlementRecoveryRules.RequiresHrReview,
                $"Component '{code}' is not a recognized employee statutory code (PF/ESI/PT/TDS). HR/Finance review required.");
        }

        return new StatutoryAssessment(
            code, name, amount, true, FinalSettlementRecoveryRules.Eligible,
            "Employee statutory deduction from payroll engine for the eligible F&F salary period (pending_salary uses GrossEarnings — not double-counted).");
    }

    public static decimal SumEligibleStatutory(IEnumerable<StatutoryAssessment> items) =>
        items.Where(item => item.IsEmployeeDeduction && item.Eligibility == FinalSettlementRecoveryRules.Eligible)
            .Sum(item => item.Amount);

    public static decimal SumEligibleEncashment(IEnumerable<EncashmentAssessment> items) =>
        items.Where(item => item.Eligibility == FinalSettlementRecoveryRules.Eligible)
            .Sum(item => item.AppliedAmount);

    public static string NormalizeSalaryBasis(string? value) =>
        string.Equals(value?.Trim(), SalaryBasisBasic, StringComparison.OrdinalIgnoreCase)
            ? SalaryBasisBasic
            : SalaryBasisMaster;

    public static void EnsurePolicyDivisor(decimal dayDivisor)
    {
        if (dayDivisor <= 0)
            throw new ProfileRuleException("Leave encashment day divisor must be greater than zero.");
    }

    static decimal RoundMoney(decimal value, int decimals)
    {
        if (decimals < 0) decimals = 0;
        if (decimals > 6) decimals = 6;
        return Math.Round(value, decimals, MidpointRounding.AwayFromZero);
    }
}
