#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("CountryPack", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_CountryPack_PublicId", IsUnique = true)]
public class GpCountryPack
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    /// <summary>Null = platform / AETRAM library pack.</summary>
    public long? CompanyId { get; set; }

    [StringLength(50)]
    public string Code { get; set; } = null!;

    [StringLength(200)]
    public string Name { get; set; } = null!;

    [StringLength(2)]
    public string CountryCode { get; set; } = null!;

    [StringLength(40)]
    public string VersionLabel { get; set; } = null!;

    [StringLength(3)]
    [Unicode(false)]
    public string CurrencyCode { get; set; } = null!;

    [StringLength(40)]
    public string? Region { get; set; }

    [StringLength(30)]
    public string? DefaultPayrollFrequency { get; set; }

    [StringLength(64)]
    public string? DefaultTimeZoneId { get; set; }

    [StringLength(40)]
    public string? DefaultFinancialYear { get; set; }

    [StringLength(20)]
    public string? DefaultWeekStart { get; set; }

    public int? CurrencyPrecision { get; set; }

    public long? CurrentVersionId { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = "Published";

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public bool IsDeleted { get; set; }

    public bool IsActive { get; set; } = true;

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(CurrentVersionId))]
    public virtual GpCountryPackVersion? CurrentVersion { get; set; }

    [InverseProperty(nameof(GpCountryPackVersion.CountryPack))]
    public virtual ICollection<GpCountryPackVersion> Versions { get; set; } = new List<GpCountryPackVersion>();

    [InverseProperty(nameof(GpCountryPackActivity.CountryPack))]
    public virtual ICollection<GpCountryPackActivity> Activities { get; set; } = new List<GpCountryPackActivity>();
}
