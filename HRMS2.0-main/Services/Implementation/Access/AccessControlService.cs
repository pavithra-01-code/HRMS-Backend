using Hrms.Constant;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Access;
using Hrms.Models.Common;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Access;

public sealed class AccessControlService(HrmsDbContext db, ICurrentUserService currentUser) : IAccessControlService
{
    long CompanyId => currentUser.CompanyId ?? throw new InvalidOperationException("Company context is missing.");

    public async Task<AccessLookupsDto> GetLookupsAsync(CancellationToken cancellationToken)
    {
        var roles = await db.Roles.AsNoTracking().Where(row => row.CompanyId == CompanyId && row.IsActive)
            .OrderBy(row => row.Name)
            .Select(row => new AccessLookupDto(row.PublicId, row.Name))
            .ToListAsync(cancellationToken);
        return new AccessLookupsDto(roles);
    }

    public async Task<PagedResult<UserRowDto>> SearchUsersAsync(AccessUserFilter request, CancellationToken cancellationToken)
    {
        var companyId = CompanyId;
        var query = db.Users.AsNoTracking().Where(row => row.CompanyId == companyId);
        if (!currentUser.IsSystemAdmin)
            query = query.Where(row => !row.IsSystemAdmin);
        if (ActiveOf(request.Status) is bool active) query = query.Where(row => row.IsActive == active);
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(row => row.FirstName.Contains(term) || row.LastName.Contains(term) || row.Email.Contains(term));
        }

        if (request.RoleId is Guid roleId)
        {
            var role = await db.Roles.AsNoTracking().FirstOrDefaultAsync(row => row.PublicId == roleId && row.CompanyId == companyId, cancellationToken);
            if (role is null) return PagedResult<UserRowDto>.Create([], 0, request.PageNumber, request.PageSize);
            var memberIds = db.UserRoles.Where(row => row.RoleId == role.Id && row.CompanyId == companyId && !row.IsDeleted).Select(row => row.UserId);
            query = query.Where(row => memberIds.Contains(row.Id));
        }

