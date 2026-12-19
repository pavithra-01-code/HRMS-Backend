#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities.GlobalPayroll;

[Table("TemplateFormulaMapping", Schema = "gp")]
public class GpTemplateFormulaMapping
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long TemplateVersionId { get; set; }

    [StringLength(80)]
    public string FormulaName { get; set; } = null!;

    [StringLength(40)]
    public string FormulaVersion { get; set; } = "v1.0";

    [StringLength(40)]
    public string FormulaType { get; set; } = "Fixed";

    [StringLength(50)]
    public string? MappedComponentCode { get; set; }

    [StringLength(200)]
    public string? Summary { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = "Active";

    public bool IsDeleted { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(TemplateVersionId))]
    [InverseProperty(nameof(GpConfigurationTemplateVersion.FormulaMappings))]
    public virtual GpConfigurationTemplateVersion Version { get; set; } = null!;
}
