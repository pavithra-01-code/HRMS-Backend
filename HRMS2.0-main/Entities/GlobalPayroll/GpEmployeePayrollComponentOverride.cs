#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("EmployeePayrollComponentOverride", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_EmpPayrollCompOverride_PublicId", IsUnique = true)]
public class GpEmployeePayrollComponentOverride
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long ProfileId { get; set; }

    [StringLength(50)]
    public string ComponentCode { get; set; } = null!;

    [StringLength(200)]
    public string? ComponentName { get; set; }

    [StringLength(30)]
    public string OverrideType { get; set; } = "Amount";

    [Precision(18, 6)]
    public decimal? OverrideValue { get; set; }

    [StringLength(1000)]
    public string? FormulaExpression { get; set; }

    [StringLength(500)]
    public string? Notes { get; set; }

    public DateOnly? EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = "Active";

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public bool IsDeleted { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(ProfileId))]
    [InverseProperty(nameof(GpEmployeePayrollProfile.ComponentOverrides))]
    public virtual GpEmployeePayrollProfile Profile { get; set; } = null!;
}
