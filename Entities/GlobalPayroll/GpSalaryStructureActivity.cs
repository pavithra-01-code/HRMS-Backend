#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("SalaryStructureActivity", Schema = "gp")]
public class GpSalaryStructureActivity
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long StructureId { get; set; }

    public long? StructureVersionId { get; set; }

    [StringLength(40)]
    public string Action { get; set; } = null!;

    [StringLength(500)]
    public string Summary { get; set; } = null!;

    public long? ActorUserId { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    [ForeignKey(nameof(StructureId))]
    [InverseProperty(nameof(GpSalaryStructure.Activities))]
    public virtual GpSalaryStructure Structure { get; set; } = null!;
}
