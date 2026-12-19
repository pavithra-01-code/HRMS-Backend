#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("TemplateActivity", Schema = "gp")]
public class GpTemplateActivity
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long TemplateId { get; set; }

    public long? TemplateVersionId { get; set; }

    [StringLength(40)]
    public string Action { get; set; } = null!;

    [StringLength(500)]
    public string Summary { get; set; } = null!;

    public long? ActorUserId { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    [ForeignKey(nameof(TemplateId))]
    [InverseProperty(nameof(GpConfigurationTemplate.Activities))]
    public virtual GpConfigurationTemplate Template { get; set; } = null!;
}
