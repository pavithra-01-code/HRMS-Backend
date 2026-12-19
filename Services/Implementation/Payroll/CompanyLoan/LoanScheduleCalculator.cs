#nullable enable
namespace Hrms.Services.Implementation.Payroll.CompanyLoan;

public sealed record LoanScheduleLine(
    int InstallmentNumber,
    DateOnly DueDate,
    decimal PrincipalDue,
    decimal InterestDue,
    decimal TotalDue,
    decimal ClosingPrincipal);

public static class LoanScheduleCalculator
{
    public const string InterestFreeEqualPrincipal = "InterestFreeEqualPrincipal";
    public const string ReducingBalanceEmi = "ReducingBalanceEmi";
    public const string FlatInterest = "FlatInterest";
    public const string ComponentCode = "LOAN_EMI";
    public const string ComponentName = "Company Loan EMI";

    /// <summary>
    /// Interest-free equal principal. Final installment absorbs rounding residue so sum(principal)=P.
    /// Example: 500000 / 20 = 25000 each month.
    /// </summary>
    public static IReadOnlyList<LoanScheduleLine> BuildInterestFreeEqualPrincipal(
        decimal principal,
        int tenureMonths,
        DateOnly firstDueDate)
    {
        if (principal <= 0) throw new ArgumentOutOfRangeException(nameof(principal));
        if (tenureMonths <= 0) throw new ArgumentOutOfRangeException(nameof(tenureMonths));

        var baseInstallment = Math.Round(principal / tenureMonths, 2, MidpointRounding.AwayFromZero);
        var lines = new List<LoanScheduleLine>(tenureMonths);
        var remaining = principal;
        for (var i = 1; i <= tenureMonths; i++)
        {
            var principalDue = i == tenureMonths
                ? remaining
                : Math.Min(baseInstallment, remaining);
            remaining = Math.Round(remaining - principalDue, 2, MidpointRounding.AwayFromZero);
            lines.Add(new LoanScheduleLine(
                i,
                firstDueDate.AddMonths(i - 1),
                principalDue,
                0m,
                principalDue,
                Math.Max(0, remaining)));
        }

        return lines;
    }

    /// <summary>
    /// Flat interest (policy-explicit only): total interest = P × annualRate% × tenure/12;
    /// equal principal + equal interest shares; final installment absorbs rounding.
    /// Distinct from reducing-balance EMI.
    /// </summary>
    public static IReadOnlyList<LoanScheduleLine> BuildFlatInterest(
        decimal principal,
        int tenureMonths,
        decimal annualRatePercent,
        DateOnly firstDueDate)
    {
        if (principal <= 0) throw new ArgumentOutOfRangeException(nameof(principal));
        if (tenureMonths <= 0) throw new ArgumentOutOfRangeException(nameof(tenureMonths));
        if (annualRatePercent < 0) throw new ArgumentOutOfRangeException(nameof(annualRatePercent));
        if (annualRatePercent == 0)
            return BuildInterestFreeEqualPrincipal(principal, tenureMonths, firstDueDate);

        var totalInterest = Math.Round(principal * annualRatePercent / 100m * tenureMonths / 12m, 2, MidpointRounding.AwayFromZero);
        var basePrincipal = Math.Round(principal / tenureMonths, 2, MidpointRounding.AwayFromZero);
        var baseInterest = Math.Round(totalInterest / tenureMonths, 2, MidpointRounding.AwayFromZero);
        var lines = new List<LoanScheduleLine>(tenureMonths);
        var remainingPrincipal = principal;
        var remainingInterest = totalInterest;
        for (var i = 1; i <= tenureMonths; i++)
        {
            var principalDue = i == tenureMonths ? remainingPrincipal : Math.Min(basePrincipal, remainingPrincipal);
            var interestDue = i == tenureMonths ? remainingInterest : Math.Min(baseInterest, remainingInterest);
            remainingPrincipal = Math.Round(remainingPrincipal - principalDue, 2, MidpointRounding.AwayFromZero);
            remainingInterest = Math.Round(remainingInterest - interestDue, 2, MidpointRounding.AwayFromZero);
            lines.Add(new LoanScheduleLine(
                i,
                firstDueDate.AddMonths(i - 1),
                principalDue,
                interestDue,
                Math.Round(principalDue + interestDue, 2, MidpointRounding.AwayFromZero),
                Math.Max(0, remainingPrincipal)));
        }

        return lines;
    }

