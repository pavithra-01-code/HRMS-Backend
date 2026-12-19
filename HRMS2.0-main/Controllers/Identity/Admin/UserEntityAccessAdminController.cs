using Hrms.Controllers.Base;
using Hrms.Models.Identity;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Identity.Admin;

[Authorize]
[Route("api/v{version:apiVersion}/identity/admin/user-entity-access")]
public sealed class UserEntityAccessAdminController(IUserEntityAccessAdminService admin) : ApiControllerBase
{
    [HttpGet("legal-entities")]
    public async Task<IActionResult> ListLegalEntities(CancellationToken cancellationToken) =>
        OkData(await admin.ListCompanyLegalEntitiesAsync(cancellationToken));

    [HttpGet("users/{userId:guid}")]
    public async Task<IActionResult> GetUserAccess(Guid userId, CancellationToken cancellationToken) =>
        OkData(await admin.GetUserEntityAccessAsync(userId, cancellationToken));

    [HttpPost("grant")]
    public async Task<IActionResult> Grant(
        [FromBody] GrantUserEntityAccessRequest request,
        CancellationToken cancellationToken) =>
        OkData(await admin.GrantAsync(request, cancellationToken), "Entity access granted.");

    [HttpPost("revoke")]
    public async Task<IActionResult> Revoke(
        [FromBody] RevokeUserEntityAccessRequest request,
        CancellationToken cancellationToken) =>
        OkData(await admin.RevokeAsync(request, cancellationToken), "Entity access revoked.");
}