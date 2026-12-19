#nullable enable
namespace Hrms.Models.Payroll.GlobalPayrollHub;

public sealed record GlobalPayrollTemplateSummaryDto(
    int TotalTemplates,
    int ActiveTemplates,
    int DraftTemplates,
    int PublishedVersions);

public sealed record GlobalPayrollTemplateListItemDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    Guid OrganizationId,
    string OrganizationName,
    Guid? LegalEntityId,
    string? LegalEntityName,
    string CountryCode,
    string CountryName,
    string CountryPackVersionLabel,
    string? PayrollFrequency,
    string CurrencyCode,
    int AssignedEmployeeCount,
    string Status,
    DateTime? LastUpdated);

public sealed record GlobalPayrollTemplateConfigSectionDto(
    string SectionKey,
    string Title,
    string Description,
    string Status,
    string? Summary,
    bool IsMandatory);

public sealed record GlobalPayrollTemplateComponentDto(
    Guid Id,
    string ComponentCode,
    string ComponentName,
    string Category,
    string? CalculationType,
    string? CalculationBase,
    string? FormulaReference,
    string? Taxability,
    string? Pensionability,
    bool IsProrated,
    int SortOrder,
    DateOnly? EffectiveFrom,
    string Status);

public sealed record GlobalPayrollTemplateFormulaDto(
    Guid Id,
    string FormulaName,
    string FormulaVersion,
    string FormulaType,
    string? MappedComponentCode,
    string? Summary,
    string Status);

public sealed record GlobalPayrollTemplateStructureDto(
    Guid Id,
    string StructureCode,
    string StructureName,
    string? EmployeeCategory,
    string? SalaryBasis,
    string? ComponentSummary,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    string Status);

public sealed record GlobalPayrollTemplatePolicyDto(
    Guid Id,
    string PolicyKey,
    string PolicyName,
    string? PolicyValue,
    string Status);

public sealed record GlobalPayrollTemplateEligibilityDto(
    Guid Id,
    string RuleKey,
    string RuleType,
    string? RuleValue,
    string? Summary,
    DateOnly? EffectiveFrom,
    string Status);

public sealed record GlobalPayrollTemplateVersionDto(
    Guid Id,
    string VersionLabel,
    string Status,
    Guid CountryPackVersionId,
    string CountryPackVersionLabel,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    bool IsImmutable,
    DateTime CreatedDate,
    long? CreatedBy,
    DateTime? ValidatedDate,
    long? ValidatedBy,
    DateTime? ApprovedDate,
    long? ApprovedBy,
    DateTime? PublishedDate,
    long? PublishedBy,
    string? Notes);

public sealed record GlobalPayrollTemplateActivityDto(
    Guid Id,
    string Action,
    string Summary,
    DateTime CreatedDate,
    long? ActorUserId);

public sealed record GlobalPayrollTemplateValidationDto(
    string Status,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> PendingSections,
    int ReadinessPercentage);

public sealed record GlobalPayrollTemplateDetailDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    Guid OrganizationId,
    string OrganizationName,
    Guid? LegalEntityId,
    string? LegalEntityName,
    string CountryCode,
    string CountryName,
    Guid CountryPackId,
    string CountryPackName,
    Guid? CountryPackVersionId,
    string CountryPackVersionLabel,
    string CurrencyCode,
    string? DefaultPayrollFrequency,
    string Status,
    string CurrentVersionLabel,
    Guid? CurrentVersionId,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    int AssignedEmployeeCount,
    DateTime CreatedDate,
    DateTime? LastUpdated,
    int ConfiguredSectionCount,
    int PendingSectionCount,
    int MandatorySectionCount,
    int PercentComplete,
    string ReadinessMessage,
    int ComponentCount,
    int FormulaCount,
    int StructureCount,
    int PolicyCount,
    IReadOnlyList<GlobalPayrollTemplateConfigSectionDto> ConfigurationSections,
    IReadOnlyList<GlobalPayrollTemplateComponentDto> Components,
    IReadOnlyList<GlobalPayrollTemplateFormulaDto> Formulas,
    IReadOnlyList<GlobalPayrollTemplateStructureDto> SalaryStructures,
    IReadOnlyList<GlobalPayrollTemplatePolicyDto> Policies,
    IReadOnlyList<GlobalPayrollTemplateEligibilityDto> EligibilityRules,
    IReadOnlyList<GlobalPayrollLegalEntityListItemDto> LegalEntities,
    IReadOnlyList<GlobalPayrollTemplateVersionDto> Versions,
    IReadOnlyList<GlobalPayrollTemplateActivityDto> Activities);

