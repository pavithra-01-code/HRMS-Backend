#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("InductionChecklistTemplateItem", Schema = "onb")]
[Index("PublicId", Name = "UX_onb_InductionChecklistTemplateItem_PublicId", IsUnique = true)]
public partial class InductionChecklistTemplateItem
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long InductionChecklistTemplateId { get; set; }

    [StringLength(50)]
    public string ItemCode { get; set; } = null!;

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

    public int? DueOffsetDays { get; set; }

    [StringLength(40)]
    public string DueDateBasis { get; set; } = null!;

    public int SortOrder { get; set; }

    public bool IsMandatory { get; set; }

    public bool RequiresEvidence { get; set; }

    public bool RequiresVerification { get; set; }

    [StringLength(30)]
    public string? EvidenceType { get; set; }

    [StringLength(60)]
    public string? LinkedModule { get; set; }

    [StringLength(100)]
    public string? AutoCompleteRule { get; set; }

    [StringLength(50)]
    public string? DependencyItemCode { get; set; }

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

    public bool IsActive { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey("AssignedDepartmentId")]
    [InverseProperty("InductionChecklistTemplateItems")]
    public virtual Department? AssignedDepartment { get; set; }

    [ForeignKey("AssignedToUserId")]
    [InverseProperty("InductionChecklistTemplateItems")]
    public virtual User? AssignedToUser { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("InductionChecklistTemplateItems")]
    public virtual Company Company { get; set; } = null!;

    [InverseProperty("TemplateItem")]
    public virtual ICollection<InductionChecklistItem> InductionChecklistItems { get; set; } = new List<InductionChecklistItem>();

    [ForeignKey("InductionChecklistTemplateId")]
    [InverseProperty("InductionChecklistTemplateItems")]
    public virtual InductionChecklistTemplate InductionChecklistTemplate { get; set; } = null!;
}