        var total = await query.CountAsync(cancellationToken);
        var page = await query.OrderByDescending(row => row.CreatedDate)
            .Skip((request.PageNumber - 1) * request.PageSize).Take(request.PageSize)
            .ToListAsync(cancellationToken);
        var ids = page.Select(row => row.Id).ToList();
        var links = await (
            from link in db.UserRoles.AsNoTracking()
            join role in db.Roles.AsNoTracking() on link.RoleId equals role.Id
            where ids.Contains(link.UserId) && link.CompanyId == companyId && !link.IsDeleted
            orderby role.Name
            select new { link.UserId, role.PublicId, role.Name }).ToListAsync(cancellationToken);
        var byUser = links.GroupBy(row => row.UserId).ToDictionary(group => group.Key, group => group.ToList());
        var items = page.Select(row =>
        {
            byUser.TryGetValue(row.Id, out var userLinks);
            userLinks ??= [];
            var names = string.Join(", ", userLinks.Select(item => item.Name));
            var first = userLinks.FirstOrDefault();
            return new UserRowDto(row.PublicId, $"{row.FirstName} {row.LastName}".Trim(), row.Email, first?.PublicId, string.IsNullOrEmpty(names) ? null : names, row.IsActive, row.CreatedDate);
        }).ToList();
        return PagedResult<UserRowDto>.Create(items, total, request.PageNumber, request.PageSize);
    }

    public async Task<UserDetailDto> GetUserAsync(Guid id, CancellationToken cancellationToken)
    {
        var user = await RequireUserAsync(id, cancellationToken);
        var roleIds = await RolePublicIdsAsync(user.Id, cancellationToken);
        return Map(user, roleIds);
    }

    public async Task<UserDetailDto> SaveUserAsync(Guid id, SaveUserDto dto, CancellationToken cancellationToken)
    {
        RequireWrite(create: false);
        var user = await RequireUserAsync(id, cancellationToken);
        var first = Required(dto.FirstName, "First name");
        var last = Required(dto.LastName, "Last name");
        user.FirstName = first;
        user.LastName = last;
        user.Phone = string.IsNullOrWhiteSpace(dto.Phone) ? null : dto.Phone.Trim();
        user.IsActive = dto.IsActive;
        user.ModifiedDate = DateTime.UtcNow;
        user.ModifiedBy = currentUser.UserId;
        var roleIds = ResolveRoleIds(dto);
        if (roleIds is not null)
            await ReplaceRolesAsync(user, roleIds, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        var savedRoleIds = roleIds ?? await RolePublicIdsAsync(user.Id, cancellationToken);
        return Map(user, savedRoleIds);
    }

    public async Task ChangePasswordAsync(Guid id, ChangePasswordDto dto, CancellationToken cancellationToken)
    {
        RequireWrite(create: false);
        var user = await RequireUserAsync(id, cancellationToken);
        var password = dto.NewPassword ?? "";
        if (password.Length < 8) throw new InvalidOperationException("Password must be at least 8 characters.");
        if (password != dto.ConfirmPassword) throw new InvalidOperationException("Passwords do not match.");
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(password);
        user.MustChangePassword = false;
        user.FailedAccessCount = 0;
        user.LockoutEndDate = null;
        user.ModifiedDate = DateTime.UtcNow;
        user.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<AccessMatrixDto> GetMatrixAsync(CancellationToken cancellationToken)
    {
        var companyId = CompanyId;
        var roles = await db.Roles.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted)
            .OrderBy(row => row.DisplayOrder ?? int.MaxValue)
            .ThenBy(row => row.Name)
            .ToListAsync(cancellationToken);
        var permissions = await db.Permissions.AsNoTracking().Where(row => row.IsActive && !row.IsDeleted)
            .OrderBy(row => row.Module).ThenBy(row => row.Name)
            .Select(row => new PermissionItemDto(row.PublicId, row.Code, row.Name, row.Module ?? "Other"))
            .ToListAsync(cancellationToken);
        var roleIds = roles.Select(row => row.Id).ToList();
        var grants = await (
            from link in db.RolePermissions.AsNoTracking()
            join permission in db.Permissions.AsNoTracking() on link.PermissionId equals permission.Id
            where roleIds.Contains(link.RoleId) && link.CompanyId == companyId && !link.IsDeleted && permission.IsActive && !permission.IsDeleted
            select new { link.RoleId, permission.PublicId }).ToListAsync(cancellationToken);
        var byRole = grants.GroupBy(row => row.RoleId)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<Guid>)group.Select(row => row.PublicId).Distinct().ToList());

        var assignedCounts = await db.UserRoles.AsNoTracking()
            .Where(row => roleIds.Contains(row.RoleId) && row.CompanyId == companyId && !row.IsDeleted)
            .GroupBy(row => row.RoleId)
            .Select(group => new { RoleId = group.Key, Count = group.Select(row => row.UserId).Distinct().Count() })
            .ToListAsync(cancellationToken);
        var countByRole = assignedCounts.ToDictionary(row => row.RoleId, row => row.Count);

        var items = roles.Select(row => new RoleMatrixItemDto(
            row.PublicId,
            row.Name,
            row.IsSystem,
            row.IsActive,
            byRole.GetValueOrDefault(row.Id) ?? [],
            row.Description,
            countByRole.GetValueOrDefault(row.Id))).ToList();
        return new AccessMatrixDto(items, permissions);
    }

    public async Task<RoleMatrixItemDto> CreateRoleAsync(CreateRoleDto dto, CancellationToken cancellationToken)
    {
        RequireWrite(create: true);
        var companyId = CompanyId;
        var name = Required(dto.Name, "Role name");
        var normalized = name.ToUpperInvariant();
        if (await db.Roles.AnyAsync(row => row.CompanyId == companyId && row.NormalizedName == normalized && !row.IsDeleted, cancellationToken))
            throw new InvalidOperationException("A role with this name already exists.");

        var permissionIds = (dto.PermissionIds ?? []).Where(id => id != Guid.Empty).Distinct().ToList();
        if (dto.CopyFromRoleId is Guid copyFromId && copyFromId != Guid.Empty)
        {
            var source = await db.Roles.AsNoTracking()
                .FirstOrDefaultAsync(row => row.PublicId == copyFromId && row.CompanyId == companyId && !row.IsDeleted, cancellationToken)
                ?? throw new KeyNotFoundException("Source role was not found.");
            var copied = await (
                from link in db.RolePermissions.AsNoTracking()
                join permission in db.Permissions.AsNoTracking() on link.PermissionId equals permission.Id
                where link.RoleId == source.Id && link.CompanyId == companyId && !link.IsDeleted && permission.IsActive && !permission.IsDeleted
                select permission.PublicId).Distinct().ToListAsync(cancellationToken);
            if (permissionIds.Count == 0)
                permissionIds = copied;
            else
                permissionIds = permissionIds.Union(copied).Distinct().ToList();
        }

        var description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
        if (description is { Length: > 500 })
            throw new InvalidOperationException("Description cannot exceed 500 characters.");

        var role = new Role
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            Name = name,
            NormalizedName = normalized,
            Description = description,
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.Roles.Add(role);
        await db.SaveChangesAsync(cancellationToken);
        var ids = await ReplacePermissionsAsync(role, permissionIds, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return new RoleMatrixItemDto(role.PublicId, role.Name, role.IsSystem, role.IsActive, ids, role.Description, 0);
    }

    public async Task<RoleMatrixItemDto> SaveRolePermissionsAsync(Guid id, SaveRolePermissionsDto dto, CancellationToken cancellationToken)
    {
        RequireWrite(create: false);
        var role = await db.Roles.FirstOrDefaultAsync(row => row.PublicId == id && row.CompanyId == CompanyId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Role was not found.");
        if (role.IsSystem && !currentUser.IsSystemAdmin)
            throw new InvalidOperationException("System roles can only be changed by a system administrator.");
        var ids = await ReplacePermissionsAsync(role, dto.PermissionIds ?? [], cancellationToken);
        role.ModifiedDate = DateTime.UtcNow;
        role.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        var assignedCount = await db.UserRoles.AsNoTracking()
            .Where(row => row.RoleId == role.Id && row.CompanyId == CompanyId && !row.IsDeleted)
            .Select(row => row.UserId)
            .Distinct()
            .CountAsync(cancellationToken);
        return new RoleMatrixItemDto(role.PublicId, role.Name, role.IsSystem, role.IsActive, ids, role.Description, assignedCount);
    }

    async Task<User> RequireUserAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Users.FirstOrDefaultAsync(row => row.PublicId == id && row.CompanyId == CompanyId, cancellationToken)
        ?? throw new KeyNotFoundException("User was not found.");

    async Task<IReadOnlyList<Guid>> RolePublicIdsAsync(long userId, CancellationToken cancellationToken) =>
        await (
            from link in db.UserRoles.AsNoTracking()
            join role in db.Roles.AsNoTracking() on link.RoleId equals role.Id
            where link.UserId == userId && link.CompanyId == CompanyId && !link.IsDeleted
            orderby role.Name
            select role.PublicId).ToListAsync(cancellationToken);

    static IReadOnlyList<Guid>? ResolveRoleIds(SaveUserDto dto)
    {
        if (dto.RoleIds is not null)
            return dto.RoleIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (dto.RoleId is Guid single && single != Guid.Empty)
            return [single];
        return null;
    }

    async Task ReplaceRolesAsync(User user, IReadOnlyList<Guid> rolePublicIds, CancellationToken cancellationToken)
    {
        var wanted = rolePublicIds.Where(id => id != Guid.Empty).Distinct().ToList();
        var roles = wanted.Count == 0
            ? []
            : await db.Roles.Where(row => wanted.Contains(row.PublicId) && row.CompanyId == user.CompanyId).ToListAsync(cancellationToken);
        if (roles.Count != wanted.Count)
            throw new KeyNotFoundException("Role was not found.");

        var wantedRoleIds = roles.Select(row => row.Id).ToHashSet();
        var links = await db.UserRoles.IgnoreQueryFilters()
            .Where(row => row.UserId == user.Id && row.CompanyId == user.CompanyId)
            .ToListAsync(cancellationToken);

        foreach (var link in links.Where(row => !row.IsDeleted && !wantedRoleIds.Contains(row.RoleId)))
        {
            link.IsDeleted = true;
            link.DeletedDate = DateTime.UtcNow;
            link.DeletedBy = currentUser.UserId;
        }

        foreach (var role in roles)
        {
            var current = links.FirstOrDefault(row => row.RoleId == role.Id);
            if (current is null)
            {
                db.UserRoles.Add(new UserRole
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = user.CompanyId,
                    UserId = user.Id,
                    RoleId = role.Id,
                    CreatedDate = DateTime.UtcNow,
                    CreatedBy = currentUser.UserId
                });
            }
            else if (current.IsDeleted)
            {
                current.IsDeleted = false;
                current.DeletedDate = null;
                current.DeletedBy = null;
                current.ModifiedDate = DateTime.UtcNow;
                current.ModifiedBy = currentUser.UserId;
            }
        }
    }

    async Task<IReadOnlyList<Guid>> ReplacePermissionsAsync(Role role, IReadOnlyList<Guid> permissionIds, CancellationToken cancellationToken)
    {
        var wanted = permissionIds.Where(id => id != Guid.Empty).Distinct().ToList();
        var permissions = await db.Permissions.Where(row => wanted.Contains(row.PublicId) && row.IsActive).ToListAsync(cancellationToken);
        if (permissions.Count != wanted.Count) throw new InvalidOperationException("One or more permissions were not found.");
        var wantedIds = permissions.Select(row => row.Id).ToHashSet();
        var existing = await db.RolePermissions.IgnoreQueryFilters()
            .Where(row => row.RoleId == role.Id && row.CompanyId == role.CompanyId)
            .ToListAsync(cancellationToken);
        foreach (var link in existing.Where(row => !row.IsDeleted && !wantedIds.Contains(row.PermissionId)))
        {
            link.IsDeleted = true;
            link.DeletedDate = DateTime.UtcNow;
            link.DeletedBy = currentUser.UserId;
        }
        foreach (var permission in permissions)
        {
            var link = existing.FirstOrDefault(row => row.PermissionId == permission.Id);
            if (link is null)
            {
                db.RolePermissions.Add(new RolePermission
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = role.CompanyId,
                    RoleId = role.Id,
                    PermissionId = permission.Id,
                    CreatedDate = DateTime.UtcNow,
                    CreatedBy = currentUser.UserId
                });
            }
            else if (link.IsDeleted)
            {
                link.IsDeleted = false;
                link.DeletedDate = null;
                link.DeletedBy = null;
                link.ModifiedDate = DateTime.UtcNow;
                link.ModifiedBy = currentUser.UserId;
            }
        }
        return permissions.Select(row => row.PublicId).ToList();
    }

    static UserDetailDto Map(User user, IReadOnlyList<Guid> roleIds)
    {
        var first = roleIds.FirstOrDefault();
        return new UserDetailDto(
            user.PublicId,
            user.FirstName,
            user.LastName,
            user.Email,
            user.Phone,
            first == Guid.Empty ? null : first,
            user.IsActive,
            roleIds);
    }

    void RequireWrite(bool create)
    {
        var permission = create ? Permissions.Security.Create : Permissions.Security.Edit;
        if (!currentUser.IsSystemAdmin && !currentUser.Permissions.Contains(permission) && !currentUser.Permissions.Contains(Permissions.Settings.Edit))
            throw new InvalidOperationException("You cannot change access control records.");
    }

    static bool? ActiveOf(string? status) =>
        string.IsNullOrWhiteSpace(status) ? null : status.Equals("Active", StringComparison.OrdinalIgnoreCase) ? true : status.Equals("Inactive", StringComparison.OrdinalIgnoreCase) ? false : null;

    static string Required(string? value, string label)
    {
        var text = value?.Trim();
        if (string.IsNullOrWhiteSpace(text)) throw new InvalidOperationException($"{label} is required.");
        return text;
    }
}
