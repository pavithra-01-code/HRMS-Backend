#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalTax.Us;

/// <summary>
/// IRS Publication 15-T (2026) Worksheet 1A — Percentage Method for automated payroll systems.
/// All table amounts come from <see cref="UsFitTableConfig"/>; methods do not invent rates.
/// Does not post payroll, FICA, FUTA, or state/local tax.
/// </summary>
public static class UsFederalFitCalculator
{
    public static UsFitCalculationResult Calculate(UsFitCalculationInput input)
    {
        var trace = new List<string>();
        var warnings = new List<string>();
        var errors = new List<string>();

        trace.Add($"US FIT Worksheet 1A — Pub {input.Tables.PublicationCode} {input.Tables.PublicationVersion}; source={input.Tables.SourceUrl}");
        trace.Add($"Employee={input.EmployeeId}; company={input.CompanyId}; period={input.PeriodStart:yyyy-MM-dd}..{input.PeriodEnd:yyyy-MM-dd}; frequency={input.PayFrequency}");
        if (input.Tables.RequiresIrsReview)
            warnings.Add("Table set RequiresIrsReview=true — UAT/shadow only until IRS/payroll specialist approval.");

        if (input.Tables.ApprovalStatus is not (GlobalTaxRuleSetStatuses.Approved or GlobalTaxRuleSetStatuses.Active)
            && input.Tables.ApprovalStatus != "ApprovedForUat")
        {
            // Allow official fixture marked Draft only when explicitly labeled ApprovedForUat in tests via override —
            // production engine requires Approved/Active.
            if (input.Tables.ApprovalStatus != GlobalTaxRuleSetStatuses.Draft || !input.IsPreview)
                errors.Add($"Withholding table ApprovalStatus '{input.Tables.ApprovalStatus}' is not Approved/Active.");
            else
                warnings.Add("Preview with Draft table set — blocked for production payroll; sandbox only.");
        }

        var periods = UsIrs2026Pub15TTables.PayPeriodsPerYear(input.PayFrequency);
        if (periods <= 0)
            errors.Add($"Unsupported pay frequency '{input.PayFrequency}'.");

        var wages = input.OverrideFitTaxableWages ?? BuildFitTaxableWages(input.Components, errors, trace);
        if (errors.Count > 0)
            return Blocked(input, periods, wages, 0, errors, warnings, trace);

        // Exemption: 2026 W-4 checkbox — no FIT except certain supplemental cases (Pub 15-T).
        if (input.W4.ClaimExemption)
        {
            if (input.W4.ExemptionTaxYear is int year && year != input.Tables.TaxYear)
                errors.Add($"Exemption claimed for tax year {year} cannot apply to table year {input.Tables.TaxYear}.");
            if (input.IsSupplemental && input.SupplementalMethod is "MandatoryFlat" or "OptionalFlat")
            {
                warnings.Add("Exemption generally does not apply to certain supplemental wage flat-rate cases — see Pub 15 §7.");
            }
            else if (errors.Count == 0)
            {
                trace.Add("W-4 exemption claimed — period FIT withholding = 0 (except supplemental flat-rate cases per Pub 15).");
                return new UsFitCalculationResult(
                    input.Tables.TaxYear, input.Tables.PublicationVersion, input.Tables.PublicId,
                    input.W4.FilingStatus, input.PayFrequency, periods, wages, 0, 0, 0, 0, 0, 0, 0, 0,
                    "Exempt", trace, warnings, errors, IsBlocked: false, IsExempt: true);
            }
        }

        if (input.IsSupplemental)
            return CalculateSupplemental(input, wages, periods, errors, warnings, trace);

        // Default no W-4: Single/MFS, no Step 2/3/4 (Pub 15-T).
        var w4 = input.W4.IsDefaultNoForm
            ? input.W4 with
            {
                FilingStatus = UsFilingStatusCodes.SingleOrMfs,
                MultipleJobsStep2 = false,
                Step3CreditsAnnual = 0,
                Step4aOtherIncomeAnnual = 0,
                Step4bDeductionsAnnual = 0,
                Step4cExtraWithholdingPerPeriod = 0,
                ClaimExemption = false
            }
            : input.W4;

        if (w4.IsDefaultNoForm)
            trace.Add("No Form W-4 furnished — IRS default: Single or Married filing separately; no Step 2/3/4 entries.");

        if (string.IsNullOrWhiteSpace(w4.FilingStatus))
            errors.Add("Filing status is required.");

        // NRA FIT-only wage add-on (not W-2 wages / not FICA).
        decimal nraAdd = 0;
        if (w4.IsNonresidentAlien)
        {
            var table = w4.IsLegacy2019OrEarlier ? input.Tables.NraTable1Legacy : input.Tables.NraTable2Current;
            var row = table.FirstOrDefault(item => item.PayFrequency.Equals(input.PayFrequency, StringComparison.OrdinalIgnoreCase));
            if (row is null)
                errors.Add($"NRA adjustment table missing frequency '{input.PayFrequency}'.");
            else
            {
                nraAdd = row.AddToWagesForFitOnly;
                wages = Round(wages + nraAdd);
                trace.Add($"NRA Pub 15-T {(w4.IsLegacy2019OrEarlier ? "Table 1" : "Table 2")} FIT-only add-on {nraAdd:0.00} (not W-2 / not FICA).");
            }
        }

        if (errors.Count > 0)
            return Blocked(input, periods, wages, nraAdd, errors, warnings, trace);

        // Worksheet 1A Step 1
        var line1a = wages;
        var line1b = periods;
        var line1c = Round(line1a * line1b);
        trace.Add($"1a period FIT wages={line1a:0.00}; 1b periods={line1b}; 1c annualized={line1c:0.00}");

        decimal adjustedAnnual;
        if (w4.IsLegacy2019OrEarlier)
        {
            var allowances = w4.LegacyAllowances ?? 0;
            var line1k = Round(allowances * input.Tables.LegacyAllowanceAmount);
            adjustedAnnual = Math.Max(0, Round(line1c - line1k));
            trace.Add($"Legacy W-4 path: allowances={allowances}; 1k={line1k:0.00}; adjusted annual (1l)={adjustedAnnual:0.00}");
            if (w4.FilingStatus == UsFilingStatusCodes.HeadOfHousehold)
                warnings.Add("Do not use Head of Household table for Forms W-4 from 2019 or earlier (Pub 15-T).");
        }
        else
        {
            var line1d = Round(w4.Step4aOtherIncomeAnnual);
            var line1e = Round(line1c + line1d);
            var line1f = Round(w4.Step4bDeductionsAnnual);
            var line1g = w4.MultipleJobsStep2
                ? 0m
                : w4.FilingStatus == UsFilingStatusCodes.MarriedFilingJointly
                    ? input.Tables.StandardDeductionMfj
                    : input.Tables.StandardDeductionOther;
            var line1h = Round(line1f + line1g);
            adjustedAnnual = Math.Max(0, Round(line1e - line1h));
            trace.Add($"1d Step4(a)={line1d:0.00}; 1e={line1e:0.00}; 1f Step4(b)={line1f:0.00}; 1g={line1g:0.00} (Step2 checked={w4.MultipleJobsStep2}); 1h={line1h:0.00}; 1i adjusted annual={adjustedAnnual:0.00}");
        }

        var schedule = input.Tables.Schedules.FirstOrDefault(row =>
            row.FilingStatus.Equals(w4.FilingStatus, StringComparison.OrdinalIgnoreCase)
            && row.Step2Checked == (!w4.IsLegacy2019OrEarlier && w4.MultipleJobsStep2));

        if (schedule is null)
        {
            errors.Add($"No percentage-method schedule for filing status '{w4.FilingStatus}', Step2={w4.MultipleJobsStep2}.");
            return Blocked(input, periods, wages, nraAdd, errors, warnings, trace);
        }

        var (tentativeAnnual, rowUsed) = ApplyPercentageTable(adjustedAnnual, schedule.Rows, trace);
        var line2h = Round(tentativeAnnual / line1b);
        trace.Add($"2g tentative annual={tentativeAnnual:0.00}; 2h tentative period={line2h:0.00} (row A={rowUsed.AtLeast:0.00})");

        var line3a = w4.IsLegacy2019OrEarlier ? 0m : Round(w4.Step3CreditsAnnual);
        var line3b = Round(line3a / line1b);
        var line3c = Math.Max(0, Round(line2h - line3b));
        var line4a = Round(w4.Step4cExtraWithholdingPerPeriod);
        var line4b = Round(line3c + line4a);
        trace.Add($"3a Step3 credits annual={line3a:0.00}; 3b period credit={line3b:0.00}; 3c={line3c:0.00}; 4a extra={line4a:0.00}; 4b withhold={line4b:0.00}");

        if (input.IsPreview)
            trace.Add("Preview/sandbox — does not create payroll lines, YTD, or mutate W-4 elections.");

        return new UsFitCalculationResult(
            input.Tables.TaxYear,
            input.Tables.PublicationVersion,
            input.Tables.PublicId,
            w4.FilingStatus,
            input.PayFrequency,
            periods,
            Round(wages - nraAdd),
            nraAdd,
            line1c,
            adjustedAnnual,
            tentativeAnnual,
            line2h,
            line3b,
            line4a,
            line4b,
            "Worksheet1A_PercentageMethod",
            trace,
            warnings,
            errors,
            IsBlocked: false,
            IsExempt: false);
    }

