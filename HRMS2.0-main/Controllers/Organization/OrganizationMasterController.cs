using Hrms.Controllers.Base;
using Hrms.Models.Organization;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Organization;

[Authorize]
[Route("api/v{version:apiVersion}/organization")]
public sealed class OrganizationMasterController(IOrganizationMasterService organization) : ApiControllerBase
{
    [HttpGet("lookups")]
    public async Task<IActionResult> Lookups(CancellationToken cancellationToken) =>
        OkData(await organization.GetLookupsAsync(cancellationToken));

    [HttpGet("companies/filter")]
    public async Task<IActionResult> Companies([FromQuery] OrgListFilter request, CancellationToken cancellationToken) =>
        OkData(await organization.SearchCompaniesAsync(request, cancellationToken));

    [HttpGet("companies/{id:guid}")]
    public async Task<IActionResult> Company(Guid id, CancellationToken cancellationToken) =>
        OkData(await organization.GetCompanyAsync(id, cancellationToken));

    [HttpPost("companies")]
    public async Task<IActionResult> CreateCompany([FromBody] SaveCompanyProfileDto dto, CancellationToken cancellationToken) =>
        OkData(await organization.SaveCompanyAsync(null, dto, cancellationToken), "Company saved.");

    [HttpPut("companies/{id:guid}")]
    public async Task<IActionResult> UpdateCompany(Guid id, [FromBody] SaveCompanyProfileDto dto, CancellationToken cancellationToken) =>
        OkData(await organization.SaveCompanyAsync(id, dto, cancellationToken), "Company saved.");

    [HttpDelete("companies/{id:guid}")]
    public async Task<IActionResult> DeleteCompany(Guid id, CancellationToken cancellationToken)
    {
        await organization.DeleteCompanyAsync(id, cancellationToken);
        return OkData(true, "Company deleted.");
    }

    [HttpGet("departments/filter")]
    public async Task<IActionResult> Departments([FromQuery] OrgListFilter request, CancellationToken cancellationToken) =>
        OkData(await organization.SearchDepartmentsAsync(request, cancellationToken));

    [HttpGet("departments/{id:guid}")]
    public async Task<IActionResult> Department(Guid id, CancellationToken cancellationToken) =>
        OkData(await organization.GetDepartmentAsync(id, cancellationToken));

    [HttpPost("departments")]
    public async Task<IActionResult> CreateDepartment([FromBody] SaveDepartmentDto dto, CancellationToken cancellationToken) =>
        OkData(await organization.SaveDepartmentAsync(null, dto, cancellationToken), "Department saved.");

    [HttpPut("departments/{id:guid}")]
    public async Task<IActionResult> UpdateDepartment(Guid id, [FromBody] SaveDepartmentDto dto, CancellationToken cancellationToken) =>
        OkData(await organization.SaveDepartmentAsync(id, dto, cancellationToken), "Department saved.");

    [HttpDelete("departments/{id:guid}")]
    public async Task<IActionResult> DeleteDepartment(Guid id, CancellationToken cancellationToken)
    {
        await organization.DeleteDepartmentAsync(id, cancellationToken);
        return OkData(true, "Department deleted.");
    }

    [HttpGet("designations/filter")]
    public async Task<IActionResult> Designations([FromQuery] OrgListFilter request, CancellationToken cancellationToken) =>
        OkData(await organization.SearchDesignationsAsync(request, cancellationToken));

    [HttpGet("designations/{id:guid}")]
    public async Task<IActionResult> Designation(Guid id, CancellationToken cancellationToken) =>
        OkData(await organization.GetDesignationAsync(id, cancellationToken));

    [HttpPost("designations")]
    public async Task<IActionResult> CreateDesignation([FromBody] SaveDesignationDto dto, CancellationToken cancellationToken) =>
        OkData(await organization.SaveDesignationAsync(null, dto, cancellationToken), "Designation saved.");

    [HttpPut("designations/{id:guid}")]
    public async Task<IActionResult> UpdateDesignation(Guid id, [FromBody] SaveDesignationDto dto, CancellationToken cancellationToken) =>
        OkData(await organization.SaveDesignationAsync(id, dto, cancellationToken), "Designation saved.");

    [HttpDelete("designations/{id:guid}")]
    public async Task<IActionResult> DeleteDesignation(Guid id, CancellationToken cancellationToken)
    {
        await organization.DeleteDesignationAsync(id, cancellationToken);
        return OkData(true, "Designation deleted.");
    }

    [HttpGet("branches/filter")]
    public async Task<IActionResult> Branches([FromQuery] OrgListFilter request, CancellationToken cancellationToken) =>
        OkData(await organization.SearchBranchesAsync(request, cancellationToken));

    [HttpGet("branches/{id:guid}")]
    public async Task<IActionResult> Branch(Guid id, CancellationToken cancellationToken) =>
        OkData(await organization.GetBranchAsync(id, cancellationToken));

    [HttpPost("branches")]
    public async Task<IActionResult> CreateBranch([FromBody] SaveBranchDto dto, CancellationToken cancellationToken) =>
        OkData(await organization.SaveBranchAsync(null, dto, cancellationToken), "Location saved.");

    [HttpPut("branches/{id:guid}")]
    public async Task<IActionResult> UpdateBranch(Guid id, [FromBody] SaveBranchDto dto, CancellationToken cancellationToken) =>
        OkData(await organization.SaveBranchAsync(id, dto, cancellationToken), "Location saved.");

    [HttpDelete("branches/{id:guid}")]
    public async Task<IActionResult> DeleteBranch(Guid id, CancellationToken cancellationToken)
    {
        await organization.DeleteBranchAsync(id, cancellationToken);
        return OkData(true, "Location deleted.");
    }
}
