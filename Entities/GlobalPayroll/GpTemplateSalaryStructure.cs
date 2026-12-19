#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities.GlobalPayroll;

[Table("TemplateSalaryStructure", Schema = "gp")]
public class GpTemplateSalaryStructure
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long TemplateVersionId { get; set; }

    [StringLength(50)]
    public string StructureCode { get; set; } = null!;

    [StringLength(150)]
    public string StructureName { get; set; } = null!;

    [StringLength(80)]
    public string? EmployeeCategory { get; set; }

    [StringLength(40)]
    public string? SalaryBasis { get; set; }

    [StringLength(500)]
    public string? ComponentSummary { get; set; }

    public DateOnly? EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = "Active";

    public bool IsDeleted { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(TemplateVersionId))]
    [InverseProperty(nameof(GpConfigurationTemplateVersion.SalaryStructures))]
    public virtual GpConfigurationTemplateVersion Version { get; set; } = null!;
}
