#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("InductionChecklistItem", Schema = "onb")]
[Index("CompanyId", "AssignedToUserId", "Status", Name = "IX_onb_InductionChecklistItem_AssignedToUserId_Status")]
[Index("CompanyId", "InductionChecklistId", "SortOrder", Name = "IX_onb_InductionChecklistItem_InductionChecklistId_SortOrder")]
[Index("PublicId", Name = "UX_onb_InductionChecklistItem_PublicId", IsUnique = true)]
public partial class InductionChecklistItem
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long InductionChecklistId { get; set; }

    public long? TemplateItemId { get; set; }

    [StringLength(50)]
    public string? ItemCode { get; set; }

    [StringLength(200)]
    public string TaskName { get; set; } = null!;

    [StringLength(1000)]
    public string? Description { get; set; }

    [StringLength(30)]
    public string Stage { get; set; } = null!;

    [StringLength(30)]
    public string TaskType { get; set; } = null!;

    [StringLength(30)]
    public string Category { get; set; } = null!;

    [StringLength(60)]
    public string AssignedRole { get; set; } = null!;

    public long? AssignedDepartmentId { get; set; }

    public long? AssignedToUserId { get; set; }

    public DateOnly? DueDate { get; set; }

    public int SortOrder { get; set; }

    [StringLength(20)]
    public string Priority { get; set; } = null!;

    [StringLength(30)]
    public string Status { get; set; } = null!;

    public bool IsMandatory { get; set; }

    public bool RequiresEvidence { get; set; }

    public bool RequiresVerification { get; set; }

    [StringLength(30)]
    public string VerificationStatus { get; set; } = null!;

    [StringLength(30)]
    public string? EvidenceType { get; set; }

    public long? EvidenceFileId { get; set; }

    [Precision(3)]
    public DateTime? CompletedDate { get; set; }

    public long? CompletedByUserId { get; set; }

    [StringLength(60)]
    public string? LinkedModule { get; set; }

    public Guid? LinkedEntityPublicId { get; set; }

    [StringLength(100)]
    public string? AutoCompleteRule { get; set; }

    [StringLength(50)]
    public string? DependencyItemCode { get; set; }

    [StringLength(40)]
    public string DueDateBasis { get; set; } = null!;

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

    [ForeignKey("AssignedDepartmentId")]
    [InverseProperty("InductionChecklistItems")]
    public virtual Department? AssignedDepartment { get; set; }

    [ForeignKey("AssignedToUserId")]
    [InverseProperty("InductionChecklistItemAssignedToUsers")]
    public virtual User? AssignedToUser { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("InductionChecklistItems")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("CompletedByUserId")]
    [InverseProperty("InductionChecklistItemCompletedByUsers")]
    public virtual User? CompletedByUser { get; set; }

    [ForeignKey("EvidenceFileId")]
    [InverseProperty("InductionChecklistItems")]
    public virtual FileStorage? EvidenceFile { get; set; }

    [ForeignKey("InductionChecklistId")]
    [InverseProperty("InductionChecklistItems")]
    public virtual InductionChecklist InductionChecklist { get; set; } = null!;

    [InverseProperty("InductionChecklistItem")]
    public virtual ICollection<InductionChecklistHistory> InductionChecklistHistories { get; set; } = new List<InductionChecklistHistory>();

    [ForeignKey("TemplateItemId")]
    [InverseProperty("InductionChecklistItems")]
    public virtual InductionChecklistTemplateItem? TemplateItem { get; set; }
}
