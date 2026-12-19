using Hrms.Models.Offboarding;

namespace Hrms.Services.Interface;

public interface IOffboardingApproverConfigService
{
    Task<OffboardingApproverSettingsDto> GetSettingsAsync(CancellationToken cancellationToken);
    Task<OffboardingApproverSettingsDto> SaveSettingsAsync(SaveOffboardingApproverSettingsDto dto, CancellationToken cancellationToken);
    Task<IReadOnlyList<ApproverRoleCardDto>> GetRoleCardsAsync(CancellationToken cancellationToken);
    Task<ApproverConfigLookupsDto> GetLookupsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<DeptHeadMappingDto>> ListDeptHeadMappingsAsync(string? search, string? status, CancellationToken cancellationToken);
    Task<DeptHeadMappingDto> SaveDeptHeadMappingAsync(Guid? id, SaveDeptHeadMappingDto dto, CancellationToken cancellationToken);
    Task<DeptHeadMappingDto> DeactivateDeptHeadMappingAsync(Guid id, string? remarks, CancellationToken cancellationToken);

    Task<IReadOnlyList<HrApproverMappingDto>> ListHrMappingsAsync(string? search, string? status, CancellationToken cancellationToken);
    Task<HrApproverMappingDto> SaveHrMappingAsync(Guid? id, SaveHrApproverMappingDto dto, CancellationToken cancellationToken);
    Task<HrApproverMappingDto> DeactivateHrMappingAsync(Guid id, string? remarks, CancellationToken cancellationToken);

    Task<ApproverValidationSummaryDto> ValidateConfigurationAsync(CancellationToken cancellationToken);

    Task<long?> ResolveDepartmentHeadEmployeeIdAsync(long companyId, long employeeId, long? departmentId, long? reportingManagerId, long? secondaryManagerId, CancellationToken cancellationToken);
    Task<long?> ResolveHrApproverEmployeeIdAsync(long companyId, long? departmentId, CancellationToken cancellationToken);
}
