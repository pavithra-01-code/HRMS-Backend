#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("PayslipTemplate", Schema = "pay")]
[Index("PublicId", Name = "UX_pay_PayslipTemplate_PublicId", IsUnique = true)]
public partial class PayslipTemplate
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long? BranchId { get; set; }

    [StringLength(50)]
    public string Code { get; set; } = null!;

    [StringLength(150)]
    public string Name { get; set; } = null!;

    [StringLength(500)]
    public string? Description { get; set; }

    /// <summary>Classic | ProfessionalBlackGold</summary>
    [StringLength(40)]
    public string LayoutStyle { get; set; } = "Classic";

    [StringLength(20)]
    public string PasswordType { get; set; } = "Pan";

    public string? HeaderJson { get; set; }

    public bool IsDefault { get; set; }

    public DateOnly EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    [Precision(3)]
    public DateTime? DeletedDate { get; set; }

    public long? DeletedBy { get; set; }

    public bool IsDeleted { get; set; }

    public bool IsActive { get; set; }

    [Timestamp]
    public byte[] VersionNo { get; set; } = null!;
}
