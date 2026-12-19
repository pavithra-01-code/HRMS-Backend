using Hrms.Controllers.Base;
using Hrms.Models.Induction;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Induction;

[Authorize]
[Route("api/v{version:apiVersion}/me/induction")]
public sealed class MyInductionController(IMyInductionService induction) : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken) =>
        OkData(await induction.GetAsync(cancellationToken));

    [HttpPost("items/{id:guid}/status")]
    [RequestSizeLimit(8_500_000)]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> UpdateStatus(
        Guid id,
        [FromForm] string status,
        [FromForm] string? remarks,
        IFormFile? file,
        CancellationToken cancellationToken)
    {
        Stream? stream = null;
        if (file is { Length: > 0 })
            stream = file.OpenReadStream();
        try
        {
            var dto = new UpdateInductionItemStatusDto(status, remarks);
            return OkData(
                await induction.UpdateItemStatusAsync(id, dto, stream, file?.FileName, file?.ContentType, file?.Length ?? 0, cancellationToken),
                "Status updated.");
        }
        finally
        {
            if (stream is not null)
                await stream.DisposeAsync();
        }
    }
}
