#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

/// <summary>
/// Per-employee Global Payroll calculation run line. Independent of India V1 pay tables.
/// Phase 13 Run Desk will reference these rows.
/// </summary>
[Table("PayrollCalculationResult", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_PayrollCalculationResult_PublicId", IsUnique = true)]
public class GpPayrollCalculationResult
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long LegalEntityId { get; set; }

    public long EmployeeId { get; set; }

    public Guid EmployeePublicId { get; set; }

    public DateOnly PeriodStart { get; set; }

    public DateOnly PeriodEnd { get; set; }

    [Precision(18, 4)]
    public decimal Gross { get; set; }

    [Precision(18, 4)]
    public decimal Taxable { get; set; }

    [Precision(18, 4)]
    public decimal TotalDeductions { get; set; }

    [Precision(18, 4)]
    public decimal NetPay { get; set; }

    [Precision(18, 4)]
    public decimal EmployerCost { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = "Completed";

    /// <summary>JSON bag of profile / pack / template / structure version public ids.</summary>
    public string? ProfileVersionRefsJson { get; set; }

    [StringLength(40)]
    public string EngineVersion { get; set; } = "gp-calc-1.0.0";

    public string? TraceJson { get; set; }

    public string? ComponentBreakdownJson { get; set; }

    [StringLength(2)]
    public string? CountryCode { get; set; }

    [StringLength(3)]
    [Unicode(false)]
    public string? CurrencyCode { get; set; }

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
}
