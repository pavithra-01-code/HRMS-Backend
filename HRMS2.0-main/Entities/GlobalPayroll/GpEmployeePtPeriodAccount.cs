#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

/// <summary>
/// Persists Global Payroll PT half-year accrual (gp schema only — not India V1 pay.EmployeePtPeriodAccount).
/// </summary>
[Table("EmployeePtPeriodAccount", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_EmployeePtPeriodAccount_PublicId", IsUnique = true)]
[Index(nameof(CompanyId), nameof(EmployeeId), nameof(AssessmentPeriodKey),
    Name = "UX_gp_EmployeePtPeriodAccount_EmpPeriod", IsUnique = true)]
public class GpEmployeePtPeriodAccount
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    [StringLength(20)]
    public string AssessmentPeriodKey { get; set; } = null!;

    public DateOnly PeriodStart { get; set; }

    public DateOnly PeriodEnd { get; set; }

    [StringLength(40)]
    public string? RuleCode { get; set; }

    [Precision(18, 2)]
    public decimal CumulativePtWage { get; set; }

    [Precision(18, 2)]
    public decimal SelectedSlabAmount { get; set; }

    [Precision(18, 2)]
    public decimal HalfYearlyLiability { get; set; }

    [Precision(18, 2)]
    public decimal TotalDeducted { get; set; }

    [Precision(18, 2)]
    public decimal RemainingLiability { get; set; }

    /// <summary>JSON array of yyyy-MM month keys already processed.</summary>
    public string? ProcessedMonthsJson { get; set; }

    /// <summary>JSON ledger of monthly PT wage / slab / deduction rows.</summary>
    public string? LedgerJson { get; set; }

    public DateOnly? LastPayrollPeriodStart { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = "Open";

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
