#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("TemplateComponent", Schema = "gp")]
public class GpTemplateComponent
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long TemplateVersionId { get; set; }

    [StringLength(50)]
    public string ComponentCode { get; set; } = null!;

    [StringLength(150)]
    public string ComponentName { get; set; } = null!;

    [StringLength(40)]
    public string Category { get; set; } = null!;

    [StringLength(40)]
    public string? CalculationType { get; set; }

    [StringLength(80)]
    public string? CalculationBase { get; set; }

    [StringLength(80)]
    public string? FormulaReference { get; set; }

    [StringLength(40)]
    public string? Taxability { get; set; }

    [StringLength(40)]
    public string? Pensionability { get; set; }

    public bool IsProrated { get; set; }

    public int SortOrder { get; set; }

    public DateOnly? EffectiveFrom { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = "Active";

    public bool IsDeleted { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(TemplateVersionId))]
    [InverseProperty(nameof(GpConfigurationTemplateVersion.Components))]
    public virtual GpConfigurationTemplateVersion Version { get; set; } = null!;
}
