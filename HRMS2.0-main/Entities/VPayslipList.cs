#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Keyless]
public partial class VPayslipList
{
    public long PayslipId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    [StringLength(30)]
    public string EmployeeCode { get; set; } = null!;

    [StringLength(201)]
    public string EmployeeName { get; set; } = null!;

    public long PayrollRunId { get; set; }

    [StringLength(50)]
    public string RunCode { get; set; } = null!;

    public int? PayrollMonth { get; set; }

    public int? PayrollYear { get; set; }

    [StringLength(3)]
    [Unicode(false)]
    public string CurrencyCode { get; set; } = null!;

    [Column(TypeName = "decimal(18, 2)")]
    public decimal GrossAmount { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal TotalDeductions { get; set; }

    [Column(TypeName = "decimal(18, 2)")]
    public decimal NetAmount { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    [Precision(3)]
    public DateTime? PublishedDate { get; set; }
}
