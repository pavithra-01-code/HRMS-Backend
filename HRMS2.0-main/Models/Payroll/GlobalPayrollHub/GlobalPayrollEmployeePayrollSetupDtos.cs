#nullable enable
namespace Hrms.Models.Payroll.GlobalPayrollHub;

public sealed record GlobalPayrollEmployeePayrollSetupListItemDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeCode,
    string EmployeeName,
    Guid OrganizationId,
    string OrganizationName,
    Guid LegalEntityId,
    string LegalEntityName,
    string CountryCode,
    string? Jurisdiction,
    string CurrencyCode,
    string? PayrollGroup,
    string PayFrequency,
    Guid? SalaryStructureId,
    decimal BaseSalary,
    string EmploymentType,
    string? EmployeeCategory,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    string Status,
    Guid? ConfigurationProfileId,
    string? ConfigurationProfileVersionLabel,
    string ReadinessStatus,
    DateTime? LastUpdated,
    bool HasCategoryMappingWarning = false);

public sealed record GlobalPayrollEmployeePayrollComponentOverrideDto(
    Guid Id,
    string ComponentCode,
    string? ComponentName,
    string OverrideType,
    decimal? OverrideValue,
    string? FormulaExpression,
    string? Notes,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    string Status);

public sealed record GlobalPayrollEmployeePayrollSetupActivityDto(
    Guid Id,
    string Action,
    string Summary,
    DateTime CreatedDate,
    long? ActorUserId);

public sealed record GlobalPayrollEmployeeFieldDefinitionDto(
    string Key,
    string Label,
    string DataType,
    bool Required,
    IReadOnlyList<string>? Options,
    bool Sensitive,
    string? VisibleWhen,
    string AccessLevel,
    bool EffectiveFromRequired,
    string? Description = null,
    string? DefaultValue = null,
    string? ValidationRegex = null,
    decimal? MinValue = null,
    decimal? MaxValue = null,
    string? Jurisdiction = null,
    string Applicability = "Employee",
    bool DocumentRequired = false,
    int DisplayOrder = 0,
    DateOnly? SchemaEffectiveFrom = null,
    DateOnly? SchemaEffectiveTo = null,
    string SchemaVersion = "v1");

public sealed record GlobalPayrollStatutoryAssignmentFieldDto(
    string RuleCode,
    string Label,
    bool DefaultEligible,
    bool DefaultExempt);

public sealed record GlobalPayrollStatutoryAssignmentDto(
    string RuleCode,
    bool Eligible,
    bool Enrolled,
    bool Exempt,
    string? ElectionJson,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    string? DocumentReference);

public sealed record GlobalPayrollPaymentDetailsDto(
    string? PaymentMethod,
    string? BankName,
    string? AccountReferenceMasked,
    string? RoutingCodeMasked,
    string? IbanMasked,
    string? CountryPaymentId,
    string? CurrencyCode,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    bool HasSensitiveValues);

public sealed record GlobalPayrollReadinessIssueDto(
    string Code,
    string Severity,
    string Message,
    string? Section);

public sealed record GlobalPayrollPayrollReadinessDto(
    string Status,
    IReadOnlyList<GlobalPayrollReadinessIssueDto> Issues,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Blockers);

public sealed record GlobalPayrollResolvedProfileBindingsDto(
    Guid ConfigurationProfileId,
    string ConfigurationProfileVersionLabel,
    Guid CountryPackId,
    string CountryPackName,
    string CountryCode,
    Guid CountryPackVersionId,
    string CountryPackVersionLabel,
    Guid ConfigurationTemplateId,
    string ConfigurationTemplateName,
    Guid ConfigurationTemplateVersionId,
    string TemplateVersionLabel,
    string CurrencyCode,
    Guid? PayrollPolicyId,
    string? PayrollPolicyCode,
    string? PayrollPolicyVersionLabel,
    string? PolicyJson,
    IReadOnlyList<Guid> AvailableSalaryStructureIds,
    IReadOnlyList<string> ComponentCodes,
    IReadOnlyList<string> FormulaCodes,
    IReadOnlyList<string> StatutoryRuleCodes,
    string? PayslipTemplateNote,
    string? CalculationSettingsNote);

