#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("PayrollPolicy", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_PayrollPolicy_PublicId", IsUnique = true)]
public class GpPayrollPolicy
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
    public virtual GpPayrollPolicyVersion? CurrentVersion { get; set; }

    [InverseProperty(nameof(GpPayrollPolicyVersion.Policy))]
    public virtual ICollection<GpPayrollPolicyVersion> Versions { get; set; } =
        new List<GpPayrollPolicyVersion>();

    [InverseProperty(nameof(GpPayrollPolicyActivity.Policy))]
    public virtual ICollection<GpPayrollPolicyActivity> Activities { get; set; } =
        new List<GpPayrollPolicyActivity>();
}
