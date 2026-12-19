#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities.GlobalPayroll;

[Table("TemplatePolicyMapping", Schema = "gp")]
public class GpTemplatePolicyMapping
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long TemplateVersionId { get; set; }

    [StringLength(60)]
    public string PolicyKey { get; set; } = null!;

    [StringLength(150)]
    public string PolicyName { get; set; } = null!;

    [StringLength(300)]
    public string? PolicyValue { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = "Active";

    public bool IsDeleted { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(TemplateVersionId))]
    [InverseProperty(nameof(GpConfigurationTemplateVersion.PolicyMappings))]
    public virtual GpConfigurationTemplateVersion Version { get; set; } = null!;
}
