#nullable enable
using System.Globalization;
using System.Text.Json;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;

/// <summary>
/// India PT-TN half-yearly installment engine for Global Payroll.
/// PT wage = Basic + HRA + SPECIAL; liability from configured slabs;
/// months 1–5 use FLOOR(liability / 6); month 6 takes the exact remainder.
/// Does not modify India V1 <see cref="PtHalfYearlyCalculator"/>.
/// </summary>
public static class GlobalPayrollIndiaPtHalfYearly
{
    public const string FormulaCode = "PT_EE_TN";
    public const string MappedStatutoryRuleCode = "PT-TN";
    public const int MonthsInHalfYear = 6;

    public const string ExpressionPreview =
        "PT monthly installment from half-yearly slab: "
        + "FLOOR(Liability/6) for months 1-5; remainder in month 6 "
        + "(PT wage = Basic + HRA + SPECIAL; Apr-Sep / Oct-Mar)";

    public sealed record PtSlab(decimal Min, decimal? Max, decimal Amount);

    public sealed record PtPeriodState(
        string AssessmentPeriodKey,
        decimal CumulativePtWage,
        decimal TotalDeducted,
        decimal HalfYearlyLiability,
        decimal SelectedSlabAmount,
        IReadOnlyList<string> ProcessedMonthKeys,
        string? LedgerJson = null);

    public sealed record PtMonthResult(
        string AssessmentPeriodKey,
        DateOnly PeriodStart,
        DateOnly PeriodEnd,
        int MonthIndexInPeriod,
        int MonthsRemainingIncludingCurrent,
        decimal MonthlyPtWage,
        decimal HalfYearlyAccumulatedWage,
        decimal SelectedSlabAmount,
        decimal HalfYearlyLiability,
        decimal MonthlyInstallmentBase,
        decimal MonthlyDeduction,
        decimal AlreadyDeductedBefore,
        decimal RemainingLiabilityAfter,
        bool IsDuplicateMonth,
        string MonthAction,
        string? Notes);

    public static bool IsPtRule(string? code, string? ruleType)
    {
        if (!string.IsNullOrWhiteSpace(ruleType))
            return ruleType.Contains("PT", StringComparison.OrdinalIgnoreCase)
                && !ruleType.Contains("PF", StringComparison.OrdinalIgnoreCase);
        return !string.IsNullOrWhiteSpace(code)
            && code.Contains("PT", StringComparison.OrdinalIgnoreCase)
            && !code.Contains("PF", StringComparison.OrdinalIgnoreCase);
    }

    public static decimal MonthlyPtWage(decimal basic, decimal hra, decimal special) =>
        Math.Max(0m, basic) + Math.Max(0m, hra) + Math.Max(0m, special);

    public static decimal MonthlyPtWageFromContext(IReadOnlyDictionary<string, decimal> context) =>
        MonthlyPtWage(
            Resolve(context, "Salary.Basic", "BASIC", "BASIC_SALARY"),
            Resolve(context, "Component.HRA", "HRA", "Salary.HRA"),
            Resolve(context, "Component.SPECIAL", "SPECIAL", "Salary.SpecialAllowance"));

