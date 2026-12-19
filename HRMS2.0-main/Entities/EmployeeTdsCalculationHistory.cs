#nullable enable
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("EmployeeTdsCalculationHistory", Schema = "pay")]
[Index("PublicId", Name = "UX_pay_EmployeeTdsCalculationHistory_PublicId", IsUnique = true)]
[Index("CompanyId", "EmployeeId", "FinancialYear", Name = "IX_pay_EmployeeTdsHistory_EmpFy")]
[Index("CompanyId", "PayrollRunId", "EmployeeId", Name = "UX_pay_EmployeeTdsHistory_RunEmp", IsUnique = true)]
public partial class EmployeeTdsCalculationHistory
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public long? PayrollRunId { get; set; }

    public long? PayrollLineId { get; set; }

    [StringLength(20)]
    public string FinancialYear { get; set; } = null!;

    [StringLength(20)]
    public string CalculationMode { get; set; } = "Yearly";

    [Column(TypeName = "decimal(18, 2)")]
    public decimal MonthlyTaxableIncome { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal EstimatedAnnualTaxableIncome { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal AnnualTaxLiability { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal PreviousTdsDeducted { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal CurrentTds { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal RemainingTax { get; set; }

    public int RemainingSalaryPayments { get; set; }

    [StringLength(40)]
    public string? CalculationVersion { get; set; }

    public string? DetailJson { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    public bool IsDeleted { get; set; }
}
