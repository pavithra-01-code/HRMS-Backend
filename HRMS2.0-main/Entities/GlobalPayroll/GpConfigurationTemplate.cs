#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("ConfigurationTemplate", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_ConfigTemplate_PublicId", IsUnique = true)]
public class GpConfigurationTemplate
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

    public long OrganizationId { get; set; }

    public long? LegalEntityId { get; set; }

    [StringLength(2)]
    public string CountryCode { get; set; } = null!;

    public long CountryPackId { get; set; }

    public long? CurrentVersionId { get; set; }

    [StringLength(40)]
    public string VersionLabel { get; set; } = "v0.1";

    [StringLength(3)]
    [Unicode(false)]
    public string CurrencyCode { get; set; } = null!;

    [StringLength(30)]
    public string? DefaultPayrollFrequency { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = "Draft";

    public int AssignedEmployeeCount { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public bool IsDeleted { get; set; }

    public bool IsActive { get; set; } = true;

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(OrganizationId))]
    public virtual GpOrganization Organization { get; set; } = null!;

    [ForeignKey(nameof(LegalEntityId))]
    public virtual GpLegalEntity? LegalEntity { get; set; }

    [ForeignKey(nameof(CountryPackId))]
    public virtual GpCountryPack CountryPack { get; set; } = null!;

    [ForeignKey(nameof(CurrentVersionId))]
    public virtual GpConfigurationTemplateVersion? CurrentVersion { get; set; }

    [InverseProperty(nameof(GpConfigurationTemplateVersion.Template))]
    public virtual ICollection<GpConfigurationTemplateVersion> Versions { get; set; } =
        new List<GpConfigurationTemplateVersion>();

    [InverseProperty(nameof(GpTemplateActivity.Template))]
    public virtual ICollection<GpTemplateActivity> Activities { get; set; } = new List<GpTemplateActivity>();
}
