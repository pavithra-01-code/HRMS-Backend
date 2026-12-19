#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("PayrollPolicyVersion", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_PayrollPolicyVersion_PublicId", IsUnique = true)]
public class GpPayrollPolicyVersion
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long PolicyId { get; set; }

    [StringLength(40)]
    public string VersionLabel { get; set; } = null!;

    [StringLength(30)]
    public string Status { get; set; } = "Draft";

    public bool IsImmutable { get; set; }

    /// <summary>Flexible policy key/value JSON bag.</summary>
    public string? PolicyJson { get; set; }

    [StringLength(30)]
    public string? PayrollFrequency { get; set; }

    [StringLength(40)]
    public string? ProrationRule { get; set; }

    [StringLength(40)]
    public string? LopRule { get; set; }

    [StringLength(40)]
    public string? RoundingRule { get; set; }

    [StringLength(40)]
    public string? OvertimeRule { get; set; }

    [StringLength(40)]
    public string? HolidayPayRule { get; set; }

    [StringLength(40)]
    public string? ArrearsRule { get; set; }

    [StringLength(40)]
    public string? NegativeNetHandling { get; set; }

    [StringLength(200)]
    public string? DeductionPriority { get; set; }

    public int? CutoffDay { get; set; }

    [StringLength(40)]
    public string? ApprovalWorkflow { get; set; }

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

    [ForeignKey(nameof(PolicyId))]
    [InverseProperty(nameof(GpPayrollPolicy.Versions))]
    public virtual GpPayrollPolicy Policy { get; set; } = null!;
}