public sealed class SaveGlobalPayrollConfigurationTemplateDto
{
    public Guid? Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid? LegalEntityId { get; set; }
    public string CountryCode { get; set; } = "IN";
    public Guid CountryPackId { get; set; }
    public Guid? CountryPackVersionId { get; set; }
    public string CurrencyCode { get; set; } = "INR";
    public string? DefaultPayrollFrequency { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string Status { get; set; } = "Draft";
}

public sealed class SaveGlobalPayrollTemplateConfigurationDto
{
    public Guid? VersionId { get; set; }
    public List<SaveTemplateComponentDto> Components { get; set; } = [];
    public List<SaveTemplateFormulaDto> Formulas { get; set; } = [];
    public List<SaveTemplateStructureDto> SalaryStructures { get; set; } = [];
    public List<SaveTemplatePolicyDto> Policies { get; set; } = [];
    public List<SaveTemplateEligibilityDto> EligibilityRules { get; set; } = [];
}

public sealed class SaveTemplateComponentDto
{
    public string ComponentCode { get; set; } = "";
    public string ComponentName { get; set; } = "";
    public string Category { get; set; } = "Earning";
    public string? CalculationType { get; set; }
    public string? CalculationBase { get; set; }
    public string? FormulaReference { get; set; }
    public string? Taxability { get; set; }
    public string? Pensionability { get; set; }
    public bool IsProrated { get; set; }
    public int SortOrder { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public string Status { get; set; } = "Active";
}

public sealed class SaveTemplateFormulaDto
{
    public string FormulaName { get; set; } = "";
    public string FormulaVersion { get; set; } = "v1.0";
    public string FormulaType { get; set; } = "Fixed";
    public string? MappedComponentCode { get; set; }
    public string? Summary { get; set; }
    public string Status { get; set; } = "Active";
}

public sealed class SaveTemplateStructureDto
{
    public string StructureCode { get; set; } = "";
    public string StructureName { get; set; } = "";
    public string? EmployeeCategory { get; set; }
    public string? SalaryBasis { get; set; }
    public string? ComponentSummary { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string Status { get; set; } = "Active";
}

public sealed class SaveTemplatePolicyDto
{
    public string PolicyKey { get; set; } = "";
    public string PolicyName { get; set; } = "";
    public string? PolicyValue { get; set; }
    public string Status { get; set; } = "Active";
}

public sealed class SaveTemplateEligibilityDto
{
    public string RuleKey { get; set; } = "";
    public string RuleType { get; set; } = "";
    public string? RuleValue { get; set; }
    public string? Summary { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public string Status { get; set; } = "Active";
}

public sealed class CreateTemplateVersionDto
{
    public string? VersionLabel { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string? Notes { get; set; }
    public Guid? SourceVersionId { get; set; }
}

public sealed class AssignTemplateDto
{
    public Guid LegalEntityId { get; set; }
    public Guid? VersionId { get; set; }
    public string? Notes { get; set; }
    public bool ConfirmReplaceExisting { get; set; }
}

public sealed class TemplateLifecycleActionDto
{
    public Guid? VersionId { get; set; }
    public string? Notes { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
}
