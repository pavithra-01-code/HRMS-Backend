#nullable enable
using Hrms.Controllers.Base;
using Hrms.Services.Implementation.Payroll.GlobalTax.Uae;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Payroll;

/// <summary>
/// UAE statutory compliance UAT APIs (no PIT, GPSSA, GCC, EOSG, savings).
/// Preview/sandbox only — does not post payroll. Adapters remain inactive.
/// </summary>
[Authorize]
[Route("api/v{version:apiVersion}/global-tax/uae")]
public sealed class UaeStatutoryController(
    IUaeStatutoryEngine engine,
    ICurrentUserService currentUser) : ApiControllerBase
{
    [HttpGet("source")]
    public async Task<IActionResult> Source(CancellationToken cancellationToken) =>
        OkData(await engine.GetSourceInfoAsync(cancellationToken));

    [HttpPost("rules/seed")]
    public async Task<IActionResult> Seed(CancellationToken cancellationToken)
    {
        try { return OkData(await engine.SeedOfficialDraftsAsync(cancellationToken)); }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpGet("rules")]
    public async Task<IActionResult> ListRules(CancellationToken cancellationToken) =>
        OkData(await engine.ListRuleConfigsAsync(cancellationToken));

    [HttpPost("rules/{publicId:guid}/approve-uat")]
    public async Task<IActionResult> ApproveUat(Guid publicId, CancellationToken cancellationToken)
    {
        try
        {
            await engine.ApproveRuleConfigForUatAsync(publicId, cancellationToken);
            return OkData(new { approvedForUat = true, publicId });
        }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpPost("profiles")]
    public async Task<IActionResult> UpsertProfile([FromBody] UaeEmployeeProfileUpsert request, CancellationToken cancellationToken)
    {
        try
        {
            var userId = currentUser.UserId ?? throw new InvalidOperationException("User context is required.");
            return OkData(await engine.UpsertProfileAsync(request, userId, cancellationToken));
        }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpPost("profiles/{publicId:guid}/approve")]
    public async Task<IActionResult> ApproveProfile(Guid publicId, CancellationToken cancellationToken)
    {
        try
        {
            var userId = currentUser.UserId ?? throw new InvalidOperationException("User context is required.");
            return OkData(await engine.ApproveProfileAsync(publicId, userId, cancellationToken));
        }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }

    [HttpGet("profiles")]
    public async Task<IActionResult> ListProfiles([FromQuery] long employeeId, CancellationToken cancellationToken) =>
        OkData(await engine.ListProfilesAsync(employeeId, cancellationToken));

    [HttpPost("preview")]
    public async Task<IActionResult> Preview([FromBody] UaePreviewRequest request, CancellationToken cancellationToken)
    {
        try { return OkData(await engine.PreviewAsync(request, cancellationToken)); }
        catch (InvalidOperationException ex) { return Fail(ex.Message); }
    }
}
