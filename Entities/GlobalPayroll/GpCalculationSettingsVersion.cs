#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("CalculationSettingsVersion", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_CalculationSettingsVersion_PublicId", IsUnique = true)]
public class GpCalculationSettingsVersion
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long SettingsId { get; set; }

    [StringLength(40)]
    public string VersionLabel { get; set; } = "v0.1";

    [StringLength(30)]
    public string Status { get; set; } = "Draft";

    public bool IsImmutable { get; set; }

    public DateOnly? EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    /// <summary>Validated structured JSON (proration, rounding, order, validation, dependency).</summary>
    public string? SettingsJson { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }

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

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(SettingsId))]
    [InverseProperty(nameof(GpCalculationSettings.Versions))]
    public virtual GpCalculationSettings Settings { get; set; } = null!;
}
