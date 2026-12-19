#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("Integration", Schema = "plt")]
[Index("PublicId", Name = "UX_plt_Integration_PublicId", IsUnique = true)]
public partial class Integration
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(200)]
    public string Name { get; set; } = null!;

    [StringLength(60)]
    public string IntegrationType { get; set; } = null!;

    [StringLength(100)]
    public string? Provider { get; set; }

    public string? ConfigEncrypted { get; set; }

    [Precision(3)]
    public DateTime? LastSyncDate { get; set; }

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
    [InverseProperty("Integrations")]
    public virtual Company Company { get; set; } = null!;
}
