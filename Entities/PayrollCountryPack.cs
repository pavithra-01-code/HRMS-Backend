#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("PayrollCountryPack", Schema = "pay")]
[Index("Code", Name = "UX_pay_PayrollCountryPack_Code", IsUnique = true)]
public class PayrollCountryPack
{
    [Key]
    public long Id { get; set; }

    [StringLength(30)]
    public string Code { get; set; } = null!;

    [StringLength(2)]
    public string CountryCode { get; set; } = null!;

    [StringLength(150)]
    public string Name { get; set; } = null!;

    [StringLength(20)]
    public string Version { get; set; } = null!;

    [StringLength(20)]
    public string ApprovalStatus { get; set; } = "Draft";

    public bool IsActive { get; set; } = true;

    [Precision(3)]
    public DateTime CreatedDate { get; set; }
}
