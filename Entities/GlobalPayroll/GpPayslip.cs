#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

/// <summary>
/// Generated / released payslip for a Global Payroll run line.
/// Status: Generated|Released
/// </summary>
[Table("Payslip", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_Payslip_PublicId", IsUnique = true)]
public class GpPayslip
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long RunId { get; set; }

    public long RunLineId { get; set; }

    public long EmployeeId { get; set; }

    public Guid EmployeePublicId { get; set; }

    public long LegalEntityId { get; set; }

    public DateOnly PeriodStart { get; set; }

    public DateOnly PeriodEnd { get; set; }

    [StringLength(3)]
    [Unicode(false)]
    public string CurrencyCode { get; set; } = "INR";

    [Precision(18, 4)]
    public decimal NetPay { get; set; }

    /// <summary>Earnings / deductions / attendance summary JSON.</summary>
    public string ContentJson { get; set; } = "{}";

    [StringLength(500)]
    public string? PdfPath { get; set; }

    public int Version { get; set; } = 1;

    /// <summary>Pinned published payslip template version used at generation time.</summary>
    public long? TemplateVersionId { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = "Generated";

    [Precision(3)]
    public DateTime? ReleasedAt { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public bool IsDeleted { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(RunId))]
    public virtual GpPayrollRun Run { get; set; } = null!;

    [ForeignKey(nameof(RunLineId))]
    public virtual GpPayrollRunLine RunLine { get; set; } = null!;

    [ForeignKey(nameof(LegalEntityId))]
    public virtual GpLegalEntity LegalEntity { get; set; } = null!;

    [ForeignKey(nameof(TemplateVersionId))]
    public virtual GpPayslipTemplateVersion? TemplateVersion { get; set; }
}
