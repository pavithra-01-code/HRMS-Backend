#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("WorkHandoverRequirementResponse", Schema = "ofb")]
[Index("PublicId", Name = "UX_ofb_WorkHandoverRequirementResponse_PublicId", IsUnique = true)]
public partial class WorkHandoverRequirementResponse
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long WorkHandoverRequirementId { get; set; }

    public string? ResponseText { get; set; }

    public bool IsCompleted { get; set; }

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
    [InverseProperty("WorkHandoverRequirementResponses")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("WorkHandoverRequirementId")]
    [InverseProperty("WorkHandoverRequirementResponses")]
    public virtual WorkHandoverRequirement WorkHandoverRequirement { get; set; } = null!;
}
