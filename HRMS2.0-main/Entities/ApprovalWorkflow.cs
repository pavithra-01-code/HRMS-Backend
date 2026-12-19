#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("ApprovalWorkflow", Schema = "wf")]
[Index("PublicId", Name = "UX_wf_ApprovalWorkflow_PublicId", IsUnique = true)]
public partial class ApprovalWorkflow
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(200)]
    public string Name { get; set; } = null!;

    [StringLength(60)]
    public string EntityType { get; set; } = null!;

    [StringLength(500)]
    public string? Description { get; set; }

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

    [InverseProperty("ApprovalWorkflow")]
    public virtual ICollection<ApprovalRequest> ApprovalRequests { get; set; } = new List<ApprovalRequest>();

    [InverseProperty("ApprovalWorkflow")]
    public virtual ICollection<ApprovalStep> ApprovalSteps { get; set; } = new List<ApprovalStep>();

    [ForeignKey("CompanyId")]
    [InverseProperty("ApprovalWorkflows")]
    public virtual Company Company { get; set; } = null!;
}
