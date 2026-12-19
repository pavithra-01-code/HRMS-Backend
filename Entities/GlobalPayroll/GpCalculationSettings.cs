#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

/// <summary>
/// Calculation Settings header owned by a Configuration Profile (gp.* only).
/// </summary>
[Table("CalculationSettings", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_CalculationSettings_PublicId", IsUnique = true)]
[Index(nameof(CompanyId), nameof(ConfigurationProfileId), Name = "UX_gp_CalculationSettings_Profile", IsUnique = true)]
public class GpCalculationSettings
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long OrganizationId { get; set; }

    public long LegalEntityId { get; set; }

    public long ConfigurationProfileId { get; set; }

    [StringLength(2)]
    public string CountryCode { get; set; } = "IN";

    [StringLength(100)]
    public string? Jurisdiction { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = "Draft";

    public long? CurrentVersionId { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public bool IsDeleted { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(OrganizationId))]
    public virtual GpOrganization Organization { get; set; } = null!;

    [ForeignKey(nameof(LegalEntityId))]
    public virtual GpLegalEntity LegalEntity { get; set; } = null!;

    [ForeignKey(nameof(ConfigurationProfileId))]
    public virtual GpPayrollConfigurationProfile ConfigurationProfile { get; set; } = null!;

    [ForeignKey(nameof(CurrentVersionId))]
    public virtual GpCalculationSettingsVersion? CurrentVersion { get; set; }

    [InverseProperty(nameof(GpCalculationSettingsVersion.Settings))]
    public virtual ICollection<GpCalculationSettingsVersion> Versions { get; set; } =
        new List<GpCalculationSettingsVersion>();

    [InverseProperty(nameof(GpCalculationSettingsActivity.Settings))]
    public virtual ICollection<GpCalculationSettingsActivity> Activities { get; set; } =
        new List<GpCalculationSettingsActivity>();
}
