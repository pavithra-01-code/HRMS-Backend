#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("TrainingEnrollment", Schema = "trn")]
[Index("TrainingProgramId", Name = "IX_trn_TrainingEnrollment_TrainingProgramId")]
[Index("PublicId", Name = "UX_trn_TrainingEnrollment_PublicId", IsUnique = true)]
public partial class TrainingEnrollment
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public long TrainingProgramId { get; set; }

    public DateOnly AssignedDate { get; set; }

    public DateOnly? DueDate { get; set; }

    public DateOnly? CompletedDate { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    [StringLength(30)]
    public string EnrollmentType { get; set; } = null!;

    [Column(TypeName = "decimal(5, 2)")]
    public decimal? Score { get; set; }

    [Column(TypeName = "decimal(5, 2)")]
    public decimal? AttendancePercent { get; set; }

    public byte? FeedbackRating { get; set; }

    [StringLength(1000)]
    public string? FeedbackComment { get; set; }

    public bool IsWaitlisted { get; set; }

    [StringLength(500)]
    public string? RejectionReason { get; set; }

    public long? ApprovalRequestId { get; set; }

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

    [ForeignKey("ApprovalRequestId")]
    [InverseProperty("TrainingEnrollments")]
    public virtual ApprovalRequest? ApprovalRequest { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("TrainingEnrollments")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("TrainingEnrollments")]
    public virtual Employee Employee { get; set; } = null!;

    [ForeignKey("TrainingProgramId")]
    [InverseProperty("TrainingEnrollments")]
    public virtual TrainingProgram TrainingProgram { get; set; } = null!;
}
