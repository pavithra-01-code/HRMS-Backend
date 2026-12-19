#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities;

[Table("GlobalTaxSourceReference", Schema = "pay")]
public class GlobalTaxSourceReference
{
    [Key]
    public long Id { get; set; }
    public Guid PublicId { get; set; }
    [StringLength(3)] public string CountryCode { get; set; } = "";
    [StringLength(50)] public string ProgramCode { get; set; } = "";
    [StringLength(200)] public string Title { get; set; } = "";
    [StringLength(500)] public string SourceUrl { get; set; } = "";
    [StringLength(150)] public string? AuthorityName { get; set; }
    public DateOnly? PublicationDate { get; set; }
    public DateTime RetrievedAt { get; set; }
    [StringLength(500)] public string? LegalReference { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}
