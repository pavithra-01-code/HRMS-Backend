#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities;

[Table("CompanyTaxRegistration", Schema = "pay")]
public class CompanyTaxRegistration
{
    [Key]
    public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long? LegalEntityId { get; set; }
    [StringLength(3)] public string CountryCode { get; set; } = "";
    [StringLength(50)] public string ProgramCode { get; set; } = "";
    [StringLength(100)] public string RegistrationNumber { get; set; } = "";
    [StringLength(150)] public string? AuthorityName { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}