    static decimal Resolve(IReadOnlyDictionary<string, decimal> context, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (context.TryGetValue(key, out var value))
                return Math.Max(0m, value);
        }
        return 0m;
    }

    public static decimal FloorInstallment(decimal halfYearlyLiability) =>
        halfYearlyLiability <= 0m
            ? 0m
            : Math.Floor(halfYearlyLiability / MonthsInHalfYear);

    public static IReadOnlyList<PtSlab> ParseSlabs(string? slabsJson, string? ratesJson = null)
    {
        var list = new List<PtSlab>();
        if (!string.IsNullOrWhiteSpace(slabsJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(slabsJson);
                if (doc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (var el in doc.RootElement.EnumerateArray())
                    {
                        var min = ReadDecimal(el, "min") ?? 0m;
                        var max = ReadDecimal(el, "max");
                        var amount = ReadDecimal(el, "amount");
                        if (amount is null && el.TryGetProperty("raw", out var raw)
                            && raw.ValueKind == JsonValueKind.String)
                        {
                            var parsed = ParseBandsCsvSegment(raw.GetString());
                            if (parsed is { } p)
                                list.Add(p);
                            continue;
                        }
                        if (amount is decimal amt)
                            list.Add(new PtSlab(min, max, amt));
                    }
                }
            }
            catch (JsonException)
            {
                // fall through to bandsCsv / legacy
            }
        }

        if (list.Count == 0 && !string.IsNullOrWhiteSpace(ratesJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(ratesJson);
                if (doc.RootElement.TryGetProperty("bandsCsv", out var bands)
                    && bands.ValueKind == JsonValueKind.String)
                {
                    foreach (var segment in (bands.GetString() ?? "")
                        .Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    {
                        var parsed = ParseBandsCsvSegment(segment);
                        if (parsed is { } p)
                            list.Add(p);
                    }
                }
            }
            catch (JsonException)
            {
                // ignore
            }
        }

        return list;
    }

    static PtSlab? ParseBandsCsvSegment(string? segment)
    {
        if (string.IsNullOrWhiteSpace(segment)) return null;
        var parts = segment.Split(':');
        if (parts.Length < 3) return null;
        if (!decimal.TryParse(parts[0], NumberStyles.Number, CultureInfo.InvariantCulture, out var min))
            return null;
        decimal? max = string.IsNullOrWhiteSpace(parts[1])
            ? null
            : decimal.TryParse(parts[1], NumberStyles.Number, CultureInfo.InvariantCulture, out var m) ? m : null;
        if (!decimal.TryParse(parts[2], NumberStyles.Number, CultureInfo.InvariantCulture, out var amount))
            return null;
        return new PtSlab(min, max, amount);
    }

    static decimal? ReadDecimal(JsonElement el, string name)
    {
        if (!el.TryGetProperty(name, out var prop) || prop.ValueKind == JsonValueKind.Null)
            return null;
        if (prop.ValueKind == JsonValueKind.Number && prop.TryGetDecimal(out var n))
            return n;
        if (prop.ValueKind == JsonValueKind.String
            && decimal.TryParse(prop.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var s))
            return s;
        return null;
    }

    public static decimal ResolveLiability(IReadOnlyList<PtSlab> slabs, decimal cumulativeWage, decimal? fallbackFixed = null)
    {
        var wage = Math.Max(0m, cumulativeWage);
        foreach (var slab in slabs)
        {
            if (wage < slab.Min) continue;
            if (slab.Max is decimal max && wage > max) continue;
            return Round2(slab.Amount);
        }
        if (slabs.Count > 0)
            return 0m;
        return Round2(fallbackFixed ?? 0m);
    }

    public static PtMonthResult Calculate(
        DateOnly payrollPeriodStart,
        decimal monthlyPtWage,
        PtPeriodState? prior,
        IReadOnlyList<PtSlab> slabs,
        decimal? fallbackFixed = null,
        string? ratesJson = null,
        bool allowOverpaymentCredit = true)
    {
        var policy = PtPolicy.Parse(ExtractConditionsJson(ratesJson));
        if (!policy.IsHalfYearly)
        {
            var legacyWage = Math.Max(0m, monthlyPtWage);
            var amount = slabs.Count > 0
                ? ResolveLiability(slabs, legacyWage, fallbackFixed)
                : Round2(fallbackFixed ?? 0m);
            return new PtMonthResult(
                AssessmentPeriodKey: $"{payrollPeriodStart:yyyy-MM}",
                PeriodStart: new DateOnly(payrollPeriodStart.Year, payrollPeriodStart.Month, 1),
                PeriodEnd: new DateOnly(
                    payrollPeriodStart.Year,
                    payrollPeriodStart.Month,
                    DateTime.DaysInMonth(payrollPeriodStart.Year, payrollPeriodStart.Month)),
                MonthIndexInPeriod: 1,
                MonthsRemainingIncludingCurrent: 1,
                MonthlyPtWage: legacyWage,
                HalfYearlyAccumulatedWage: legacyWage,
                SelectedSlabAmount: amount,
                HalfYearlyLiability: amount,
                MonthlyInstallmentBase: amount,
                MonthlyDeduction: amount,
                AlreadyDeductedBefore: 0m,
                RemainingLiabilityAfter: 0m,
                IsDuplicateMonth: false,
                MonthAction: "LegacyMonthly",
                Notes: "PT half-yearly method not enabled; using configured monthly/fixed amount.");
        }

        var (periodStart, periodEnd, periodKey) = PtHalfYearlyCalculator.ResolveAssessmentPeriod(
            payrollPeriodStart.Year,
            payrollPeriodStart.Month,
            policy);

        var monthKey = $"{payrollPeriodStart:yyyy-MM}";
        var processed = prior?.ProcessedMonthKeys ?? Array.Empty<string>();
        var isDuplicate = processed.Any(m => string.Equals(m, monthKey, StringComparison.OrdinalIgnoreCase));
        if (isDuplicate)
        {
            var already = prior?.TotalDeducted ?? 0m;
            var liabilityDup = prior?.HalfYearlyLiability ?? 0m;
            return new PtMonthResult(
                periodKey,
                periodStart,
                periodEnd,
                MonthIndex(periodStart, payrollPeriodStart),
                MonthsRemaining(payrollPeriodStart, periodEnd),
                Math.Max(0m, monthlyPtWage),
                prior?.CumulativePtWage ?? Math.Max(0m, monthlyPtWage),
                prior?.SelectedSlabAmount ?? 0m,
                liabilityDup,
                FloorInstallment(liabilityDup),
                MonthlyDeduction: 0m,
                AlreadyDeductedBefore: already,
                RemainingLiabilityAfter: Math.Max(0m, liabilityDup - already),
                IsDuplicateMonth: true,
                MonthAction: "DuplicateSkip",
                Notes: $"PT already processed for {monthKey}; skipping duplicate deduction.");
        }

        static bool SamePeriod(PtPeriodState state, string key) =>
            string.IsNullOrWhiteSpace(state.AssessmentPeriodKey)
            || string.Equals(state.AssessmentPeriodKey, key, StringComparison.OrdinalIgnoreCase);

        var priorCumulative = prior is { } p && SamePeriod(p, periodKey) ? p.CumulativePtWage : 0m;
        var priorDeducted = prior is { } p2 && SamePeriod(p2, periodKey) ? p2.TotalDeducted : 0m;

        var wage = Math.Max(0m, monthlyPtWage);
        var cumulative = Round2(priorCumulative + wage);
        var liability = ResolveLiability(slabs, cumulative, fallbackFixed);
        var installment = FloorInstallment(liability);
        var monthIndex = MonthIndex(periodStart, payrollPeriodStart);
        var remainingMonths = MonthsRemaining(payrollPeriodStart, periodEnd);
        var isLast = remainingMonths <= 1;
        var remainingBefore = Round2(liability - priorDeducted);

        decimal deduction;
        string action;
        string notes;
        if (liability <= 0m)
        {
            if (priorDeducted > 0m && isLast && allowOverpaymentCredit)
            {
                deduction = Round2(-priorDeducted);
                action = "CreditRefund";
                notes = "Slab liability is zero; refunding prior PT advances in the reconciliation month.";
            }
            else
            {
                deduction = 0m;
                action = "ZeroLiability";
                notes = "No PT slab applies for the accumulated wage.";
            }
        }
        else if (remainingBefore <= 0m)
        {
            deduction = 0m;
            action = "AlreadySatisfied";
            notes = "Half-yearly PT liability already fully deducted; no further installment this month.";
        }
        else if (isLast)
        {
            deduction = remainingBefore;
            action = "Reconciliation";
            notes = "Sixth month: exact remaining balance after prior installments.";
        }
        else
        {
            // Recalculate installment from current liability; never exceed remaining.
            deduction = Round2(Math.Min(installment, remainingBefore));
            action = "Installment";
            notes = $"Month {monthIndex}/{MonthsInHalfYear}: FLOOR(liability/{MonthsInHalfYear}) capped by remaining liability.";
        }

        var after = Round2(priorDeducted + deduction);
        var remainingAfter = Round2(liability - Math.Max(0m, after));
        if (deduction < 0m)
            remainingAfter = 0m;

        return new PtMonthResult(
            periodKey,
            periodStart,
            periodEnd,
            monthIndex,
            remainingMonths,
            wage,
            cumulative,
            liability,
            liability,
            installment,
            deduction,
            priorDeducted,
            remainingAfter,
            false,
            action,
            notes);
    }

    public static PtPeriodState ApplyResult(PtPeriodState? prior, PtMonthResult result, DateOnly payrollPeriodStart)
    {
        var monthKey = $"{payrollPeriodStart:yyyy-MM}";
        var processed = new List<string>(
            prior is { } p && string.Equals(p.AssessmentPeriodKey, result.AssessmentPeriodKey, StringComparison.OrdinalIgnoreCase)
                ? p.ProcessedMonthKeys
                : Array.Empty<string>());
        if (!result.IsDuplicateMonth && !processed.Contains(monthKey, StringComparer.OrdinalIgnoreCase))
            processed.Add(monthKey);

        var ledgerEntry = new Dictionary<string, object?>
        {
            ["month"] = monthKey,
            ["monthlyPtWage"] = result.MonthlyPtWage,
            ["accumulatedWage"] = result.HalfYearlyAccumulatedWage,
            ["selectedSlab"] = result.SelectedSlabAmount,
            ["liability"] = result.HalfYearlyLiability,
            ["deduction"] = result.MonthlyDeduction,
            ["remaining"] = result.RemainingLiabilityAfter,
            ["action"] = result.MonthAction,
        };

        var ledgerList = new List<Dictionary<string, object?>>();
        if (prior?.LedgerJson is string json
            && string.Equals(prior.AssessmentPeriodKey, result.AssessmentPeriodKey, StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var existing = JsonSerializer.Deserialize<List<Dictionary<string, object?>>>(json);
                if (existing is not null)
                    ledgerList.AddRange(existing.Where(e =>
                        !string.Equals(Convert.ToString(e.GetValueOrDefault("month")), monthKey, StringComparison.OrdinalIgnoreCase)));
            }
            catch (JsonException)
            {
                // start fresh ledger for period
            }
        }

        if (!result.IsDuplicateMonth)
            ledgerList.Add(ledgerEntry);

        var totalDeducted = result.IsDuplicateMonth
            ? (prior?.TotalDeducted ?? 0m)
            : Round2((prior is { } pr
                && string.Equals(pr.AssessmentPeriodKey, result.AssessmentPeriodKey, StringComparison.OrdinalIgnoreCase)
                    ? pr.TotalDeducted
                    : 0m) + Math.Max(0m, result.MonthlyDeduction));

        // Credits reduce total deducted.
        if (!result.IsDuplicateMonth && result.MonthlyDeduction < 0m)
            totalDeducted = Round2(Math.Max(0m, totalDeducted + result.MonthlyDeduction));

        return new PtPeriodState(
            result.AssessmentPeriodKey,
            result.HalfYearlyAccumulatedWage,
            totalDeducted,
            result.HalfYearlyLiability,
            result.SelectedSlabAmount,
            processed,
            JsonSerializer.Serialize(ledgerList));
    }

    public static FormulaTestRunBreakdownDto BuildTestRunBreakdown(PtMonthResult result) =>
        new(
            EligibleWage: result.MonthlyPtWage,
            Eligible: result.HalfYearlyLiability > 0m ? 1m : 0m,
            EmployeeContribution: result.MonthlyDeduction,
            EmployerContribution: 0m,
            Notes: result.Notes,
            HalfYearlyAccumulatedWage: result.HalfYearlyAccumulatedWage,
            SelectedSlabAmount: result.SelectedSlabAmount,
            HalfYearlyLiability: result.HalfYearlyLiability,
            MonthlyDeduction: result.MonthlyDeduction,
            RemainingLiability: result.RemainingLiabilityAfter,
            AssessmentPeriodKey: result.AssessmentPeriodKey,
            MonthAction: result.MonthAction);

    public static FormulaNode BuildEmployeePtAstPlaceholder() =>
        // Documented AST: monthly installment base from Config.PT.HalfYearlyLiability.
        // Runtime payroll uses Calculate() with persisted period state (AST alone cannot accrue).
        FormulaAstFactory.If(
            FormulaAstFactory.Binary(
                ">=",
                FormulaAstFactory.Var("Config.PT.IsReconciliationMonth"),
                FormulaAstFactory.Number(1m)),
            FormulaAstFactory.Var("Config.PT.RemainingLiability"),
            FormulaAstFactory.Call(
                "Min",
                FormulaAstFactory.Var("Config.PT.MonthlyInstallment"),
                FormulaAstFactory.Var("Config.PT.RemainingLiability")));

    public static string SerializeEmployeePtAst() =>
        FormulaNode.Serialize(BuildEmployeePtAstPlaceholder());

    public static string DefaultCompanySlabsJson()
    {
        var slabs = ParseSlabs(null, JsonSerializer.Serialize(new
        {
            bandsCsv = PtPolicy.CompanyBandsCsv,
        }));
        // Prefer structured JSON array for gp.StatutoryRuleVersion.SlabsJson
        var payload = slabs.Select(s => new Dictionary<string, object?>
        {
            ["min"] = s.Min,
            ["max"] = s.Max,
            ["amount"] = s.Amount,
        }).ToList();
        return JsonSerializer.Serialize(payload);
    }

    public static string DefaultHalfYearlyRatesJson()
    {
        var conditions = JsonSerializer.Deserialize<Dictionary<string, object?>>(
            PtPolicy.DefaultHalfYearlyConditionsJson()) ?? new Dictionary<string, object?>();
        // Prefer dynamic FLOOR(liability/6); keep monthlyAdvanceAmount only as documentation fallback.
        conditions["distributionMethod"] = "FloorLiabilityDividedBySix";
        conditions["bandsCsv"] = PtPolicy.CompanyBandsCsv;
        return JsonSerializer.Serialize(conditions);
    }

    static string? ExtractConditionsJson(string? ratesJson)
    {
        if (string.IsNullOrWhiteSpace(ratesJson))
            return PtPolicy.DefaultHalfYearlyConditionsJson();
        try
        {
            using var doc = JsonDocument.Parse(ratesJson);
            if (doc.RootElement.TryGetProperty("calculationMethod", out _))
                return ratesJson;
            // Wrap when RatesJson is a bag without calculationMethod — enable half-yearly by default for PT-TN.
            var merged = JsonSerializer.Deserialize<Dictionary<string, object?>>(
                PtPolicy.DefaultHalfYearlyConditionsJson()) ?? new Dictionary<string, object?>();
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                merged[prop.Name] = prop.Value.ValueKind switch
                {
                    JsonValueKind.String => prop.Value.GetString(),
                    JsonValueKind.Number => prop.Value.TryGetDecimal(out var d) ? d : prop.Value.GetDouble(),
                    JsonValueKind.True => true,
                    JsonValueKind.False => false,
                    _ => prop.Value.GetRawText(),
                };
            }
            merged["distributionMethod"] = "FloorLiabilityDividedBySix";
            return JsonSerializer.Serialize(merged);
        }
        catch
        {
            return PtPolicy.DefaultHalfYearlyConditionsJson();
        }
    }

    static int MonthIndex(DateOnly periodStart, DateOnly payrollMonth)
    {
        var cursor = new DateOnly(periodStart.Year, periodStart.Month, 1);
        var target = new DateOnly(payrollMonth.Year, payrollMonth.Month, 1);
        var index = 1;
        while (cursor < target && index < 24)
        {
            cursor = cursor.AddMonths(1);
            index++;
        }
        return index;
    }

    static int MonthsRemaining(DateOnly payrollMonth, DateOnly periodEnd)
    {
        var cursor = new DateOnly(payrollMonth.Year, payrollMonth.Month, 1);
        var end = new DateOnly(periodEnd.Year, periodEnd.Month, 1);
        var count = 0;
        while (cursor <= end && count < 24)
        {
            count++;
            cursor = cursor.AddMonths(1);
        }
        return Math.Max(1, count);
    }

    static decimal Round2(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
