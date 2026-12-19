#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("Organization", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_Organization_PublicId", IsUnique = true)]
public class GpOrganization
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(50)]
    public string Code { get; set; } = null!;

    [StringLength(200)]
    public string Name { get; set; } = null!;

    [StringLength(500)]
    public string? Description { get; set; }

    [StringLength(40)]
    public string? OrganizationType { get; set; }

    public long? ParentOrganizationId { get; set; }

    [StringLength(150)]
    public string? PrimaryContact { get; set; }

    [StringLength(200)]
    public string? ContactEmail { get; set; }

    [StringLength(40)]
    public string? ContactPhone { get; set; }

    [StringLength(500)]
    public string? Address { get; set; }

    [StringLength(3)]
    [Unicode(false)]
    public string? DefaultCurrencyCode { get; set; }

    [StringLength(64)]
    public string? DefaultTimeZoneId { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = "Active";

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public bool IsDeleted { get; set; }

    public bool IsActive { get; set; } = true;

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(ParentOrganizationId))]
    [InverseProperty(nameof(ChildOrganizations))]
    public virtual GpOrganization? ParentOrganization { get; set; }

    [InverseProperty(nameof(ParentOrganization))]
    public virtual ICollection<GpOrganization> ChildOrganizations { get; set; } = new List<GpOrganization>();

    [InverseProperty(nameof(GpLegalEntity.Organization))]
    public virtual ICollection<GpLegalEntity> LegalEntities { get; set; } = new List<GpLegalEntity>();

    [InverseProperty(nameof(GpOrganizationActivity.Organization))]
    public virtual ICollection<GpOrganizationActivity> Activities { get; set; } = new List<GpOrganizationActivity>();
}
