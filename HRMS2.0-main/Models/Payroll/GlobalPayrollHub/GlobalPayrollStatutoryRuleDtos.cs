#nullable enable
namespace Hrms.Models.Payroll.GlobalPayrollHub;

public sealed record GlobalPayrollStatutoryRuleSummaryDto(
    int TotalRules,
    int DraftRules,
    int PublishedRules,
    int CountryCount);

public sealed record GlobalPayrollStatutoryRuleListItemDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string CountryCode,
    string RuleType,
    string Status,
    string CurrentVersionLabel,
    Guid? CurrentVersionId,
    decimal? EmployeeRate,
    decimal? EmployerRate,
    decimal? WageCeiling,
    DateOnly? EffectiveFrom,
    DateTime? LastUpdated);

public sealed record GlobalPayrollStatutoryRuleVersionDto(
    Guid Id,
    string VersionLabel,
    string Status,
    bool IsImmutable,
    string? RatesJson,
    string? SlabsJson,
    decimal? EmployeeRate,
    decimal? EmployerRate,
    decimal? WageCeiling,
    decimal? ContributionCeiling,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    string? Notes,
    DateTime CreatedDate,
    long? CreatedBy,
    DateTime? ModifiedDate,
    long? ModifiedBy,
    DateTime? PublishedDate,
    long? PublishedBy);

public sealed record GlobalPayrollStatutoryRuleActivityDto(
    Guid Id,
    string Action,
    string Summary,
    DateTime CreatedDate,
    long? ActorUserId);

public sealed record GlobalPayrollStatutoryRuleDetailDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string CountryCode,
    string RuleType,
    string Status,
    string CurrentVersionLabel,
    Guid? CurrentVersionId,
    DateTime CreatedDate,
    DateTime? LastUpdated,
    string Disclaimer,
    GlobalPayrollStatutoryRuleVersionDto? CurrentVersion,
    IReadOnlyList<GlobalPayrollStatutoryRuleVersionDto> Versions,
    IReadOnlyList<GlobalPayrollStatutoryRuleActivityDto> Activities);

