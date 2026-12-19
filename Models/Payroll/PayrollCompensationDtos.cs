using Hrms.Models.Common;

namespace Hrms.Models.Payroll;

public sealed record CompensationKpiDto(int Total, int Active);

public sealed class SalaryRegisterFilter : PagedRequest
{
    public Guid? DepartmentId { get; set; }
    public string? Status { get; set; }
}

public sealed record EmployeeSalaryRowDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeCode,
    string? DepartmentName,
    decimal? BasicSalary,
    decimal? GrossSalary,
    decimal? NetSalary,
    DateOnly EffectiveFrom,
    string SalaryStatus);

public sealed class StructureFilter : PagedRequest
{
    public bool? IsActive { get; set; }
}

public sealed record SalaryStructureRowDto(
    Guid Id,
    string Code,
    string Name,
    string CurrencyCode,
    decimal? GrossSalary,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    bool IsActive,
    DateTime CreatedDate,
    IReadOnlyList<Guid> ComponentIds,
    Guid? DepartmentId = null,
    string? DepartmentName = null,
    string? PayStyle = null);

public sealed class SaveSalaryStructureDto
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string CurrencyCode { get; set; } = "INR";
    public decimal GrossSalary { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public bool IsActive { get; set; } = true;
    public List<Guid> ComponentIds { get; set; } = [];
    public Guid? DepartmentId { get; set; }
    public bool SetDepartment { get; set; }
    public string? PayStyle { get; set; }
}

public sealed record TaxSlabRowDto(
    Guid Id,
    string FinancialYear,
    string RegimeType,
    decimal SlabFrom,
    decimal? SlabTo,
    decimal TaxRate,
    bool IsActive);

public sealed record EmployeeSetupStructureDto(
    Guid Id,
    string Code,
    string Name,
    Guid? DepartmentId,
    string? DepartmentName,
    bool IsActive,
    decimal? GrossSalary,
    DateOnly EffectiveFrom,
    IReadOnlyList<Guid> ComponentIds,
    IReadOnlyList<string> ComponentNames,
    int EmployeeCount,
    Guid? CompanyId = null,
    string? CompanyName = null);

public sealed record EmployeeSetupPersonDto(
    Guid EmployeeId,
    string EmployeeCode,
    string EmployeeName,
    Guid? DepartmentId,
    string? DepartmentName,
    Guid? SalaryId,
    Guid? StructureId,
    string? StructureCode,
    string? StructureName,
    decimal? GrossSalary,
    decimal? BasicSalary,
    string SalaryStatus,
    bool Mapped,
    Guid? CompanyId = null,
    string? CompanyName = null);

public sealed record EmployeeSetupDto(
    int StructureCount,
    int EmployeeCount,
    int MappedCount,
    int WithSalaryCount,
    IReadOnlyList<EmployeeSetupStructureDto> Structures,
    IReadOnlyList<EmployeeSetupPersonDto> People);

public sealed class SalaryMappingFilter : PagedRequest
{
    public Guid? DepartmentId { get; set; }
    public bool? IsActive { get; set; }
}

public sealed record SalaryMappingRowDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeCode,
    string? DepartmentName,
    Guid? SalaryStructureId,
    string? SalaryStructureName,
    decimal BasicSalary,
    DateOnly EffectiveDate,
    bool IsActive,
    string? RevisionNotes,
    DateTime CreatedDate);

