#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities;

/// <summary>
/// Per-company on/off switch for a whole sidebar module (Access Control → Modules).
/// No row means the module is on. Turning a module off only hides it; no data is touched.
/// </summary>
[Table("CompanyModuleSetting", Schema = "sec")]
public class CompanyModuleSetting
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    [StringLength(64)]
    public string ModuleKey { get; set; } = null!;

    public bool IsEnabled { get; set; }

    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }
}
