#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("EntityConfigurationSection", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_EntityConfigSection_PublicId", IsUnique = true)]
public class GpEntityConfigurationSection
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long LegalEntityId { get; set; }

    [StringLength(60)]
    public string SectionKey { get; set; } = null!;

    [StringLength(30)]
    public string Status { get; set; } = "NotConfigured";

    [StringLength(300)]
    public string? Summary { get; set; }

    public bool IsMandatory { get; set; } = true;

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public bool IsDeleted { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(LegalEntityId))]
    [InverseProperty(nameof(GpLegalEntity.ConfigurationSections))]
    public virtual GpLegalEntity LegalEntity { get; set; } = null!;
}
