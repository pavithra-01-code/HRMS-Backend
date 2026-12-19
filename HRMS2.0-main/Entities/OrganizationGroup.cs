#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

/// <summary>Holding group above the tenant company (Option A). Not a login/tenant boundary.</summary>
[Table("OrganizationGroup", Schema = "org")]
[Index(nameof(PublicId), Name = "UX_org_OrganizationGroup_PublicId", IsUnique = true)]
public class OrganizationGroup
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    [StringLength(50)]
    public string OrganizationCode { get; set; } = null!;

    [StringLength(150)]
    public string OrganizationName { get; set; } = null!;

    [StringLength(500)]
    public string? Description { get; set; }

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

    [InverseProperty(nameof(CountryRegion.OrganizationGroup))]
    public virtual ICollection<CountryRegion> CountryRegions { get; set; } = new List<CountryRegion>();
}
