#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("PayrollLine", Schema = "pay")]
[Index("CompanyId", "EmployeeId", Name = "IX_pay_PayrollLine_EmployeeId")]
[Index("PublicId", Name = "UX_pay_PayrollLine_PublicId", IsUnique = true)]
public partial class PayrollLine
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long PayrollRunId { get; set; }

    public long EmployeeId { get; set; }

    [Column(TypeName = "decimal(6, 2)")]
    public decimal? PayableDays { get; set; }

    [Column(TypeName = "decimal(6, 2)")]
    public decimal? LopDays { get; set; }

    [Column(TypeName = "decimal(6, 2)")]
    public decimal? WorkingDays { get; set; }

    [Column(TypeName = "decimal(6, 2)")]
    public decimal? DaysWorked { get; set; }

    [Column(TypeName = "decimal(6, 2)")]
    public decimal? LeaveDays { get; set; }

    [Column(TypeName = "decimal(6, 2)")]
    public decimal? LateDays { get; set; }

    [Column(TypeName = "decimal(6, 2)")]
    public decimal? PaidLeaveDays { get; set; }

    [Column(TypeName = "decimal(6, 2)")]
    public decimal? OtherApprovedPaidDays { get; set; }

    [Column(TypeName = "decimal(6, 2)")]
    public decimal? UnpaidDays { get; set; }

    [Column(TypeName = "decimal(6, 2)")]
    public decimal? WeeklyOffDays { get; set; }

    [Column(TypeName = "decimal(6, 2)")]
    public decimal? HolidayDays { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? LopDeductionAmount { get; set; }

    [StringLength(30)]
    public string? AttendanceReviewStatus { get; set; }

    [StringLength(500)]
    public string? AttendanceReviewRemarks { get; set; }

    [Column(TypeName = "decimal(6, 2)")]
    public decimal? NightShiftDays { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal? MasterSalary { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal GrossAmount { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal TotalDeductions { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal NetAmount { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    [StringLength(20)]
    public string? VerificationStatus { get; set; }

    [StringLength(500)]
    public string? VerificationRemarks { get; set; }

    public string? CalculationTrace { get; set; }

    [StringLength(1000)]
    public string? RuleVersions { get; set; }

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

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("PayrollLines")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("PayrollLines")]
    public virtual Employee Employee { get; set; } = null!;

    [InverseProperty("PayrollLine")]
    public virtual ICollection<PayrollLineComponent> PayrollLineComponents { get; set; } = new List<PayrollLineComponent>();

    [ForeignKey("PayrollRunId")]
    [InverseProperty("PayrollLines")]
    public virtual PayrollRun PayrollRun { get; set; } = null!;

    [InverseProperty("PayrollLine")]
    public virtual ICollection<Payslip> Payslips { get; set; } = new List<Payslip>();
}
