#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("PayrollFormulaActivity", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_PayrollFormulaActivity_PublicId", IsUnique = true)]
public class GpPayrollFormulaActivity
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long FormulaId { get; set; }

    public long? FormulaVersionId { get; set; }

    [StringLength(40)]
    public string Action { get; set; } = null!;

    [StringLength(500)]
    public string Summary { get; set; } = null!;

    public long? ActorUserId { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    [ForeignKey(nameof(FormulaId))]
    [InverseProperty(nameof(GpPayrollFormula.Activities))]
    public virtual GpPayrollFormula Formula { get; set; } = null!;
}
