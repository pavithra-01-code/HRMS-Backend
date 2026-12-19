#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities;

[Table("CompanyTaxRoute", Schema = "pay")]
public class CompanyTaxRoute
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long? LegalEntityId { get; set; }

    [StringLength(3)]
    public string CountryCode { get; set; } = "IN";

    [StringLength(40)]
    public string EngineVersion { get; set; } = "IndiaTdsV1";

    [StringLength(80)]
    public string LegalFrameworkVersion { get; set; } = "Legacy-India-TDS-V1";

    [StringLength(40)]
    public string TaxPeriodCode { get; set; } = "";

    [StringLength(40)]
    public string RuleSetRevision { get; set; } = "legacy-v1";

    public DateOnly EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    [StringLength(30)]
    public string ActivationStatus { get; set; } = "Active";

    public bool RequiresSignOff { get; set; } = true;

    public long? SignedOffBy { get; set; }

    public DateTime? SignedOffAt { get; set; }

    [StringLength(1000)]
    public string? SignOffNotes { get; set; }

    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public bool IsDeleted { get; set; }

    [Timestamp]
    public byte[] VersionNo { get; set; } = null!;
}
