using Hrms.Controllers.Base;
using Hrms.Models.Payroll;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Payroll;

[Authorize]
[Route("api/v{version:apiVersion}/payroll-global")]
public sealed class PayrollGlobalController(IPayrollGlobalStructureService globalStructure) : ApiControllerBase
{
    [HttpGet("legal-entities")]
    public async Task<IActionResult> ListLegalEntities(CancellationToken cancellationToken) =>
        OkData(await globalStructure.ListLegalEntitiesAsync(cancellationToken));

    [HttpPost("legal-entities")]
    public async Task<IActionResult> UpsertLegalEntity([FromBody] SavePayrollLegalEntityDto dto, CancellationToken cancellationToken) =>
        OkData(await globalStructure.UpsertLegalEntityAsync(dto, cancellationToken), "Legal entity saved.");

    [HttpPut("legal-entities")]
    public async Task<IActionResult> UpdateLegalEntity([FromBody] SavePayrollLegalEntityDto dto, CancellationToken cancellationToken) =>
        OkData(await globalStructure.UpsertLegalEntityAsync(dto, cancellationToken), "Legal entity saved.");

    [HttpGet("assignments/{employeeId:guid}")]
    public async Task<IActionResult> GetAssignment(Guid employeeId, CancellationToken cancellationToken) =>
        OkData(await globalStructure.GetEmploymentAssignmentAsync(employeeId, cancellationToken));

    [HttpPut("assignments")]
    public async Task<IActionResult> SetAssignment([FromBody] SaveEmployeeEmploymentAssignmentDto dto, CancellationToken cancellationToken) =>
        OkData(await globalStructure.SetEmploymentAssignmentAsync(dto, cancellationToken), "Employment assignment saved.");
}
