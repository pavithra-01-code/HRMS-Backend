#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalTax.Mauritius;

public static class MauritiusPayeTreatmentCodes
{
    public const string TaxableEmolument = "TaxableEmolument";
    public const string Exempt = "Exempt";
    public const string TravellingExcluded = "TravellingExcluded";
    public const string PrescribedBonus = "PrescribedBonus";
    public const string Arrears = "Arrears";
    public const string DirectorFee = "DirectorFee";
    public const string Fringe = "Fringe";
}

public sealed record MauritiusTaxBracket(
    decimal FromInclusive,
    decimal? ToInclusive,
    decimal RatePercent,
    decimal TentativeTaxBelow);

public sealed record MauritiusDependentDeductionSchedule(
    decimal Zero,
    decimal One,
    decimal Two,
    decimal Three,
    decimal FourOrMore);

public sealed record MauritiusReliefCaps(
    decimal RetiredOrDisabledAdditional,
    decimal TertiaryEducationPerChild,
    decimal MedicalSelf,
    decimal MedicalFirstDependent,
    decimal MedicalOtherDependent,
    decimal CharitableDonationMax,
    decimal PersonalPensionMax,
    decimal PrivateSchoolPerChild,
    decimal CarerDeduction);

public sealed record MauritiusPayeRuleSetConfig(
    Guid PublicId,
    string IncomeYearCode,
    DateOnly IncomeYearStart,
    DateOnly IncomeYearEnd,
    string SourceUrl,
    string? EdfSourceUrl,
    string ApprovalStatus,
    bool RequiresMraReview,
    decimal MonthlyExemptionThreshold,
    decimal DirectorFlatRatePercent,
    decimal DirectorOptionalRatePercent,
    decimal MissingEdfFlatRatePercent,
    decimal MissingEdfOptionalRatePercent,
    decimal FairShareAnnualThreshold,
    decimal FairShareMonthlyEmolumentThreshold,
    decimal FairShareRatePercent,
    DateOnly FairShareEffectiveFrom,
    DateOnly FairShareEffectiveTo,
    IReadOnlyList<MauritiusTaxBracket> Brackets,
    MauritiusDependentDeductionSchedule DependentDeductions,
    MauritiusReliefCaps ReliefCaps);

public sealed record MauritiusEdfElection(
    Guid? PublicId,
    string IncomeYearCode,
    bool IsResident,
    bool IsDesignatedEdfEmployer,
    bool IsValid,
    bool HasAnyClaim,
    decimal TotalReliefsAnnual,
    int DependentCount,
    bool PreferOptionalFlatRate20);

public sealed record MauritiusWageComponent(string ComponentCode, decimal Amount, string TreatmentCode);

public sealed record MauritiusPayeCalculationInput(
    long CompanyId,
    long EmployeeId,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    MauritiusPayeRuleSetConfig Rules,
    MauritiusEdfElection Edf,
    bool? IsResidentOverride,
    bool IsDailyPaid,
    bool IsDirectorFeesOnly,
    bool PreferDirectorOptional20,
    bool IncludesPrescribedBonus,
    bool BonusPaidSeparately,
    IReadOnlyList<MauritiusWageComponent> PeriodComponents,
    decimal PriorCumulativeEmoluments,
    decimal PriorCommittedPaye,
    decimal PriorCumulativeReliefsApplied,
    bool IsPreview);

public sealed record MauritiusPayeCalculationResult(
    string IncomeYearCode,
    Guid RuleConfigPublicId,
    string MethodCode,
    bool IsResident,
    bool EdfValid,
    decimal PeriodTaxableEmoluments,
    decimal PeriodPrescribedBonus,
    decimal PeriodDirectorFees,
    decimal CumulativeEmoluments,
    int MonthsFromJulyInclusive,
    bool CountsAsThirteenthMonth,
    decimal MonthlyReliefEntitlement,
    decimal CumulativeReliefs,
    decimal CumulativeChargeableIncome,
    decimal CumulativeTaxLiability,
    decimal PriorCommittedPaye,
    decimal PeriodPaye,
    decimal PeriodFairShareWithholding,
    decimal FairShareBaseEmoluments,
    IReadOnlyList<string> Trace,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> ValidationErrors,
    bool IsBlocked,
    bool IsExemptPeriod);
