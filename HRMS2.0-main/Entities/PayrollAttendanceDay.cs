#nullable enable
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

/// <summary>Immutable day-level attendance snapshot frozen against a payroll line at fetch/process time.</summary>
[Table("PayrollAttendanceDay", Schema = "pay")]
[Index("CompanyId", "PayrollLineId", "AttendanceDate", Name = "UX_pay_PayrollAttendanceDay_LineDate", IsUnique = true)]
public sealed class PayrollAttendanceDay
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long PayrollRunId { get; set; }

    public long PayrollLineId { get; set; }

    public DateOnly AttendanceDate { get; set; }

    [StringLength(40)]
    public string Kind { get; set; } = null!;

    [Column(TypeName = "decimal(6, 2)")]
    public decimal Unit { get; set; }

    [StringLength(40)]
    public string Source { get; set; } = null!;

    [StringLength(200)]
    public string? Note { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [ForeignKey("CompanyId")]
    public Company Company { get; set; } = null!;

    [ForeignKey("PayrollLineId")]
    public PayrollLine PayrollLine { get; set; } = null!;

    [ForeignKey("PayrollRunId")]
    public PayrollRun PayrollRun { get; set; } = null!;
}
