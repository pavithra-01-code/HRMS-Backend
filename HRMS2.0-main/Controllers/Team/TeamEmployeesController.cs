using Hrms.Controllers.Base;
using Hrms.Models.Team;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Team;

[Authorize]
[Route("api/v{version:apiVersion}/team/employees")]
public sealed class TeamEmployeesController(ITeamEmployeeService employees) : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] TeamEmployeeListFilter filter, CancellationToken cancellationToken) =>
        OkData(await employees.ListAsync(filter, cancellationToken));
}
