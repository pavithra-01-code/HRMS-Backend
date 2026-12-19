#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("CalculationSettingsActivity", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_CalculationSettingsActivity_PublicId", IsUnique = true)]
public class GpCalculationSettingsActivity
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long SettingsId { get; set; }

    public long? VersionId { get; set; }

    [StringLength(40)]
    public string Action { get; set; } = null!;

    [StringLength(500)]
    public string Summary { get; set; } = null!;

    public long? ActorUserId { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    [ForeignKey(nameof(SettingsId))]
    [InverseProperty(nameof(GpCalculationSettings.Activities))]
    public virtual GpCalculationSettings Settings { get; set; } = null!;
}
