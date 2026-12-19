#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("SalaryStructure", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_SalaryStructure_PublicId", IsUnique = true)]
public class GpSalaryStructure
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(50)]
    public string Code { get; set; } = null!;

    [StringLength(200)]
    public string Name { get; set; } = null!;

    [StringLength(500)]
    public string? Description { get; set; }

    [StringLength(2)]
    public string CountryCode { get; set; } = "IN";

    /// <summary>Legacy single category (kept for compatibility / display). Prefer <see cref="EligibleEmployeeCategoriesJson"/>.</summary>
    [StringLength(80)]
    public string? EmployeeCategory { get; set; }

    /// <summary>JSON array of eligible employee category codes (e.g. ["Regular","Probationary"]).</summary>
    public string? EligibleEmployeeCategoriesJson { get; set; }

    [StringLength(40)]
    public string? SalaryBasis { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = "Draft";

    public long? CurrentVersionId { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public bool IsDeleted { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(CurrentVersionId))]
    public virtual GpSalaryStructureVersion? CurrentVersion { get; set; }

    [InverseProperty(nameof(GpSalaryStructureVersion.Structure))]
    public virtual ICollection<GpSalaryStructureVersion> Versions { get; set; } =
        new List<GpSalaryStructureVersion>();

    [InverseProperty(nameof(GpSalaryStructureActivity.Structure))]
    public virtual ICollection<GpSalaryStructureActivity> Activities { get; set; } =
        new List<GpSalaryStructureActivity>();
}
