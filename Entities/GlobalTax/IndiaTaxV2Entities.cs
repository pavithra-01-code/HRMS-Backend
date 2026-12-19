#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities;

[Table("IndiaTaxStatutoryParameter", Schema = "pay")]
public class IndiaTaxStatutoryParameter
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long GlobalTaxRuleSetVersionId { get; set; }
    [StringLength(20)] public string TaxRegimeCode { get; set; } = "";
    [StringLength(80)] public string LegalFrameworkCode { get; set; } = "";
    [StringLength(80)] public string? WithholdingSection { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal StandardDeductionAmount { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal? RebateMaxIncome { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal? RebateMaxAmount { get; set; }
    [StringLength(80)] public string? RebateSectionRef { get; set; }
    [Column(TypeName = "decimal(9,4)")] public decimal CessPercent { get; set; }
    public string? SurchargeJson { get; set; }
    public string? MarginalReliefJson { get; set; }
    public bool IsDefaultRegime { get; set; }
    [StringLength(500)] public string? SourceUrl { get; set; }
    [StringLength(500)] public string? LegalReference { get; set; }
    public bool RequiresCaReview { get; set; } = true;
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}

[Table("IndiaTaxDeductionCategory", Schema = "pay")]
public class IndiaTaxDeductionCategory
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long GlobalTaxRuleSetVersionId { get; set; }
    [StringLength(40)] public string CategoryCode { get; set; } = "";
    [StringLength(150)] public string Name { get; set; } = "";
    [StringLength(120)] public string? StatutoryReference { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal? MaxAmount { get; set; }
    public bool AppliesToNewRegime { get; set; }
    public bool AppliesToOldRegime { get; set; } = true;
    [StringLength(40)] public string CalculationMethod { get; set; } = "ApprovedAmountCap";
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}

[Table("EmployeeTaxElectionV2", Schema = "pay")]
public class EmployeeTaxElectionV2
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long EmployeeId { get; set; }
    [StringLength(40)] public string TaxPeriodCode { get; set; } = "";
    [StringLength(20)] public string TaxRegimeCode { get; set; } = "";
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    [StringLength(30)] public string Status { get; set; } = "Active";
    [StringLength(1000)] public string? Notes { get; set; }
    public long? CreatedBy { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}

[Table("EmployeeTaxDeclarationV2", Schema = "pay")]
public class EmployeeTaxDeclarationV2
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long EmployeeId { get; set; }
    [StringLength(40)] public string TaxPeriodCode { get; set; } = "";
    [StringLength(20)] public string TaxRegimeCode { get; set; } = "";
    [StringLength(30)] public string Status { get; set; } = "Draft";
    public DateTime? SubmittedAt { get; set; }
    public long? ReviewedBy { get; set; }
    public DateTime? ReviewedAt { get; set; }
    [StringLength(1000)] public string? ReviewNotes { get; set; }
    public long? CreatedBy { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}

[Table("EmployeeTaxDeclarationItemV2", Schema = "pay")]
public class EmployeeTaxDeclarationItemV2
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long DeclarationId { get; set; }
    [StringLength(40)] public string CategoryCode { get; set; } = "";
    [StringLength(120)] public string? StatutoryReference { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal DeclaredAmount { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal? ApprovedAmount { get; set; }
    [StringLength(200)] public string? EvidenceRef { get; set; }
    [StringLength(30)] public string Status { get; set; } = "Declared";
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}

[Table("EmployeePreviousEmployerTaxV2", Schema = "pay")]
public class EmployeePreviousEmployerTaxV2
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long EmployeeId { get; set; }
    [StringLength(40)] public string TaxPeriodCode { get; set; } = "";
    [StringLength(200)] public string EmployerName { get; set; } = "";
    [Column(TypeName = "decimal(18,2)")] public decimal TaxableSalary { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal TaxDeducted { get; set; }
    [StringLength(200)] public string? EvidenceRef { get; set; }
    [StringLength(30)] public string Status { get; set; } = "Submitted";
    public long? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}

[Table("IndiaTaxCalculationSnapshotV2", Schema = "pay")]
public class IndiaTaxCalculationSnapshotV2
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long EmployeeId { get; set; }
    [StringLength(40)] public string TaxPeriodCode { get; set; } = "";
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public Guid? RuleSetVersionPublicId { get; set; }
    [StringLength(20)] public string TaxRegimeCode { get; set; } = "";
    public bool IsPreview { get; set; } = true;
    [Column(TypeName = "decimal(18,2)")] public decimal PeriodWithholding { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal AnnualLiability { get; set; }
    public string? TraceJson { get; set; }
    public string? ResultJson { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}

[Table("IndiaTaxShadowComparison", Schema = "pay")]
public class IndiaTaxShadowComparison
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long EmployeeId { get; set; }
    [StringLength(40)] public string TaxPeriodCode { get; set; } = "";
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal V1PeriodWithholding { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal V2PeriodWithholding { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal DifferenceAmount { get; set; }
    [Column(TypeName = "decimal(18,6)")] public decimal? DifferencePercent { get; set; }
    [StringLength(2000)] public string? Explanation { get; set; }
    public Guid? RuleSetVersionPublicId { get; set; }
    [StringLength(40)] public string ValidationStatus { get; set; } = "";
    public string? ComparisonJson { get; set; }
    public long? CreatedBy { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}
