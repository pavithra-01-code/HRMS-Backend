#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities;

[Table("GlobalTaxBracket", Schema = "pay")]
public class GlobalTaxBracket
{
    [Key]
    public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long GlobalTaxRuleSetVersionId { get; set; }
    public int SortOrder { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal FromInclusive { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal? ToInclusive { get; set; }
    [Column(TypeName = "decimal(9,4)")] public decimal RatePercent { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}
