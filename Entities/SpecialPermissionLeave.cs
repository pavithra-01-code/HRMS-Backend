#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("SplPolicy", Schema = "lve")]
[Index("PublicId", Name = "UX_lve_SplPolicy_PublicId", IsUnique = true)]
public class SplPolicy
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long? BranchId { get; set; }

    public long? LeaveTypeId { get; set; }

    public bool IsEnabled { get; set; } = true;

    [StringLength(120)]
    public string LeaveName { get; set; } = "Special Permission Leave";

    [StringLength(30)]
    public string LeaveCode { get; set; } = "SPL";

    [StringLength(1000)]
    public string? Description { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = "Active";

    public DateOnly EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    public short LeaveYear { get; set; }

    [StringLength(500)]
    public string? ApplicableCategoriesCsv { get; set; }

    // Leadership eligibility rules
    public bool EnableSalaryStructureEligibility { get; set; } = true;

    public bool EnableManualLeaderEligibility { get; set; } = true;

    public bool EnableAutoEligibilityValidation { get; set; } = true;

    public bool AllowHrEligibilityOverride { get; set; } = true;

    // Entitlement configuration
    [StringLength(30)]
    public string EntitlementMethod { get; set; } = "Individual"; // Fixed | Individual | Manual

    [Column(TypeName = "decimal(10, 2)")]
    public decimal? FixedEntitlementDays { get; set; }

    [StringLength(30)]
    public string RenewalFrequency { get; set; } = "Annual"; // Annual | None | Custom

    public bool AnnualRenewalEnabled { get; set; } = true;

    public DateOnly? EntitlementEffectiveDate { get; set; }

    public DateOnly? EntitlementExpiryDate { get; set; }

    public bool CarryForwardEnabled { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal? MaxCarryForwardDays { get; set; }

    [StringLength(40)]
    public string ExpiryHandling { get; set; } = "Lapse"; // Lapse | CarryForwardWithCap

    [Column(TypeName = "decimal(10, 2)")]
    public decimal? MaxEntitlementDays { get; set; }

    public bool AllowAdditionalGrants { get; set; } = true;

    public bool AllowNegativeBalance { get; set; }

    // Transfer configuration
    public bool TransfersEnabled { get; set; } = true;

    public bool AllowTransferToAnyActiveEmployee { get; set; } = true;

    [StringLength(1000)]
    public string? AllowedRecipientDepartmentIdsCsv { get; set; }

    [StringLength(500)]
    public string? AllowedRecipientCategoriesCsv { get; set; }

    public bool AllowMultipleTransfers { get; set; } = true;

    [Column(TypeName = "decimal(10, 2)")]
    public decimal? MaxDaysPerTransfer { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal? MaxCumulativeDaysPerRecipient { get; set; }

    public bool AllowPartialDayTransfer { get; set; } = true;

    [Column(TypeName = "decimal(10, 2)")]
    public decimal MinTransferableUnit { get; set; } = 0.5m;

    public bool RequireTransferReason { get; set; } = true;

    public bool RequireTransferRemarks { get; set; }

    public bool RequireTransferApproval { get; set; }

    public bool AllowTransferCancellation { get; set; } = true;

    public bool AllowTransferReversal { get; set; } = true;

    public bool AllowSelfTransfer { get; set; }

    public bool AllowRecipientRedistribution { get; set; }

    // Approval configuration
    [StringLength(40)]
    public string TransferApprovalMode { get; set; } = "NoApproval"; // NoApproval | HrOrSuperAdmin | ConfiguredHierarchy

    [StringLength(40)]
    public string LeaveApplicationApprovalMode { get; set; } = "ExistingWorkflow"; // ExistingWorkflow | GrantingLeader | HrOrSuperAdmin | ConfiguredHierarchy

    public int ConfigurationVersion { get; set; } = 1;

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public bool IsDeleted { get; set; }
}

[Table("SplPolicySalaryStructure", Schema = "lve")]
public class SplPolicySalaryStructure
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public long PolicyId { get; set; }

    public long SalaryStructureId { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    public bool IsDeleted { get; set; }
}

[Table("SplLeadershipEligibility", Schema = "lve")]
[Index("PublicId", Name = "UX_lve_SplLeadershipEligibility_PublicId", IsUnique = true)]
public class SplLeadershipEligibility
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long PolicyId { get; set; }

    public long EmployeeId { get; set; }

    [StringLength(30)]
    public string SourceType { get; set; } = "Manual"; // Manual | SalaryStructure | Override

    [Column(TypeName = "decimal(10, 2)")]
    public decimal? IndividualEntitlementDays { get; set; }

    public bool IsHrOverride { get; set; }

    [StringLength(500)]
    public string? OverrideReason { get; set; }

    public DateOnly EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    public bool IsActive { get; set; } = true;

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public bool IsDeleted { get; set; }
}

[Table("SplLeaderEntitlement", Schema = "lve")]
[Index("PublicId", Name = "UX_lve_SplLeaderEntitlement_PublicId", IsUnique = true)]
public class SplLeaderEntitlement
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long PolicyId { get; set; }

    public long EmployeeId { get; set; }

    public short LeaveYear { get; set; }

    [StringLength(30)]
    public string GrantType { get; set; } = "Manual"; // Fixed | Individual | Manual | Additional

    [Column(TypeName = "decimal(10, 2)")]
    public decimal GrantedDays { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal CarriedForwardDays { get; set; }

    public DateOnly EffectiveDate { get; set; }

    public DateOnly? ExpiryDate { get; set; }

    [StringLength(500)]
    public string? Remarks { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    public bool IsDeleted { get; set; }
}

[Table("SplBalance", Schema = "lve")]
[Index("PublicId", Name = "UX_lve_SplBalance_PublicId", IsUnique = true)]
public class SplBalance
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long PolicyId { get; set; }

    public long EmployeeId { get; set; }

    public short LeaveYear { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal EntitledDays { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal ReceivedDays { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal TransferredOutDays { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal ReservedDays { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal ConsumedDays { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal ExpiredDays { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal AvailableDays { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    [Timestamp]
    public byte[] VersionNo { get; set; } = null!;
}

[Table("SplTransfer", Schema = "lve")]
[Index("PublicId", Name = "UX_lve_SplTransfer_PublicId", IsUnique = true)]
public class SplTransfer
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long PolicyId { get; set; }

    public short LeaveYear { get; set; }

    public long SourceEmployeeId { get; set; }

    public long RecipientEmployeeId { get; set; }

    /// <summary>Preserves original leadership owner across onward transfers (provenance).</summary>
    public long OriginalOwnerEmployeeId { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal Days { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal ConsumedDays { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal ReservedDays { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal ReversedDays { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal ExpiredDays { get; set; }

    [Precision(3)]
    public DateTime TransferDate { get; set; }

    public DateOnly EffectiveDate { get; set; }

    public DateOnly? ExpiryDate { get; set; }

    [StringLength(500)]
    public string Reason { get; set; } = null!;

    [StringLength(1000)]
    public string? Remarks { get; set; }

    [StringLength(30)]
    public string TransferStatus { get; set; } = "Completed"; // PendingApproval | Completed | Rejected | Cancelled | PartiallyReversed | Reversed

    [StringLength(30)]
    public string ApprovalStatus { get; set; } = "NotRequired"; // NotRequired | Pending | Approved | Rejected

    public long? ApprovedByUserId { get; set; }

    [Precision(3)]
    public DateTime? ApprovedDate { get; set; }

    [StringLength(500)]
    public string? RejectionReason { get; set; }

    [StringLength(120)]
    public string? IdempotencyKey { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public bool IsDeleted { get; set; }
}

[Table("SplTransaction", Schema = "lve")]
[Index("PublicId", Name = "UX_lve_SplTransaction_PublicId", IsUnique = true)]
public class SplTransaction
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long PolicyId { get; set; }

    public short LeaveYear { get; set; }

    public long EmployeeId { get; set; }

    [StringLength(40)]
    public string TransactionType { get; set; } = null!;

    [Column(TypeName = "decimal(10, 2)")]
    public decimal CreditDays { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal DebitDays { get; set; }

    public long? ReferenceTransferId { get; set; }

    public long? ReferenceLeaveRequestId { get; set; }

    public long? OriginalEntitlementOwnerId { get; set; }

    [StringLength(500)]
    public string Description { get; set; } = null!;

    [Precision(3)]
    public DateTime TransactionDate { get; set; }

    public long? CreatedBy { get; set; }
}

[Table("SplAuditLog", Schema = "lve")]
public class SplAuditLog
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(60)]
    public string Action { get; set; } = null!;

    [StringLength(60)]
    public string EntityType { get; set; } = null!;

    public Guid? EntityPublicId { get; set; }

    public string? OldValuesJson { get; set; }

    public string? NewValuesJson { get; set; }

    [StringLength(1000)]
    public string? Remarks { get; set; }

    public long? PerformedByUserId { get; set; }

    [StringLength(150)]
    public string? PerformedByName { get; set; }

    [Precision(3)]
    public DateTime PerformedAt { get; set; }
}
