using Hrms.Models.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers;

[ApiController]
[AllowAnonymous]
[Route("health")]
public sealed class HealthController(IConfiguration configuration) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<HealthStatusDto>), StatusCodes.Status200OK)]
    public IActionResult Get()
    {
        var dto = new HealthStatusDto(
            Status: "Healthy",
            Api: "Hrms.Api",
            Version: typeof(HealthController).Assembly.GetName().Version?.ToString() ?? "0.0.0",
            DatabaseConfigured: !string.IsNullOrWhiteSpace(configuration.GetConnectionString("DefaultConnection")));

        return Ok(ApiResponse<HealthStatusDto>.Ok(dto));
    }
}

public sealed record HealthStatusDto(string Status, string Api, string Version, bool DatabaseConfigured);
