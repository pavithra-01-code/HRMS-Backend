#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("LookupValue", Schema = "plt")]
[Index("PublicId", Name = "UX_plt_LookupValue_PublicId", IsUnique = true)]
public partial class LookupValue
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long LookupCategoryId { get; set; }

    [StringLength(60)]
    public string Code { get; set; } = null!;

    [StringLength(200)]
    public string Name { get; set; } = null!;

    public int DisplayOrder { get; set; }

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
    [InverseProperty("LookupValues")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("LookupCategoryId")]
    [InverseProperty("LookupValues")]
    public virtual LookupCategory LookupCategory { get; set; } = null!;
}
