#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("LeaveRequestAttachment", Schema = "lve")]
[Index("FileStorageId", Name = "IX_lve_LeaveRequestAttachment_FileStorageId")]
[Index("LeaveRequestId", Name = "IX_lve_LeaveRequestAttachment_LeaveRequestId")]
[Index("PublicId", Name = "UX_lve_LeaveRequestAttachment_PublicId", IsUnique = true)]
public partial class LeaveRequestAttachment
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long LeaveRequestId { get; set; }

    [StringLength(50)]
    public string DocumentType { get; set; } = null!;

    public long FileStorageId { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    [StringLength(500)]
    public string? Remarks { get; set; }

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

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("LeaveRequestAttachments")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("FileStorageId")]
    [InverseProperty("LeaveRequestAttachments")]
    public virtual FileStorage FileStorage { get; set; } = null!;

    [ForeignKey("LeaveRequestId")]
    [InverseProperty("LeaveRequestAttachments")]
    public virtual LeaveRequest LeaveRequest { get; set; } = null!;
}
