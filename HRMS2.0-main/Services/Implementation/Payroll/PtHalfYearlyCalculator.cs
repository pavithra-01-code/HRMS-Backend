namespace Hrms.Services.Implementation.Payroll;

/// <summary>Resolves assessment windows and computes half-yearly PT advances / reconciliations.</summary>
public static class PtHalfYearlyCalculator
{
    public static (DateOnly Start, DateOnly End, string Key) ResolveAssessmentPeriod(int payrollYear, int payrollMonth, PtPolicy policy)
    {
        var p1 = ParsePeriodRange(policy.AssessmentPeriod1, fallbackStart: 4, fallbackEnd: 9);
        var p2 = ParsePeriodRange(policy.AssessmentPeriod2, fallbackStart: 10, fallbackEnd: 3);

        if (IsMonthInRange(payrollMonth, p1.StartMonth, p1.EndMonth))
        {
            var startYear = payrollYear;
            var endYear = p1.EndMonth >= p1.StartMonth ? payrollYear : payrollYear;
            // Apr-Sep stays in same calendar year for both ends.
            var start = new DateOnly(startYear, p1.StartMonth, 1);
            var end = new DateOnly(endYear, p1.EndMonth, DateTime.DaysInMonth(endYear, p1.EndMonth));
            return (start, end, $"{startYear}-H1");
        }

        // Period 2: Oct-Mar — Oct-Dec use payroll year as start; Jan-Mar use prior year as start.
        int periodStartYear;
        int periodEndYear;
        if (payrollMonth >= p2.StartMonth)
        {
            periodStartYear = payrollYear;
            periodEndYear = p2.EndMonth < p2.StartMonth ? payrollYear + 1 : payrollYear;
        }
        else
        {
            periodStartYear = payrollYear - 1;
            periodEndYear = payrollYear;
        }

        var p2Start = new DateOnly(periodStartYear, p2.StartMonth, 1);
        var p2End = new DateOnly(periodEndYear, p2.EndMonth, DateTime.DaysInMonth(periodEndYear, p2.EndMonth));
        return (p2Start, p2End, $"{periodStartYear}-H2");
    }

    public static bool IsAdvanceMonth(int month, PtPolicy policy) =>
        policy.AdvanceDeductionMonths.Contains(month);

    public static bool IsReconciliationMonth(int month, PtPolicy policy) =>
        policy.FinalAdjustmentMonths.Contains(month);

    public static PtCalculationSnapshot Calculate(
        StatutorySpec rule,
        PtPolicy policy,
        int payrollMonth,
        int payrollYear,
        decimal currentEarnedGross,
        PtRuntimeContext context,
        string? wageBaseMethodUsed)
    {
        var (periodStart, periodEnd, periodKey) = ResolveAssessmentPeriod(
            payrollYear > 0 ? payrollYear : DateTime.UtcNow.Year,
            payrollMonth,
            policy);

        var monthsConsidered = BuildMonthsConsidered(periodStart, periodEnd, context.JoinDate, context.TerminationDate, policy);
        var cumulative = Math.Max(0, context.PriorPeriodGross + currentEarnedGross);
        var liability = ResolveLiability(rule, cumulative);
        var prior = Math.Max(0, context.PriorPtDeducted);
        var advance = Math.Max(0, policy.MonthlyAdvanceAmount);
        var isReco = IsReconciliationMonth(payrollMonth, policy);
        var isAdvance = IsAdvanceMonth(payrollMonth, policy);

        if (!isReco && !isAdvance)
        {
            return new PtCalculationSnapshot(
                policy.CalculationMethod,
                periodKey,
                periodStart,
                periodEnd,
                context.JoinDate,
                monthsConsidered,
                currentEarnedGross,
                cumulative,
                liability,
                liability,
                advance,
                prior,
                0,
                0,
                0,
                "None",
                wageBaseMethodUsed,
                rule.RuleCode,
                "Skipped");
        }

        if (isAdvance && !isReco)
        {
            // Zero-pay / full-LOP month: do not create negative net by taking the advance.
            // Liability stays open (Deferred) and is recovered on a later paid advance month or reconciliation.
            if (policy.DeferAdvanceWhenZeroEarnedGross && currentEarnedGross <= 0m)
            {
                return new PtCalculationSnapshot(
                    policy.CalculationMethod,
                    periodKey,
                    periodStart,
                    periodEnd,
                    context.JoinDate,
                    monthsConsidered,
                    currentEarnedGross,
                    cumulative,
                    liability,
                    liability,
                    advance,
                    prior,
                    0,
                    0,
                    0,
                    "Deferred",
                    wageBaseMethodUsed,
                    rule.RuleCode,
                    "DeferredZeroPay");
            }

            // Catch up previously deferred advances when the employee has payable earnings again.
            var deferredCatchUp = Math.Max(0, context.PriorDeferredAdvances);
            var advanceDeduction = Round(advance + deferredCatchUp);
            return new PtCalculationSnapshot(
                policy.CalculationMethod,
                periodKey,
                periodStart,
                periodEnd,
                context.JoinDate,
                monthsConsidered,
                currentEarnedGross,
                cumulative,
                liability,
                liability,
                advance,
                prior,
                0,
                advanceDeduction,
                0,
                deferredCatchUp > 0 ? "AdvanceWithCatchUp" : "Advance",
                wageBaseMethodUsed,
                rule.RuleCode,
                deferredCatchUp > 0 ? "AdvanceCatchUp" : "Advance");
        }

        // Reconciliation month — Final Adjustment = Liability − Previous deductions.
        // Negative adjustment is an explained PT credit/refund (not a silent ignore).
        var adjustment = Round(liability - prior);
        if (adjustment < 0 && !policy.AllowOverpaymentAdjustment)
        {
            throw new InvalidOperationException(
                $"PT overpayment of {-adjustment:0.00} for period {periodKey} requires Allow Overpayment Adjustment to be enabled.");
        }

        var deduction = adjustment; // may be negative when refunding overpayment
        var credit = adjustment < 0 ? Round(-adjustment) : 0m;

        return new PtCalculationSnapshot(
            policy.CalculationMethod,
            periodKey,
            periodStart,
            periodEnd,
            context.JoinDate,
            monthsConsidered,
            currentEarnedGross,
            cumulative,
            liability,
            liability,
            advance,
            prior,
            adjustment,
            deduction,
            credit,
            "Reconciliation",
            wageBaseMethodUsed,
            rule.RuleCode,
            credit > 0 ? "Credited" : "Reconciled");
    }

