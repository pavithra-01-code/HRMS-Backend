#nullable enable
using System.Text.Json;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Implementation.Payroll.GlobalTax.India;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;

/// <summary>
/// India TDS progressive slab configuration, validation, and annual-to-monthly withholding
/// helper for Global Payroll Statutory Rules (TDS-IN) and Formula Builder (TDS_EE_IN).
/// Delegates core progressive slab/rebate/marginal-relief/cess math to
/// <see cref="IndiaSalaryTaxCalculator"/> without modifying India V1 Payroll.
/// </summary>
public static class GlobalPayrollIndiaTdsFormula
{
    public const string DefaultFinancialYear = "FY 2026-27";
    public const string DefaultDisclaimer =
        "Development template — not legally certified. Verify applicable official financial-year Finance Act rules before any statutory filing.";

    public const string AnnualGrossVar = "Config.TDS.AnnualGross";
    public const string StandardDeductionVar = "Config.TDS.StandardDeduction";
    public const string EligibleDeductionsVar = "Config.TDS.EligibleDeductions";
    public const string TaxableIncomeVar = "Config.TDS.TaxableIncome";
    public const string AnnualTaxVar = "Config.TDS.AnnualTax";
    public const string PriorTdsVar = "Config.TDS.PriorTds";
    public const string RemainingLiabilityVar = "Config.TDS.RemainingLiability";
    public const string RemainingMonthsVar = "Config.TDS.RemainingMonths";
    public const string MonthlyTdsVar = "Config.TDS.MonthlyTds";
    public const string CessPercentVar = "Config.TDS.CessPercent";
    public const string RegimeCodeVar = "Config.TDS.RegimeCode";
    public const string AgeProfileCodeVar = "Config.TDS.AgeProfileCode";
    public const string PreviousEmployerIncomeVar = "Config.TDS.PreviousEmployerIncome";
    public const string PreviousTdsVar = "Config.TDS.PreviousTds";
    public const string AnnualGrossOverrideVar = "Config.TDS.AnnualGrossOverride";
    public const string HraExemptionVar = "Config.TDS.HraExemption";
    public const string AnnualBonusVar = "Config.TDS.AnnualBonus";
    public const string AnnualVariablePayVar = "Config.TDS.AnnualVariablePay";

    public const string ExpressionPreview =
        "IF Config.TDS.RemainingLiability > 0 THEN Round(Config.TDS.RemainingLiability / Max(1, Config.TDS.RemainingMonths), 2) ELSE 0";

