#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("HelpDeskSlaPolicy", Schema = "hlp")]
[Index("PublicId", Name = "UX_hlp_HelpDeskSlaPolicy_PublicId", IsUnique = true)]
public partial class HelpDeskSlaPolicy
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(60)]
    public string Category { get; set; } = null!;

    [StringLength(20)]
    public string Priority { get; set; } = null!;

    public int FirstResponseMinutes { get; set; }

    public int ResolutionMinutes { get; set; }

    public int? EscalationMinutes { get; set; }

    public bool IsDefault { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    [Precision(3)]
    public DateTime? DeletedDate { get; set; }

    public long? DeletedBy { get; set; }

    public bool IsDeleted { get; set; }

    public bool IsActive { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("HelpDeskSlaPolicies")]
    public virtual Company Company { get; set; } = null!;
}
