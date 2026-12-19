#nullable enable
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("EmployeeTdsAnnualAccount", Schema = "pay")]
[Index("PublicId", Name = "UX_pay_EmployeeTdsAnnualAccount_PublicId", IsUnique = true)]
[Index("CompanyId", "EmployeeId", "FinancialYear", Name = "UX_pay_EmployeeTdsAnnualAccount_EmpFy", IsUnique = true)]
public partial class EmployeeTdsAnnualAccount
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    [StringLength(20)]
    public string FinancialYear { get; set; } = null!;

    [StringLength(20)]
    public string? TaxRegime { get; set; }

    [StringLength(20)]
    public string CalculationMode { get; set; } = "Yearly";

    [Column(TypeName = "decimal(18, 2)")]
    public decimal EstimatedAnnualTaxableIncome { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal YtdTaxableIncome { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal AnnualTaxLiability { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal YtdTdsDeducted { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal RemainingTax { get; set; }

    public int RemainingSalaryPayments { get; set; }

    /// <summary>Active | OnHold | Completed | RecalculationRequired</summary>
    [StringLength(30)]
    public string TdsStatus { get; set; } = "Active";

    [StringLength(500)]
    public string? HoldReason { get; set; }

    public DateOnly? HoldEffectiveFrom { get; set; }

    public long? HoldBy { get; set; }

    public DateOnly? ExpectedRejoinDate { get; set; }

    public DateOnly? ActualRejoinDate { get; set; }

    public Guid? ApplicableRulePublicId { get; set; }

    [StringLength(50)]
    public string? ApplicableRuleCode { get; set; }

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
