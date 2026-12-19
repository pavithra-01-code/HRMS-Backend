using Hrms.Controllers.Base;
using Hrms.Models.Payroll;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Payroll;

[Authorize]
[Route("api/v{version:apiVersion}/payroll-setup")]
public sealed class PayrollSetupController(IPayrollCompensationService payroll) : ApiControllerBase
{
    [HttpGet("lookups")]
    public async Task<IActionResult> Lookups(CancellationToken cancellationToken) =>
        OkData(await payroll.GetLookupsAsync(cancellationToken));

    [HttpPost("employee-categories")]
    public async Task<IActionResult> CreateEmployeeCategory(
        [FromBody] SaveEmployeeCategoryDto dto,
        CancellationToken cancellationToken) =>
        OkData(await payroll.CreateEmployeeCategoryAsync(dto, cancellationToken), "Employee category saved.");

    [HttpGet("salaries/filter")]
    public async Task<IActionResult> Salaries([FromQuery] SalaryRegisterFilter request, CancellationToken cancellationToken) =>
        OkData(await payroll.SearchSalariesAsync(request, cancellationToken));

    [HttpGet("employee-setup")]
    public async Task<IActionResult> EmployeeSetup(CancellationToken cancellationToken) =>
        OkData(await payroll.GetEmployeeSetupAsync(cancellationToken));

    [HttpGet("employee-salaries/{employeeId:guid}")]
    public async Task<IActionResult> EmployeeSalary(Guid employeeId, CancellationToken cancellationToken) =>
        OkData(await payroll.GetEmployeeSalarySheetAsync(employeeId, cancellationToken));

    [HttpPost("employee-salaries/preview")]
    public async Task<IActionResult> PreviewEmployeeSalary([FromBody] PreviewEmployeeSalaryDto dto, CancellationToken cancellationToken) =>
        OkData(await payroll.PreviewEmployeeSalaryAsync(dto, cancellationToken));

    [HttpPut("employee-salaries")]
    public async Task<IActionResult> SaveEmployeeSalary([FromBody] SaveEmployeeSalaryDto dto, CancellationToken cancellationToken) =>
        OkData(await payroll.SaveEmployeeSalaryAsync(dto, cancellationToken), "Employee salary saved.");

    [HttpGet("structures/kpis")]
    public async Task<IActionResult> StructureKpis(CancellationToken cancellationToken) =>
        OkData(await payroll.GetStructureKpisAsync(cancellationToken));

    [HttpGet("structures/filter")]
    public async Task<IActionResult> Structures([FromQuery] StructureFilter request, CancellationToken cancellationToken) =>
        OkData(await payroll.SearchStructuresAsync(request, cancellationToken));

    [HttpGet("structures/{id:guid}")]
    public async Task<IActionResult> Structure(Guid id, CancellationToken cancellationToken) =>
        OkData(await payroll.GetStructureAsync(id, cancellationToken));

    [HttpPost("structures")]
    public async Task<IActionResult> CreateStructure([FromBody] SaveSalaryStructureDto dto, CancellationToken cancellationToken) =>
        OkData(await payroll.CreateStructureAsync(dto, cancellationToken), "Salary structure saved.");

    [HttpPut("structures/{id:guid}")]
    public async Task<IActionResult> UpdateStructure(Guid id, [FromBody] SaveSalaryStructureDto dto, CancellationToken cancellationToken) =>
        OkData(await payroll.UpdateStructureAsync(id, dto, cancellationToken), "Salary structure saved.");

    [HttpGet("mappings/filter")]
    public async Task<IActionResult> Mappings([FromQuery] SalaryMappingFilter request, CancellationToken cancellationToken) =>
        OkData(await payroll.SearchMappingsAsync(request, cancellationToken));

    [HttpGet("mappings/{id:guid}")]
    public async Task<IActionResult> Mapping(Guid id, CancellationToken cancellationToken) =>
        OkData(await payroll.GetMappingAsync(id, cancellationToken));

