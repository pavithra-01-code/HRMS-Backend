#nullable enable
namespace Hrms.Models.Payroll.GlobalPayrollHub;

public sealed record GlobalPayrollCountryPackSummaryDto(
    int TotalCountries,
    int ActiveCountryPacks,
    int DraftCountryPacks,
    int PublishedVersions);

public sealed record GlobalPayrollCountryPackListItemDto(
    Guid Id,
    string Code,
    string Name,
    string CountryCode,
    string CountryName,
    string? Region,
    string CurrencyCode,
    string? DefaultPayrollFrequency,
    string CurrentVersionLabel,
    int AssignedLegalEntityCount,
    string Status,
    DateTime? LastUpdated);

public sealed record GlobalPayrollCountryPackConfigSectionDto(
    string SectionKey,
    string Title,
    string Description,
    string Status,
    string? Summary,
    bool IsMandatory);

public sealed record GlobalPayrollCountryPackVersionDto(
    Guid Id,
    string VersionLabel,
    string Status,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    bool IsImmutable,
    DateTime CreatedDate,
    long? CreatedBy,
    DateTime? ApprovedDate,
    long? ApprovedBy,
    DateTime? PublishedDate,
    long? PublishedBy,
    string? Notes,
    string? EmployeeFieldSchemaJson = null,
    int EmployeeFieldCount = 0);

public sealed record GlobalPayrollCountryPackActivityDto(
    Guid Id,
    string Action,
    string Summary,
    DateTime CreatedDate,
    long? ActorUserId);

public sealed record GlobalPayrollCountryPackDetailDto(
    Guid Id,
    string Code,
    string Name,
    string CountryCode,
    string CountryName,
    string? Region,
    string CurrencyCode,
    int? CurrencyPrecision,
    string? DefaultPayrollFrequency,
    string? DefaultTimeZoneId,
    string? DefaultFinancialYear,
    string? DefaultWeekStart,
    string Status,
    string CurrentVersionLabel,
    Guid? CurrentVersionId,
    DateTime CreatedDate,
    DateTime? LastUpdated,
    int ConfiguredSectionCount,
    int PendingSectionCount,
    int MandatorySectionCount,
    int PercentComplete,
    string ReadinessMessage,
    IReadOnlyList<GlobalPayrollCountryPackConfigSectionDto> ConfigurationSections,
    IReadOnlyList<GlobalPayrollLegalEntityListItemDto> LegalEntities,
    IReadOnlyList<GlobalPayrollCountryPackVersionDto> Versions,
    IReadOnlyList<GlobalPayrollCountryPackActivityDto> Activities);

public sealed class SaveGlobalPayrollCountryPackDto
{
    public Guid? Id { get; set; }
    public string CountryCode { get; set; } = "IN";
    public string? Code { get; set; }
    public string? Name { get; set; }
    public string? Region { get; set; }
    public string CurrencyCode { get; set; } = "INR";
    public int? CurrencyPrecision { get; set; } = 2;
    public string? DefaultTimeZoneId { get; set; }
    public string? DefaultFinancialYear { get; set; }
    public string? DefaultPayrollFrequency { get; set; }
    public string? DefaultWeekStart { get; set; }
    public string Status { get; set; } = "Draft";
}

public sealed class CreateCountryPackVersionDto
{
    public string? VersionLabel { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string? Notes { get; set; }
    public Guid? SourceVersionId { get; set; }
    public string? EmployeeFieldSchemaJson { get; set; }
}

public sealed class SaveCountryPackEmployeeFieldSchemaDto
{
    public Guid? VersionId { get; set; }
    public string? SchemaVersion { get; set; } = "v1";
    public List<GlobalPayrollEmployeeFieldDefinitionDto> Fields { get; set; } = [];
}

public sealed class AssignCountryPackDto
{
    public Guid LegalEntityId { get; set; }
    public Guid? VersionId { get; set; }
    public string? Notes { get; set; }
    public bool ConfirmReplaceExisting { get; set; }
}

public sealed class CountryPackLifecycleActionDto
{
    public Guid? VersionId { get; set; }
    public string? Notes { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
}
