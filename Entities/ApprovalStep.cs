#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("ApprovalStep", Schema = "wf")]
[Index("PublicId", Name = "UX_wf_ApprovalStep_PublicId", IsUnique = true)]
public partial class ApprovalStep
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long ApprovalWorkflowId { get; set; }

    public byte StepOrder { get; set; }

    [StringLength(100)]
    public string Name { get; set; } = null!;

    [StringLength(30)]
    public string ApproverType { get; set; } = null!;

    public long? ApproverRoleId { get; set; }

    public long? ApproverUserId { get; set; }

    public int? SlaHours { get; set; }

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

    [ForeignKey("ApprovalWorkflowId")]
    [InverseProperty("ApprovalSteps")]
    public virtual ApprovalWorkflow ApprovalWorkflow { get; set; } = null!;

    [ForeignKey("ApproverRoleId")]
    [InverseProperty("ApprovalSteps")]
    public virtual Role? ApproverRole { get; set; }

    [ForeignKey("ApproverUserId")]
    [InverseProperty("ApprovalSteps")]
    public virtual User? ApproverUser { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("ApprovalSteps")]
    public virtual Company Company { get; set; } = null!;
}
