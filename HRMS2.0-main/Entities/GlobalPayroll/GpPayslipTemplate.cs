#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

/// <summary>
/// Payslip Template header (gp.* only). Linked to optional Configuration Profile / org / LE scope.
/// </summary>
[Table("PayslipTemplate", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_PayslipTemplate_PublicId", IsUnique = true)]
public class GpPayslipTemplate
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long? OrganizationId { get; set; }

    public long? LegalEntityId { get; set; }

    public long? ConfigurationProfileId { get; set; }

    [StringLength(40)]
    public string Code { get; set; } = null!;

    [StringLength(200)]
    public string Name { get; set; } = null!;

    [StringLength(2)]
    public string CountryCode { get; set; } = "IN";

    [StringLength(3)]
    [Unicode(false)]
    public string? CurrencyCode { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = "Draft";

    public long? CurrentVersionId { get; set; }

    public bool IsActive { get; set; } = true;

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public bool IsDeleted { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(OrganizationId))]
    public virtual GpOrganization? Organization { get; set; }

    [ForeignKey(nameof(LegalEntityId))]
    public virtual GpLegalEntity? LegalEntity { get; set; }

    [ForeignKey(nameof(ConfigurationProfileId))]
    public virtual GpPayrollConfigurationProfile? ConfigurationProfile { get; set; }

    [ForeignKey(nameof(CurrentVersionId))]
    public virtual GpPayslipTemplateVersion? CurrentVersion { get; set; }

    [InverseProperty(nameof(GpPayslipTemplateVersion.Template))]
    public virtual ICollection<GpPayslipTemplateVersion> Versions { get; set; } =
        new List<GpPayslipTemplateVersion>();

    [InverseProperty(nameof(GpPayslipTemplateActivity.Template))]
    public virtual ICollection<GpPayslipTemplateActivity> Activities { get; set; } =
        new List<GpPayslipTemplateActivity>();
}
