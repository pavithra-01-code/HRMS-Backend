#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("AssetRequestItem", Schema = "ast")]
[Index("AssetCategoryId", Name = "IX_ast_AssetRequestItem_AssetCategoryId")]
[Index("AssetRequestId", Name = "IX_ast_AssetRequestItem_AssetRequestId")]
[Index("PublicId", Name = "UX_ast_AssetRequestItem_PublicId", IsUnique = true)]
public partial class AssetRequestItem
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long AssetRequestId { get; set; }

    public long AssetCategoryId { get; set; }

    public int RequestedQuantity { get; set; }

    public int ApprovedQuantity { get; set; }

    public int AllocatedQuantity { get; set; }

    [StringLength(30)]
    public string FulfilmentStatus { get; set; } = null!;

    public DateOnly? ExpectedAvailabilityDate { get; set; }

    [Precision(3)]
    public DateTime? LastFollowUpDate { get; set; }

    [StringLength(1000)]
    public string? FollowUpRemarks { get; set; }

    [StringLength(500)]
    public string? Purpose { get; set; }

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

    [InverseProperty("AssetRequestItem")]
    public virtual ICollection<AssetAllocation> AssetAllocations { get; set; } = new List<AssetAllocation>();

    [ForeignKey("AssetCategoryId")]
    [InverseProperty("AssetRequestItems")]
    public virtual AssetCategory AssetCategory { get; set; } = null!;

    [ForeignKey("AssetRequestId")]
    [InverseProperty("AssetRequestItems")]
    public virtual AssetRequest AssetRequest { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("AssetRequestItems")]
    public virtual Company Company { get; set; } = null!;
}
