#nullable enable
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("EmployeePtCalculationHistory", Schema = "pay")]
[Index("PublicId", Name = "UX_pay_EmployeePtCalculationHistory_PublicId", IsUnique = true)]
[Index("CompanyId", "EmployeeId", "AssessmentPeriodKey", Name = "IX_pay_EmployeePtHistory_EmpPeriod")]
[Index("CompanyId", "PayrollRunId", "EmployeeId", Name = "UX_pay_EmployeePtHistory_RunEmp", IsUnique = true)]
public partial class EmployeePtCalculationHistory
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public long? PayrollRunId { get; set; }

    public long? PayrollLineId { get; set; }

    [StringLength(20)]
    public string AssessmentPeriodKey { get; set; } = null!;

    public DateOnly PeriodStart { get; set; }

    public DateOnly PeriodEnd { get; set; }

    public DateOnly PayrollPeriodStart { get; set; }

    [StringLength(30)]
    public string MonthAction { get; set; } = "Advance";

    [Column(TypeName = "decimal(18, 2)")]
    public decimal CurrentEarnedGross { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal CumulativeEarnedGross { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal HalfYearlyLiability { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal PreviousDeductions { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal CurrentDeduction { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal CreditRefund { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal MonthlyAdvance { get; set; }

    [StringLength(40)]
    public string? CalculationVersion { get; set; }

    public string? DetailJson { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    public bool IsDeleted { get; set; }
}
