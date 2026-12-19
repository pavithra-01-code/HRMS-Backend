#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("LegalEntity", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_LegalEntity_PublicId", IsUnique = true)]
public class GpLegalEntity
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long OrganizationId { get; set; }

    /// <summary>Option A: India/UAE region under OrganizationGroup. Nullable until backfilled.</summary>
    public long? CountryRegionId { get; set; }

    [StringLength(50)]
    public string Code { get; set; } = null!;

    [StringLength(200)]
    public string Name { get; set; } = null!;

    [StringLength(2)]
    public string CountryCode { get; set; } = null!;

    [StringLength(100)]
    public string? StateProvince { get; set; }

    [StringLength(100)]
    public string? RegistrationNumber { get; set; }

    [StringLength(3)]
    [Unicode(false)]
    public string CurrencyCode { get; set; } = null!;

    [StringLength(64)]
    public string? TimeZoneId { get; set; }

    [StringLength(40)]
    public string? FinancialYear { get; set; }

    [StringLength(30)]
    public string? PayrollFrequency { get; set; }

    [StringLength(500)]
    public string? Address { get; set; }

    public long? CountryPackId { get; set; }

    [StringLength(30)]
    public string ConfigurationStatus { get; set; } = "NotConfigured";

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

    [ForeignKey(nameof(OrganizationId))]
    [InverseProperty(nameof(GpOrganization.LegalEntities))]
    public virtual GpOrganization Organization { get; set; } = null!;

    [ForeignKey(nameof(CountryPackId))]
    public virtual GpCountryPack? CountryPack { get; set; }

    [InverseProperty(nameof(GpEntityConfigurationSection.LegalEntity))]
    public virtual ICollection<GpEntityConfigurationSection> ConfigurationSections { get; set; } =
        new List<GpEntityConfigurationSection>();
}
