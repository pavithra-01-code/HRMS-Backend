using Hrms.Models.Access;
using Hrms.Models.Common;

namespace Hrms.Services.Interface;

public interface IAccessControlService
{
    Task<AccessLookupsDto> GetLookupsAsync(CancellationToken cancellationToken);
    Task<PagedResult<UserRowDto>> SearchUsersAsync(AccessUserFilter request, CancellationToken cancellationToken);
    Task<UserDetailDto> GetUserAsync(Guid id, CancellationToken cancellationToken);
    Task<UserDetailDto> SaveUserAsync(Guid id, SaveUserDto dto, CancellationToken cancellationToken);
    Task ChangePasswordAsync(Guid id, ChangePasswordDto dto, CancellationToken cancellationToken);
    Task<AccessMatrixDto> GetMatrixAsync(CancellationToken cancellationToken);
    Task<RoleMatrixItemDto> CreateRoleAsync(CreateRoleDto dto, CancellationToken cancellationToken);
    Task<RoleMatrixItemDto> SaveRolePermissionsAsync(Guid id, SaveRolePermissionsDto dto, CancellationToken cancellationToken);
}
