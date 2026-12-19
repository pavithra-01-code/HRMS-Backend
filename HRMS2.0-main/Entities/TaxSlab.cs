#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("TaxSlab", Schema = "pay")]
[Index("PublicId", Name = "UX_pay_TaxSlab_PublicId", IsUnique = true)]
public partial class TaxSlab
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(9)]
    public string FinancialYear { get; set; } = null!;

    [StringLength(10)]
    public string RegimeType { get; set; } = null!;

    [Column(TypeName = "decimal(18, 2)")]
    public decimal SlabFrom { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? SlabTo { get; set; }

    [Column(TypeName = "decimal(5, 2)")]
    public decimal TaxRate { get; set; }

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

    public bool IsActive { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("TaxSlabs")]
    public virtual Company Company { get; set; } = null!;
}
