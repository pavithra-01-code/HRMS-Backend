using Hrms.Models.Common;

namespace Hrms.Models.Access;

public sealed record AccessLookupDto(Guid Id, string Name);

public sealed record AccessLookupsDto(IReadOnlyList<AccessLookupDto> Roles);

public sealed class AccessUserFilter : PagedRequest
{
    public string? Status { get; set; }
    public Guid? RoleId { get; set; }
}

public sealed record UserRowDto(Guid Id, string FullName, string Email, Guid? RoleId, string? RoleName, bool IsActive, DateTime CreatedDate);

public sealed record UserDetailDto(
    Guid Id,
    string FirstName,
    string LastName,
    string Email,
    string? Phone,
    Guid? RoleId,
    bool IsActive,
    IReadOnlyList<Guid> RoleIds);

public sealed record SaveUserDto(
    string FirstName,
    string LastName,
    string? Phone,
    Guid? RoleId,
    bool IsActive,
    IReadOnlyList<Guid>? RoleIds = null);

public sealed record ChangePasswordDto(string NewPassword, string ConfirmPassword);

public sealed record PermissionItemDto(Guid Id, string Code, string Name, string Module);

public sealed record RoleMatrixItemDto(
    Guid Id,
    string Name,
    bool IsSystem,
    bool IsActive,
    IReadOnlyList<Guid> PermissionIds,
    string? Description = null,
    int AssignedUserCount = 0);

public sealed record AccessMatrixDto(IReadOnlyList<RoleMatrixItemDto> Roles, IReadOnlyList<PermissionItemDto> Permissions);

public sealed record CreateRoleDto(
    string Name,
    IReadOnlyList<Guid> PermissionIds,
    string? Description = null,
    Guid? CopyFromRoleId = null);

public sealed record SaveRolePermissionsDto(IReadOnlyList<Guid> PermissionIds);
