#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities;

[Table("GlobalTaxFrameworkVersion", Schema = "pay")]
public class GlobalTaxFrameworkVersion
{
    [Key]
    public long Id { get; set; }
    public Guid PublicId { get; set; }
    [StringLength(3)] public string CountryCode { get; set; } = "";
    [StringLength(80)] public string FrameworkCode { get; set; } = "";
    [StringLength(40)] public string VersionCode { get; set; } = "";
    [StringLength(500)] public string? LegalReference { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    [StringLength(30)] public string ApprovalStatus { get; set; } = "Draft";
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}
