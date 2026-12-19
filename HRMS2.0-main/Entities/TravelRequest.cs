#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("TravelRequest", Schema = "exp")]
[Index("CompanyId", "EmployeeId", "StartDate", Name = "IX_exp_TravelRequest_EmployeeId_StartDate")]
[Index("PublicId", Name = "UX_exp_TravelRequest_PublicId", IsUnique = true)]
public partial class TravelRequest
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    [StringLength(200)]
    public string Destination { get; set; } = null!;

    [StringLength(1000)]
    public string Purpose { get; set; } = null!;

    [StringLength(30)]
    public string TravelMode { get; set; } = null!;

    public DateOnly StartDate { get; set; }

    public DateOnly EndDate { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? EstimatedCost { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? ApprovedAmount { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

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
    [InverseProperty("TravelRequests")]
    public virtual ApprovalRequest? ApprovalRequest { get; set; }

    [ForeignKey("ApprovedByUserId")]
    [InverseProperty("TravelRequests")]
    public virtual User? ApprovedByUser { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("TravelRequests")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("TravelRequests")]
    public virtual Employee Employee { get; set; } = null!;
}
