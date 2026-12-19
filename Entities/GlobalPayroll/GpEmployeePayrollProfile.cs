#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("EmployeePayrollProfile", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_EmployeePayrollProfile_PublicId", IsUnique = true)]
public class GpEmployeePayrollProfile
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    /// <summary>Internal FK to emp.Employee.Id (tenant-scoped at service layer).</summary>
    public long EmployeeId { get; set; }

    public Guid EmployeePublicId { get; set; }

    [StringLength(30)]
    public string EmployeeCode { get; set; } = null!;

    public long OrganizationId { get; set; }

    public long LegalEntityId { get; set; }

    [StringLength(2)]
    public string CountryCode { get; set; } = null!;

    [StringLength(100)]
    public string? Jurisdiction { get; set; }

    [StringLength(3)]
    [Unicode(false)]
    public string CurrencyCode { get; set; } = null!;

    [StringLength(80)]
    public string? PayrollGroup { get; set; }

    [StringLength(30)]
    public string PayFrequency { get; set; } = "Monthly";

    /// <summary>Optional link to a salary structure (template or future gp structure). No hard FK.</summary>
    public long? SalaryStructureId { get; set; }

    [Precision(18, 4)]
    public decimal BaseSalary { get; set; }

    [StringLength(500)]
    public string? SalaryRevisionReason { get; set; }

    /// <summary>Published Configuration Profile binding (exact versioned row).</summary>
    public long? ConfigurationProfileId { get; set; }

    /// <summary>Snapshot of profile VersionLabel at assignment time.</summary>
    [StringLength(40)]
    public string? ConfigurationProfileVersionLabel { get; set; }

    public DateOnly? ProfileEffectiveFrom { get; set; }

    public DateOnly? ProfileEffectiveTo { get; set; }

    public string? TaxProfileJson { get; set; }

    /// <summary>Country-config-driven employee field values (not a universal form dump).</summary>
    public string? FieldValuesJson { get; set; }

    /// <summary>Employee statutory eligibility/elections — rule refs only, never rates.</summary>
    public string? StatutoryAssignmentsJson { get; set; }

    /// <summary>Payment details JSON. Sensitive account numbers stored masked/encrypted only.</summary>
    public string? PaymentDetailsJson { get; set; }

    /// <summary>Ready | Incomplete | Blocked</summary>
    [StringLength(30)]
    public string ReadinessStatus { get; set; } = "Incomplete";

    public string? ReadinessDetailsJson { get; set; }

    [StringLength(30)]
    public string EmploymentType { get; set; } = "Permanent";

    /// <summary>Payroll employee category used for salary-structure eligibility (e.g. Regular, Intern).</summary>
    [StringLength(80)]
    public string? EmployeeCategory { get; set; }

    /// <summary>
    /// Required when assigning a salary structure that is not mapped to <see cref="EmployeeCategory"/>.
    /// Audited via profile activity; never silently applied without a reason.
    /// </summary>
    [StringLength(500)]
    public string? CategoryStructureOverrideReason { get; set; }

    public DateOnly? EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = "Draft";

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public bool IsDeleted { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(OrganizationId))]
    public virtual GpOrganization Organization { get; set; } = null!;

    [ForeignKey(nameof(LegalEntityId))]
    public virtual GpLegalEntity LegalEntity { get; set; } = null!;

    [ForeignKey(nameof(ConfigurationProfileId))]
    public virtual GpPayrollConfigurationProfile? ConfigurationProfile { get; set; }

    [InverseProperty(nameof(GpEmployeePayrollComponentOverride.Profile))]
    public virtual ICollection<GpEmployeePayrollComponentOverride> ComponentOverrides { get; set; } =
        new List<GpEmployeePayrollComponentOverride>();

    [InverseProperty(nameof(GpEmployeePayrollProfileActivity.Profile))]
    public virtual ICollection<GpEmployeePayrollProfileActivity> Activities { get; set; } =
        new List<GpEmployeePayrollProfileActivity>();
}
