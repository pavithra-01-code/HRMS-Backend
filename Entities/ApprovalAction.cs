#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("ApprovalAction", Schema = "wf")]
[Index("CompanyId", "ApprovalRequestId", "StepOrder", Name = "IX_wf_ApprovalAction_ApprovalRequestId_StepOrder")]
[Index("ApproverUserId", Name = "IX_wf_ApprovalAction_ApproverUserId")]
public partial class ApprovalAction
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public long ApprovalRequestId { get; set; }

    public byte StepOrder { get; set; }

    public long ApproverUserId { get; set; }

    [StringLength(20)]
    public string Decision { get; set; } = null!;

    [StringLength(1000)]
    public string? Remarks { get; set; }

    [Precision(3)]
    public DateTime DecidedDate { get; set; }

    public bool IsOverride { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [ForeignKey("ApprovalRequestId")]
    [InverseProperty("ApprovalActions")]
    public virtual ApprovalRequest ApprovalRequest { get; set; } = null!;

    [ForeignKey("ApproverUserId")]
    [InverseProperty("ApprovalActions")]
    public virtual User ApproverUser { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("ApprovalActions")]
    public virtual Company Company { get; set; } = null!;
}