    static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
    };

    public sealed record TdsSlabBand(
        decimal Min,
        decimal? Max,
        decimal RatePercent,
        string? Label = null);

    public sealed record TdsAgeProfileSlabs(
        string ProfileCode,
        string Label,
        int MinAge,
        int? MaxAge,
        IReadOnlyList<TdsSlabBand> Slabs);

    public sealed record TdsRebateConfig(
        bool Enabled,
        decimal MaxTaxableIncome,
        decimal MaxRebateAmount,
        string? SectionRef = null);

    public sealed record TdsMarginalReliefConfig(
        bool Enabled,
        decimal ThresholdIncome,
        decimal CapIncome);

    public sealed record TdsSurchargeTierConfig(
        decimal FromInclusive,
        decimal? ToInclusive,
        decimal RatePercent);

    public sealed record TdsRegimeConfig(
        string RegimeCode,
        decimal StandardDeduction,
        IReadOnlyList<TdsSlabBand> Slabs,
        IReadOnlyList<TdsAgeProfileSlabs>? AgeProfiles,
        TdsRebateConfig Rebate,
        TdsMarginalReliefConfig MarginalRelief,
        IReadOnlyList<TdsSurchargeTierConfig>? SurchargeTiers,
        decimal CessPercent,
        bool AllowChapterViaDeductions);

    public sealed record TdsConfigurationDocument(
        string FinancialYear,
        string DefaultRegime,
        string SelectedAgeProfile,
        bool RequiresLegalVerification,
        TdsRegimeConfig NewRegime,
        TdsRegimeConfig OldRegime);

    public sealed record TdsCalculationInput(
        decimal MonthlyGross,
        decimal? AnnualGrossOverride = null,
        string? Regime = null,
        string? AgeProfile = null,
        decimal ExemptionsAndDeductions = 0m,
        decimal PreviousEmployerIncome = 0m,
        decimal PreviousTds = 0m,
        decimal YtdTaxable = 0m,
        decimal TdsAlreadyDeducted = 0m,
        int RemainingMonths = 12,
        DateOnly? PayrollPeriodStart = null);

    public sealed record TdsSlabBreakdownLine(
        decimal Min,
        decimal? Max,
        decimal RatePercent,
        decimal TaxableAmount,
        decimal TaxAmount,
        string Label);

    public sealed record TdsCalculationResult(
        string FinancialYear,
        string SelectedRegime,
        string AgeProfile,
        decimal MonthlyGross,
        decimal AnnualGross,
        decimal StandardDeduction,
        decimal EligibleDeductions,
        decimal TaxableAnnualIncome,
        IReadOnlyList<TdsSlabBreakdownLine> SlabBreakdown,
        decimal TaxBeforeRebateAndRelief,
        decimal Rebate,
        decimal MarginalRelief,
        decimal TaxAfterRelief,
        decimal Surcharge,
        decimal CessPercent,
        decimal Cess,
        decimal TotalAnnualTax,
        decimal PreviousEmployerIncome,
        decimal PreviousTds,
        decimal TdsAlreadyDeducted,
        decimal RemainingAnnualLiability,
        int RemainingMonths,
        decimal MonthlyTds,
        IReadOnlyList<string> Notes,
        string Disclaimer);

    public static bool IsTdsRule(string? code, string? ruleType)
    {
        var type = (ruleType ?? string.Empty).Trim();
        if (string.Equals(type, "TDS", StringComparison.OrdinalIgnoreCase))
            return true;

        var c = (code ?? string.Empty).Trim();
        if (c.Length == 0)
            return false;

        return c.Equals("TDS", StringComparison.OrdinalIgnoreCase)
            || c.StartsWith("TDS-", StringComparison.OrdinalIgnoreCase)
            || c.StartsWith("TDS_", StringComparison.OrdinalIgnoreCase)
            || c.Contains("TDS", StringComparison.OrdinalIgnoreCase);
    }

    public static TdsConfigurationDocument DefaultConfiguration(string financialYear = DefaultFinancialYear)
    {
        var newSlabs = new List<TdsSlabBand>
        {
            new(0m, 400000m, 0m, "Up to ₹4,00,000"),
            new(400000m, 800000m, 5m, "₹4,00,000 – ₹8,00,000"),
            new(800000m, 1200000m, 10m, "₹8,00,000 – ₹12,00,000"),
            new(1200000m, 1600000m, 15m, "₹12,00,000 – ₹16,00,000"),
            new(1600000m, 2000000m, 20m, "₹16,00,000 – ₹20,00,000"),
            new(2000000m, 2400000m, 25m, "₹20,00,000 – ₹24,00,000"),
            new(2400000m, null, 30m, "Above ₹24,00,000"),
        };

        var oldBelow60 = new List<TdsSlabBand>
        {
            new(0m, 250000m, 0m, "Up to ₹2,50,000"),
            new(250000m, 500000m, 5m, "₹2,50,000 – ₹5,00,000"),
            new(500000m, 1000000m, 20m, "₹5,00,000 – ₹10,00,000"),
            new(1000000m, null, 30m, "Above ₹10,00,000"),
        };

        var oldSenior = new List<TdsSlabBand>
        {
            new(0m, 300000m, 0m, "Up to ₹3,00,000"),
            new(300000m, 500000m, 5m, "₹3,00,000 – ₹5,00,000"),
            new(500000m, 1000000m, 20m, "₹5,00,000 – ₹10,00,000"),
            new(1000000m, null, 30m, "Above ₹10,00,000"),
        };

        var oldSuperSenior = new List<TdsSlabBand>
        {
            new(0m, 500000m, 0m, "Up to ₹5,00,000"),
            new(500000m, 1000000m, 20m, "₹5,00,000 – ₹10,00,000"),
            new(1000000m, null, 30m, "Above ₹10,00,000"),
        };

        var newRegime = new TdsRegimeConfig(
            RegimeCode: IndiaTaxRegimeCodes.New,
            StandardDeduction: 75000m,
            Slabs: newSlabs,
            AgeProfiles: null,
            Rebate: new TdsRebateConfig(true, 1200000m, 60000m, "Sec 87A"),
            MarginalRelief: new TdsMarginalReliefConfig(true, 1200000m, 1275000m),
            SurchargeTiers: Array.Empty<TdsSurchargeTierConfig>(),
            CessPercent: 4m,
            AllowChapterViaDeductions: false);

        var oldRegime = new TdsRegimeConfig(
            RegimeCode: IndiaTaxRegimeCodes.Old,
            StandardDeduction: 50000m,
            Slabs: oldBelow60,
            AgeProfiles:
            [
                new TdsAgeProfileSlabs("Below60", "Below 60 years", 0, 59, oldBelow60),
                new TdsAgeProfileSlabs("Senior", "Senior Citizen (60–79)", 60, 79, oldSenior),
                new TdsAgeProfileSlabs("SuperSenior", "Super Senior Citizen (80+)", 80, null, oldSuperSenior),
            ],
            Rebate: new TdsRebateConfig(true, 500000m, 12500m, "Sec 87A"),
            MarginalRelief: new TdsMarginalReliefConfig(false, 500000m, 512500m),
            SurchargeTiers: Array.Empty<TdsSurchargeTierConfig>(),
            CessPercent: 4m,
            AllowChapterViaDeductions: true);

        return new TdsConfigurationDocument(
            FinancialYear: financialYear,
            DefaultRegime: IndiaTaxRegimeCodes.New,
            SelectedAgeProfile: "Below60",
            RequiresLegalVerification: true,
            NewRegime: newRegime,
            OldRegime: oldRegime);
    }

    public static string DefaultSlabsJson(string financialYear = DefaultFinancialYear) =>
        JsonSerializer.Serialize(DefaultConfiguration(financialYear), JsonOpts);

    public static string DefaultRatesJson(string financialYear = DefaultFinancialYear) =>
        JsonSerializer.Serialize(new
        {
            financialYear,
            calculationMethod = "ProgressiveAnnualizedTds",
            defaultRegime = IndiaTaxRegimeCodes.New,
            cessPercent = 4m,
            requiresLegalVerification = true,
        }, JsonOpts);

    public static TdsConfigurationDocument ParseConfiguration(string? slabsJson, string? ratesJson = null)
    {
        var fallback = DefaultConfiguration();
        if (!string.IsNullOrWhiteSpace(slabsJson))
        {
            try
            {
                var doc = JsonSerializer.Deserialize<TdsConfigurationDocument>(slabsJson, JsonOpts);
                if (doc is not null && doc.NewRegime is not null && doc.OldRegime is not null)
                    return doc;
            }
            catch
            {
                // Fall back to default configuration when JSON is malformed or legacy.
            }
        }

        if (!string.IsNullOrWhiteSpace(ratesJson))
        {
            try
            {
                var doc = JsonSerializer.Deserialize<TdsConfigurationDocument>(ratesJson, JsonOpts);
                if (doc is not null && doc.NewRegime is not null && doc.OldRegime is not null)
                    return doc;
            }
            catch
            {
                // Ignore; default returned below.
            }
        }

        return fallback;
    }

    public static IReadOnlyList<string> ValidateConfiguration(
        string? slabsJson,
        string? ratesJson,
        DateOnly? effectiveFrom,
        DateOnly? effectiveTo)
    {
        var errors = new List<string>();
        if (effectiveFrom is { } from && effectiveTo is { } to && to < from)
            errors.Add("EffectiveTo cannot be earlier than EffectiveFrom.");

        TdsConfigurationDocument? doc = null;
        if (!string.IsNullOrWhiteSpace(slabsJson))
        {
            try
            {
                doc = JsonSerializer.Deserialize<TdsConfigurationDocument>(slabsJson, JsonOpts);
            }
            catch (JsonException)
            {
                errors.Add("TDS slab configuration JSON is invalid.");
                return errors;
            }
        }

        if (doc is null)
        {
            if (string.IsNullOrWhiteSpace(slabsJson) && string.IsNullOrWhiteSpace(ratesJson))
                return errors; // Caller warnings handle empty templates.
            doc = ParseConfiguration(slabsJson, ratesJson);
        }

        if (string.IsNullOrWhiteSpace(doc.FinancialYear))
            errors.Add("Financial Year is required for TDS configuration.");

        if (doc.NewRegime is null)
            errors.Add("New Regime configuration is required.");
        else
            ValidateRegime("New Regime", doc.NewRegime, errors);

        if (doc.OldRegime is null)
            errors.Add("Old Regime configuration is required.");
        else
            ValidateRegime("Old Regime", doc.OldRegime, errors);

        return errors;
    }

    static void ValidateRegime(string label, TdsRegimeConfig regime, List<string> errors)
    {
        if (regime.StandardDeduction < 0)
            errors.Add($"{label}: Standard deduction cannot be negative.");
        if (regime.CessPercent is < 0 or > 100)
            errors.Add($"{label}: Health & Education Cess must be between 0% and 100%.");

        if (regime.Rebate is not null)
        {
            if (regime.Rebate.MaxTaxableIncome < 0)
                errors.Add($"{label}: Rebate maximum income cannot be negative.");
            if (regime.Rebate.MaxRebateAmount < 0)
                errors.Add($"{label}: Rebate maximum amount cannot be negative.");
        }

        if (regime.MarginalRelief is { Enabled: true } mr)
        {
            if (mr.ThresholdIncome < 0)
                errors.Add($"{label}: Marginal relief threshold cannot be negative.");
            if (mr.CapIncome < mr.ThresholdIncome)
                errors.Add($"{label}: Marginal relief cap income must be >= threshold income.");
        }

        if (regime.AgeProfiles is { Count: > 0 } profiles)
        {
            foreach (var profile in profiles)
            {
                ValidateSlabList($"{label} ({profile.Label})", profile.Slabs, errors);
            }
        }
        else
        {
            ValidateSlabList(label, regime.Slabs, errors);
        }
    }

    static void ValidateSlabList(string context, IReadOnlyList<TdsSlabBand>? slabs, List<string> errors)
    {
        if (slabs is null || slabs.Count == 0)
        {
            errors.Add($"{context}: At least one tax slab is required.");
            return;
        }

        var ordered = slabs.OrderBy(s => s.Min).ToList();
        if (ordered[0].Min < 0)
            errors.Add($"{context}: Minimum income cannot be negative.");

        for (var i = 0; i < ordered.Count; i++)
        {
            var band = ordered[i];
            var idx = i + 1;
            if (band.Min < 0)
                errors.Add($"{context} slab #{idx}: Minimum income cannot be negative.");
            if (band.RatePercent is < 0 or > 100)
                errors.Add($"{context} slab #{idx}: Tax rate must be between 0% and 100%.");
            if (band.Max is decimal max && max <= band.Min)
                errors.Add($"{context} slab #{idx}: Maximum income must be greater than minimum income.");

            if (i == 0) continue;
            var prev = ordered[i - 1];
            if (prev.Max is null)
            {
                errors.Add($"{context} slab #{idx - 1}: Open-ended slab must be the last slab.");
                continue;
            }
            if (band.Min < prev.Max.Value)
                errors.Add($"{context} slab #{idx}: Overlaps previous slab (min {band.Min:0} < previous max {prev.Max.Value:0}).");
            else if (band.Min > prev.Max.Value)
                errors.Add($"{context} slab #{idx}: Gap detected after previous slab (previous max {prev.Max.Value:0}, next min {band.Min:0}).");
        }
    }

    public static TdsCalculationResult Calculate(
        TdsConfigurationDocument config,
        TdsCalculationInput input)
    {
        var regimeCode = NormalizeRegime(input.Regime ?? config.DefaultRegime);
        var regime = string.Equals(regimeCode, IndiaTaxRegimeCodes.Old, StringComparison.OrdinalIgnoreCase)
            ? config.OldRegime
            : config.NewRegime;

        var ageProfile = string.IsNullOrWhiteSpace(input.AgeProfile)
            ? (string.IsNullOrWhiteSpace(config.SelectedAgeProfile) ? "Below60" : config.SelectedAgeProfile)
            : input.AgeProfile.Trim();

        var activeSlabs = ResolveActiveSlabs(regime, ageProfile);
        var orderedSlabs = activeSlabs.OrderBy(s => s.Min).ToList();

        var remainingMonths = Math.Clamp(input.RemainingMonths <= 0 ? 12 : input.RemainingMonths, 1, 12);
        var monthlyGross = Math.Max(0m, Round2(input.MonthlyGross));
        var previousEmployerIncome = Math.Max(0m, Round2(input.PreviousEmployerIncome));
        var ytdTaxable = Math.Max(0m, Round2(input.YtdTaxable));

        // Build annual gross either from explicit annual override or standard annualized projection:
        // YTD + (MonthlyGross * RemainingMonths) + PreviousEmployerIncome.
        decimal periodTaxable;
        int remainingAfterCurrent;
        if (input.AnnualGrossOverride is decimal annualOverride && annualOverride >= 0m)
        {
            periodTaxable = Round2(annualOverride / remainingMonths);
            remainingAfterCurrent = remainingMonths - 1;
            // Absorb any 1-paise rounding delta from annual/N so estimatedAnnualGross == annualOverride exactly.
            ytdTaxable = Round2(annualOverride - (periodTaxable * remainingMonths));
            if (ytdTaxable < 0m)
            {
                periodTaxable = Math.Floor((annualOverride / remainingMonths) * 100m) / 100m;
                ytdTaxable = Round2(annualOverride - (periodTaxable * remainingMonths));
            }
            previousEmployerIncome = 0m;
        }
        else
        {
            periodTaxable = monthlyGross;
            remainingAfterCurrent = remainingMonths - 1;
        }

        // Convert Global Payroll TDS config into IndiaSalaryTaxCalculator inputs so progressive slab,
        // rebate, marginal relief, surcharge, cess, and monthly withholding reuse the shared India tax engine.
        var brackets = orderedSlabs
            .Select((s, idx) => new IndiaTaxBracketConfig(s.Min, s.Max, s.RatePercent, idx + 1))
            .ToList();

        var surchargeTiers = (regime.SurchargeTiers ?? Array.Empty<TdsSurchargeTierConfig>())
            .Select(t => new IndiaSurchargeTier(t.FromInclusive, t.ToInclusive, t.RatePercent))
            .ToList();

        var regimeStatutory = new IndiaRegimeStatutoryConfig(
            TaxRegimeCode: regimeCode,
            LegalFrameworkCode: "IN-IT-ACT",
            WithholdingSection: "192",
            StandardDeductionAmount: Math.Max(0m, regime.StandardDeduction),
            RebateMaxIncome: regime.Rebate is { Enabled: true } ? regime.Rebate.MaxTaxableIncome : null,
            RebateMaxAmount: regime.Rebate is { Enabled: true } ? regime.Rebate.MaxRebateAmount : null,
            RebateSectionRef: regime.Rebate?.SectionRef ?? "Sec 87A",
            CessPercent: Math.Max(0m, regime.CessPercent),
            SurchargeTiers: surchargeTiers,
            MarginalRelief: regime.MarginalRelief is { Enabled: true }
                ? new IndiaMarginalReliefConfig(true, regime.MarginalRelief.ThresholdIncome, regime.MarginalRelief.CapIncome)
                : null,
            IsDefaultRegime: true,
            SourceUrl: null,
            LegalReference: config.FinancialYear,
            RequiresCaReview: config.RequiresLegalVerification);

        var deductionCategories = new List<IndiaDeductionCategoryConfig>
        {
            new("EXEMPTIONS_DEDUCTIONS", "Exemptions & Chapter VI-A Deductions", "Ch VI-A / Sec 10", null,
                AppliesToNewRegime: regime.AllowChapterViaDeductions,
                AppliesToOldRegime: true),
        };

        var ruleSet = new IndiaTaxRuleSetConfig(
            RuleSetVersionPublicId: Guid.Empty,
            RevisionCode: config.FinancialYear,
            ApprovalStatus: GlobalTaxRuleSetStatuses.Active,
            CurrencyCode: "INR",
            TaxPeriodCode: config.FinancialYear,
            EffectiveFrom: new DateOnly(2026, 4, 1),
            EffectiveTo: new DateOnly(2027, 3, 31),
            SourceUrl: null,
            Brackets: brackets,
            RegimesByCode: new Dictionary<string, IndiaRegimeStatutoryConfig>(StringComparer.OrdinalIgnoreCase)
            {
                [regimeCode] = regimeStatutory,
            },
            DeductionCategories: deductionCategories);

        var declarations = new List<IndiaDeclarationItemInput>();
        var rawDeductions = Math.Max(0m, Round2(input.ExemptionsAndDeductions));
        if (rawDeductions > 0m)
        {
            declarations.Add(new IndiaDeclarationItemInput(
                "EXEMPTIONS_DEDUCTIONS",
                rawDeductions,
                rawDeductions,
                "Approved"));
        }

        var periodStart = input.PayrollPeriodStart ?? new DateOnly(2026, 4, 1);
        var periodEnd = periodStart.AddMonths(1).AddDays(-1);
        var taxInput = new IndiaSalaryTaxInput(
            CompanyId: 0,
            EmployeeId: 0,
            PeriodStart: periodStart,
            PeriodEnd: periodEnd,
            TaxRegimeElection: regimeCode,
            ElectionIsValid: true,
            PeriodComponents: [new IndiaComponentAmount("TAXABLE_SALARY", periodTaxable, "Taxable", 100m)],
            CommittedYtdTaxable: ytdTaxable,
            CommittedYtdWithheld: Math.Max(0m, Round2(input.TdsAlreadyDeducted)),
            PreviousEmployerTaxable: previousEmployerIncome,
            PreviousEmployerTaxDeducted: Math.Max(0m, Round2(input.PreviousTds)),
            DeclarationItems: declarations,
            RuleSet: ruleSet,
            IsPreview: true,
            RemainingPaymentsAfterCurrentOverride: remainingAfterCurrent);

        var calc = IndiaSalaryTaxCalculator.Calculate(taxInput);

        // Compute slab-wise breakdown for UI preview & Formula Builder Test Run.
        var slabBreakdown = BuildSlabBreakdown(calc.EstimatedAnnualTaxableIncome, orderedSlabs);
        var taxAfterRelief = Math.Max(0m, Round2(calc.TaxOnSlabs - calc.RebateApplied - calc.MarginalReliefApplied));

        var notes = new List<string>
        {
            $"TDS ({config.FinancialYear}, {regimeCode} Regime{(regimeCode == IndiaTaxRegimeCodes.Old ? $" / {ageProfile}" : "")}): Annual Gross = {calc.EstimatedAnnualGrossTaxable:0.00}, Taxable = {calc.EstimatedAnnualTaxableIncome:0.00}.",
            $"Tax before rebate/relief = {calc.TaxOnSlabs:0.00}; Rebate = {calc.RebateApplied:0.00}; Marginal Relief = {calc.MarginalReliefApplied:0.00}; Cess ({regime.CessPercent:0.##}%) = {calc.CessApplied:0.00}.",
            $"Annual Tax = {calc.AnnualLiability:0.00}; Prior TDS = {calc.PriorCommittedTds:0.00}; Remaining = {calc.RemainingLiability:0.00}; Monthly TDS ({remainingMonths} mo) = {calc.PeriodWithholding:0.00}.",
        };
        if (config.RequiresLegalVerification)
            notes.Add(DefaultDisclaimer);

        return new TdsCalculationResult(
            FinancialYear: config.FinancialYear,
            SelectedRegime: regimeCode,
            AgeProfile: regimeCode == IndiaTaxRegimeCodes.Old ? ageProfile : "Standard",
            MonthlyGross: monthlyGross,
            AnnualGross: calc.EstimatedAnnualGrossTaxable,
            StandardDeduction: calc.StandardDeductionApplied,
            EligibleDeductions: calc.ApprovedDeductionsApplied,
            TaxableAnnualIncome: calc.EstimatedAnnualTaxableIncome,
            SlabBreakdown: slabBreakdown,
            TaxBeforeRebateAndRelief: calc.TaxOnSlabs,
            Rebate: calc.RebateApplied,
            MarginalRelief: calc.MarginalReliefApplied,
            TaxAfterRelief: taxAfterRelief,
            Surcharge: calc.SurchargeApplied,
            CessPercent: regime.CessPercent,
            Cess: calc.CessApplied,
            TotalAnnualTax: calc.AnnualLiability,
            PreviousEmployerIncome: previousEmployerIncome,
            PreviousTds: Math.Max(0m, Round2(input.PreviousTds)),
            TdsAlreadyDeducted: calc.PriorCommittedTds,
            RemainingAnnualLiability: calc.RemainingLiability,
            RemainingMonths: remainingMonths,
            MonthlyTds: calc.PeriodWithholding,
            Notes: notes,
            Disclaimer: DefaultDisclaimer);
    }

    static IReadOnlyList<TdsSlabBand> ResolveActiveSlabs(TdsRegimeConfig regime, string ageProfile)
    {
        if (regime.AgeProfiles is { Count: > 0 } profiles)
        {
            var match = profiles.FirstOrDefault(p =>
                string.Equals(p.ProfileCode, ageProfile, StringComparison.OrdinalIgnoreCase))
                ?? profiles[0];
            if (match.Slabs is { Count: > 0 })
                return match.Slabs;
        }
        return regime.Slabs;
    }

    static IReadOnlyList<TdsSlabBreakdownLine> BuildSlabBreakdown(
        decimal annualTaxable,
        IReadOnlyList<TdsSlabBand> orderedSlabs)
    {
        var list = new List<TdsSlabBreakdownLine>(orderedSlabs.Count);
        foreach (var band in orderedSlabs)
        {
            var upper = band.Max ?? decimal.MaxValue;
            var slice = annualTaxable > band.Min
                ? Round2(Math.Min(annualTaxable, upper) - band.Min)
                : 0m;
            if (slice < 0m) slice = 0m;
            var bandTax = Round2(slice * band.RatePercent / 100m);
            var label = !string.IsNullOrWhiteSpace(band.Label)
                ? band.Label!
                : FormatRangeLabel(band.Min, band.Max);
            list.Add(new TdsSlabBreakdownLine(band.Min, band.Max, band.RatePercent, slice, bandTax, label));
        }
        return list;
    }

    static string FormatRangeLabel(decimal min, decimal? max)
    {
        if (max is null) return $"Above ₹{min:N0}";
        if (min <= 0m) return $"Up to ₹{max.Value:N0}";
        return $"₹{min:N0} – ₹{max.Value:N0}";
    }

    static string NormalizeRegime(string? value)
    {
        var v = (value ?? string.Empty).Trim();
        if (v.Equals("Old", StringComparison.OrdinalIgnoreCase)
            || v.Equals("OldRegime", StringComparison.OrdinalIgnoreCase))
            return IndiaTaxRegimeCodes.Old;
        return IndiaTaxRegimeCodes.New;
    }

    public static FormulaNode BuildEmployeeTdsAst() =>
        FormulaAstFactory.If(
            FormulaAstFactory.Binary(">",
                FormulaAstFactory.Var(RemainingLiabilityVar),
                FormulaAstFactory.Number(0m)),
            FormulaAstFactory.Call("Round",
                FormulaAstFactory.Binary("/",
                    FormulaAstFactory.Var(RemainingLiabilityVar),
                    FormulaAstFactory.Call("Max",
                        FormulaAstFactory.Number(1m),
                        FormulaAstFactory.Var(RemainingMonthsVar))),
                FormulaAstFactory.Number(2m)),
            FormulaAstFactory.Number(0m));

    public static string SerializeEmployeeTdsAst() =>
        FormulaNode.Serialize(BuildEmployeeTdsAst());

    public static void SeedContextFromResult(IDictionary<string, decimal> context, TdsCalculationResult r)
    {
        context[AnnualGrossVar] = r.AnnualGross;
        context[StandardDeductionVar] = r.StandardDeduction;
        context[EligibleDeductionsVar] = r.EligibleDeductions;
        context[TaxableIncomeVar] = r.TaxableAnnualIncome;
        context[AnnualTaxVar] = r.TotalAnnualTax;
        context[PriorTdsVar] = r.TdsAlreadyDeducted;
        context[RemainingLiabilityVar] = r.RemainingAnnualLiability;
        context[RemainingMonthsVar] = r.RemainingMonths;
        context[MonthlyTdsVar] = r.MonthlyTds;
        context[CessPercentVar] = r.CessPercent;
        context[RegimeCodeVar] = string.Equals(r.SelectedRegime, IndiaTaxRegimeCodes.Old, StringComparison.OrdinalIgnoreCase) ? 2m : 1m;
    }

    public sealed record TdsRegimeComparisonResult(
        TdsCalculationResult OldRegime,
        TdsCalculationResult NewRegime,
        decimal AnnualTaxDifference,
        decimal MonthlyTdsDifference,
        string LowerTaxRegime,
        string AdvisoryNote);

    /// <summary>
    /// Evaluates both Old Regime and New Regime side-by-side for the same employee inputs.
    /// Strictly for decision support — never overwrites an employee's selected regime.
    /// </summary>
    public static TdsRegimeComparisonResult CompareRegimes(
        TdsConfigurationDocument config,
        TdsCalculationInput input)
    {
        var oldResult = Calculate(config, input with { Regime = IndiaTaxRegimeCodes.Old });
        var newResult = Calculate(config, input with { Regime = IndiaTaxRegimeCodes.New });
        var annualDiff = Round2(oldResult.TotalAnnualTax - newResult.TotalAnnualTax);
        var monthlyDiff = Round2(oldResult.MonthlyTds - newResult.MonthlyTds);
        var lower = annualDiff > 0m
            ? IndiaTaxRegimeCodes.New
            : annualDiff < 0m
                ? IndiaTaxRegimeCodes.Old
                : "Equal";
        var note = lower == "Equal"
            ? "Both regimes produce the exact same annual tax liability for these inputs. Advisory only — payroll uses the employee's selected regime."
            : $"{lower} Regime results in ₹{Math.Abs(annualDiff):N2} lower annual tax (₹{Math.Abs(monthlyDiff):N2}/month). Advisory only — payroll uses the employee's selected regime.";

        return new TdsRegimeComparisonResult(
            oldResult,
            newResult,
            annualDiff,
            monthlyDiff,
            lower,
            note);
    }

    public static GlobalPayrollTdsRegimeSummaryDto ToRegimeSummary(TdsCalculationResult r) =>
        new(
            r.SelectedRegime,
            r.AgeProfile,
            r.AnnualGross,
            r.StandardDeduction,
            r.EligibleDeductions,
            r.TaxableAnnualIncome,
            r.TaxBeforeRebateAndRelief,
            r.Rebate,
            r.MarginalRelief,
            r.Surcharge,
            r.Cess,
            r.TotalAnnualTax,
            r.RemainingAnnualLiability,
            r.MonthlyTds,
            r.SlabBreakdown.Select(s => new GlobalPayrollTdsSlabBreakdownDto(
                s.Min, s.Max, s.RatePercent, s.TaxableAmount, s.TaxAmount, s.Label)).ToList());

    public static GlobalPayrollTdsRegimeComparisonDto ToRegimeComparisonDto(TdsRegimeComparisonResult c) =>
        new(
            ToRegimeSummary(c.OldRegime),
            ToRegimeSummary(c.NewRegime),
            c.AnnualTaxDifference,
            c.MonthlyTdsDifference,
            c.LowerTaxRegime,
            c.AdvisoryNote);

    public static GlobalPayrollTdsSimulationBreakdownDto ToSimulationBreakdown(
        TdsCalculationResult r,
        TdsRegimeComparisonResult? comparison = null) =>
        new(
            r.FinancialYear,
            r.SelectedRegime,
            r.AgeProfile,
            r.MonthlyGross,
            r.AnnualGross,
            r.StandardDeduction,
            r.EligibleDeductions,
            r.TaxableAnnualIncome,
            r.TaxBeforeRebateAndRelief,
            r.Rebate,
            r.MarginalRelief,
            r.TaxAfterRelief,
            r.Surcharge,
            r.CessPercent,
            r.Cess,
            r.TotalAnnualTax,
            r.PreviousEmployerIncome,
            r.PreviousTds,
            r.TdsAlreadyDeducted,
            r.RemainingAnnualLiability,
            r.RemainingMonths,
            r.MonthlyTds,
            r.SlabBreakdown.Select(s => new GlobalPayrollTdsSlabBreakdownDto(
                s.Min, s.Max, s.RatePercent, s.TaxableAmount, s.TaxAmount, s.Label)).ToList(),
            comparison is null ? null : ToRegimeComparisonDto(comparison));

    public static FormulaTestRunBreakdownDto ToFormulaTestRunBreakdown(
        TdsCalculationResult r,
        TdsRegimeComparisonResult? comparison = null) =>
        new(
            EligibleWage: r.TaxableAnnualIncome,
            Eligible: r.TotalAnnualTax > 0m ? 1m : 0m,
            EmployeeContribution: r.MonthlyTds,
            EmployerContribution: 0m,
            Notes: string.Join(" ", r.Notes),
            TdsBreakdown: ToSimulationBreakdown(r, comparison));

    static decimal Round2(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}
