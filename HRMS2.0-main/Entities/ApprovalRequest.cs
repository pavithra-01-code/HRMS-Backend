#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("ApprovalRequest", Schema = "wf")]
[Index("CompanyId", "EntityType", "EntityPublicId", Name = "IX_wf_ApprovalRequest_EntityType_EntityPublicId")]
[Index("RequestedByUserId", Name = "IX_wf_ApprovalRequest_RequestedByUserId")]
[Index("CompanyId", "Status", Name = "IX_wf_ApprovalRequest_Status")]
[Index("PublicId", Name = "UX_wf_ApprovalRequest_PublicId", IsUnique = true)]
public partial class ApprovalRequest
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long? ApprovalWorkflowId { get; set; }

    [StringLength(60)]
    public string EntityType { get; set; } = null!;

    public Guid EntityPublicId { get; set; }

    public long RequestedByUserId { get; set; }

    public byte? CurrentStepOrder { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    [Precision(3)]
    public DateTime SubmittedDate { get; set; }

    [Precision(3)]
    public DateTime? CompletedDate { get; set; }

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

    [InverseProperty("ApprovalRequest")]
    public virtual ICollection<Appraisal> Appraisals { get; set; } = new List<Appraisal>();

    [InverseProperty("ApprovalRequest")]
    public virtual ICollection<ApprovalAction> ApprovalActions { get; set; } = new List<ApprovalAction>();

    [ForeignKey("ApprovalWorkflowId")]
    [InverseProperty("ApprovalRequests")]
    public virtual ApprovalWorkflow? ApprovalWorkflow { get; set; }

    [InverseProperty("ApprovalRequest")]
    public virtual ICollection<AssetRequest> AssetRequests { get; set; } = new List<AssetRequest>();

    [InverseProperty("ApprovalRequest")]
    public virtual ICollection<AttendanceRegularization> AttendanceRegularizations { get; set; } = new List<AttendanceRegularization>();

    [ForeignKey("CompanyId")]
    [InverseProperty("ApprovalRequests")]
    public virtual Company Company { get; set; } = null!;

    [InverseProperty("ApprovalRequest")]
    public virtual ICollection<ExpenseClaim> ExpenseClaims { get; set; } = new List<ExpenseClaim>();

    [InverseProperty("ApprovalRequest")]
    public virtual ICollection<LeaveEncashment> LeaveEncashments { get; set; } = new List<LeaveEncashment>();

    [InverseProperty("ApprovalRequest")]
    public virtual ICollection<LeaveRequest> LeaveRequests { get; set; } = new List<LeaveRequest>();

    [InverseProperty("ApprovalRequest")]
    public virtual ICollection<Offboarding> Offboardings { get; set; } = new List<Offboarding>();

    [InverseProperty("ApprovalRequest")]
    public virtual ICollection<OvertimeRequest> OvertimeRequests { get; set; } = new List<OvertimeRequest>();

    [InverseProperty("ApprovalRequest")]
    public virtual ICollection<Promotion> Promotions { get; set; } = new List<Promotion>();

    [ForeignKey("RequestedByUserId")]
    [InverseProperty("ApprovalRequests")]
    public virtual User RequestedByUser { get; set; } = null!;

    [InverseProperty("ApprovalRequest")]
    public virtual ICollection<TrainingEnrollment> TrainingEnrollments { get; set; } = new List<TrainingEnrollment>();

    [InverseProperty("ApprovalRequest")]
    public virtual ICollection<Transfer> Transfers { get; set; } = new List<Transfer>();

    [InverseProperty("ApprovalRequest")]
    public virtual ICollection<TravelRequest> TravelRequests { get; set; } = new List<TravelRequest>();
}
