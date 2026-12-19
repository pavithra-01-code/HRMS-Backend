#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("WorkHandoverRequirement", Schema = "ofb")]
[Index("PublicId", Name = "UX_ofb_WorkHandoverRequirement_PublicId", IsUnique = true)]
public partial class WorkHandoverRequirement
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long WorkHandoverItemId { get; set; }

    [StringLength(40)]
    public string Code { get; set; } = null!;

    [StringLength(200)]
    public string Name { get; set; } = null!;

    public bool IsMandatory { get; set; }

    public int SortOrder { get; set; }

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
    [InverseProperty("WorkHandoverRequirements")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("WorkHandoverItemId")]
    [InverseProperty("WorkHandoverRequirements")]
    public virtual WorkHandoverItem WorkHandoverItem { get; set; } = null!;

    [InverseProperty("WorkHandoverRequirement")]
    public virtual ICollection<WorkHandoverRequirementResponse> WorkHandoverRequirementResponses { get; set; } = new List<WorkHandoverRequirementResponse>();
}
