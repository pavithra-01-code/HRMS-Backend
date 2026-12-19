#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("PayrollAuditLog", Schema = "pay")]
[Index("CompanyId", "CreatedDate", Name = "IX_pay_PayrollAuditLog_CreatedDate")]
[Index("CompanyId", "EmployeeId", Name = "IX_pay_PayrollAuditLog_EmployeeId")]
public partial class PayrollAuditLog
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public long? UserId { get; set; }

    public long? EmployeeId { get; set; }

    [StringLength(60)]
    public string ActionType { get; set; } = null!;

    [StringLength(30)]
    public string ActionStatus { get; set; } = null!;

    [StringLength(500)]
    public string? Reason { get; set; }

    [StringLength(64)]
    public string? IpAddress { get; set; }

    [StringLength(512)]
    public string? UserAgent { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("PayrollAuditLogs")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("PayrollAuditLogs")]
    public virtual Employee? Employee { get; set; }

    [ForeignKey("UserId")]
    [InverseProperty("PayrollAuditLogs")]
    public virtual User? User { get; set; }
}
