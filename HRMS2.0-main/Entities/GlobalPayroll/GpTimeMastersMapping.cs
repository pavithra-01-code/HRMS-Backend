#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

/// <summary>
/// Maps Time Masters / attendance snapshot fields to payroll input variables.
/// Payroll consumes approved attendance snapshots and does NOT recalculate attendance.
/// </summary>
[Table("TimeMastersMapping", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_TimeMastersMapping_PublicId", IsUnique = true)]
public class GpTimeMastersMapping
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long LegalEntityId { get; set; }

    /// <summary>Optional configuration profile linkage.</summary>
    public long? ProfileId { get; set; }

    /// <summary>
    /// JSON map of attendance fields → payroll variables
    /// (WorkingDays, PresentDays, PaidLeave, UnpaidLeave, PayableDays, LopDays, OvertimeHours, HolidayHours).
    /// </summary>
    public string MappingJson { get; set; } = "{}";

    [StringLength(30)]
    public string Status { get; set; } = "Draft";

    public DateOnly? EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public bool IsDeleted { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(LegalEntityId))]
    public virtual GpLegalEntity LegalEntity { get; set; } = null!;

    [ForeignKey(nameof(ProfileId))]
    public virtual GpPayrollConfigurationProfile? Profile { get; set; }

    [InverseProperty(nameof(GpTimeMastersMappingActivity.Mapping))]
    public virtual ICollection<GpTimeMastersMappingActivity> Activities { get; set; } =
        new List<GpTimeMastersMappingActivity>();
}
