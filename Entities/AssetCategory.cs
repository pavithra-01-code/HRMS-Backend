#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("AssetCategory", Schema = "ast")]
[Index("PublicId", Name = "UX_ast_AssetCategory_PublicId", IsUnique = true)]
public partial class AssetCategory
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(50)]
    public string CategoryCode { get; set; } = null!;

    [StringLength(150)]
    public string CategoryName { get; set; } = null!;

    [StringLength(500)]
    public string? Description { get; set; }

    [StringLength(20)]
    public string ItemType { get; set; } = null!;

    public long? ResponsibleDepartmentId { get; set; }

    [StringLength(80)]
    public string? ResponsibleRole { get; set; }

    [StringLength(30)]
    public string AssignmentMethod { get; set; } = null!;

    [StringLength(10)]
    public string? CodePrefix { get; set; }

    public int? DefaultAssetLifeMonths { get; set; }

    public bool RequiresSerialNumber { get; set; }

    public bool IsLicensable { get; set; }

    public bool RequiresAcknowledgement { get; set; }

    public bool RequiresReturnOnExit { get; set; }

    public int? MaxPerEmployee { get; set; }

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

    [InverseProperty("AssetCategory")]
    public virtual ICollection<AssetRequestItem> AssetRequestItems { get; set; } = new List<AssetRequestItem>();

    [InverseProperty("AssetCategory")]
    public virtual ICollection<Asset> Assets { get; set; } = new List<Asset>();

    [ForeignKey("CompanyId")]
    [InverseProperty("AssetCategories")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("ResponsibleDepartmentId")]
    [InverseProperty("AssetCategories")]
    public virtual Department? ResponsibleDepartment { get; set; }
}
