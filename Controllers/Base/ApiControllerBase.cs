using Asp.Versioning;
using Hrms.Models.Common;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Base;

[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/[controller]")]
public abstract class ApiControllerBase : ControllerBase
{
    protected IActionResult OkData<T>(T data, string? message = null) =>
        Ok(ApiResponse<T>.Ok(data, message));

    protected IActionResult Fail(string message, int statusCode = StatusCodes.Status400BadRequest) =>
        StatusCode(statusCode, ApiResponse.Fail(message));
}
