#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("PayrollReportingFxRate", Schema = "pay")]
public class PayrollReportingFxRate
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    [StringLength(3)]
    [Unicode(false)]
    public string FromCurrencyCode { get; set; } = null!;

    [StringLength(3)]
    [Unicode(false)]
    public string ToCurrencyCode { get; set; } = null!;

    [Column(TypeName = "decimal(18, 8)")]
    public decimal Rate { get; set; }

    public DateOnly RateDate { get; set; }

    [StringLength(50)]
    public string? Source { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }
}
