#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("AssetReturn", Schema = "ast")]
[Index("AssetAllocationId", Name = "IX_ast_AssetReturn_AssetAllocationId")]
[Index("PublicId", Name = "UX_ast_AssetReturn_PublicId", IsUnique = true)]
public partial class AssetReturn
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long AssetAllocationId { get; set; }

    [Precision(3)]
    public DateTime ReturnDate { get; set; }

    public long? ReceivedByUserId { get; set; }

    [StringLength(30)]
    public string ConditionAtReturn { get; set; } = null!;

    [StringLength(30)]
    public string ReturnStatus { get; set; } = null!;

    [StringLength(1000)]
    public string? DamageDescription { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? RecoveryCost { get; set; }

    public bool SendForMaintenance { get; set; }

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

    [ForeignKey("AssetAllocationId")]
    [InverseProperty("AssetReturns")]
    public virtual AssetAllocation AssetAllocation { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("AssetReturns")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("ReceivedByUserId")]
    [InverseProperty("AssetReturns")]
    public virtual User? ReceivedByUser { get; set; }
}
