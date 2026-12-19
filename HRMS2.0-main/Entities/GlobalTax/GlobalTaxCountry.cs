#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities;

[Table("GlobalTaxCountry", Schema = "pay")]
public class GlobalTaxCountry
{
    [Key]
    public long Id { get; set; }
    public Guid PublicId { get; set; }
    [StringLength(3)] public string CountryCode { get; set; } = "";
    [StringLength(150)] public string Name { get; set; } = "";
    public bool IsActive { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}
