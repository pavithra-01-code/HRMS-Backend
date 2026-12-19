#nullable enable
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("EmployeePtPeriodAccount", Schema = "pay")]
[Index("PublicId", Name = "UX_pay_EmployeePtPeriodAccount_PublicId", IsUnique = true)]
[Index("CompanyId", "EmployeeId", "AssessmentPeriodKey", Name = "UX_pay_EmployeePtPeriodAccount_EmpPeriod", IsUnique = true)]
public partial class EmployeePtPeriodAccount
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    /// <summary>Stable key e.g. 2025-H1 (Apr-Sep) or 2025-H2 (Oct-Mar spanning years).</summary>
    [StringLength(20)]
    public string AssessmentPeriodKey { get; set; } = null!;

    public DateOnly PeriodStart { get; set; }

    public DateOnly PeriodEnd { get; set; }

    [StringLength(30)]
    public string CalculationMethod { get; set; } = "HalfYearlyCumulative";

    [Column(TypeName = "decimal(18, 2)")]
    public decimal CumulativeEarnedGross { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal HalfYearlyLiability { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal AdvancesDeducted { get; set; }

    /// <summary>Outstanding half-yearly advances deferred due to zero earned gross (full LOP).</summary>
    [Column(TypeName = "decimal(18, 2)")]
    public decimal DeferredAdvances { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal AdjustmentsDeducted { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal CreditRefunded { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal TotalRetained { get; set; }

    public Guid? ApplicableRulePublicId { get; set; }

    [StringLength(50)]
    public string? ApplicableRuleCode { get; set; }

    /// <summary>Open | Reconciled | Credited</summary>
    [StringLength(30)]
    public string Status { get; set; } = "Open";

    [Precision(3)]
    public DateTime? LastCalculatedAt { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public bool IsDeleted { get; set; }

    [Timestamp]
    public byte[] VersionNo { get; set; } = null!;
}
