using Hrms.Controllers.Base;
using Hrms.Models.Offboarding;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Offboarding;

[Authorize]
[Route("api/v{version:apiVersion}/offboarding-approver-config")]
public sealed class OffboardingApproverConfigController(IOffboardingApproverConfigService config) : ApiControllerBase
{
    [HttpGet("settings")]
    public async Task<IActionResult> Settings(CancellationToken cancellationToken) =>
        OkData(await config.GetSettingsAsync(cancellationToken));

    [HttpPut("settings")]
    public async Task<IActionResult> SaveSettings([FromBody] SaveOffboardingApproverSettingsDto dto, CancellationToken cancellationToken) =>
        OkData(await config.SaveSettingsAsync(dto, cancellationToken), "Approver configuration saved.");

    [HttpGet("roles")]
    public async Task<IActionResult> Roles(CancellationToken cancellationToken) =>
        OkData(await config.GetRoleCardsAsync(cancellationToken));

    [HttpGet("lookups")]
    public async Task<IActionResult> Lookups(CancellationToken cancellationToken) =>
        OkData(await config.GetLookupsAsync(cancellationToken));

    [HttpGet("department-heads")]
    public async Task<IActionResult> DepartmentHeads([FromQuery] string? search, [FromQuery] string? status, CancellationToken cancellationToken) =>
        OkData(await config.ListDeptHeadMappingsAsync(search, status, cancellationToken));

    [HttpPost("department-heads")]
    public async Task<IActionResult> CreateDepartmentHead([FromBody] SaveDeptHeadMappingDto dto, CancellationToken cancellationToken) =>
        OkData(await config.SaveDeptHeadMappingAsync(null, dto, cancellationToken), "Department Head mapping saved.");

    [HttpPut("department-heads/{id:guid}")]
    public async Task<IActionResult> UpdateDepartmentHead(Guid id, [FromBody] SaveDeptHeadMappingDto dto, CancellationToken cancellationToken) =>
        OkData(await config.SaveDeptHeadMappingAsync(id, dto, cancellationToken), "Department Head mapping saved.");

    [HttpPost("department-heads/{id:guid}/deactivate")]
    public async Task<IActionResult> DeactivateDepartmentHead(Guid id, [FromBody] ApproverConfigRemarksDto? dto, CancellationToken cancellationToken) =>
        OkData(await config.DeactivateDeptHeadMappingAsync(id, dto?.Remarks, cancellationToken), "Department Head mapping deactivated.");

    [HttpGet("hr-approvers")]
    public async Task<IActionResult> HrApprovers([FromQuery] string? search, [FromQuery] string? status, CancellationToken cancellationToken) =>
        OkData(await config.ListHrMappingsAsync(search, status, cancellationToken));

    [HttpPost("hr-approvers")]
    public async Task<IActionResult> CreateHrApprover([FromBody] SaveHrApproverMappingDto dto, CancellationToken cancellationToken) =>
        OkData(await config.SaveHrMappingAsync(null, dto, cancellationToken), "HR Approver mapping saved.");

    [HttpPut("hr-approvers/{id:guid}")]
    public async Task<IActionResult> UpdateHrApprover(Guid id, [FromBody] SaveHrApproverMappingDto dto, CancellationToken cancellationToken) =>
        OkData(await config.SaveHrMappingAsync(id, dto, cancellationToken), "HR Approver mapping saved.");

    [HttpPost("hr-approvers/{id:guid}/deactivate")]
    public async Task<IActionResult> DeactivateHrApprover(Guid id, [FromBody] ApproverConfigRemarksDto? dto, CancellationToken cancellationToken) =>
        OkData(await config.DeactivateHrMappingAsync(id, dto?.Remarks, cancellationToken), "HR Approver mapping deactivated.");

    [HttpPost("validate")]
    public async Task<IActionResult> Validate(CancellationToken cancellationToken) =>
        OkData(await config.ValidateConfigurationAsync(cancellationToken));
}
