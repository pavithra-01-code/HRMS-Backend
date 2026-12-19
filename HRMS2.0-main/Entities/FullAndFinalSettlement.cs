#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("FullAndFinalSettlement", Schema = "ofb")]
[Index("PublicId", Name = "UX_ofb_FullAndFinalSettlement_PublicId", IsUnique = true)]
public partial class FullAndFinalSettlement
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long OffboardingId { get; set; }

    public DateOnly SettlementDate { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal GrossAmount { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal DeductionAmount { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal NetAmount { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    [Precision(3)]
    public DateTime? ProcessedDate { get; set; }

    public long? ProcessedByUserId { get; set; }

    [StringLength(100)]
    public string? PaymentReference { get; set; }

    /// <summary>Phase 6F: BankTransfer / NEFT / RTGS / IMPS / Cheque / Other.</summary>
    [StringLength(30)]
    public string? PaymentMode { get; set; }

    public DateOnly? PaymentDate { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? PaidAmount { get; set; }

    [Precision(3)]
    public DateTime? PaidAt { get; set; }

    public long? PaidByUserId { get; set; }

    [StringLength(1000)]
    public string? PaymentRemarks { get; set; }

    public long? PaymentEvidenceFileStorageId { get; set; }

    [StringLength(1000)]
    public string? Remarks { get; set; }

    /// <summary>Serialized settlement line items (earnings / deductions).</summary>
    public string? LinesJson { get; set; }

    /// <summary>Phase 6C: immutable JSON snapshot of payroll-engine inputs/outputs for pending_salary.</summary>
    public string? CalculationSnapshotJson { get; set; }

    [Precision(3)]
    public DateTime? CalculatedAt { get; set; }

    public long? CalculatedByUserId { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    [Precision(3)]
    public DateTime? DeletedDate { get; set; }

    public long? DeletedBy { get; set; }

    public bool IsDeleted { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("FullAndFinalSettlements")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("OffboardingId")]
    [InverseProperty("FullAndFinalSettlements")]
    public virtual Offboarding Offboarding { get; set; } = null!;

    [ForeignKey("ProcessedByUserId")]
    [InverseProperty("FullAndFinalSettlements")]
    public virtual User? ProcessedByUser { get; set; }

    [ForeignKey("CalculatedByUserId")]
    public virtual User? CalculatedByUser { get; set; }

    [ForeignKey("PaidByUserId")]
    public virtual User? PaidByUser { get; set; }

    [ForeignKey("PaymentEvidenceFileStorageId")]
    public virtual FileStorage? PaymentEvidenceFileStorage { get; set; }
}
