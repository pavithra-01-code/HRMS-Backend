#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("EmployeeHistory", Schema = "emp")]
[Index("CompanyId", "EmployeeId", "EffectiveDate", Name = "IX_emp_EmployeeHistory_EmployeeId_EffectiveDate")]
public partial class EmployeeHistory
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    [StringLength(60)]
    public string ChangeType { get; set; } = null!;

    public DateOnly EffectiveDate { get; set; }

    [StringLength(1000)]
    public string? OldValue { get; set; }

    [StringLength(1000)]
    public string? NewValue { get; set; }

    [StringLength(1000)]
    public string? Remarks { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("EmployeeHistories")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("EmployeeHistories")]
    public virtual Employee Employee { get; set; } = null!;
}