    public static IReadOnlyList<LoanScheduleLine> BuildByMethod(
        string? interestMethod,
        decimal principal,
        int tenureMonths,
        decimal annualRatePercent,
        DateOnly firstDueDate)
    {
        var method = interestMethod ?? InterestFreeEqualPrincipal;
        if (method.Equals(ReducingBalanceEmi, StringComparison.OrdinalIgnoreCase) ||
            method.Equals("ReducingBalance", StringComparison.OrdinalIgnoreCase) ||
            method.Equals("Reducing Balance", StringComparison.OrdinalIgnoreCase))
            return BuildReducingBalanceEmi(principal, tenureMonths, annualRatePercent, firstDueDate);
        if (method.Equals(FlatInterest, StringComparison.OrdinalIgnoreCase) ||
            method.Equals("FlatRate", StringComparison.OrdinalIgnoreCase) ||
            method.Equals("Flat Rate", StringComparison.OrdinalIgnoreCase))
            return BuildFlatInterest(principal, tenureMonths, annualRatePercent, firstDueDate);
        return BuildInterestFreeEqualPrincipal(principal, tenureMonths, firstDueDate);
    }

    /// <summary>Reducing-balance EMI: EMI = P * i * (1+i)^n / ((1+i)^n - 1) with monthly rate i.</summary>
    public static IReadOnlyList<LoanScheduleLine> BuildReducingBalanceEmi(
        decimal principal,
        int tenureMonths,
        decimal annualRatePercent,
        DateOnly firstDueDate)
    {
        if (principal <= 0) throw new ArgumentOutOfRangeException(nameof(principal));
        if (tenureMonths <= 0) throw new ArgumentOutOfRangeException(nameof(tenureMonths));
        if (annualRatePercent < 0) throw new ArgumentOutOfRangeException(nameof(annualRatePercent));
        if (annualRatePercent == 0)
            return BuildInterestFreeEqualPrincipal(principal, tenureMonths, firstDueDate);

        var monthlyRate = annualRatePercent / 100m / 12m;
        var factor = Pow(1m + monthlyRate, tenureMonths);
        var emi = Math.Round(principal * monthlyRate * factor / (factor - 1m), 2, MidpointRounding.AwayFromZero);
        var lines = new List<LoanScheduleLine>(tenureMonths);
        var remaining = principal;
        for (var i = 1; i <= tenureMonths; i++)
        {
            var interest = Math.Round(remaining * monthlyRate, 2, MidpointRounding.AwayFromZero);
            var principalDue = i == tenureMonths
                ? remaining
                : Math.Min(Math.Round(emi - interest, 2, MidpointRounding.AwayFromZero), remaining);
            var total = Math.Round(principalDue + interest, 2, MidpointRounding.AwayFromZero);
            remaining = Math.Round(remaining - principalDue, 2, MidpointRounding.AwayFromZero);
            lines.Add(new LoanScheduleLine(
                i,
                firstDueDate.AddMonths(i - 1),
                principalDue,
                interest,
                total,
                Math.Max(0, remaining)));
        }

        return lines;
    }

    /// <summary>
    /// Recoverable amount = min(scheduledDue, outstanding, capacity, consent, policy, availableNetPay).
    /// Never returns more than availableNetPay; never invents a universal 50% cap.
    /// </summary>
    public static decimal ComputeRecoverableAmount(
        decimal scheduledDue,
        decimal outstandingRecoverable,
        decimal? statutoryCapacity,
        decimal? consentLimit,
        decimal? policyLimit,
        decimal availableNetPay)
    {
        var amount = scheduledDue;
        amount = Math.Min(amount, Math.Max(0, outstandingRecoverable));
        if (statutoryCapacity is decimal s) amount = Math.Min(amount, Math.Max(0, s));
        if (consentLimit is decimal c) amount = Math.Min(amount, Math.Max(0, c));
        if (policyLimit is decimal p) amount = Math.Min(amount, Math.Max(0, p));
        amount = Math.Min(amount, Math.Max(0, availableNetPay));
        return Math.Round(Math.Max(0, amount), 2, MidpointRounding.AwayFromZero);
    }

    public static string IdempotencyKey(long loanId, long payrollLineId, long? scheduleId, string transactionType) =>
        $"loan:{loanId}:line:{payrollLineId}:sched:{scheduleId?.ToString() ?? "none"}:type:{transactionType}";

    static decimal Pow(decimal value, int power)
    {
        decimal result = 1m;
        for (var i = 0; i < power; i++)
            result *= value;
        return result;
    }
}
