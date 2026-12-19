using Hrms.Controllers.Base;
using Hrms.Models.Access;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Access;

[Authorize]
[Route("api/v{version:apiVersion}/access")]
public sealed class AccessControlController(IAccessControlService access) : ApiControllerBase
{
    [HttpGet("lookups")]
    public async Task<IActionResult> Lookups(CancellationToken cancellationToken) =>
        OkData(await access.GetLookupsAsync(cancellationToken));

    [HttpGet("users/filter")]
    public async Task<IActionResult> Users([FromQuery] AccessUserFilter request, CancellationToken cancellationToken) =>
        OkData(await access.SearchUsersAsync(request, cancellationToken));

    [HttpGet("users/{id:guid}")]
    public async Task<IActionResult> GetUser(Guid id, CancellationToken cancellationToken) =>
        OkData(await access.GetUserAsync(id, cancellationToken));

    [HttpPut("users/{id:guid}")]
    public async Task<IActionResult> SaveUser(Guid id, [FromBody] SaveUserDto dto, CancellationToken cancellationToken) =>
        OkData(await access.SaveUserAsync(id, dto, cancellationToken), "User updated.");

    [HttpPost("users/{id:guid}/password")]
    public async Task<IActionResult> Password(Guid id, [FromBody] ChangePasswordDto dto, CancellationToken cancellationToken)
    {
        await access.ChangePasswordAsync(id, dto, cancellationToken);
        return OkData(true, "Password updated.");
    }

    [HttpGet("matrix")]
    public async Task<IActionResult> Matrix(CancellationToken cancellationToken) =>
        OkData(await access.GetMatrixAsync(cancellationToken));

    [HttpPost("roles")]
    public async Task<IActionResult> CreateRole([FromBody] CreateRoleDto dto, CancellationToken cancellationToken) =>
        OkData(await access.CreateRoleAsync(dto, cancellationToken), "Role created.");

    [HttpPut("roles/{id:guid}/permissions")]
    public async Task<IActionResult> SavePermissions(Guid id, [FromBody] SaveRolePermissionsDto dto, CancellationToken cancellationToken) =>
        OkData(await access.SaveRolePermissionsAsync(id, dto, cancellationToken), "Role permissions updated.");
}
