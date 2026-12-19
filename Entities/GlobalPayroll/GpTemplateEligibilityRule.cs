#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities.GlobalPayroll;

[Table("TemplateEligibilityRule", Schema = "gp")]
public class GpTemplateEligibilityRule
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long TemplateVersionId { get; set; }

    [StringLength(60)]
    public string RuleKey { get; set; } = null!;

    [StringLength(40)]
    public string RuleType { get; set; } = null!;

    [StringLength(200)]
    public string? RuleValue { get; set; }

    [StringLength(300)]
    public string? Summary { get; set; }

    public DateOnly? EffectiveFrom { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = "Active";

    public bool IsDeleted { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(TemplateVersionId))]
    [InverseProperty(nameof(GpConfigurationTemplateVersion.EligibilityRules))]
    public virtual GpConfigurationTemplateVersion Version { get; set; } = null!;
}
