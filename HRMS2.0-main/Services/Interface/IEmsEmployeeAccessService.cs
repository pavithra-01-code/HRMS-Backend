using Hrms.Models.Ems;

namespace Hrms.Services.Interface;

public interface IEmsEmployeeAccessService
{
    Task<EmsEmployeeAccessStatsDto> GetStatsAsync(CancellationToken cancellationToken);

    Task<EmsEmployeeAccessListResultDto> GetListAsync(
        string? search,
        long? departmentId,
        string? emsAccess,
        string? agentStatus,
        string? sortBy,
        bool sortDesc,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<EmsEmployeeAccessDetailDto> GetDetailAsync(Guid employeePublicId, CancellationToken cancellationToken);

    Task EnableAsync(Guid employeePublicId, CancellationToken cancellationToken);

    Task DisableAsync(Guid employeePublicId, CancellationToken cancellationToken);

    Task<EmsEmployeeAccessBulkResultDto> BulkEnableAsync(
        IReadOnlyList<Guid> employeePublicIds,
        CancellationToken cancellationToken);

    Task<EmsEmployeeAccessBulkResultDto> BulkDisableAsync(
        IReadOnlyList<Guid> employeePublicIds,
        CancellationToken cancellationToken);

    Task SetGlobalEnabledAsync(bool enabled, CancellationToken cancellationToken);

    Task<IReadOnlyList<EmsDepartmentAccessRowDto>> GetDepartmentsAsync(CancellationToken cancellationToken);

    Task<EmsDepartmentAccessPreviewDto> PreviewDepartmentAsync(
        long departmentId,
        bool enabled,
        CancellationToken cancellationToken);

    Task ConfigureDepartmentAsync(long departmentId, bool enabled, CancellationToken cancellationToken);

    Task<EmsEmployeeAccessTicketResultDto> GenerateTicketAsync(
        Guid employeePublicId,
        int? ttlMinutes,
        CancellationToken cancellationToken);

    /// <summary>Company-scoped effective access for an HRMS employee (used by bridge gates).</summary>
    Task<(bool Allowed, string Reason, string AccessSource)> EvaluateAccessAsync(
        long companyId,
        long employeeId,
        long? departmentId,
        string employmentStatus,
        bool isActive,
        CancellationToken cancellationToken);
}
