#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("PayrollFormulaDependency", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_PayrollFormulaDependency_PublicId", IsUnique = true)]
public class GpPayrollFormulaDependency
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long FromFormulaVersionId { get; set; }

    [StringLength(50)]
    public string? DependsOnFormulaCode { get; set; }

    [StringLength(50)]
    public string? DependsOnComponentCode { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public bool IsDeleted { get; set; }

    [ForeignKey(nameof(FromFormulaVersionId))]
    [InverseProperty(nameof(GpPayrollFormulaVersion.Dependencies))]
    public virtual GpPayrollFormulaVersion FormulaVersion { get; set; } = null!;
}
