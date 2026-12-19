#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("AssetRequest", Schema = "ast")]
[Index("CompanyId", "EmployeeId", Name = "IX_ast_AssetRequest_EmployeeId")]
[Index("CompanyId", "RequestStatus", Name = "IX_ast_AssetRequest_RequestStatus")]
[Index("PublicId", Name = "UX_ast_AssetRequest_PublicId", IsUnique = true)]
public partial class AssetRequest
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(30)]
    public string RequestNumber { get; set; } = null!;

    public long EmployeeId { get; set; }

    [StringLength(30)]
    public string RequestSource { get; set; } = null!;

    public long? RequestedByUserId { get; set; }

    [Precision(3)]
    public DateTime RequestedDate { get; set; }

    public DateOnly? RequiredDate { get; set; }

    public long? ReportingManagerId { get; set; }

    [StringLength(30)]
    public string RequestStatus { get; set; } = null!;

    public long? ApprovalRequestId { get; set; }

    public long? ApprovedByUserId { get; set; }

    [Precision(3)]
    public DateTime? ApprovedDate { get; set; }

    [StringLength(1000)]
    public string? RejectionReason { get; set; }

    [StringLength(1000)]
    public string? Remarks { get; set; }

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
    [InverseProperty("AssetRequests")]
    public virtual ApprovalRequest? ApprovalRequest { get; set; }

    [ForeignKey("ApprovedByUserId")]
    [InverseProperty("AssetRequestApprovedByUsers")]
    public virtual User? ApprovedByUser { get; set; }

    [InverseProperty("AssetRequest")]
    public virtual ICollection<AssetRequestHistory> AssetRequestHistories { get; set; } = new List<AssetRequestHistory>();

    [InverseProperty("AssetRequest")]
    public virtual ICollection<AssetRequestItem> AssetRequestItems { get; set; } = new List<AssetRequestItem>();

    [ForeignKey("CompanyId")]
    [InverseProperty("AssetRequests")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("AssetRequestEmployees")]
    public virtual Employee Employee { get; set; } = null!;

    [ForeignKey("ReportingManagerId")]
    [InverseProperty("AssetRequestReportingManagers")]
    public virtual Employee? ReportingManager { get; set; }

    [ForeignKey("RequestedByUserId")]
    [InverseProperty("AssetRequestRequestedByUsers")]
    public virtual User? RequestedByUser { get; set; }
}
