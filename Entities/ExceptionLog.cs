#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("ExceptionLog", Schema = "plt")]
[Index("CompanyId", "CreatedDate", Name = "IX_plt_ExceptionLog_CreatedDate")]
public partial class ExceptionLog
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public Guid? CorrelationId { get; set; }

    [StringLength(2000)]
    public string Message { get; set; } = null!;

    public string? StackTrace { get; set; }

    [StringLength(200)]
    public string? Source { get; set; }

    [StringLength(500)]
    public string? RequestPath { get; set; }

    [StringLength(10)]
    public string? HttpMethod { get; set; }

    public int? StatusCode { get; set; }

    public long? UserId { get; set; }

    [StringLength(64)]
    public string? IpAddress { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("ExceptionLogs")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("UserId")]
    [InverseProperty("ExceptionLogs")]
    public virtual User? User { get; set; }
}
