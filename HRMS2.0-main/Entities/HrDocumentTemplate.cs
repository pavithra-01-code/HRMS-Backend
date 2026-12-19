#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("HrDocumentTemplate", Schema = "ofb")]
[Index("CompanyId", "DocumentType", Name = "IX_ofb_HrDocumentTemplate_DocumentType")]
[Index("PublicId", Name = "UX_ofb_HrDocumentTemplate_PublicId", IsUnique = true)]
public partial class HrDocumentTemplate
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(200)]
    public string Name { get; set; } = null!;

    [StringLength(60)]
    public string DocumentType { get; set; } = null!;

    public string Content { get; set; } = null!;

    public int TemplateVersion { get; set; }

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
    [InverseProperty("HrDocumentTemplates")]
    public virtual Company Company { get; set; } = null!;
}
