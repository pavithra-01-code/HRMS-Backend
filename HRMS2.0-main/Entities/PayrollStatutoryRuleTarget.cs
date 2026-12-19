#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("PayrollStatutoryRuleTarget", Schema = "pay")]
public class PayrollStatutoryRuleTarget
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public long PayrollStatutoryRuleId { get; set; }

    [StringLength(30)]
    public string TargetType { get; set; } = null!;

    public long TargetId { get; set; }

    /// <summary>String key for category targets (TargetId is 0).</summary>
    [StringLength(60)]
    public string? TargetKey { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }
}
