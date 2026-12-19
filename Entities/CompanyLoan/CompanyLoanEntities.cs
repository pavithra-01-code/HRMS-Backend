#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("LoanPolicy", Schema = "pay")]
public class LoanPolicy
{
    [Key]
    public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    [StringLength(50)]
    public string PolicyCode { get; set; } = "";
    [StringLength(150)]
    public string Name { get; set; } = "";
    [StringLength(1000)]
    public string? Description { get; set; }
    [StringLength(60)]
    public string LoanType { get; set; } = "CompanyLoan";
    [StringLength(2)]
    public string? CountryCode { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedDate { get; set; }
    public DateTime? ModifiedDate { get; set; }
    public long? ModifiedBy { get; set; }
    public bool IsDeleted { get; set; }
}

[Table("LoanPolicyVersion", Schema = "pay")]
public class LoanPolicyVersion
{
    [Key]
    public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long LoanPolicyId { get; set; }
    public int VersionNo { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal MinAmount { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal? MaxAmount { get; set; }
    [StringLength(40)]
    public string InterestMethod { get; set; } = "InterestFreeEqualPrincipal";
    [Column(TypeName = "decimal(9,6)")]
    public decimal InterestRateAnnual { get; set; }
    public int MinTenureMonths { get; set; } = 1;
    public int MaxTenureMonths { get; set; } = 60;
    [StringLength(20)]
    public string RepaymentFrequency { get; set; } = "Monthly";
    public int GracePeriodDays { get; set; }
    public int PayrollPriority { get; set; } = 100;
    [Column(TypeName = "decimal(18,2)")]
    public decimal? NetPayFloorAmount { get; set; }
    [Column(TypeName = "decimal(9,4)")]
    public decimal? NetPayFloorPercent { get; set; }
    public bool AllowPartialRecovery { get; set; } = true;
    public bool EnablePayrollRecovery { get; set; }
    public bool AllowPartialDisbursement { get; set; }
    public bool AllowEarlyRepayment { get; set; } = true;
    public int? MaxActiveLoansPerEmployee { get; set; }
    public string? ConfigJson { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    [StringLength(30)]
    public string ApprovalStatus { get; set; } = "Draft";
    public DateTime CreatedDate { get; set; }
    public long? CreatedBy { get; set; }
    public long? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public bool IsDeleted { get; set; }
}

[Table("LoanDisbursement", Schema = "pay")]
public class LoanDisbursement
{
    [Key]
    public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long LoanId { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal DisbursedAmount { get; set; }
    public DateOnly DisbursedOn { get; set; }
    public long? ConfirmedByUserId { get; set; }
    [StringLength(100)]
    public string? Reference { get; set; }
    [StringLength(40)]
    public string? PaymentMethod { get; set; }
    [StringLength(100)]
    public string? PaymentReference { get; set; }
    [StringLength(500)]
    public string? DocumentUrl { get; set; }
    [StringLength(120)]
    public string? IdempotencyKey { get; set; }
    [StringLength(1000)]
    public string? Notes { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}

[Table("LoanRepaymentPlan", Schema = "pay")]
public class LoanRepaymentPlan
{
    [Key]
    public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long LoanId { get; set; }
    public long? LoanPolicyVersionId { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal Principal { get; set; }
    [StringLength(40)]
    public string InterestMethod { get; set; } = "InterestFreeEqualPrincipal";
    [Column(TypeName = "decimal(9,6)")]
    public decimal InterestRateAnnual { get; set; }
    public int TenureMonths { get; set; }
    public DateOnly FirstDeductionDate { get; set; }
    [StringLength(30)]
    public string Status { get; set; } = "Active";
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}

[Table("LoanRepaymentSchedule", Schema = "pay")]
public class LoanRepaymentSchedule
{
    [Key]
    public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long LoanRepaymentPlanId { get; set; }
    public int InstallmentNumber { get; set; }
    public DateOnly DueDate { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal PrincipalDue { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal InterestDue { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalDue { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal ClosingPrincipal { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal PrincipalRecovered { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal InterestRecovered { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal DeferredAmount { get; set; }
    [StringLength(200)]
    public string? RecoveryReason { get; set; }
    [StringLength(30)]
    public string Status { get; set; } = "Scheduled";
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}

[Table("LoanRepaymentTransaction", Schema = "pay")]
[Index(nameof(CompanyId), nameof(IdempotencyKey), Name = "UX_pay_LoanRepaymentTxn_Idem", IsUnique = true)]
public class LoanRepaymentTransaction
{
    [Key]
    public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long LoanId { get; set; }
    public long? LoanRepaymentScheduleId { get; set; }
    public long? PayrollRunId { get; set; }
    public long? PayrollLineId { get; set; }
    [StringLength(30)]
    public string PayrollSource { get; set; } = "V1";
    public long? GpPayrollRunId { get; set; }
    public long? GpPayrollRunLineId { get; set; }
    [StringLength(30)]
    public string TransactionType { get; set; } = "Recovery";
    [Column(TypeName = "decimal(18,2)")]
    public decimal PrincipalAmount { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal InterestAmount { get; set; }
    [StringLength(120)]
    public string IdempotencyKey { get; set; } = "";
    public DateOnly? TransactionDate { get; set; }
    public DateTime PostedAt { get; set; }
    public long? CreatedBy { get; set; }
    public long? ApprovedBy { get; set; }
    public long? ReversalOfTransactionId { get; set; }
    [StringLength(1000)]
    public string? Remarks { get; set; }
    [StringLength(100)]
    public string? PaymentReference { get; set; }
    public bool IsDeleted { get; set; }
}

[Table("LoanBalanceLedger", Schema = "pay")]
public class LoanBalanceLedger
{
    [Key]
    public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long LoanId { get; set; }
    [StringLength(30)]
    public string EntryType { get; set; } = "Disbursement";
    [Column(TypeName = "decimal(18,2)")]
    public decimal PrincipalDelta { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal InterestDelta { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal RunningPrincipal { get; set; }
    public long? RelatedTransactionId { get; set; }
    public DateTime CreatedDate { get; set; }
    public long? CreatedBy { get; set; }
    public bool IsDeleted { get; set; }
}

[Table("LoanPayrollAllocation", Schema = "pay")]
public class LoanPayrollAllocation
{
    [Key]
    public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long LoanId { get; set; }
    public long? LoanRepaymentScheduleId { get; set; }
    public long PayrollRunId { get; set; }
    public long PayrollLineId { get; set; }
    [StringLength(30)]
    public string PayrollSource { get; set; } = "V1";
    public long? GpPayrollRunId { get; set; }
    public long? GpPayrollRunLineId { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal AllocatedAmount { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal? ScheduledDue { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal? DeferredAmount { get; set; }
    [StringLength(60)]
    public string? ReasonCode { get; set; }
    public bool IsPreview { get; set; } = true;
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}

[Table("LoanApprovalHistory", Schema = "pay")]
public class LoanApprovalHistory
{
    [Key]
    public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long LoanId { get; set; }
    [StringLength(40)]
    public string Action { get; set; } = "";
    public long? ActorUserId { get; set; }
    [StringLength(1000)]
    public string? Notes { get; set; }
    public DateTime CreatedDate { get; set; }
}

[Table("CompanyLoanFeatureActivation", Schema = "pay")]
public class CompanyLoanFeatureActivation
{
    [Key]
    public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public bool FeatureEnabled { get; set; }
    public long? AuthorizedByUserId { get; set; }
    public DateTime? AuthorizedAt { get; set; }
    [StringLength(500)]
    public string? Notes { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}

[Table("LoanRestructureHistory", Schema = "pay")]
public class LoanRestructureHistory
{
    [Key]
    public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long LoanId { get; set; }
    public long? PriorPlanId { get; set; }
    public long? NewPlanId { get; set; }
    [StringLength(1000)]
    public string? Reason { get; set; }
    public long? ActorUserId { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}
