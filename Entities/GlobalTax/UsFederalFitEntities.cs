#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities;

[Table("UsFitWithholdingTableSet", Schema = "pay")]
public class UsFitWithholdingTableSet
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long? CompanyId { get; set; }
    public long? GlobalTaxRuleSetVersionId { get; set; }
    public int TaxYear { get; set; }
    [StringLength(40)] public string PublicationCode { get; set; } = "Pub15-T";
    [StringLength(40)] public string PublicationVersion { get; set; } = "";
    [StringLength(500)] public string SourceUrl { get; set; } = "";
    public DateTime RetrievedAt { get; set; }
    [StringLength(30)] public string ApprovalStatus { get; set; } = "Draft";
    public bool RequiresIrsReview { get; set; } = true;
    [Column(TypeName = "decimal(18,2)")] public decimal StandardDeductionMfj { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal StandardDeductionOther { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal LegacyAllowanceAmount { get; set; } = 4300m;
    [Column(TypeName = "decimal(9,4)")] public decimal OptionalFlatSupplementalRatePercent { get; set; } = 22m;
    [Column(TypeName = "decimal(9,4)")] public decimal MandatoryFlatSupplementalRatePercent { get; set; } = 37m;
    [Column(TypeName = "decimal(18,2)")] public decimal? MandatoryFlatThresholdYtd { get; set; }
    public string TablesJson { get; set; } = "[]";
    public string? NraAdjustmentJson { get; set; }
    [StringLength(1000)] public string? Notes { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}

[Table("EmployeeFormW4", Schema = "pay")]
public class EmployeeFormW4
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long EmployeeId { get; set; }
    public int TaxYear { get; set; }
    [StringLength(20)] public string FormVersion { get; set; } = "2026";
    [StringLength(40)] public string FilingStatus { get; set; } = "";
    public bool MultipleJobsStep2 { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal Step3CreditsAnnual { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal Step4aOtherIncomeAnnual { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal Step4bDeductionsAnnual { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal Step4cExtraWithholdingPerPeriod { get; set; }
    public bool ClaimExemption { get; set; }
    public int? ExemptionTaxYear { get; set; }
    public bool IsNonresidentAlien { get; set; }
    public int? LegacyAllowances { get; set; }
    [StringLength(4)] public string? SsnLast4 { get; set; }
    [StringLength(100)] public string? SsnReferenceToken { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    [StringLength(30)] public string Status { get; set; } = "Draft";
    public bool EmployeeCertified { get; set; }
    public bool PerjuryDeclarationAccepted { get; set; }
    [StringLength(200)] public string? SignatureEvidenceRef { get; set; }
    public string? SnapshotJson { get; set; }
    public Guid? SupersedesPublicId { get; set; }
    public long? AcceptedBy { get; set; }
    public DateTime? AcceptedAt { get; set; }
    public long? CreatedBy { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}

[Table("UsFitEarningTreatment", Schema = "pay")]
public class UsFitEarningTreatment
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    [StringLength(50)] public string ComponentCode { get; set; } = "";
    [StringLength(40)] public string TreatmentCode { get; set; } = "FitTaxable";
    [Column(TypeName = "decimal(9,4)")] public decimal? TaxablePercent { get; set; }
    [StringLength(200)] public string? SourceReference { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    [StringLength(30)] public string ApprovalStatus { get; set; } = "Draft";
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}

[Table("UsFitCalculationSnapshot", Schema = "pay")]
public class UsFitCalculationSnapshot
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long EmployeeId { get; set; }
    public int TaxYear { get; set; }
    [StringLength(20)] public string PayFrequency { get; set; } = "";
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public Guid? TableSetPublicId { get; set; }
    public Guid? W4PublicId { get; set; }
    public bool IsPreview { get; set; } = true;
    [Column(TypeName = "decimal(18,2)")] public decimal PeriodWithholding { get; set; }
    public string? TraceJson { get; set; }
    public string? ResultJson { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}
