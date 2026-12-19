#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("PayrollFormulaTestCase", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_PayrollFormulaTestCase_PublicId", IsUnique = true)]
public class GpPayrollFormulaTestCase
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long FormulaVersionId { get; set; }

    [StringLength(200)]
    public string Name { get; set; } = "Default";

    public string InputsJson { get; set; } = "{}";

    [Precision(18, 6)]
    public decimal ExpectedResult { get; set; }

    [Precision(18, 6)]
    public decimal? LastActualResult { get; set; }

    public bool? LastPassed { get; set; }

    [Precision(3)]
    public DateTime? LastRunDate { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    public bool IsDeleted { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(FormulaVersionId))]
    [InverseProperty(nameof(GpPayrollFormulaVersion.TestCases))]
    public virtual GpPayrollFormulaVersion FormulaVersion { get; set; } = null!;
}
