using Hrms.Models.Common;
using Hrms.Models.Organization;

namespace Hrms.Services.Interface;

public interface IOrganizationMasterService
{
    Task<OrgLookupsDto> GetLookupsAsync(CancellationToken cancellationToken);
    Task<PagedResult<CompanyProfileDto>> SearchCompaniesAsync(OrgListFilter request, CancellationToken cancellationToken);
    Task<CompanyProfileDto> GetCompanyAsync(Guid id, CancellationToken cancellationToken);
    Task<CompanyProfileDto> SaveCompanyAsync(Guid? id, SaveCompanyProfileDto dto, CancellationToken cancellationToken);
    Task DeleteCompanyAsync(Guid id, CancellationToken cancellationToken);
    Task<PagedResult<DepartmentRowDto>> SearchDepartmentsAsync(OrgListFilter request, CancellationToken cancellationToken);
    Task<DepartmentRowDto> GetDepartmentAsync(Guid id, CancellationToken cancellationToken);
    Task<DepartmentRowDto> SaveDepartmentAsync(Guid? id, SaveDepartmentDto dto, CancellationToken cancellationToken);
    Task DeleteDepartmentAsync(Guid id, CancellationToken cancellationToken);
    Task<PagedResult<DesignationRowDto>> SearchDesignationsAsync(OrgListFilter request, CancellationToken cancellationToken);
    Task<DesignationRowDto> GetDesignationAsync(Guid id, CancellationToken cancellationToken);
    Task<DesignationRowDto> SaveDesignationAsync(Guid? id, SaveDesignationDto dto, CancellationToken cancellationToken);
    Task DeleteDesignationAsync(Guid id, CancellationToken cancellationToken);
    Task<PagedResult<BranchRowDto>> SearchBranchesAsync(OrgListFilter request, CancellationToken cancellationToken);
    Task<BranchRowDto> GetBranchAsync(Guid id, CancellationToken cancellationToken);
    Task<BranchRowDto> SaveBranchAsync(Guid? id, SaveBranchDto dto, CancellationToken cancellationToken);
    Task DeleteBranchAsync(Guid id, CancellationToken cancellationToken);
}