    [HttpPost("mappings")]
    public async Task<IActionResult> CreateMapping([FromBody] SaveSalaryMappingDto dto, CancellationToken cancellationToken) =>
        OkData(await payroll.CreateMappingAsync(dto, cancellationToken), "Salary mapping saved.");

    [HttpPut("mappings/{id:guid}")]
    public async Task<IActionResult> UpdateMapping(Guid id, [FromBody] SaveSalaryMappingDto dto, CancellationToken cancellationToken) =>
        OkData(await payroll.UpdateMappingAsync(id, dto, cancellationToken), "Salary mapping saved.");

    [HttpGet("bonuses/filter")]
    public async Task<IActionResult> Bonuses([FromQuery] BonusLoanFilter request, CancellationToken cancellationToken) =>
        OkData(await payroll.SearchBonusesAsync(request, cancellationToken));

    [HttpGet("loans/filter")]
    public async Task<IActionResult> Loans([FromQuery] BonusLoanFilter request, CancellationToken cancellationToken) =>
        OkData(await payroll.SearchLoansAsync(request, cancellationToken));

    [HttpGet("adjustments/filter")]
    public async Task<IActionResult> Adjustments([FromQuery] AdjustmentFilter request, CancellationToken cancellationToken) =>
        OkData(await payroll.SearchAdjustmentsAsync(request, cancellationToken));

    [HttpPost("adjustments")]
    public async Task<IActionResult> CreateAdjustment([FromBody] SaveAdjustmentDto dto, CancellationToken cancellationToken) =>
        OkData(await payroll.CreateAdjustmentAsync(dto, cancellationToken), "Adjustment created.");

    [HttpPost("adjustments/{id:guid}/approve")]
    public async Task<IActionResult> ApproveAdjustment(Guid id, CancellationToken cancellationToken) =>
        OkData(await payroll.ApproveAdjustmentAsync(id, cancellationToken), "Adjustment approved.");

    [HttpGet("components")]
    public async Task<IActionResult> Components(CancellationToken cancellationToken) =>
        OkData(await payroll.ListComponentsAsync(cancellationToken));

    [HttpPost("components")]
    public async Task<IActionResult> CreateComponent([FromBody] SavePayrollComponentDto dto, CancellationToken cancellationToken) =>
        OkData(await payroll.CreateComponentAsync(dto, cancellationToken), "Salary component saved.");

    [HttpPut("components/{id:guid}")]
    public async Task<IActionResult> UpdateComponent(Guid id, [FromBody] SavePayrollComponentDto dto, CancellationToken cancellationToken) =>
        OkData(await payroll.UpdateComponentAsync(id, dto, cancellationToken), "Salary component saved.");

    [HttpGet("employee-groups")]
    public async Task<IActionResult> EmployeeGroups(CancellationToken cancellationToken) =>
        OkData(await payroll.ListEmployeeGroupsAsync(cancellationToken));

    [HttpPost("employee-groups")]
    public async Task<IActionResult> CreateEmployeeGroup([FromBody] SaveEmployeeGroupDto dto, CancellationToken cancellationToken) =>
        OkData(await payroll.CreateEmployeeGroupAsync(dto, cancellationToken), "Employee group saved.");

    [HttpGet("statutory-rules")]
    public async Task<IActionResult> StatutoryRules(CancellationToken cancellationToken) =>
        OkData(await payroll.ListStatutorySetupAsync(cancellationToken));

    [HttpPost("statutory-rules")]
    public async Task<IActionResult> CreateStatutoryRule([FromBody] SaveStatutorySetupDto dto, CancellationToken cancellationToken) =>
        OkData(await payroll.CreateStatutorySetupAsync(dto, cancellationToken), "Statutory rule saved.");

    [HttpPut("statutory-rules/{id:guid}")]
    public async Task<IActionResult> UpdateStatutoryRule(Guid id, [FromBody] SaveStatutorySetupDto dto, CancellationToken cancellationToken) =>
        OkData(await payroll.UpdateStatutorySetupAsync(id, dto, cancellationToken), "Statutory rule saved.");

