#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("SalaryStructureVersion", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_SalaryStructureVersion_PublicId", IsUnique = true)]
public class GpSalaryStructureVersion
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long StructureId { get; set; }

    [StringLength(40)]
    public string VersionLabel { get; set; } = null!;

    [StringLength(30)]
    public string Status { get; set; } = "Draft";

    public bool IsImmutable { get; set; }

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

    [ForeignKey(nameof(StructureId))]
    [InverseProperty(nameof(GpSalaryStructure.Versions))]
    public virtual GpSalaryStructure Structure { get; set; } = null!;

    [InverseProperty(nameof(GpSalaryStructureLine.Version))]
    public virtual ICollection<GpSalaryStructureLine> Lines { get; set; } =
        new List<GpSalaryStructureLine>();
}
