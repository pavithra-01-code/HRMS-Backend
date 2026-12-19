#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("PayrollFormula", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_PayrollFormula_PublicId", IsUnique = true)]
public class GpPayrollFormula
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(50)]
    public string Code { get; set; } = null!;

    [StringLength(200)]
    public string Name { get; set; } = null!;

    [StringLength(40)]
    public string FormulaType { get; set; } = "Arithmetic";

    [StringLength(50)]
    public string? MappedComponentCode { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = "Draft";

    public long? CurrentVersionId { get; set; }

    [StringLength(2)]
    public string CountryCode { get; set; } = null!;

    [StringLength(3)]
    [Unicode(false)]
    public string CurrencyCode { get; set; } = null!;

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
    public virtual GpPayrollFormulaVersion? CurrentVersion { get; set; }

    [InverseProperty(nameof(GpPayrollFormulaVersion.Formula))]
    public virtual ICollection<GpPayrollFormulaVersion> Versions { get; set; } =
        new List<GpPayrollFormulaVersion>();

    [InverseProperty(nameof(GpPayrollFormulaActivity.Formula))]
    public virtual ICollection<GpPayrollFormulaActivity> Activities { get; set; } =
        new List<GpPayrollFormulaActivity>();
}
