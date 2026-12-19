#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalTax.Us;

public static class UsFilingStatusCodes
{
    public const string SingleOrMfs = "SingleOrMfs";
    public const string MarriedFilingJointly = "MarriedFilingJointly";
    public const string HeadOfHousehold = "HeadOfHousehold";
}

public static class UsPayFrequencyCodes
{
    public const string Weekly = "Weekly";
    public const string Biweekly = "Biweekly";
    public const string Semimonthly = "Semimonthly";
    public const string Monthly = "Monthly";
    public const string Quarterly = "Quarterly";
    public const string Semiannual = "Semiannual";
    public const string Annual = "Annual";
    public const string Daily = "Daily";
}

public sealed record UsPercentageMethodRow(
    decimal AtLeast,
    decimal? ButLessThan,
    decimal TentativeAmount,
    decimal RatePercent,
    decimal ExcessOver);

public sealed record UsPercentageMethodSchedule(
    string FilingStatus,
    bool Step2Checked,
    IReadOnlyList<UsPercentageMethodRow> Rows);

public sealed record UsNraAdjustmentRow(string PayFrequency, decimal AddToWagesForFitOnly);

public sealed record UsFitTableConfig(
    Guid PublicId,
    int TaxYear,
    string PublicationCode,
    string PublicationVersion,
    string SourceUrl,
    string ApprovalStatus,
    bool RequiresIrsReview,
    decimal StandardDeductionMfj,
    decimal StandardDeductionOther,
    decimal LegacyAllowanceAmount,
    decimal OptionalFlatSupplementalRatePercent,
    decimal MandatoryFlatSupplementalRatePercent,
    decimal? MandatoryFlatThresholdYtd,
    IReadOnlyList<UsPercentageMethodSchedule> Schedules,
    IReadOnlyList<UsNraAdjustmentRow> NraTable1Legacy,
    IReadOnlyList<UsNraAdjustmentRow> NraTable2Current);

public sealed record UsFormW4Election(
    Guid? PublicId,
    string FormVersion,
    int TaxYear,
    string FilingStatus,
    bool MultipleJobsStep2,
    decimal Step3CreditsAnnual,
    decimal Step4aOtherIncomeAnnual,
    decimal Step4bDeductionsAnnual,
    decimal Step4cExtraWithholdingPerPeriod,
    bool ClaimExemption,
    int? ExemptionTaxYear,
    bool IsNonresidentAlien,
    int? LegacyAllowances,
    bool IsDefaultNoForm,
    bool IsLegacy2019OrEarlier);

public sealed record UsFitWageComponent(string ComponentCode, decimal Amount, string TreatmentCode, decimal? TaxablePercent);

public sealed record UsFitCalculationInput(
    long CompanyId,
    long EmployeeId,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    string PayFrequency,
    UsFormW4Election W4,
    UsFitTableConfig Tables,
    IReadOnlyList<UsFitWageComponent> Components,
    decimal? OverrideFitTaxableWages,
    bool IsSupplemental,
    string? SupplementalMethod, // Aggregate | OptionalFlat | MandatoryFlat
    decimal YtdSupplementalWages,
    bool IsPreview);

public sealed record UsFitCalculationResult(
    int TaxYear,
    string PublicationVersion,
    Guid TableSetPublicId,
    string FilingStatus,
    string PayFrequency,
    int PayPeriodsPerYear,
    decimal PeriodFitTaxableWages,
    decimal NraFitOnlyAddOn,
    decimal AnnualizedWages,
    decimal AdjustedAnnualWage,
    decimal TentativeAnnualWithholding,
    decimal TentativePeriodWithholding,
    decimal Step3CreditPeriod,
    decimal ExtraWithholding,
    decimal PeriodWithholding,
    string MethodCode,
    IReadOnlyList<string> Trace,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> ValidationErrors,
    bool IsBlocked,
    bool IsExempt);
