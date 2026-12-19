#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities;

[Table("GlobalTaxEarningTreatment", Schema = "pay")]
public class GlobalTaxEarningTreatment
{
    [Key]
    public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long? CompanyId { get; set; }
    [StringLength(3)] public string CountryCode { get; set; } = "";
    [StringLength(50)] public string ProgramCode { get; set; } = "";
    [StringLength(50)] public string ComponentCode { get; set; } = "";
    [StringLength(40)] public string TreatmentCode { get; set; } = "Taxable"; // Taxable | Exempt | PartiallyTaxable | Perquisite
    [Column(TypeName = "decimal(9,4)")] public decimal? TaxablePercent { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}
