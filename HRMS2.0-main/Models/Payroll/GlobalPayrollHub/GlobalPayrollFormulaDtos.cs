#nullable enable
namespace Hrms.Models.Payroll.GlobalPayrollHub;

public sealed record GlobalPayrollFormulaListItemDto(
    Guid Id,
    string Code,
    string Name,
    string FormulaType,
    string? MappedComponentCode,
    string Status,
    string CountryCode,
    string CurrencyCode,
    Guid? CurrentVersionId,
    string? VersionLabel,
    string? ExpressionPreview,
    DateTime CreatedDate,
    DateTime? ModifiedDate);

public sealed record GlobalPayrollFormulaVersionDto(
    Guid Id,
    string VersionLabel,
    string Status,
    bool IsImmutable,
    string AstJson,
    string? ExpressionPreview,
    string ReturnType,
    int Precision,
    string Rounding,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    string? Notes,
    DateTime CreatedDate,
    DateTime? PublishedDate);

public sealed record GlobalPayrollFormulaTestCaseDto(
    Guid Id,
    string Name,
    string InputsJson,
    decimal ExpectedResult,
    decimal? LastActualResult,
    bool? LastPassed,
    DateTime? LastRunDate);

public sealed record GlobalPayrollFormulaDependencyDto(
    Guid Id,
    string? DependsOnFormulaCode,
    string? DependsOnComponentCode);

public sealed record GlobalPayrollFormulaActivityDto(
    Guid Id,
    string Action,
    string Summary,
    DateTime CreatedDate,
    long? ActorUserId);

public sealed record GlobalPayrollFormulaDetailDto(
    Guid Id,
    string Code,
    string Name,
    string FormulaType,
    string? MappedComponentCode,
    string Status,
    string CountryCode,
    string CurrencyCode,
    Guid? CurrentVersionId,
    GlobalPayrollFormulaVersionDto? CurrentVersion,
    IReadOnlyList<GlobalPayrollFormulaVersionDto> Versions,
    IReadOnlyList<GlobalPayrollFormulaTestCaseDto> TestCases,
    IReadOnlyList<GlobalPayrollFormulaDependencyDto> Dependencies,
    IReadOnlyList<GlobalPayrollFormulaActivityDto> Activities,
    DateTime CreatedDate,
    DateTime? ModifiedDate);

public sealed class SaveGlobalPayrollFormulaDto
{
    public Guid? Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string FormulaType { get; set; } = "Arithmetic";
    public string? MappedComponentCode { get; set; }
    public string CountryCode { get; set; } = "IN";
    public string CurrencyCode { get; set; } = "INR";
    public string? AstJson { get; set; }
    public string? ExpressionPreview { get; set; }
    public string ReturnType { get; set; } = "Decimal";
    public int Precision { get; set; } = 2;
    public string Rounding { get; set; } = "HalfUp";
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string? Notes { get; set; }
    public string Status { get; set; } = "Draft";
    public List<SaveFormulaDependencyDto>? Dependencies { get; set; }
}

public sealed class SaveFormulaDependencyDto
{
    public string? DependsOnFormulaCode { get; set; }
    public string? DependsOnComponentCode { get; set; }
}

