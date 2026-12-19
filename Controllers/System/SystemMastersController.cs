using Hrms.Controllers.Base;
using Hrms.Models.System;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.System;

[Authorize]
[Route("api/v{version:apiVersion}/system")]
public sealed class SystemMastersController(ISystemMasterService system, IIntegrationService integrations) : ApiControllerBase
{
    [HttpGet("integrations")]
    public async Task<IActionResult> Integrations(CancellationToken cancellationToken)
    {
        var (items, summary) = await integrations.ListAsync(cancellationToken);
        return OkData(new { items, summary });
    }

    [HttpGet("integrations/{id:guid}")]
    public async Task<IActionResult> Integration(Guid id, CancellationToken cancellationToken) =>
        OkData(await integrations.GetAsync(id, cancellationToken));

    [HttpPut("integrations/{id:guid}")]
    public async Task<IActionResult> SaveIntegration(Guid id, [FromBody] SaveIntegrationDto dto, CancellationToken cancellationToken) =>
        OkData(await integrations.SaveAsync(id, dto, cancellationToken), "Integration saved.");

    [HttpPost("integrations")]
    public async Task<IActionResult> CreateIntegration([FromBody] CreateIntegrationDto dto, CancellationToken cancellationToken) =>
        OkData(await integrations.CreateFromCatalogAsync(dto, cancellationToken), "Integration added.");

    [HttpPost("integrations/{id:guid}/test-email")]
    public async Task<IActionResult> TestIntegrationEmail(Guid id, [FromBody] IntegrationTestEmailDto dto, CancellationToken cancellationToken) =>
        OkData(true, await integrations.TestEmailAsync(id, dto, cancellationToken));

    [HttpGet("lookups")]
    public async Task<IActionResult> Lookups(CancellationToken cancellationToken) =>
        OkData(await system.GetLookupsAsync(cancellationToken));

    [HttpGet("email-templates/filter")]
    public async Task<IActionResult> Templates([FromQuery] SystemListFilter request, CancellationToken cancellationToken) =>
        OkData(await system.SearchTemplatesAsync(request, cancellationToken));

    [HttpGet("email-templates/{id:guid}")]
    public async Task<IActionResult> Template(Guid id, CancellationToken cancellationToken) =>
        OkData(await system.GetTemplateAsync(id, cancellationToken));

    [HttpPost("email-templates")]
    public async Task<IActionResult> CreateTemplate([FromBody] SaveEmailTemplateDto dto, CancellationToken cancellationToken) =>
        OkData(await system.SaveTemplateAsync(null, dto, cancellationToken), "Email template created successfully.");

    [HttpPut("email-templates/{id:guid}")]
    public async Task<IActionResult> UpdateTemplate(Guid id, [FromBody] SaveEmailTemplateDto dto, CancellationToken cancellationToken) =>
        OkData(await system.SaveTemplateAsync(id, dto, cancellationToken), "Email template updated successfully.");

    [HttpDelete("email-templates/{id:guid}")]
    public async Task<IActionResult> DeleteTemplate(Guid id, CancellationToken cancellationToken)
    {
        await system.DeleteTemplateAsync(id, cancellationToken);
        return OkData(true, "Email template deleted successfully.");
    }

    [HttpGet("email-look")]
    public async Task<IActionResult> EmailLook(CancellationToken cancellationToken) =>
        OkData(await system.GetEmailLookAsync(cancellationToken));

    [HttpPut("email-look")]
    public async Task<IActionResult> SaveEmailLook([FromBody] SaveEmailLookDto dto, CancellationToken cancellationToken) =>
        OkData(await system.SaveEmailLookAsync(dto, cancellationToken), "Email look saved.");

    [HttpGet("notification-rules/filter")]
    public async Task<IActionResult> Rules([FromQuery] SystemListFilter request, CancellationToken cancellationToken) =>
        OkData(await system.SearchRulesAsync(request, cancellationToken));

    [HttpGet("notification-rules/{id:guid}")]
    public async Task<IActionResult> Rule(Guid id, CancellationToken cancellationToken) =>
        OkData(await system.GetRuleAsync(id, cancellationToken));

    [HttpPost("notification-rules")]
    public async Task<IActionResult> CreateRule([FromBody] SaveNotificationRuleDto dto, CancellationToken cancellationToken) =>
        OkData(await system.SaveRuleAsync(null, dto, cancellationToken), "Rule saved.");

    [HttpPut("notification-rules/{id:guid}")]
    public async Task<IActionResult> UpdateRule(Guid id, [FromBody] SaveNotificationRuleDto dto, CancellationToken cancellationToken) =>
        OkData(await system.SaveRuleAsync(id, dto, cancellationToken), "Rule saved.");

    [HttpDelete("notification-rules/{id:guid}")]
    public async Task<IActionResult> DeleteRule(Guid id, CancellationToken cancellationToken)
    {
        await system.DeleteRuleAsync(id, cancellationToken);
        return OkData(true, "Deleted.");
    }

    [HttpPost("notification-rules/test-email")]
    public async Task<IActionResult> TestEmail([FromBody] TestEmailDto dto, CancellationToken cancellationToken) =>
        OkData(true, await system.SendTestEmailAsync(dto, cancellationToken));

    [HttpPost("notification-rules/{id:guid}/send-now")]
    public async Task<IActionResult> SendNow(Guid id, CancellationToken cancellationToken) =>
        OkData(true, await system.SendRuleNowAsync(id, cancellationToken));

    [HttpGet("audit-logs/filter")]
    public async Task<IActionResult> Audit([FromQuery] SystemListFilter request, CancellationToken cancellationToken) =>
        OkData(await system.SearchAuditAsync(request, cancellationToken));
}
