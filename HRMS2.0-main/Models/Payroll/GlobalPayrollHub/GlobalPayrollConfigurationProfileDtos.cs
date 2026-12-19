#nullable enable
namespace Hrms.Models.Payroll.GlobalPayrollHub;

public sealed record GlobalPayrollConfigurationProfileSummaryDto(
    int TotalProfiles,
    int DraftProfiles,
    int ValidatedProfiles,
    int PublishedProfiles,
    int AverageReadinessPercentage);

public sealed record GlobalPayrollConfigurationProfileListItemDto(
    Guid Id,
    Guid OrganizationId,
    string OrganizationName,
    Guid LegalEntityId,
    string LegalEntityName,
    Guid CountryPackId,
    string CountryPackName,
    string CountryCode,
    string CountryPackVersionLabel,
    Guid ConfigurationTemplateId,
    string ConfigurationTemplateName,
    Guid ConfigurationTemplateVersionId,
    string VersionLabel,
    string CurrencyCode,
    string Status,
    int ReadinessPercentage,
    DateTime? LastUpdated);

public sealed record GlobalPayrollConfigurationProfileModuleDto(
    string ModuleKey,
    string Title,
    string Group,
    string Status,
    bool IsMandatory,
    string? Summary);

public sealed record GlobalPayrollConfigurationProfileActivityDto(
    Guid Id,
    string Action,
    string Summary,
    DateTime CreatedDate,
    long? ActorUserId);

public sealed record GlobalPayrollConfigurationProfileValidationDto(
    string Status,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> PendingModules,
    int ReadinessPercentage,
    string? ReadinessMessage);

public sealed record GlobalPayrollConfigurationProfileDetailDto(
    Guid Id,
    Guid OrganizationId,
    string OrganizationName,
    Guid LegalEntityId,
    string LegalEntityName,
    string LegalEntityCode,
    Guid CountryPackId,
    string CountryPackName,
    string CountryCode,
    string CountryName,
    Guid CountryPackVersionId,
    string CountryPackVersionLabel,
    Guid ConfigurationTemplateId,
    string ConfigurationTemplateName,
    Guid ConfigurationTemplateVersionId,
    string TemplateVersionLabel,
    Guid? CalculationSettingsId,
    Guid? CalculationSettingsVersionId,
    string? CalculationSettingsVersionLabel,
    Guid? PayslipTemplateId,
    Guid? PayslipTemplateVersionId,
    string? PayslipTemplateVersionLabel,
    string CurrencyCode,
    string Status,
    string VersionLabel,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    int ReadinessPercentage,
    string? ReadinessMessage,
    int ConfiguredModuleCount,
    int PendingModuleCount,
    int MandatoryModuleCount,
    DateTime CreatedDate,
    DateTime? LastUpdated,
    IReadOnlyList<GlobalPayrollConfigurationProfileModuleDto> Modules,
    IReadOnlyList<GlobalPayrollConfigurationProfileActivityDto> Activities);

public sealed class SaveGlobalPayrollConfigurationProfileDto
{
    public Guid? Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid LegalEntityId { get; set; }
    public Guid CountryPackId { get; set; }
    public Guid? CountryPackVersionId { get; set; }
    public Guid ConfigurationTemplateId { get; set; }
    public Guid? ConfigurationTemplateVersionId { get; set; }
    public string? CurrencyCode { get; set; }
    public string? VersionLabel { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string Status { get; set; } = "Draft";
}

public sealed class ResolveGlobalPayrollConfigurationProfileDto
{
    public Guid? OrganizationId { get; set; }
    public Guid? LegalEntityId { get; set; }
    public Guid? CountryPackId { get; set; }
    public Guid? ConfigurationTemplateId { get; set; }
    public Guid? ConfigurationTemplateVersionId { get; set; }
}

public sealed class ConfigurationProfileLifecycleActionDto
{
    public string? Notes { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
}
