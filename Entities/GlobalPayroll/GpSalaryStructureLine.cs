#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("SalaryStructureLine", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_SalaryStructureLine_PublicId", IsUnique = true)]
public class GpSalaryStructureLine
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long StructureVersionId { get; set; }

    [StringLength(50)]
    public string ComponentCode { get; set; } = null!;

    [StringLength(150)]
    public string? ComponentName { get; set; }

    [StringLength(40)]
    public string LineType { get; set; } = "Fixed";

    [StringLength(80)]
    public string? FormulaReference { get; set; }

    [Precision(18, 6)]
    public decimal? FixedAmount { get; set; }

    [Precision(18, 6)]
    public decimal? PercentOfBase { get; set; }

    [StringLength(80)]
    public string? PercentBase { get; set; }

    public int SortOrder { get; set; }

    public bool IsDeleted { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(StructureVersionId))]
    [InverseProperty(nameof(GpSalaryStructureVersion.Lines))]
    public virtual GpSalaryStructureVersion Version { get; set; } = null!;
}