    static UsFitCalculationResult CalculateSupplemental(
        UsFitCalculationInput input,
        decimal wages,
        int periods,
        List<string> errors,
        List<string> warnings,
        List<string> trace)
    {
        var method = (input.SupplementalMethod ?? "OptionalFlat").Trim();
        trace.Add($"Supplemental wages method={method}; period FIT wages={wages:0.00}; YTD supplemental={input.YtdSupplementalWages:0.00}");

        if (method.Equals("MandatoryFlat", StringComparison.OrdinalIgnoreCase)
            || (input.Tables.MandatoryFlatThresholdYtd is decimal threshold
                && input.YtdSupplementalWages + wages > threshold
                && method.Equals("OptionalFlat", StringComparison.OrdinalIgnoreCase) == false
                && method.Equals("Aggregate", StringComparison.OrdinalIgnoreCase) == false))
        {
            if (input.YtdSupplementalWages > (input.Tables.MandatoryFlatThresholdYtd ?? decimal.MaxValue))
            {
                var rate = input.Tables.MandatoryFlatSupplementalRatePercent;
                var amount = Round(wages * rate / 100m);
                trace.Add($"Mandatory flat {rate:0.####}% (Pub 15 §7) → {amount:0.00}");
                return ResultSimple(input, periods, wages, amount, "Supplemental_MandatoryFlat", trace, warnings, errors);
            }
        }

        if (method.Equals("OptionalFlat", StringComparison.OrdinalIgnoreCase))
        {
            var rate = input.Tables.OptionalFlatSupplementalRatePercent;
            var amount = Round(wages * rate / 100m);
            trace.Add($"Optional flat {rate:0.####}% (Pub 15 §7) → {amount:0.00}");
            warnings.Add("Optional flat rate used — ensure Pub 15 conditions for optional flat rate are met.");
            return ResultSimple(input, periods, wages, amount, "Supplemental_OptionalFlat", trace, warnings, errors);
        }

        if (method.Equals("Aggregate", StringComparison.OrdinalIgnoreCase))
        {
            warnings.Add("Aggregate method: combine with regular wages and re-run Worksheet 1A on the combined amount in the payroll host; this call treats wages as already combined FIT wages.");
            var regular = Calculate(input with { IsSupplemental = false, SupplementalMethod = null });
            return regular with { MethodCode = "Supplemental_Aggregate_via_Worksheet1A" };
        }

        errors.Add($"Unsupported supplemental method '{method}'.");
        return Blocked(input, periods, wages, 0, errors, warnings, trace);
    }

