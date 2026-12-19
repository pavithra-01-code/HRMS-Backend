using Hrms.Controllers.Base;
using Hrms.Models.Employees;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Employees;

[Authorize]
public sealed class EmployeesController(IEmployeeDirectoryService directory, IOrgChartService orgChart) : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] EmployeeDirectoryQuery query, CancellationToken cancellationToken) =>
        OkData(await directory.SearchAsync(query, cancellationToken));

    [HttpGet("org-chart")]
    public async Task<IActionResult> OrgChart(CancellationToken cancellationToken) =>
        OkData(await orgChart.ListAsync(cancellationToken));

    [HttpPut("{id:guid}/reporting-manager")]
    public async Task<IActionResult> Reassign(Guid id, [FromBody] ReassignManagerDto dto, CancellationToken cancellationToken) =>
        OkData(await orgChart.ReassignAsync(id, dto, cancellationToken), "Mapped successfully.");

    [HttpPut("{id:guid}/org-role")]
    public async Task<IActionResult> UpdateRole(Guid id, [FromBody] OrgRoleDto dto, CancellationToken cancellationToken) =>
        OkData(await orgChart.UpdateRoleAsync(id, dto, cancellationToken), "Employee updated.");

    [HttpGet("insights")]
    public async Task<IActionResult> Insights([FromQuery] EmployeeDirectoryQuery query, CancellationToken cancellationToken) =>
        OkData(await directory.GetInsightsAsync(query, cancellationToken));

    [HttpGet("lookups")]
    public async Task<IActionResult> Lookups(CancellationToken cancellationToken) =>
        OkData(await directory.GetLookupsAsync(cancellationToken));

    [HttpGet("export")]
    public async Task<IActionResult> Export([FromQuery] EmployeeDirectoryQuery query, CancellationToken cancellationToken)
    {
        var bytes = await directory.ExportXlsxAsync(query, cancellationToken);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "employees.xlsx");
    }

    [HttpGet("import-template")]
    public async Task<IActionResult> ImportTemplate(CancellationToken cancellationToken)
    {
        var bytes = await directory.BuildImportTemplateAsync(cancellationToken);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "employee-import-template.xlsx");
    }

    [HttpPost("import")]
    [RequestSizeLimit(8_000_000)]
    public async Task<IActionResult> Import(IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0) return Fail("Choose a file to import.");
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (extension is not ".xlsx" and not ".xls" and not ".xlsm" and not ".csv")
            return Fail("Use an .xlsx, .xls, .xlsm, or .csv file.");
        await using var stream = file.OpenReadStream();
        var result = await directory.BulkImportAsync(stream, file.FileName, cancellationToken);
        return OkData(result, result.Message);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        OkData(await directory.GetAsync(id, cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] SaveEmployeeDto dto, CancellationToken cancellationToken) =>
        OkData(await directory.CreateAsync(dto, cancellationToken), "Employee saved.");

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] SaveEmployeeDto dto, CancellationToken cancellationToken) =>
        OkData(await directory.UpdateAsync(id, dto, cancellationToken), "Employee saved.");

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await directory.DeleteAsync(id, cancellationToken);
        return OkData(true, "Employee removed.");
    }

    [HttpPost("{id:guid}/restore")]
    public async Task<IActionResult> Restore(Guid id, CancellationToken cancellationToken)
    {
        await directory.RestoreAsync(id, cancellationToken);
        return OkData(true, "Employee restored.");
    }
}