    static decimal ResolveLiability(StatutorySpec rule, decimal cumulativeGross)
    {
        var bands = ParseBands(rule.BandsJson);
        if (bands.Count > 0)
        {
            foreach (var band in bands)
            {
                if (cumulativeGross < band.Min) continue;
                if (band.Max is decimal max && cumulativeGross > max) continue;
                return Round(band.Amount);
            }
            return 0;
        }
        if (rule.FixedAmount is decimal fixedAmount) return Round(fixedAmount);
        throw new InvalidOperationException($"{rule.RuleType} requires FixedAmount or income bands for half-yearly liability.");
    }

    static List<(decimal Min, decimal? Max, decimal Amount)> ParseBands(string? csv)
    {
        var result = new List<(decimal, decimal?, decimal)>();
        if (string.IsNullOrWhiteSpace(csv)) return result;
        foreach (var part in csv.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var bits = part.Split(':');
            if (bits.Length < 3) continue;
            if (!decimal.TryParse(bits[0], out var min)) continue;
            decimal? max = string.IsNullOrWhiteSpace(bits[1]) ? null : decimal.Parse(bits[1]);
            if (!decimal.TryParse(bits[2], out var amount)) continue;
            result.Add((min, max, amount));
        }
        return result;
    }

    static string BuildMonthsConsidered(DateOnly periodStart, DateOnly periodEnd, DateOnly? join, DateOnly? term, PtPolicy policy)
    {
        var months = new List<string>();
        for (var cursor = periodStart; cursor <= periodEnd; cursor = cursor.AddMonths(1))
        {
            var monthEnd = new DateOnly(cursor.Year, cursor.Month, DateTime.DaysInMonth(cursor.Year, cursor.Month));
            if (policy.EnableNewJoinerProration && join is DateOnly j && monthEnd < j) continue;
            if (term is DateOnly t && cursor > t) continue;
            months.Add($"{cursor:yyyy-MM}");
        }
        return string.Join(",", months);
    }

    static (int StartMonth, int EndMonth) ParsePeriodRange(string? text, int fallbackStart, int fallbackEnd)
    {
        if (string.IsNullOrWhiteSpace(text)) return (fallbackStart, fallbackEnd);
        var parts = text.Split('-', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 2) return (fallbackStart, fallbackEnd);
        if (!int.TryParse(parts[0], out var start) || start is < 1 or > 12) start = fallbackStart;
        if (!int.TryParse(parts[1], out var end) || end is < 1 or > 12) end = fallbackEnd;
        return (start, end);
    }

    static bool IsMonthInRange(int month, int start, int end) =>
        start <= end ? month >= start && month <= end : month >= start || month <= end;

    static decimal Round(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);
}
