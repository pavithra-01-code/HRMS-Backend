#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("AttendanceRegularization", Schema = "att")]
[Index("CompanyId", "EmployeeId", "AttendanceDate", Name = "IX_att_AttendanceRegularization_EmployeeId_AttendanceDate")]
[Index("CompanyId", "Status", Name = "IX_att_AttendanceRegularization_Status")]
[Index("PublicId", Name = "UX_att_AttendanceRegularization_PublicId", IsUnique = true)]
public partial class AttendanceRegularization
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public DateOnly AttendanceDate { get; set; }

    public DateOnly? EndDate { get; set; }

    [StringLength(50)]
    public string RegularizationType { get; set; } = null!;

    [StringLength(20)]
    public string Unit { get; set; } = null!;

    [StringLength(50)]
    public string? OnDutyType { get; set; }

    [Precision(3)]
    public DateTime? ExpectedCheckIn { get; set; }

    [Precision(3)]
    public DateTime? ExpectedCheckOut { get; set; }

    public long? AttachmentFileId { get; set; }

    [StringLength(1000)]
    public string Reason { get; set; } = null!;

    public long? AttendanceReasonId { get; set; }

    public bool IsEmergency { get; set; }

    [StringLength(1000)]
    public string? EmergencyJustification { get; set; }

    public bool RequiresHrApproval { get; set; }

    [StringLength(50)]
    public string? ApprovalRoute { get; set; }

    public int? WfhCountInPolicyPeriod { get; set; }

    public DateOnly? WfhPolicyPeriodStart { get; set; }

    public DateOnly? WfhPolicyPeriodEnd { get; set; }

    public bool AllowWebPunch { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    public long? ApprovalRequestId { get; set; }

    public long? ReviewedByUserId { get; set; }

    [Precision(3)]
    public DateTime? ReviewedDate { get; set; }

    [StringLength(1000)]
    public string? ReviewRemarks { get; set; }

    public long? VerifiedByUserId { get; set; }

    [Precision(3)]
    public DateTime? VerifiedDate { get; set; }

    [StringLength(1000)]
    public string? VerifyRemarks { get; set; }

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

    [ForeignKey("AttendanceReasonId")]
    [InverseProperty("AttendanceRegularizations")]
    public virtual AttendanceReason? AttendanceReason { get; set; }

    [ForeignKey("ApprovalRequestId")]
    [InverseProperty("AttendanceRegularizations")]
    public virtual ApprovalRequest? ApprovalRequest { get; set; }

    [ForeignKey("AttachmentFileId")]
    [InverseProperty("AttendanceRegularizations")]
    public virtual FileStorage? AttachmentFile { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("AttendanceRegularizations")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("AttendanceRegularizations")]
    public virtual Employee Employee { get; set; } = null!;

    [ForeignKey("ReviewedByUserId")]
    [InverseProperty("AttendanceRegularizationReviewedByUsers")]
    public virtual User? ReviewedByUser { get; set; }

    [ForeignKey("VerifiedByUserId")]
    [InverseProperty("AttendanceRegularizationVerifiedByUsers")]
    public virtual User? VerifiedByUser { get; set; }
}