public sealed class SaveGlobalPayrollStatutoryRuleDto
{
    public Guid? Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string CountryCode { get; set; } = "IN";
    public string RuleType { get; set; } = "Contribution";
    public string Status { get; set; } = "Draft";
    public string? RatesJson { get; set; }
    public string? SlabsJson { get; set; }
    public decimal? EmployeeRate { get; set; }
    public decimal? EmployerRate { get; set; }
    public decimal? WageCeiling { get; set; }
    public decimal? ContributionCeiling { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string? Notes { get; set; }
}

public sealed class CreateStatutoryRuleVersionDto
{
    public string? VersionLabel { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public Guid? SourceVersionId { get; set; }
}

public sealed class ValidateStatutoryRuleDto
{
    public Guid? Id { get; set; }
    public string? CountryCode { get; set; }
    /// <summary>Statutory rule code (e.g. PF-IN, FED-US) for adapter-specific logic.</summary>
    public string? RuleCode { get; set; }
    public string? RuleType { get; set; }
    public string? RatesJson { get; set; }
    public string? SlabsJson { get; set; }
    public decimal? EmployeeRate { get; set; }
    public decimal? EmployerRate { get; set; }
    public decimal? WageCeiling { get; set; }
    public decimal? ContributionCeiling { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
}

public sealed record GlobalPayrollStatutoryRuleValidationDto(
    bool IsValid,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings,
    string Disclaimer);

public sealed class SimulateStatutoryRuleDto
{
    public Guid? Id { get; set; }
    public string? CountryCode { get; set; }
    /// <summary>Statutory rule code (e.g. PF-IN, FED-US) for adapter-specific logic.</summary>
    public string? RuleCode { get; set; }
    public decimal GrossWage { get; set; }
    /// <summary>
    /// Optional Basic salary for PF eligible-wage Min(Basic, Gross, Ceiling).
    /// When omitted, Gross is used (legacy Min(Gross, Ceiling) behaviour).
    /// </summary>
    public decimal? BasicWage { get; set; }
    /// <summary>Optional HRA amount for ESI eligible wage (Basic + HRA + SPECIAL).</summary>
    public decimal? HraAmount { get; set; }
    /// <summary>Optional Special Allowance for ESI eligible wage / PT wage.</summary>
    public decimal? SpecialAllowanceAmount { get; set; }
    /// <summary>Payroll month start used for PT half-yearly installment month index.</summary>
    public DateOnly? PayrollPeriodStart { get; set; }
    public decimal? PtPriorCumulativeWage { get; set; }
    public decimal? PtPriorDeducted { get; set; }
    public decimal? PtPriorLiability { get; set; }
    public string? PtAssessmentPeriodKey { get; set; }
    public IReadOnlyList<string>? PtProcessedMonths { get; set; }
    public decimal? EmployeeRate { get; set; }
    public decimal? EmployerRate { get; set; }
    public decimal? WageCeiling { get; set; }
    public decimal? ContributionCeiling { get; set; }
    public string? RatesJson { get; set; }
    public string? SlabsJson { get; set; }
    // Optional TDS simulation overrides (progressive annual-to-monthly tax).
    public string? TdsRegime { get; set; }
    public string? TdsAgeProfile { get; set; }
    public decimal? TdsExemptionsDeductions { get; set; }
    public decimal? TdsPreviousEmployerIncome { get; set; }
    public decimal? TdsPreviousTds { get; set; }
    public decimal? TdsAlreadyDeducted { get; set; }
    public int? TdsRemainingMonths { get; set; }
    public decimal? TdsAnnualGrossOverride { get; set; }
    // Optional UAE (AE) employee-specific statutory context (scheme, nationality, ILOE auth, EOSB service).
    public string? EmployeeNationality { get; set; }
    public string? UaeGpssaScheme { get; set; }
    public DateOnly? UaeFirstTimeContributorDate { get; set; }
    public string? UaeSector { get; set; }
    public bool? UaeGovernmentSupportEligible { get; set; }
    public bool? UaeIloePayrollDeductionAuthorized { get; set; }
    public decimal? UaeServiceYears { get; set; }
    public decimal? UaeUnpaidAbsenceYears { get; set; }
    public decimal? UaePreviousAccruedEosb { get; set; }
    public string? UaeEosbCalculationMode { get; set; }
}

public sealed record GlobalPayrollTdsSlabBreakdownDto(
    decimal Min,
    decimal? Max,
    decimal RatePercent,
    decimal TaxableAmount,
    decimal TaxAmount,
    string Label);

public sealed record GlobalPayrollTdsRegimeSummaryDto(
    string Regime,
    string AgeProfile,
    decimal AnnualGross,
    decimal StandardDeduction,
    decimal EligibleDeductions,
    decimal TaxableAnnualIncome,
    decimal SlabTax,
    decimal Rebate,
    decimal MarginalRelief,
    decimal Surcharge,
    decimal Cess,
    decimal TotalAnnualTax,
    decimal RemainingAnnualLiability,
    decimal MonthlyTds,
    IReadOnlyList<GlobalPayrollTdsSlabBreakdownDto> SlabBreakdown);

public sealed record GlobalPayrollTdsRegimeComparisonDto(
    GlobalPayrollTdsRegimeSummaryDto OldRegime,
    GlobalPayrollTdsRegimeSummaryDto NewRegime,
    decimal AnnualTaxDifference,
    decimal MonthlyTdsDifference,
    string LowerTaxRegime,
    string AdvisoryNote);

public sealed record GlobalPayrollTdsSimulationBreakdownDto(
    string FinancialYear,
    string SelectedRegime,
    string AgeProfile,
    decimal MonthlyGross,
    decimal AnnualGross,
    decimal StandardDeduction,
    decimal EligibleDeductions,
    decimal TaxableAnnualIncome,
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
    IReadOnlyList<GlobalPayrollTdsSlabBreakdownDto> SlabBreakdown,
    GlobalPayrollTdsRegimeComparisonDto? RegimeComparison = null);

public sealed record GlobalPayrollEsiComponentBreakdownDto(
    string ComponentCode,
    string ComponentLabel,
    decimal Amount,
    bool IncludedInEsi);

public sealed record GlobalPayrollEsiSimulationBreakdownDto(
    decimal TotalGrossSalary,
    decimal EsiWageBase,
    decimal EligibilityThreshold,
    string ContributionPeriod,
    bool ContinueContributionPeriodEnabled,
    bool CoveredInCurrentPeriod,
    string EligibilityStatus,
    string EligibilityReason,
    bool IsEligible,
    decimal EmployeeRatePercent,
    decimal EmployeeEsi,
    decimal EmployerRatePercent,
    decimal EmployerEsi,
    decimal TotalEsiContribution,
    string RoundingMethod,
    int Precision,
    string EmployeeFormulaPreview,
    string EmployerFormulaPreview,
    IReadOnlyList<GlobalPayrollEsiComponentBreakdownDto> ComponentBreakdown);

public sealed record GlobalPayrollStatutoryRuleSimulationDto(
    string CountryCode,
    string AdapterLabel,
    decimal GrossWage,
    decimal WageBase,
    decimal EmployeeContribution,
    decimal EmployerContribution,
    decimal TotalContribution,
    string Disclaimer,
    IReadOnlyList<string> Notes,
    GlobalPayrollTdsSimulationBreakdownDto? TdsBreakdown = null,
    decimal GovernmentSupportContribution = 0m,
    GlobalPayrollEsiSimulationBreakdownDto? EsiBreakdown = null);
