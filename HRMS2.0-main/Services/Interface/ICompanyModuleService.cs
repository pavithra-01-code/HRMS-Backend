#nullable enable
using Hrms.Models.Access;

namespace Hrms.Services.Interface;

public interface ICompanyModuleService
{
    /// <summary>Every known module with its on/off state for the current company.</summary>
    Task<IReadOnlyList<CompanyModuleStateDto>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Turns a module on or off for the current company (Super Admin only).</summary>
    Task<CompanyModuleStateDto> SaveAsync(string key, bool isEnabled, CancellationToken cancellationToken);
}
