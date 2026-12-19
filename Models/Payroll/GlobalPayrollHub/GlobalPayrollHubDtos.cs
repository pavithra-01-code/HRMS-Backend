#nullable enable
namespace Hrms.Models.Payroll.GlobalPayrollHub;

public sealed record GlobalPayrollDashboardDto(
    int Organizations,
    int LegalEntities,
    int Countries,
    int ActiveConfigurations);

public sealed record GlobalPayrollOrganizationDto(
    Guid Id,
    string Code,
    string Name,
    string Status,
    int LegalEntityCount,
    DateTime CreatedDate,
    DateTime? ModifiedDate,
    string? Description = null,
    string? OrganizationType = null,
    string? TenantName = null,
    string? DefaultCurrencyCode = null,
    string? DefaultTimeZoneId = null,
    IReadOnlyList<string>? CountryCodes = null,
    Guid? ParentOrganizationId = null,
    string? ParentOrganizationName = null);

public sealed record GlobalPayrollOrganizationSummaryDto(
    int TotalOrganizations,
    int ActiveOrganizations,
    int TotalLegalEntities,
    int CountriesCovered);

public sealed record GlobalPayrollOrganizationDetailDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string? OrganizationType,
    Guid? ParentOrganizationId,
    string? ParentOrganizationName,
    string? PrimaryContact,
    string? ContactEmail,
    string? ContactPhone,
    string? Address,
    string? DefaultCurrencyCode,
    string? DefaultTimeZoneId,
    string Status,
    string TenantName,
    int LegalEntityCount,
    int CountriesCovered,
    int ConfiguredSectionCount,
    int PendingSectionCount,
    int PercentComplete,
    string ReadinessMessage,
    DateTime CreatedDate,
    DateTime? LastUpdated,
    IReadOnlyList<GlobalPayrollLegalEntityListItemDto> LegalEntities,
    IReadOnlyList<GlobalPayrollOrganizationCountryDto> Countries,
    IReadOnlyList<GlobalPayrollOrganizationActivityDto> Activities);

public sealed record GlobalPayrollOrganizationCountryDto(
    string CountryCode,
    string CountryName,
    int LegalEntityCount,
    IReadOnlyList<string> Currencies);

public sealed record GlobalPayrollOrganizationActivityDto(
    Guid Id,
    string Action,
    string Summary,
    DateTime CreatedDate,
    long? ActorUserId);

public sealed class SaveGlobalPayrollOrganizationDto
{
    public Guid? Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string? OrganizationType { get; set; }
    public Guid? ParentOrganizationId { get; set; }
    public string? PrimaryContact { get; set; }
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    public string? Address { get; set; }
    public string? DefaultCurrencyCode { get; set; }
    public string? DefaultTimeZoneId { get; set; }
    public string Status { get; set; } = "Active";
}

public sealed record GlobalPayrollLegalEntityListItemDto(
    Guid Id,
    string Code,
    string Name,
    Guid OrganizationId,
    string OrganizationName,
    string CountryCode,
    string CountryName,
    string CurrencyCode,
    string ConfigurationStatus,
    string Status,
    DateTime CreatedDate,
    DateTime? LastUpdated);

public sealed record GlobalPayrollConfigurationSectionDto(
    string SectionKey,
    string Title,
    string Description,
    string Status,
    string? Summary,
    bool IsMandatory);

public sealed record GlobalPayrollConfigurationReadinessDto(
    Guid LegalEntityId,
    int CompletedCount,
    int PendingCount,
    int MandatoryTotal,
    int PercentComplete,
    bool IsReady,
    string Message,
    IReadOnlyList<GlobalPayrollConfigurationSectionDto> Sections);

public sealed record GlobalPayrollLegalEntityDetailDto(
    Guid Id,
    string Code,
    string Name,
    Guid OrganizationId,
    string OrganizationName,
    string CountryCode,
    string CountryName,
    string? StateProvince,
    string? RegistrationNumber,
    string CurrencyCode,
    string? TimeZoneId,
    string? FinancialYear,
    string? PayrollFrequency,
    string? Address,
    string ConfigurationStatus,
    string Status,
    DateTime CreatedDate,
    DateTime? LastUpdated,
    GlobalPayrollConfigurationReadinessDto Readiness);

public sealed class SaveGlobalPayrollLegalEntityDto
{
    public Guid? Id { get; set; }
    public Guid OrganizationId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string CountryCode { get; set; } = "IN";
    public string? StateProvince { get; set; }
    public string? RegistrationNumber { get; set; }
    public string CurrencyCode { get; set; } = "INR";
    public string? TimeZoneId { get; set; }
    public string? FinancialYear { get; set; }
    public string? PayrollFrequency { get; set; }
    public string? Address { get; set; }
    public string Status { get; set; } = "Active";
}

public sealed record GlobalPayrollCountryPackDto(
    Guid Id,
    string Code,
    string Name,
    string CountryCode,
    string VersionLabel,
    string CurrencyCode,
    string Status);

public sealed record GlobalPayrollCountryOptionDto(
    string Code,
    string Name,
    string DefaultCurrency,
    string DefaultTimeZone);
