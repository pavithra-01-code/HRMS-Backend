#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("CountryPackAssignment", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_CountryPackAssignment_PublicId", IsUnique = true)]
public class GpCountryPackAssignment
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long CountryPackVersionId { get; set; }

    public long LegalEntityId { get; set; }

    public long? PreviousCountryPackVersionId { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = "Active";

    [Precision(3)]
    public DateTime AssignedDate { get; set; }

    public long? AssignedBy { get; set; }

    [StringLength(500)]
    public string? Notes { get; set; }

    public bool IsDeleted { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(CountryPackVersionId))]
    [InverseProperty(nameof(GpCountryPackVersion.Assignments))]
    public virtual GpCountryPackVersion Version { get; set; } = null!;

    [ForeignKey(nameof(LegalEntityId))]
    public virtual GpLegalEntity LegalEntity { get; set; } = null!;
}
