#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities;

[Table("CompanyTaxConfiguration", Schema = "pay")]
public class CompanyTaxConfiguration
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(3)]
    public string CountryCode { get; set; } = "";

    [StringLength(50)]
    public string ProgramCode { get; set; } = "";

    public bool FeatureEnabled { get; set; }

    public string? ConfigJson { get; set; }

    public DateTime CreatedDate { get; set; }

    public bool IsDeleted { get; set; }
}
