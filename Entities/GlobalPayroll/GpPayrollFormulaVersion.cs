#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("PayrollFormulaVersion", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_PayrollFormulaVersion_PublicId", IsUnique = true)]
public class GpPayrollFormulaVersion
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long FormulaId { get; set; }

    [StringLength(40)]
    public string VersionLabel { get; set; } = "v0.1";

    [StringLength(30)]
    public string Status { get; set; } = "Draft";

    public bool IsImmutable { get; set; }

    public string AstJson { get; set; } = "{}";

    [StringLength(1000)]
    public string? ExpressionPreview { get; set; }

    [StringLength(30)]
    public string ReturnType { get; set; } = "Decimal";

    public int Precision { get; set; } = 2;

    [StringLength(30)]
    public string Rounding { get; set; } = "HalfUp";

    public DateOnly? EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    [Precision(3)]
    public DateTime? PublishedDate { get; set; }

    public long? PublishedBy { get; set; }

    public bool IsDeleted { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(FormulaId))]
    [InverseProperty(nameof(GpPayrollFormula.Versions))]
    public virtual GpPayrollFormula Formula { get; set; } = null!;

    [InverseProperty(nameof(GpPayrollFormulaTestCase.FormulaVersion))]
    public virtual ICollection<GpPayrollFormulaTestCase> TestCases { get; set; } =
        new List<GpPayrollFormulaTestCase>();

    [InverseProperty(nameof(GpPayrollFormulaDependency.FormulaVersion))]
    public virtual ICollection<GpPayrollFormulaDependency> Dependencies { get; set; } =
        new List<GpPayrollFormulaDependency>();
}
