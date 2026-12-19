#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

/// <summary>
/// Audit record for a Global Payroll country demo package install attempt.
/// Status: Installed | Failed | Partial
/// </summary>
[Table("DemoPackageInstallation", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_DemoPackageInstallation_PublicId", IsUnique = true)]
public class GpDemoPackageInstallation
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(50)]
    public string PackageCode { get; set; } = null!;

    [StringLength(40)]
    public string PackageVersion { get; set; } = null!;

    [StringLength(2)]
    public string CountryCode { get; set; } = null!;

    public Guid? OrganizationId { get; set; }

    public Guid? LegalEntityId { get; set; }

    public Guid? ProfileId { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = "Installed";

    public string? ModulesJson { get; set; }

    public int CreatedCount { get; set; }

    public int SkippedCount { get; set; }

    public int ConflictCount { get; set; }

    public string? ReportJson { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    public bool IsDeleted { get; set; }

    public byte[] VersionNo { get; set; } = null!;
}
