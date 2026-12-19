#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities;

[Table("GlobalTaxApprovalHistory", Schema = "pay")]
public class GlobalTaxApprovalHistory
{
    [Key]
    public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    [StringLength(40)] public string SubjectType { get; set; } = "";
    public Guid SubjectPublicId { get; set; }
    [StringLength(40)] public string Action { get; set; } = "";
    public long? ActorUserId { get; set; }
    [StringLength(1000)] public string? Notes { get; set; }
    public DateTime CreatedDate { get; set; }
}
