#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("EmployeeEmploymentAssignment", Schema = "pay")]
[Index("PublicId", Name = "UX_pay_EmployeeEmploymentAssignment_PublicId", IsUnique = true)]
public class EmployeeEmploymentAssignment
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public long LegalEntityId { get; set; }

    public long? BranchId { get; set; }

    [StringLength(2)]
    public string WorkCountryCode { get; set; } = null!;

    [StringLength(2)]
    public string? TaxResidenceCountryCode { get; set; }

    public DateOnly EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    public bool IsDeleted { get; set; }

    public bool IsActive { get; set; } = true;

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(LegalEntityId))]
    [InverseProperty(nameof(PayrollLegalEntity.EmploymentAssignments))]
    public virtual PayrollLegalEntity LegalEntity { get; set; } = null!;
}
