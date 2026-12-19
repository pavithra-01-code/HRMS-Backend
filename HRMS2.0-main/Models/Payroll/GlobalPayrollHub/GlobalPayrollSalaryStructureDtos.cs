#nullable enable
namespace Hrms.Models.Payroll.GlobalPayrollHub;

public sealed record GlobalPayrollSalaryStructureSummaryDto(
    int TotalStructures,
    int DraftStructures,
    int PublishedStructures,
    int ActiveStructures);

public sealed record GlobalPayrollSalaryStructureListItemDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string CountryCode,
    string? EmployeeCategory,
    IReadOnlyList<string> EligibleEmployeeCategories,
    string? SalaryBasis,
    string Status,
    string CurrentVersionLabel,
    Guid? CurrentVersionId,
    int LineCount,
    DateOnly? EffectiveFrom,
    DateTime? LastUpdated,
    bool HasCategoryMappingWarning = false,
    IReadOnlyList<string>? ComponentNames = null,
    int EmployeeCount = 0,
    DateOnly? EffectiveTo = null,
    string? CurrencyCode = null,
    string? LegalEntityName = null);

public sealed record GlobalPayrollSalaryStructureLineDto(
    Guid Id,
    string ComponentCode,
    string? ComponentName,
    string LineType,
    string? FormulaReference,
    decimal? FixedAmount,
    decimal? PercentOfBase,
    string? PercentBase,
    int SortOrder);

public sealed record GlobalPayrollSalaryStructureVersionDto(
    Guid Id,
    string VersionLabel,
    string Status,
    bool IsImmutable,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    string? Notes,
    IReadOnlyList<GlobalPayrollSalaryStructureLineDto> Lines,
    DateTime CreatedDate,
    long? CreatedBy,
    DateTime? ModifiedDate,
    long? ModifiedBy,
    DateTime? PublishedDate,
    long? PublishedBy);

public sealed record GlobalPayrollSalaryStructureActivityDto(
    Guid Id,
    string Action,
    string Summary,
    DateTime CreatedDate,
    long? ActorUserId);

public sealed record GlobalPayrollSalaryStructureDetailDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string CountryCode,
    string? EmployeeCategory,
    IReadOnlyList<string> EligibleEmployeeCategories,
    string? SalaryBasis,
    string Status,
    string CurrentVersionLabel,
    Guid? CurrentVersionId,
    DateTime CreatedDate,
    DateTime? LastUpdated,
    GlobalPayrollSalaryStructureVersionDto? CurrentVersion,
    IReadOnlyList<GlobalPayrollSalaryStructureVersionDto> Versions,
    IReadOnlyList<GlobalPayrollSalaryStructureActivityDto> Activities,
    bool HasCategoryMappingWarning = false);

public sealed class SaveSalaryStructureLineDto
{
    public string ComponentCode { get; set; } = "";
    public string? ComponentName { get; set; }
    public string LineType { get; set; } = "Fixed";
    public string? FormulaReference { get; set; }
    public decimal? FixedAmount { get; set; }
    public decimal? PercentOfBase { get; set; }
    public string? PercentBase { get; set; }
    public int SortOrder { get; set; }
}

public sealed class SaveGlobalPayrollSalaryStructureDto
{
    public Guid? Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string CountryCode { get; set; } = "IN";
    public string? EmployeeCategory { get; set; }
    public List<string> EligibleEmployeeCategories { get; set; } = [];
    public string? SalaryBasis { get; set; }
    public string Status { get; set; } = "Draft";
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string? Notes { get; set; }
    public List<SaveSalaryStructureLineDto> Lines { get; set; } = [];
}

public sealed class CreateSalaryStructureVersionDto
{
    public string? VersionLabel { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public Guid? SourceVersionId { get; set; }
}

public sealed class ValidateSalaryStructureDto
{
    public Guid? Id { get; set; }
    public List<SaveSalaryStructureLineDto>? Lines { get; set; }
}

public sealed record GlobalPayrollSalaryStructureValidationDto(
    bool IsValid,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings);

public sealed class SimulateSalaryStructureDto
{
    public Guid? Id { get; set; }
    public decimal GrossSalary { get; set; }
    public List<SaveSalaryStructureLineDto>? Lines { get; set; }
}

public sealed record GlobalPayrollSalaryStructureSimulationLineDto(
    string ComponentCode,
    string? ComponentName,
    string LineType,
    decimal Amount,
    string? Note);

public sealed record GlobalPayrollSalaryStructureSimulationDto(
    decimal GrossSalary,
    decimal ComputedGross,
    decimal TotalFixed,
    decimal TotalPercent,
    IReadOnlyList<GlobalPayrollSalaryStructureSimulationLineDto> Lines,
    IReadOnlyList<string> Warnings);

public sealed record SeedUaeSalaryStructuresResultDto(
    int TotalInCatalog,
    int CreatedCount,
    int UpdatedCount,
    int SkippedCount,
    IReadOnlyList<string> CreatedCodes,
    IReadOnlyList<string> UpdatedCodes,
    IReadOnlyList<string> SkippedCodes,
    string? LegalEntityName);
