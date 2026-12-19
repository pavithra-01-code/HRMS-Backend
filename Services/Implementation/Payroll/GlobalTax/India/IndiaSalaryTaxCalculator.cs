#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalTax.India;

/// <summary>
/// Pure India V2 salary withholding calculator. All rates/limits come from <see cref="IndiaTaxRuleSetConfig"/>.
/// Does not call India TDS V1 / ComputeTds and does not post payroll.
/// </summary>
public static class IndiaSalaryTaxCalculator
{
    public static IndiaSalaryTaxResult Calculate(IndiaSalaryTaxInput input)
    {
        var trace = new List<string>();
        var warnings = new List<string>();
        var errors = new List<string>();

        var paymentDate = input.PeriodStart;
        var taxPeriod = IndiaTaxLegalPeriod.ResolveTaxPeriodCode(paymentDate);
        var legalFramework = IndiaTaxLegalPeriod.ResolveLegalFramework(paymentDate);
        var withholdingSection = IndiaTaxLegalPeriod.ResolveWithholdingSection(paymentDate);

        trace.Add($"Employee={input.EmployeeId}; company={input.CompanyId}; period={input.PeriodStart:yyyy-MM-dd}..{input.PeriodEnd:yyyy-MM-dd}");
        trace.Add($"Legal period: taxYear={taxPeriod}; framework={legalFramework}; withholding={withholdingSection ?? "n/a"}");
        trace.Add($"RuleSet {input.RuleSet.RevisionCode} status={input.RuleSet.ApprovalStatus} publicId={input.RuleSet.RuleSetVersionPublicId}");

        if (input.RuleSet.ApprovalStatus is not (GlobalTaxRuleSetStatuses.Approved or GlobalTaxRuleSetStatuses.Active))
        {
            errors.Add($"RuleSet status '{input.RuleSet.ApprovalStatus}' is not Approved/Active — calculation blocked.");
        }

        if (!string.Equals(input.RuleSet.TaxPeriodCode, taxPeriod, StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(input.RuleSet.TaxPeriodCode))
        {
            warnings.Add($"RuleSet tax period '{input.RuleSet.TaxPeriodCode}' differs from payment tax year '{taxPeriod}'.");
        }

        if (input.PeriodEnd < input.PeriodStart)
            errors.Add("PeriodEnd must be on or after PeriodStart.");

        var bracketErrors = GlobalTaxBracketIntegrity.Validate(
            input.RuleSet.Brackets.Select(row => new TaxBracketDraft(row.FromInclusive, row.ToInclusive, row.RatePercent, row.SortOrder)).ToList());
        errors.AddRange(bracketErrors);

        var regimeCode = ResolveRegime(input, warnings, errors, trace);
        if (!input.RuleSet.RegimesByCode.TryGetValue(regimeCode, out var regime))
        {
            errors.Add($"No statutory parameter configuration for regime '{regimeCode}' on this RuleSet.");
            return Blocked(input, taxPeriod, legalFramework, withholdingSection, regimeCode, errors, warnings, trace);
        }

        if (regime.RequiresCaReview)
            warnings.Add("Statutory parameters are marked RequiresCaReview — results are for UAT/shadow only, not legal certification.");

        if (!string.IsNullOrWhiteSpace(regime.LegalFrameworkCode)
            && !string.Equals(regime.LegalFrameworkCode, legalFramework, StringComparison.OrdinalIgnoreCase))
        {
            warnings.Add($"Configured legal framework '{regime.LegalFrameworkCode}' differs from payment-date framework '{legalFramework}'.");
        }

        if (errors.Count > 0)
            return Blocked(input, taxPeriod, legalFramework, withholdingSection, regimeCode, errors, warnings, trace);

        var periodTaxable = BuildPeriodTaxable(input.PeriodComponents, errors, trace);
        if (errors.Count > 0)
            return Blocked(input, taxPeriod, legalFramework, withholdingSection, regimeCode, errors, warnings, trace);

        var remainingAfter = input.RemainingPaymentsAfterCurrentOverride
            ?? IndiaTaxLegalPeriod.RemainingSalaryPaymentsAfterCurrent(input.PeriodStart);
        var projectedRemaining = Round(periodTaxable * remainingAfter);
        var previousEmployer = Math.Max(0, Round(input.PreviousEmployerTaxable));
        var committedYtd = Math.Max(0, Round(input.CommittedYtdTaxable));

        trace.Add($"Period taxable earnings (component map)={periodTaxable:0.00}");
        trace.Add($"Committed YTD taxable (committed only)={committedYtd:0.00}");
        trace.Add($"Projected remaining periods={remainingAfter}; projectedRemaining={projectedRemaining:0.00}");
        if (previousEmployer > 0)
            trace.Add($"Previous employer taxable (approved input)={previousEmployer:0.00}");

        var estimatedGross = Round(committedYtd + periodTaxable + projectedRemaining + previousEmployer);
        trace.Add($"Estimated annual gross taxable before deductions={estimatedGross:0.00}");

        var standardDeduction = Math.Min(regime.StandardDeductionAmount, estimatedGross);
        trace.Add($"Standard deduction applied={standardDeduction:0.00} (configured={regime.StandardDeductionAmount:0.00})");

        var approvedDeductions = ApplyApprovedDeductions(input, regimeCode, input.RuleSet.DeductionCategories, errors, warnings, trace);
        if (errors.Count > 0)
            return Blocked(input, taxPeriod, legalFramework, withholdingSection, regimeCode, errors, warnings, trace);

        var annualTaxable = Math.Max(0, Round(estimatedGross - standardDeduction - approvedDeductions));
        trace.Add($"Estimated annual taxable income={annualTaxable:0.00}");

        var taxOnSlabs = ComputeProgressiveTax(annualTaxable, input.RuleSet.Brackets, trace);
        var rebate = ApplyRebate(annualTaxable, taxOnSlabs, regime, trace);
        var taxAfterRebate = Math.Max(0, Round(taxOnSlabs - rebate));

        var marginalRelief = ApplyMarginalRelief(annualTaxable, taxAfterRebate, regime.MarginalRelief, trace);
        var taxAfterRelief = Math.Max(0, Round(taxAfterRebate - marginalRelief));

        var surcharge = ApplySurcharge(annualTaxable, taxAfterRelief, regime.SurchargeTiers, warnings, trace);
        var taxPlusSurcharge = Round(taxAfterRelief + surcharge);
        var cess = Round(taxPlusSurcharge * Math.Max(0, regime.CessPercent) / 100m);
        trace.Add($"Cess {regime.CessPercent:0.####}% on {taxPlusSurcharge:0.00} = {cess:0.00}");

        var annualLiability = Round(taxPlusSurcharge + cess);
        trace.Add($"Annual liability={annualLiability:0.00}");

        var priorTds = Math.Max(0, Round(input.CommittedYtdWithheld + input.PreviousEmployerTaxDeducted));
        if (input.PreviousEmployerTaxDeducted > 0)
            trace.Add($"Previous employer TDS included in prior={input.PreviousEmployerTaxDeducted:0.00}");
        trace.Add($"Prior committed TDS={priorTds:0.00}");

        var remainingLiability = Math.Max(0, Round(annualLiability - priorTds));
        var paymentsIncludingCurrent = 1 + Math.Max(0, remainingAfter);
        var periodWithholding = remainingLiability <= 0
            ? 0m
            : Round(Math.Min(remainingLiability, remainingLiability / paymentsIncludingCurrent));

        trace.Add($"Remaining liability={remainingLiability:0.00}; paymentsIncludingCurrent={paymentsIncludingCurrent}; periodWithholding={periodWithholding:0.00}");
        if (input.IsPreview)
            trace.Add("Preview/shadow mode — result is not posted to payroll or V1 YTD accounts.");

        return new IndiaSalaryTaxResult(
            taxPeriod,
            legalFramework,
            withholdingSection ?? regime.WithholdingSection,
            regimeCode,
            input.RuleSet.RuleSetVersionPublicId,
            input.RuleSet.RevisionCode,
            input.RuleSet.ApprovalStatus,
            periodTaxable,
            estimatedGross,
            standardDeduction,
            approvedDeductions,
            annualTaxable,
            taxOnSlabs,
            rebate,
            marginalRelief,
            surcharge,
            cess,
            annualLiability,
            priorTds,
            remainingLiability,
            remainingAfter,
            paymentsIncludingCurrent,
            periodWithholding,
            trace,
            warnings,
            errors,
            IsBlocked: false);
    }

    static string ResolveRegime(IndiaSalaryTaxInput input, List<string> warnings, List<string> errors, List<string> trace)
    {
        if (!string.IsNullOrWhiteSpace(input.TaxRegimeElection))
        {
            if (!input.ElectionIsValid)
            {
                errors.Add("Employee tax regime election is present but marked invalid — engine will not silently override.");
                return input.TaxRegimeElection.Trim();
            }

            var elected = NormalizeRegime(input.TaxRegimeElection);
            trace.Add($"Regime from employee election={elected} (election respected).");
            return elected;
        }

        var defaultRegime = input.RuleSet.RegimesByCode.Values.FirstOrDefault(row => row.IsDefaultRegime)?.TaxRegimeCode
            ?? input.RuleSet.RegimesByCode.Keys.FirstOrDefault()
            ?? IndiaTaxRegimeCodes.New;
        warnings.Add($"No employee election — using configured default regime '{defaultRegime}' for employer withholding estimate only.");
        trace.Add($"Regime default={defaultRegime}");
        return NormalizeRegime(defaultRegime);
    }

    static string NormalizeRegime(string value)
    {
        var trimmed = value.Trim();
        if (trimmed.Equals("New", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("NewRegime", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("Default", StringComparison.OrdinalIgnoreCase))
            return IndiaTaxRegimeCodes.New;
        if (trimmed.Equals("Old", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("OldRegime", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("Optional", StringComparison.OrdinalIgnoreCase))
            return IndiaTaxRegimeCodes.Old;
        return trimmed;
    }

    static decimal BuildPeriodTaxable(IReadOnlyList<IndiaComponentAmount> components, List<string> errors, List<string> trace)
    {
        decimal taxable = 0;
        if (components.Count == 0)
        {
            errors.Add("At least one earning component is required; gross-as-taxable is not assumed.");
            return 0;
        }

        foreach (var component in components)
        {
            var amount = Round(component.Amount);
            var treatment = (component.TreatmentCode ?? "").Trim();
            switch (treatment)
            {
                case "Taxable":
                case "Perquisite":
                    taxable += amount;
                    trace.Add($"Component {component.ComponentCode}: {treatment} {amount:0.00}");
                    break;
                case "Exempt":
                    trace.Add($"Component {component.ComponentCode}: Exempt {amount:0.00}");
                    break;
                case "PartiallyTaxable":
                case "Conditional":
                    var pct = component.TaxablePercent ?? 0m;
                    if (pct < 0 || pct > 100)
                        errors.Add($"{component.ComponentCode}: TaxablePercent must be 0–100.");
                    var portion = Round(amount * pct / 100m);
                    taxable += portion;
                    trace.Add($"Component {component.ComponentCode}: Conditional {pct:0.####}% → {portion:0.00}");
                    break;
                default:
                    errors.Add($"{component.ComponentCode}: unsupported treatment '{treatment}'.");
                    break;
            }
        }

        return Round(taxable);
    }

    static decimal ApplyApprovedDeductions(
        IndiaSalaryTaxInput input,
        string regimeCode,
        IReadOnlyList<IndiaDeductionCategoryConfig> categories,
        List<string> errors,
        List<string> warnings,
        List<string> trace)
    {
        decimal total = 0;
        var categoryMap = categories.ToDictionary(row => row.CategoryCode, StringComparer.OrdinalIgnoreCase);

        foreach (var item in input.DeclarationItems)
        {
            if (!string.Equals(item.Status, "Approved", StringComparison.OrdinalIgnoreCase))
            {
                warnings.Add($"Declaration {item.CategoryCode} status '{item.Status}' ignored (only Approved amounts reduce taxable income).");
                continue;
            }

            if (!categoryMap.TryGetValue(item.CategoryCode, out var category))
            {
                errors.Add($"Declaration category '{item.CategoryCode}' is not configured on the RuleSet.");
                continue;
            }

            var applies = regimeCode == IndiaTaxRegimeCodes.New ? category.AppliesToNewRegime : category.AppliesToOldRegime;
            if (!applies)
            {
                warnings.Add($"Category {item.CategoryCode} not applicable to regime {regimeCode} — skipped.");
                continue;
            }

            var approved = item.ApprovedAmount ?? 0m;
            if (approved < 0) errors.Add($"Category {item.CategoryCode}: approved amount cannot be negative.");
            if (approved > item.DeclaredAmount)
                warnings.Add($"Category {item.CategoryCode}: approved {approved:0.00} exceeds declared {item.DeclaredAmount:0.00}.");

            if (category.MaxAmount is decimal max)
                approved = Math.Min(approved, max);

            approved = Round(Math.Max(0, approved));
            total += approved;
            trace.Add($"Approved deduction {item.CategoryCode}={approved:0.00} (ref={category.StatutoryReference ?? "n/a"})");
        }

        return Round(total);
    }

    public static decimal ComputeProgressiveTax(decimal taxable, IReadOnlyList<IndiaTaxBracketConfig> brackets, List<string>? trace = null)
    {
        var ordered = brackets.OrderBy(row => row.SortOrder).ThenBy(row => row.FromInclusive).ToList();
        decimal tax = 0;
        foreach (var band in ordered)
        {
            if (taxable <= band.FromInclusive) continue;
            var upper = band.ToInclusive ?? decimal.MaxValue;
            var slice = Math.Min(taxable, upper) - band.FromInclusive;
            if (slice <= 0) continue;
            slice = Round(slice);
            var bandTax = Round(slice * band.RatePercent / 100m);
            tax += bandTax;
            trace?.Add($"Slab {band.FromInclusive:0.00}-{(band.ToInclusive?.ToString("0.00") ?? "∞")} @ {band.RatePercent:0.####}% on {slice:0.00} → {bandTax:0.00}");
        }
        return Round(tax);
    }

    static decimal ApplyRebate(decimal annualTaxable, decimal taxOnSlabs, IndiaRegimeStatutoryConfig regime, List<string> trace)
    {
        if (regime.RebateMaxIncome is null || regime.RebateMaxAmount is null)
        {
            trace.Add("Rebate: not configured for this regime.");
            return 0;
        }

        if (annualTaxable > regime.RebateMaxIncome.Value)
        {
            trace.Add($"Rebate: not eligible (taxable {annualTaxable:0.00} > max income {regime.RebateMaxIncome:0.00}); ref={regime.RebateSectionRef ?? "n/a"}");
            return 0;
        }

        var rebate = Math.Min(taxOnSlabs, regime.RebateMaxAmount.Value);
        rebate = Round(Math.Max(0, rebate));
        trace.Add($"Rebate applied={rebate:0.00} (max={regime.RebateMaxAmount:0.00}; ref={regime.RebateSectionRef ?? "n/a"})");
        return rebate;
    }

    static decimal ApplyMarginalRelief(
        decimal annualTaxable,
        decimal taxAfterRebate,
        IndiaMarginalReliefConfig? config,
        List<string> trace)
    {
        if (config is null || !config.Enabled)
        {
            trace.Add("Marginal relief: disabled/not configured.");
            return 0;
        }

        if (annualTaxable <= config.ThresholdIncome || annualTaxable > config.CapIncome)
        {
            trace.Add($"Marginal relief: not in band ({config.ThresholdIncome:0.00} exclusive .. {config.CapIncome:0.00}].");
            return 0;
        }

        var excessIncome = annualTaxable - config.ThresholdIncome;
        if (taxAfterRebate <= excessIncome)
        {
            trace.Add("Marginal relief: tax already <= income excess — none applied.");
            return 0;
        }

        var relief = Round(taxAfterRebate - excessIncome);
        trace.Add($"Marginal relief applied={relief:0.00} (tax {taxAfterRebate:0.00} capped to excess {excessIncome:0.00}).");
        return relief;
    }

    static decimal ApplySurcharge(
        decimal annualTaxable,
        decimal taxAfterRelief,
        IReadOnlyList<IndiaSurchargeTier> tiers,
        List<string> warnings,
        List<string> trace)
    {
        if (tiers.Count == 0)
        {
            trace.Add("Surcharge: no tiers configured.");
            return 0;
        }

        foreach (var tier in tiers.OrderBy(row => row.FromInclusive))
        {
            var upper = tier.ToInclusive ?? decimal.MaxValue;
            if (annualTaxable >= tier.FromInclusive && annualTaxable <= upper)
            {
                if (tier.RatePercent < 0 || tier.RatePercent > 100)
                {
                    warnings.Add($"Surcharge tier rate {tier.RatePercent} is outside 0–100.");
                    return 0;
                }
                var amount = Round(taxAfterRelief * tier.RatePercent / 100m);
                trace.Add($"Surcharge {tier.RatePercent:0.####}% on {taxAfterRelief:0.00} = {amount:0.00} (income band {tier.FromInclusive:0.00}-{tier.ToInclusive?.ToString("0.00") ?? "∞"})");
                return amount;
            }
        }

        trace.Add("Surcharge: income outside configured tiers.");
        return 0;
    }

    static IndiaSalaryTaxResult Blocked(
        IndiaSalaryTaxInput input,
        string taxPeriod,
        string legalFramework,
        string? withholdingSection,
        string regimeCode,
        List<string> errors,
        List<string> warnings,
        List<string> trace)
    {
        trace.Add("Calculation blocked: " + string.Join(" | ", errors));
        return new IndiaSalaryTaxResult(
            taxPeriod,
            legalFramework,
            withholdingSection,
            regimeCode,
            input.RuleSet.RuleSetVersionPublicId,
            input.RuleSet.RevisionCode,
            input.RuleSet.ApprovalStatus,
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            trace, warnings, errors, IsBlocked: true);
    }

    static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}
