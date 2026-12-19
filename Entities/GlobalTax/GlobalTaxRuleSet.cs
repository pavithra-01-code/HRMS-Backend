#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities;

[Table("GlobalTaxRuleSet", Schema = "pay")]
public class GlobalTaxRuleSet
{
    [Key]
    public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long? CompanyId { get; set; }
    [StringLength(3)] public string CountryCode { get; set; } = "";
    [StringLength(50)] public string ProgramCode { get; set; } = "";
    [StringLength(50)] public string RuleSetCode { get; set; } = "";
    [StringLength(150)] public string Name { get; set; } = "";
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}
