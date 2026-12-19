#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("PayrollLegalEntity", Schema = "pay")]
[Index("PublicId", Name = "UX_pay_PayrollLegalEntity_PublicId", IsUnique = true)]
public class PayrollLegalEntity
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(50)]
    public string Code { get; set; } = null!;

    [StringLength(200)]
    public string Name { get; set; } = null!;

    [StringLength(2)]
    public string CountryCode { get; set; } = null!;

    [StringLength(3)]
    [Unicode(false)]
    public string CurrencyCode { get; set; } = null!;

    [StringLength(20)]
    public string? Locale { get; set; }

    [StringLength(64)]
    public string? TimeZoneId { get; set; }

    [StringLength(100)]
    public string? RegistrationNumber { get; set; }

    [StringLength(100)]
    public string? TaxIdentifier { get; set; }

    public bool IsDefault { get; set; }

    public DateOnly EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public bool IsDeleted { get; set; }

    public bool IsActive { get; set; } = true;

    public byte[] VersionNo { get; set; } = null!;

    [InverseProperty(nameof(EmployeeEmploymentAssignment.LegalEntity))]
    public virtual ICollection<EmployeeEmploymentAssignment> EmploymentAssignments { get; set; } = new List<EmployeeEmploymentAssignment>();
}
