using Hrms.Models.Common;

namespace Hrms.Models.Organization;

public sealed record OrgLookupDto(Guid Id, string Name, string? Extra = null);

public sealed record OrgLookupsDto(
    IReadOnlyList<OrgLookupDto> Companies,
    IReadOnlyList<string> Currencies,
    IReadOnlyList<string> TimeZones,
    IReadOnlyList<string> Months);

public sealed class OrgListFilter : PagedRequest
{
    public Guid? CompanyId { get; set; }
    public string? Status { get; set; }
    public string? IsLead { get; set; }
}

public sealed record CompanyProfileDto(
    Guid Id,
    string Code,
    string Name,
    string? LegalName,
    string? RegistrationNo,
    string? TaxNo,
    string? Email,
    string? Phone,
    string? Website,
    string? AddressLine1,
    string? AddressLine2,
    string? City,
    string? State,
    string? PostalCode,
    string? Country,
    string TimeZoneId,
    string CurrencyCode,
    int FiscalYearStartMonth,
    bool IsActive,
    DateTime CreatedDate);

public sealed class SaveCompanyProfileDto
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? LegalName { get; set; }
    public string? RegistrationNo { get; set; }
    public string? TaxNo { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Website { get; set; }
    public string? AddressLine1 { get; set; }
    public string? AddressLine2 { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? PostalCode { get; set; }
    public string? Country { get; set; }
    public string TimeZoneId { get; set; } = "India Standard Time";
    public string CurrencyCode { get; set; } = "INR";
    public int FiscalYearStartMonth { get; set; } = 4;
    public bool IsActive { get; set; } = true;
}

public sealed record DepartmentRowDto(
    Guid Id,
    Guid CompanyId,
    string CompanyCode,
    string CompanyName,
    string? Code,
    string Name,
    bool IsActive,
    DateTime CreatedDate);

public sealed class SaveDepartmentDto
{
    public Guid CompanyId { get; set; }
    public string? Code { get; set; }
    public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

public sealed record DesignationRowDto(
    Guid Id,
    Guid CompanyId,
    string CompanyCode,
    string CompanyName,
    string? Code,
    string Name,
    bool IsLead,
    bool IsActive,
    DateTime CreatedDate);

public sealed class SaveDesignationDto
{
    public Guid? CompanyId { get; set; }
    public string? Code { get; set; }
    public string Name { get; set; } = "";
    public bool IsLead { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed record BranchRowDto(
    Guid Id,
    Guid CompanyId,
    string CompanyCode,
    string CompanyName,
    string? Code,
    string Name,
    string? AddressLine1,
    string? AddressLine2,
    string? City,
    string? State,
    string? PostalCode,
    string? Country,
    string? TimeZoneId,
    decimal? Latitude,
    decimal? Longitude,
    bool IsHeadOffice,
    bool IsActive,
    DateTime CreatedDate);

public sealed class SaveBranchDto
{
    public Guid? CompanyId { get; set; }
    public string? Code { get; set; }
    public string Name { get; set; } = "";
    public string? AddressLine1 { get; set; }
    public string? AddressLine2 { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? PostalCode { get; set; }
    public string? Country { get; set; }
    public string? TimeZoneId { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public bool IsHeadOffice { get; set; }
    public bool IsActive { get; set; } = true;
}
