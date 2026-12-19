#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("PayrollConfigurationProfile", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_PayrollConfigProfile_PublicId", IsUnique = true)]
public class GpPayrollConfigurationProfile
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long OrganizationId { get; set; }

    public long LegalEntityId { get; set; }

    public long CountryPackId { get; set; }

    public long CountryPackVersionId { get; set; }

    public long ConfigurationTemplateId { get; set; }

    public long ConfigurationTemplateVersionId { get; set; }

    [StringLength(3)]
    [Unicode(false)]
    public string CurrencyCode { get; set; } = null!;

    public DateOnly? EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = "Draft";

    [StringLength(40)]
    public string VersionLabel { get; set; } = "v0.1";

    public int ReadinessPercentage { get; set; }

    [StringLength(500)]
    public string? ReadinessMessage { get; set; }

    public int ConfiguredModuleCount { get; set; }

    public int PendingModuleCount { get; set; }

    public int MandatoryModuleCount { get; set; }

    /// <summary>
    /// Explicit published Calculation Settings version pinned to this profile.
    /// Historical payroll retains this version id; never auto-replaced with latest.
    /// </summary>
    public long? CalculationSettingsVersionId { get; set; }

    /// <summary>
    /// Explicit published Payslip Template version pinned to this profile.
    /// Historical payroll retains this version id; never auto-replaced with latest.
    /// </summary>
    public long? PayslipTemplateVersionId { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    [Precision(3)]
    public DateTime? ValidatedDate { get; set; }

    public long? ValidatedBy { get; set; }

    [Precision(3)]
    public DateTime? PublishedDate { get; set; }

    public long? PublishedBy { get; set; }

    public bool IsDeleted { get; set; }

    public bool IsActive { get; set; } = true;

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(OrganizationId))]
    public virtual GpOrganization Organization { get; set; } = null!;

    [ForeignKey(nameof(LegalEntityId))]
    public virtual GpLegalEntity LegalEntity { get; set; } = null!;

    [ForeignKey(nameof(CountryPackId))]
    public virtual GpCountryPack CountryPack { get; set; } = null!;

    [ForeignKey(nameof(CountryPackVersionId))]
    public virtual GpCountryPackVersion CountryPackVersion { get; set; } = null!;

    [ForeignKey(nameof(ConfigurationTemplateId))]
    public virtual GpConfigurationTemplate ConfigurationTemplate { get; set; } = null!;

    [ForeignKey(nameof(ConfigurationTemplateVersionId))]
    public virtual GpConfigurationTemplateVersion ConfigurationTemplateVersion { get; set; } = null!;

    [ForeignKey(nameof(CalculationSettingsVersionId))]
    public virtual GpCalculationSettingsVersion? CalculationSettingsVersion { get; set; }

    [ForeignKey(nameof(PayslipTemplateVersionId))]
    public virtual GpPayslipTemplateVersion? PayslipTemplateVersion { get; set; }

    [InverseProperty(nameof(GpPayrollConfigurationProfileActivity.Profile))]
    public virtual ICollection<GpPayrollConfigurationProfileActivity> Activities { get; set; } =
        new List<GpPayrollConfigurationProfileActivity>();
}