public sealed record GlobalPayrollEmployeePayrollSetupDetailDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeCode,
    string EmployeeName,
    Guid OrganizationId,
    string OrganizationName,
    Guid LegalEntityId,
    string LegalEntityName,
    string CountryCode,
    string? Jurisdiction,
    string CurrencyCode,
    string? PayrollGroup,
    string PayFrequency,
    Guid? SalaryStructureId,
    string? SalaryStructureCode,
    string? SalaryStructureName,
    decimal BaseSalary,
    string? SalaryRevisionReason,
    string? TaxProfileJson,
    string? FieldValuesJson,
    IReadOnlyList<GlobalPayrollStatutoryAssignmentDto> StatutoryAssignments,
    GlobalPayrollPaymentDetailsDto? PaymentDetails,
    string EmploymentType,
    string? EmployeeCategory,
    string? CategoryStructureOverrideReason,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    string Status,
    Guid? ConfigurationProfileId,
    Guid? ConfigurationProfileVersionId,
    string? ConfigurationProfileVersionLabel,
    DateOnly? ProfileEffectiveFrom,
    DateOnly? ProfileEffectiveTo,
    string ReadinessStatus,
    GlobalPayrollPayrollReadinessDto Readiness,
    GlobalPayrollResolvedProfileBindingsDto? ResolvedProfile,
    IReadOnlyList<GlobalPayrollEmployeeFieldDefinitionDto> FieldSchema,
    DateTime CreatedDate,
    DateTime? LastUpdated,
    IReadOnlyList<GlobalPayrollEmployeePayrollComponentOverrideDto> ComponentOverrides,
    IReadOnlyList<GlobalPayrollEmployeePayrollSetupActivityDto> Activities,
    IReadOnlyList<string> ValidationWarnings);

public sealed record GlobalPayrollEmployeeOptionDto(
    Guid Id,
    string EmployeeCode,
    string FullName,
    string EmploymentType,
    string EmploymentStatus,
    string? CompanyName = null,
    string? DepartmentName = null,
    Guid? DepartmentId = null);

public sealed class PreviewGlobalPayrollEmployeeSalaryDto
{
    public Guid SalaryStructureId { get; set; }
    public decimal GrossSalary { get; set; }
    public string? CountryCode { get; set; }
    public Dictionary<string, decimal>? Overrides { get; set; }

    /// <summary>
    /// Optional employee PublicId — when set, scheduled company-loan EMI due this month
    /// is applied to LOAN_RECOVERY / LOAN_EMI deduction lines in the preview.
    /// </summary>
    public Guid? EmployeeId { get; set; }
}

public sealed record GlobalPayrollEmployeeSalaryPreviewLineDto(
    string Code,
    string Name,
    string ComponentType,
    decimal Amount,
    bool IsManualOverride,
    string? Note = null);

public sealed record GlobalPayrollEmployeeSalaryPreviewDto(
    string CurrencyCode,
    decimal GrossSalary,
    decimal TotalEarnings,
    decimal TotalDeductions,
    decimal NetPay,
    bool EarningsMatchGross,
    IReadOnlyList<GlobalPayrollEmployeeSalaryPreviewLineDto> Lines);