    static (decimal TentativeAnnual, UsPercentageMethodRow Row) ApplyPercentageTable(
        decimal adjustedAnnual,
        IReadOnlyList<UsPercentageMethodRow> rows,
        List<string> trace)
    {
        var ordered = rows.OrderBy(row => row.AtLeast).ToList();
        foreach (var row in ordered)
        {
            var upper = row.ButLessThan ?? decimal.MaxValue;
            if (adjustedAnnual >= row.AtLeast && adjustedAnnual < upper)
            {
                var excess = Math.Max(0, adjustedAnnual - row.ExcessOver);
                var tentative = Round(row.TentativeAmount + excess * row.RatePercent / 100m);
                trace.Add($"Table match A={row.AtLeast:0.00} B={(row.ButLessThan?.ToString("0.00") ?? "∞")} C={row.TentativeAmount:0.00} D={row.RatePercent:0.####}% E={row.ExcessOver:0.00}");
                return (tentative, row);
            }
        }

        var last = ordered[^1];
        var lastExcess = Math.Max(0, adjustedAnnual - last.ExcessOver);
        var lastTentative = Round(last.TentativeAmount + lastExcess * last.RatePercent / 100m);
        trace.Add($"Table open-ended row used A={last.AtLeast:0.00}");
        return (lastTentative, last);
    }