    [HttpGet("tax-slabs")]
    public async Task<IActionResult> TaxSlabs(CancellationToken cancellationToken) =>
        OkData(await payroll.ListTaxSlabsAsync(cancellationToken));

    [HttpGet("tds/employees/{employeeId:guid}")]
    public async Task<IActionResult> EmployeeTdsSummary(Guid employeeId, [FromQuery] string? financialYear, CancellationToken cancellationToken) =>
        OkData(await payroll.GetEmployeeTdsSummaryAsync(employeeId, financialYear, cancellationToken));

    [HttpGet("tds/employees/{employeeId:guid}/history")]
    public async Task<IActionResult> EmployeeTdsHistory(Guid employeeId, [FromQuery] string? financialYear, CancellationToken cancellationToken) =>
        OkData(await payroll.ListEmployeeTdsHistoryAsync(employeeId, financialYear, cancellationToken));

    [HttpPost("tds/employees/{employeeId:guid}/hold")]
    public async Task<IActionResult> HoldEmployeeTds(Guid employeeId, [FromBody] EmployeeTdsHoldDto dto, CancellationToken cancellationToken) =>
        OkData(await payroll.HoldEmployeeTdsAsync(employeeId, dto, cancellationToken), "TDS placed on hold.");

    [HttpPost("tds/employees/{employeeId:guid}/resume")]
    public async Task<IActionResult> ResumeEmployeeTds(Guid employeeId, [FromBody] EmployeeTdsResumeDto dto, CancellationToken cancellationToken) =>
        OkData(await payroll.ResumeEmployeeTdsAsync(employeeId, dto, cancellationToken), "TDS resumed.");

    [HttpPost("tds/employees/{employeeId:guid}/recalculate")]
    public async Task<IActionResult> RecalculateEmployeeTds(Guid employeeId, [FromQuery] string? financialYear, CancellationToken cancellationToken) =>
        OkData(await payroll.RecalculateEmployeeTdsAsync(employeeId, financialYear, cancellationToken), "TDS recalculated from salary, declaration, and tax slabs.");

    [HttpGet("payslip-template")]
    public async Task<IActionResult> PayslipTemplate(CancellationToken cancellationToken) =>
        OkData(await payroll.GetPayslipTemplateAsync(cancellationToken));

    [HttpGet("payslip-templates")]
    public async Task<IActionResult> PayslipTemplates(CancellationToken cancellationToken) =>
        OkData(await payroll.ListPayslipTemplatesAsync(cancellationToken));

    [HttpGet("payslip-templates/{id:guid}")]
    public async Task<IActionResult> PayslipTemplateById(Guid id, CancellationToken cancellationToken) =>
        OkData(await payroll.GetPayslipTemplateByIdAsync(id, cancellationToken));

    [HttpPost("payslip-templates/{id:guid}/default")]
    public async Task<IActionResult> SetDefaultPayslipTemplate(Guid id, CancellationToken cancellationToken) =>
        OkData(await payroll.SetDefaultPayslipTemplateAsync(id, cancellationToken), "Default payslip template updated.");

    [HttpPost("payslip-templates/{id:guid}/active")]
    public async Task<IActionResult> SetPayslipTemplateActive(
        Guid id,
        [FromQuery] bool isActive = true,
        CancellationToken cancellationToken = default) =>
        OkData(await payroll.SetPayslipTemplateActiveAsync(id, isActive, cancellationToken), "Payslip template status updated.");

    [HttpGet("payslip-templates/{id:guid}/preview.pdf")]
    public async Task<IActionResult> PreviewPayslipTemplatePdf(Guid id, CancellationToken cancellationToken)
    {
        var bytes = await payroll.PreviewPayslipTemplatePdfAsync(id, cancellationToken);
        return File(bytes, "application/pdf", "payslip-preview.pdf");
    }

    [HttpPut("payslip-template")]
    public async Task<IActionResult> SavePayslipTemplate([FromBody] SavePayslipTemplateDto dto, CancellationToken cancellationToken) =>
        OkData(await payroll.SavePayslipTemplateAsync(dto, cancellationToken), "Payslip look saved.");
}
