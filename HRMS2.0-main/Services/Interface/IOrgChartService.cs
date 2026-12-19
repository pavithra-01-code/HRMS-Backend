using Hrms.Models.Employees;

namespace Hrms.Services.Interface;

public interface IOrgChartService
{
    Task<IReadOnlyList<OrgChartNodeDto>> ListAsync(CancellationToken cancellationToken);
    Task<OrgChartNodeDto> ReassignAsync(Guid employeeId, ReassignManagerDto dto, CancellationToken cancellationToken);
    Task<OrgChartNodeDto> UpdateRoleAsync(Guid employeeId, OrgRoleDto dto, CancellationToken cancellationToken);
}
