using Hrms.Controllers.Base;
using Hrms.Models.Administration;
using Hrms.Models.Common;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Administration;

[Authorize]
[Route("api/v{version:apiVersion}/lookup-categories")]
public sealed class LookupCategoriesController(
    ICrudService<LookupCategoryDto, LookupCategoryListDto, LookupCategoryWriteDto, LookupCategoryWriteDto> service)
    : ApiControllerBase
{
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var item = await service.GetByIdAsync(id, cancellationToken);
        return item is null ? NotFound(ApiResponse<LookupCategoryDto>.Fail("Resource not found.")) : OkData(item);
    }

    [HttpGet]
    public async Task<IActionResult> GetPaged([FromQuery] PagedRequest request, CancellationToken cancellationToken) =>
        OkData(await service.GetPagedAsync(request, cancellationToken));

    [HttpGet("search")]
    public async Task<IActionResult> Search([FromQuery] PagedRequest request, CancellationToken cancellationToken) =>
        OkData(await service.SearchAsync(request, cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] LookupCategoryWriteDto dto, CancellationToken cancellationToken)
    {
        var created = await service.CreateAsync(dto, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id, version = "1.0" }, ApiResponse<LookupCategoryDto>.Ok(created));
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] LookupCategoryWriteDto dto, CancellationToken cancellationToken) =>
        OkData(await service.UpdateAsync(id, dto, cancellationToken));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(id, cancellationToken);
        return Ok(ApiResponse.Ok("Deleted successfully."));
    }

    [HttpPost("{id:guid}/restore")]
    public async Task<IActionResult> Restore(Guid id, CancellationToken cancellationToken)
    {
        await service.RestoreAsync(id, cancellationToken);
        return Ok(ApiResponse.Ok("Restored successfully."));
    }
}
