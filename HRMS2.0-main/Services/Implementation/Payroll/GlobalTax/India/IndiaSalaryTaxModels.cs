#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalTax.India;

public static class IndiaTaxRegimeCodes
{
    public const string New = "New";
    public const string Old = "Old";
}

public sealed record IndiaTaxBracketConfig(
    decimal FromInclusive,
    decimal? ToInclusive,
    decimal RatePercent,
    int SortOrder);

public sealed record IndiaSurchargeTier(decimal FromInclusive, decimal? ToInclusive, decimal RatePercent);

public sealed record IndiaMarginalReliefConfig(
    bool Enabled,
    decimal ThresholdIncome,
    decimal CapIncome);

public sealed record IndiaDeductionCategoryConfig(
    string CategoryCode,
    string Name,
    string? StatutoryReference,
    decimal? MaxAmount,
    bool AppliesToNewRegime,
    bool AppliesToOldRegime);

public sealed record IndiaRegimeStatutoryConfig(
    string TaxRegimeCode,
    string LegalFrameworkCode,
    string? WithholdingSection,
    decimal StandardDeductionAmount,
    decimal? RebateMaxIncome,
    decimal? RebateMaxAmount,
    string? RebateSectionRef,
    decimal CessPercent,
    IReadOnlyList<IndiaSurchargeTier> SurchargeTiers,
    IndiaMarginalReliefConfig? MarginalRelief,
    bool IsDefaultRegime,
    string? SourceUrl,
    string? LegalReference,
    bool RequiresCaReview);

public sealed record IndiaTaxRuleSetConfig(
    Guid RuleSetVersionPublicId,
    string RevisionCode,
    string ApprovalStatus,
    string CurrencyCode,
    string TaxPeriodCode,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    string? SourceUrl,
    IReadOnlyList<IndiaTaxBracketConfig> Brackets,
    IReadOnlyDictionary<string, IndiaRegimeStatutoryConfig> RegimesByCode,
    IReadOnlyList<IndiaDeductionCategoryConfig> DeductionCategories);

public sealed record IndiaComponentAmount(
    string ComponentCode,
    decimal Amount,
    string TreatmentCode,
    decimal? TaxablePercent);

public sealed record IndiaDeclarationItemInput(
    string CategoryCode,
    decimal DeclaredAmount,
    decimal? ApprovedAmount,
    string Status);

public sealed record IndiaSalaryTaxInput(
    long CompanyId,
    long EmployeeId,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    string? TaxRegimeElection,
    bool ElectionIsValid,
    IReadOnlyList<IndiaComponentAmount> PeriodComponents,
    decimal CommittedYtdTaxable,
    decimal CommittedYtdWithheld,
    decimal PreviousEmployerTaxable,
    decimal PreviousEmployerTaxDeducted,
    IReadOnlyList<IndiaDeclarationItemInput> DeclarationItems,
    IndiaTaxRuleSetConfig RuleSet,
    bool IsPreview,
    int? RemainingPaymentsAfterCurrentOverride = null);

public sealed record IndiaSalaryTaxResult(
    string TaxPeriodCode,
    string LegalFrameworkCode,
    string? WithholdingSection,
    string TaxRegimeCode,
    Guid RuleSetVersionPublicId,
    string RuleSetRevision,
    string RuleSetApprovalStatus,
    decimal PeriodTaxableEarnings,
    decimal EstimatedAnnualGrossTaxable,
    decimal StandardDeductionApplied,
    decimal ApprovedDeductionsApplied,
    decimal EstimatedAnnualTaxableIncome,
    decimal TaxOnSlabs,
    decimal RebateApplied,
    decimal MarginalReliefApplied,
    decimal SurchargeApplied,
    decimal CessApplied,
    decimal AnnualLiability,
    decimal PriorCommittedTds,
    decimal RemainingLiability,
    int RemainingPaymentsAfterCurrent,
    int PaymentsIncludingCurrent,
    decimal PeriodWithholding,
    IReadOnlyList<string> Trace,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> ValidationErrors,
    bool IsBlocked);

public sealed record IndiaShadowComparisonResult(
    Guid? PublicId,
    long EmployeeId,
    string TaxPeriodCode,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    decimal V1PeriodWithholding,
    decimal V2PeriodWithholding,
    decimal DifferenceAmount,
    decimal? DifferencePercent,
    string Explanation,
    Guid? RuleSetVersionPublicId,
    string ValidationStatus,
    IndiaSalaryTaxResult? V2Detail);
