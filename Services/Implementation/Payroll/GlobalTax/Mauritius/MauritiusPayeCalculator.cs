#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalTax.Mauritius;

/// <summary>
/// MRA cumulative PAYE methodology (Mauritius income year July–June).
/// Rates/thresholds come from <see cref="MauritiusPayeRuleSetConfig"/> — methods do not invent statutory values.
/// Does not post payroll, CSG, NSF, HRDC, or India/US tax.
/// </summary>
public static class MauritiusPayeCalculator
{
    public static MauritiusPayeCalculationResult Calculate(MauritiusPayeCalculationInput input)
    {
        var trace = new List<string>();
        var warnings = new List<string>();
        var errors = new List<string>();

        var rules = input.Rules;
        trace.Add($"MU PAYE cumulative — income year {rules.IncomeYearCode} ({rules.IncomeYearStart:yyyy-MM-dd}..{rules.IncomeYearEnd:yyyy-MM-dd}); source={rules.SourceUrl}");
        if (rules.RequiresMraReview)
            warnings.Add("RuleConfig RequiresMraReview=true — UAT/sandbox only until MRA/payroll specialist approval.");

        if (rules.ApprovalStatus is not (GlobalTaxRuleSetStatuses.Approved or GlobalTaxRuleSetStatuses.Active)
            && rules.ApprovalStatus != "ApprovedForUat")
        {
            if (rules.ApprovalStatus != GlobalTaxRuleSetStatuses.Draft || !input.IsPreview)
                errors.Add($"PAYE RuleConfig ApprovalStatus '{rules.ApprovalStatus}' is not Approved/Active.");
            else
                warnings.Add("Preview with Draft RuleConfig — blocked for production payroll; sandbox only.");
        }

        if (input.PeriodEnd < rules.IncomeYearStart || input.PeriodStart > rules.IncomeYearEnd)
            errors.Add("Payroll period is outside the configured Mauritius income year.");

        if (input.IsDailyPaid)
        {
            errors.Add("Daily-paid workers (pay after each day's work) are excluded from the PAYE system per MRA — do not run cumulative PAYE.");
            return Blocked(input, errors, warnings, trace);
        }

        var residencyKnown = input.IsResidentOverride is not null || input.Edf.PublicId is not null;
        if (!residencyKnown)
        {
            errors.Add("Tax residency unknown — provide authorized residency classification or valid EDF residency; do not infer from nationality.");
            return Blocked(input, errors, warnings, trace);
        }

        var isResident = input.IsResidentOverride ?? input.Edf.IsResident;
        trace.Add($"Residency={(isResident ? "Resident" : "NonResident")}; employee={input.EmployeeId}; company={input.CompanyId}");

        var (periodTaxable, periodBonus, periodDirector, periodGrossForFairShare) =
            ClassifyEmoluments(input.PeriodComponents, errors, trace);

        if (errors.Count > 0)
            return Blocked(input, errors, warnings, trace);

        // Director fees only (no employment emoluments): flat rate, ignore 38,462 threshold.
        if (input.IsDirectorFeesOnly || (periodDirector > 0 && periodTaxable == 0 && periodBonus == 0))
        {
            var rate = input.PreferDirectorOptional20 ? rules.DirectorOptionalRatePercent : rules.DirectorFlatRatePercent;
            var tax = RoundDown(periodDirector * rate / 100m);
            var fs = ComputeFairShareMonthly(periodDirector + periodTaxable + periodBonus, rules, input.PeriodEnd, trace, warnings);
            trace.Add($"Director-fees-only flat {rate:0.####}% on {periodDirector:0.00} → PAYE {tax:0}");
            return Result(input, "DirectorFee_Flat", isResident, false, periodTaxable, periodBonus, periodDirector,
                periodDirector, 0, false, 0, 0, periodDirector, tax, 0, tax, fs, periodGrossForFairShare, trace, warnings, errors, false, false);
        }

        // Monthly exemption for regular employment emoluments (not director-fee exception path).
        var periodEmolumentsForExemption = periodTaxable + periodBonus;
        if (periodEmolumentsForExemption <= rules.MonthlyExemptionThreshold
            && periodDirector == 0
            && !input.IsDirectorFeesOnly)
        {
            trace.Add($"Period emoluments {periodEmolumentsForExemption:0.00} ≤ monthly exemption {rules.MonthlyExemptionThreshold:0.00} — not subject to PAYE (MRA).");
            var fsExempt = ComputeFairShareMonthly(periodGrossForFairShare, rules, input.PeriodEnd, trace, warnings);
            return Result(input, "MonthlyExemption", isResident, input.Edf.IsValid, periodTaxable, periodBonus, periodDirector,
                input.PriorCumulativeEmoluments + periodEmolumentsForExemption, 0, false, 0, 0, 0, 0,
                input.PriorCommittedPaye, 0, fsExempt, periodGrossForFairShare, trace, warnings, errors, false, true);
        }

        // Missing / invalid EDF for resident: flat 15% (or 20% on request) when emoluments exceed threshold — PAYE Guide §5.9.
        var edfValid = isResident && input.Edf.IsValid && input.Edf.HasAnyClaim && input.Edf.IsDesignatedEdfEmployer;
        if (isResident && !edfValid)
        {
            warnings.Add("Missing/invalid EDF (or blank claim) — treated as no EDF per MRA; flat-rate withholding applies when emoluments exceed threshold.");
            var baseAmount = periodTaxable + periodBonus + periodDirector;
            var rate = input.Edf.PreferOptionalFlatRate20 ? rules.MissingEdfOptionalRatePercent : rules.MissingEdfFlatRatePercent;
            var tax = RoundDown(baseAmount * rate / 100m);
            var fs = ComputeFairShareMonthly(periodGrossForFairShare, rules, input.PeriodEnd, trace, warnings);
            trace.Add($"No valid EDF — flat {rate:0.####}% on {baseAmount:0.00} → PAYE {tax:0}");
            return Result(input, "MissingEdf_Flat", isResident, false, periodTaxable, periodBonus, periodDirector,
                input.PriorCumulativeEmoluments + baseAmount, 0, false, 0, 0, baseAmount, tax, 0, tax, fs, periodGrossForFairShare, trace, warnings, errors, false, false);
        }

        if (isResident && !input.Edf.IsDesignatedEdfEmployer)
            warnings.Add("Employee indicated another employer as EDF employer — reliefs not applied here (MRA one-employer EDF rule).");

        // Non-resident: no reliefs; gross emoluments for pay period = chargeable for pay period (cumulative of period gross).
        decimal annualReliefs = 0;
        if (isResident && edfValid)
        {
            annualReliefs = Math.Max(0, RoundMoney(input.Edf.TotalReliefsAnnual));
            trace.Add($"EDF valid; annual reliefs/deductions/allowances claimed={annualReliefs:0.00} (source EDF)");
        }
        else if (!isResident)
        {
            annualReliefs = 0;
            trace.Add("Non-resident — not entitled to reliefs, deductions and allowances; period gross = chargeable (MRA).");
        }

        var months = MauritiusIncomeYear.MonthsFromJulyInclusive(rules.IncomeYearStart, input.PeriodEnd);
        var countsAs13 = input.IncludesPrescribedBonus;
        var reliefMonths = countsAs13 ? months + 1 : months; // prescribed bonus month treated as 13th
        if (countsAs13)
            trace.Add("Prescribed end-of-year bonus present — month counts as 13th for relief allocation (MRA).");

        var monthlyRelief = annualReliefs <= 0 ? 0m : RoundMoney(annualReliefs / 13m);
        // Cumulative reliefs = monthly × months considered (incl. 13th when bonus).
        // When bonus paid separately, still allocate 1/13 for the bonus exercise (simplified to same cumulative model).
        var cumulativeReliefs = RoundMoney(monthlyRelief * reliefMonths);
        if (input.BonusPaidSeparately && input.IncludesPrescribedBonus)
            warnings.Add("Bonus paid separately from salary — MRA allows 1/13 (or weekly/fortnightly fractions) on the bonus payment; sandbox uses cumulative 13th-month model.");

        var periodTotal = periodTaxable + periodBonus + periodDirector;
        var cumulativeEmoluments = RoundMoney(input.PriorCumulativeEmoluments + periodTotal);
        var chargeable = Math.Max(0, RoundMoney(cumulativeEmoluments - cumulativeReliefs));
        trace.Add($"Months from July={months}; reliefMonths={reliefMonths}; 1/13 monthly relief={monthlyRelief:0.00}; cumulative reliefs={cumulativeReliefs:0.00}");
        trace.Add($"Prior emoluments={input.PriorCumulativeEmoluments:0.00}; period={periodTotal:0.00}; cumulative emoluments={cumulativeEmoluments:0.00}; chargeable={chargeable:0.00}");

        var cumulativeTax = ApplyProgressiveTax(chargeable, rules.Brackets, trace);
        var periodPaye = Math.Max(0, RoundDown(cumulativeTax - input.PriorCommittedPaye));
        trace.Add($"Cumulative tax={cumulativeTax:0.00}; prior committed PAYE={input.PriorCommittedPaye:0.00}; period PAYE (round down)={periodPaye:0}");

        var fairShare = ComputeFairShareMonthly(periodGrossForFairShare, rules, input.PeriodEnd, trace, warnings);

        if (input.IsPreview)
            trace.Add("Preview/sandbox — does not create payroll lines, YTD, or mutate EDF.");

        return Result(input, "CumulativePaye_1_13", isResident, edfValid, periodTaxable, periodBonus, periodDirector,
            cumulativeEmoluments, months, countsAs13, monthlyRelief, cumulativeReliefs, chargeable, cumulativeTax,
            input.PriorCommittedPaye, periodPaye, fairShare, periodGrossForFairShare, trace, warnings, errors, false, false);
    }

