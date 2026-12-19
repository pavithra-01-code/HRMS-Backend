#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("PayrollAdjustment", Schema = "pay")]
[Index("CompanyId", "EmployeeId", Name = "IX_pay_PayrollAdjustment_EmployeeId")]
[Index("PublicId", Name = "UX_pay_PayrollAdjustment_PublicId", IsUnique = true)]
public partial class PayrollAdjustment
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public long? SourcePayrollRunId { get; set; }

    public long? ApplyPayrollRunId { get; set; }

    [StringLength(30)]
    public string AdjustmentType { get; set; } = null!;

    [Column(TypeName = "decimal(18, 2)")]
    public decimal Amount { get; set; }

    [StringLength(3)]
    [Unicode(false)]
    public string CurrencyCode { get; set; } = null!;

    [StringLength(500)]
    public string Reason { get; set; } = null!;

    [StringLength(30)]
    public string Status { get; set; } = null!;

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

    [ForeignKey("ApplyPayrollRunId")]
    [InverseProperty("PayrollAdjustmentApplyPayrollRuns")]
    public virtual PayrollRun? ApplyPayrollRun { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("PayrollAdjustments")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("PayrollAdjustments")]
    public virtual Employee Employee { get; set; } = null!;

    [ForeignKey("SourcePayrollRunId")]
    [InverseProperty("PayrollAdjustmentSourcePayrollRuns")]
    public virtual PayrollRun? SourcePayrollRun { get; set; }
}
