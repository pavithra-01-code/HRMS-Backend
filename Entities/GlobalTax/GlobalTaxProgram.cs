#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities;

[Table("GlobalTaxProgram", Schema = "pay")]
public class GlobalTaxProgram
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    [StringLength(3)]
    public string CountryCode { get; set; } = "";

    [StringLength(50)]
    public string ProgramCode { get; set; } = "";

    [StringLength(150)]
    public string Name { get; set; } = "";

    [StringLength(40)]
    public string ProgramKind { get; set; } = "";

    [StringLength(60)]
    public string StrategyCode { get; set; } = "";

    public bool IsImplemented { get; set; }

    public bool IsActive { get; set; }

    [StringLength(500)]
    public string? SourceUrl { get; set; }

    [StringLength(500)]
    public string? LegalReference { get; set; }

    public DateTime CreatedDate { get; set; }

    public bool IsDeleted { get; set; }
}
