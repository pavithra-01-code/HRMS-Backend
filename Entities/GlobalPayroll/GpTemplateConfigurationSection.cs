#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("TemplateConfigurationSection", Schema = "gp")]
public class GpTemplateConfigurationSection
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long TemplateVersionId { get; set; }

    [StringLength(60)]
    public string SectionKey { get; set; } = null!;

    [StringLength(30)]
    public string Status { get; set; } = "NotConfigured";

    [StringLength(300)]
    public string? Summary { get; set; }

    public bool IsMandatory { get; set; } = true;

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public bool IsDeleted { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(TemplateVersionId))]
    [InverseProperty(nameof(GpConfigurationTemplateVersion.ConfigurationSections))]
    public virtual GpConfigurationTemplateVersion Version { get; set; } = null!;
}
