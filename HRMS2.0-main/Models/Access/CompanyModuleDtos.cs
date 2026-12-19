#nullable enable
namespace Hrms.Models.Access;

/// <summary>One module's switch state for the signed-in company.</summary>
public sealed record CompanyModuleStateDto(
    string Key,
    bool IsEnabled,
    bool CanDisable,
    string? ModifiedByName,
    DateTime? ModifiedDate);

public sealed record SaveCompanyModuleDto(bool IsEnabled);
