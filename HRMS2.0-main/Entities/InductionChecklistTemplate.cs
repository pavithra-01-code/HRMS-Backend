#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("InductionChecklistTemplate", Schema = "onb")]
[Index("PublicId", Name = "UX_onb_InductionChecklistTemplate_PublicId", IsUnique = true)]
public partial class InductionChecklistTemplate
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(50)]
    public string TemplateCode { get; set; } = null!;

    [StringLength(200)]
    public string TemplateName { get; set; } = null!;

    [StringLength(500)]
    public string? Description { get; set; }

    [StringLength(30)]
    public string EventType { get; set; } = null!;

    public long? DepartmentId { get; set; }

    public long? DesignationId { get; set; }

    [StringLength(30)]
    public string? EmploymentType { get; set; }

    public DateOnly? EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    public bool IsDefault { get; set; }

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

    [ForeignKey("CompanyId")]
    [InverseProperty("InductionChecklistTemplates")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("DepartmentId")]
    [InverseProperty("InductionChecklistTemplates")]
    public virtual Department? Department { get; set; }

    [ForeignKey("DesignationId")]
    [InverseProperty("InductionChecklistTemplates")]
    public virtual Designation? Designation { get; set; }

    [InverseProperty("InductionChecklistTemplate")]
    public virtual ICollection<InductionChecklistTemplateItem> InductionChecklistTemplateItems { get; set; } = new List<InductionChecklistTemplateItem>();

    [InverseProperty("InductionChecklistTemplate")]
    public virtual ICollection<InductionChecklist> InductionChecklists { get; set; } = new List<InductionChecklist>();
}
