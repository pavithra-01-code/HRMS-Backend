using Hrms.Controllers.Base;
using Hrms.Models.Induction;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Induction;

[Authorize]
[Route("api/v{version:apiVersion}/induction-checklists")]
public sealed class PeopleInductionsController(IPeopleInductionService induction) : ApiControllerBase
{
    [HttpGet("access-context")]
    public async Task<IActionResult> AccessContext(CancellationToken cancellationToken) =>
        OkData(await induction.GetAccessContextAsync(cancellationToken));

    [HttpGet("lookups")]
    public async Task<IActionResult> Lookups(CancellationToken cancellationToken) =>
        OkData(await induction.GetLookupsAsync(cancellationToken));

    [HttpGet("dashboard/kpis")]
    public async Task<IActionResult> DashboardKpis(CancellationToken cancellationToken) =>
        OkData(await induction.GetDashboardKpisAsync(cancellationToken));

    [HttpGet("templates/filter")]
    public async Task<IActionResult> Templates([FromQuery] PeopleInductionFilterRequest request, CancellationToken cancellationToken) =>
        OkData(await induction.SearchTemplatesAsync(request, cancellationToken));

    [HttpGet("templates/{id:guid}")]
    public async Task<IActionResult> Template(Guid id, CancellationToken cancellationToken) =>
        OkData(await induction.GetTemplateAsync(id, cancellationToken));

    [HttpPost("templates")]
    public async Task<IActionResult> CreateTemplate([FromBody] CreatePeopleInductionTemplateDto dto, CancellationToken cancellationToken) =>
        OkData(await induction.CreateTemplateAsync(dto, cancellationToken), "Template saved.");

    [HttpPut("templates/{id:guid}")]
    public async Task<IActionResult> UpdateTemplate(Guid id, [FromBody] UpdatePeopleInductionTemplateDto dto, CancellationToken cancellationToken) =>
        OkData(await induction.UpdateTemplateAsync(id, dto, cancellationToken), "Template saved.");

    [HttpDelete("templates/{id:guid}")]
    public async Task<IActionResult> DeleteTemplate(Guid id, CancellationToken cancellationToken)
    {
        await induction.DeleteTemplateAsync(id, cancellationToken);
        return OkData(true, "Template deleted.");
    }

    [HttpGet("filter")]
    public async Task<IActionResult> Filter([FromQuery] PeopleInductionFilterRequest request, CancellationToken cancellationToken) =>
        OkData(await induction.SearchAsync(request, cancellationToken));

    [HttpGet("reports")]
    public async Task<IActionResult> Reports([FromQuery] PeopleInductionFilterRequest request, CancellationToken cancellationToken) =>
        OkData(await induction.GetReportAsync(request, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        OkData(await induction.GetByIdAsync(id, cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreatePeopleInductionChecklistDto dto, CancellationToken cancellationToken) =>
        OkData(await induction.CreateAsync(dto, cancellationToken), "Checklist saved.");

    [HttpPost("{id:guid}/complete")]
    public async Task<IActionResult> Complete(Guid id, [FromBody] PeopleInductionRemarksDto dto, CancellationToken cancellationToken) =>
        OkData(await induction.CompleteAsync(id, dto, cancellationToken), "Completed.");

    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] PeopleInductionRemarksDto dto, CancellationToken cancellationToken) =>
        OkData(await induction.CancelAsync(id, dto, cancellationToken), "Cancelled.");

    [HttpPost("{id:guid}/reopen")]
    public async Task<IActionResult> Reopen(Guid id, [FromBody] PeopleInductionRemarksDto dto, CancellationToken cancellationToken) =>
        OkData(await induction.ReopenAsync(id, dto, cancellationToken), "Reopened.");

    [HttpPost("{id:guid}/generate-items")]
    public async Task<IActionResult> Generate(Guid id, CancellationToken cancellationToken) =>
        OkData(await induction.GenerateItemsAsync(id, cancellationToken), "Tasks generated.");

    [HttpPost("{id:guid}/items")]
    public async Task<IActionResult> AddItem(Guid id, [FromBody] CreatePeopleInductionItemDto dto, CancellationToken cancellationToken) =>
        OkData(await induction.AddItemAsync(id, dto, cancellationToken), "Task added.");

    [HttpPut("items/{itemId:guid}")]
    public async Task<IActionResult> UpdateItem(Guid itemId, [FromBody] UpdatePeopleInductionItemDto dto, CancellationToken cancellationToken) =>
        OkData(await induction.UpdateItemAsync(itemId, dto, cancellationToken), "Task saved.");

    [HttpPost("items/{itemId:guid}/status")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> UpdateItemStatus(
        Guid itemId,
        [FromForm] UpdatePeopleInductionItemStatusDto dto,
        IFormFile? file,
        CancellationToken cancellationToken)
    {
        await using var stream = file?.OpenReadStream();
        return OkData(
            await induction.UpdateItemStatusAsync(itemId, dto, stream, file?.FileName, file?.ContentType, file?.Length ?? 0, cancellationToken),
            "Status updated.");
    }

    [HttpPost("items/{itemId:guid}/verify")]
    public async Task<IActionResult> Verify(Guid itemId, [FromBody] VerifyPeopleInductionItemDto dto, CancellationToken cancellationToken) =>
        OkData(await induction.VerifyItemAsync(itemId, dto, cancellationToken), "Verification saved.");
}
