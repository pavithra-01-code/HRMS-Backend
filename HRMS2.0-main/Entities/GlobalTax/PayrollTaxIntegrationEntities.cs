#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities;

[Table("PayrollTaxIntegrationRun", Schema = "tax")]
public class PayrollTaxIntegrationRun
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public Guid? PayrollRunPublicId { get; set; }
    public long? PayrollRunId { get; set; }
    [StringLength(3)] public string CountryCode { get; set; } = "";
    [StringLength(40)] public string? JurisdictionCode { get; set; }
    [StringLength(30)] public string? TaxYear { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    [StringLength(30)] public string IntegrationMode { get; set; } = "Parallel";
    [StringLength(40)] public string Status { get; set; } = "Draft";
    [StringLength(80)] public string? TaxPackCode { get; set; }
    [StringLength(40)] public string? TaxPackVersion { get; set; }
    [StringLength(40)] public string TaxPackLegalStatus { get; set; } = "Unvalidated";
    public Guid? RuleVersionPublicId { get; set; }
    public Guid? ConfigSnapshotPublicId { get; set; }
    public bool AffectsNetPay { get; set; }
    public int EmployeeCount { get; set; }
    public int SuccessCount { get; set; }
    public int FailureCount { get; set; }
    [StringLength(60)] public string? ErrorCode { get; set; }
    [StringLength(2000)] public string? ErrorMessage { get; set; }
    public DateTime? StartedDate { get; set; }
    public DateTime? CompletedDate { get; set; }
    public long? RequestedBy { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
    [Timestamp] public byte[] VersionNo { get; set; } = null!;
}

[Table("PayrollTaxIntegrationEmployee", Schema = "tax")]
public class PayrollTaxIntegrationEmployee
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public Guid IntegrationRunPublicId { get; set; }
    public long EmployeeId { get; set; }
    [StringLength(50)] public string? EmployeeCode { get; set; }
    [StringLength(200)] public string? EmployeeName { get; set; }
    [StringLength(3)] public string CountryCode { get; set; } = "";
    public decimal? ExistingTdsWithheld { get; set; }
    public decimal? GlobalTaxableIncome { get; set; }
    public decimal? GlobalTaxLiability { get; set; }
    public decimal? GlobalTaxWithheld { get; set; }
    public decimal? DifferenceAmount { get; set; }
    [StringLength(60)] public string? DifferenceClass { get; set; }
    public Guid? CalculationPublicId { get; set; }
    public Guid? CalcSnapshotPublicId { get; set; }
    public Guid? RuleVersionPublicId { get; set; }
    public Guid? ConfigSnapshotPublicId { get; set; }
    [StringLength(80)] public string? StrategyCode { get; set; }
    [StringLength(40)] public string Status { get; set; } = "Pending";
    [StringLength(40)] public string? ReconciliationStatus { get; set; }
    [StringLength(60)] public string? ErrorCode { get; set; }
    [StringLength(2000)] public string? ErrorMessage { get; set; }
    public string? TraceSummary { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
    [Timestamp] public byte[] VersionNo { get; set; } = null!;
}

[Table("PayrollTaxActivation", Schema = "tax")]
public class PayrollTaxActivation
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    [StringLength(3)] public string CountryCode { get; set; } = "";
    [StringLength(40)] public string? JurisdictionCode { get; set; }
    [StringLength(80)] public string? TaxPackCode { get; set; }
    [StringLength(40)] public string? TaxPackVersion { get; set; }
    [StringLength(40)] public string TaxPackLegalStatus { get; set; } = "Unvalidated";
    [StringLength(30)] public string ActivationMode { get; set; } = "Parallel";
    [StringLength(40)] public string LifecycleStatus { get; set; } = "NotEligible";
    public bool FeatureWithholdingEnabled { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string? ReadinessJson { get; set; }
    public bool ReadinessPassed { get; set; }
    public long? RequestedBy { get; set; }
    public DateTime? RequestedDate { get; set; }
    public long? ApprovedBy { get; set; }
    public DateTime? ApprovedDate { get; set; }
    public long? RejectedBy { get; set; }
    public DateTime? RejectedDate { get; set; }
    [StringLength(1000)] public string? RejectionReason { get; set; }
    public long? ActivatedBy { get; set; }
    public DateTime? ActivatedDate { get; set; }
    public long? SuspendedBy { get; set; }
    public DateTime? SuspendedDate { get; set; }
    public long? DeactivatedBy { get; set; }
    public DateTime? DeactivatedDate { get; set; }
    public long? RollbackBy { get; set; }
    public DateTime? RollbackDate { get; set; }
    [StringLength(1000)] public string? Reason { get; set; }
    public DateTime CreatedDate { get; set; }
    public DateTime? ModifiedDate { get; set; }
    public bool IsDeleted { get; set; }
    [Timestamp] public byte[] VersionNo { get; set; } = null!;
}

[Table("PayrollTaxUatSession", Schema = "tax")]
public class PayrollTaxUatSession
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    [StringLength(3)] public string CountryCode { get; set; } = "";
    [StringLength(30)] public string? TaxYear { get; set; }
    public Guid? PayrollRunPublicId { get; set; }
    public long? PayrollRunId { get; set; }
    public Guid? IntegrationRunPublicId { get; set; }
    [StringLength(40)] public string Status { get; set; } = "Draft";
    [StringLength(40)] public string? TaxPackVersion { get; set; }
    public Guid? ConfigSnapshotPublicId { get; set; }
    [StringLength(2000)] public string? Notes { get; set; }
    public long? CreatedBy { get; set; }
    public DateTime CreatedDate { get; set; }
    public long? ApprovedBy { get; set; }
    public DateTime? ApprovedDate { get; set; }
    public long? RejectedBy { get; set; }
    public DateTime? RejectedDate { get; set; }
    [StringLength(1000)] public string? RejectionReason { get; set; }
    public DateTime? CompletedDate { get; set; }
    public bool IsDeleted { get; set; }
    [Timestamp] public byte[] VersionNo { get; set; } = null!;
}

[Table("PayrollTaxIntegrationAudit", Schema = "tax")]
public class PayrollTaxIntegrationAudit
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long? CompanyId { get; set; }
    [StringLength(60)] public string EntityType { get; set; } = "";
    public Guid? EntityPublicId { get; set; }
    [StringLength(60)] public string Action { get; set; } = "";
    public string? PreviousJson { get; set; }
    public string? NewJson { get; set; }
    [StringLength(2000)] public string? Notes { get; set; }
    public long? ChangedBy { get; set; }
    public DateTime ChangedDate { get; set; }
}
