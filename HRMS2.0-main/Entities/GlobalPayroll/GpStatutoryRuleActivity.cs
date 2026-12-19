#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("StatutoryRuleActivity", Schema = "gp")]
public class GpStatutoryRuleActivity
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long RuleId { get; set; }

    public long? RuleVersionId { get; set; }

    [StringLength(40)]
    public string Action { get; set; } = null!;

    [StringLength(500)]
    public string Summary { get; set; } = null!;

    public long? ActorUserId { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    [ForeignKey(nameof(RuleId))]
    [InverseProperty(nameof(GpStatutoryRule.Activities))]
    public virtual GpStatutoryRule Rule { get; set; } = null!;
}
