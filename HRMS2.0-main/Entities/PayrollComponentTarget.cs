#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("PayrollComponentTarget", Schema = "pay")]
public class PayrollComponentTarget
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public long PayrollComponentId { get; set; }

    [StringLength(30)]
    public string TargetType { get; set; } = null!;

    public long TargetId { get; set; }

    /// <summary>String key for category / employment-type targets (TargetId is 0).</summary>
    [StringLength(60)]
    public string? TargetKey { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }
}