public sealed class SaveSalaryMappingDto
{
    public Guid EmployeeId { get; set; }
    public Guid SalaryStructureId { get; set; }
    public decimal BasicSalary { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public string? RevisionNotes { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class BonusLoanFilter : PagedRequest
{
    public Guid? DepartmentId { get; set; }
    public string? Status { get; set; }
}

public sealed record BonusRowDto(
    Guid Id,
    string EmployeeName,
    string EmployeeCode,
    string? DepartmentName,
    string BonusType,
    decimal Amount,
    string Status,
    DateOnly? PaidDate,
    DateTime CreatedDate);

public sealed record LoanRowDto(
    Guid Id,
    string EmployeeName,
    string EmployeeCode,
    string? DepartmentName,
    string LoanType,
    decimal PrincipalAmount,
    decimal MonthlyInstallment,
    decimal OutstandingBalance,
    string Status,
    DateOnly StartDate);

public sealed class AdjustmentFilter : PagedRequest
{
    public Guid? DepartmentId { get; set; }
    public int? TargetMonth { get; set; }
    public int? TargetYear { get; set; }
    public string? Status { get; set; }
}

public sealed record AdjustmentRowDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeCode,
    string? DepartmentName,
    string? ComponentName,
    string AdjustmentType,
    string Description,
    decimal Amount,
    int TargetMonth,
    int TargetYear,
    string Status);

public sealed class SaveAdjustmentDto
{
    public Guid EmployeeId { get; set; }
    public Guid? PayrollComponentId { get; set; }
    public string AdjustmentType { get; set; } = "Adhoc";
    public string Description { get; set; } = "";
    public decimal Amount { get; set; }
    public int TargetMonth { get; set; }
    public int TargetYear { get; set; }
    public string? Remarks { get; set; }
}

public sealed record PayrollComponentRowDto(
    Guid Id,
    string Code,
    string Name,
    string ComponentType,
    string FormulaType,
    decimal? Percentage,
    string? PercentageOf,
    decimal? DefaultAmount,
    decimal? CapAmount,
    bool IsTaxable,
    bool IsPfEligible,
    bool IsEsiEligible,
    bool IsPtEligible,
    bool IsLwfEligible,
    bool IsProratable,
    bool IsActive,
    int DisplayOrder,
    bool IncludeInGross,
    string Applicability,
    IReadOnlyList<Guid> TargetIds,
    IReadOnlyList<string> CategoryKeys);

public sealed class SavePayrollComponentDto
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string ComponentType { get; set; } = "Earning";
    public string FormulaType { get; set; } = "FixedAmount";
    public decimal? Percentage { get; set; }
    public string? PercentageOf { get; set; }
    public decimal? DefaultAmount { get; set; }
    public decimal? CapAmount { get; set; }
    public bool IsTaxable { get; set; }
    public bool IsPfEligible { get; set; }
    public bool IsEsiEligible { get; set; }
    public bool IsPtEligible { get; set; }
    public bool IsLwfEligible { get; set; }
    public bool IsProratable { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public int DisplayOrder { get; set; }
    public bool? IncludeInGross { get; set; }
    public string Applicability { get; set; } = "All";
    public List<Guid> TargetIds { get; set; } = [];
    public List<string> CategoryKeys { get; set; } = [];
}

public sealed record EmployeeGroupRowDto(Guid Id, string Name, IReadOnlyList<Guid> EmployeeIds);

public sealed class SaveEmployeeGroupDto
{
    public string Name { get; set; } = "";
    public List<Guid> EmployeeIds { get; set; } = [];
}

public sealed record StatutorySetupRowDto(
    Guid Id,
    string RuleCode,
    string Name,
    string RuleType,
    decimal? EmployeeRate,
    decimal? EmployerRate,
    decimal? MinSalary,
    decimal? MaxSalary,
    decimal? FixedAmount,
    string? State,
    string? Notes,
    string? DeductionMonths,
    string? BandsCsv,
    string? SourceReference,
    string ConfigStatus,
    bool IsActive,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    string Applicability,
    IReadOnlyList<Guid> TargetIds,
    IReadOnlyList<string> CategoryKeys,
    IReadOnlyList<Guid> StructureIds,
    string WageBaseType,
    IReadOnlyList<string> WageComponentCodes,
    string? ContributionType,
    decimal? EmployerFixedAmount,
    string? TaxRegime,
    string? FinancialYear,
    string? ConditionsJson,
    DateTime CreatedDate,
    DateTime? ModifiedDate,
    long? CreatedBy,
    long? ModifiedBy);

public sealed class SaveStatutorySetupDto
{
    public string RuleCode { get; set; } = "";
    public string Name { get; set; } = "";
    public string RuleType { get; set; } = "PF";
    public decimal? EmployeeRate { get; set; }
    public decimal? EmployerRate { get; set; }
    public decimal? MinSalary { get; set; }
    public decimal? MaxSalary { get; set; }
    public decimal? FixedAmount { get; set; }
    public string? State { get; set; }
    public string? Notes { get; set; }
    public string? DeductionMonths { get; set; }
    public string? BandsCsv { get; set; }
    public string? SourceReference { get; set; }
    public string ConfigStatus { get; set; } = "Approved";
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public bool IsActive { get; set; } = true;
    public string Applicability { get; set; } = "All";
    public List<Guid> TargetIds { get; set; } = [];
    public List<string> CategoryKeys { get; set; } = [];
    /// <summary>Optional salary-structure filter independent of organizational scope.</summary>
    public List<Guid> StructureIds { get; set; } = [];
    public string? WageBaseType { get; set; }
    public List<string> WageComponentCodes { get; set; } = [];
    public string? ContributionType { get; set; }
    public decimal? EmployerFixedAmount { get; set; }
    public string? TaxRegime { get; set; }
    public string? FinancialYear { get; set; }
    public string? ConditionsJson { get; set; }
}

public sealed record EmployeeTdsSummaryDto(
    Guid Id,
    Guid EmployeeId,
    string FinancialYear,
    string? TaxRegime,
    string CalculationMode,
    decimal EstimatedAnnualTaxableIncome,
    decimal YtdTaxableIncome,
    decimal AnnualTaxLiability,
    decimal YtdTdsDeducted,
    decimal RemainingTax,
    int RemainingSalaryPayments,
    string TdsStatus,
    string? HoldReason,
    DateOnly? HoldEffectiveFrom,
    Guid? ApplicableRulePublicId,
    string? ApplicableRuleCode,
    DateTime? LastCalculatedAt,
    string? Warning = null);

public sealed record EmployeeTdsHistoryRowDto(
    Guid Id,
    Guid? PayrollRunId,
    string FinancialYear,
    string CalculationMode,
    decimal MonthlyTaxableIncome,
    decimal EstimatedAnnualTaxableIncome,
    decimal AnnualTaxLiability,
    decimal PreviousTdsDeducted,
    decimal CurrentTds,
    decimal RemainingTax,
    int RemainingSalaryPayments,
    string? CalculationVersion,
    DateTime CreatedDate);

public sealed class EmployeeTdsHoldDto
{
    public string Reason { get; set; } = "";
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? ExpectedRejoinDate { get; set; }
}

public sealed class EmployeeTdsResumeDto
{
    public DateOnly? ActualRejoinDate { get; set; }
    public string? Remarks { get; set; }
}

public sealed record EmployeeSalaryLineDto(
    Guid ComponentId,
    string Code,
    string Name,
    string ComponentType,
    string FormulaType,
    decimal Amount,
    decimal CalculatedAmount,
    bool IsManualOverride,
    bool IncludeInGross);

public sealed record EmployeeSalarySheetDto(
    Guid EmployeeId,
    string EmployeeCode,
    string EmployeeName,
    Guid? DepartmentId,
    string? DepartmentName,
    string? DesignationName,
    Guid? SalaryId,
    Guid? SalaryStructureId,
    decimal? GrossSalary,
    DateOnly? EffectiveFrom,
    bool EarningsMatchGross,
    decimal TotalEarnings,
    decimal TotalDeductions,
    decimal NetPay,
    IReadOnlyList<EmployeeSalaryLineDto> Lines,
    string? Warning = null);

public sealed class EmployeeSalaryOverrideDto
{
    public Guid ComponentId { get; set; }
    public decimal Amount { get; set; }
}

public sealed class PreviewEmployeeSalaryDto
{
    public Guid EmployeeId { get; set; }
    public Guid SalaryStructureId { get; set; }
    public decimal GrossSalary { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public List<EmployeeSalaryOverrideDto> Overrides { get; set; } = [];
}

public sealed class SaveEmployeeSalaryDto
{
    public Guid EmployeeId { get; set; }
    public Guid SalaryStructureId { get; set; }
    public decimal GrossSalary { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public List<EmployeeSalaryOverrideDto> Overrides { get; set; } = [];
}

public sealed record CompensationCategoryOptionDto(string Code, string Name);

public sealed record SaveEmployeeCategoryDto(string Code, string Name);

public sealed record CompensationLookupsDto(
    IReadOnlyList<PayrollLookupItemDto> Employees,
    IReadOnlyList<PayrollLookupItemDto> Departments,
    IReadOnlyList<PayrollLookupItemDto> Structures,
    IReadOnlyList<PayrollLookupItemDto> Components,
    IReadOnlyList<string> SalaryStatuses,
    IReadOnlyList<string> BonusStatuses,
    IReadOnlyList<string> LoanStatuses,
    IReadOnlyList<string> AdjustmentStatuses,
    IReadOnlyList<string> AdjustmentTypes,
    IReadOnlyList<string> Currencies,
    IReadOnlyList<CompensationCategoryOptionDto> EmployeeCategories,
    string? CompanyCurrency = null);
