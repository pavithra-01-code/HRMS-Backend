#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("InductionChecklist", Schema = "onb")]
[Index("CompanyId", "EmployeeId", Name = "IX_onb_InductionChecklist_EmployeeId")]
[Index("CompanyId", "Status", Name = "IX_onb_InductionChecklist_Status")]
[Index("PublicId", Name = "UX_onb_InductionChecklist_PublicId", IsUnique = true)]
public partial class InductionChecklist
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(40)]
    public string ChecklistNumber { get; set; } = null!;

    public long EmployeeId { get; set; }

    public long? OnboardingId { get; set; }

    public long? OfferLetterId { get; set; }

    public long? InductionChecklistTemplateId { get; set; }

    public long? OwnerUserId { get; set; }

    [StringLength(30)]
    public string EventType { get; set; } = null!;

    public DateOnly StartDate { get; set; }

    public DateOnly? DueDate { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    [Precision(3)]
    public DateTime? CompletedDate { get; set; }

    public long? CompletedByUserId { get; set; }

    [Precision(3)]
    public DateTime? CancelledDate { get; set; }

    public long? CancelledByUserId { get; set; }

    [StringLength(1000)]
    public string? CancelReason { get; set; }

    [StringLength(1000)]
    public string? Remarks { get; set; }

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

    [ForeignKey("CancelledByUserId")]
    [InverseProperty("InductionChecklistCancelledByUsers")]
    public virtual User? CancelledByUser { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("InductionChecklists")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("CompletedByUserId")]
    [InverseProperty("InductionChecklistCompletedByUsers")]
    public virtual User? CompletedByUser { get; set; }

    [ForeignKey("EmployeeId")]
    [InverseProperty("InductionChecklists")]
    public virtual Employee Employee { get; set; } = null!;

    [InverseProperty("InductionChecklist")]
    public virtual ICollection<InductionChecklistHistory> InductionChecklistHistories { get; set; } = new List<InductionChecklistHistory>();

    [InverseProperty("InductionChecklist")]
    public virtual ICollection<InductionChecklistItem> InductionChecklistItems { get; set; } = new List<InductionChecklistItem>();

    [ForeignKey("InductionChecklistTemplateId")]
    [InverseProperty("InductionChecklists")]
    public virtual InductionChecklistTemplate? InductionChecklistTemplate { get; set; }

    [ForeignKey("OfferLetterId")]
    [InverseProperty("InductionChecklists")]
    public virtual OfferLetter? OfferLetter { get; set; }

    [ForeignKey("OnboardingId")]
    [InverseProperty("InductionChecklists")]
    public virtual Onboarding? Onboarding { get; set; }

    [ForeignKey("OwnerUserId")]
    [InverseProperty("InductionChecklistOwnerUsers")]
    public virtual User? OwnerUser { get; set; }
}
