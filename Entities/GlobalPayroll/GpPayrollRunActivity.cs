#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("PayrollRunActivity", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_PayrollRunActivity_PublicId", IsUnique = true)]
public class GpPayrollRunActivity
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long RunId { get; set; }

    [StringLength(40)]
    public string Action { get; set; } = null!;

    [StringLength(500)]
    public string Summary { get; set; } = null!;

    public long? ActorUserId { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    [ForeignKey(nameof(RunId))]
    [InverseProperty(nameof(GpPayrollRun.Activities))]
    public virtual GpPayrollRun Run { get; set; } = null!;
}
