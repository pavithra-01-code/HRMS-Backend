#nullable enable
using Hrms.Controllers.Base;
using Hrms.Models.Payroll.GlobalTax;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Payroll;

/// <summary>
/// Global Tax Configuration / Setup workspace APIs (<c>tax</c> schema).
/// Isolated from India TDS V1 payroll-setup statutory endpoints.
/// </summary>
[Authorize]
[Route("api/v{version:apiVersion}/payroll/global-tax")]
public sealed class GlobalTaxWorkspaceController(
    ITaxWorkspaceService workspace,
    ICurrentUserService currentUser) : ApiControllerBase
{
    [HttpGet("workspace/screens")]
    public IActionResult Screens() => OkData(new
    {
        configuration = TaxWorkspaceScreens.Configuration,
        setup = TaxWorkspaceScreens.Setup,
        lifecycle = GlobalTaxVersionLifecycle.All,
        note = "Feature-flagged UI. Does not alter India TDS V1 calculation path."
    });

    [HttpGet("workspace/records")]
    public async Task<IActionResult> List(
        [FromQuery] string screenKey,
        [FromQuery] string? search,
        [FromQuery] string? countryCode,
        [FromQuery] string? status,
        [FromQuery] string? taxSystemCode,
        [FromQuery] string? templateCode,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default) =>
        OkData(await workspace.ListAsync(
            new TaxConfigListQuery(screenKey, search, countryCode, status, taxSystemCode, templateCode, page, pageSize),
            cancellationToken));

    [HttpGet("workspace/records/{publicId:guid}")]
    public async Task<IActionResult> Get(Guid publicId, CancellationToken cancellationToken) =>
        OkData(await workspace.GetAsync(publicId, cancellationToken));

    [HttpPost("workspace/records")]
    public async Task<IActionResult> Create([FromBody] TaxConfigWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workspace.CreateAsync(dto, cancellationToken));

    [HttpPut("workspace/records/{publicId:guid}")]
    public async Task<IActionResult> Update(Guid publicId, [FromBody] TaxConfigWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await workspace.UpdateAsync(publicId, dto, cancellationToken));

    [HttpPost("workspace/records/{publicId:guid}/duplicate")]
    public async Task<IActionResult> Duplicate(Guid publicId, CancellationToken cancellationToken) =>
        OkData(await workspace.DuplicateAsync(publicId, cancellationToken));

    [HttpPost("workspace/records/{publicId:guid}/deactivate")]
    public async Task<IActionResult> Deactivate(Guid publicId, CancellationToken cancellationToken)
    {
        await workspace.DeactivateAsync(publicId, cancellationToken);
        return OkData(true);
    }

    [HttpDelete("workspace/records/{publicId:guid}")]
    public async Task<IActionResult> Delete(Guid publicId, CancellationToken cancellationToken)
    {
        await workspace.SoftDeleteAsync(publicId, cancellationToken);
        return OkData(true);
    }

    [HttpGet("workspace/tax-mapping/coverage")]
    public async Task<IActionResult> TaxMappingCoverage(
        [FromQuery] string? countryCode,
        [FromQuery] string? templateCode,
        CancellationToken cancellationToken = default) =>
        OkData(await workspace.GetTaxMappingCoverageAsync(countryCode, templateCode, cancellationToken));

    [HttpGet("workspace/audit")]
    public async Task<IActionResult> Audit(
        [FromQuery] string? screenKey,
        [FromQuery] string? countryCode,
        [FromQuery] int take = 50,
        CancellationToken cancellationToken = default) =>
        OkData(await workspace.ListAuditAsync(screenKey, countryCode, take, cancellationToken));

    [HttpGet("workspace/versions")]
    public async Task<IActionResult> Versions(
        [FromQuery] string? countryCode,
        [FromQuery] string? templateCode,
        CancellationToken cancellationToken = default) =>
        OkData(await workspace.ListVersionsAsync(countryCode, templateCode, cancellationToken));

    [HttpGet("workspace/versions/{publicId:guid}")]
    public async Task<IActionResult> GetVersion(Guid publicId, CancellationToken cancellationToken) =>
        OkData(await workspace.GetVersionAsync(publicId, cancellationToken));

    [HttpGet("workspace/versions/{publicId:guid}/history")]
    public async Task<IActionResult> VersionHistory(Guid publicId, CancellationToken cancellationToken) =>
        OkData(await workspace.ListVersionHistoryAsync(publicId, cancellationToken));

    /// <summary>Phase F — immutable published configuration snapshot for a RuleVersion (engine resolution input).</summary>
    [HttpGet("workspace/versions/{publicId:guid}/snapshot")]
    public async Task<IActionResult> PublishedSnapshot(Guid publicId, CancellationToken cancellationToken)
    {
        var snap = await workspace.GetPublishedSnapshotAsync(publicId, cancellationToken);
        return snap is null
            ? Fail("Published configuration snapshot was not found for this version.", StatusCodes.Status404NotFound)
            : OkData(snap);
    }

    [HttpPost("workspace/versions")]
    public async Task<IActionResult> CreateVersion([FromBody] TaxRuleVersionCreateDto dto, CancellationToken cancellationToken) =>
        OkData(await workspace.CreateVersionAsync(dto, cancellationToken));

    [HttpPost("workspace/versions/{publicId:guid}/revise")]
    public async Task<IActionResult> RevisePublished(
        Guid publicId,
        [FromBody] TaxRuleVersionCreateDto? dto,
        CancellationToken cancellationToken) =>
        OkData(await workspace.CreateRevisionFromPublishedAsync(publicId, dto?.VersionNumber, cancellationToken));

    /// <summary>
    /// Version lifecycle. Review/Approve/Reject/Publish require Payroll.Approve (checker).
    /// Body.reason required for reject.
    /// </summary>
    [HttpPost("workspace/versions/{publicId:guid}/{actionName}")]
    public async Task<IActionResult> TransitionVersion(
        Guid publicId,
        string actionName,
        [FromBody] TaxVersionTransitionRequest? body,
        CancellationToken cancellationToken)
    {
        if (GlobalTaxWorkspaceSecurity.IsPrivilegedVersionAction(actionName))
        {
            if (!GlobalTaxWorkspaceSecurity.CanApproveOrPublish(
                    currentUser.IsSystemAdmin, currentUser.Roles, currentUser.Permissions))
            {
                return Fail(
                    "Review/Approve/Reject/Publish requires Payroll.Approve permission (or payroll admin / system admin).",
                    StatusCodes.Status403Forbidden);
            }
        }

        return OkData(await workspace.TransitionVersionAsync(publicId, actionName, body?.Reason, cancellationToken));
    }
}
