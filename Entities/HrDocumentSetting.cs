#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("HrDocumentSettings", Schema = "ofb")]
[Index("PublicId", Name = "UX_ofb_HrDocumentSettings_PublicId", IsUnique = true)]
public partial class HrDocumentSetting
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(200)]
    public string? AuthorizedSignatoryName { get; set; }

    [StringLength(200)]
    public string? AuthorizedSignatoryDesignation { get; set; }

    [StringLength(256)]
    public string? CompanyEmail { get; set; }

    [StringLength(80)]
    public string? CompanyPhone { get; set; }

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
    [InverseProperty("HrDocumentSettings")]
    public virtual Company Company { get; set; } = null!;
}
