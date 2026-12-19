#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("AssetMaintenanceRequest", Schema = "ast")]
[Index("CompanyId", "AssetId", Name = "IX_ast_AssetMaintenanceRequest_AssetId")]
[Index("CompanyId", "MaintenanceStatus", Name = "IX_ast_AssetMaintenanceRequest_MaintenanceStatus")]
[Index("PublicId", Name = "UX_ast_AssetMaintenanceRequest_PublicId", IsUnique = true)]
public partial class AssetMaintenanceRequest
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long AssetId { get; set; }

    public long? ReportedByEmployeeId { get; set; }

    [Precision(3)]
    public DateTime ReportedDate { get; set; }

    [StringLength(1000)]
    public string Description { get; set; } = null!;

    [StringLength(30)]
    public string MaintenanceStatus { get; set; } = null!;

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? Cost { get; set; }

    [Precision(3)]
    public DateTime? CompletedDate { get; set; }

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

    [ForeignKey("AssetId")]
    [InverseProperty("AssetMaintenanceRequests")]
    public virtual Asset Asset { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("AssetMaintenanceRequests")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("ReportedByEmployeeId")]
    [InverseProperty("AssetMaintenanceRequests")]
    public virtual Employee? ReportedByEmployee { get; set; }
}
