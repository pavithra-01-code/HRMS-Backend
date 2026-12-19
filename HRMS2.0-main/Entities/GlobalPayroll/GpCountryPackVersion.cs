#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("CountryPackVersion", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_CountryPackVersion_PublicId", IsUnique = true)]
public class GpCountryPackVersion
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long? CompanyId { get; set; }

    public long CountryPackId { get; set; }

    [StringLength(40)]
    public string VersionLabel { get; set; } = null!;

    [StringLength(30)]
    public string Status { get; set; } = "Draft";

    public DateOnly? EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    public bool IsImmutable { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }

    /// <summary>Versioned employee payroll field schema JSON for this country pack.</summary>
    public string? EmployeeFieldSchemaJson { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ApprovedDate { get; set; }

    public long? ApprovedBy { get; set; }

    [Precision(3)]
    public DateTime? PublishedDate { get; set; }

    public long? PublishedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public bool IsDeleted { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(CountryPackId))]
    [InverseProperty(nameof(GpCountryPack.Versions))]
    public virtual GpCountryPack CountryPack { get; set; } = null!;

    [InverseProperty(nameof(GpCountryPackConfigurationSection.Version))]
    public virtual ICollection<GpCountryPackConfigurationSection> ConfigurationSections { get; set; } =
        new List<GpCountryPackConfigurationSection>();

    [InverseProperty(nameof(GpCountryPackAssignment.Version))]
    public virtual ICollection<GpCountryPackAssignment> Assignments { get; set; } =
        new List<GpCountryPackAssignment>();
}
