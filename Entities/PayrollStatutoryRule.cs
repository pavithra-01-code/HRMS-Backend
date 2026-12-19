#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("PayrollStatutoryRule", Schema = "pay")]
[Index("PublicId", Name = "UX_pay_PayrollStatutoryRule_PublicId", IsUnique = true)]
public partial class PayrollStatutoryRule
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(50)]
    public string RuleCode { get; set; } = null!;

    [StringLength(150)]
    public string Name { get; set; } = null!;

    [StringLength(30)]
    public string RuleType { get; set; } = null!;

    [StringLength(100)]
    public string? State { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? MinSalary { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? MaxSalary { get; set; }

    [Column(TypeName = "decimal(7, 4)")]
    public decimal? EmployeeRate { get; set; }

    [Column(TypeName = "decimal(7, 4)")]
    public decimal? EmployerRate { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? FixedAmount { get; set; }

    public DateOnly EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }

    /// <summary>Comma-separated months 1-12 when deduction applies (e.g. PT "3,9").</summary>
    [StringLength(50)]
    public string? DeductionMonths { get; set; }

    /// <summary>Income bands as min:max:amount|... (max may be empty).</summary>
    public string? BandsCsv { get; set; }

    [StringLength(500)]
    public string? SourceReference { get; set; }

    /// <summary>Draft | PendingApproval | Approved | Active | Withdrawn</summary>
    [StringLength(30)]
    public string ConfigStatus { get; set; } = "Approved";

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

    [StringLength(20)]
    public string Applicability { get; set; } = "All";

    /// <summary>PfEligible | EsiEligible | PtEligible | LwfEligible | Taxable | Master | Gross | Basic | Selected</summary>
    [StringLength(30)]
    public string? WageBaseType { get; set; }

    /// <summary>Comma-separated component codes when WageBaseType = Selected.</summary>
    [StringLength(2000)]
    public string? WageComponentCodes { get; set; }

    /// <summary>Fixed | Percent | Slab</summary>
    [StringLength(20)]
    public string? ContributionType { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? EmployerFixedAmount { get; set; }

    [StringLength(30)]
    public string? TaxRegime { get; set; }

    [StringLength(20)]
    public string? FinancialYear { get; set; }

    /// <summary>JSON bag for rule-type checkboxes / extra conditions.</summary>
    public string? ConditionsJson { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("PayrollStatutoryRules")]
    public virtual Company Company { get; set; } = null!;
}
