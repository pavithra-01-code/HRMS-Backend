#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

/// <summary>
/// Global Payroll run desk header. Isolated from India V1 <c>pay</c> run tables.
/// Status: Draft|AttendanceFetched|AttendanceApproved|Processing|HrVerified|FinanceApproved|Locked|Released
/// </summary>
[Table("PayrollRun", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_PayrollRun_PublicId", IsUnique = true)]
public class GpPayrollRun
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long LegalEntityId { get; set; }

    /// <summary>Optional display name for the run (added via schema patch).</summary>
    [StringLength(200)]
    public string? Name { get; set; }

    [StringLength(80)]
    public string? PayrollGroup { get; set; }

    public DateOnly PeriodStart { get; set; }

    public DateOnly PeriodEnd { get; set; }

    public DateOnly? PayDate { get; set; }

    [StringLength(30)]
    public string Frequency { get; set; } = "Monthly";

    [StringLength(30)]
    public string Status { get; set; } = "Draft";

    public long? CountryPackVersionId { get; set; }

    public long? TemplateVersionId { get; set; }

    public long? ProfileId { get; set; }

    [StringLength(40)]
    public string EngineVersion { get; set; } = "gp-run-1.0.0";

    public int EmployeeCount { get; set; }

    [Precision(18, 4)]
    public decimal TotalGross { get; set; }

    [Precision(18, 4)]
    public decimal TotalNet { get; set; }

    [Precision(18, 4)]
    public decimal TotalEmployerCost { get; set; }

    /// <summary>Attendance snapshot JSON captured at FetchAttendance (placeholder from mapping defaults).</summary>
    public string? AttendanceSnapshotJson { get; set; }

    /// <summary>When true, controlled adjustments are allowed after Locked/Released.</summary>
    public bool AllowControlledAdjustment { get; set; }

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

    [InverseProperty(nameof(GpPayrollRunLine.Run))]
    public virtual ICollection<GpPayrollRunLine> Lines { get; set; } = new List<GpPayrollRunLine>();

    [InverseProperty(nameof(GpPayrollRunActivity.Run))]
    public virtual ICollection<GpPayrollRunActivity> Activities { get; set; } =
        new List<GpPayrollRunActivity>();
}
