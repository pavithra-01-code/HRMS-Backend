#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities;

[Table("GlobalTaxJurisdiction", Schema = "pay")]
public class GlobalTaxJurisdiction
{
    [Key]
    public long Id { get; set; }
    public Guid PublicId { get; set; }
    [StringLength(3)] public string CountryCode { get; set; } = "";
    [StringLength(40)] public string JurisdictionCode { get; set; } = "";
    [StringLength(150)] public string Name { get; set; } = "";
    [StringLength(30)] public string LevelCode { get; set; } = "National";
    public bool IsSupported { get; set; }
    [StringLength(500)] public string? SupportNotes { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}
