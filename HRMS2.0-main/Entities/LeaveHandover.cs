#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("LeaveHandover", Schema = "lve")]
[Index("PublicId", Name = "UX_lve_LeaveHandover_PublicId", IsUnique = true)]
public partial class LeaveHandover
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long LeaveRequestId { get; set; }

    public long? HandoverToEmployeeId { get; set; }

    [StringLength(1000)]
    public string? Summary { get; set; }

    public string? PendingTasks { get; set; }

    public string? ProjectNotes { get; set; }

    public string? ImportantLinks { get; set; }

    [StringLength(1000)]
    public string? AvailabilityNotes { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    [Precision(3)]
    public DateTime? SubmittedDate { get; set; }

    public long? SubmittedByUserId { get; set; }

    [StringLength(1000)]
    public string? ReviewerRemarks { get; set; }

    public long? ReviewedByUserId { get; set; }

    [Precision(3)]
    public DateTime? ReviewedDate { get; set; }

    [Precision(3)]
    public DateTime? CompletedDate { get; set; }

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
    [InverseProperty("LeaveHandovers")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("HandoverToEmployeeId")]
    [InverseProperty("LeaveHandovers")]
    public virtual Employee? HandoverToEmployee { get; set; }

    [ForeignKey("LeaveRequestId")]
    [InverseProperty("LeaveHandovers")]
    public virtual LeaveRequest LeaveRequest { get; set; } = null!;

    [ForeignKey("ReviewedByUserId")]
    [InverseProperty("LeaveHandoverReviewedByUsers")]
    public virtual User? ReviewedByUser { get; set; }

    [ForeignKey("SubmittedByUserId")]
    [InverseProperty("LeaveHandoverSubmittedByUsers")]
    public virtual User? SubmittedByUser { get; set; }
}
