#nullable enable
using Hrms.Controllers.Base;
using Hrms.Models.Leave;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Leave;

[Authorize]
[Route("api/v{version:apiVersion}/spl")]
public sealed class SpecialPermissionLeaveController(ISpecialPermissionLeaveService spl) : ApiControllerBase
{
    [HttpGet("policy")]
    public async Task<IActionResult> GetPolicy([FromQuery] short? leaveYear, CancellationToken cancellationToken) =>
        OkData(await spl.GetPolicyAsync(leaveYear, cancellationToken));

    [HttpPut("policy")]
    public async Task<IActionResult> SavePolicy([FromBody] SaveSplPolicyDto dto, CancellationToken cancellationToken) =>
        OkData(await spl.SavePolicyAsync(dto, cancellationToken), "SPL policy saved.");

    [HttpGet("lookups")]
    public async Task<IActionResult> GetLookups([FromQuery] short? leaveYear, CancellationToken cancellationToken) =>
        OkData(await spl.GetLookupsAsync(leaveYear, cancellationToken));

    [HttpGet("eligibility")]
    public async Task<IActionResult> GetEligibleLeaders([FromQuery] short? leaveYear, CancellationToken cancellationToken) =>
        OkData(await spl.GetEligibleLeadersAsync(leaveYear, cancellationToken));

    [HttpPost("eligibility")]
    public async Task<IActionResult> AddOrUpdateEligibleLeader([FromBody] SaveSplLeaderEligibilityDto dto, CancellationToken cancellationToken) =>
        OkData(await spl.AddOrUpdateEligibleLeaderAsync(dto, cancellationToken), "Leadership eligibility saved.");

    [HttpDelete("eligibility/{id:guid}")]
    public async Task<IActionResult> RemoveEligibleLeader(Guid id, [FromQuery] string? reason, CancellationToken cancellationToken)
    {
        await spl.RemoveEligibleLeaderAsync(id, reason, cancellationToken);
        return OkData(true, "Leadership eligibility removed.");
    }

    [HttpPost("eligibility/seed-initial")]
    public async Task<IActionResult> SeedInitialLeaders(CancellationToken cancellationToken) =>
        OkData(await spl.SeedInitialLeadersAsync(cancellationToken), "Initial leadership eligibility processed.");

    [HttpGet("entitlements")]
    public async Task<IActionResult> GetEntitlementGrants([FromQuery] short? leaveYear, CancellationToken cancellationToken) =>
        OkData(await spl.GetEntitlementGrantsAsync(leaveYear, cancellationToken));

    [HttpPost("entitlements/grant")]
    public async Task<IActionResult> GrantEntitlement([FromBody] GrantSplEntitlementDto dto, CancellationToken cancellationToken) =>
        OkData(await spl.GrantEntitlementAsync(dto, cancellationToken), "SPL entitlement granted.");

    [HttpGet("leadership/dashboard")]
    public async Task<IActionResult> GetLeadershipDashboard([FromQuery] short? leaveYear, CancellationToken cancellationToken) =>
        OkData(await spl.GetLeadershipDashboardAsync(leaveYear, cancellationToken));

    [HttpGet("leadership/recipients")]
    public async Task<IActionResult> SearchRecipients([FromQuery] string? search, [FromQuery] short? leaveYear, CancellationToken cancellationToken) =>
        OkData(await spl.SearchRecipientsAsync(search, leaveYear, cancellationToken));

    [HttpPost("leadership/transfers")]
    public async Task<IActionResult> CreateTransfer([FromBody] CreateSplTransferDto dto, CancellationToken cancellationToken) =>
        OkData(await spl.CreateTransferAsync(dto, cancellationToken), "SPL transfer recorded.");

    [HttpGet("leadership/transfers")]
    public async Task<IActionResult> GetTransferHistory(
        [FromQuery] short? leaveYear,
        [FromQuery] Guid? leaderId,
        [FromQuery] Guid? recipientId,
        [FromQuery] string? status,
        CancellationToken cancellationToken) =>
        OkData(await spl.GetTransferHistoryAsync(leaveYear, leaderId, recipientId, status, cancellationToken));

    [HttpPost("transfers/{id:guid}/approve")]
    public async Task<IActionResult> ApproveTransfer(Guid id, [FromBody] SplTransferDecisionDto dto, CancellationToken cancellationToken) =>
        OkData(await spl.ApproveTransferAsync(id, dto ?? new SplTransferDecisionDto(null), cancellationToken), "SPL transfer approved.");

    [HttpPost("transfers/{id:guid}/reject")]
    public async Task<IActionResult> RejectTransfer(Guid id, [FromBody] SplTransferDecisionDto dto, CancellationToken cancellationToken) =>
        OkData(await spl.RejectTransferAsync(id, dto, cancellationToken), "SPL transfer rejected.");

    [HttpPost("transfers/{id:guid}/cancel")]
    public async Task<IActionResult> CancelTransfer(Guid id, [FromBody] SplTransferDecisionDto dto, CancellationToken cancellationToken) =>
        OkData(await spl.CancelTransferAsync(id, dto ?? new SplTransferDecisionDto(null), cancellationToken), "SPL transfer cancelled.");

    [HttpPost("transfers/{id:guid}/reverse")]
    public async Task<IActionResult> ReverseTransfer(Guid id, [FromBody] ReverseSplTransferDto dto, CancellationToken cancellationToken) =>
        OkData(await spl.ReverseTransferAsync(id, dto, cancellationToken), "SPL transfer reversed.");

    [HttpGet("me/summary")]
    public async Task<IActionResult> GetMySummary([FromQuery] short? leaveYear, CancellationToken cancellationToken) =>
        OkData(await spl.GetMySplSummaryAsync(leaveYear, cancellationToken));

    [HttpGet("me/transactions")]
    public async Task<IActionResult> GetTransactions([FromQuery] Guid? employeeId, [FromQuery] short? leaveYear, CancellationToken cancellationToken) =>
        OkData(await spl.GetTransactionHistoryAsync(employeeId, leaveYear, cancellationToken));

    [HttpGet("reports")]
    public async Task<IActionResult> GetAdminReport([FromQuery] SplReportFilterRequest filter, CancellationToken cancellationToken) =>
        OkData(await spl.GetAdminReportAsync(filter, cancellationToken));

    [HttpGet("reports/export")]
    public async Task<IActionResult> ExportAdminReport([FromQuery] SplReportFilterRequest filter, CancellationToken cancellationToken)
    {
        var (content, contentType, fileName) = await spl.ExportAdminReportCsvAsync(filter, cancellationToken);
        return File(content, contentType, fileName);
    }
}
