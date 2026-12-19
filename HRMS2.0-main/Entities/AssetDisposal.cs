#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("AssetDisposal", Schema = "ast")]
[Index("PublicId", Name = "UX_ast_AssetDisposal_PublicId", IsUnique = true)]
public partial class AssetDisposal
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long AssetId { get; set; }

    public DateOnly DisposalDate { get; set; }

    [StringLength(50)]
    public string? DisposalMethod { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? DisposalValue { get; set; }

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
    [InverseProperty("AssetDisposals")]
    public virtual Asset Asset { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("AssetDisposals")]
    public virtual Company Company { get; set; } = null!;
}
