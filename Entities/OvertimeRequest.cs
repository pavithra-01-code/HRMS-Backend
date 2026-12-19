#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("OvertimeRequest", Schema = "att")]
[Index("CompanyId", "EmployeeId", "AttendanceDate", Name = "IX_att_OvertimeRequest_EmployeeId_AttendanceDate")]
[Index("PublicId", Name = "UX_att_OvertimeRequest_PublicId", IsUnique = true)]
public partial class OvertimeRequest
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public DateOnly AttendanceDate { get; set; }

    [Column(TypeName = "decimal(5, 2)")]
    public decimal RequestedHours { get; set; }

    [Column(TypeName = "decimal(5, 2)")]
    public decimal? ApprovedHours { get; set; }

    [StringLength(1000)]
    public string Reason { get; set; } = null!;

    [StringLength(30)]
    public string Status { get; set; } = null!;

    public long? ApprovalRequestId { get; set; }

    public long? ReviewedByUserId { get; set; }

    [Precision(3)]
    public DateTime? ReviewedDate { get; set; }

    [StringLength(1000)]
    public string? ReviewRemarks { get; set; }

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
    [InverseProperty("OvertimeRequests")]
    public virtual ApprovalRequest? ApprovalRequest { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("OvertimeRequests")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("OvertimeRequests")]
    public virtual Employee Employee { get; set; } = null!;

    [ForeignKey("ReviewedByUserId")]
    [InverseProperty("OvertimeRequests")]
    public virtual User? ReviewedByUser { get; set; }
}