public sealed class SaveEmployeePayrollComponentOverrideDto
{
    public Guid? Id { get; set; }
    public string ComponentCode { get; set; } = "";
    public string? ComponentName { get; set; }
    public string OverrideType { get; set; } = "Amount";
    public decimal? OverrideValue { get; set; }
    public string? FormulaExpression { get; set; }
    public string? Notes { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string Status { get; set; } = "Active";
}

public sealed class SaveGlobalPayrollStatutoryAssignmentDto
{
    public string RuleCode { get; set; } = "";
    public bool Eligible { get; set; } = true;
    public bool Enrolled { get; set; }
    public bool Exempt { get; set; }
    public string? ElectionJson { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string? DocumentReference { get; set; }
}

public sealed class SaveGlobalPayrollPaymentDetailsDto
{
    public string? PaymentMethod { get; set; }
    public string? BankName { get; set; }
    /// <summary>Full account reference — encrypted at rest in PaymentDetailsJson; never logged.</summary>
    public string? AccountReference { get; set; }
    public string? RoutingCode { get; set; }
    public string? Iban { get; set; }
    public string? CountryPaymentId { get; set; }
    public string? CurrencyCode { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    /// <summary>When true, keep previously stored sensitive values if new values are blank.</summary>
    public bool KeepExistingSensitive { get; set; } = true;
}

public sealed class SaveGlobalPayrollEmployeePayrollSetupDto
{
    public Guid? Id { get; set; }
    public Guid? EmployeeId { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid LegalEntityId { get; set; }
    public Guid? ConfigurationProfileId { get; set; }
    public DateOnly? ProfileEffectiveFrom { get; set; }
    public DateOnly? ProfileEffectiveTo { get; set; }
    public string CountryCode { get; set; } = "";
    public string? Jurisdiction { get; set; }
    public string CurrencyCode { get; set; } = "";
    public string? PayrollGroup { get; set; }
    public string PayFrequency { get; set; } = "Monthly";
    public Guid? SalaryStructureId { get; set; }
    public decimal BaseSalary { get; set; }
    public string? SalaryRevisionReason { get; set; }
    public string? TaxProfileJson { get; set; }
    public string? FieldValuesJson { get; set; }
    public List<SaveGlobalPayrollStatutoryAssignmentDto> StatutoryAssignments { get; set; } = [];
    public SaveGlobalPayrollPaymentDetailsDto? PaymentDetails { get; set; }
    public string EmploymentType { get; set; } = "Permanent";
    public string? EmployeeCategory { get; set; }
    /// <summary>Required when assigning a structure that is not mapped to EmployeeCategory.</summary>
    public string? CategoryStructureOverrideReason { get; set; }
    public bool AllowCategoryStructureOverride { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string Status { get; set; } = "Draft";
    public List<SaveEmployeePayrollComponentOverrideDto> ComponentOverrides { get; set; } = [];
    /// <summary>Optional. When set, updates the employee's org department on save.</summary>
    public Guid? DepartmentId { get; set; }
    /// <summary>Optional. When set, updates FirstName/LastName (or creates a new employee when CreateEmployee is true).</summary>
    public string? EmployeeName { get; set; }
    /// <summary>When true and EmployeeId is empty, creates a minimal employee using EmployeeName.</summary>
    public bool CreateEmployee { get; set; }
}

public sealed class BulkAssignEmployeePayrollSetupDto
{
    public List<Guid> EmployeeIds { get; set; } = [];
    public Guid OrganizationId { get; set; }
    public Guid LegalEntityId { get; set; }
    public Guid? ConfigurationProfileId { get; set; }
    public string CountryCode { get; set; } = "";
    public string? Jurisdiction { get; set; }
    public string CurrencyCode { get; set; } = "";
    public string? PayrollGroup { get; set; }
    public string PayFrequency { get; set; } = "Monthly";
    public Guid? SalaryStructureId { get; set; }
    public decimal BaseSalary { get; set; }
    public string? TaxProfileJson { get; set; }
    public string EmploymentType { get; set; } = "Permanent";
    public string? EmployeeCategory { get; set; }
    public string? CategoryStructureOverrideReason { get; set; }
    public bool AllowCategoryStructureOverride { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string Status { get; set; } = "Draft";
}

public sealed class ReviseEmployeePayrollSetupDto
{
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public decimal? BaseSalary { get; set; }
    public string? SalaryRevisionReason { get; set; }
    public string? PayrollGroup { get; set; }
    public string? PayFrequency { get; set; }
    public Guid? SalaryStructureId { get; set; }
    public Guid? ConfigurationProfileId { get; set; }
    public string? TaxProfileJson { get; set; }
    public string? FieldValuesJson { get; set; }
    public List<SaveGlobalPayrollStatutoryAssignmentDto>? StatutoryAssignments { get; set; }
    public SaveGlobalPayrollPaymentDetailsDto? PaymentDetails { get; set; }
    public string? EmploymentType { get; set; }
    public string? EmployeeCategory { get; set; }
    public string? CategoryStructureOverrideReason { get; set; }
    public bool AllowCategoryStructureOverride { get; set; }
    public string? Jurisdiction { get; set; }
    public string Status { get; set; } = "Active";
    public List<SaveEmployeePayrollComponentOverrideDto>? ComponentOverrides { get; set; }
}

public sealed record BulkAssignEmployeePayrollSetupResultDto(
    int CreatedCount,
    int SkippedCount,
    IReadOnlyList<Guid> CreatedIds,
    IReadOnlyList<string> Warnings,
    int EligibleCount = 0,
    IReadOnlyList<string>? IncompatibleEmployees = null,
    IReadOnlyList<string>? Failures = null);

public sealed class GlobalPayrollEmployeeImportRowValuesDto
{
    public string? EmployeeCode { get; set; }
    public decimal? BaseSalary { get; set; }
    public string? CurrencyCode { get; set; }
    public string? PayFrequency { get; set; }
    public string? SalaryStructureCode { get; set; }
    public Guid? SalaryStructureId { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public string? EmploymentType { get; set; }
    public string? PayrollGroup { get; set; }
    public Dictionary<string, string?> FieldValues { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public List<SaveGlobalPayrollStatutoryAssignmentDto> StatutoryAssignments { get; set; } = [];
    /// <summary>Already encrypted payment JSON — never plaintext in batch history.</summary>
    public string? PaymentDetailsJson { get; set; }
}

public sealed record GlobalPayrollEmployeeImportPreviewRowDto(
    int RowNumber,
    string? EmployeeCode,
    string Status,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings,
    GlobalPayrollEmployeeImportRowValuesDto? Values = null,
    Guid? CreatedSetupId = null);

public sealed record GlobalPayrollEmployeeImportBatchDto(
    Guid Id,
    string FileName,
    string CountryCode,
    Guid? ConfigurationProfileId,
    string Status,
    int TotalRows,
    int ValidRows,
    int ErrorRows,
    int ImportedRows,
    DateTime CreatedDate,
    DateTime? ConfirmedDate,
    IReadOnlyList<GlobalPayrollEmployeeImportPreviewRowDto> Rows);

public sealed class ConfirmEmployeePayrollImportDto
{
    public Guid BatchId { get; set; }
}

public sealed record GlobalPayrollEmployeePayrollSetupSummaryDto(
    int TotalEmployees,
    int ConfiguredCount,
    int PendingCount,
    int InvalidCount,
    int MissingSalaryCount,
    int MissingStatutoryCount,
    int AttendanceIssuesCount);
