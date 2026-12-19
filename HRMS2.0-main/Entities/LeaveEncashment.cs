#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("LeaveEncashment", Schema = "lve")]
[Index("CompanyId", "EmployeeId", Name = "IX_lve_LeaveEncashment_EmployeeId")]
[Index("LeaveTypeId", Name = "IX_lve_LeaveEncashment_LeaveTypeId")]
[Index("PublicId", Name = "UX_lve_LeaveEncashment_PublicId", IsUnique = true)]
public partial class LeaveEncashment
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public long LeaveTypeId { get; set; }

    [Column(TypeName = "decimal(10, 2)")]
    public decimal Days { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    [StringLength(512)]
    public string? Reason { get; set; }

    [StringLength(1000)]
    public string? Remarks { get; set; }

    public long? ApprovalRequestId { get; set; }

    public long? ApprovedByUserId { get; set; }

    [Precision(3)]
    public DateTime? ApprovedDate { get; set; }

    [StringLength(1000)]
    public string? RejectionReason { get; set; }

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

    [ForeignKey("ApprovalRequestId")]
    [InverseProperty("LeaveEncashments")]
    public virtual ApprovalRequest? ApprovalRequest { get; set; }

    [ForeignKey("ApprovedByUserId")]
    [InverseProperty("LeaveEncashments")]
    public virtual User? ApprovedByUser { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("LeaveEncashments")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("LeaveEncashments")]
    public virtual Employee Employee { get; set; } = null!;

    [ForeignKey("LeaveTypeId")]
    [InverseProperty("LeaveEncashments")]
    public virtual LeaveType LeaveType { get; set; } = null!;
}
