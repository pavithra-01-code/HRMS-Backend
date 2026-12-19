#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("PayrollComponentVersion", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_PayrollComponentVersion_PublicId", IsUnique = true)]
public class GpPayrollComponentVersion
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long ComponentId { get; set; }

    [StringLength(40)]
    public string VersionLabel { get; set; } = null!;

    [StringLength(30)]
    public string Status { get; set; } = "Draft";

    public bool IsImmutable { get; set; }

    [StringLength(40)]
    public string? CalculationType { get; set; }

    [StringLength(80)]
    public string? FormulaReference { get; set; }

    [StringLength(80)]
    public string? CalculationBase { get; set; }

    [StringLength(40)]
    public string? Taxability { get; set; }

    [StringLength(40)]
    public string? Pensionability { get; set; }

    [StringLength(80)]
    public string? SocialInsuranceClassification { get; set; }

    [StringLength(80)]
    public string? EmployerContributionClassification { get; set; }

    [StringLength(40)]
    public string? ProrationRule { get; set; }

    [StringLength(40)]
    public string? RoundingRule { get; set; }

    public DateOnly? EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    public string? CountryApplicabilityJson { get; set; }

    [StringLength(10)]
    public string? CurrencyCode { get; set; }

    public string? EligibilityJson { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public bool IsDeleted { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(ComponentId))]
    [InverseProperty(nameof(GpPayrollComponent.Versions))]
    public virtual GpPayrollComponent Component { get; set; } = null!;
}
