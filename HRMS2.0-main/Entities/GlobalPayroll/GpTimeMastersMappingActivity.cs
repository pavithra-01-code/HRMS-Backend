#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("TimeMastersMappingActivity", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_TimeMastersMappingActivity_PublicId", IsUnique = true)]
public class GpTimeMastersMappingActivity
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long MappingId { get; set; }

    [StringLength(40)]
    public string Action { get; set; } = null!;

    [StringLength(500)]
    public string Summary { get; set; } = null!;

    public long? ActorUserId { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    [ForeignKey(nameof(MappingId))]
    [InverseProperty(nameof(GpTimeMastersMapping.Activities))]
    public virtual GpTimeMastersMapping Mapping { get; set; } = null!;
}
