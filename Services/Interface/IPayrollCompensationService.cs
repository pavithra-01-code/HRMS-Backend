using Hrms.Models.Common;
using Hrms.Models.Payroll;

namespace Hrms.Services.Interface;

public interface IPayrollCompensationService
{
    Task<CompensationLookupsDto> GetLookupsAsync(CancellationToken cancellationToken);
    Task<CompensationCategoryOptionDto> CreateEmployeeCategoryAsync(SaveEmployeeCategoryDto dto, CancellationToken cancellationToken);
    Task<PagedResult<EmployeeSalaryRowDto>> SearchSalariesAsync(SalaryRegisterFilter request, CancellationToken cancellationToken);
    Task<CompensationKpiDto> GetStructureKpisAsync(CancellationToken cancellationToken);
    Task<EmployeeSetupDto> GetEmployeeSetupAsync(CancellationToken cancellationToken);
    Task<EmployeeSalarySheetDto> GetEmployeeSalarySheetAsync(Guid employeeId, CancellationToken cancellationToken);
    Task<EmployeeSalarySheetDto> PreviewEmployeeSalaryAsync(PreviewEmployeeSalaryDto dto, CancellationToken cancellationToken);
    Task<EmployeeSalarySheetDto> SaveEmployeeSalaryAsync(SaveEmployeeSalaryDto dto, CancellationToken cancellationToken);
    Task<PagedResult<SalaryStructureRowDto>> SearchStructuresAsync(StructureFilter request, CancellationToken cancellationToken);
    Task<SalaryStructureRowDto> GetStructureAsync(Guid id, CancellationToken cancellationToken);
    Task<SalaryStructureRowDto> CreateStructureAsync(SaveSalaryStructureDto dto, CancellationToken cancellationToken);
    Task<SalaryStructureRowDto> UpdateStructureAsync(Guid id, SaveSalaryStructureDto dto, CancellationToken cancellationToken);
    Task<PagedResult<SalaryMappingRowDto>> SearchMappingsAsync(SalaryMappingFilter request, CancellationToken cancellationToken);
    Task<SalaryMappingRowDto> GetMappingAsync(Guid id, CancellationToken cancellationToken);
    Task<SalaryMappingRowDto> CreateMappingAsync(SaveSalaryMappingDto dto, CancellationToken cancellationToken);
    Task<SalaryMappingRowDto> UpdateMappingAsync(Guid id, SaveSalaryMappingDto dto, CancellationToken cancellationToken);
    Task<PagedResult<BonusRowDto>> SearchBonusesAsync(BonusLoanFilter request, CancellationToken cancellationToken);
    Task<PagedResult<LoanRowDto>> SearchLoansAsync(BonusLoanFilter request, CancellationToken cancellationToken);
    Task<PagedResult<AdjustmentRowDto>> SearchAdjustmentsAsync(AdjustmentFilter request, CancellationToken cancellationToken);
    Task<AdjustmentRowDto> CreateAdjustmentAsync(SaveAdjustmentDto dto, CancellationToken cancellationToken);
    Task<AdjustmentRowDto> ApproveAdjustmentAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<PayrollComponentRowDto>> ListComponentsAsync(CancellationToken cancellationToken);
    Task<PayrollComponentRowDto> CreateComponentAsync(SavePayrollComponentDto dto, CancellationToken cancellationToken);
    Task<PayrollComponentRowDto> UpdateComponentAsync(Guid id, SavePayrollComponentDto dto, CancellationToken cancellationToken);
    Task<IReadOnlyList<EmployeeGroupRowDto>> ListEmployeeGroupsAsync(CancellationToken cancellationToken);
    Task<EmployeeGroupRowDto> CreateEmployeeGroupAsync(SaveEmployeeGroupDto dto, CancellationToken cancellationToken);
    Task<PayslipTemplateDto> GetPayslipTemplateAsync(CancellationToken cancellationToken);
    Task<PayslipTemplateDto> GetPayslipTemplateByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<PayslipTemplateCardDto>> ListPayslipTemplatesAsync(CancellationToken cancellationToken);
    Task<PayslipTemplateDto> SavePayslipTemplateAsync(SavePayslipTemplateDto dto, CancellationToken cancellationToken);
    Task<IReadOnlyList<PayslipTemplateCardDto>> SetDefaultPayslipTemplateAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<PayslipTemplateCardDto>> SetPayslipTemplateActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken);
    Task<byte[]> PreviewPayslipTemplatePdfAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<StatutorySetupRowDto>> ListStatutorySetupAsync(CancellationToken cancellationToken);
    Task<StatutorySetupRowDto> CreateStatutorySetupAsync(SaveStatutorySetupDto dto, CancellationToken cancellationToken);
    Task<StatutorySetupRowDto> UpdateStatutorySetupAsync(Guid id, SaveStatutorySetupDto dto, CancellationToken cancellationToken);
    Task<IReadOnlyList<TaxSlabRowDto>> ListTaxSlabsAsync(CancellationToken cancellationToken);
    Task<EmployeeTdsSummaryDto?> GetEmployeeTdsSummaryAsync(Guid employeeId, string? financialYear, CancellationToken cancellationToken);
    Task<IReadOnlyList<EmployeeTdsHistoryRowDto>> ListEmployeeTdsHistoryAsync(Guid employeeId, string? financialYear, CancellationToken cancellationToken);
    Task<EmployeeTdsSummaryDto> HoldEmployeeTdsAsync(Guid employeeId, EmployeeTdsHoldDto dto, CancellationToken cancellationToken);
    Task<EmployeeTdsSummaryDto> ResumeEmployeeTdsAsync(Guid employeeId, EmployeeTdsResumeDto dto, CancellationToken cancellationToken);
    Task<EmployeeTdsSummaryDto> RecalculateEmployeeTdsAsync(Guid employeeId, string? financialYear, CancellationToken cancellationToken);
}