public sealed class CreateFormulaVersionDto
{
    public string? VersionLabel { get; set; }
    public string? Notes { get; set; }
    public string? AstJson { get; set; }
    public string? ExpressionPreview { get; set; }
    public string? ReturnType { get; set; }
    public int? Precision { get; set; }
    public string? Rounding { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public List<SaveFormulaDependencyDto>? Dependencies { get; set; }
}

public sealed class ValidateFormulaDto
{
    public string? AstJson { get; set; }
    public string? FormulaType { get; set; }
    public string? CountryCode { get; set; }
    public string? FormulaCode { get; set; }
    public string? MappedComponentCode { get; set; }
    public List<SaveFormulaDependencyDto>? Dependencies { get; set; }
}

public sealed record GlobalPayrollFormulaValidationDto(
    bool IsValid,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Variables,
    int Depth,
    string? ExpressionPreview);

public sealed class FormulaTestRunDto
{
    public string? AstJson { get; set; }
    public Guid? FormulaId { get; set; }
    public Guid? VersionId { get; set; }
    public Dictionary<string, decimal> Inputs { get; set; } = new();
    public int? Precision { get; set; }
    public string? Rounding { get; set; }
    public decimal? ExpectedResult { get; set; }
}

public sealed record GlobalPayrollEosbTierBreakdownDto(
    int TierOrder,
    string Description,
    decimal FromYears,
    decimal? ToYears,
    decimal ServiceYearsInTier,
    decimal DaysPerYear,
    decimal GratuityDays,
    decimal TierAmount);

public sealed record GlobalPayrollEosbSimulationBreakdownDto(
    decimal EligibleServiceYears,
    decimal EligibleSalaryBase,
    string SalaryBaseVariable,
    decimal DailySalary,
    decimal DayDivisor,
    decimal ServiceThresholdYears,
    decimal MinEligibleServiceYears,
    decimal FirstPeriodYears,
    decimal FirstPeriodDaysPerYear,
    decimal FirstPeriodAmount,
    decimal SubsequentPeriodYears,
    decimal SubsequentPeriodDaysPerYear,
    decimal SubsequentPeriodAmount,
    decimal TotalBeforeCap,
    decimal MaxCapMonths,
    decimal? MaxCapAmount,
    bool CapApplied,
    decimal FinalGratuityAmount,
    bool ProratePartialYear,
    bool IsEmployerLiability,
    bool ReducesNetPay,
    string? Notes = null,
    bool IsEligible = true,
    string? EligibilityReason = null,
    bool DuplicateBlocked = false,
    IReadOnlyList<GlobalPayrollEosbTierBreakdownDto>? TierBreakdowns = null);

public sealed record GlobalPayrollGpssaSimulationBreakdownDto(
    string SchemeKey,
    string SchemeName,
    decimal InputSalary,
    decimal? MinContributionSalary,
    decimal? MaxContributionSalary,
    decimal ActualContributionSalary,
    bool ClampedByMin,
    bool ClampedByMax,
    decimal EmployeeRate,
    decimal EmployeeContribution,
    decimal EmployerRate,
    decimal EmployerContribution,
    bool GovernmentSupportEligible,
    decimal GovernmentSupportRate,
    decimal? GovernmentSupportMaxSalary,
    decimal GovernmentSupportAmount,
    decimal TotalEmployerAndGovtContribution,
    bool EmployerReducesNetPay,
    string? Notes = null,
    bool IsEligible = true,
    string? EligibilityReason = null,
    bool DuplicateBlocked = false,
    IReadOnlyList<string>? IncludedComponents = null);

public sealed record GlobalPayrollEmployerPensionSimulationBreakdownDto(
    string CalculationMethod,
    string SalaryBaseVariable,
    decimal InputSalary,
    decimal? MinContributionSalary,
    decimal? MaxContributionSalary,
    decimal UsedContributionSalary,
    bool ClampedByMin,
    bool ClampedByMax,
    decimal EmployerRate,
    decimal FixedContribution,
    decimal EmployerContribution,
    bool ExcludeGpssaCovered,
    bool EmployeeCoveredUnderGpssa,
    bool ExcludedByGpssa,
    bool IsEmployerLiability,
    decimal EmployerCostImpact,
    decimal EmployeeNetPayImpact,
    string? Notes = null);

public sealed record GlobalPayrollDamageRecoverySimulationBreakdownDto(
    string CalculationMethod,
    decimal InputRecoveryAmount,
    decimal ApprovedRecoveryAmount,
    decimal OutstandingBalance,
    decimal? MaxDeductionPerPeriod,
    decimal CalculatedDeduction,
    decimal RemainingBalance,
    bool IsApproved,
    bool DuplicateBlocked,
    bool ReducesNetPay,
    decimal NetPayImpact,
    string? Notes = null,
    string WageBase = "Salary.Basic",
    decimal WageBaseAmount = 0m,
    decimal PayrollDivisor = 30m,
    decimal DailyWage = 0m,
    decimal MaximumRecoveryDays = 5m,
    decimal MaximumRecoveryAmount = 0m,
    bool ApplyMaxWageLimit = true,
    bool ApplyMonthlyCap = false,
    decimal? MonthlyCapAmount = null,
    bool WageLimitApplied = false,
    bool MonthlyCapApplied = false);

public sealed record GlobalPayrollVariableEarningSimulationBreakdownDto(
    string ComponentCode,
    string CalculationType,
    decimal ApprovedInputAmount,
    decimal? CommissionRatePercent,
    decimal? MinimumThreshold,
    decimal? MaximumCap,
    decimal CalculatedAmount,
    bool IsApproved,
    bool DuplicateBlocked,
    bool IncreasesGrossPay,
    string ValidationStatus,
    string? Notes = null);

public sealed record GlobalPayrollLeaveEncashmentSimulationBreakdownDto(
    string EncashmentScenario,
    string WageBasis,
    decimal BasicSalary,
    decimal Divisor,
    decimal DailyBasicWage,
    decimal ApprovedEligibleLeaveDays,
    bool MaxEncashableDaysEnabled,
    decimal? MaxEncashableDays,
    decimal FinalEligibleDays,
    bool MaxPayoutEnabled,
    decimal? MaxPayoutAmount,
    decimal CalculatedPayout,
    decimal FinalPayout,
    bool DaysCapApplied,
    bool PayoutCapApplied,
    bool DuplicateBlocked,
    string Step1Formula,
    string Step2Formula,
    string Step3Formula,
    string Explanation);

public sealed record GlobalPayrollUaeOvertimeSimulationBreakdownDto(
    decimal BasicSalary,
    decimal DailyDivisor,
    decimal NormalHoursPerDay,
    decimal HourlyBasicWage,
    decimal DailyBasicWage,
    decimal NormalOtHours,
    decimal? NormalOtMaxHours,
    decimal NormalOtAppliedHours,
    decimal NormalOtPremiumPct,
    decimal NormalOtMultiplier,
    bool NormalOtEligible,
    string NormalOtReason,
    decimal NormalOtAmount,
    string NormalOtFormulaStep,
    decimal NightOtHours,
    decimal? NightOtMaxHours,
    decimal NightOtAppliedHours,
    decimal NightOtPremiumPct,
    decimal NightOtMultiplier,
    string NightWindowStart,
    string NightWindowEnd,
    bool IsShiftWorker,
    bool ExcludeShiftWorkers,
    bool NightOtEligible,
    string NightOtReason,
    decimal NightOtAmount,
    string NightOtFormulaStep,
    decimal RestDaysWorked,
    decimal SubstituteRestDays,
    string RestDayCompensationMethod,
    decimal RestDayPremiumPct,
    decimal RestDayMultiplier,
    bool RestDayEligible,
    string RestDayReason,
    decimal RestDayAmount,
    string RestDayFormulaStep,
    decimal TotalOvertimeEarnings,
    bool DuplicateBlocked,
    bool ApprovalRequired,
    bool Approved,
    string VerificationWarning,
    string LegalProvenance,
    IReadOnlyList<string> SummarySteps,
    string Explanation);

public sealed record GlobalPayrollUaeDeductionSimulationBreakdownDto(
    string DeductionType,
    string DeductionLabel,
    string CalculationMethod,
    decimal SalaryBase,
    decimal Divisor,
    decimal DailyWage,
    decimal Percentage,
    decimal OccurrenceCount,
    decimal AmountPerOccurrence,
    decimal OriginalAmount,
    decimal AlreadyRecovered,
    decimal OutstandingBalance,
    decimal ApprovedAmount,
    decimal? ConfiguredMaximum,
    decimal NoticePeriodRequired,
    decimal NoticePeriodServed,
    decimal UnservedNoticeDays,
    decimal ApprovedUnpaidDays,
    decimal EligibleMedicalBill,
    decimal CalculatedDeduction,
    decimal FinalDeduction,
    decimal RemainingBalance,
    bool IsApproved,
    bool DuplicateBlocked,
    bool IsEligible,
    string EligibilityReason,
    string LegalProvenance,
    string VerificationWarning,
    decimal AggregateDeductionsInPeriod,
    bool AggregateLimitExceeded,
    string AggregateValidationMessage,
    IReadOnlyList<string> FormulaSteps,
    string Explanation,
    decimal? MinimumRecoveryLimit = null,
    decimal? MaxRecoverySalaryPct = null,
    bool RecordActive = true,
    bool StartDateReached = true,
    string ComponentCode = "");

public sealed record FormulaTestRunBreakdownDto(
    decimal? EligibleWage,
    decimal? Eligible,
    decimal? EmployeeContribution,
    decimal? EmployerContribution,
    string? Notes = null,
    decimal? HalfYearlyAccumulatedWage = null,
    decimal? SelectedSlabAmount = null,
    decimal? HalfYearlyLiability = null,
    decimal? MonthlyDeduction = null,
    decimal? RemainingLiability = null,
    string? AssessmentPeriodKey = null,
    string? MonthAction = null,
    GlobalPayrollTdsSimulationBreakdownDto? TdsBreakdown = null,
    GlobalPayrollEosbSimulationBreakdownDto? EosbBreakdown = null,
    GlobalPayrollGpssaSimulationBreakdownDto? GpssaBreakdown = null,
    GlobalPayrollEmployerPensionSimulationBreakdownDto? EmployerPensionBreakdown = null,
    GlobalPayrollDamageRecoverySimulationBreakdownDto? DamageRecoveryBreakdown = null,
    GlobalPayrollVariableEarningSimulationBreakdownDto? VariableEarningBreakdown = null,
    GlobalPayrollEsiSimulationBreakdownDto? EsiBreakdown = null,
    GlobalPayrollLeaveEncashmentSimulationBreakdownDto? LeaveEncashmentBreakdown = null,
    GlobalPayrollUaeOvertimeSimulationBreakdownDto? UaeOvertimeBreakdown = null,
    GlobalPayrollUaeDeductionSimulationBreakdownDto? UaeDeductionBreakdown = null);

public sealed record FormulaTestRunResultDto(
    bool Success,
    decimal? Result,
    string? Error,
    int Steps,
    int Depth,
    bool? Passed,
    string? ExpressionPreview,
    FormulaTestRunBreakdownDto? Breakdown = null);

public sealed record GlobalPayrollFormulaVariableDto(
    string Code,
    string Label,
    string Group,
    string DataType,
    string? Description);

public sealed record GlobalPayrollFormulaFunctionDto(
    string Name,
    string Signature,
    string Description,
    string Group);

public sealed class FormulaListParams
{
    public string? Search { get; set; }
    public string? CountryCode { get; set; }
    public string? Status { get; set; }
    public string? FormulaType { get; set; }
    /// <summary>Filter by mapped global component / statutory rule code.</summary>
    public string? MappedComponentCode { get; set; }
}

public sealed record SeedUaeCalculationConfigResultDto(
    int FormulasCreated,
    int FormulasSkipped,
    int StatutoryCreated,
    int StatutorySkipped,
    IReadOnlyList<string> CreatedFormulaCodes,
    IReadOnlyList<string> CreatedStatutoryCodes);
