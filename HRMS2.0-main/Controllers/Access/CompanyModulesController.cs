using Hrms.Controllers.Base;
using Hrms.Models.Access;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Access;

/// <summary>Access Control → Modules: company-wide on/off switch per sidebar module.</summary>
[Authorize]
[Route("api/v{version:apiVersion}/access/modules")]
public sealed class CompanyModulesController(ICompanyModuleService modules) : ApiControllerBase
{
    /// <summary>Every signed-in user reads this so the menu can hide switched-off modules.</summary>
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        OkData(await modules.ListAsync(cancellationToken));

    [HttpPut("{key}")]
    public async Task<IActionResult> Save(string key, [FromBody] SaveCompanyModuleDto dto, CancellationToken cancellationToken)
    {
        try
        {
            var saved = await modules.SaveAsync(key, dto.IsEnabled, cancellationToken);
            return OkData(saved, dto.IsEnabled ? "Module turned on." : "Module turned off.");
        }
        catch (UnauthorizedAccessException ex)
        {
            return Fail(ex.Message, StatusCodes.Status403Forbidden);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message);
        }
    }
}
