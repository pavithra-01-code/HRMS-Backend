#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("Asset", Schema = "ast")]
[Index("CompanyId", "AssetCategoryId", "AssetStatus", Name = "IX_ast_Asset_AssetCategoryId_AssetStatus")]
[Index("CompanyId", "SerialNumber", Name = "IX_ast_Asset_SerialNumber")]
[Index("PublicId", Name = "UX_ast_Asset_PublicId", IsUnique = true)]
public partial class Asset
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long AssetCategoryId { get; set; }

    [StringLength(20)]
    public string ItemType { get; set; } = null!;

    [StringLength(50)]
    public string AssetCode { get; set; } = null!;

    [StringLength(60)]
    public string? AssetTag { get; set; }

    [StringLength(200)]
    public string AssetName { get; set; } = null!;

    [StringLength(120)]
    public string? SerialNumber { get; set; }

    [StringLength(120)]
    public string? Brand { get; set; }

    [StringLength(120)]
    public string? ModelNumber { get; set; }

    [StringLength(1000)]
    public string? Specification { get; set; }

    public int? AssetLifeMonths { get; set; }

    [StringLength(30)]
    public string? DepreciationMethod { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? SalvageValue { get; set; }

    public DateOnly? DepreciationStartDate { get; set; }

    public DateOnly? EndOfLifeDate { get; set; }

    [StringLength(150)]
    public string? VendorName { get; set; }

    [StringLength(80)]
    public string? InvoiceNumber { get; set; }

    public long? InvoiceFileId { get; set; }

    [StringLength(80)]
    public string? PoNumber { get; set; }

    public DateOnly? PurchaseDate { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? PurchaseCost { get; set; }

    [StringLength(3)]
    [Unicode(false)]
    public string? CurrencyCode { get; set; }

    public DateOnly? WarrantyStartDate { get; set; }

    public DateOnly? WarrantyExpiryDate { get; set; }

    [StringLength(30)]
    public string AssetStatus { get; set; } = null!;

    [StringLength(30)]
    public string AssetCondition { get; set; } = null!;

    public long? BranchId { get; set; }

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

    [InverseProperty("Asset")]
    public virtual ICollection<AssetAllocation> AssetAllocations { get; set; } = new List<AssetAllocation>();

    [ForeignKey("AssetCategoryId")]
    [InverseProperty("Assets")]
    public virtual AssetCategory AssetCategory { get; set; } = null!;

    [InverseProperty("Asset")]
    public virtual ICollection<AssetDisposal> AssetDisposals { get; set; } = new List<AssetDisposal>();

    [InverseProperty("Asset")]
    public virtual ICollection<AssetHistory> AssetHistories { get; set; } = new List<AssetHistory>();

    [InverseProperty("Asset")]
    public virtual ICollection<AssetLicense> AssetLicenses { get; set; } = new List<AssetLicense>();

    [InverseProperty("Asset")]
    public virtual ICollection<AssetMaintenanceRequest> AssetMaintenanceRequests { get; set; } = new List<AssetMaintenanceRequest>();

    [InverseProperty("Asset")]
    public virtual ICollection<AssetTransfer> AssetTransfers { get; set; } = new List<AssetTransfer>();

    [ForeignKey("BranchId")]
    [InverseProperty("Assets")]
    public virtual Branch? Branch { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("Assets")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("InvoiceFileId")]
    [InverseProperty("Assets")]
    public virtual FileStorage? InvoiceFile { get; set; }
}
