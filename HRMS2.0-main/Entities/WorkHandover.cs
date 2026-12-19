#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("WorkHandover", Schema = "ofb")]
[Index("PublicId", Name = "UX_ofb_WorkHandover_PublicId", IsUnique = true)]
public partial class WorkHandover
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long OffboardingId { get; set; }

    [StringLength(40)]
    public string Status { get; set; } = null!;

    [StringLength(40)]
    public string HandoverStatus { get; set; } = null!;

    [Precision(3)]
    public DateTime? InitiatedDate { get; set; }

    [Precision(3)]
    public DateTime? ConfirmedDate { get; set; }

    public long? ConfirmedByUserId { get; set; }

    [StringLength(2000)]
    public string? ConfirmedRemarks { get; set; }

    [StringLength(2000)]
    public string? Remarks { get; set; }

    public long? RecipientEmployeeId { get; set; }

    [StringLength(2000)]
    public string? PlanNotes { get; set; }

    public long? PlanFileStorageId { get; set; }

    [Precision(3)]
    public DateTime? PlanSubmittedDate { get; set; }

    public long? PlanSubmittedByUserId { get; set; }

    [Precision(3)]
    public DateTime? ManagerReviewedDate { get; set; }

    public long? ManagerReviewedByUserId { get; set; }

    [StringLength(2000)]
    public string? ManagerRemarks { get; set; }

    [Precision(3)]
    public DateTime? WorkTransferDate { get; set; }

    public long? WorkTransferByUserId { get; set; }

    [StringLength(2000)]
    public string? WorkTransferRemarks { get; set; }

    [StringLength(40)]
    public string ClientTransferStatus { get; set; } = null!;

    [StringLength(2000)]
    public string? ClientTransferRemarks { get; set; }

    [StringLength(2000)]
    public string? CriticalSystems { get; set; }

    [StringLength(2000)]
    public string? PendingApprovals { get; set; }

    [StringLength(2000)]
    public string? KeyContacts { get; set; }

    [StringLength(500)]
    public string? DocsLocation { get; set; }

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
    [InverseProperty("WorkHandovers")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("ConfirmedByUserId")]
    [InverseProperty("WorkHandoverConfirmedByUsers")]
    public virtual User? ConfirmedByUser { get; set; }

    [ForeignKey("ManagerReviewedByUserId")]
    [InverseProperty("WorkHandoverManagerReviewedByUsers")]
    public virtual User? ManagerReviewedByUser { get; set; }

    [ForeignKey("OffboardingId")]
    [InverseProperty("WorkHandovers")]
    public virtual Offboarding Offboarding { get; set; } = null!;

    [ForeignKey("PlanFileStorageId")]
    [InverseProperty("WorkHandovers")]
    public virtual FileStorage? PlanFileStorage { get; set; }

    [ForeignKey("PlanSubmittedByUserId")]
    [InverseProperty("WorkHandoverPlanSubmittedByUsers")]
    public virtual User? PlanSubmittedByUser { get; set; }

    [ForeignKey("RecipientEmployeeId")]
    [InverseProperty("WorkHandovers")]
    public virtual Employee? RecipientEmployee { get; set; }

    [InverseProperty("WorkHandover")]
    public virtual ICollection<WorkHandoverItem> WorkHandoverItems { get; set; } = new List<WorkHandoverItem>();

    [ForeignKey("WorkTransferByUserId")]
    [InverseProperty("WorkHandoverWorkTransferByUsers")]
    public virtual User? WorkTransferByUser { get; set; }
}
