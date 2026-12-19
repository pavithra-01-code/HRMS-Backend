#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("AssetLicense", Schema = "ast")]
[Index("PublicId", Name = "UX_ast_AssetLicense_PublicId", IsUnique = true)]
public partial class AssetLicense
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long AssetId { get; set; }

    [StringLength(40)]
    public string? LicenseType { get; set; }

    [StringLength(1000)]
    public string? LicenseKeyEncrypted { get; set; }

    public int? Seats { get; set; }

    public DateOnly? StartDate { get; set; }

    public DateOnly? ExpiryDate { get; set; }

    [StringLength(150)]
    public string? Vendor { get; set; }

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
    [InverseProperty("AssetLicenses")]
    public virtual Asset Asset { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("AssetLicenses")]
    public virtual Company Company { get; set; } = null!;
}
