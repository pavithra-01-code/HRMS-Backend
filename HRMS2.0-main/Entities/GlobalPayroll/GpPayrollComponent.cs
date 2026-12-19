#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("PayrollComponent", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_PayrollComponent_PublicId", IsUnique = true)]
public class GpPayrollComponent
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

    [StringLength(40)]
    public string Category { get; set; } = "Earnings";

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
    public virtual GpPayrollComponentVersion? CurrentVersion { get; set; }

    [InverseProperty(nameof(GpPayrollComponentVersion.Component))]
    public virtual ICollection<GpPayrollComponentVersion> Versions { get; set; } =
        new List<GpPayrollComponentVersion>();

    [InverseProperty(nameof(GpPayrollComponentActivity.Component))]
    public virtual ICollection<GpPayrollComponentActivity> Activities { get; set; } =
        new List<GpPayrollComponentActivity>();
}