    static decimal BuildFitTaxableWages(IReadOnlyList<UsFitWageComponent> components, List<string> errors, List<string> trace)
    {
        if (components.Count == 0)
        {
            errors.Add("FIT taxable wages required via components or OverrideFitTaxableWages — India taxable mapping is not used.");
            return 0;
        }

        decimal total = 0;
        foreach (var component in components)
        {
            var amount = Round(component.Amount);
            switch ((component.TreatmentCode ?? "").Trim())
            {
                case "FitTaxable":
                case "Fringe":
                    total += amount;
                    trace.Add($"{component.ComponentCode}: {component.TreatmentCode} {amount:0.00}");
                    break;
                case "FitExcluded":
                    trace.Add($"{component.ComponentCode}: FitExcluded {amount:0.00}");
                    break;
                case "Conditional":
                    var pct = component.TaxablePercent ?? 0m;
                    if (pct < 0 || pct > 100) errors.Add($"{component.ComponentCode}: TaxablePercent 0–100 required.");
                    var portion = Round(amount * pct / 100m);
                    total += portion;
                    trace.Add($"{component.ComponentCode}: Conditional {pct:0.####}% → {portion:0.00}");
                    break;
                case "Supplemental":
                    total += amount;
                    trace.Add($"{component.ComponentCode}: Supplemental FIT wages {amount:0.00}");
                    break;
                default:
                    errors.Add($"{component.ComponentCode}: unsupported US FIT treatment '{component.TreatmentCode}'.");
                    break;
            }
        }

        return Round(total);
    }

    static UsFitCalculationResult ResultSimple(
        UsFitCalculationInput input,
        int periods,
        decimal wages,
        decimal withhold,
        string method,
        List<string> trace,
        List<string> warnings,
        List<string> errors) =>
        new(
            input.Tables.TaxYear, input.Tables.PublicationVersion, input.Tables.PublicId,
            input.W4.FilingStatus, input.PayFrequency, periods, wages, 0, 0, 0, 0, 0, 0,
            input.W4.Step4cExtraWithholdingPerPeriod, Round(withhold + input.W4.Step4cExtraWithholdingPerPeriod),
            method, trace, warnings, errors, false, false);

    static UsFitCalculationResult Blocked(
        UsFitCalculationInput input,
        int periods,
        decimal wages,
        decimal nra,
        List<string> errors,
        List<string> warnings,
        List<string> trace)
    {
        trace.Add("Blocked: " + string.Join(" | ", errors));
        return new UsFitCalculationResult(
            input.Tables.TaxYear, input.Tables.PublicationVersion, input.Tables.PublicId,
            input.W4.FilingStatus, input.PayFrequency, periods, wages, nra, 0, 0, 0, 0, 0, 0, 0,
            "Blocked", trace, warnings, errors, true, false);
    }

    static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}
