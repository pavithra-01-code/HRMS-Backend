#nullable enable
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("AssetHandoverItem", Schema = "ofb")]
[Index("PublicId", Name = "UX_ofb_AssetHandoverItem_PublicId", IsUnique = true)]
[Index("AssetHandoverId", Name = "IX_ofb_AssetHandoverItem_Handover")]
public partial class AssetHandoverItem
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long AssetHandoverId { get; set; }

    public long? AssetAllocationId { get; set; }

    public bool IsManual { get; set; }

    [StringLength(200)]
    public string AssetName { get; set; } = null!;

    [StringLength(100)]
    public string? AssetCategory { get; set; }

    [StringLength(80)]
    public string? AssetCode { get; set; }

    [StringLength(100)]
    public string? SerialNumber { get; set; }

    [Precision(3)]
    public DateTime? AssignedDate { get; set; }

    [StringLength(50)]
    public string? ExpectedCondition { get; set; }

    public bool IsMandatory { get; set; } = true;

    [StringLength(250)]
    public string? Remarks { get; set; }

    [StringLength(30)]
    public string ReturnStatus { get; set; } = "Pending";

    [StringLength(50)]
    public string? ConditionAtReturn { get; set; }

    [Precision(3)]
    public DateTime? ActualReturnDate { get; set; }

    public long? VerifiedByUserId { get; set; }

    [Precision(3)]
    public DateTime? VerifiedDate { get; set; }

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

    [ForeignKey("CompanyId")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("AssetHandoverId")]
    public virtual AssetHandover AssetHandover { get; set; } = null!;

    [ForeignKey("AssetAllocationId")]
    public virtual AssetAllocation? AssetAllocation { get; set; }

    [ForeignKey("VerifiedByUserId")]
    public virtual User? VerifiedByUser { get; set; }
}
