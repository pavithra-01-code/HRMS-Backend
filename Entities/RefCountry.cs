#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("Country", Schema = "ref")]
public class RefCountry
{
    [Key]
    [Column(TypeName = "char(2)")]
    [StringLength(2)]
    [Unicode(false)]
    public string Code { get; set; } = null!;

    [StringLength(100)]
    public string Name { get; set; } = null!;

    [Column(TypeName = "char(3)")]
    [StringLength(3)]
    [Unicode(false)]
    public string? DefaultCurrencyCode { get; set; }

    [StringLength(20)]
    public string? DefaultLocale { get; set; }

    [StringLength(64)]
    public string? DefaultTimeZoneId { get; set; }

    public bool IsActive { get; set; } = true;
}
