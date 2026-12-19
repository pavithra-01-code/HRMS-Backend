#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("StatutoryRule", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_StatutoryRule_PublicId", IsUnique = true)]
public class GpStatutoryRule
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(50)]
    public string Code { get; set; } = null!;

    [StringLength(200)]
    public string Name { get; set; } = null!;

    [StringLength(500)]
    public string? Description { get; set; }

    [StringLength(2)]
    public string CountryCode { get; set; } = "IN";

    [StringLength(40)]
    public string RuleType { get; set; } = "Contribution";

    [StringLength(30)]
    public string Status { get; set; } = "Draft";

    public long? CurrentVersionId { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public bool IsDeleted { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(CurrentVersionId))]
    public virtual GpStatutoryRuleVersion? CurrentVersion { get; set; }

    [InverseProperty(nameof(GpStatutoryRuleVersion.Rule))]
    public virtual ICollection<GpStatutoryRuleVersion> Versions { get; set; } =
        new List<GpStatutoryRuleVersion>();

    [InverseProperty(nameof(GpStatutoryRuleActivity.Rule))]
    public virtual ICollection<GpStatutoryRuleActivity> Activities { get; set; } =
        new List<GpStatutoryRuleActivity>();
}
