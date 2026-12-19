#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("StatutoryRuleVersion", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_StatutoryRuleVersion_PublicId", IsUnique = true)]
public class GpStatutoryRuleVersion
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long RuleId { get; set; }

    [StringLength(40)]
    public string VersionLabel { get; set; } = null!;

    [StringLength(30)]
    public string Status { get; set; } = "Draft";

    public bool IsImmutable { get; set; }

    /// <summary>Rates / slabs JSON (country-adapter interpreted). Unverified development template.</summary>
    public string? RatesJson { get; set; }

    /// <summary>Optional slab table JSON.</summary>
    public string? SlabsJson { get; set; }

    [Precision(18, 6)]
    public decimal? EmployeeRate { get; set; }

    [Precision(18, 6)]
    public decimal? EmployerRate { get; set; }

    [Precision(18, 2)]
    public decimal? WageCeiling { get; set; }

    [Precision(18, 2)]
    public decimal? ContributionCeiling { get; set; }

    public DateOnly? EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    [Precision(3)]
    public DateTime? PublishedDate { get; set; }

    public long? PublishedBy { get; set; }

    public bool IsDeleted { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(RuleId))]
    [InverseProperty(nameof(GpStatutoryRule.Versions))]
    public virtual GpStatutoryRule Rule { get; set; } = null!;
}
