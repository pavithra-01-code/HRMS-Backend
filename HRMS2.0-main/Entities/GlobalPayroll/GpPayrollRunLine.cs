#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("PayrollRunLine", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_PayrollRunLine_PublicId", IsUnique = true)]
public class GpPayrollRunLine
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long RunId { get; set; }

    public long EmployeeId { get; set; }

    public Guid EmployeePublicId { get; set; }

    [StringLength(30)]
    public string? EmployeeCode { get; set; }

    [StringLength(200)]
    public string? EmployeeName { get; set; }

    [Precision(18, 4)]
    public decimal Gross { get; set; }

    [Precision(18, 4)]
    public decimal Deductions { get; set; }

    [Precision(18, 4)]
    public decimal Net { get; set; }

    [Precision(18, 4)]
    public decimal EmployerCost { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = "Pending";

    public long? CalculationResultId { get; set; }

    public string? BreakdownJson { get; set; }

    public string? ErrorsJson { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public bool IsDeleted { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(RunId))]
    [InverseProperty(nameof(GpPayrollRun.Lines))]
    public virtual GpPayrollRun Run { get; set; } = null!;

    [ForeignKey(nameof(CalculationResultId))]
    public virtual GpPayrollCalculationResult? CalculationResult { get; set; }
}
