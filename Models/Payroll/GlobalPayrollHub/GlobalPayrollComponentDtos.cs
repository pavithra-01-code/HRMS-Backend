#nullable enable
namespace Hrms.Models.Payroll.GlobalPayrollHub;

public sealed record GlobalPayrollComponentSummaryDto(
    int TotalComponents,
    int ActiveComponents,
    int DraftComponents,
    int InactiveComponents);

public sealed record GlobalPayrollComponentListItemDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string Category,
    string Status,
    string CurrentVersionLabel,
    Guid? CurrentVersionId,
    string? CalculationType,
    string? FormulaReference,
    string? Taxability,
    IReadOnlyList<string> CountryCodes,
    DateOnly? EffectiveFrom,
    DateTime? LastUpdated,
    string? CurrencyCode = null,
    string? FormulaStatus = null);

public sealed record GlobalPayrollComponentVersionDto(
    Guid Id,
    string VersionLabel,
    string Status,
    bool IsImmutable,
    string? CalculationType,
    string? FormulaReference,
    string? CalculationBase,
    string? Taxability,
    string? Pensionability,
    string? SocialInsuranceClassification,
    string? EmployerContributionClassification,
    string? ProrationRule,
    string? RoundingRule,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    IReadOnlyList<string> CountryCodes,
    string? EligibilityJson,
    DateTime CreatedDate,
    long? CreatedBy,
    DateTime? ModifiedDate,
    long? ModifiedBy,
    string? CurrencyCode = null);

public sealed record GlobalPayrollComponentActivityDto(
    Guid Id,
    string Action,
    string Summary,
    DateTime CreatedDate,
    long? ActorUserId);

public sealed record GlobalPayrollComponentDetailDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string Category,
    string Status,
    string CurrentVersionLabel,
    Guid? CurrentVersionId,
    DateTime CreatedDate,
    DateTime? LastUpdated,
    GlobalPayrollComponentVersionDto? CurrentVersion,
    IReadOnlyList<GlobalPayrollComponentVersionDto> Versions,
    IReadOnlyList<GlobalPayrollComponentActivityDto> Activities);

public sealed class SaveGlobalPayrollComponentDto
{
    public Guid? Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string Category { get; set; } = "Earnings";
    public string Status { get; set; } = "Draft";
    public string? CalculationType { get; set; }
    public string? FormulaReference { get; set; }
    public string? CalculationBase { get; set; }
    public string? Taxability { get; set; }
    public string? Pensionability { get; set; }
    public string? SocialInsuranceClassification { get; set; }
    public string? EmployerContributionClassification { get; set; }
    public string? ProrationRule { get; set; }
    public string? RoundingRule { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public List<string> CountryCodes { get; set; } = [];
    public string? CurrencyCode { get; set; }
    public string? EligibilityJson { get; set; }
}

public sealed record SeedUaeComponentsResultDto(
    int CreatedCount,
    int SkippedCount,
    int TotalInCatalog,
    IReadOnlyList<string> CreatedCodes);

public sealed class CreateComponentVersionDto
{
    public string? VersionLabel { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public Guid? SourceVersionId { get; set; }
}
