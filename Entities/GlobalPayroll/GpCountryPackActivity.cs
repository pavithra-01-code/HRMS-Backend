#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("CountryPackActivity", Schema = "gp")]
public class GpCountryPackActivity
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long? CompanyId { get; set; }

    public long CountryPackId { get; set; }

    public long? CountryPackVersionId { get; set; }

    [StringLength(40)]
    public string Action { get; set; } = null!;

    [StringLength(500)]
    public string Summary { get; set; } = null!;

    public long? ActorUserId { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    [ForeignKey(nameof(CountryPackId))]
    [InverseProperty(nameof(GpCountryPack.Activities))]
    public virtual GpCountryPack CountryPack { get; set; } = null!;
}
