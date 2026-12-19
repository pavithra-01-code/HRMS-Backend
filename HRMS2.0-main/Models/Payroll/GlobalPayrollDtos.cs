namespace Hrms.Models.Payroll;

public sealed record PayrollLegalEntityDto(
    Guid Id,
    string Code,
    string Name,
    string CountryCode,
    string CurrencyCode,
    string? Locale,
    string? TimeZoneId,
    string? RegistrationNumber,
    string? TaxIdentifier,
    bool IsDefault,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    bool IsActive);

public sealed class SavePayrollLegalEntityDto
{
    public Guid? Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string CountryCode { get; set; } = "IN";
    public string CurrencyCode { get; set; } = "INR";
    public string? Locale { get; set; }
    public string? TimeZoneId { get; set; }
    public string? RegistrationNumber { get; set; }
    public string? TaxIdentifier { get; set; }
    public bool IsDefault { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed record EmployeeEmploymentAssignmentDto(
    Guid Id,
    Guid EmployeeId,
    Guid LegalEntityId,
    Guid? BranchId,
    string WorkCountryCode,
    string? TaxResidenceCountryCode,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    bool IsActive);

public sealed class SaveEmployeeEmploymentAssignmentDto
{
    public Guid EmployeeId { get; set; }
    public Guid LegalEntityId { get; set; }
    public Guid? BranchId { get; set; }
    public string WorkCountryCode { get; set; } = "IN";
    public string? TaxResidenceCountryCode { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public bool IsActive { get; set; } = true;
}
