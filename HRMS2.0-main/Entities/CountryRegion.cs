#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

/// <summary>Country/region under an organization group (Option A). Legal entities reference this; tenant company does not.</summary>
[Table("CountryRegion", Schema = "org")]
[Index(nameof(PublicId), Name = "UX_org_CountryRegion_PublicId", IsUnique = true)]
public class CountryRegion
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long OrganizationGroupId { get; set; }

    [StringLength(50)]
    public string RegionCode { get; set; } = null!;

    [StringLength(100)]
    public string CountryName { get; set; } = null!;

    [Column(TypeName = "char(2)")]
    [StringLength(2)]
    [Unicode(false)]
    public string CountryCode { get; set; } = null!;

    public bool IsActive { get; set; } = true;

    public bool IsDeleted { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    [Precision(3)]
    public DateTime? DeletedDate { get; set; }

    public long? DeletedBy { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(OrganizationGroupId))]
    [InverseProperty(nameof(OrganizationGroup.CountryRegions))]
    public virtual OrganizationGroup OrganizationGroup { get; set; } = null!;
}