    public static decimal ApplyProgressiveTax(decimal chargeable, IReadOnlyList<MauritiusTaxBracket> brackets, List<string>? trace = null)
    {
        if (chargeable <= 0) return 0;
        var ordered = brackets.OrderBy(b => b.FromInclusive).ToList();
        decimal tax = 0;
        decimal prevCap = 0;
        foreach (var band in ordered)
        {
            var width = band.ToInclusive is null
                ? Math.Max(0, chargeable - prevCap)
                : Math.Max(0, Math.Min(chargeable, band.ToInclusive.Value) - prevCap);
            if (width > 0)
            {
                var piece = RoundMoney(width * band.RatePercent / 100m);
                tax += piece;
                trace?.Add($"Band {band.FromInclusive:0.##}–{(band.ToInclusive?.ToString("0.##") ?? "∞")} @ {band.RatePercent:0.####}% on {width:0.00} → {piece:0.00}");
            }
            if (band.ToInclusive is decimal to)
                prevCap = to;
            else
                break;
            if (chargeable <= prevCap) break;
        }

        return RoundMoney(tax);
    }

    static decimal ComputeFairShareMonthly(
        decimal periodEmoluments,
        MauritiusPayeRuleSetConfig rules,
        DateOnly periodEnd,
        List<string> trace,
        List<string> warnings)
    {
        if (periodEnd < rules.FairShareEffectiveFrom || periodEnd > rules.FairShareEffectiveTo)
        {
            trace.Add("Fair Share Contribution outside statutory period — withholding not applied.");
            return 0;
        }

        if (periodEmoluments <= rules.FairShareMonthlyEmolumentThreshold)
        {
            trace.Add($"Fair Share monthly: emoluments {periodEmoluments:0.00} ≤ {rules.FairShareMonthlyEmolumentThreshold:0.00} — no employer FSC withholding.");
            return 0;
        }

        var excess = periodEmoluments - rules.FairShareMonthlyEmolumentThreshold;
        var amount = RoundDown(excess * rules.FairShareRatePercent / 100m);
        trace.Add($"Fair Share monthly withholding {rules.FairShareRatePercent:0.####}% × excess {excess:0.00} → {amount:0} (employer PAYE mechanism; annual FSC liability may include non-employment income — not assumed here).");
        warnings.Add("Fair Share payroll withholding uses employment emoluments only; annual Fair Share Income Threshold may include dividends etc. outside payroll.");
        return amount;
    }

    static (decimal Taxable, decimal Bonus, decimal Director, decimal FairShareBase) ClassifyEmoluments(
        IReadOnlyList<MauritiusWageComponent> components,
        List<string> errors,
        List<string> trace)
    {
        decimal taxable = 0, bonus = 0, director = 0, fairShareBase = 0;
        if (components.Count == 0)
        {
            errors.Add("Period emolument components required — do not assume India/US wage mapping.");
            return (0, 0, 0, 0);
        }

        foreach (var c in components)
        {
            var amount = RoundMoney(c.Amount);
            switch ((c.TreatmentCode ?? "").Trim())
            {
                case MauritiusPayeTreatmentCodes.TaxableEmolument:
                case MauritiusPayeTreatmentCodes.Fringe:
                case MauritiusPayeTreatmentCodes.Arrears:
                    taxable += amount;
                    fairShareBase += amount;
                    trace.Add($"{c.ComponentCode}: {c.TreatmentCode} {amount:0.00}");
                    break;
                case MauritiusPayeTreatmentCodes.PrescribedBonus:
                    bonus += amount;
                    // MRA monthly return excludes end-of-year bonus from some return salary fields; still PAYE-relevant.
                    fairShareBase += amount;
                    trace.Add($"{c.ComponentCode}: PrescribedBonus {amount:0.00}");
                    break;
                case MauritiusPayeTreatmentCodes.DirectorFee:
                    director += amount;
                    fairShareBase += amount;
                    trace.Add($"{c.ComponentCode}: DirectorFee {amount:0.00}");
                    break;
                case MauritiusPayeTreatmentCodes.Exempt:
                case MauritiusPayeTreatmentCodes.TravellingExcluded:
                    trace.Add($"{c.ComponentCode}: {c.TreatmentCode} excluded from PAYE emoluments {amount:0.00}");
                    break;
                default:
                    errors.Add($"{c.ComponentCode}: unsupported Mauritius PAYE treatment '{c.TreatmentCode}'.");
                    break;
            }
        }

        return (RoundMoney(taxable), RoundMoney(bonus), RoundMoney(director), RoundMoney(fairShareBase));
    }

    static MauritiusPayeCalculationResult Result(
        MauritiusPayeCalculationInput input,
        string method,
        bool isResident,
        bool edfValid,
        decimal periodTaxable,
        decimal periodBonus,
        decimal periodDirector,
        decimal cumulativeEmoluments,
        int months,
        bool thirteenth,
        decimal monthlyRelief,
        decimal cumulativeReliefs,
        decimal chargeable,
        decimal cumulativeTax,
        decimal priorPaye,
        decimal periodPaye,
        decimal fairShare,
        decimal fairShareBase,
        List<string> trace,
        List<string> warnings,
        List<string> errors,
        bool blocked,
        bool exempt) =>
        new(
            input.Rules.IncomeYearCode,
            input.Rules.PublicId,
            method,
            isResident,
            edfValid,
            periodTaxable,
            periodBonus,
            periodDirector,
            cumulativeEmoluments,
            months,
            thirteenth,
            monthlyRelief,
            cumulativeReliefs,
            chargeable,
            cumulativeTax,
            priorPaye,
            periodPaye,
            fairShare,
            fairShareBase,
            trace,
            warnings,
            errors,
            blocked,
            exempt);

    static MauritiusPayeCalculationResult Blocked(
        MauritiusPayeCalculationInput input,
        List<string> errors,
        List<string> warnings,
        List<string> trace)
    {
        trace.Add("Blocked: " + string.Join(" | ", errors));
        return Result(input, "Blocked", input.IsResidentOverride ?? input.Edf.IsResident, false,
            0, 0, 0, 0, 0, false, 0, 0, 0, 0, input.PriorCommittedPaye, 0, 0, 0, trace, warnings, errors, true, false);
    }

    /// <summary>MRA: round PAYE down to nearest rupee.</summary>
    public static decimal RoundDown(decimal value) =>
        Math.Floor(Math.Max(0, value));

    static decimal RoundMoney(decimal value) =>
        decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}
