using Hrms.Controllers.Base;
using Hrms.Models.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Administration;

[AllowAnonymous]
public sealed class MetaController : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<MetaDto>), StatusCodes.Status200OK)]
    public IActionResult Get() =>
        OkData(new MetaDto("Hrms.Api", "v1", "Phase 1 scaffold — database-first, API parity"));
}

public sealed record MetaDto(string Name, string Contract, string Status);
