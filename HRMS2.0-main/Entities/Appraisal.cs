#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("Appraisal", Schema = "prf")]
[Index("PublicId", Name = "UX_prf_Appraisal_PublicId", IsUnique = true)]
public partial class Appraisal
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long EmployeeId { get; set; }

    public long? ReviewCycleId { get; set; }

    public DateOnly ReviewPeriodStart { get; set; }

    public DateOnly ReviewPeriodEnd { get; set; }

    public long? ReviewerUserId { get; set; }

    [StringLength(4000)]
    public string? SelfAssessment { get; set; }

    [StringLength(4000)]
    public string? ManagerFeedback { get; set; }

    [Column(TypeName = "decimal(4, 2)")]
    public decimal? OverallRating { get; set; }

    [Column(TypeName = "decimal(4, 2)")]
    public decimal? FinalRating { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = null!;

    public long? ApprovalRequestId { get; set; }

    [Precision(3)]
    public DateTime? CompletedDate { get; set; }

    [Precision(3)]
    public DateTime? PublishedDate { get; set; }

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

    [InverseProperty("Appraisal")]
    public virtual ICollection<AppraisalRating> AppraisalRatings { get; set; } = new List<AppraisalRating>();

    [ForeignKey("ApprovalRequestId")]
    [InverseProperty("Appraisals")]
    public virtual ApprovalRequest? ApprovalRequest { get; set; }

    [ForeignKey("CompanyId")]
    [InverseProperty("Appraisals")]
    public virtual Company Company { get; set; } = null!;

    [ForeignKey("EmployeeId")]
    [InverseProperty("Appraisals")]
    public virtual Employee Employee { get; set; } = null!;

    [InverseProperty("Appraisal")]
    public virtual ICollection<Goal> Goals { get; set; } = new List<Goal>();

    [ForeignKey("ReviewCycleId")]
    [InverseProperty("Appraisals")]
    public virtual ReviewCycle? ReviewCycle { get; set; }

    [ForeignKey("ReviewerUserId")]
    [InverseProperty("Appraisals")]
    public virtual User? ReviewerUser { get; set; }
}
