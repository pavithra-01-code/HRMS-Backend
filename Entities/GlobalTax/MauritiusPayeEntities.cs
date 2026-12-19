#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities;

[Table("MauritiusPayeRuleConfig", Schema = "pay")]
public class MauritiusPayeRuleConfig
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long? CompanyId { get; set; }
    public long? GlobalTaxRuleSetVersionId { get; set; }
    [StringLength(20)] public string IncomeYearCode { get; set; } = "";
    public DateOnly IncomeYearStart { get; set; }
    public DateOnly IncomeYearEnd { get; set; }
    [StringLength(500)] public string SourceUrl { get; set; } = "";
    [StringLength(500)] public string? EdfSourceUrl { get; set; }
    [StringLength(30)] public string ApprovalStatus { get; set; } = "Draft";
    public bool RequiresMraReview { get; set; } = true;
    [Column(TypeName = "decimal(18,2)")] public decimal MonthlyExemptionThreshold { get; set; }
    [Column(TypeName = "decimal(9,4)")] public decimal DirectorFlatRatePercent { get; set; } = 15m;
    [Column(TypeName = "decimal(9,4)")] public decimal DirectorOptionalRatePercent { get; set; } = 20m;
    [Column(TypeName = "decimal(9,4)")] public decimal MissingEdfFlatRatePercent { get; set; } = 15m;
    [Column(TypeName = "decimal(9,4)")] public decimal MissingEdfOptionalRatePercent { get; set; } = 20m;
    [Column(TypeName = "decimal(18,2)")] public decimal FairShareAnnualThreshold { get; set; } = 12_000_000m;
    [Column(TypeName = "decimal(18,2)")] public decimal FairShareMonthlyEmolumentThreshold { get; set; } = 923_077m;
    [Column(TypeName = "decimal(9,4)")] public decimal FairShareRatePercent { get; set; } = 15m;
    public DateOnly FairShareEffectiveFrom { get; set; }
    public DateOnly FairShareEffectiveTo { get; set; }
    public string BracketsJson { get; set; } = "[]";
    public string DependentDeductionsJson { get; set; } = "{}";
    public string? ReliefCapsJson { get; set; }
    [StringLength(2000)] public string? Notes { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}

[Table("EmployeeMauritiusEdf", Schema = "pay")]
public class EmployeeMauritiusEdf
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long EmployeeId { get; set; }
    [StringLength(20)] public string IncomeYearCode { get; set; } = "";
    public bool IsResident { get; set; }
    public bool IsDesignatedEdfEmployer { get; set; } = true;
    [StringLength(4)] public string? NidLast4 { get; set; }
    [StringLength(4)] public string? NcidLast4 { get; set; }
    [StringLength(40)] public string? TanReference { get; set; }
    [StringLength(100)] public string? IdentityReferenceToken { get; set; }
    public int DependentCount { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal DependentDeductionAmount { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal AdditionalRetiredOrDisabled { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal AdditionalTertiaryEducation { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal InterestReliefHousing { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal MedicalInsuranceRelief { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal SolarEnergyInvestment { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal RainwaterHarvesting { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal FastChargerInvestment { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal CharitableDonation { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal PersonalPensionContribution { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal PrivateSchoolFees { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal CarerDeduction { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal OtherReliefsTotal { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal TotalReliefsClaimed { get; set; }
    public bool HasAnyClaim { get; set; }
    [StringLength(30)] public string Status { get; set; } = "Draft";
    public bool EmployeeCertified { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string? SnapshotJson { get; set; }
    public Guid? SupersedesPublicId { get; set; }
    public long? AcceptedBy { get; set; }
    public DateTime? AcceptedAt { get; set; }
    public long? CreatedBy { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}

[Table("MauritiusEmployeeResidency", Schema = "pay")]
public class MauritiusEmployeeResidency
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long EmployeeId { get; set; }
    public bool IsResident { get; set; }
    [StringLength(200)] public string? EvidenceRef { get; set; }
    [StringLength(30)] public string ReviewStatus { get; set; } = "Draft";
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public long? ReviewedBy { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}

[Table("MauritiusPayeEarningTreatment", Schema = "pay")]
public class MauritiusPayeEarningTreatment
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    [StringLength(50)] public string ComponentCode { get; set; } = "";
    [StringLength(40)] public string TreatmentCode { get; set; } = "TaxableEmolument";
    [StringLength(200)] public string? SourceReference { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    [StringLength(30)] public string ApprovalStatus { get; set; } = "Draft";
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}

[Table("MauritiusPayeCalculationSnapshot", Schema = "pay")]
public class MauritiusPayeCalculationSnapshot
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long EmployeeId { get; set; }
    [StringLength(20)] public string IncomeYearCode { get; set; } = "";
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public Guid? RuleConfigPublicId { get; set; }
    public Guid? EdfPublicId { get; set; }
    public bool IsPreview { get; set; } = true;
    [Column(TypeName = "decimal(18,2)")] public decimal PeriodPaye { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal PeriodFairShare { get; set; }
    public string? TraceJson { get; set; }
    public string? ResultJson { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}

[Table("MauritiusPayeReturnExport", Schema = "pay")]
public class MauritiusPayeReturnExport
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public int ReturnYear { get; set; }
    public int ReturnMonth { get; set; }
    [StringLength(20)] public string IncomeYearCode { get; set; } = "";
    public bool IsPreview { get; set; } = true;
    public int RowCount { get; set; }
    public string? CsvContent { get; set; }
    public string? ValidationNotes { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}
