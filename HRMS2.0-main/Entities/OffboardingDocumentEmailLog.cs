#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("OffboardingDocumentEmailLog", Schema = "ofb")]
[Index("CompanyId", "OffboardingId", Name = "IX_ofb_OffboardingDocumentEmailLog_OffboardingId")]
public partial class OffboardingDocumentEmailLog
{
    [Key]
    public long Id { get; set; }

    public long CompanyId { get; set; }

    public long OffboardingId { get; set; }

    public long? OffboardingDocumentId { get; set; }

    [StringLength(60)]
    public string DocumentType { get; set; } = null!;

    [StringLength(256)]
    public string RecipientEmail { get; set; } = null!;

    [StringLength(300)]
    public string Subject { get; set; } = null!;

    [StringLength(40)]
    public string Status { get; set; } = null!;

    [StringLength(2000)]
    public string? ErrorMessage { get; set; }

    public long? SentByUserId { get; set; }

    [Precision(3)]
    public DateTime? SentDate { get; set; }

    public bool IsResend { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("OffboardingDocumentEmailLogs")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("OffboardingId")]
    [InverseProperty("OffboardingDocumentEmailLogs")]
    public virtual Offboarding Offboarding { get; set; } = null!;

    [ForeignKey("OffboardingDocumentId")]
    [InverseProperty("OffboardingDocumentEmailLogs")]
    public virtual OffboardingDocument? OffboardingDocument { get; set; }

    [ForeignKey("SentByUserId")]
    [InverseProperty("OffboardingDocumentEmailLogs")]
    public virtual User? SentByUser { get; set; }
}
