#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("PayrollRun", Schema = "pay")]
[Index("CompanyId", "PeriodEnd", Name = "IX_pay_PayrollRun_PeriodEnd")]
[Index("PublicId", Name = "UX_pay_PayrollRun_PublicId", IsUnique = true)]
public partial class PayrollRun
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(50)]
    public string RunCode { get; set; } = null!;

    public DateOnly PeriodStart { get; set; }

    public DateOnly PeriodEnd { get; set; }

    public DateOnly PayDate { get; set; }

    [StringLength(3)]
    [Unicode(false)]
    public string CurrencyCode { get; set; } = null!;

    public long? PayrollPolicyId { get; set; }

    public long? LegalEntityId { get; set; }

    [StringLength(2)]
    public string? CountryCode { get; set; }

    [StringLength(30)]
    public string? CountryPackCode { get; set; }

    [Column(TypeName = "decimal(18, 8)")]
    public decimal? ReportingFxRate { get; set; }

    [StringLength(3)]
    [Unicode(false)]
    public string? ReportingCurrencyCode { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    [StringLength(30)]
    public string? PayGroup { get; set; }

    [StringLength(20)]
    public string? EmployeeScope { get; set; }

    public long? ScopeDepartmentId { get; set; }

    /// <summary>CSV of EMPLOYEE_CATEGORY codes (e.g. JUNIOR). Empty = no category filter.</summary>
    [StringLength(200)]
    public string? ScopeCategoryCodes { get; set; }

    public int? PayrollMonth { get; set; }

    public int? PayrollYear { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal TotalGross { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal TotalDeductions { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal TotalNet { get; set; }

    [Precision(3)]
    public DateTime? AttendanceFetchedAt { get; set; }

    [Precision(3)]
    public DateTime? AttendanceApprovedAt { get; set; }

    [Precision(3)]
    public DateTime? ProcessedDate { get; set; }

    public long? ProcessedByUserId { get; set; }

    [Precision(3)]
    public DateTime? ApprovedDate { get; set; }

    public long? ApprovedByUserId { get; set; }

    [Precision(3)]
    public DateTime? ReleasedDate { get; set; }

    public long? ReleasedByUserId { get; set; }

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

    [ForeignKey("ApprovedByUserId")]
    [InverseProperty("PayrollRunApprovedByUsers")]
    public virtual User? ApprovedByUser { get; set; }

    [InverseProperty("ApplyPayrollRun")]
    public virtual ICollection<Bonu> Bonus { get; set; } = new List<Bonu>();

    [ForeignKey("CompanyId")]
    [InverseProperty("PayrollRuns")]
    public virtual Company Company { get; set; } = null!;

    [InverseProperty("ApplyPayrollRun")]
    public virtual ICollection<PayrollAdjustment> PayrollAdjustmentApplyPayrollRuns { get; set; } = new List<PayrollAdjustment>();

    [InverseProperty("SourcePayrollRun")]
    public virtual ICollection<PayrollAdjustment> PayrollAdjustmentSourcePayrollRuns { get; set; } = new List<PayrollAdjustment>();

    [InverseProperty("PayrollRun")]
    public virtual ICollection<PayrollLine> PayrollLines { get; set; } = new List<PayrollLine>();

    [ForeignKey("PayrollPolicyId")]
    [InverseProperty("PayrollRuns")]
    public virtual PayrollPolicy? PayrollPolicy { get; set; }

    [ForeignKey("ProcessedByUserId")]
    [InverseProperty("PayrollRunProcessedByUsers")]
    public virtual User? ProcessedByUser { get; set; }

    [ForeignKey("ReleasedByUserId")]
    [InverseProperty("PayrollRunReleasedByUsers")]
    public virtual User? ReleasedByUser { get; set; }
}
